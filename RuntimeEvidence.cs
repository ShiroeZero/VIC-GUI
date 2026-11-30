using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace VicGui;
public sealed partial class MainWindow
{
    private sealed record RuntimeSample(long Frames,long ElapsedMs,string RequestedConsole,string Console,string RequestedDlss,string Dlss,string Scene,string Output,string Fg,int FgLast,bool Pressure,long? Accepted,long? Status,long? Failed);
    private static RuntimeSample? ParseRuntimeSample(string line)
    {
        const string marker="HYBRID_SAMPLE v=1 ";
        int start=line.IndexOf(marker,StringComparison.Ordinal);
        if(start<0)return null;
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var token in line[(start+marker.Length)..].Split(' ',StringSplitOptions.RemoveEmptyEntries)){
            var at=token.IndexOf('=');
            if(at>0)fields[token[..at]]=token[(at+1)..];
        }
        string Get(string key)=>fields.TryGetValue(key,out var v)?v:"unknown";
        if(Get("world")!="1"||!long.TryParse(Get("frames"),NumberStyles.None,CultureInfo.InvariantCulture,out long frames)||frames<=0||
            !long.TryParse(Get("elapsed_ms"),NumberStyles.None,CultureInfo.InvariantCulture,out long elapsed)||elapsed<=0)return null;
        if(!int.TryParse(Get("fg_last"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int last))last=-1;
        long? Counter(string key)=>long.TryParse(Get(key),NumberStyles.None,CultureInfo.InvariantCulture,out long n)&&n<=frames?n:null;
        long? accepted=Counter("accepted"),status=Counter("status"),failed=Counter("failed");
        if(accepted==null||status==null||failed==null||accepted.Value+status.Value+failed.Value!=frames)
            accepted=status=failed=null;
        return new(frames,elapsed,Get("requested_console"),Get("console"),Get("requested_dlss"),Get("dlss"),Get("scene"),Get("output"),Get("fg"),last,Get("gpu_pressure")=="1",accepted,status,failed);
    }
    private static string CompareRuntime(string requested,string observed)
    {
        if(requested is "unknown" or "default-or-custom" || observed is "unknown" or "unobserved")return "not verified";
        return requested==observed?"matched":"different";
    }
    private static string SummarizeRuntime(IEnumerable<string> lines)
    {
        long frames=0,elapsed=0,pressureMs=0,samples=0,accepted=0,status=0,failed=0,outcomeMs=0;RuntimeSample? last=null;
        double peakPrivate=0,peakWorking=0;long memorySamples=0;
        var configs=new HashSet<string>(StringComparer.Ordinal);
        foreach(string line in lines){
            var sample=ParseRuntimeSample(line);
            if(sample!=null){
                frames+=sample.Frames;elapsed+=sample.ElapsedMs;samples++;
                if(sample.Pressure)pressureMs+=sample.ElapsedMs;
                if(sample.Accepted is long ok&&sample.Status is long st&&sample.Failed is long bad){accepted+=ok;status+=st;failed+=bad;outcomeMs+=sample.ElapsedMs;}
                last=sample;
                configs.Add(sample.Console+"/"+sample.Dlss+"/"+sample.Scene+"/"+sample.Output+"/"+sample.Fg);
            }
            if(line.Contains("process memory:",StringComparison.Ordinal)){
                var m=Regex.Match(line,@"process memory:\s*(\d+)\s+MB private by the system\s*\((\d+)\s+MB in memory\)");
                if(m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out double priv)&&double.TryParse(m.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out double work)){
                    peakPrivate=Math.Max(peakPrivate,priv);peakWorking=Math.Max(peakWorking,work);memorySamples++;
                }
            }
        }
        if(last==null)return "No valid world runtime samples. Use a compatible Hybrid build and play into the world before exporting. Missing evidence is not a failed setting.";
        var fg=last.Fg=="dlss"&&last.FgLast>=0?$"DLSS SDK last-present count: {last.FgLast}":last.Fg+" (display FPS not measured)";
        return string.Join(Environment.NewLine,
            "HYBRID RUNTIME REPORT — selected log only",
            $"World-marked intervals: {samples}; sampled duration: {TimeSpan.FromMilliseconds(elapsed):hh\\:mm\\:ss}",
            $"Application present-loop rate (includes status/failure): {1000.0*frames/elapsed:F2}/s",
            outcomeMs>0?$"Accepted presents: {accepted} ({1000.0*accepted/outcomeMs:F2}/s), status {status}, failed {failed}; outcome coverage {100.0*outcomeMs/elapsed:F1}%":"Present outcomes unavailable in this log version",
            $"Correlated GPU/host pressure: {100.0*pressureMs/elapsed:F1}% of sampled duration",
            $"Latest console: requested {last.RequestedConsole}; observed {last.Console} ({CompareRuntime(last.RequestedConsole,last.Console)})",
            $"Latest DLSS: requested {last.RequestedDlss}; observed {last.Dlss} ({CompareRuntime(last.RequestedDlss,last.Dlss)})",
            $"Recent successful DLSS scene/output: {last.Scene} / {last.Output}",
            $"Latest FG: {fg}",
            $"Observed runtime configurations: {configs.Count} (mixed configurations are not a controlled benchmark)",
            memorySamples>0?$"Whole-log sampled peaks: private commit {peakPrivate/1024:F2} GiB; working set {peakWorking/1024:F2} GiB":"Memory samples unavailable",
            "RT, texture quality, actual display cadence and latency not verified by this report. World marker is a first-world heuristic, not a scene classifier.",
            "Compare matched route, build, settings and cache state; use PresentMon for displayed FPS, and original frame-time log or CSV for pacing.");
    }
    private async Task InspectRuntimeLog()
    {
        var picker=new OpenFileDialog{InitialDirectory=LogDirectory(),Filter="Engine log (*.log)|*.log|Text files (*.txt)|*.txt",Title="Choose a Hybrid engine session log"};
        if(picker.ShowDialog()!=true)return;
        var path=picker.FileName;
        var report=await Task.Run(()=>SummarizeRuntime(File.ReadLines(path)));
        ShowPage("Logs");Say(report);
    }
    private async Task CaptureBenchmark()
    {
        var profile=Active();var root=RequireRepo(profile);
        if(!IsHybridPath(root)||!SourceHas(root,"scripts/play-foxhound.ps1","'VICTORY_BENCH_CSV'"))
            throw new InvalidOperationException("Update and build a compatible Hybrid engine first.");
        var picker=new SaveFileDialog{Title="Save a new native frame capture",Filter="Frame CSV (*.csv)|*.csv",FileName="hybrid-frames-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",OverwritePrompt=true};
        if(picker.ShowDialog()!=true)return;
        if(File.Exists(picker.FileName))throw new InvalidOperationException("Choose a new CSV file; existing captures are never overwritten.");
        ShowPage("Logs");
        Say("Benchmark capture: play your comparison route, then exit normally. Existing graphics settings and caches are retained.");
        await Play(false,false,picker.FileName);
        if(File.Exists(picker.FileName))Say(await Task.Run(()=>SummarizeFrameCsv(File.ReadLines(picker.FileName))));
        else Say("No frame capture produced; check build and engine log.");
    }
    private sealed record FrameStats(int Count,double DurationMs,double Rate,double Median,double P95,double P99,double Max,int Over50,int Over100);
    private static FrameStats? ReadFrameStats(IEnumerable<string> lines,out string error)
    {
        error="";
        var times=new List<double>();
        long expected=1;bool header=false;
        foreach(var line in lines){
            if(!header){if(line.TrimStart('\uFEFF')!="frame,elapsed_ms,frame_ms,draws"){error="Unsupported frame CSV header.";return null;}header=true;continue;}
            if(string.IsNullOrWhiteSpace(line))continue;
            var f=line.Split(',');
            if(f.Length!=4||!long.TryParse(f[0],NumberStyles.None,CultureInfo.InvariantCulture,out long index)||index!=expected||
                !double.TryParse(f[2],NumberStyles.Float,CultureInfo.InvariantCulture,out double ms)||!double.IsFinite(ms)||ms<=0)
                {error="Invalid or incomplete frame CSV; do not treat as a validated benchmark.";return null;}
            if(times.Count>=2_000_000){error="Capture exceeds two million frames; analyze a smaller capture.";return null;}
            times.Add(ms);expected++;
        }
        if(times.Count<2){error="Not enough frame samples.";return null;}
        // First sample measures start-to-first-present, not present-to-present.
        times.RemoveAt(0);
        var total=times.Sum();
        if(!double.IsFinite(total)||total<=0||total>TimeSpan.MaxValue.TotalMilliseconds){error="Invalid capture duration.";return null;}
        int over50=times.Count(x=>x>50),over100=times.Count(x=>x>100);
        times.Sort();
        double P(double q)=>times[Math.Clamp((int)Math.Ceiling(q*times.Count)-1,0,times.Count-1)];
        return new(times.Count,total,1000*times.Count/total,P(.5),P(.95),P(.99),times[^1],over50,over100);
    }
    private static string SummarizeFrameCsv(IEnumerable<string> lines)
    {
        var s=ReadFrameStats(lines,out string error);
        if(s==null)return error;
        return string.Join(Environment.NewLine,"NATIVE FRAME CAPTURE (all scenes; first sample excluded)",
            $"Intervals: {s.Count}; duration: {TimeSpan.FromMilliseconds(s.DurationMs):hh\\:mm\\:ss}; application present-loop rate: {s.Rate:F2}/s",
            $"Frame times: median {s.Median:F2} ms; p95 {s.P95:F2} ms; p99 {s.P99:F2} ms; max {s.Max:F2} ms",
            $"Intervals >50 ms: {s.Over50}; >100 ms: {s.Over100}",
            "Includes menus/loading/pauses. No displayed FG FPS or latency inferred; compare matched captures and use PresentMon for display cadence.");
    }
    private async Task InspectFrameCsv()
    {
        var picker=new OpenFileDialog{Title="Choose a native frame CSV",Filter="Frame CSV (*.csv)|*.csv"};
        if(picker.ShowDialog()!=true)return;
        string report=await Task.Run(()=>SummarizeFrameCsv(File.ReadLines(picker.FileName)));
        ShowPage("Logs");Say(report);
    }
    private static string CompareCaptures(IReadOnlyList<FrameStats> baseline,IReadOnlyList<FrameStats> candidate)
    {
        if(baseline.Count<3||candidate.Count<3)return "At least three baseline and three candidate captures are required.";
        if(baseline.Concat(candidate).Any(s=>s.DurationMs<60_000))return "Every capture must contain at least 60 seconds of measured intervals.";
        static double Med(IEnumerable<double> input){
            var a=input.OrderBy(v=>v).ToArray();
            return (a[(a.Length-1)/2]+a[a.Length/2])/2;
        }
        static double Change(double b,double c)=>100*(c/b-1);
        double bRate=Med(baseline.Select(s=>s.Rate)),cRate=Med(candidate.Select(s=>s.Rate));
        double rate=Change(bRate,cRate),p95=Change(Med(baseline.Select(s=>s.P95)),Med(candidate.Select(s=>s.P95))),
            p99=Change(Med(baseline.Select(s=>s.P99)),Med(candidate.Select(s=>s.P99)));
        double bNoise=100*(baseline.Max(s=>s.Rate)-baseline.Min(s=>s.Rate))/bRate;
        double cNoise=100*(candidate.Max(s=>s.Rate)-candidate.Min(s=>s.Rate))/cRate;
        double bStall=Med(baseline.Select(s=>60_000.0*s.Over50/s.DurationMs)),cStall=Med(candidate.Select(s=>60_000.0*s.Over50/s.DurationMs));
        bool regression=rate< -3||p95>5||p99>5;
        bool noisy=Math.Max(bNoise,cNoise)>3;
        return string.Join(Environment.NewLine,"COMPARISON — application present intervals only",
            $"Runs: baseline {baseline.Count}; candidate {candidate.Count}",
            $"Median present-loop rate: {bRate:F2}/s → {cRate:F2}/s ({rate:+0.0;-0.0;0.0}%)",
            $"Median run p95 change: {p95:+0.0;-0.0;0.0}%; p99 change: {p99:+0.0;-0.0;0.0}%",
            $"Median >50ms intervals/min: {bStall:F2} → {cStall:F2}",
            $"Across-run rate spread: baseline {bNoise:F1}%; candidate {cNoise:F1}%",
            noisy?"Rate variation exceeds 3%; repeat matched captures.":regression?"Numerical regression threshold exceeded.":"Numerical thresholds not exceeded in these files.",
            "NOT a release pass. Confirm same route, settings, driver, cache condition, power mode and build identity; evaluate visual correctness, OOM, crashes, accepted presents and actual display cadence separately.");
    }
    private async Task CompareBenchmarkCsv()
    {
        string[]? Pick(string title){
            var p=new OpenFileDialog{Title=title,Filter="Frame CSV (*.csv)|*.csv",Multiselect=true};
            return p.ShowDialog()==true?p.FileNames:null;
        }
        var baseline=Pick("Select at least three baseline captures");if(baseline==null)return;
        var candidate=Pick("Select at least three candidate captures");if(candidate==null)return;
        if(baseline.Concat(candidate).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=baseline.Length+candidate.Length)
            throw new InvalidOperationException("Select different capture files for every run.");
        var report=await Task.Run(()=>{
            List<FrameStats> Read(string[] paths){
                var stats=new List<FrameStats>();
                foreach(string path in paths){
                    var s=ReadFrameStats(File.ReadLines(path),out string error);
                    if(s==null)throw new InvalidDataException(Path.GetFileName(path)+": "+error);
                    stats.Add(s);
                }
                return stats;
            }
            return CompareCaptures(Read(baseline),Read(candidate));
        });
        ShowPage("Logs");Say(report);
    }
    private static bool RuntimeReportSelfTest()
    {
        const string a="HYBRID_SAMPLE v=1 world=1 frames=20 elapsed_ms=1000 base_fps=20 requested_console=series-s console=series-s requested_dlss=quality dlss=performance scene=1280x720 output=1920x1080 fg=dlss fg_last=2 gpu_pressure=1";
        const string b="HYBRID_SAMPLE v=1 world=1 frames=60 elapsed_ms=2000 base_fps=30 requested_console=series-s console=series-s requested_dlss=quality dlss=unobserved scene=0x0 output=0x0 fg=fsr fg_last=-1 gpu_pressure=0";
        var frameReport=SummarizeFrameCsv(new[]{"frame,elapsed_ms,frame_ms,draws","1,12,12,3","2,32,20,3","3,112,80,3"});
        if(!frameReport.Contains("Intervals: 2")||!frameReport.Contains("Intervals >50 ms: 1; >100 ms: 0")||
            !SummarizeFrameCsv(new[]{"frame,elapsed_ms,frame_ms,draws","2,12,12,3"}).Contains("Invalid"))return false;
        var baseStats=new FrameStats(3000,60_000,50,20,30,40,100,30,0);
        var slower=baseStats with { Rate=45,P95=36 };
        if(!CompareCaptures(new[]{baseStats,baseStats,baseStats},new[]{slower,slower,slower}).Contains("regression threshold")||
            !CompareCaptures(new[]{baseStats},new[]{slower}).Contains("At least three"))return false;
        var sample=ParseRuntimeSample(a);
        if(sample==null||sample.Frames!=20||sample.FgLast!=2||!sample.Pressure||sample.Accepted!=null)return false;
        if(ParseRuntimeSample(a+" accepted=18 status=1 failed=1")?.Accepted!=18||
           ParseRuntimeSample(a+" accepted=20 status=1 failed=0")?.Accepted!=null)return false;
        if(!SummarizeRuntime(new[]{a+" accepted=18 status=1 failed=1"}).Contains("Accepted presents: 18"))return false;
        if(ParseRuntimeSample(a.Replace("world=1","world=0"))!=null||ParseRuntimeSample(a.Replace("elapsed_ms=1000","elapsed_ms=0"))!=null)return false;
        if(CompareRuntime("quality","performance")!="different"||CompareRuntime("off","unobserved")!="not verified")return false;
        string report=SummarizeRuntime(new[]{a,b});
        return report.Contains("FSR",StringComparison.OrdinalIgnoreCase)&&report.Contains("display FPS not measured")&&report.Contains("not verified")&&SummarizeRuntime(Array.Empty<string>()).Contains("No valid");
    }
}
