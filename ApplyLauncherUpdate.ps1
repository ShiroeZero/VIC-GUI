# Only replace the current VIC-GUI executable; never touch engine, cache or profiles.
param(
    [Parameter(Mandatory)][string]$Target,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{32}$')][string]$Token,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedSha,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$OldSha,
    [Parameter(Mandatory)][int]$ParentPid
)
$ErrorActionPreference='Stop'
$Target=[IO.Path]::GetFullPath($Target)
if([IO.Path]::GetFileName($Target) -ine 'VIC-GUI.exe'){throw 'Unexpected executable name'}
$dir=[IO.Path]::GetDirectoryName($Target)
$prefix=Join-Path $dir ('.vicgui-update-'+$Token)
$stage=$prefix+'.exe'
$ready=$prefix+'.ready'
$backup=$Target+'.previous-'+$Token+'.bak'
$logDir=Join-Path $env:LOCALAPPDATA 'VIC-GUI'
$log=Join-Path $logDir 'launcher-update.log'
function Note([string]$Message){
    try{[IO.Directory]::CreateDirectory($logDir)|Out-Null;Add-Content -LiteralPath $log -Value ("{0:o} {1}" -f [DateTime]::Now,$Message)}catch{}
}
$parentExited=$false
$replaced=$false
$child=$null
try{
    Note "Applying launcher update: $Target"
    $parent=Get-Process -Id $ParentPid -ErrorAction SilentlyContinue
    if($parent -and !$parent.WaitForExit(60000)){throw 'Old launcher did not exit'}
    $parentExited=$true
    if((Get-FileHash -LiteralPath $Target -Algorithm SHA256).Hash -ine $OldSha){throw 'Original executable changed since download'}
    if((Get-FileHash -LiteralPath $stage -Algorithm SHA256).Hash -ine $ExpectedSha){throw 'Staged SHA-256 changed'}
    # Atomic same-volume replacement, with a recoverable copy of the old launcher.
    [IO.File]::Replace($stage,$Target,$backup,$false)
    $replaced=$true
    $child=Start-Process -FilePath $Target -ArgumentList @('--update-ready',$Token) -WorkingDirectory $dir -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    while([DateTime]::UtcNow -lt $deadline){
        if(Test-Path -LiteralPath $ready){Note 'New launcher reported ready';break}
        if($child.HasExited){throw 'Updated launcher exited before startup completed'}
        Start-Sleep -Milliseconds 300
    }
    if(!(Test-Path -LiteralPath $ready)){
        if($child.HasExited){throw 'Updated launcher exited before startup completed'}
        # Do not kill a running app; retain backup and record incomplete confirmation.
        Note "Updated launcher still running, readiness not confirmed; backup retained: $backup"
    }else{
        Note "Update successful; backup retained: $backup"
    }
}catch{
    Note ("ERROR: "+$_.Exception.Message)
    if($replaced -and (!$child -or $child.HasExited)){
        try{
            [IO.File]::Replace($backup,$Target,$null,$false)
            $replaced=$false
            Note 'Previous launcher restored'
        }catch{Note ("ROLLBACK FAILED: "+$_.Exception.Message+"; backup: "+$backup)}
    }
    if($parentExited -and !$replaced){
        try{Start-Process -FilePath $Target -WorkingDirectory $dir|Out-Null}catch{Note ("Restart failed: "+$_.Exception.Message)}
    }
}finally{
    foreach($file in @($stage,$ready,$prefix+'.ps1')){
        try{if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file -Force}}catch{}
    }
}
