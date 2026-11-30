using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace VicGui;

public sealed partial class MainWindow
{
    private sealed record CleanupItem(string Path,string Kind,bool DefaultSelected,bool Folder);
    private sealed record CleanupPreview(CleanupItem Item,long Bytes);
    private static string FullCleanupPath(string p)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
    private static bool InsideCleanup(string path,string root)
    {
        path=FullCleanupPath(path);root=FullCleanupPath(root);
        return string.Equals(path,root,StringComparison.OrdinalIgnoreCase)||
            path.StartsWith(Path.EndsInDirectorySeparator(root)?root:root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    private static bool CleanupOverlap(string a,string b)=>InsideCleanup(a,b)||InsideCleanup(b,a);

    // Do not follow junctions, symlinks or other reparse points, including
    // ancestors of a custom cache path. Refuse network/device paths.
    private static void CheckCleanupPath(string path)
    {
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal))
            throw new IOException("Not a local absolute path.");
        path=FullCleanupPath(path);
        if(string.Equals(path,Path.GetPathRoot(path),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Drive root is protected.");
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p)){
            if(File.Exists(p)||Directory.Exists(p)){
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Reparse point: "+p);
            }
        }
    }
    private static void CheckCleanupTree(string path)
    {
        CheckCleanupPath(path);
        foreach(var entry in Directory.EnumerateFileSystemEntries(path)){
            CheckCleanupPath(entry);
            if(Directory.Exists(entry))CheckCleanupTree(entry);
        }
    }
    private static long CleanupSize(string path)
    {
        CheckCleanupPath(path);
        if(File.Exists(path))return new FileInfo(path).Length;
        long size=0;
        foreach(var entry in Directory.EnumerateFileSystemEntries(path)){
            CheckCleanupPath(entry);
            size=checked(size+(Directory.Exists(entry)?CleanupSize(entry):new FileInfo(entry).Length));
        }
        return size;
    }
    private static void DeleteCleanupItem(CleanupItem item)
    {
        CheckCleanupPath(item.Path);
        if(item.Folder){
            // Preflight the entire tree again before mutation. Delete entries
            // individually with a fresh reparse check; never recurse blindly.
            if(!Directory.Exists(item.Path))return;
            CheckCleanupTree(item.Path);
            DeleteCleanupTree(item.Path);
        }else if(File.Exists(item.Path))File.Delete(item.Path);
    }
    private static void DeleteCleanupTree(string path)
    {
        CheckCleanupPath(path);
        foreach(var entry in Directory.EnumerateFileSystemEntries(path)){
            CheckCleanupPath(entry);
            if(Directory.Exists(entry))DeleteCleanupTree(entry);
            else File.Delete(entry);
        }
        CheckCleanupPath(path);
        Directory.Delete(path,false);
    }

    private static List<CleanupItem> CleanupCandidates(IEnumerable<Profile> profiles,string launcherState,List<string> notes)
    {
        var all=profiles.ToArray();
        var found=new Dictionary<string,CleanupItem>(StringComparer.OrdinalIgnoreCase);
        var games=new List<string>();var repos=new List<string>();var protectedPaths=new List<string>();
        foreach(var p in all){
            if(Path.IsPathFullyQualified(p.Game)){
                var parent=Path.GetDirectoryName(FullCleanupPath(p.Game));
                if(parent!=null)games.Add(parent);
            }
            if(Path.IsPathFullyQualified(p.Repository))repos.Add(FullCleanupPath(p.Repository));
            if(Path.IsPathFullyQualified(p.StreamlineDir))protectedPaths.Add(FullCleanupPath(p.StreamlineDir));
        }
        foreach(var key in new[]{"VICTORY_GAME_DIR","VICTORY_STREAMLINE_DIR","VICTORY_FIDELITYFX_DIR"}){
            var value=Environment.GetEnvironmentVariable(key);
            if(!string.IsNullOrWhiteSpace(value)&&Path.IsPathFullyQualified(value))protectedPaths.Add(FullCleanupPath(value));
        }
        foreach(var folder in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
            var value=Environment.GetFolderPath(folder);
            if(!string.IsNullOrWhiteSpace(value))protectedPaths.Add(FullCleanupPath(value));
        }
        var userRoot=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var engineHomes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(!string.IsNullOrWhiteSpace(local))engineHomes.Add(Path.Combine(local,"victory"));
        var home=Environment.GetEnvironmentVariable("VICTORY_HOME");
        if(!string.IsNullOrWhiteSpace(home)){
            if(Path.IsPathFullyQualified(home))engineHomes.Add(FullCleanupPath(home));
            else notes.Add("Relative VICTORY_HOME not scanned: "+home);
        }
        void Add(string path,string kind,bool selected,bool folder=true)
        {
            if(!Path.IsPathFullyQualified(path)){notes.Add("Relative path skipped: "+path);return;}
            path=FullCleanupPath(path);
            if(!(folder?Directory.Exists(path):File.Exists(path)))return;
            if(games.Any(g=>CleanupOverlap(path,g))||protectedPaths.Any(g=>CleanupOverlap(path,g))||
                repos.Any(r=>InsideCleanup(r,path))||(!string.IsNullOrWhiteSpace(userRoot)&&InsideCleanup(userRoot,path))||
                InsideCleanup(launcherState,path)){
                notes.Add("Protected or overlapping path skipped: "+path);return;
            }
            try{CheckCleanupPath(path);}
            catch(Exception ex){notes.Add("Skipped "+path+": "+ex.Message);return;}
            if(found.TryGetValue(path,out var prior)){
                // A persistent/optional category must not become preselected
                // just because the same location was also configured as cache.
                found[path]=prior with {DefaultSelected=prior.DefaultSelected&&selected,Kind=prior.Kind+" / "+kind};
            }else found.Add(path,new CleanupItem(path,kind,selected,folder));
        }
        foreach(var dir in engineHomes){
            if(string.Equals(dir,Path.GetPathRoot(dir),StringComparison.OrdinalIgnoreCase)||
               string.Equals(dir,userRoot,StringComparison.OrdinalIgnoreCase)||
               string.Equals(dir,local,StringComparison.OrdinalIgnoreCase)){
                notes.Add("Broad VICTORY_HOME skipped: "+dir);continue;
            }
            Add(Path.Combine(dir,"cache"),"Engine cache (recreated)",true);
            Add(Path.Combine(dir,"logs"),"Engine logs",true);
            Add(Path.Combine(dir,"data"),"Persistent title data / saves — IRREVERSIBLE",false);
            Add(Path.Combine(dir,"victory-settings.txt"),"Saved F1 settings",false,false);
        }
        foreach(var key in new[]{"VICTORY_CACHE_DIR","VICTORY_DATA_DIR"}){
            var value=Environment.GetEnvironmentVariable(key);
            if(string.IsNullOrWhiteSpace(value))continue;
            // An arbitrary environment path may contain unrelated files.
            // Only dedicated conventional cache/data folder names are offered.
            var isCache=key=="VICTORY_CACHE_DIR";
            if(!Path.IsPathFullyQualified(value)||!string.Equals(Path.GetFileName(FullCleanupPath(value)),isCache?"cache":"data",StringComparison.OrdinalIgnoreCase)){
                notes.Add("Custom "+key+" not automatically cleaned: "+value);continue;
            }
            Add(value,isCache?"Configured cache":"Configured persistent data / saves — IRREVERSIBLE",isCache);
        }
        foreach(var p in all){
            if(!Path.IsPathFullyQualified(p.Repository)||!Directory.Exists(p.Repository))continue;
            var dir=FullCleanupPath(p.Repository);
            // Build outputs only for a recognizable engine source tree.
            if(!File.Exists(Path.Combine(dir,"Cargo.toml"))||!File.Exists(Path.Combine(dir,"scripts","play-nvidia.ps1")))continue;
            Add(Path.Combine(dir,"target"),"Build output (includes executable; rebuild required)",false);
            Add(Path.Combine(dir,"victory-settings.txt"),"Saved F1 settings",false,false);
            if(IsHybridPath(dir)){
                Add(Path.Combine(dir+"-data","cache"),"Hybrid cache",true);
                Add(Path.Combine(dir+"-data","data"),"Hybrid persistent data / saves — IRREVERSIBLE",false);
            }
            try{
                CheckCleanupPath(dir);
                foreach(var file in Directory.EnumerateFiles(dir,"victory-settings.txt.bak-*",SearchOption.TopDirectoryOnly))
                    Add(file,"F1 settings backup",false,false);
            }catch(Exception ex){notes.Add("Settings backups not scanned: "+ex.Message);}
        }
        Add(Path.Combine(launcherState,"launcher-update.log"),"Launcher update log",true,false);
        // Nested targets would inflate estimates or delete an unselected item.
        // Refuse both rather than silently expand the confirmed scope.
        var items=found.Values.ToArray();
        var overlap=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<items.Length;i++)for(int j=i+1;j<items.Length;j++)
            if(CleanupOverlap(items[i].Path,items[j].Path)){overlap.Add(items[i].Path);overlap.Add(items[j].Path);}
        foreach(var path in overlap)notes.Add("Nested cleanup targets skipped: "+path);
        return items.Where(x=>!overlap.Contains(x.Path)).OrderBy(x=>x.Kind).ThenBy(x=>x.Path).ToList();
    }
    private static string CleanupAmount(long bytes)=>bytes>=1073741824L?$"{bytes/1073741824d:N2} GiB":$"{bytes/1048576d:N2} MiB";
    private Task MasterCleanup()=>CleanGeneratedData(true);
    private Task CleanGeneratedData()=>CleanGeneratedData(false);
    private static bool MasterIncludes(CleanupItem item)=>!item.Kind.Contains("IRREVERSIBLE",StringComparison.Ordinal);
    private async Task CleanGeneratedData(bool master)
    {
        if(store.Profiles.Any(GameRunning)||launcherChecking||closingForUpdate)
            throw new InvalidOperationException("Close every engine/game/build and finish launcher updates first.");
        var notes=new List<string>();
        var profilesSnapshot=store.Profiles.ToArray();
        status.Text="Scanning generated data...";
        var items=await Task.Run(()=>{
            var result=new List<CleanupPreview>();
            foreach(var item in CleanupCandidates(profilesSnapshot,stateDir,notes)){
                try{result.Add(new CleanupPreview(item,CleanupSize(item.Path)));}
                catch(Exception ex){notes.Add("Skipped "+item.Path+": "+ex.Message);}
            }
            return result;
        });
        if(items.Count==0){
            MessageBox.Show("No eligible generated files found.\n"+string.Join("\n",notes),"Clean generated data");return;
        }
        var dialog=new Window{Owner=this,Title=master?"Master cleanup — confirm all generated data":"Clean generated data — review before deleting",Width=780,Height=590,MinWidth=570,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel{Margin=new Thickness(18)};dialog.Content=root;
        var header=new TextBlock{Text=master?"All detected cache, logs, build outputs and saved engine settings will be deleted. Saves, game files, SDKs, source and launcher profiles are retained. Build outputs include the engine executable: rebuilding is required. Shaders may need to compile again. Review the paths, then confirm once.":"Choose files to permanently delete. Default: cache and logs. Optional: builds, settings and title data including saves. Source, game files, SDKs and launcher profiles are retained. Cache deletion may cause stutter while it rebuilds.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};
        DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var total=new TextBlock{Margin=new Thickness(0,8,0,8)};footer.Children.Add(total);
        var buttons=new WrapPanel();footer.Children.Add(buttons);
        var allSafe=new Button{Content="Select cache & logs",Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,8,0)};buttons.Children.Add(allSafe);
        var clear=new Button{Content="Clear selection",Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,8,0)};buttons.Children.Add(clear);
        if(master){allSafe.Visibility=Visibility.Collapsed;clear.Visibility=Visibility.Collapsed;}
        var delete=new Button{Content=master?"Confirm master cleanup":"Delete selected",Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,8,0)};buttons.Children.Add(delete);
        var cancel=new Button{Content="Cancel",IsCancel=true,Padding=new Thickness(10,6,10,6)};buttons.Children.Add(cancel);
        var body=new StackPanel();root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var checks=new List<(CheckBox Box,CleanupPreview Preview)>();
        void Recount(){
            var selected=checks.Where(x=>x.Box.IsChecked==true).ToArray();
            total.Text=$"{selected.Length} selected • {CleanupAmount(selected.Sum(x=>x.Preview.Bytes))} estimated file size";
            delete.IsEnabled=selected.Length>0;
        }
        foreach(var item in items){
            var box=new CheckBox{IsChecked=master?MasterIncludes(item.Item):item.Item.DefaultSelected,IsEnabled=!master,Margin=new Thickness(0,0,0,10),
                Content=new TextBlock{Text=item.Item.Kind+" — "+CleanupAmount(item.Bytes)+"\n"+item.Item.Path,TextWrapping=TextWrapping.Wrap}};
            body.Children.Add(box);checks.Add((box,item));box.Checked+=(_,_)=>Recount();box.Unchecked+=(_,_)=>Recount();
        }
        if(notes.Count>0)body.Children.Add(new TextBlock{Text="Not included:\n"+string.Join("\n",notes),TextWrapping=TextWrapping.Wrap});
        body.Children.Add(new TextBlock{Text="Custom locations defined only in victory.toml, unregistered installations, shared Cargo/NVIDIA driver caches, SDKs and unrelated folders are not automatically scanned.",TextWrapping=TextWrapping.Wrap});
        allSafe.Click+=(_,_)=>{foreach(var x in checks)x.Box.IsChecked=x.Preview.Item.DefaultSelected;Recount();};
        clear.Click+=(_,_)=>{foreach(var x in checks)x.Box.IsChecked=false;Recount();};
        delete.Click+=(_,_)=>{
            var selected=checks.Where(x=>x.Box.IsChecked==true).Select(x=>x.Preview.Item).ToArray();
            if(selected.Length==0)return;
            if(!master&&MessageBox.Show(dialog,"Permanently delete these "+selected.Length+" targets?\n\n"+string.Join("\n",selected.Select(x=>x.Kind+": "+x.Path))+"\n\nThis cannot be undone.","Confirm cleanup",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            if(selected.Any(x=>x.Kind.Contains("IRREVERSIBLE",StringComparison.Ordinal))&&
               MessageBox.Show(dialog,"Selected persistent data may include your game saves. Delete those saves as well?","Confirm save deletion",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            dialog.DialogResult=true;
        };
        if(master)body.Children.Add(new TextBlock{Text="Master cleanup preserves persistent title data. To deliberately erase saves, use Advanced cleanup.",TextWrapping=TextWrapping.Wrap});
        Recount();
        if(dialog.ShowDialog()!=true)return;
        if(store.Profiles.Any(GameRunning))throw new InvalidOperationException("An engine/game/build started; cleanup cancelled.");
        var selected=checks.Where(x=>x.Box.IsChecked==true).Select(x=>x.Preview).ToArray();
        // Prevent automatic rebuild of explicitly removed build output.
        foreach(var p in store.Profiles.Where(p=>Path.IsPathFullyQualified(p.Repository))){
            if(selected.Any(x=>x.Item.Kind.Contains("Build output",StringComparison.Ordinal)&&string.Equals(x.Item.Path,FullCleanupPath(Path.Combine(p.Repository,"target")),StringComparison.OrdinalIgnoreCase))){
                p.BuildPending=true;p.AutoPaused=true;p.BuiltCommit="";
            }
        }
        SaveStore();
        status.Text="Deleting selected data...";
        var results=await Task.Run(()=>{
            var messages=new List<string>();int done=0;long estimated=0;
            foreach(var item in selected){
                try{
                    if(profilesSnapshot.Any(GameRunning))throw new IOException("Engine/game/build started; remaining cleanup refused.");
                    DeleteCleanupItem(item.Item);done++;estimated+=item.Bytes;
                    messages.Add("Removed: "+item.Item.Path);
                }catch(Exception ex){messages.Add("Not fully removed: "+item.Item.Path+" — "+ex.Message);}
            }
            return (done,estimated,messages);
        });
        foreach(var message in results.messages)Say(message);
        ReloadGraphics();RefreshDashboard();
        status.Text=$"Cleanup: {results.done}/{selected.Length} targets removed";
        MessageBox.Show(status.Text+"\nEstimated selected file size removed: "+CleanupAmount(results.estimated)+"\nSee Logs for any failures. Actual free disk space may differ.","Cleanup result");
    }
    private static bool CleanupSelfTest(string dir)
    {
        var root=Path.Combine(dir,"cleanup-test");Directory.CreateDirectory(root);
        var cache=Path.Combine(root,"cache");Directory.CreateDirectory(cache);
        var data=Path.Combine(root,"data");Directory.CreateDirectory(data);
        var save=Path.Combine(data,"save.bin");File.WriteAllText(save,"keep");
        File.WriteAllBytes(Path.Combine(cache,"shader.bin"),new byte[37]);
        if(CleanupSize(cache)!=37||!InsideCleanup(save,data)||InsideCleanup(data,cache)||!CleanupOverlap(data,save))return false;
        if(!MasterIncludes(new CleanupItem(cache,"Engine cache",true,true))||
           !MasterIncludes(new CleanupItem(cache,"Build output",false,true))||
           !MasterIncludes(new CleanupItem(cache,"F1 settings backup",false,false))||
           MasterIncludes(new CleanupItem(data,"Persistent title data / saves — IRREVERSIBLE",false,true))||
           MasterIncludes(new CleanupItem(data,"Configured cache / Persistent title data — IRREVERSIBLE",false,true)))return false;
        DeleteCleanupItem(new CleanupItem(cache,"cache",true,true));
        if(Directory.Exists(cache)||File.ReadAllText(save)!="keep")return false;
        try{CheckCleanupPath(Path.GetPathRoot(root)!);return false;}catch(IOException){}
        return true;
    }
}
