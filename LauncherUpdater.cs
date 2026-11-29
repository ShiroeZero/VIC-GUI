using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VicGui;

internal static class LauncherUpdater
{
    internal sealed record Release(string Tag, Version Version, long Size);
    internal sealed record Staged(string Target, string Token, string File, string Sha, string OldSha);
    private const string Repo = "ShiroeZero/VIC-GUI";
    private const string Asset = "VIC-GUI.exe";
    private const long MaxSize = 350L * 1024 * 1024;
    internal static Version CurrentVersion => typeof(LauncherUpdater).Assembly.GetName().Version ?? new Version(0,0,0,0);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static LauncherUpdater()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("VIC-GUI/" + CurrentVersion.ToString(3));
    }

    internal static Release? ParseRelease(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"^v[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}$") ||
            !Version.TryParse(tag[1..], out var ver)) return null;
        ver = new Version(ver.Major, ver.Minor, ver.Build, 0);
        if (ver <= current) return null;
        var assets = root.GetProperty("assets").EnumerateArray().ToArray();
        var exe = assets.Where(a => a.GetProperty("name").GetString() == Asset).ToArray();
        var sha = assets.Where(a => a.GetProperty("name").GetString() == Asset+".sha256").ToArray();
        if (exe.Length != 1 || sha.Length != 1) return null;
        long size = exe[0].GetProperty("size").GetInt64();
        if (size <= 0 || size > MaxSize || sha[0].GetProperty("size").GetInt64() > 256) return null;
        return new Release(tag, ver, size);
    }

    // The engine's Git fetch cadence is independent of the launcher REST API.
    internal sealed record CheckResult(Release? Release, bool Deferred, string Message);
    private sealed record CheckState(DateTimeOffset LastCheck, DateTimeOffset BlockUntil, int Failures);
    private static CheckState? lastState;
    private static string? lastStateDir;
    private static string StateFile(string dir)=>Path.Combine(dir,"launcher-check-state.json");
    private static CheckState ReadCheckState(string dir)
    {
        if(lastStateDir==dir&&lastState!=null)return lastState;
        try{
            if(File.Exists(StateFile(dir)))return JsonSerializer.Deserialize<CheckState>(File.ReadAllText(StateFile(dir)))??new(default,default,0);
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(JsonException){}
        return new(default,default,0);
    }
    private static void WriteCheckState(string dir,CheckState state)
    {
        lastStateDir=dir;lastState=state; // keep throttling even if disk writes fail
        try{
            Directory.CreateDirectory(dir);
            var temp=StateFile(dir)+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,JsonSerializer.Serialize(state));File.Move(temp,StateFile(dir),true);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    private static bool Limited(HttpResponseMessage response)=>response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests;
    private static DateTimeOffset Later(DateTimeOffset a,DateTimeOffset b)=>a>b?a:b;
    private static DateTimeOffset RateLimitUntil(HttpResponseMessage response,DateTimeOffset now,int failures)
    {
        // Respect server headers and add conservative exponential backoff.
        var until=now.AddMinutes(Math.Min(240,15*(1<<Math.Clamp(failures-1,0,4))));
        var retry=response.Headers.RetryAfter;
        if(retry?.Delta is TimeSpan delta && delta>TimeSpan.Zero){
            if(delta<DateTimeOffset.MaxValue-now)until=Later(until,now+delta);
            else until=DateTimeOffset.MaxValue;
        }
        if(retry?.Date is DateTimeOffset date)until=Later(until,date);
        if(response.Headers.TryGetValues("X-RateLimit-Reset",out var vals)&&long.TryParse(vals.FirstOrDefault(),out long epoch)&&epoch>=0&&epoch<=253402300799L)
            until=Later(until,DateTimeOffset.FromUnixTimeSeconds(epoch));
        return until<DateTimeOffset.MaxValue.AddSeconds(-5)?until.AddSeconds(5):until;
    }
    private static string DeferredMessage(DateTimeOffset until)=>"Launcher update check temporarily limited; retry after "+until.ToLocalTime().ToString("dd MMM HH:mm")+" or open Releases in your browser.";
    internal static async Task<CheckResult> CheckAsync(string stateDir,bool manual)
    {
        var now=DateTimeOffset.UtcNow;
        var state=ReadCheckState(stateDir);
        if(now<state.BlockUntil)return new(null,true,DeferredMessage(state.BlockUntil));
        var interval=manual?TimeSpan.FromMinutes(1):TimeSpan.FromMinutes(30);
        if(state.LastCheck<=now&&now-state.LastCheck<interval)
            return new(null,true,"Launcher checked recently. Open Releases or check again later.");
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try{
            using var response=await Http.GetAsync("https://api.github.com/repos/"+Repo+"/releases/latest",cts.Token);
            if(Limited(response)){
                int failures=Math.Clamp(state.Failures,0,10)+1;
                var until=RateLimitUntil(response,DateTimeOffset.UtcNow,failures);
                WriteCheckState(stateDir,new(now,until,failures));
                return new(null,true,DeferredMessage(until));
            }
            if(response.StatusCode==HttpStatusCode.NotFound){
                WriteCheckState(stateDir,new(now,default,0));
                return new(null,true,"Launcher release unavailable. Open Releases in your browser.");
            }
            response.EnsureSuccessStatusCode();
            var release=ParseRelease(await response.Content.ReadAsStringAsync(cts.Token),CurrentVersion);
            WriteCheckState(stateDir,new(now,default,0));
            return new(release,false,release==null?"No newer compatible launcher release found.":"Launcher update available.");
        }catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException or JsonException){
            WriteCheckState(stateDir,new(now,now.AddMinutes(15),Math.Clamp(state.Failures,0,10)+1));
            return new(null,true,"Launcher update check unavailable; retry later or open Releases in your browser.");
        }
    }
    internal static void OpenReleases()
    {
        using var process=Process.Start(new ProcessStartInfo("https://github.com/"+Repo+"/releases"){UseShellExecute=true});
    }
    private static bool RateLimitSelfTest()
    {
        var now=new DateTimeOffset(2026,11,29,16,0,0,TimeSpan.Zero);
        using var forbidden=new HttpResponseMessage(HttpStatusCode.Forbidden);
        forbidden.Headers.TryAddWithoutValidation("X-RateLimit-Reset",now.AddMinutes(45).ToUnixTimeSeconds().ToString());
        if(!Limited(forbidden)||RateLimitUntil(forbidden,now,1)<now.AddMinutes(45))return false;
        using var tooMany=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        tooMany.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromHours(2));
        if(!Limited(tooMany)||RateLimitUntil(tooMany,now,1)<now.AddHours(2))return false;
        using var noHeaders=new HttpResponseMessage(HttpStatusCode.Forbidden);
        if(RateLimitUntil(noHeaders,now,2)<=RateLimitUntil(noHeaders,now,1))return false;
        var dir=Path.Combine(Path.GetTempPath(),"vicgui-rate-test-"+Guid.NewGuid().ToString("N"));
        try{
            var state=new CheckState(now,now.AddHours(1),2);
            WriteCheckState(dir,state);
            lastState=null;lastStateDir=null;
            if(ReadCheckState(dir)!=state)return false;
            using var ok=new HttpResponseMessage(HttpStatusCode.OK);
            return !Limited(ok);
        }finally{lastState=null;lastStateDir=null;try{Directory.Delete(dir,true);}catch{}}
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private static bool ValidSha(string s)=>Regex.IsMatch(s,@"\A[0-9a-fA-F]{64}\z");
    private static string Url(Release r,string name)=>"https://github.com/"+Repo+"/releases/download/"+r.Tag+"/"+name;
    private static string TargetPath()
    {
        string target=Environment.ProcessPath??throw new InvalidOperationException("Launcher executable path missing.");
        if(!string.Equals(Path.GetFileName(target),Asset,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run the published VIC-GUI.exe (not a renamed executable or dotnet host).");
        return Path.GetFullPath(target);
    }
    private static string Prefix(string target,string token)=>Path.Combine(Path.GetDirectoryName(target)!,".vicgui-update-"+token);
    internal static async Task<Staged> DownloadAsync(Release release,Action<int> progress)
    {
        var target=TargetPath();
        var token=Guid.NewGuid().ToString("N");
        var stage=Prefix(target,token)+".exe";
        using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        // Fixed repository and strict version tag. Release assets and checksum travel over HTTPS.
        string sha=(await Http.GetStringAsync(Url(release,Asset+".sha256"),cts.Token)).Trim();
        if(!ValidSha(sha))throw new InvalidOperationException("Release checksum is invalid.");
        try{
            using var response=await Http.GetAsync(Url(release,Asset),HttpCompletionOption.ResponseHeadersRead,cts.Token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long size && size!=release.Size)
                throw new InvalidOperationException("Release asset size changed.");
            await using(var input=await response.Content.ReadAsStreamAsync(cts.Token))
            await using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None,128*1024,true))
            {
                byte[] buffer=new byte[128*1024];long total=0;int n,last=-1;
                while((n=await input.ReadAsync(buffer.AsMemory(),cts.Token))>0){
                    total+=n;if(total>release.Size||total>MaxSize)throw new InvalidOperationException("Download exceeds expected size.");
                    await output.WriteAsync(buffer.AsMemory(0,n),cts.Token);
                    int percent=(int)(100*total/release.Size);if(percent!=last){last=percent;progress(percent);}
                }
                if(total!=release.Size)throw new InvalidOperationException("Incomplete launcher download.");
            }
            string actual=await Task.Run(()=>Hash(stage));
            if(!string.Equals(sha,actual,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("SHA-256 mismatch; old launcher preserved.");
            var version=FileVersionInfo.GetVersionInfo(stage);
            if(version.FileMajorPart!=release.Version.Major||version.FileMinorPart!=release.Version.Minor||version.FileBuildPart!=release.Version.Build)
                throw new InvalidOperationException("Downloaded executable version does not match release.");
            string oldSha=await Task.Run(()=>Hash(target));
            return new Staged(target,token,stage,sha,oldSha);
        }catch{try{File.Delete(stage);}catch{}throw;}
    }
    internal static void Discard(Staged s){try{File.Delete(s.File);}catch{}}
    internal static void StartHelper(Staged s)
    {
        string helper=Prefix(s.Target,s.Token)+".ps1";
        try{
            using(var resource=typeof(LauncherUpdater).Assembly.GetManifestResourceStream("VicGui.ApplyLauncherUpdate.ps1")??throw new InvalidOperationException("Update helper missing."))
            using(var output=new FileStream(helper,FileMode.CreateNew,FileAccess.Write,FileShare.None))resource.CopyTo(output);
            string powershell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe");
            var psi=new ProcessStartInfo(powershell){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(s.Target)!};
            foreach(var arg in new[]{"-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",helper,"-Target",s.Target,"-Token",s.Token,"-ExpectedSha",s.Sha,"-OldSha",s.OldSha,"-ParentPid",Environment.ProcessId.ToString()})
                psi.ArgumentList.Add(arg);
            using var process=Process.Start(psi)??throw new InvalidOperationException("Cannot launch update helper.");
        }catch{try{File.Delete(helper);}catch{}throw;}
    }
    internal static void MarkReady(string token)
    {
        try{if(Guid.TryParseExact(token,"N",out _))File.WriteAllText(Prefix(TargetPath(),token)+".ready","ready");}catch{}
    }
    internal static bool SelfTest()
    {
        const string sample="{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v99.1.2\",\"assets\":[{\"name\":\"VIC-GUI.exe\",\"size\":12345},{\"name\":\"VIC-GUI.exe.sha256\",\"size\":65}]}";
        var r=ParseRelease(sample,new Version(0,6,0,0));
        return RateLimitSelfTest()&&r?.Tag=="v99.1.2"&&r.Size==12345&&ParseRelease(sample,new Version(99,1,2,0))==null&&
            ParseRelease(sample.Replace("\"draft\":false","\"draft\":true"),new Version(0,6,0,0))==null&&
            ParseRelease(sample.Replace("VIC-GUI.exe.sha256","other.txt"),new Version(0,6,0,0))==null&&
            ValidSha(new string('A',64))&&!ValidSha("bad")&&
            typeof(LauncherUpdater).Assembly.GetManifestResourceStream("VicGui.ApplyLauncherUpdate.ps1")!=null;
    }
}
