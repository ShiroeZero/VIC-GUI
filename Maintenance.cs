using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace VicGui;
public sealed partial class MainWindow
{
    private readonly TextBlock settingsLocation=new(){TextWrapping=TextWrapping.Wrap},maintenanceInfo=new(){TextWrapping=TextWrapping.Wrap};
    private Expander hybridFold=null!;
    private string displayedArtwork="";
    private readonly Dictionary<string,ComboBox> f1Controls=new();
    private readonly Dictionary<string,string?> f1Original=new();
    private sealed record F1Spec(string Group,string Key,string Label,string Help,string[] Values,string[] Labels);
    private sealed record F1Choice(string Label,string? Value);
    private static F1Spec Spec(string group,string key,string label,string help,params string[] pairs)=>new(group,key,label,help,pairs.Where((_,i)=>i%2==0).ToArray(),pairs.Where((_,i)=>i%2==1).ToArray());
    // Source: current NVIDIA v2026.11.29.01, Hybrid a25f12a, menu.rs.
    private static readonly F1Spec[] F1Specs={
        Spec("Diagnostics","VICTORY_ADVISOR","WHAT LIMITS FPS (F2)","Estimated bottleneck overlay; F2 toggles it.","0","OFF","1","ON"),
        Spec("Display & input","VICTORY_MENU_FG_TYPE","FRAME GEN TYPE","FSR 3 requires SDK and DLSS. FSR 4 is not accepted by this launcher.","auto","AUTO","dlss","DLSS","fsr","FSR 3 (OLDER CARDS)"),
        Spec("Display & input","VICTORY_MOVIE_GATE","FRAME GEN PAUSED IN MOVIES","May pause FG in gameplay too.","","OFF","1","ON"),
        Spec("Diagnostics","VICTORY_FPS_LINE","FPS AT THE TOP","Uses the engine's F1 value. Leave unchanged unless testing.","1","ON","0","OFF"),
        Spec("Diagnostics","VICTORY_PANEL","STATS PANEL (F3)","Uses the engine's F1 value. Leave unchanged unless testing.","0","OFF","1","ON"),
        Spec("Display & input","VICTORY_FULLSCREEN","FULLSCREEN (NO BORDER)","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Display & input","VICTORY_CONTROLS","CONTROLS","Choose gamepad for controller mode.","","AUTO","keyboard","KEYBOARD","gamepad","GAMEPAD","dualsense","DUALSENSE (NATIVE)"),
        Spec("Display & input","VICTORY_MOUSE_CAPTURE","MOUSE CAPTURE","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Display & input","VICTORY_MNK","MOUSE AND KEYBOARD","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Display & input","VICTORY_VEHICLE_AUTO_CENTER","VEHICLE AUTO-CENTER","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Display & input","VICTORY_IME_ENGLISH","ENGLISH KEYBOARD","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Lighting & materials","VICTORY_AMBIENT","LIGHT ESTIMATE","Uses the engine's F1 value. Leave unchanged unless testing.","0.8","0.8","1","1","0.5","0.5","","OFF"),
        Spec("Lighting & materials","VICTORY_SHADOW_LIFT","GRAY SHADOW LIFT","Changes contrast by brightening dark pixels.","0","0% (OFF)","0.03","10%","0.06","20%","0.09","30%","0.12","40%","0.15","50%","0.18","60%","0.21","70%","0.24","80%","0.27","90%","0.3","100% (MAX)"),
        Spec("Lighting & materials","VICTORY_PROBE_NEUTRAL","NEUTRAL PROBE LIGHT","Uses the engine's F1 value. Leave unchanged unless testing.","0.3","ON","0","OFF"),
        Spec("Lighting & materials","VICTORY_AMBIENT_AIR","FOG CAP","Uses the engine's F1 value. Leave unchanged unless testing.","1","1","1.5","1.5","2","2","","NONE"),
        Spec("Lighting & materials","VICTORY_LEAVE_OUT","FACE RELOCATION AND HEAT HAZE","Running these passes may smear or slow rendering.","02384a60fda6f2d0,731a39171b568298","LEFT OUT","","RUN (SLOWER, SMEARS)"),
        Spec("Performance (advanced)","VICTORY_EARLY_DEPTH","EARLY DEPTH TEST","Uses the engine's F1 value. Leave unchanged unless testing.","1","ON","","OFF"),
        Spec("Performance (advanced)","VICTORY_WC_NO_BACK","SKIP BIG COPY-BACKS","Uses the engine's F1 value. Leave unchanged unless testing.","1","ON","","OFF"),
        Spec("Performance (advanced)","VICTORY_SOFT_VIEWS","SOFT VIEWS (NO CUT FREEZES)","Uses the engine's F1 value. Leave unchanged unless testing.","copies","ON","","OFF"),
        Spec("Performance (advanced)","VICTORY_TEXTURE_NO_WAIT","TEXTURE NO WAIT","Can reduce waits, but textures may be incomplete temporarily.","1","ON","","OFF"),
        Spec("Performance (advanced)","VICTORY_PAINTED_EVERY","REPAINTED TEXTURES","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","EVERY FRAME","4","EVERY 4 FRAMES"),
        Spec("Performance (advanced)","VICTORY_RELAY","RELAY (SPEED, TRIANGLES)","Experimental submission/landing policy.","2","2","1","1","0","OFF"),
        Spec("Performance (advanced)","VICTORY_CARD_STEPS","CARD STEPS","Uses the engine's F1 value. Leave unchanged unless testing.","2","2","1","1","0","OFF"),
        Spec("Performance (advanced)","VICTORY_PLACED_FILLS","CONSTANTS AFTER PLACED COPIES","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Performance (advanced)","VICTORY_NARROW_BARRIERS","NARROW GPU BARRIERS","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Performance (advanced)","VICTORY_INDIRECT_BATCH","INDIRECT BATCH","Uses the engine's F1 value. Leave unchanged unless testing.","2","2","1","1","0","OFF"),
        Spec("Performance (advanced)","VICTORY_CARD_BUFFERS_MIN_KB","CARD COMPARES FROM (KB)","Uses the engine's F1 value. Leave unchanged unless testing.","64","64","1024","1024"),
        Spec("Performance (advanced)","VICTORY_PORT_CONSTANTS","CONSTANTS HEAP IN PLACE","Uses the engine's F1 value. Leave unchanged unless testing.","","OFF","1","ON"),
        Spec("Performance (advanced)","VICTORY_JOIN_PARTS","JOIN PARTS","Independent of Thin Lists.","8","8","","1 (OFF)"),
        Spec("Performance (advanced)","VICTORY_ASYNC_SUBMIT","ASYNC SUBMIT (FRAME GEN WITHOUT THIN)","Allows async submission, including FG without Thin Lists.","","OFF","1","ON"),
        Spec("Display & input","VICTORY_MENU_RES","SERIES X PICTURE","Only for Series X. Series S follows DLSS.","1440","2560 × 1440","1080to1440","1080p to 1440p","4k","3840 × 2160"),
        Spec("Display & input","VICTORY_PROMPTS","BUTTON PROMPTS","Xbox-style prompts for gamepad; separate from input mode.","","AUTO","gamepad","GAMEPAD","keyboard","KEYBOARD"),
        Spec("Memory & recovery","VICTORY_TEXTURE_ROOM_PERCENT","TEXTURE ROOM","Automatic is recommended on 8 GB with FG.","80","80%","76","76%","72","72%","86","86%"),
        Spec("Memory & recovery","VICTORY_KEEP_SHOWN","KEEP SHOWN TEXTURES","Checked compares first/last bytes; may reduce incorrect material noise.","checked","CHECKED","0","NEVER","1","SAME KIND","2","SAME DIMENSION"),
        Spec("Memory & recovery","VICTORY_SLOT_EVICT","SLOT EVICTION","Reclaim eligible cold resources.","1","ON","0","OFF"),
        Spec("Memory & recovery","VICTORY_HYBRID_ADAPTIVE_COMPILE","ADAPTIVE COMPILE (HYBRID)","Protect memory during shader compilation.","1","ON","0","OFF"),
        Spec("Memory & recovery","VICTORY_HYBRID_INTEGRATED_PRESSURE","INTEGRATED PRESSURE (HYBRID)","Coordinates optional catch-up and compile admission when host RAM and GPU budgets are tight.","1","ON","0","OFF"),
        Spec("Memory & recovery","VICTORY_HYBRID_VRAM_GUARD","VRAM GUARD (HYBRID)","Restrict new streamed texture growth; requires compatible engine source.","1","ON","0","OFF"),
    };
    private void Hint(Panel p,string message)=>p.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,Foreground=B("#A9B3C4"),Margin=new Thickness(0,4,0,10),FontSize=12});
    private Expander Fold(string title,FrameworkElement body)=>new(){Header=title,Content=body,Foreground=Foreground,Margin=new Thickness(0,10,0,5),Padding=new Thickness(0,8,0,0)};
    private void BuildF1Editor(Panel p)
    {
        foreach(var group in F1Specs.GroupBy(x=>x.Group).OrderBy(x=>x.Key switch{"Display & input"=>0,"Lighting & materials"=>1,"Performance (advanced)"=>2,"Memory & recovery"=>3,_=>4})){
            var body=new StackPanel{Margin=new Thickness(12,4,0,8)};
            foreach(var spec in group){
                var row=new StackPanel();
                var combo=new ComboBox{DisplayMemberPath="Label"};
                Combo(row,spec.Label,combo,Array.Empty<string>());Hint(row,spec.Help);
                body.Children.Add(row);f1Controls.Add(spec.Key,combo);
            }
            p.Children.Add(Fold(group.Key,body));
        }
    }
    private static Dictionary<string,string> ReadF1Values(string path)
    {
        var values=new Dictionary<string,string>(StringComparer.Ordinal);
        if(File.Exists(path))foreach(var line in File.ReadLines(path)){
            var m=Regex.Match(line,@"^\s*(VICTORY_[A-Z0-9_]+)\s*=(.*)$");
            if(m.Success)values[m.Groups[1].Value]=m.Groups[2].Value.Trim();
        }
        return values;
    }
    private static bool SourceHas(string dir,string path,string key)
    {
        try{return File.Exists(Path.Combine(dir,path))&&File.ReadAllText(Path.Combine(dir,path)).Contains(key,StringComparison.Ordinal);}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    private void LoadF1Editor(Profile p)
    {
        var compatible=SupportsNvidiaCurrent(p.Repository);
        var saved=string.IsNullOrWhiteSpace(p.Repository)?new Dictionary<string,string>():ReadF1Values(SettingsPath(p));
        f1Original.Clear();
        foreach(var spec in F1Specs){
            var combo=f1Controls[spec.Key];
            bool supported=compatible;
            if(spec.Key=="VICTORY_HYBRID_ADAPTIVE_COMPILE")supported=compatible&&IsHybridPath(p.Repository)&&SourceHas(p.Repository,"crates/victory-gpu/src/compilemem.rs",spec.Key);
            if(spec.Key=="VICTORY_HYBRID_INTEGRATED_PRESSURE")supported=compatible&&IsHybridPath(p.Repository)&&SourceHas(p.Repository,"crates/victory-gpu/src/residency.rs",spec.Key);
            if(spec.Key=="VICTORY_HYBRID_VRAM_GUARD")supported=compatible&&IsHybridPath(p.Repository)&&SourceHas(p.Repository,"crates/victory-gpu/src/resource.rs",spec.Key);
            ((FrameworkElement)combo.Parent).Visibility=supported?Visibility.Visible:Visibility.Collapsed;
            var options=new List<F1Choice>{new("Launcher default (no override)",null)};
            options.AddRange(spec.Values.Select((v,i)=>new F1Choice(spec.Labels[i],v)));
            string? original=saved.TryGetValue(spec.Key,out var v)?v:null;
            if(original!=null&&!options.Any(x=>x.Value==original))options.Add(new("Saved custom value: "+original,original));
            combo.ItemsSource=options;combo.SelectedItem=options.First(x=>x.Value==original);f1Original[spec.Key]=original;
        }
    }
    private void ReloadGraphics(){var p=Active();ReadSettings(p);LoadGraphics(p);}
    private void SaveGraphics()
    {
        var p=Active();
        if(GameRunning(p))throw new InvalidOperationException("Close the game/build before saving settings.");
        PersistCurrent();
        var changes=new Dictionary<string,string>();var remove=new HashSet<string>();
        foreach(var (key,combo) in f1Controls){
            if(((FrameworkElement)combo.Parent).Visibility==Visibility.Collapsed||combo.SelectedItem is not F1Choice choice||choice.Value==f1Original[key])continue;
            if(choice.Value==null)remove.Add(key);else changes[key]=choice.Value;
        }
        ApplySettings(p,changes.Count==0?null:changes,remove);
        ReloadGraphics();SaveStore();RefreshDashboard();Say("Graphics and F1 settings saved.");
    }
    private static int RemoveProfileEntry(Store state,int index)
    {
        if(index<0||index>=state.Profiles.Count||state.Profiles.Count<=1)throw new InvalidOperationException("Keep at least one profile; add another first.");
        state.Profiles.RemoveAt(index);
        return Math.Min(index,state.Profiles.Count-1);
    }
    private void RemoveProfile()
    {
        if(busy||GameRunning(Active()))throw new InvalidOperationException("Close the game/build before removing a profile.");
        if(store.Profiles.Count<=1)throw new InvalidOperationException("Keep at least one profile. Add another first.");
        if(MessageBox.Show("Remove only this launcher entry?\n\n"+ProfileLabel(Active())+"\n\nEngine, game, cache, saves and SDK will NOT be deleted.","Remove profile",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        PersistCurrent();File.Copy(StatePath,StatePath+".before-remove-"+Guid.NewGuid().ToString("N"),false);
        int next=RemoveProfileEntry(store,current);current=-1;RefreshProfiles(next);Say("Profile entry removed; all files retained.");
    }
    private static string EngineHome()=>Environment.GetEnvironmentVariable("VICTORY_HOME") is string h&&!string.IsNullOrWhiteSpace(h)?Path.GetFullPath(h):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"victory");
    private static string LogDirectory()=>Path.Combine(EngineHome(),"logs");
    private static string CacheDirectory(Profile p)=>IsHybridPath(p.Repository)?Path.Combine(Path.GetFullPath(p.Repository)+"-data","cache"):Environment.GetEnvironmentVariable("VICTORY_CACHE_DIR")??Path.Combine(EngineHome(),"cache");
    private static string DataDirectory(Profile p)=>IsHybridPath(p.Repository)?Path.Combine(Path.GetFullPath(p.Repository)+"-data","data"):Environment.GetEnvironmentVariable("VICTORY_DATA_DIR")??Path.Combine(EngineHome(),"data");
    private static void BackupSettings(string path)=>File.Copy(path,path+".bak-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")[..8],false);
    private void RestoreSettingsBackup()
    {
        var p=Active();RequireRepo(p);if(GameRunning(p))throw new InvalidOperationException("Close the game/build before restoring settings.");
        var path=SettingsPath(p);var folder=Path.GetDirectoryName(path)!;
        var picker=new OpenFileDialog{InitialDirectory=folder,Filter="Settings backups|victory-settings.txt.bak-*",Title="Select an active-profile settings backup"};
        if(picker.ShowDialog()!=true)return;
        if(!string.Equals(Path.GetFullPath(Path.GetDirectoryName(picker.FileName)!),Path.GetFullPath(folder),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(picker.FileName).StartsWith("victory-settings.txt.bak-",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Choose a backup from the active settings folder.");
        if(MessageBox.Show("Restore this settings backup?\n"+picker.FileName+"\nCurrent settings are backed up first.","Restore settings",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(File.Exists(path))BackupSettings(path);
        var temp=path+".vicgui.restore";File.Copy(picker.FileName,temp,true);File.Move(temp,path,true);
        ReloadGraphics();SaveStore();RefreshDashboard();Say("Settings backup restored.");
    }
    private void ExportGameLog()
    {
        var picker=new OpenFileDialog{InitialDirectory=LogDirectory(),Filter="Engine log (*.log)|*.log",Title="Choose full engine log (close game for complete session)"};
        if(picker.ShowDialog()!=true)return;
        var save=new SaveFileDialog{FileName=Path.GetFileName(picker.FileName),Filter="Log file (*.log)|*.log",OverwritePrompt=true};
        if(save.ShowDialog()!=true)return;
        if(string.Equals(Path.GetFullPath(picker.FileName),Path.GetFullPath(save.FileName),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Choose a different destination.");
        File.Copy(picker.FileName,save.FileName,true);Say("Full log copied locally: "+save.FileName);
    }
    private async Task InspectRepo()
    {
        var dir=RequireRepo(Active());
        Say("Repository root: "+await Git(dir,"rev-parse","--show-toplevel"));
        Say("Branch: "+await Git(dir,"branch","--show-current"));
        Say("Source commit: "+await Git(dir,"rev-parse","HEAD"));
        Say("Tracked status: "+await Git(dir,"status","--porcelain","--untracked-files=no"));
        Say("Executable exists: "+File.Exists(Path.Combine(dir,"target","release","victory.exe")));
        ShowPage("Logs");status.Text="Inspection complete; no engine files modified";
    }
    private StackPanel BuildMaintenance()
    {
        var panel=new StackPanel();Section(panel,"MAINTENANCE");panel.Children.Add(maintenanceInfo);
        Section(panel,"ENGINE UPDATE & BUILD");var build=new WrapPanel();panel.Children.Add(build);
        BtnAsync(build,"Check update only",Check);
        BtnAsync(build,"Update & build",async()=>{ShowPage("Logs");await Update();},true);
        BtnAsync(build,"Build current source",async()=>{ShowPage("Logs");await BuildOnly();});
        BtnAsync(build,"Inspect local repository",InspectRepo);
        panel.Children.Add(nativeCpu);Hint(panel,"Native CPU is optional, affects only the next build on this PC. Updates never force-reset tracked changes.");
        Section(panel,"SHADERS & PIPELINES");var shader=new WrapPanel();panel.Children.Add(shader);
        BtnAsync(shader,"Warm used pipelines (no game)",async()=>{
            if(MessageBox.Show("Warm only previously recorded pipelines? The game will not start.","Warm used",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            ShowPage("Logs");await Play(false,true);
        });
        BtnAsync(shader,"Full preload then play",async()=>{
            if(MessageBox.Show("Prepare all shaders then play? This can use substantial time and memory.","Full preload",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            ShowPage("Logs");await Play(true);
        });
        Hint(panel,"Warm Used is optional after exploring a new area. Full preload is not required. Neither clears your cache.");
        Section(panel,"FILES & DIAGNOSTICS");var files=new WrapPanel();panel.Children.Add(files);
        Btn(files,"Open engine",()=>OpenDir(RequireRepo(Active())));
        Btn(files,"Open settings folder",()=>{RequireRepo(Active());OpenDir(Path.GetDirectoryName(SettingsPath(Active()))!);});
        Btn(files,"Open logs",()=>OpenDir(LogDirectory()));
        Btn(files,"Open cache",()=>{RequireRepo(Active());OpenDir(CacheDirectory(Active()));});
        Btn(files,"Open data",()=>{RequireRepo(Active());OpenDir(DataDirectory(Active()));});
        Btn(files,"Export full game log",ExportGameLog);
        Btn(files,"Copy settings report",CopyNvidiaSettings);
        BtnAsync(files,"Inspect runtime & benchmark log",InspectRuntimeLog);
        BtnAsync(files,"Play & capture benchmark CSV",CaptureBenchmark);
        BtnAsync(files,"Analyze benchmark CSV",InspectFrameCsv);
        BtnAsync(files,"Compare baseline & candidate (3+ runs)",CompareBenchmarkCsv);
        Btn(files,"Restore settings backup",RestoreSettingsBackup);
        Hint(panel,"Export copies a selected on-disk log without truncation or upload. Restore touches only victory-settings.txt. No cache, save, SDK or repository deletion.");
        return panel;
    }
    private static bool MaintenanceSelfTest(string dir)
    {
        if(!RuntimeReportSelfTest())return false;
        var file=Path.Combine(dir,"profile-removal-sentinel");File.WriteAllText(file,"keep");
        var a=new Profile{Repository=dir};var b=new Profile{Repository=dir+"-other"};
        var st=new Store{Profiles=new(){a,b}};
        if(RemoveProfileEntry(st,0)!=0||st.Profiles[0]!=b||File.ReadAllText(file)!="keep")return false;
        try{RemoveProfileEntry(st,0);return false;}catch(InvalidOperationException){}
        if(F1Specs.Select(x=>x.Key).Distinct().Count()!=F1Specs.Length||F1Specs.Any(x=>x.Values.Length!=x.Labels.Length))return false;
        var cfg=Path.Combine(dir,"f1-test.txt");File.WriteAllText(cfg,"VICTORY_WATER_LIGHT=\nVICTORY_JOIN_PARTS=8\nVICTORY_CUSTOM=keep\n");
        var vals=ReadF1Values(cfg);BackupSettings(cfg);
        return vals["VICTORY_WATER_LIGHT"]==""&&vals["VICTORY_JOIN_PARTS"]=="8"&&vals["VICTORY_CUSTOM"]=="keep"&&Directory.GetFiles(dir,"f1-test.txt.bak-*").Length==1;
    }
}
