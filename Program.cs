using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace VicGui;

public sealed class Profile
{
    public string Name { get; set; } = "VIctory-NVIDIA";
    public string Repository { get; set; } = "";
    public string Game { get; set; } = "";
    public string ConsoleMode { get; set; } = "series-s";
    public string Dlss { get; set; } = "balanced";
    public string Fg { get; set; } = "2";
    public string Fps { get; set; } = "1000";
    public bool RayTracing { get; set; }
    public bool WaterLight { get; set; }
    public bool Reflection { get; set; } = true;
    public bool Thin { get; set; } = true;
}
public sealed class Store
{
    public List<Profile> Profiles { get; set; } = new();
    public int Selected { get; set; }
}
public static class Program
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());
}
public sealed class MainWindow : Window
{
    private readonly string stateDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VIC-GUI");
    private string StatePath => Path.Combine(stateDir, "profiles.json");
    private Store store = new();
    private readonly ComboBox profiles = new(), console = new(), dlss = new(), fg = new(), fps = new();
    private readonly TextBox name = new(), repo = new(), game = new(), log = new();
    private readonly CheckBox rt = new(){Content="Ray tracing (experimental)"}, water = new(){Content="Water light"}, reflection = new(){Content="Reflection estimate"}, thin = new(){Content="Thin lists"};
    private readonly TextBlock status = new(){Text="Ready"};
    private readonly List<Control> locked = new();
    private bool busy, loading;
    private int current = -1;
    private static SolidColorBrush B(string color) => (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    public MainWindow()
    {
        Title = "VIC-GUI | VIctory Launcher";
        Width=1100; Height=760; MinWidth=800; MinHeight=550;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=B("#111720"); Foreground=B("#E7EDF5");
        FontFamily=new FontFamily("Segoe UI"); FontSize=14;
        Closing += (_,e) => { if(busy){e.Cancel=true; MessageBox.Show("Close the game or wait for the running operation before closing VIC-GUI.");} };
        var root = new DockPanel {Margin=new Thickness(22)};
        Content=root;
        var header=new StackPanel{Margin=new Thickness(0,0,0,18)};
        header.Children.Add(new TextBlock{Text="VIC / GUI",FontSize=30,FontWeight=FontWeights.Bold,Foreground=B("#77AEFF")});
        header.Children.Add(new TextBlock{Text="VICTORY LAUNCHER    /    v0.1.0    /    Windows",Foreground=B("#98A8BC")});
        DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
        var footer=new Border{Background=B("#1C2735"),Padding=new Thickness(10),CornerRadius=new CornerRadius(6),Child=status,Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var grid=new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.15,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.Children.Add(grid);
        var left=new StackPanel{Margin=new Thickness(0,0,14,0)};
        var scroll=new ScrollViewer{Content=left,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        grid.Children.Add(scroll);
        var right=new DockPanel{LastChildFill=true};Grid.SetColumn(right,1);grid.Children.Add(right);
        var h=new TextBlock{Text="ACTIVITY LOG",FontWeight=FontWeights.Bold,Foreground=B("#98A8BC"),Margin=new Thickness(0,0,0,10)};
        DockPanel.SetDock(h,Dock.Top);right.Children.Add(h);
        log.IsReadOnly=true;log.AcceptsReturn=true;log.TextWrapping=TextWrapping.Wrap;log.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        log.Background=B("#0C1118");log.Foreground=B("#D3DEEA");log.BorderBrush=B("#2C394B");log.FontFamily=new FontFamily("Consolas");log.FontSize=12;
        right.Children.Add(log);
        Section(left,"INSTALLATION");
        Combo(left,"Active profile",profiles,Array.Empty<string>());
        var row=new WrapPanel();left.Children.Add(row);
        Btn(row,"New profile",()=>{PersistCurrent();store.Profiles.Add(new Profile{Name="New profile"});RefreshProfiles(store.Profiles.Count-1);});
        Btn(row,"Save profile",()=>{PersistCurrent();RefreshProfiles(current);Say("Profile saved.");});
        Field(left,"Profile name",name);
        Field(left,"Repository folder",repo,()=>{var d=new OpenFolderDialog{Title="Select the existing VIctory clone"};if(d.ShowDialog()==true)repo.Text=d.FolderName;});
        Field(left,"Game executable",game,()=>{var d=new OpenFileDialog{Filter="Executable (*.exe)|*.exe",Title="Select your title executable"};if(d.ShowDialog()==true)game.Text=d.FileName;});
        Section(left,"GRAPHICS");
        Combo(left,"Console",console,new[]{"series-s","series-x"});
        Combo(left,"DLSS",dlss,new[]{"quality","balanced","performance","dlaa","off"});
        Combo(left,"Frame generation",fg,new[]{"0","2"});
        Combo(left,"FPS cap",fps,new[]{"1000","120","60","30"});
        foreach(var c in new[]{rt,water,reflection,thin}){c.Foreground=Foreground;c.Margin=new Thickness(0,3,0,3);left.Children.Add(c);locked.Add(c);}
        var presets=new WrapPanel();left.Children.Add(presets);
        Btn(presets,"Balanced",()=>Preset("quality","2"));
        Btn(presets,"Fast",()=>Preset("performance","2"));
        Btn(presets,"Low VRAM",()=>Preset("balanced","0"));
        Btn(presets,"Save settings",()=>{PersistCurrent();ApplySettings(Active());Say("F1 settings saved.");});
        Section(left,"PLAY & MAINTENANCE");
        BtnAsync(left,"PLAY GAME",()=>Play(false),true);
        var actions=new WrapPanel();left.Children.Add(actions);
        BtnAsync(actions,"Preload & play",()=>Play(true));
        BtnAsync(actions,"Check update",Check);
        BtnAsync(actions,"Update & build",Update);
        BtnAsync(actions,"Build only",BuildOnly);
        Btn(actions,"Open repository",()=>OpenDir(RequireRepo(Active())));
        Btn(actions,"Open game logs",()=>OpenDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"victory","logs")));
        profiles.SelectionChanged+=(_,_)=>{if(loading)return;try{int i=profiles.SelectedIndex;if(i<0)return;PersistCurrent();LoadProfile(i);}catch(Exception ex){Error(ex);}};
        try{if(File.Exists(StatePath))store=JsonSerializer.Deserialize<Store>(File.ReadAllText(StatePath))??new();}catch(Exception ex){Say("Profile load failed: "+ex.Message);}
        if(store.Profiles.Count==0)store.Profiles.Add(new Profile());
        RefreshProfiles(Math.Clamp(store.Selected,0,store.Profiles.Count-1));
    }
    private void Section(Panel p,string text)=>p.Children.Add(new TextBlock{Text=text,FontWeight=FontWeights.Bold,Foreground=B("#98A8BC"),Margin=new Thickness(0,16,0,8)});
    private void Label(Panel p,string text)=>p.Children.Add(new TextBlock{Text=text,Margin=new Thickness(0,4,0,4)});
    private void Field(Panel p,string label,TextBox t,Action? browse=null)
    {
        Label(p,label);
        var row=new DockPanel{Margin=new Thickness(0,0,0,5)};p.Children.Add(row);
        if(browse!=null){var button=MakeButton("Browse",false);button.Click+=(_,_)=>Safe(browse);DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);}
        t.Padding=new Thickness(7);t.Background=B("#202B39");t.Foreground=Foreground;t.BorderBrush=B("#40526A");row.Children.Add(t);locked.Add(t);
    }
    private void Combo(Panel p,string label,ComboBox c,string[] values)
    {
        Label(p,label);c.ItemsSource=values;c.Margin=new Thickness(0,0,0,5);c.Padding=new Thickness(5);p.Children.Add(c);locked.Add(c);
    }
    private Button MakeButton(string label,bool primary)
    {
        var b=new Button{Content=label,Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,0,6,6),Foreground=B("#FFFFFF"),Background=B(primary?"#245BD1":"#34465D"),BorderThickness=new Thickness(0),FontWeight=primary?FontWeights.Bold:FontWeights.Normal};
        locked.Add(b);return b;
    }
    private void Btn(Panel p,string label,Action action){var b=MakeButton(label,false);b.Click+=(_,_)=>Safe(action);p.Children.Add(b);}
    private void BtnAsync(Panel p,string label,Func<Task> action,bool primary=false){var b=MakeButton(label,primary);b.Click+=async(_,_)=>await Execute(action);p.Children.Add(b);}
    private void Safe(Action a){try{a();}catch(Exception ex){Error(ex);}}
    private void Error(Exception ex){Say("ERROR: "+ex.Message);MessageBox.Show(ex.Message,"VIC-GUI",MessageBoxButton.OK,MessageBoxImage.Warning);}
    private void Say(string message){log.AppendText("["+DateTime.Now.ToString("HH:mm:ss")+"] "+message+Environment.NewLine);log.ScrollToEnd();}
    private Profile Active()=>current>=0&&current<store.Profiles.Count?store.Profiles[current]:throw new InvalidOperationException("Choose a profile.");
    private static string Choice(ComboBox c,string fallback)=>c.SelectedItem as string??fallback;
    private void Preset(string d,string f){console.SelectedItem="series-s";dlss.SelectedItem=d;fg.SelectedItem=f;fps.SelectedItem="1000";rt.IsChecked=false;water.IsChecked=false;reflection.IsChecked=true;thin.IsChecked=true;}
    private void PersistCurrent()
    {
        if(current<0)return;
        var p=Active();p.Name=string.IsNullOrWhiteSpace(name.Text)?"Profile":name.Text.Trim();p.Repository=repo.Text.Trim();p.Game=game.Text.Trim();
        p.ConsoleMode=Choice(console,"series-s");p.Dlss=Choice(dlss,"balanced");p.Fg=Choice(fg,"2");p.Fps=Choice(fps,"1000");
        p.RayTracing=rt.IsChecked==true;p.WaterLight=water.IsChecked==true;p.Reflection=reflection.IsChecked==true;p.Thin=thin.IsChecked==true;
        SaveStore();
    }
    private void SaveStore()
    {
        Directory.CreateDirectory(stateDir);store.Selected=Math.Max(0,current);
        var tmp=StatePath+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(store,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,StatePath,true);
    }
    private void RefreshProfiles(int index)
    {
        loading=true;profiles.ItemsSource=store.Profiles.Select(p=>p.Name).ToArray();profiles.SelectedIndex=index;loading=false;LoadProfile(index);
    }
    private void LoadProfile(int index)
    {
        current=index;var p=Active();name.Text=p.Name;repo.Text=p.Repository;game.Text=p.Game;
        console.SelectedItem=p.ConsoleMode;dlss.SelectedItem=p.Dlss;fg.SelectedItem=p.Fg;fps.SelectedItem=p.Fps;
        rt.IsChecked=p.RayTracing;water.IsChecked=p.WaterLight;reflection.IsChecked=p.Reflection;thin.IsChecked=p.Thin;SaveStore();
    }
    private static string RequireRepo(Profile p)
    {
        if(string.IsNullOrWhiteSpace(p.Repository)||!Directory.Exists(p.Repository))throw new InvalidOperationException("Select an existing repository folder.");
        return Path.GetFullPath(p.Repository);
    }
    private static string RequireScript(Profile p)
    {
        var dir=RequireRepo(p);var script=Path.Combine(dir,"scripts","play-nvidia.ps1");
        if(!File.Exists(script))throw new InvalidOperationException("This fork has no scripts/play-nvidia.ps1. Only compatible launchers are supported.");
        return script;
    }
    private void ApplySettings(Profile p)
    {
        RequireScript(p);var path=Path.Combine(RequireRepo(p),"victory-settings.txt");
        var values=new Dictionary<string,string>{
            ["VICTORY_MENU_CONSOLE"]=p.ConsoleMode,["VICTORY_MENU_DLSS"]=p.Dlss,["VICTORY_MENU_FRAMEGEN"]=p.Fg,
            ["VICTORY_MENU_FG_TYPE"]="dlss",["VICTORY_MENU_FPS"]=p.Fps,["VICTORY_MENU_S_RES"]=p.Dlss switch{"quality"=>"720","balanced"=>"626","performance"=>"540","dlaa"=>"1080",_=>"720"},
            ["VICTORY_BVH_BUILDER"]=p.RayTracing?"1":"",["VICTORY_WATER_LIGHT"]=p.WaterLight?"":"0",
            ["VICTORY_AMBIENT_SPECULAR"]=p.Reflection?"1":"",["VICTORY_THIN"]=p.Thin?"1":"",
            ["VICTORY_JOIN_PARTS"]=p.Thin?"8":""
        };
        var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
        lines.RemoveAll(line=>{var m=Regex.Match(line,@"^\s*(VICTORY_[A-Z0-9_]+)\s*=");return m.Success&&values.ContainsKey(m.Groups[1].Value);});
        lines.AddRange(values.Select(kv=>kv.Key+"="+kv.Value));
        if(File.Exists(path))File.Copy(path,path+".bak-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"),false);
        var tmp=path+".vicgui.tmp";File.WriteAllLines(tmp,lines,new UTF8Encoding(false));File.Move(tmp,path,true);
    }
    private async Task Execute(Func<Task> action)
    {
        if(busy)return;busy=true;foreach(var c in locked)c.IsEnabled=false;status.Text="Working...";
        try{PersistCurrent();await action();status.Text="Ready";}
        catch(Exception ex){status.Text="Operation failed";Error(ex);}
        finally{busy=false;foreach(var c in locked)c.IsEnabled=true;}
    }
    private async Task Play(bool preload)
    {
        var p=Active();var dir=RequireRepo(p);var script=RequireScript(p);
        if(!File.Exists(p.Game)||!string.Equals(Path.GetExtension(p.Game),".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select a valid game executable.");
        ApplySettings(p);
        var args=new List<string>{"-NoProfile","-ExecutionPolicy","Bypass","-File",script,"-Exe",Path.GetFullPath(p.Game),"-Dlss",p.Dlss,"-Fps",p.Fps};
        if(p.ConsoleMode=="series-s")args.Add("-SeriesS");
        if(p.Fg=="2")args.AddRange(new[]{"-FrameGen","-FrameGenX","2","-FgType","dlss"});
        if(preload)args.Add("-Preload");
        status.Text="Game running";await Must("powershell.exe",args,dir);Say("Game exited.");
    }
    private static void OpenDir(string path)
    {
        if(!Directory.Exists(path))throw new DirectoryNotFoundException(path);
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    private async Task<(int Code,string Output)> Run(string exe,IEnumerable<string> args,string dir)
    {
        var psi=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in args)psi.ArgumentList.Add(a);
        // Keep the existing launcher-compatible output directory even if user has CARGO_TARGET_DIR set.
        if(exe=="cargo")psi.Environment["CARGO_TARGET_DIR"]=Path.Combine(dir,"target");
        using var process=new Process{StartInfo=psi};
        var capture=new StringBuilder();var gate=new object();
        void Line(string? s){if(s==null)return;lock(gate){if(capture.Length<500000)capture.AppendLine(s);}Dispatcher.BeginInvoke(new Action(()=>Say(s)));}
        process.OutputDataReceived+=(_,e)=>Line(e.Data);process.ErrorDataReceived+=(_,e)=>Line(e.Data);
        Say("> "+exe+" "+string.Join(" ",args));
        if(!process.Start())throw new InvalidOperationException("Could not start "+exe);
        process.BeginOutputReadLine();process.BeginErrorReadLine();await process.WaitForExitAsync();process.WaitForExit();
        lock(gate)return(process.ExitCode,capture.ToString());
    }
    private async Task<string> Must(string exe,IEnumerable<string> args,string dir)
    {
        var result=await Run(exe,args,dir);if(result.Code!=0)throw new InvalidOperationException(exe+" exited with code "+result.Code+". See activity log.");
        return result.Output.Trim();
    }
    private Task<string> Git(string dir,params string[] args)=>Must("git",args,dir);
    private async Task<(int Ahead,int Behind)> Fetch(string dir)
    {
        await Git(dir,"fetch","--prune");
        var counts=(await Git(dir,"rev-list","--left-right","--count","HEAD...@{upstream}")).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(counts.Length!=2||!int.TryParse(counts[0],out int a)||!int.TryParse(counts[1],out int b))throw new InvalidOperationException("Could not read upstream comparison.");
        Say("Local ahead: "+a+" | upstream ahead: "+b);return(a,b);
    }
    private async Task Check()
    {
        var dir=RequireRepo(Active());var c=await Fetch(dir);await Git(dir,"log","-1","--oneline");
        Say(c.Behind==0?"No incoming commits.":"Update available: "+c.Behind+" commit(s).");
    }
    private async Task Update()
    {
        var dir=RequireRepo(Active());
        var changes=await Git(dir,"status","--porcelain","--untracked-files=no");
        if(changes.Length!=0)throw new InvalidOperationException("Tracked local changes detected. Commit or restore them manually; no reset performed.");
        var c=await Fetch(dir);
        if(c.Ahead!=0)throw new InvalidOperationException("Local branch has commits not in upstream. Automatic update refused.");
        if(c.Behind!=0)await Git(dir,"merge","--ff-only","@{upstream}");
        await Build(dir);
    }
    private Task BuildOnly()=>Build(RequireRepo(Active()));
    private async Task Build(string dir)
    {
        if(!File.Exists(Path.Combine(dir,"Cargo.toml")))throw new InvalidOperationException("No Cargo.toml in selected folder.");
        var exe=Path.Combine(dir,"target","release","victory.exe");
        var backup=exe+".vicgui-backup";
        bool had=File.Exists(exe);if(had)File.Copy(exe,backup,true);
        try
        {
            await Must("cargo",new[]{"build","--release","--locked","-p","victory"},dir);
            if(!File.Exists(exe))throw new InvalidOperationException("Build did not produce victory.exe.");
            Say("Build successful.");
        }
        catch
        {
            if(had&&File.Exists(backup)){File.Copy(backup,exe,true);Say("Previous executable restored; source revision not rolled back.");}
            throw;
        }
    }
}
