# VIC-GUI bundled VIctory-Hybrid installer. Windows PowerShell 5.1+.
param([Parameter(Mandatory)][string]$Destination,[switch]$SkipBuild)
$ErrorActionPreference='Stop'
$Destination=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $Destination){throw "Destination exists: $Destination"}
function Invoke-HybridGit([string[]]$ArgsList) {
    $ErrorActionPreference='Continue'
    & git.exe @ArgsList
    if($LASTEXITCODE -ne 0){throw "Git failed: $($ArgsList -join ' ')"}
}
function Replace-Once([string]$Source,[string]$Before,[string]$After) {
    $Before=$Before.Replace("`r`n","`n");$After=$After.Replace("`r`n","`n")
    $i=$Source.IndexOf($Before,[StringComparison]::Ordinal)
    if($i -lt 0 -or $Source.IndexOf($Before,$i+$Before.Length,[StringComparison]::Ordinal) -ge 0){throw 'Patch anchor missing or ambiguous'}
    $Source.Substring(0,$i)+$After+$Source.Substring($i+$Before.Length)
}
$base='f4608f0c5d139e0da4f9a47ecfd4be833d264a39'
Invoke-HybridGit @('-c','core.autocrlf=false','clone','--no-checkout','https://github.com/trustno1-coder/VIctory-NVIDIA.git',$Destination)
Push-Location $Destination
try{
    Invoke-HybridGit @('config','core.autocrlf','false')
    Invoke-HybridGit @('remote','rename','origin','upstream')
    Invoke-HybridGit @('checkout','--detach',$base)
    Invoke-HybridGit @('switch','-C','main',$base)
    $shadowPath=Join-Path $Destination 'crates\victory-gpu\src\shadow.rs'
    $hostPath=Join-Path $Destination 'crates\victory-gpu\src\host.rs'
    $shadow=[IO.File]::ReadAllText($shadowPath).Replace("`r`n","`n")
    $hostSource=[IO.File]::ReadAllText($hostPath).Replace("`r`n","`n")
    $old=@'
    // The window is there already (nearly always): readers share the lock.
    if !(unsized_ask && tails()) && !(any && fine() && !unsized_ask) {
        let map = LOOSE.read().unwrap_or_else(|e| e.into_inner());
        if let Some(shadow) = map.get(&named) {
            note(shadow);
            return Some(shadow.clone());
        }
    }
    let mut map = LOOSE.write().unwrap_or_else(|e| e.into_inner());
'@
    $new=@'
    // The window is there already (nearly always): readers share the lock.
    if !(unsized_ask && tails()) && !(any && fine() && !unsized_ask) {
        let map = LOOSE.read().unwrap_or_else(|e| e.into_inner());
        if let Some(shadow) = map.get(&named) {
            note(shadow);
            return Some(shadow.clone());
        }
    } else if {
        // Adapted from Project-507 (507kaz, aaabb05), GPL terms.
        static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
        *ON.get_or_init(|| std::env::var_os("VICTORY_HYBRID_SHARED_LOOKUPS").is_some_and(|v| v == "1"))
    } {
        let map = LOOSE.read().unwrap_or_else(|e| e.into_inner());
        let there = map.range((cell, 0)..=(address, u64::MAX)).map(|(key, _)| *key);
        let key = if unsized_ask && tails() {
            longest_tail(there, address, end).unwrap_or_else(|| tail_of(address, end))
        } else {
            holder(there, address, end).unwrap_or(named)
        };
        if let Some(shadow) = map.get(&key) {
            note(shadow);
            return Some(shadow.clone());
        }
    }
    let mut map = LOOSE.write().unwrap_or_else(|e| e.into_inner());
'@
    $shadow=Replace-Once $shadow $old $new
    $anchor=@'
/// Objects [`retire`] dropped at once (no submission was running) and
/// kept until a running submission finished, since the start.
'@
    $worker=@'
/// Opt-in cleanup worker, adapted from Project-507 (507kaz, aaabb05).
/// Uses unchanged upstream retirement lag; may retain resources longer.
fn hybrid_bury_soon(finished: u64) {
    static ASIDE: OnceLock<bool> = OnceLock::new();
    if !*ASIDE.get_or_init(|| std::env::var_os("VICTORY_HYBRID_BURY_ASIDE").is_some_and(|v| v == "1")) {
        bury(finished);
        return;
    }
    static TO: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(0);
    static THREAD: OnceLock<Option<std::thread::Thread>> = OnceLock::new();
    TO.fetch_max(finished, Ordering::AcqRel);
    let thread = THREAD.get_or_init(|| {
        std::thread::Builder::new()
            .name("victory-hybrid-bury".into())
            .spawn(|| {
                let mut done = 0u64;
                loop {
                    let to = TO.load(Ordering::Acquire);
                    if to > done {
                        bury(to);
                        done = to;
                    } else {
                        std::thread::park_timeout(std::time::Duration::from_millis(50));
                    }
                }
            })
            .ok()
            .map(|h| h.thread().clone())
    });
    match thread {
        Some(t) => t.unpark(),
        None => bury(finished),
    }
}

'@
    if([regex]::Matches($hostSource,'\bbury\(last\);').Count -ne 2 -or [regex]::Matches($hostSource,'\bbury\(this_submission\);').Count -ne 1){throw 'Unexpected retirement sites'}
    $hostSource=$hostSource.Replace('bury(last);','hybrid_bury_soon(last);').Replace('bury(this_submission);','hybrid_bury_soon(this_submission);')
    $hostSource=Replace-Once $hostSource $anchor ($worker+"`n"+$anchor)
    $utf8=[Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText($shadowPath,$shadow,$utf8)
    [IO.File]::WriteAllText($hostPath,$hostSource,$utf8)
    Invoke-HybridGit @('diff','--check')
    $doc=@'
# VIctory-Hybrid experimental port
Baseline: https://github.com/trustno1-coder/VIctory-NVIDIA/commit/f4608f0c5d139e0da4f9a47ecfd4be833d264a39
Donor: https://codeberg.org/507kaz/Project-507 (aaabb05); shared lookup and cleanup adaptations. Upstream and donor copyright and GPL terms retained. See LICENSE. No game files or SDK binaries included.
Both experiments default off. Review before merging upstream. Build and gameplay must be tested; no FPS gain is claimed.
'@
    [IO.File]::WriteAllText((Join-Path $Destination 'HYBRID.md'),$doc,$utf8)
    if(!$SkipBuild){
        $env:CARGO_TARGET_DIR=Join-Path $Destination 'target'
        $cargoHome=Join-Path ([IO.Path]::GetPathRoot($Destination)) 'Cargo'
        if(Test-Path $cargoHome){$env:CARGO_HOME=$cargoHome}
        # Cargo writes diagnostics to stderr in Windows PowerShell.
        $ErrorActionPreference='Continue'
        & cargo build --release --locked -p victory
        if($LASTEXITCODE -ne 0 -or !(Test-Path (Join-Path $Destination 'target\release\victory.exe'))){throw 'Hybrid build failed; local source retained'}
    }
    Write-Host 'Hybrid installation complete'
}finally{Pop-Location}
