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
    private sealed record RuntimeSample(long Frames,long ElapsedMs,string RequestedConsole,string Console,string RequestedDlss,string Dlss,string Scene,string Output,string Fg,int FgLast,bool Pressure);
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
        return new(frames,elapsed,Get("requested_console"),Get("console"),Get("requested_dlss"),Get("dlss"),Get("scene"),Get("output"),Get("fg"),last,Get("gpu_pressure")=="1");
    }
    private static string CompareRuntime(string requested,string observed)
    {
        if(requested is "unknown" or "default-or-custom" || observed is "unknown" or "unobserved")return "not verified";
        return requested==observed?"matched":"different";
    }
    private static string SummarizeRuntime(IEnumerable<string> lines)
    {
        long frames=0,elapsed=0,pressureMs=0,samples=0;RuntimeSample? last=null;
        double peakPrivate=0,peakWorking=0;long memorySamples=0;
        var configs=new HashSet<string>(StringComparer.Ordinal);
        foreach(string line in lines){
            var sample=ParseRuntimeSample(line);
            if(sample!=null){
                frames+=sample.Frames;elapsed+=sample.ElapsedMs;samples++;
                if(sample.Pressure)pressureMs+=sample.ElapsedMs;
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
            $"Measured base FPS (total frames / total sampled time): {1000.0*frames/elapsed:F2}",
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
    private static bool RuntimeReportSelfTest()
    {
        const string a="HYBRID_SAMPLE v=1 world=1 frames=20 elapsed_ms=1000 base_fps=20 requested_console=series-s console=series-s requested_dlss=quality dlss=performance scene=1280x720 output=1920x1080 fg=dlss fg_last=2 gpu_pressure=1";
        const string b="HYBRID_SAMPLE v=1 world=1 frames=60 elapsed_ms=2000 base_fps=30 requested_console=series-s console=series-s requested_dlss=quality dlss=unobserved scene=0x0 output=0x0 fg=fsr fg_last=-1 gpu_pressure=0";
        var sample=ParseRuntimeSample(a);
        if(sample==null||sample.Frames!=20||sample.FgLast!=2||!sample.Pressure)return false;
        if(ParseRuntimeSample(a.Replace("world=1","world=0"))!=null||ParseRuntimeSample(a.Replace("elapsed_ms=1000","elapsed_ms=0"))!=null)return false;
        if(CompareRuntime("quality","performance")!="different"||CompareRuntime("off","unobserved")!="not verified")return false;
        string report=SummarizeRuntime(new[]{a,b});
        return report.Contains("FSR",StringComparison.OrdinalIgnoreCase)&&report.Contains("display FPS not measured")&&report.Contains("not verified")&&SummarizeRuntime(Array.Empty<string>()).Contains("No valid");
    }
}
