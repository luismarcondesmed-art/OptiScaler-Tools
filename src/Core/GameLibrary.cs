using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

internal static partial class Program
{
    internal sealed class InstalledGame {
        [System.Web.Script.Serialization.ScriptIgnore]
        public System.Windows.Media.ImageSource GameIcon {get{
            try{
                string path=IconPath;
                if(path!=null){var image=new System.Windows.Media.Imaging.BitmapImage();image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.DecodePixelWidth=64;image.UriSource=new Uri(path);image.EndInit();image.Freeze();return image;}
                if(File.Exists(Executable))using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Executable)){if(icon!=null){var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,System.Windows.Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());image.Freeze();return image;}}
            }catch(IOException){}catch(ArgumentException){}catch(System.Runtime.InteropServices.ExternalException){}
            return null;
        }}
        public string TechnicalInfo { get { return "DLL: "+(Proxy=="asi"?"OptiScaler.asi / version.dll":(Proxy??"unknown")+".dll")+"\nOptiScaler: "+OptiScaler+"\nStreamline: "+Streamline; } }
        public string IconPath { get { string path=Path.Combine(GameProfileDirectory(Executable),"icon.png");return File.Exists(path)?path:null; } }
        public string Executable {get;set;} public string Name {get;set;} public string NameSource {get;set;}
        public string OptiScaler {get;set;} public string Streamline {get;set;}
        public string Proxy {get;set;} public string PatcherMode {get;set;}
        public string UpdatedUtc {get;set;} public string LastResult {get;set;} public string ErrorCode {get;set;}
        public string CardSummary {get{return (OptiScaler??"Unknown nightly")+"   /   Streamline "+(Streamline??"unknown")+"   /   "+Proxy+"   /   "+Status;}}
        public string Folder {get{return Path.GetDirectoryName(Executable);}}
        public string Status {get{
            if(!File.Exists(Executable))return "Executable missing";
            if(ReadGameManifest(Folder)==null)return "Installation missing";
            if(!File.Exists(Path.Combine(Folder,"OptiScaler.ini")))return "Configuration missing";
            string result=LastResult??"Installed";
            // A newer online nightly only replaces a successful state; failures stay visible.
            if((result=="Installed"||result=="Updated")&&GameUpdateAvailable(this))return "Update available";
            // "Updated" named the last operation, which says nothing about being current.
            if((result=="Installed"||result=="Updated")&&NightlyStamp(LatestKnownNightly()??"")!=null&&NightlyStamp(OptiScaler??"")!=null)return "Up to date";
            return result=="Updated"?"Installed":result;
        }}
        [System.Web.Script.Serialization.ScriptIgnore]
        public bool UpdateAvailable {get{return Status=="Update available";}}
        // The most useful next step for this game, shown as the card's main action.
        [System.Web.Script.Serialization.ScriptIgnore]
        public string PrimaryAction {get{string issue=GameIssueKind(this);return issue=="missing-exe"?"locate":issue!=null?"repair":UpdateAvailable?"update":"configure";}}
        [System.Web.Script.Serialization.ScriptIgnore]
        public string PrimaryLabel {get{string action=PrimaryAction;return action=="locate"?"Locate":action=="repair"?"Repair":action=="update"?"Update":"Configure";}}
        [System.Web.Script.Serialization.ScriptIgnore]
        public bool NeedsAttention {get{return GameIssueKind(this)!=null;}}
    }

    // Detected problems that have a known fix. Order matters: the first match is the one to solve first.
    static string GameIssueKind(InstalledGame game)
    {
        if(game==null)return null;
        if(!File.Exists(game.Executable))return "missing-exe";
        if(ReadGameManifest(game.Folder)==null)return "missing-manifest";
        if(!File.Exists(Path.Combine(game.Folder,"OptiScaler.ini")))return "missing-ini";
        if(game.ErrorCode=="E_PROXY_CHANGED")return "loader-changed";
        if(game.ErrorCode=="W_UNINSTALL_MODIFIED")return "uninstall-modified";
        if(game.LastResult=="Failed")return "failed";
        return null;
    }
    internal sealed class GameLibrary {
        public int schema {get;set;}
        public List<InstalledGame> games {get;set;}
        public List<string> ignoredFolders {get;set;}
        public GameLibrary(){schema=1;games=new List<InstalledGame>();ignoredFolders=new List<string>();}
    }
    static string LibraryPath {get{return Path.Combine(UserProfileRoot,"installed-games.json");}}
    static FileStream LibraryLock(){Directory.CreateDirectory(UserProfileRoot);return new FileStream(Path.Combine(UserProfileRoot,".installed-games.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
    static GameLibrary ReadLibrary(){
        if(!File.Exists(LibraryPath))return new GameLibrary();
        try{var library=Json.Deserialize<GameLibrary>(File.ReadAllText(LibraryPath));if(library==null||library.schema!=1||library.games==null||library.ignoredFolders==null)throw new Exception("Unsupported library format.");
            if(library.games.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Executable)||!Path.IsPathRooted(x.Executable)))throw new Exception("Invalid executable path.");foreach(var game in library.games)ApplyGameTitle(game);return library;
        }catch(Exception e){throw new AppError("E_GAME_LIBRARY",54,"The installed-games list could not be read. The file was kept at "+LibraryPath+". Restore its .bak copy if needed.",e);}
    }
    static void SaveLibrary(GameLibrary library){
        string temp=LibraryPath+".tmp";File.WriteAllText(temp,Json.Serialize(library));
        if(File.Exists(LibraryPath))File.Replace(temp,LibraryPath,LibraryPath+".bak");else File.Move(temp,LibraryPath);
        foreach(var game in library.games)SaveGameProfile(game);
    }
    static InstalledGame LibraryEntry(GameManifest manifest){return new InstalledGame{Executable=Path.GetFullPath(manifest.executable),Name=Path.GetFileNameWithoutExtension(manifest.executable),OptiScaler=manifest.optiscaler,Streamline=manifest.streamline,Proxy=manifest.proxy,PatcherMode=manifest.patcherMode??(manifest.patcher=="disabled"?"off":"auto"),UpdatedUtc=manifest.updatedUtc,LastResult="Installed",ErrorCode="OK"};}
    static void RegisterGame(GameManifest manifest){
        using(var gate=LibraryLock()){
            var library=ReadLibrary();var entry=LibraryEntry(manifest);ApplyGameTitle(entry);library.games.RemoveAll(x=>x.Folder.Equals(entry.Folder,StringComparison.OrdinalIgnoreCase));library.ignoredFolders.RemoveAll(x=>x.Equals(entry.Folder,StringComparison.OrdinalIgnoreCase));library.games.Add(entry);SaveLibrary(library);
        }
        WriteEvent("INFO","GAME_REGISTERED","Game added to the installed-games list.",new{executable=manifest.executable});
    }
    static void ForgetGame(string executable){using(var gate=LibraryLock()){
        var library=ReadLibrary();string folder=Path.GetDirectoryName(Path.GetFullPath(executable));library.games.RemoveAll(x=>x.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase));if(!library.ignoredFolders.Contains(folder,StringComparer.OrdinalIgnoreCase))library.ignoredFolders.Add(folder);SaveLibrary(library);
    }}
    static void DiscoverGames(){
        using(var gate=LibraryLock()){
            var library=ReadLibrary();var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);string configured=Settings.Get("game.executable");if(!string.IsNullOrWhiteSpace(configured))candidates.Add(configured);
            if(Directory.Exists(LogsRoot))foreach(string log in Directory.GetFiles(LogsRoot,"*.jsonl"))foreach(string line in File.ReadLines(log)){
                // Logs grow with every session; parse only the few lines that can name an installed game.
                if(line.IndexOf("GAME_SUCCESS",StringComparison.Ordinal)<0)continue;
                try{var row=Json.Deserialize<Dictionary<string,object>>(line);if(Convert.ToString(row["code"])!="GAME_SUCCESS")continue;var data=(Dictionary<string,object>)row["data"];candidates.Add(Convert.ToString(data["game"]));}catch{}
            }
            bool changed=false;
            foreach(string executable in candidates){
                if(string.IsNullOrWhiteSpace(executable)||!Path.IsPathRooted(executable))continue;string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
                if(library.ignoredFolders.Contains(folder,StringComparer.OrdinalIgnoreCase)||library.games.Any(x=>x.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase)))continue;
                var manifest=ReadGameManifest(folder);if(manifest==null||string.IsNullOrWhiteSpace(manifest.executable)||!SameExecutable(manifest.executable,executable))continue;
                var discovered=LibraryEntry(manifest);ApplyGameTitle(discovered);library.games.Add(discovered);changed=true;
            }
            if(changed)SaveLibrary(library);else foreach(var game in library.games)SaveGameProfile(game);
        }
    }
    static void ImportGame(string executable){
        string full=Path.GetFullPath(executable);var manifest=ReadGameManifest(Path.GetDirectoryName(full));
        if(!File.Exists(full)||manifest==null||string.IsNullOrWhiteSpace(manifest.executable)||!SameExecutable(manifest.executable,full))throw new AppError("E_GAME_IMPORT",54,"Choose an executable previously installed by OptiScaler Tools. Its installation manifest must be beside it.");
        RegisterGame(manifest);
    }
    internal sealed class BatchResult {internal int Updated,Failed,Missing;public override string ToString(){return Updated+" updated, "+Failed+" failed, "+Missing+" missing.";}}
    static int RemoveMissingGames(){
        int removed=0;
        using(var gate=LibraryLock()){
            var library=ReadLibrary();
            var missing=library.games.Where(x=>!File.Exists(x.Executable)).ToList();
            foreach(var game in missing){
                library.games.Remove(game);
                if(!library.ignoredFolders.Contains(game.Folder,StringComparer.OrdinalIgnoreCase))library.ignoredFolders.Add(game.Folder);
                removed++;
            }
            if(removed>0)SaveLibrary(library);
        }
        if(removed>0)WriteEvent("INFO","LIBRARY_PRUNED","Removed "+removed+" missing game entr"+(removed==1?"y":"ies")+" from Installed games.",new{removed=removed});
        return removed;
    }
    static void RelocateGame(string oldExecutable,string newExecutable){
        oldExecutable=Path.GetFullPath(oldExecutable);newExecutable=Path.GetFullPath(newExecutable);
        if(!File.Exists(newExecutable)||!newExecutable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!IsAmd64(newExecutable))
            throw new AppError("E_GAME_EXE",50,"Choose a valid Windows x64 game executable.");
        string oldProfile=GameProfileDirectory(oldExecutable),newProfile=GameProfileDirectory(newExecutable);
        using(var gate=LibraryLock()){
            var library=ReadLibrary();
            var entry=library.games.FirstOrDefault(x=>SameExecutable(x.Executable,oldExecutable));
            if(entry==null)throw new AppError("E_GAME_SELECTION",54,"The original game entry was not found in Installed games.");
            string oldFolder=entry.Folder;
            entry.Executable=newExecutable;
            entry.LastResult=ReadGameManifest(entry.Folder)==null?"Relocated (repair needed)":"Relocated";
            entry.ErrorCode="OK";
            library.games.RemoveAll(x=>x!=entry&&x.Folder.Equals(entry.Folder,StringComparison.OrdinalIgnoreCase));
            library.ignoredFolders.RemoveAll(x=>x.Equals(entry.Folder,StringComparison.OrdinalIgnoreCase));
            if(!oldFolder.Equals(entry.Folder,StringComparison.OrdinalIgnoreCase)&&!library.ignoredFolders.Contains(oldFolder,StringComparer.OrdinalIgnoreCase))
                library.ignoredFolders.Add(oldFolder);
            if(Directory.Exists(oldProfile)&&!oldProfile.Equals(newProfile,StringComparison.OrdinalIgnoreCase)){
                foreach(string name in new[]{"artwork.json","background.cover","icon.png","OptiScaler.ini"}){
                    string src=Path.Combine(oldProfile,name),dst=Path.Combine(newProfile,name);
                    if(File.Exists(src)&&!File.Exists(dst))CopyProfileFile(src,dst);
                }
            }
            SaveLibrary(library);
        }
        WriteEvent("INFO","GAME_RELOCATED","Updated game executable location to "+newExecutable,new{oldExecutable=oldExecutable,newExecutable=newExecutable});
    }
    static void RecordGameResult(string executable,string result,string code){using(var gate=LibraryLock()){
        var library=ReadLibrary();var game=library.games.FirstOrDefault(x=>x.Executable.Equals(executable,StringComparison.OrdinalIgnoreCase));if(game!=null){game.LastResult=result;game.ErrorCode=code;SaveLibrary(library);}
    }}
    static async Task<BatchResult> UpdateAllGames(bool prepare=true,bool helper=true,bool skipMissing=false,bool repairMissing=false){
        List<InstalledGame> games;using(var gate=AcquireLock()){Organize();DiscoverGames();games=ReadLibrary().games.ToList();}
        var result=new BatchResult();if(games.Count==0){WriteEvent("INFO","BATCH_EMPTY","No managed games are registered.",null);return result;}
        WriteEvent("INFO","BATCH_START","Updating "+games.Count+" registered games. Game INI values and load methods will be retained.",null);
        if(prepare && games.Any(game=>!UsesPathTracingPackage(ReadGameManifest(game.Folder))))
            using(var gate=AcquireLock()){RefreshDlssEnablerFromDownloads();await Install();}
        foreach(var game in games){
            try{
                if(!File.Exists(game.Executable)){result.Missing++;RecordGameResult(game.Executable,"Missing","E_GAME_MISSING");WriteEvent("WARN","E_GAME_MISSING","Skipping a missing game or installation: "+game.Executable,null);continue;}
                var manifest=ReadGameManifest(game.Folder);
                if(manifest==null){
                    // The game's own updater can replace the whole folder. Such games are expected to need OptiScaler again.
                    if(!repairMissing&&!IsAdaptedGame(game.Executable)){result.Missing++;RecordGameResult(game.Executable,"Missing","E_GAME_MISSING");WriteEvent("WARN","E_GAME_MISSING","Skipping a missing game or installation: "+game.Executable,null);continue;}
                    await UpdateOneGame(game.Executable,false,helper,null,true);
                    result.Updated++;continue;
                }
                if(string.IsNullOrWhiteSpace(manifest.executable)||!SameExecutable(manifest.executable,game.Executable)){
                    if(!repairMissing)throw new AppError("E_GAME_IDENTITY",54,"The game's installation manifest belongs to a different executable.");
                    await UpdateOneGame(game.Executable,false,helper,null,true);
                    result.Updated++;continue;
                }
                string package=GameUpdatePackage(manifest,null);
                if(package==null)throw new AppError("E_PACKAGE",30,"No prepared package is available.");
                WriteEvent("INFO","BATCH_GAME","Updating "+game.Name,new{executable=game.Executable,package=package});
                if(helper)RunSetupProcess(game.Executable,package,game.Proxy,game.PatcherMode,true);
                else using(var gate=AcquireLock())await InstallGame(game.Executable,package,game.Proxy,game.PatcherMode,true);
                RecordGameResult(game.Executable,"Updated","OK");result.Updated++;
            }catch(Exception e){result.Failed++;RecordGameResult(game.Executable,"Failed",ErrorCode(e));WriteEvent("WARN","BATCH_GAME_FAILED","Could not update "+game.Name+": "+DescribeException(e),new{executable=game.Executable,code=ErrorCode(e),exitCode=ExitCode(e)});}
        }
        WriteEvent("INFO","BATCH_COMPLETE",result.ToString(),new{updated=result.Updated,failed=result.Failed,missing=result.Missing});
        if(result.Failed>0||(!skipMissing&&result.Missing>0))throw new AppError("E_BATCH_PARTIAL",55,"Update all completed: "+result+" See per-game results and logs.");return result;
    }
    static void PreserveGameSettings(string game,string staging,string executable=null){
        string current=Path.Combine(game,"OptiScaler.ini"),next=Path.Combine(staging,"OptiScaler.ini");
        if(!File.Exists(current)&&!string.IsNullOrWhiteSpace(executable)){
            string snapshot=Path.Combine(GameProfileDirectory(executable),"OptiScaler.ini");
            if(File.Exists(snapshot)){current=snapshot;WriteEvent("WARN","W_INI_RECOVERED","Recovered missing OptiScaler.ini from the saved user profile.",new{executable=executable});}
        }
        if(!File.Exists(current))throw new AppError("E_INI_PATH",40,"The installed INI is missing; restore it or use Repair / Reinstall before updating this game.");
        var defaults=new IniDocument(next).Entries();File.Copy(current,next,true);var retained=new IniDocument(next);var keys=new HashSet<string>(retained.Entries().Select(x=>x.Id),StringComparer.OrdinalIgnoreCase);bool added=false;
        foreach(var field in defaults)if(keys.Add(field.Id)){retained.Set(field.Section,field.Key,field.Value,field.Description);added=true;}if(added)retained.Save(false);
        WriteEvent("INFO","INI_RETAINED","Retained this game's INI values and comments; added newly introduced settings.",null);
    }
}



