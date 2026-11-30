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
    public string Artwork { get; set; } = "";
    public string HybridMode { get; set; } = "baseline";
    public string StreamlineDir { get; set; } = "";
    public bool AutoUpdate { get; set; } = true;
    public bool BuildPending { get; set; }
    public bool AutoPaused { get; set; }
    public string BuiltCommit { get; set; } = "";
    public string ConsoleMode { get; set; } = "series-s";
    public string Dlss { get; set; } = "balanced";
    public string DlssModel { get; set; } = "default";
    public bool NativeCpu { get; set; }
    public string Fg { get; set; } = "2";
    public string Fps { get; set; } = "1000";
    public bool RayTracing { get; set; }
    public bool WaterLight { get; set; } = true;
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
    public static int Main(string[] args)
    {
        var app=new Application();
        if(args.Contains("--self-test")) return MainWindow.SelfTest();
        var window=new MainWindow();
        if(args.Length==2&&args[0]=="--update-ready"&&Guid.TryParseExact(args[1],"N",out _))
            window.Loaded+=(_,_)=>LauncherUpdater.MarkReady(args[1]);
        return app.Run(window);
    }
}
public sealed partial class MainWindow : Window
{
    private readonly string stateDir;
    private readonly TextBlock summary=new(), readiness=new(), gpuInfo=new(), updateInfo=new(){TextWrapping=TextWrapping.Wrap};
    private readonly CheckBox autoUpdate=new(){Content="Automatically check, update & build every 5 minutes"};
    private readonly System.Windows.Threading.DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromMinutes(5)};
    private string localCommit="",remoteCommit="";
    private DateTime? lastCheck;
    private readonly Image artwork=new(){Stretch=Stretch.UniformToFill};
    private readonly ContentControl pageHost=new();
    private readonly Dictionary<string,FrameworkElement> pages=new();
    private string page="Home";
    private Button? playButton;
    private string StatePath => Path.Combine(stateDir, "profiles.json");
    private Store store = new();
    private readonly ComboBox profiles = new(), console = new(), dlss = new(), fg = new(), fps = new(), hybridMode = new(), dlssModel = new();
    private readonly CheckBox nativeCpu = new(){Content="Native CPU build (this PC only; next build)"};
    private readonly StackPanel hybridOptions = new(), nvidiaOptions = new();
    private readonly TextBox name = new(), repo = new(), game = new(), log = new();
    private readonly CheckBox rt = new(){Content="Ray tracing (experimental)"}, water = new(){Content="Water light"}, reflection = new(){Content="Reflection estimate"}, thin = new(){Content="Thin lists"};
    private readonly TextBlock status = new(){Text="Ready"};
    private readonly List<Control> locked = new();
    private bool busy, loading, launcherChecking, closingForUpdate;
    private string dismissedLauncherVersion="";
    private int current = -1;
    private static SolidColorBrush B(string color) => (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    public MainWindow(string? testStateDir=null)
    {
        stateDir=testStateDir??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VIC-GUI");
        Title="VIC-GUI | VIctory Launcher";
        Width=1050;Height=820;MinWidth=720;MinHeight=620;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=B("#111318");Foreground=B("#F0F2F5");
        FontFamily=new FontFamily("Segoe UI");FontSize=14;
        Closing+=(_,e)=>{if(busy&&!closingForUpdate){e.Cancel=true;MessageBox.Show("An operation is still running. Close the game or let the operation finish.");}else {updateTimer.Stop();Safe(PersistCurrent);}};
        var root=new DockPanel{Margin=new Thickness(26)};Content=root;
        var header=new DockPanel{Margin=new Thickness(0,0,0,18)};
        var brand=new StackPanel{Orientation=Orientation.Horizontal};
        brand.Children.Add(new TextBlock{Text="◈",FontSize=28,Foreground=B("#78A9FF"),Margin=new Thickness(0,0,12,0)});
        var brandText=new StackPanel();
        brandText.Children.Add(new TextBlock{Text="VICTORY LAUNCHER",FontSize=21,FontWeight=FontWeights.Bold});
        brandText.Children.Add(new TextBlock{Text="VIC-GUI  /  WINDOWS",FontSize=11,Foreground=B("#98A4B8")});brand.Children.Add(brandText);
        var version=new TextBlock{Text="V"+LauncherUpdater.CurrentVersion.ToString(3),Foreground=B("#A5AFC1"),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(version,Dock.Right);header.Children.Add(version);header.Children.Add(brand);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
        status.Foreground=B("#76DBAA");status.Text="Ready";status.TextWrapping=TextWrapping.Wrap;
        gpuInfo.Foreground=B("#A5AFC1");gpuInfo.FontSize=12;gpuInfo.Text="Windows x64";
        DockPanel.SetDock(gpuInfo,Dock.Right);footer.Children.Add(gpuInfo);footer.Children.Add(status);
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var nav=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};
        var home=MakeButton("←  Home",false);locked.Remove(home);home.Click+=(_,_)=>ShowPage("Home");nav.Children.Add(home);
        var activity=MakeButton("Activity log",false);locked.Remove(activity);activity.Click+=(_,_)=>ShowPage("Logs");nav.Children.Add(activity);
        var launcherUpdate=MakeButton("Update VIC-GUI",false);launcherUpdate.Click+=async(_,_)=>await CheckLauncherUpdate(true);nav.Children.Add(launcherUpdate);
        DockPanel.SetDock(nav,Dock.Top);root.Children.Add(nav);root.Children.Add(pageHost);
        // Home dashboard: prominent play banner and six real action cards.
        var dashboard=new StackPanel();
        var hero=new Border{CornerRadius=new CornerRadius(12),Background=B("#20242D"),ClipToBounds=true};
        var heroBody=new StackPanel();hero.Child=heroBody;dashboard.Children.Add(hero);
        var imagePanel=new Grid{Height=190,ClipToBounds=true};
        imagePanel.Background=new LinearGradientBrush(new GradientStopCollection{new GradientStop((Color)ColorConverter.ConvertFromString("#23204C"),0),new GradientStop((Color)ColorConverter.ConvertFromString("#A84C75"),0.55),new GradientStop((Color)ColorConverter.ConvertFromString("#E9A363"),1)},90);
        var scene=new System.Windows.Shapes.Path{Fill=B("#1C2037"),Data=Geometry.Parse("M0,160 L0,112 70,112 70,70 103,70 103,113 155,113 155,45 201,45 201,106 254,106 254,82 309,82 309,115 378,115 378,63 420,63 420,101 485,101 485,127 550,127 550,52 608,52 608,111 660,111 660,76 714,76 714,121 800,121 800,190 0,190 Z"),Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Bottom,Height=145,Opacity=.88};
        var sun=new System.Windows.Shapes.Ellipse{Width=138,Height=138,Fill=B("#FFD09A"),Opacity=.8,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,75,0)};
        imagePanel.Children.Add(sun);imagePanel.Children.Add(scene);imagePanel.Children.Add(artwork);
        var heroLabel=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24,0,0,0)};
        heroLabel.Children.Add(new TextBlock{Text="VI",FontSize=64,FontWeight=FontWeights.Black,Foreground=Brushes.White});
        heroLabel.Children.Add(new TextBlock{Text="PLAY YOUR WAY",FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});
        imagePanel.Children.Add(heroLabel);heroBody.Children.Add(imagePanel);
        var details=new StackPanel{Margin=new Thickness(18,12,18,16)};
        details.Children.Add(new TextBlock{Text="Grand Theft Auto VI",FontSize=25,FontWeight=FontWeights.Bold});
        summary.Foreground=B("#A9B3C4");summary.Margin=new Thickness(0,4,0,8);summary.TextWrapping=TextWrapping.Wrap;details.Children.Add(summary);
        readiness.Foreground=B("#76DBAA");readiness.Margin=new Thickness(0,0,0,12);details.Children.Add(readiness);
        updateInfo.Foreground=B("#A9B3C4");updateInfo.FontSize=12;updateInfo.Margin=new Thickness(0,0,0,10);details.Children.Add(updateInfo);
        autoUpdate.Foreground=Foreground;autoUpdate.Margin=new Thickness(0,0,0,12);locked.Add(autoUpdate);details.Children.Add(autoUpdate);
        autoUpdate.Click+=(_,_)=>Safe(()=>{var p=Active();if(IsLegacyHybrid(p.Repository)){p.AutoUpdate=false;RefreshDashboard();return;}p.AutoUpdate=autoUpdate.IsChecked==true;if(p.AutoUpdate)p.AutoPaused=false;SaveStore();RefreshDashboard();if(p.AutoUpdate)_=AutoTick();});
        playButton=MakeButton("▶  PLAY GAME",true);playButton.Height=52;playButton.FontSize=17;
        playButton.Click+=async(_,_)=>{if(!IsReady()){ShowPage("Forks");status.Text="Select the game and repository first.";return;}await Execute(()=>Play(false));};details.Children.Add(playButton);heroBody.Children.Add(details);
        var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,12,0,0)};
        dashboard.Children.Add(cards);
        Card(cards,"↻","Check Update","Fetch and compare upstream",async()=>await Execute(Check));
        Card(cards,"⇩","Update & Build","Fast-forward and compile",async()=>{if(MessageBox.Show("Fetch, update and build this repository?\n\n"+ProfileLabel(Active()),"Update & Build",MessageBoxButton.YesNo)==MessageBoxResult.Yes){ShowPage("Logs");await Execute(Update);}});
        Card(cards,"⚙","Graphics Settings","DLSS, frame generation and quality",()=>{ShowPage("Graphics");return Task.CompletedTask;});
        Card(cards,"◫","Maintenance","Warm pipelines, builds, backups and diagnostics",()=>{ShowPage("Maintenance");return Task.CompletedTask;});
        Card(cards,"⑂","Engine Profiles","Switch, add or remove engine profiles",()=>{ShowPage("Forks");return Task.CompletedTask;});
        Card(cards,"≡","Game Logs","View output and open saved logs",()=>{ShowPage("Logs");return Task.CompletedTask;},false);
        pages["Home"]=Scroll(dashboard);
        var install=new StackPanel();
        Section(install,"ENGINE PROFILES");
        Hint(install,"A profile points to an existing local engine. Removing a profile does not delete any game or engine files.");
        Combo(install,"Active profile",profiles,Array.Empty<string>());
        var row=new WrapPanel();install.Children.Add(row);
        Btn(row,"Add profile",()=>{PersistCurrent();store.Profiles.Add(new Profile{Name="New profile",AutoUpdate=false,Game=Active().Game});RefreshProfiles(store.Profiles.Count-1);});
        Btn(row,"Remove profile",RemoveProfile);
        Btn(row,"Save profile",()=>{PersistCurrent();RefreshProfiles(current);Say("Profile saved.");ShowPage("Home");});
        Field(install,"Profile name",name);
        Field(install,"Repository folder",repo,()=>{var d=new OpenFolderDialog{Title="Select existing VIctory clone"};if(d.ShowDialog()==true)repo.Text=d.FolderName;});
        Field(install,"Game executable",game,()=>{var d=new OpenFileDialog{Filter="Executable (*.exe)|*.exe"};if(d.ShowDialog()==true)game.Text=d.FileName;});
        var setupActions=new WrapPanel();install.Children.Add(setupActions);
        Btn(setupActions,"Use primary NVIDIA engine",UsePrimaryNvidia);
        Btn(setupActions,"Auto detect",()=>{var p=Detect();if(p.Repository.Length>0)repo.Text=p.Repository;if(p.Game.Length>0)game.Text=p.Game;PersistCurrent();ReadSettings(Active());LoadGraphics(Active());RefreshDashboard();});
        Btn(setupActions,"Choose banner image",()=>{var d=new OpenFileDialog{Filter="Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"};if(d.ShowDialog()==true){Active().Artwork=d.FileName;SaveStore();RefreshDashboard();}});
        Btn(setupActions,"Reset banner",()=>{Active().Artwork="";SaveStore();RefreshDashboard();});
        Btn(setupActions,"Open repository",()=>OpenDir(RequireRepo(Active())));
        var setupAdvanced=new StackPanel();install.Children.Add(Fold("Experimental Hybrid / legacy migration",setupAdvanced));
        BtnAsync(setupAdvanced,"Migrate existing Hybrid (keep cache)",MigrateHybrid,true);
        BtnAsync(setupAdvanced,"Install managed Hybrid",InstallHybrid);
        Btn(setupAdvanced,"Add existing Hybrid",()=>{var d=new OpenFolderDialog{Title="Select existing VIctory-Hybrid folder"};if(d.ShowDialog()==true){if(!IsHybridPath(d.FolderName))throw new InvalidOperationException("No HYBRID.md marker found.");AddHybrid(d.FolderName,Active().Game,Active().Repository);ShowPage("Home");}});

        nativeCpu.Foreground=Foreground;nativeCpu.Margin=new Thickness(0,10,0,4);locked.Add(nativeCpu);

        install.Children.Add(new TextBlock{Text="Each profile needs its own existing local clone. Only trusted forks with scripts/play-nvidia.ps1 are supported. Game files are never copied or downloaded.",TextWrapping=TextWrapping.Wrap,Foreground=B("#A9B3C4"),Margin=new Thickness(0,14,0,0)});
        pages["Forks"]=Scroll(install);
        var graphics=new StackPanel();
        Section(graphics,"GRAPHICS & GAME SETTINGS");
        graphics.Children.Add(settingsLocation);
        Hint(graphics,"Save explicitly before playing. Settings take effect next launch. Reload saved F1 discards unsaved edits.");
        var topActions=new WrapPanel();graphics.Children.Add(topActions);
        Btn(topActions,"Save settings",SaveGraphics);
        Btn(topActions,"Reload saved F1",ReloadGraphics);
        Btn(topActions,"Copy settings report",CopyNvidiaSettings);
        Section(graphics,"BASIC — DISPLAY & QUALITY");
        Combo(graphics,"Console",console,new[]{"series-s","series-x"});
        Combo(graphics,"DLSS",dlss,new[]{"quality","balanced","performance","dlaa","off"});
        Combo(graphics,"Frame generation (0 = off; RTX 40 official DLSS max 2x)",fg,new[]{"0","2"});
        Combo(graphics,"FPS cap (1000 = uncapped)",fps,new[]{"1000","120","60","30"});
        foreach(var c in new[]{rt,water,reflection,thin}){c.Foreground=Foreground;c.Margin=new Thickness(0,8,0,8);graphics.Children.Add(c);locked.Add(c);}
        Hint(hybridOptions,"Baseline disables optional Hybrid experiments, not the core stability fixes.");
        Combo(hybridOptions,"Renderer mode (default: baseline)",hybridMode,new[]{"baseline","lookup","cleanup","both","compact"});
        hybridOptions.Children.Add(new TextBlock{Text="Experimental: compare baseline and compact first, with FG off. Compact reduces large new upload allocations. Cleanup may retain resources longer. Modes are reapplied on each launch.",TextWrapping=TextWrapping.Wrap,Foreground=B("#A9B3C4")});
        hybridFold=Fold("Hybrid experiments (advanced)",hybridOptions);graphics.Children.Add(hybridFold);
        Section(nvidiaOptions,"CURRENT NVIDIA / HYBRID — F1 SETTINGS");
        Combo(nvidiaOptions,"DLSS model",dlssModel,new[]{"default","auto","k","j","m","l"});
        Hint(nvidiaOptions,"Quality presets change basic settings only. Advanced F1 values stay as saved.");
        var nvidiaActions=new WrapPanel{Margin=new Thickness(0,8,0,0)};nvidiaOptions.Children.Add(nvidiaActions);
        Btn(nvidiaActions,"8 GB Quality (FG 2x)",()=>ApplyNvidiaPreset("2"));
        Btn(nvidiaActions,"8 GB Quality (FG off)",()=>ApplyNvidiaPreset("0"));
        BuildF1Editor(nvidiaOptions);
        graphics.Children.Add(nvidiaOptions);
        var saveBottom=new WrapPanel();graphics.Children.Add(saveBottom);
        Btn(saveBottom,"Save settings",SaveGraphics);
        Btn(saveBottom,"Reload saved F1",ReloadGraphics);
        Hint(graphics,"GPU selection, key bindings, FSR 4 and MFG mods remain in-game only. Series S picture follows DLSS mode in the launcher.");
        pages["Graphics"]=Scroll(graphics);
        pages["Maintenance"]=Scroll(BuildMaintenance());
        var logs=new DockPanel();
        var tools=new WrapPanel();DockPanel.SetDock(tools,Dock.Top);logs.Children.Add(tools);
        var openLogs=MakeButton("Open game log folder",false);locked.Remove(openLogs);openLogs.Click+=(_,_)=>Safe(()=>OpenDir(LogDirectory()));tools.Children.Add(openLogs);
        Btn(tools,"Export full game log",ExportGameLog);
        var copy=MakeButton("Copy activity log",false);locked.Remove(copy);copy.Click+=(_,_)=>Safe(()=>Clipboard.SetText(log.Text));tools.Children.Add(copy);
        log.IsReadOnly=true;log.AcceptsReturn=true;log.TextWrapping=TextWrapping.Wrap;log.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        log.Background=B("#0C1118");log.Foreground=B("#D3DEEA");log.BorderBrush=B("#2C394B");log.FontFamily=new FontFamily("Consolas");log.FontSize=12;
        logs.Children.Add(log);pages["Logs"]=logs;
        profiles.SelectionChanged+=(_,_)=>{if(loading)return;try{int i=profiles.SelectedIndex;if(i<0)return;PersistCurrent();LoadProfile(i);}catch(Exception ex){Error(ex);}};
        try{if(File.Exists(StatePath))store=JsonSerializer.Deserialize<Store>(File.ReadAllText(StatePath))??new();}catch(Exception ex){Say("Profile load failed: "+ex.Message);}
        if(store.Profiles.Count==0)store.Profiles.Add(testStateDir==null?Detect():new Profile());
        RefreshProfiles(Math.Clamp(store.Selected,0,store.Profiles.Count-1));ShowPage("Home");
        if(testStateDir==null)
        {
            updateTimer.Tick+=async(_,_)=>{await CheckLauncherUpdate(false);if(!closingForUpdate)await AutoTick();};
            Loaded+=async(_,_)=>{updateTimer.Start();_ = LoadHardware();await CheckLauncherUpdate(false);if(!closingForUpdate)await AutoTick();};
        }
    }
    private async Task CheckLauncherUpdate(bool manual)
    {
        if(launcherChecking||busy||closingForUpdate||current<0)return;
        if(!manual&&(page=="Forks"||page=="Graphics"||GameRunning(Active())))return;
        launcherChecking=true;
        bool ownBusy=false;
        try{
            if(manual)status.Text="Checking VIC-GUI release...";
            var release=await LauncherUpdater.CheckAsync();
            if(closingForUpdate||busy)return;
            if(release==null){if(manual){status.Text="VIC-GUI is up to date";Say(status.Text);}return;}
            if(!manual&&(page=="Forks"||page=="Graphics"||dismissedLauncherVersion==release.Tag))return;
            if(GameRunning(Active())){if(manual)Say("Close the game and builds before updating VIC-GUI.");return;}
            ownBusy=true;busy=true;foreach(var c in locked)c.IsEnabled=false;
            if(MessageBox.Show("VIC-GUI "+release.Tag+" is available. Download, verify, replace this EXE and restart? Your profiles, game and engine files stay untouched.","VIC-GUI update",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes){
                dismissedLauncherVersion=release.Tag;status.Text="Launcher update deferred";return;
            }
            PersistCurrent();status.Text="Downloading launcher update...";
            Say("Downloading verified launcher release "+release.Tag);
            var staged=await LauncherUpdater.DownloadAsync(release,progress=>status.Text="Downloading VIC-GUI "+progress+"%");
            if(GameRunning(Active())){LauncherUpdater.Discard(staged);throw new InvalidOperationException("A game/build started. Update cancelled.");}
            try{LauncherUpdater.StartHelper(staged);}
            catch{LauncherUpdater.Discard(staged);throw;}
            closingForUpdate=true;updateTimer.Stop();Close();
        }catch(Exception ex){
            Say("Launcher update: "+ex.Message);
            if(manual)Error(ex);else status.Text="Launcher update unavailable — see log";
        }finally{
            launcherChecking=false;
            if(ownBusy&&!closingForUpdate){busy=false;foreach(var c in locked)c.IsEnabled=true;RefreshDashboard();}
        }
    }
    private async Task LoadHardware()
    {
        try{
            var hardware=await Task.Run(()=>{
                var cmd="$gpu=Get-CimInstance Win32_VideoController | Where-Object {$_.Name -match 'NVIDIA'} | Select-Object -First 1 -ExpandProperty Name; if (!$gpu) {$gpu='Windows GPU'}; $ram=[math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB); Write-Output ($gpu+' | '+$ram+' GB RAM')";
                var info=new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
                foreach(var arg in new[]{"-NoProfile","-NonInteractive","-EncodedCommand",Convert.ToBase64String(Encoding.Unicode.GetBytes(cmd))})info.ArgumentList.Add(arg);
                using var p=Process.Start(info);if(p==null)return "";
                var output=p.StandardOutput.ReadToEndAsync();
                if(!p.WaitForExit(8000)){try{p.Kill();}catch{}return "";}
                return output.GetAwaiter().GetResult().Trim();
            });
            if(!string.IsNullOrWhiteSpace(hardware))gpuInfo.Text=hardware;
        }catch{gpuInfo.Text="Windows x64";}
    }
    private static ScrollViewer Scroll(FrameworkElement child)=>new(){Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    private void ShowPage(string key)
    {
        if(page=="Forks"||page=="Maintenance")Safe(PersistCurrent);
        page=key;pageHost.Content=pages[key];if(key=="Forks"&&current>=0)RefreshProfileLabels(current);if(key=="Graphics"&&current>=0)ReloadGraphics();RefreshDashboard();
    }
    private void Card(Panel panel,string icon,string title,string subtitle,Func<Task> action,bool disableWhenBusy=true)
    {
        var content=new StackPanel();
        content.Children.Add(new TextBlock{Text=icon,FontSize=22,Foreground=B("#87B2FF")});
        content.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,FontSize=16,Margin=new Thickness(0,5,0,2)});
        content.Children.Add(new TextBlock{Text=subtitle,Foreground=B("#A9B3C4"),FontSize=12,TextWrapping=TextWrapping.Wrap});
        var b=MakeButton(title,false);b.Content=content;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(16,12,16,12);b.Margin=new Thickness(0,0,8,8);b.MinHeight=96;b.Background=B("#20242D");System.Windows.Automation.AutomationProperties.SetName(b,title);
        if(!disableWhenBusy)locked.Remove(b);
        b.Click+=async(_,_)=>{try{await action();}catch(Exception ex){Error(ex);}};panel.Children.Add(b);
    }
    private bool IsReady()=>current>=0&&File.Exists(Path.Combine(repo.Text.Trim(),"scripts","play-nvidia.ps1"))&&File.Exists(game.Text.Trim());
    private void RefreshDashboard()
    {
        if(current<0)return;
        var p=Active();summary.Text=p.Name+"  ·  "+(p.ConsoleMode=="series-s"?"Series S":"Series X")+"  ·  DLSS "+p.Dlss.ToUpperInvariant()+"  ·  FG "+(p.Fg=="0"?"OFF":p.Fg+"X");
        bool ready=IsReady();bool compiled=ready&&File.Exists(Path.Combine(repo.Text.Trim(),"target","release","victory.exe"));
        bool hybrid=IsHybridPath(p.Repository);
        autoUpdate.IsChecked=p.AutoUpdate&&!IsLegacyHybrid(p.Repository);
        autoUpdate.Content=IsLegacyHybrid(p.Repository)?"Legacy Hybrid: upstream updates disabled":"Automatically check, update & build every 5 minutes";
        hybridFold.Visibility=hybrid?Visibility.Visible:Visibility.Collapsed;
        nvidiaOptions.Visibility=SupportsNvidiaCurrent(p.Repository)?Visibility.Visible:Visibility.Collapsed;
        if(hybrid)summary.Text+="  ·  HYBRID "+p.HybridMode.ToUpperInvariant();
        string rev=localCommit.Length==0?"Commit not checked":("Local "+localCommit+"  /  Upstream "+remoteCommit);
        updateInfo.Text="Repository: "+(string.IsNullOrWhiteSpace(p.Repository)?"Not selected":p.Repository)+"\n"+rev+(lastCheck.HasValue?"  /  Checked "+lastCheck.Value.ToString("HH:mm"):"")+
            (p.AutoPaused?"  /  Auto-update paused; retry Update & Build":p.BuildPending?"  /  Build pending":p.AutoUpdate?"  /  Auto-update ON":"  /  Auto-update OFF");
        readiness.Text=ready?(p.BuildPending?"●  Updated source requires a successful build":compiled?"●  Ready to play":"●  Setup valid — build required"):"○  Setup required — select paths in Manage Forks";
        readiness.Foreground=B(ready&&!p.BuildPending?"#76DBAA":"#E6B97D");
        if(playButton!=null)playButton.Content=ready?(p.BuildPending?"↻  BUILD REQUIRED":"▶  PLAY GAME"):"⚙  SET UP GAME";
        settingsLocation.Text="Saved F1: "+(string.IsNullOrWhiteSpace(p.Repository)?"Select an engine profile":SettingsPath(p));
        maintenanceInfo.Text=ProfileLabel(p)+"\nBuilt commit: "+(p.BuiltCommit.Length==0?"not recorded":p.BuiltCommit)+"\nLog folder: "+LogDirectory();
        if(displayedArtwork==p.Artwork)return;displayedArtwork=p.Artwork;
        try{artwork.Source=null;if(File.Exists(p.Artwork)){var bmp=new System.Windows.Media.Imaging.BitmapImage();bmp.BeginInit();bmp.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=1400;bmp.UriSource=new Uri(Path.GetFullPath(p.Artwork));bmp.EndInit();artwork.Source=bmp;}}catch{artwork.Source=null;}
    }
    private static Profile Detect()
    {
        var p=new Profile();
        foreach(var drive in DriveInfo.GetDrives())
        {
            try{
                if(!drive.IsReady||drive.DriveType!=DriveType.Fixed)continue;
                var root=drive.RootDirectory.FullName;
                foreach(var dir in new[]{Path.Combine(root,"VIctory-NVIDIA"),Path.Combine(root,"Games","VIctory-NVIDIA")})
                    if(p.Repository.Length==0&&File.Exists(Path.Combine(dir,"scripts","play-nvidia.ps1")))p.Repository=dir;
                foreach(var folder in new[]{Path.Combine(root,"DOWNLOAD"),Path.Combine(root,"Downloads"),Path.Combine(root,"Games")})
                {
                    if(p.Game.Length!=0||!Directory.Exists(folder))continue;
                    var direct=Path.Combine(folder,"game_scarlett_master.exe");
                    if(File.Exists(direct)){p.Game=direct;continue;}
                    foreach(var dir in Directory.EnumerateDirectories(folder).Take(500)){
                        var file=Path.Combine(dir,"game_scarlett_master.exe");if(File.Exists(file)){p.Game=file;break;}
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return p;
    }
    private void LoadGraphics(Profile p)
    {
        hybridMode.ItemsSource=IsManagedHybrid(p.Repository)?new[]{"baseline","lookup","cleanup","both","compact"}:new[]{"baseline","lookup","cleanup","both"};
        hybridMode.SelectedItem=p.HybridMode;
        dlss.ItemsSource=SupportsNvidiaCurrent(p.Repository)?new[]{"quality","balanced","performance","ultraperformance","dlaa","off"}:new[]{"quality","balanced","performance","dlaa","off"};
        dlssModel.SelectedItem=p.DlssModel;nativeCpu.IsChecked=p.NativeCpu;
        fg.ItemsSource=SupportsNvidiaCurrent(p.Repository)?new[]{"0","2","3","4","5","6"}:new[]{"0","2"};
        LoadF1Editor(p);
        console.SelectedItem=p.ConsoleMode;dlss.SelectedItem=p.Dlss;fg.SelectedItem=p.Fg;fps.SelectedItem=p.Fps;
        rt.IsChecked=p.RayTracing;water.IsChecked=p.WaterLight;reflection.IsChecked=p.Reflection;thin.IsChecked=p.Thin;
    }
    private static void ReadSettings(Profile p)
    {
        if(string.IsNullOrWhiteSpace(p.Repository))return;
        var path=SettingsPath(p);if(!File.Exists(path))return;
        var values=new Dictionary<string,string>();
        foreach(var line in File.ReadLines(path)){var m=Regex.Match(line,@"^\s*(VICTORY_[A-Z0-9_]+)\s*=(.*)$");if(m.Success)values[m.Groups[1].Value]=m.Groups[2].Value.Trim();}
        string Read(string k,string fallback)=>values.TryGetValue(k,out var v)?v:fallback;
        string mode=Read("VICTORY_MENU_CONSOLE",p.ConsoleMode);if(mode is "series-s" or "series-x")p.ConsoleMode=mode;
        string d=Read("VICTORY_MENU_DLSS",p.Dlss);if(d is "quality" or "balanced" or "performance" or "dlaa" or "off"||(d=="ultraperformance"&&SupportsNvidiaCurrent(p.Repository)))p.Dlss=d;
        if(SupportsNvidiaCurrent(p.Repository)){string model=Read("VICTORY_DLSS_PRESET","");p.DlssModel=model is "auto" or "k" or "j" or "m" or "l"?model:"default";}
        string f=Read("VICTORY_MENU_FRAMEGEN",p.Fg);if(f is "0" or "1" or "2"||(SupportsNvidiaCurrent(p.Repository)&&(f is "3" or "4" or "5" or "6")))p.Fg=f=="1"?"2":f;if(p.Dlss=="off")p.Fg="0";
        string cap=Read("VICTORY_MENU_FPS",p.Fps);if(cap is "1000" or "120" or "60" or "30")p.Fps=cap;
        p.RayTracing=Read("VICTORY_BVH_BUILDER",p.RayTracing?"1":"")=="1";p.WaterLight=Read("VICTORY_WATER_LIGHT",p.WaterLight?"":"0")!="0";
        p.Reflection=Read("VICTORY_AMBIENT_SPECULAR",p.Reflection?"1":"")=="1";p.Thin=Read("VICTORY_THIN",p.Thin?"1":"")=="1";
    }
    public static int SelfTest()
    {
        string dir=Path.Combine(Path.GetTempPath(),"vic-gui-test-"+Guid.NewGuid().ToString("N"));
        try{
            Directory.CreateDirectory(dir);
            if(!LauncherUpdater.SelfTest())return 17;
            if(NativeRustFlags(null,null,null)!="-C target-cpu=native"||new Profile().NativeCpu)return 26;
            try{NativeRustFlags("-C target-cpu=generic",null,null);return 27;}catch(InvalidOperationException){}
            var labelA=ProfileLabel(new Profile{Name="VIctory-Hybrid (managed)",Repository=@"D:\VIctory-Hybrid"});
            var labelB=ProfileLabel(new Profile{Name="VIctory-Hybrid (managed)",Repository=@"D:\VIctory-Hybrid-engine"});
            if(labelA==labelB||!labelA.EndsWith(@"D:\VIctory-Hybrid",StringComparison.Ordinal)||!labelB.EndsWith(@"D:\VIctory-Hybrid-engine",StringComparison.Ordinal)||!ProfileLabel(new Profile()).Contains("Repository not selected"))return 19;
            if(!LegacyStatusAllowed(" M crates/victory-gpu/src/host.rs\r\n M crates/victory-gpu/src/shadow.rs\r\n?? HYBRID.md\r\n")||!LegacyStatusAllowed(" M crates/victory-gpu/src/host.rs\n?? HYBRID.md\n?? victory-settings.txt.bak-20261128-154557-001\n")||LegacyStatusAllowed(" M Cargo.toml\n?? HYBRID.md\n")||LegacyStatusAllowed("?? HYBRID.md\n?? other-file\n"))return 18;
            var w=new MainWindow(Path.Combine(dir,"state"));
            var r=Path.Combine(dir,"repo");Directory.CreateDirectory(Path.Combine(r,"scripts"));File.WriteAllText(Path.Combine(r,"scripts","play-nvidia.ps1"),"");
            var p=w.Active();p.Repository=r;p.Dlss="balanced";p.Fg="2";
            var file=Path.Combine(r,"victory-settings.txt");File.WriteAllText(file,"VICTORY_CUSTOM=keep\nVICTORY_MENU_DLSS=off\n");
            w.ApplySettings(p);var config=File.ReadAllText(file);
            if(!config.Contains("VICTORY_CUSTOM=keep")||!config.Contains("VICTORY_MENU_DLSS=balanced")||!Directory.GetFiles(r,"victory-settings.txt.bak-*").Any())return 1;
            p.Dlss="off";ReadSettings(p);if(p.Dlss!="balanced"||w.pages.Count!=5)return 2;
            var oldHome=Environment.GetEnvironmentVariable("VICTORY_HOME");
            try{
                Environment.SetEnvironmentVariable("VICTORY_HOME",null);
                var fox=Path.Combine(r,"scripts","play-foxhound.ps1");
                File.WriteAllText(fox,"ultraperformance VICTORY_LEVELS_ON_DEMAND VICTORY_HEAP_SYNC_AT_SUBMIT $menuDir");
                if(!SupportsNvidiaCurrent(r)||SeriesSResolution("ultraperformance")!="360")return 20;
                p.Dlss="ultraperformance";w.ApplySettings(p,NvidiaFpsOverrides());
                var nv=File.ReadAllText(file);
                if(!nv.Contains("VICTORY_MENU_S_RES=360")||!nv.Contains("VICTORY_CUSTOM=keep")||!nv.Contains("VICTORY_LEVELS_ON_DEMAND=auto")||!nv.Contains("VICTORY_RELAY="))return 21;
                File.AppendAllText(file,"VICTORY_MENU_FG_TYPE=fsr\nVICTORY_JOIN_PARTS=\nVICTORY_FUTURE_SETTING=keep\nVICTORY_ADVISOR=1\n");
                w.ApplySettings(p,new Dictionary<string,string>{{"VICTORY_CONTROLS","gamepad"}},new HashSet<string>{"VICTORY_ADVISOR"});
                var retained=ReadF1Values(file);
                if(retained["VICTORY_MENU_FG_TYPE"]!="fsr"||retained["VICTORY_JOIN_PARTS"]!=""||retained["VICTORY_FUTURE_SETTING"]!="keep"||retained["VICTORY_CONTROLS"]!="gamepad"||retained.ContainsKey("VICTORY_ADVISOR"))return 33;
                var backupsBefore=Directory.GetFiles(r,"victory-settings.txt.bak-*").Length;
                w.ApplySettings(p);var backupAfter=Directory.GetFiles(r,"victory-settings.txt.bak-*").Length;
                w.ApplySettings(p);if(Directory.GetFiles(r,"victory-settings.txt.bak-*").Length!=backupAfter||backupAfter<backupsBefore)return 34;
                p.Dlss="balanced";p.DlssModel="k";w.ApplySettings(p);p.DlssModel="default";ReadSettings(p);if(p.Dlss!="balanced"||p.DlssModel!="k"||!File.ReadAllText(file).Contains("VICTORY_DLSS_PRESET=k"))return 22;
                var isolated=Path.Combine(dir,"upstream-home");Environment.SetEnvironmentVariable("VICTORY_HOME",isolated);
                if(SettingsPath(p)!=Path.Combine(isolated,"victory-settings.txt"))return 23;
                File.WriteAllText(Path.Combine(r,"HYBRID.md"),"test");if(!SupportsNvidiaCurrent(r)||SettingsPath(p)!=file)return 28;File.Delete(Path.Combine(r,"HYBRID.md"));
                w.ApplySettings(p);if(!File.Exists(SettingsPath(p)))return 24;
                Environment.SetEnvironmentVariable("VICTORY_HOME",null);
                File.Delete(fox);p.Dlss="balanced";w.ApplySettings(p);
                if(SupportsNvidiaCurrent(r))return 25;
                // Modern standalone script, no legacy implementation file.
                var modern=Path.Combine(r,"scripts","play-nvidia.ps1");
                File.WriteAllText(modern,"ultraperformance VICTORY_LEVELS_ON_DEMAND VICTORY_HEAP_SYNC_AT_SUBMIT $menuDir $WarmUsed");
                if(NvidiaSettingsScript(r)!=modern)return 35;
                Environment.SetEnvironmentVariable("VICTORY_HOME",isolated);
                if(SettingsPath(p)!=Path.Combine(isolated,"victory-settings.txt"))return 36;
                Environment.SetEnvironmentVariable("VICTORY_HOME",null);
                File.WriteAllText(modern,"");
            }finally{Environment.SetEnvironmentVariable("VICTORY_HOME",oldHome);}
            w.repo.Text=r;w.game.Text=Path.Combine(dir,"test.exe");File.WriteAllText(w.game.Text,"");
            w.PersistCurrent();w.ShowPage("Graphics");w.ShowPage("Forks");w.ShowPage("Home");
            if(!w.IsReady())return 4;
            if(typeof(MainWindow).Assembly.GetManifestResourceStream("VicGui.InstallHybrid.ps1")==null)return 13;
            File.WriteAllText(Path.Combine(r,"HYBRID.md"),"test");p.HybridMode="lookup";w.ApplySettings(p);
            if(!File.ReadAllText(file).Contains("VICTORY_HYBRID_SHARED_LOOKUPS=1")||CanAuto(p,false,false,false))return 14;
            File.WriteAllText(Path.Combine(r,"HYBRID-DEVELOPMENT.md"),"test");File.WriteAllText(Path.Combine(r,"Cargo.toml"),"test");p.HybridMode="compact";w.ApplySettings(p);
            var compact=File.ReadAllText(file);
            if(!compact.Contains("VICTORY_HYBRID_COMPACT_UPLOAD=1")||!compact.Contains("VICTORY_HYBRID_SHARED_LOOKUPS=0")||!compact.Contains("VICTORY_HYBRID_BURY_ASIDE=0")||!CanAuto(p,false,false,false))return 15;
            p.HybridMode="baseline";w.ApplySettings(p);if(!File.ReadAllText(file).Contains("VICTORY_HYBRID_COMPACT_UPLOAD=0"))return 16;
            File.Delete(Path.Combine(r,"HYBRID.md"));File.Delete(Path.Combine(r,"HYBRID-DEVELOPMENT.md"));File.Delete(Path.Combine(r,"Cargo.toml"));
            if(!CanAuto(p,false,false,false)||CanAuto(p,true,false,false)||CanAuto(p,false,true,false)||CanAuto(p,false,false,true))return 10;
            p.AutoPaused=true;if(CanAuto(p,false,false,false))return 11;p.AutoPaused=false;
            p.AutoUpdate=false;if(CanAuto(p,false,false,false))return 12;p.AutoUpdate=true;
            var target=Path.Combine(r,"target","release");Directory.CreateDirectory(target);File.WriteAllText(Path.Combine(target,"victory.exe"),"");
            File.WriteAllText(Path.Combine(r,"scripts","play-nvidia.ps1"),"param([string]$Exe,[string]$Dlss,[string]$Fps,[switch]$SeriesS,[switch]$FrameGen,[int]$FrameGenX,[string]$FgType,[switch]$Preload)\nif (!(Test-Path -LiteralPath $Exe) -or !$SeriesS -or !$FrameGen -or $FrameGenX -ne 2) { exit 9 }; exit 7\n");
            var frame=new System.Windows.Threading.DispatcherFrame();int result=5;
            w.Dispatcher.BeginInvoke(new Action(async()=>{
                try{await w.Play(false);result=6;}
                catch(InvalidOperationException ex){result=ex.Message.Contains("code 7")?0:7;if(result!=0)Console.Error.WriteLine(ex+"\n"+w.log.Text);}
                catch(Exception ex){Console.Error.WriteLine(ex);result=8;}
                finally{frame.Continue=false;}
            }));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            if(result!=0)return result;
            if(!MaintenanceSelfTest(dir))return 32;
            File.WriteAllText(Path.Combine(r,"scripts","play-nvidia.ps1"),"# ultraperformance VICTORY_LEVELS_ON_DEMAND VICTORY_HEAP_SYNC_AT_SUBMIT $menuDir\nparam([string]$Exe,[string]$Dlss,[string]$Fps,[switch]$SeriesS,[switch]$FrameGen,[int]$FrameGenX,[string]$FgType,[switch]$Preload,[switch]$WarmUsed)\nif (!$WarmUsed -or $Preload) { exit 9 }; exit 0\n");
            var saved=File.ReadAllText(file);var warmFrame=new System.Windows.Threading.DispatcherFrame();int warmResult=29;
            w.Dispatcher.BeginInvoke(new Action(async()=>{
                try{await w.Play(false,true);warmResult=File.ReadAllText(file)==saved?0:30;}
                catch(Exception ex){Console.Error.WriteLine(ex);warmResult=31;}
                finally{warmFrame.Continue=false;}
            }));
            System.Windows.Threading.Dispatcher.PushFrame(warmFrame);
            return warmResult;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 3;}finally{try{Directory.Delete(dir,true);}catch{}}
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
        var template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='surface' Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='True'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.84'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.42'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        b.Template=template;b.Cursor=System.Windows.Input.Cursors.Hand;locked.Add(b);return b;
    }
    private void Btn(Panel p,string label,Action action){var b=MakeButton(label,false);b.Click+=(_,_)=>Safe(action);p.Children.Add(b);}
    private void BtnAsync(Panel p,string label,Func<Task> action,bool primary=false){var b=MakeButton(label,primary);b.Click+=async(_,_)=>await Execute(action);p.Children.Add(b);}
    private void Safe(Action a){try{a();}catch(Exception ex){Error(ex);}}
    private void Error(Exception ex){Say("ERROR: "+ex.Message);MessageBox.Show(ex.Message,"VIC-GUI",MessageBoxButton.OK,MessageBoxImage.Warning);}
    private void Say(string message){if(log.Text.Length>250000)log.Text=log.Text.Substring(log.Text.Length-150000);log.AppendText("["+DateTime.Now.ToString("HH:mm:ss")+"] "+message+Environment.NewLine);log.ScrollToEnd();}
    private Profile Active()=>current>=0&&current<store.Profiles.Count?store.Profiles[current]:throw new InvalidOperationException("Choose a profile.");
    private static string Choice(ComboBox c,string fallback)=>c.SelectedItem as string??fallback;
    // The newer NVIDIA launcher recognizes Ultra Performance and uses
    // VICTORY_HOME for saved menu settings. Detect the script contract, not
    // the profile's display name; compatible new Hybrid has the same options.
    private static string? NvidiaSettingsScript(string dir)
    {
        if(string.IsNullOrWhiteSpace(dir))return null;
        try{
            // v2026.11.30.02 renamed the full implementation to play-nvidia.
            // Older releases used that name for a wrapper around play-foxhound.
            foreach(var file in new[]{"play-nvidia.ps1","play-foxhound.ps1"}){
                var script=Path.Combine(dir,"scripts",file);
                if(!File.Exists(script))continue;
                var text=File.ReadAllText(script);
                if(text.Contains("ultraperformance",StringComparison.Ordinal)&&text.Contains("VICTORY_LEVELS_ON_DEMAND",StringComparison.Ordinal)&&text.Contains("VICTORY_HEAP_SYNC_AT_SUBMIT",StringComparison.Ordinal)&&text.Contains("$menuDir",StringComparison.Ordinal))return script;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return null;
    }
    private static bool SupportsNvidiaCurrent(string dir)=>NvidiaSettingsScript(dir)!=null;

    // Explicit choice only: preserve every existing profile and engine folder.
    private void UsePrimaryNvidia()
    {
        PersistCurrent();
        var currentGame=Active().Game;
        var detected=Detect();
        var folder=new OpenFolderDialog{Title="Select your existing VIctory-NVIDIA installation"};
        if(!string.IsNullOrWhiteSpace(detected.Repository))folder.InitialDirectory=detected.Repository;
        if(folder.ShowDialog()!=true)return;
        var dir=Path.GetFullPath(folder.FolderName);
        if(IsHybridPath(dir)||!SupportsNvidiaCurrent(dir)||!File.Exists(Path.Combine(dir,"scripts","play-nvidia.ps1")))
            throw new InvalidOperationException("Select an existing compatible NVIDIA engine folder, not Hybrid.");
        var existing=store.Profiles.FindIndex(p=>!string.IsNullOrWhiteSpace(p.Repository)&&string.Equals(Path.GetFullPath(p.Repository),dir,StringComparison.OrdinalIgnoreCase));
        if(existing>=0){RefreshProfiles(existing);ShowPage("Home");return;}
        var p=new Profile{Name="VIctory-NVIDIA (primary)",Repository=dir,Game=string.IsNullOrWhiteSpace(currentGame)?detected.Game:currentGame,AutoUpdate=false};
        store.Profiles.Add(p);RefreshProfiles(store.Profiles.Count-1);ShowPage("Home");
        Say("Primary NVIDIA profile added. Existing files and profiles retained; automatic source updates are off for this new profile.");
    }
    private static string SettingsPath(Profile p)
    {
        var home=SupportsNvidiaCurrent(p.Repository)&&!IsHybridPath(p.Repository)?Environment.GetEnvironmentVariable("VICTORY_HOME"):null;
        return Path.Combine(string.IsNullOrWhiteSpace(home)?p.Repository:Path.GetFullPath(home),"victory-settings.txt");
    }
    private static string SeriesSResolution(string mode)=>mode switch{"quality"=>"720","balanced"=>"626","performance"=>"540","ultraperformance"=>"360","dlaa"=>"1080",_=>"720"};
    private static Dictionary<string,string> NvidiaFpsOverrides()=>new(){
        ["VICTORY_EARLY_DEPTH"]="1",["VICTORY_WC_NO_BACK"]="1",["VICTORY_SOFT_VIEWS"]="copies",
        ["VICTORY_TEXTURE_NO_WAIT"]="1",["VICTORY_TEXTURE_POOL"]="1",["VICTORY_POOL_SMALL"]="1",
        ["VICTORY_LEVELS_ON_DEMAND"]="auto",["VICTORY_TEXTURE_CATCHUP"]="0",
        ["VICTORY_CARD_STEPS"]="2",["VICTORY_INDIRECT_BATCH"]="2",["VICTORY_RELAY"]="",
        ["VICTORY_PAINTED_EVERY"]="",["VICTORY_SLOT_EVICT"]="1",["VICTORY_ALLOCATOR_TRIM"]="1",["VICTORY_BUDGET_PACK"]="1",
        ["VICTORY_FORCE_MFG_RTX40"]="0"
    };
    private void ApplyNvidiaPreset(string frameGen)
    {
        var p=Active();
        if(!SupportsNvidiaCurrent(p.Repository))throw new InvalidOperationException("Select a compatible NVIDIA engine profile first.");
        if(GameRunning(p))throw new InvalidOperationException("Close the game before changing the FPS preset.");
        if(MessageBox.Show("Apply Series S, DLSS Quality, FG "+frameGen+", RT off, water/reflection on and thin lists on? Only basic settings change. Advanced F1 settings, saves and caches stay untouched. A settings backup is kept.","NVIDIA FPS preset",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        console.SelectedItem="series-s";dlss.SelectedItem="quality";fg.SelectedItem=frameGen;fps.SelectedItem="1000";
        rt.IsChecked=false;water.IsChecked=true;reflection.IsChecked=true;thin.IsChecked=true;
        PersistCurrent();ApplySettings(p);LoadF1Editor(p);Say("Quality preset saved. Play Game to apply; no preload required.");RefreshDashboard();
    }
    private void CopyNvidiaSettings()
    {
        var p=Active();
        RequireRepo(p);var path=SettingsPath(p);
        if(!File.Exists(path))throw new InvalidOperationException("No saved F1 settings yet. Save settings or play first.");
        var keys=new HashSet<string>(NvidiaFpsOverrides().Keys,StringComparer.Ordinal){
            "VICTORY_MENU_CONSOLE","VICTORY_MENU_DLSS","VICTORY_MENU_S_RES","VICTORY_MENU_RES","VICTORY_MENU_FRAMEGEN","VICTORY_MENU_FG_TYPE","VICTORY_MENU_FPS",
            "VICTORY_BVH_BUILDER","VICTORY_WATER_LIGHT","VICTORY_AMBIENT","VICTORY_AMBIENT_SPECULAR","VICTORY_THIN","VICTORY_JOIN_PARTS","VICTORY_ASYNC_SUBMIT",
            "VICTORY_TEXTURE_ROOM_PERCENT","VICTORY_FRAMEGEN_ROOM_RESERVE","VICTORY_NARROW_BARRIERS","VICTORY_CARD_BUFFERS_MIN_KB","VICTORY_DLSS_PRESET","VICTORY_ADVISOR"
        };
        keys.UnionWith(F1Specs.Select(x=>x.Key));
        var values=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var line in File.ReadLines(path)){
            var m=Regex.Match(line,@"^\s*(VICTORY_[A-Z0-9_]+)\s*=(.*)$");
            if(m.Success&&keys.Contains(m.Groups[1].Value))values[m.Groups[1].Value]=m.Groups[2].Value.Trim();
        }
        var report="NVIDIA saved F1 settings (not measured runtime; absent keys use launcher defaults)\n"+string.Join("\n",keys.OrderBy(k=>k).Select(k=>k+"="+(values.TryGetValue(k,out var v)?v:"<launcher default>")));
        Clipboard.SetText(report);Say(report);Say("Settings copied to clipboard.");
    }
    private void Preset(string d,string f){console.SelectedItem="series-s";dlss.SelectedItem=d;fg.SelectedItem=f;fps.SelectedItem="1000";rt.IsChecked=false;water.IsChecked=false;reflection.IsChecked=true;thin.IsChecked=true;}
    private void PersistCurrent()
    {
        if(current<0)return;
        var p=Active();p.Name=string.IsNullOrWhiteSpace(name.Text)?"Profile":name.Text.Trim();if(!string.Equals(p.Repository,repo.Text.Trim(),StringComparison.OrdinalIgnoreCase)){p.BuildPending=false;p.AutoPaused=false;p.BuiltCommit="";localCommit=remoteCommit="";lastCheck=null;}
        p.Repository=repo.Text.Trim();p.Game=game.Text.Trim();p.HybridMode=Choice(hybridMode,"baseline");if(IsLegacyHybrid(p.Repository))p.AutoUpdate=false;
        p.NativeCpu=nativeCpu.IsChecked==true;p.DlssModel=Choice(dlssModel,"default");
        p.ConsoleMode=Choice(console,"series-s");p.Dlss=Choice(dlss,"balanced");p.Fg=p.Dlss=="off"?"0":Choice(fg,"2");if(p.Dlss=="off")fg.SelectedItem="0";p.Fps=Choice(fps,"1000");
        p.RayTracing=rt.IsChecked==true;p.WaterLight=water.IsChecked==true;p.Reflection=reflection.IsChecked==true;p.Thin=thin.IsChecked==true;
        SaveStore();
    }
    private void SaveStore()
    {
        Directory.CreateDirectory(stateDir);store.Selected=Math.Max(0,current);
        var tmp=StatePath+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(store,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,StatePath,true);
    }
    private static string ProfileLabel(Profile p) => p.Name+"  |  "+(string.IsNullOrWhiteSpace(p.Repository)?"Repository not selected":p.Repository);
    private void RefreshProfileLabels(int index)
    {
        bool wasLoading=loading;loading=true;
        try{profiles.ItemsSource=store.Profiles.Select(ProfileLabel).ToArray();profiles.SelectedIndex=index;}
        finally{loading=wasLoading;}
    }
    private void RefreshProfiles(int index)
    {
        RefreshProfileLabels(index);LoadProfile(index);
    }
    private void LoadProfile(int index)
    {
        current=index;localCommit=remoteCommit="";lastCheck=null;var p=Active();name.Text=p.Name;repo.Text=p.Repository;game.Text=p.Game;
        ReadSettings(p);LoadGraphics(p);SaveStore();RefreshDashboard();
        if(updateTimer.IsEnabled)_=Dispatcher.InvokeAsync(async()=>await AutoTick());
    }
    private static bool IsHybridPath(string path)=>!string.IsNullOrWhiteSpace(path)&&File.Exists(Path.Combine(path,"HYBRID.md"));
    private static bool IsManagedHybrid(string path)=>IsHybridPath(path)&&File.Exists(Path.Combine(path,"HYBRID-DEVELOPMENT.md"))&&File.Exists(Path.Combine(path,"Cargo.toml"));
    private static bool IsLegacyHybrid(string path)=>IsHybridPath(path)&&!IsManagedHybrid(path);
    private const string EngineRemote="https://github.com/ShiroeZero/VIctory-Hybrid.git";
    private void AddHybrid(string dir,string gamePath,string sourceRepo)
    {
        var existing=store.Profiles.FindIndex(p=>string.Equals(p.Repository,dir,StringComparison.OrdinalIgnoreCase));
        if(existing>=0){RefreshProfiles(existing);return;}
        var sdk=Active().StreamlineDir;
        if(!File.Exists(Path.Combine(sdk,"sl.interposer.dll")))sdk=Path.Combine(sourceRepo,"nvidia-sdk","Streamline","bin","x64");
        if(!File.Exists(Path.Combine(sdk,"sl.interposer.dll")))
        {
            var detected=Detect();sdk=Path.Combine(detected.Repository,"nvidia-sdk","Streamline","bin","x64");
        }
        if(!File.Exists(Path.Combine(sdk,"sl.interposer.dll")))sdk="";
        var p=new Profile{Name=IsManagedHybrid(dir)?"VIctory-Hybrid (managed)":"VIctory-Hybrid (legacy)",Repository=dir,Game=gamePath,AutoUpdate=IsManagedHybrid(dir),Fg="0",Dlss="balanced",StreamlineDir=sdk,HybridMode="baseline"};
        store.Profiles.Add(p);RefreshProfiles(store.Profiles.Count-1);
    }
    private const string LegacyBase="f4608f0c5d139e0da4f9a47ecfd4be833d264a39";
    private const string ImportedBase="6b1614302b368b187c1c725fb188a7d299f9000d";
    private static readonly string[] LegacyPatchFiles={"crates/victory-gpu/src/host.rs","crates/victory-gpu/src/shadow.rs","HYBRID.md"};
    // A strict allowlist: do not auto-migrate locally customized source trees.
    private static bool LegacyStatusAllowed(string status)
    {
        var lines=status.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        return lines.All(line=>line.Length>3&&(((line.StartsWith(" M ")||line.StartsWith("M  ")||line.StartsWith("MM ")||line.StartsWith("?? "))&&LegacyPatchFiles.Contains(line[3..],StringComparer.Ordinal))||(line.StartsWith("?? ")&&Regex.IsMatch(line[3..],@"^victory-settings\.txt\.bak-[0-9-]+$"))))
            &&lines.Any(line=>line=="?? HYBRID.md");
    }
    private async Task MigrateHybrid()
    {
        var p=Active();
        var dir=Path.TrimEndingDirectorySeparator(RequireRepo(p));
        if(!IsLegacyHybrid(dir))throw new InvalidOperationException("Select the existing legacy Hybrid profile first. Managed clones do not need migration.");
        if(GameRunning(p))throw new InvalidOperationException("Close the game and builds first.");
        if(!Directory.Exists(Path.Combine(dir,".git"))||!File.Exists(Path.Combine(dir,"target","release","victory.exe")))
            throw new InvalidOperationException("Expected a legacy Git clone with a built executable.");
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(await Git(dir,"rev-parse","--show-toplevel")));
        if(!string.Equals(root,dir,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select the actual legacy repository root.");
        if(await Git(dir,"rev-parse","HEAD")!=LegacyBase)throw new InvalidOperationException("Unexpected legacy base commit; no source changes made.");
        var oldBranch=await Git(dir,"branch","--show-current");
        if(oldBranch!="main")throw new InvalidOperationException("Expected legacy main branch; no source changes made.");
        var upstream=(await Git(dir,"remote","get-url","upstream")).TrimEnd('/');
        if(!upstream.Equals("https://github.com/trustno1-coder/VIctory-NVIDIA.git",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unexpected legacy upstream; migration refused.");
        // Git output is trimmed by Must(), so preserve porcelain's leading status space.
        var changed=await Run("git",new[]{"status","--porcelain=v1","--untracked-files=normal"},dir);
        if(changed.Code!=0||!LegacyStatusAllowed(changed.Output))
            throw new InvalidOperationException("Unexpected local files or changes. Migration refused without modifying the source. See activity log.");
        if(MessageBox.Show("Migrate the existing Hybrid in place? The executable path, shader cache, data, SDK and settings stay in the same location. The original source patch and executable are backed up. No preload is started.","Keep existing cache",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        ShowPage("Logs");status.Text="Checking managed engine...";
        var remotes=(await Git(dir,"remote")).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(remotes.Contains("origin")){
            if(!string.Equals(await Git(dir,"remote","get-url","origin"),EngineRemote,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("An unrelated origin exists; migration refused.");
        }else await Git(dir,"remote","add","origin",EngineRemote);
        await Git(dir,"fetch","--no-tags","origin","main:refs/remotes/origin/main");
        await Git(dir,"merge-base","--is-ancestor",ImportedBase,"origin/main");
        // The original installer patch must match the imported source byte-for-byte
        // (Git normalizes configured line endings). Unknown edits stay untouched.
        foreach(var path in LegacyPatchFiles){
            var actual=await Git(dir,"hash-object","--",path);
            var expected=await Git(dir,"rev-parse",ImportedBase+":"+path);
            if(actual!=expected)throw new InvalidOperationException("Legacy file differs from the reviewed installer: "+path+". No source changes made.");
        }
        if(GameRunning(p))throw new InvalidOperationException("Game/build started; migration cancelled.");
        var token=DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        var branch="vicgui-managed-"+token;
        var backupBranch="vicgui-legacy-"+token;
        var exe=Path.Combine(dir,"target","release","victory.exe");
        var exeBackup=exe+".legacy-"+token+".bak";
        File.Copy(exe,exeBackup,false);
        await Git(dir,"branch",backupBranch,oldBranch);
        var before=await Run("git",new[]{"rev-parse","--verify","refs/stash"},dir);
        string stash="";
        bool switched=false;
        var oldName=p.Name;var oldMode=p.HybridMode;var oldAuto=p.AutoUpdate;var oldPending=p.BuildPending;var oldPaused=p.AutoPaused;var oldBuilt=p.BuiltCommit;
        p.BuildPending=true;p.AutoPaused=true;SaveStore();
        try{
            await Git(dir,new[]{"stash","push","--include-untracked","-m","VIC-GUI legacy migration "+token,"--"}.Concat(LegacyPatchFiles).ToArray());
            stash=await Git(dir,"rev-parse","refs/stash");
            if(before.Code==0&&stash==before.Output.Trim())throw new InvalidOperationException("Legacy patch backup was not created.");
            Say("Legacy source backup: "+backupBranch+" + stash "+stash+"; EXE: "+exeBackup);
            var clean=await Git(dir,"status","--porcelain","--untracked-files=no");
            if(clean.Length!=0)throw new InvalidOperationException("Tracked changes remain; migration cancelled.");
            await Git(dir,"switch","--no-overwrite-ignore","-c",branch,"--track","origin/main");
            switched=true;
            if(!IsManagedHybrid(dir))throw new InvalidOperationException("Managed source marker missing.");
            status.Text="Building managed Hybrid in the existing folder...";
            await Build(dir);
            p.BuiltCommit=await Git(dir,"rev-parse","HEAD");p.Name="VIctory-Hybrid (managed)";p.HybridMode="baseline";
            p.AutoUpdate=true;p.AutoPaused=false;p.BuildPending=false;RefreshProfiles(current);
            status.Text="Migration successful — original cache and paths retained";Say(status.Text);ShowPage("Home");
        }catch(Exception migrationError){
            try{
                if(switched)await Git(dir,"switch","--no-overwrite-ignore",oldBranch);
                if(stash.Length>0&&(before.Code!=0||stash!=before.Output.Trim()))await Git(dir,"stash","apply","--index",stash);
                File.Copy(exeBackup,exe,true);
                p.Name=oldName;p.HybridMode=oldMode;p.AutoUpdate=oldAuto;p.BuildPending=oldPending;p.AutoPaused=oldPaused;p.BuiltCommit=oldBuilt;
                RefreshProfiles(current);
                Say("Legacy source and executable restored. Backup retained.");
            }catch(Exception rollbackError){
                p.BuildPending=true;p.AutoPaused=true;SaveStore();
                Say("Migration rollback needs attention. Backups preserved: "+backupBranch+" / "+stash+" / "+exeBackup+" : "+rollbackError.Message);
            }
            throw new InvalidOperationException("Migration failed. See activity log for recovery status.",migrationError);
        }
    }
    private async Task InstallHybrid()
    {
        var source=Active();
        if(GameRunning(source))throw new InvalidOperationException("Close game and builds first.");
        var folder=new OpenFolderDialog{Title="Choose parent folder for managed VIctory-Hybrid"};
        if(folder.ShowDialog()!=true)return;
        var dest=Path.Combine(folder.FolderName,"VIctory-Hybrid-engine");
        if(Directory.Exists(dest)||File.Exists(dest))
        {
            if(!IsManagedHybrid(dest))throw new InvalidOperationException("Destination exists and is not a managed engine clone. No files were changed.");
            AddHybrid(dest,source.Game,source.Repository);
            Say("Existing managed engine selected. Use Build only if needed.");ShowPage("Home");return;
        }
        if(MessageBox.Show("Install from ShiroeZero/VIctory-Hybrid and compile? The existing Hybrid, NVIDIA, game and cache folders are preserved. This is a separate engine profile.","Install managed Hybrid",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        var gamePath=source.Game;var sourceRepo=source.Repository;
        ShowPage("Logs");status.Text="Cloning managed Hybrid...";
        var stage=dest+".install-"+Guid.NewGuid().ToString("N");
        try{
            await Git(folder.FolderName,"clone","--branch","main","--single-branch",EngineRemote,stage);
            if(!IsManagedHybrid(stage)||!File.Exists(Path.Combine(stage,"scripts","play-nvidia.ps1")))
                throw new InvalidOperationException("Engine source import has not been published yet. See VIctory-Hybrid Actions; existing files are untouched.");
            Directory.Move(stage,dest);
            AddHybrid(dest,gamePath,sourceRepo);
            var p=Active();p.BuildPending=true;SaveStore();
            try{
                await Build(dest);p.BuiltCommit=await Git(dest,"rev-parse","HEAD");p.BuildPending=false;p.AutoPaused=false;SaveStore();
                status.Text="Managed Hybrid installed — baseline mode";ShowPage("Home");
            }catch{p.AutoPaused=true;SaveStore();throw;}
        }finally{
            // Only remove a temporary clone created by this operation, never a prior installation.
            try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch{}
        }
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
    private void ApplySettings(Profile p,Dictionary<string,string>? extra=null,HashSet<string>? remove=null)
    {
        RequireScript(p);
        bool nvidia=SupportsNvidiaCurrent(p.Repository);
        if(extra!=null&&!nvidia)throw new InvalidOperationException("NVIDIA FPS overrides are not supported by this profile.");
        if(nvidia&&p.ConsoleMode=="series-s"&&p.Dlss=="dlaa")throw new InvalidOperationException("Series S DLAA is unavailable in this NVIDIA release. Choose Quality, Balanced, Performance or Ultra Performance.");
        var path=SettingsPath(p);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var values=new Dictionary<string,string>{
            ["VICTORY_MENU_CONSOLE"]=p.ConsoleMode,["VICTORY_MENU_DLSS"]=p.Dlss,["VICTORY_MENU_FRAMEGEN"]=p.Fg,
            ["VICTORY_MENU_FPS"]=p.Fps,["VICTORY_MENU_S_RES"]=SeriesSResolution(p.Dlss),
            ["VICTORY_BVH_BUILDER"]=p.RayTracing?"1":"",["VICTORY_WATER_LIGHT"]=p.WaterLight?"":"0",
            ["VICTORY_AMBIENT_SPECULAR"]=p.Reflection?"1":"",["VICTORY_THIN"]=p.Thin?"1":"",
            // Current engine keeps Join Parts independent.
        };
        if(!nvidia){values["VICTORY_MENU_FG_TYPE"]="dlss";values["VICTORY_JOIN_PARTS"]=p.Thin?"8":"";}
        if(IsHybridPath(p.Repository))
        {
            values["VICTORY_HYBRID_SHARED_LOOKUPS"]=p.HybridMode is "lookup" or "both"?"1":"0";
            values["VICTORY_HYBRID_BURY_ASIDE"]=p.HybridMode is "cleanup" or "both"?"1":"0";
            if(IsManagedHybrid(p.Repository))values["VICTORY_HYBRID_COMPACT_UPLOAD"]=p.HybridMode=="compact"?"1":"0";
        }
        if(nvidia)values["VICTORY_DLSS_PRESET"]=p.DlssModel is "auto" or "k" or "j" or "m" or "l"?p.DlssModel:"";
        if(extra!=null)foreach(var kv in extra)values[kv.Key]=kv.Value;
        var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
        lines.RemoveAll(line=>{var m=Regex.Match(line,@"^\s*(VICTORY_[A-Z0-9_]+)\s*=");return m.Success&&(values.ContainsKey(m.Groups[1].Value)||(remove?.Contains(m.Groups[1].Value)??false));});
        lines.AddRange(values.Select(kv=>kv.Key+"="+kv.Value));
        if(File.Exists(path)&&File.ReadAllLines(path).SequenceEqual(lines))return;
        if(File.Exists(path))BackupSettings(path);
        var tmp=path+".vicgui.tmp";File.WriteAllLines(tmp,lines,new UTF8Encoding(false));File.Move(tmp,path,true);
    }
    private async Task Execute(Func<Task> action)
    {
        if(busy)return;busy=true;foreach(var c in locked)c.IsEnabled=false;status.Text="Working...";
        try{PersistCurrent();await action();if(status.Text=="Working..."||status.Text=="Game running")status.Text="Ready";RefreshDashboard();}
        catch(Exception ex){status.Text="Operation failed";Error(ex);}
        finally{busy=false;foreach(var c in locked)c.IsEnabled=true;}
    }
    private async Task Play(bool preload,bool warmUsed=false)
    {
        var p=Active();var dir=RequireRepo(p);var script=RequireScript(p);
        if(!File.Exists(p.Game)||!string.Equals(Path.GetExtension(p.Game),".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select a valid game executable.");
        if(p.BuildPending)throw new InvalidOperationException("Updated source has not built successfully. Use Update & Build or Build only before playing.");
        if(GameRunning(p))throw new InvalidOperationException("A VIctory/game process is already running.");
        if(warmUsed){
            var implementation=NvidiaSettingsScript(dir);
            if(implementation==null||!File.ReadAllText(implementation).Contains("$WarmUsed",StringComparison.Ordinal))throw new InvalidOperationException("This engine does not support Warm Used Pipelines.");
            if(!File.Exists(Path.Combine(dir,"target","release","victory.exe")))throw new InvalidOperationException("Build the engine first.");
        }else{
            if(SupportsNvidiaCurrent(dir)&&File.Exists(SettingsPath(p))){ReadSettings(p);LoadGraphics(p);}else ApplySettings(p);
            if(!File.Exists(Path.Combine(dir,"target","release","victory.exe")))await Build(dir);
        }
        // -File does not reliably propagate a native child exit code. Explicitly relay it.
        static string Q(string value)=>"'"+value.Replace("'","''")+"'";
        var psArgs=new List<string>{Q(script),"-Exe",Q(Path.GetFullPath(p.Game)),"-Dlss",Q(p.Dlss),"-Fps",p.Fps};
        if(p.ConsoleMode=="series-s")psArgs.Add("-SeriesS");
        if(p.Fg!="0")psArgs.AddRange(new[]{"-FrameGen","-FrameGenX",p.Fg,"-FgType","dlss"}); // current saved F1 type overrides this default
        if(warmUsed)psArgs.Add("-WarmUsed");else if(preload)psArgs.Add("-Preload");
        var command="$ErrorActionPreference='Continue'; $global:LASTEXITCODE=0; & "+string.Join(" ",psArgs)+"; $ok=$?; $code=$LASTEXITCODE; if ($code -ne 0) { exit $code }; if (-not $ok) { exit 1 }; exit 0";
        var encoded=Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        status.Text=warmUsed?"Warming recorded pipelines...":"Game running";try{await Must("powershell.exe",new[]{"-NoProfile","-ExecutionPolicy","Bypass","-EncodedCommand",encoded},dir);Say(warmUsed?"Warm Used Pipelines finished.":"Game exited.");if(warmUsed)status.Text="Warm Used completed — ready to play";}
        finally{ReadSettings(p);LoadGraphics(p);SaveStore();}
    }
    private static void OpenDir(string path)
    {
        if(!Directory.Exists(path))throw new DirectoryNotFoundException(path);
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    private static string NativeRustFlags(string? plain,string? encoded,string? cargoFlags)
    {
        if(!string.IsNullOrWhiteSpace(encoded)||!string.IsNullOrWhiteSpace(cargoFlags)||!string.IsNullOrWhiteSpace(plain))throw new InvalidOperationException("Native CPU build requires no inherited RUSTFLAGS, CARGO_ENCODED_RUSTFLAGS or CARGO_BUILD_RUSTFLAGS; uncheck Native CPU to retain custom flags.");
        return "-C target-cpu=native";
    }
    private async Task<(int Code,string Output)> Run(string exe,IEnumerable<string> args,string dir)
    {
        var psi=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var a in args)psi.ArgumentList.Add(a);
        if(exe=="git")psi.Environment["GIT_TERMINAL_PROMPT"]="0";
        if(exe=="cargo"&&current>=0&&Active().NativeCpu){
            string? Env(string key)=>psi.Environment.TryGetValue(key,out var value)?value:null;
            psi.Environment["RUSTFLAGS"]=NativeRustFlags(Env("RUSTFLAGS"),Env("CARGO_ENCODED_RUSTFLAGS"),Env("CARGO_BUILD_RUSTFLAGS"));
            Say("Building for this CPU only: -C target-cpu=native");
        }
        if(exe=="powershell.exe"&&current>=0&&IsHybridPath(dir))
        {
            var data=Path.GetFullPath(dir)+"-data";
            psi.Environment["VICTORY_CACHE_DIR"]=Path.Combine(data,"cache");
            psi.Environment["VICTORY_DATA_DIR"]=Path.Combine(data,"data");
            var sdk=Active().StreamlineDir;
            if(File.Exists(Path.Combine(sdk,"sl.interposer.dll")))psi.Environment["VICTORY_STREAMLINE_DIR"]=sdk;
            else psi.Environment.Remove("VICTORY_STREAMLINE_DIR");
        }
        // Keep the existing launcher-compatible output directory even if user has CARGO_TARGET_DIR set.
        if(exe=="cargo"||exe=="powershell.exe"){psi.Environment["CARGO_TARGET_DIR"]=Path.Combine(dir,"target");var cargoHome=Path.Combine(Path.GetPathRoot(dir)??dir,"Cargo");if(Directory.Exists(cargoHome)&&!psi.Environment.ContainsKey("CARGO_HOME"))psi.Environment["CARGO_HOME"]=cargoHome;}
        using var process=new Process{StartInfo=psi};
        var capture=new StringBuilder();var gate=new object();
        // Game output can be thousands of lines per second. Keep the pipe drained,
        // but don't queue one WPF layout/scroll operation for every engine message.
        // The engine's own on-disk log remains complete.
        bool batch=exe=="powershell.exe";
        var pending=new Queue<string>();int dropped=0;
        var pump=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(500)};
        void Flush(){
            string chunk;int skipped;
            lock(gate){
                if(pending.Count==0&&dropped==0)return;
                chunk=string.Join(Environment.NewLine,pending)+Environment.NewLine;
                pending.Clear();skipped=dropped;dropped=0;
            }
            if(skipped>0)chunk="[Live display skipped "+skipped+" lines; see complete engine log]"+Environment.NewLine+chunk;
            if(log.Text.Length>250000)log.Text=log.Text.Substring(log.Text.Length-150000);
            log.AppendText(chunk);log.ScrollToEnd();
        }
        pump.Tick+=(_,_)=>Flush();
        void Line(string? line){
            if(line==null)return;
            lock(gate){
                if(capture.Length<500000)capture.AppendLine(line);
                if(batch){
                    if(pending.Count==256){pending.Dequeue();dropped++;}
                    pending.Enqueue("["+DateTime.Now.ToString("HH:mm:ss")+"] "+line);
                }
            }
            if(!batch)Dispatcher.BeginInvoke(new Action(()=>Say(line)));
        }
        process.OutputDataReceived+=(_,e)=>Line(e.Data);process.ErrorDataReceived+=(_,e)=>Line(e.Data);
        Say("> "+exe+(exe=="powershell.exe"?" [game launcher]":" "+string.Join(" ",args)));
        if(!process.Start())throw new InvalidOperationException("Could not start "+exe);
        if(batch)pump.Start();
        try{
            process.BeginOutputReadLine();process.BeginErrorReadLine();await process.WaitForExitAsync();process.WaitForExit();
            lock(gate)return(process.ExitCode,capture.ToString());
        }finally{
            pump.Stop();if(batch)Flush();
        }
    }
    private async Task<string> Must(string exe,IEnumerable<string> args,string dir)
    {
        var result=await Run(exe,args,dir);if(result.Code!=0)throw new InvalidOperationException(exe+" exited with code "+result.Code+". See activity log.");
        return result.Output.Trim();
    }
    private Task<string> Git(string dir,params string[] args)=>Must("git",args,dir);
    private async Task<(int Ahead,int Behind)> Fetch(string dir)
    {
        bool legacy=IsLegacyHybrid(dir);string remoteRef=legacy?"upstream/main":"@{upstream}";
        if(IsManagedHybrid(dir))
        {
            var origin=(await Git(dir,"remote","get-url","origin")).TrimEnd('/');
            var expected=EngineRemote.TrimEnd('/');
            if(!string.Equals(origin,expected,StringComparison.OrdinalIgnoreCase)&&!string.Equals(origin,expected[..^4],StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Managed engine origin does not match the configured GitHub repository.");
            var tracking=await Git(dir,"rev-parse","--abbrev-ref","--symbolic-full-name","@{upstream}");
            if(tracking!="origin/main")throw new InvalidOperationException("Managed engine must track origin/main.");
        }
        if(legacy)await Git(dir,"fetch","--prune","upstream");else await Git(dir,"fetch","--prune");
        var counts=(await Git(dir,"rev-list","--left-right","--count","HEAD..."+remoteRef)).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(counts.Length!=2||!int.TryParse(counts[0],out int a)||!int.TryParse(counts[1],out int b))throw new InvalidOperationException("Could not read upstream comparison.");
        localCommit=await Git(dir,"rev-parse","--short","HEAD");remoteCommit=await Git(dir,"rev-parse","--short",remoteRef);
        lastCheck=DateTime.Now;
        if(b>0)await Git(dir,"log","--oneline","-n","15","HEAD.."+remoteRef);
        Say("Local ahead: "+a+" | upstream ahead: "+b);return(a,b);
    }
    private async Task Check()
    {
        var dir=RequireRepo(Active());var c=await Fetch(dir);await Git(dir,"log","-1","--oneline");
        status.Text=c.Behind==0?(c.Ahead==0?"Up to date":"Local branch ahead: "+c.Ahead):"Update available: "+c.Behind+" commit(s).";Say(status.Text);
    }
    // Any running VIctory/title process is a conservative reason to defer mutation.
    private static bool GameRunning(Profile p)
    {
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"victory","game_scarlett_master","cargo","rustc"};
        if(!string.IsNullOrWhiteSpace(p.Game))names.Add(Path.GetFileNameWithoutExtension(p.Game));
        foreach(var n in names)
        {
            var processes=Process.GetProcessesByName(n);
            bool found=processes.Length>0;foreach(var process in processes)process.Dispose();
            if(found)return true;
        }
        return false;
    }
    private static bool CanAuto(Profile p,bool isBusy,bool editing,bool externalRunning)=>!IsLegacyHybrid(p.Repository)&&p.AutoUpdate&&!p.AutoPaused&&!isBusy&&!editing&&!externalRunning&&!string.IsNullOrWhiteSpace(p.Repository);
    private async Task AutoTick()
    {
        if(current<0||busy||loading||page=="Forks"||page=="Graphics"||page=="Maintenance")return;
        var p=Active();
        if(!CanAuto(p,busy,false,GameRunning(p))||!IsReady())return;
        busy=true;foreach(var c in locked)c.IsEnabled=false;status.Text="Checking for updates...";
        try{
            var dir=RequireRepo(p);
            // Verify the selected directory is the actual clone root, not a child of another repository.
            var root=await Git(dir,"rev-parse","--show-toplevel");
            if(!string.Equals(Path.GetFullPath(root),dir,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select the root of a trusted VIctory clone.");
            var c=await Fetch(dir);
            if(c.Ahead>0){status.Text="Auto-update skipped: local branch ahead or diverged";return;}
            if(c.Behind==0&&!p.BuildPending){status.Text="Up to date — automatic check";return;}
            if(GameRunning(p)){status.Text="Update available — deferred while game/build is active";return;}
            await InstallUpdate(dir,p,c,false);
        }
        catch(Exception ex){
            if(p.BuildPending){p.AutoPaused=true;SaveStore();}
            status.Text=p.AutoPaused?"Automatic build failed — retry manually":"Auto-update unavailable — see logs";
            Say("AUTO: "+ex.Message);
        }
        finally{busy=false;foreach(var c in locked)c.IsEnabled=true;RefreshDashboard();}
    }
    private async Task InstallUpdate(string dir,Profile p,(int Ahead,int Behind) c,bool manual)
    {
        if(GameRunning(p))throw new InvalidOperationException("Close VIctory and other builds before updating.");
        var changes=await Git(dir,"status","--porcelain","--untracked-files=no");
        if(changes.Length!=0)throw new InvalidOperationException("Tracked local changes detected. No reset performed.");
        if(c.Ahead!=0)throw new InvalidOperationException("Local branch has commits not in upstream. Automatic update refused.");
        if(GameRunning(p))throw new InvalidOperationException("Game/build started; update deferred.");
        if(c.Behind>0)
        {
            status.Text="Updating "+c.Behind+" commit(s)...";
            p.BuildPending=true;SaveStore();
            await Git(dir,"merge","--ff-only","@{upstream}");
            localCommit=await Git(dir,"rev-parse","--short","HEAD");
        }
        if(c.Behind>0||p.BuildPending||manual)
        {
            p.BuildPending=true;SaveStore();status.Text="Building updated VIctory...";
            try{await Build(dir);p.BuiltCommit=await Git(dir,"rev-parse","HEAD");p.BuildPending=false;p.AutoPaused=false;SaveStore();}
            catch{p.AutoPaused=true;SaveStore();throw;}
        }
        status.Text="Up to date — build successful";
    }
    private async Task Update()
    {
        var p=Active();var dir=RequireRepo(p);
        if(IsLegacyHybrid(dir))throw new InvalidOperationException("Legacy Hybrid: use Manage Forks → Migrate existing Hybrid (keep cache).");
        if(GameRunning(p))throw new InvalidOperationException("Close VIctory and other builds before updating.");
        var c=await Fetch(dir);await InstallUpdate(dir,p,c,true);
    }
    private async Task BuildOnly()
    {
        var p=Active();var dir=RequireRepo(p);
        if(GameRunning(p))throw new InvalidOperationException("Close VIctory and other builds first.");
        p.BuildPending=true;SaveStore();
        try{await Build(dir);p.BuiltCommit=await Git(dir,"rev-parse","HEAD");p.BuildPending=false;p.AutoPaused=false;SaveStore();}
        catch{p.AutoPaused=true;SaveStore();throw;}
    }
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
            Say("Build successful.");status.Text="Build successful — ready to play";
        }
        catch
        {
            if(had&&File.Exists(backup)){File.Copy(backup,exe,true);Say("Previous executable restored; source revision not rolled back.");}
            throw;
        }
    }
}
