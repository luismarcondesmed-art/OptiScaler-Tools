using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
internal static partial class Program {
    static string KeepInstalledPatcher(string installed,string staging,string otherwise) {
        if(!File.Exists(installed)||!IsAmd64(installed))return otherwise;
        string target=Path.Combine(staging,"OptiScaler","plugins","OptiPatcher.asi");Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(installed,target,true);
        var ini=new IniDocument(Path.Combine(staging,"OptiScaler.ini"));ini.Set("Plugins","LoadAsiPlugins","true");ini.Save(false);
        WriteEvent("WARN","PATCHER_RETAINED","Kept the existing x64 OptiPatcher and enabled ASI loading; latest rolling version was not installed.",new{reason=otherwise,sha256=Hash(target)});return "retained-local";
    }
    static async Task RefreshGamePatcher(string executable) {
        EnsureGameClosed(executable);
        var m=ManagedGame(executable);string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
        string work=Path.Combine(DataRoot,"patcher-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
        string backup=Path.Combine(BackupRoot,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-patcher-"+Guid.NewGuid().ToString("N"));
        try {
            string ini=Contained(folder,"OptiScaler.ini");
            if(!File.Exists(ini))throw new AppError("E_INI_PATH",40,"OptiScaler.ini is missing from the game folder. Use Repair / Reinstall before refreshing OptiPatcher.");
            File.Copy(ini,Path.Combine(work,"OptiScaler.ini"));
            string result=await AddPatcher(executable,work,"auto");string relative="OptiScaler\\plugins\\OptiPatcher.asi",target=Contained(work,relative);
            using(var gameLock=LockGameFolder(folder))
            using(var tx=new FileTransaction(folder,backup)) {
                if(File.Exists(target)){tx.Put(target,relative);m.files[relative]=Hash(target);tx.Put(Path.Combine(work,"OptiScaler.ini"),"OptiScaler.ini");m.files["OptiScaler.ini"]=Hash(Path.Combine(work,"OptiScaler.ini"));}
                m.patcher=result;m.patcherMode="auto";m.backup=backup;m.updatedUtc=DateTime.UtcNow.ToString("o");
                string manifest=Path.Combine(work,"OptiScaler-Tools.install.json");File.WriteAllText(manifest,Json.Serialize(m));tx.Put(manifest,"OptiScaler-Tools.install.json");tx.Commit();
            }
            RegisterGame(m);WriteEvent("INFO","PATCHER_RESULT","OptiPatcher: "+result,new{executable=executable,result=result});
        }finally{if(Directory.Exists(work))Directory.Delete(work,true);}
    }
    static GameManifest ReadProfileManifest(string executable) {
        try { return Json.Deserialize<GameManifest>(File.ReadAllText(Path.Combine(GameProfileDirectory(executable),"installation.json"))); }
        catch { return null; }
    }
    static GameManifest ManagedGame(string executable,bool allowProfileFallback=true) {
        executable=Path.GetFullPath(executable);
        string folder=Path.GetDirectoryName(executable);
        var m=ReadGameManifest(folder);
        if(m!=null&&m.files!=null&&!string.IsNullOrEmpty(m.executable)&&SameExecutable(m.executable,executable))return m;
        if(allowProfileFallback&&File.Exists(executable)) {
            var recovered=ReadProfileManifest(executable);
            if(recovered!=null&&recovered.files!=null&&!string.IsNullOrEmpty(recovered.executable)&&SameExecutable(recovered.executable,executable)) {
                WriteEvent("WARN","W_MANIFEST_RECOVERED","Recovered the missing game installation manifest from the saved user profile.",new{executable=executable});
                return recovered;
            }
        }
        throw new AppError("E_GAME_IDENTITY",54,"A matching managed installation is required. Use Repair / Reinstall to bypass this check.");
    }
    static async Task UpdateOneGame(string executable,bool prepare=true,bool worker=true,string requestedPackage=null,bool forceReinstall=false) {
        executable=Path.GetFullPath(executable);
        // Check before downloading or preparing anything.
        EnsureGameClosed(executable);
        GameManifest m=null;
        try { m=ManagedGame(executable); }
        catch(AppError e) {
            if(!forceReinstall||e.Code!="E_GAME_IDENTITY")throw;
            if(!File.Exists(executable))throw new AppError("E_GAME_EXE",50,"The game executable was not found on disk: "+executable);
            var saved=ReadLibrary().games.FirstOrDefault(x=>SameExecutable(x.Executable,executable));
            m=new GameManifest {
                executable=executable,
                proxy=saved!=null&&!string.IsNullOrWhiteSpace(saved.Proxy)?saved.Proxy:"auto",
                patcherMode=saved!=null&&!string.IsNullOrWhiteSpace(saved.PatcherMode)?saved.PatcherMode:"auto",
                optiscaler=saved==null?null:saved.OptiScaler,
                files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
            };
            WriteEvent("WARN","W_BYPASS_REINSTALL","Bypassing missing installation manifest and repairing "+Path.GetFileName(executable)+".",new{executable=executable,proxy=m.proxy});
        }
        if(prepare && (requestedPackage=="" || requestedPackage==null && !UsesPathTracingPackage(m)))
            using(var gate=AcquireLock()){RefreshDlssEnablerFromDownloads();await Install();}
        string package=GameUpdatePackage(m,requestedPackage);
        // A chosen official nightly is not rebuilt, but it still receives the current DLSS Enabler.
        if(prepare && !string.IsNullOrEmpty(requestedPackage)) {
            var chosen=ReadPreparedPackage(package);
            if(chosen!=null && !chosen.IsPathTracing)using(var gate=AcquireLock())RefreshDlssEnablerFromDownloads();
        }
        string folder=Path.GetDirectoryName(executable);
        bool hasIni=File.Exists(Path.Combine(folder,"OptiScaler.ini"))||File.Exists(Path.Combine(GameProfileDirectory(executable),"OptiScaler.ini"));
        bool preserve=forceReinstall?hasIni:true;
        string proxy=string.IsNullOrWhiteSpace(m.proxy)?"auto":m.proxy;
        if(forceReinstall && proxy!="auto") {
            try { SelectProxy(folder,proxy,m); }
            catch(AppError e) { if(e.Code=="E_PROXY_CONFLICT"){WriteEvent("WARN","W_PROXY_FALLBACK","Previous proxy "+proxy+" conflicted; falling back to automatic proxy selection.",new{executable=executable});proxy="auto";} else throw; }
        }
        if(worker)RunSetupProcess(executable,package,proxy,m.patcherMode??"auto",preserve);
        else using(var gate=AcquireLock())await InstallGame(executable,package,proxy,m.patcherMode??"auto",preserve);
        RecordGameResult(executable,"Updated","OK");
    }
    // A proxy change copies only the loader. It does not rebuild or upgrade the game package.
    static void ChangeGameProxy(string executable,string requested,bool forceRepair=false) {
        EnsureGameClosed(executable);
        var m=ManagedGame(executable);string folder=Path.GetDirectoryName(Path.GetFullPath(executable));
        string old=m.proxy=="dxgi"?"dxgi.dll":m.proxy=="asi"?"OptiScaler.asi":"winmm.dll";
        string source=Contained(folder,old);
        bool loaderValid=m.files.ContainsKey(old)&&File.Exists(source)&&Hash(source)==m.files[old];
        if(!loaderValid) {
            if(!forceRepair)throw new AppError("E_PROXY_CHANGED",51,"The installed loader was modified or is missing. Restore it or enable loader repair before changing proxy.");
            string package=GameUpdatePackage(m,null);
            if(string.IsNullOrEmpty(package)||!File.Exists(Path.Combine(package,"OptiScaler.dll")))
                throw new AppError("E_PACKAGE",30,"No prepared package is available to repair the loader.");
            source=Path.Combine(package,"OptiScaler.dll");
            WriteEvent("WARN","W_PROXY_REPAIRED","Bypassed modified/missing loader check by sourcing OptiScaler.dll from "+Path.GetFileName(package)+".",new{executable=executable,oldProxy=m.proxy,requested=requested});
        }
        string proxy=SelectProxy(folder,requested,m);if(proxy==m.proxy&&loaderValid)return;
        string name=proxy=="dxgi"?"dxgi.dll":proxy=="asi"?"OptiScaler.asi":"winmm.dll";
        string backup=Path.Combine(BackupRoot,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-proxy-"+Guid.NewGuid().ToString("N"));
        string scratch=Path.Combine(DataRoot,"proxy-original-"+Guid.NewGuid().ToString("N"));
        var missingBackups=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string originalLoader=OriginalBeforeInstall(m,folder,old,scratch,missingBackups);
        string originalAsi=m.proxy=="asi"?OriginalBeforeInstall(m,folder,"version.dll",scratch,missingBackups):null;
        string temp=Path.Combine(DataRoot,"proxy-"+Guid.NewGuid().ToString("N")+".json");
        using(var gameLock=LockGameFolder(folder))
        using(var tx=new FileTransaction(folder,backup))try {
            tx.Put(source,name);m.files[name]=Hash(source);
            if(!name.Equals(old,StringComparison.OrdinalIgnoreCase)) {
                m.files.Remove(old);
                if(loaderValid) { if(originalLoader!=null)tx.Put(originalLoader,old);else tx.Remove(old); }
            }
            if(proxy=="asi"){string loader=Path.Combine(SourceRoot,"asi_loader","asiloader.dll");tx.Put(loader,"version.dll");m.files["version.dll"]=Hash(loader);}
            else if(m.proxy=="asi"&&m.files.ContainsKey("version.dll")&&File.Exists(Contained(folder,"version.dll"))&&Hash(Contained(folder,"version.dll"))==m.files["version.dll"]){if(originalAsi!=null)tx.Put(originalAsi,"version.dll");else tx.Remove("version.dll");m.files.Remove("version.dll");}
            m.proxy=proxy;m.backup=backup;m.updatedUtc=DateTime.UtcNow.ToString("o");File.WriteAllText(temp,Json.Serialize(m));tx.Put(temp,"OptiScaler-Tools.install.json");tx.Commit();
        }finally{if(File.Exists(temp))File.Delete(temp);if(Directory.Exists(scratch))Directory.Delete(scratch,true);}
        RegisterGame(m);WriteEvent("INFO","PROXY_CHANGED","Game load method changed to "+proxy+". Game INI and installed version were kept.",new{executable=executable,backup=backup,repaired=!loaderValid});
    }
    sealed class BackupJournal { public string destination {get;set;} public string[] files {get;set;} public string[] originalFiles {get;set;} public Dictionary<string,string> compressedOriginals {get;set;} }
    // Walk the manifest history, newest to oldest, to find the original before our first write.
    static string OriginalBeforeInstall(GameManifest manifest,string folder,string relative,string scratch,HashSet<string> missingBackups=null) {
        bool touched=false;string originalFile=null,originalHash=null;var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while(manifest!=null&&!string.IsNullOrWhiteSpace(manifest.backup)&&visited.Add(manifest.backup)) {
            string backup=ResolveProfileBackup(manifest.backup);if(!KnownBackupPath(backup))throw new AppError("E_BACKUP_PATH",53,"Backup history is outside this application's backup folder.");
            string journalFile;
            try{journalFile=Contained(backup,"transaction.json");}catch(AppError){throw;}
            if(!Directory.Exists(backup)||!File.Exists(journalFile)){
                touched=true;
                if(manifest.files==null||manifest.files.ContainsKey(relative)){originalFile=null;originalHash=null;}
                if(missingBackups==null||missingBackups.Add(backup))
                    WriteEvent("WARN","W_BACKUP_MISSING","A previous backup folder is unavailable ("+Path.GetFileName(backup.TrimEnd('\\'))+"); pre-install originals from that transaction cannot be restored.",new{backup=backup});
                break;
            }
            var journal=Json.Deserialize<BackupJournal>(File.ReadAllText(journalFile));
            if(journal==null||string.IsNullOrWhiteSpace(journal.destination)||!SameDirectory(journal.destination,folder))throw new AppError("E_BACKUP_IDENTITY",53,"Backup history belongs to another game.");
            if(journal.files!=null&&journal.files.Contains(relative,StringComparer.OrdinalIgnoreCase))touched=true;
            if(journal.originalFiles!=null&&journal.originalFiles.Contains(relative,StringComparer.OrdinalIgnoreCase)) {
                originalHash=journal.compressedOriginals!=null&&journal.compressedOriginals.ContainsKey(relative)?journal.compressedOriginals[relative]:null;
                originalFile=originalHash==null?Contained(backup,relative):null;
            }
            if(journal.files!=null&&journal.files.Contains(relative,StringComparer.OrdinalIgnoreCase)&&(journal.originalFiles==null||!journal.originalFiles.Contains(relative,StringComparer.OrdinalIgnoreCase))){originalFile=null;originalHash=null;}
            string previous=Contained(backup,"OptiScaler-Tools.install.json");manifest=File.Exists(previous)?Json.Deserialize<GameManifest>(File.ReadAllText(previous)):null;
        }
        if(!touched)return File.Exists(Contained(folder,relative))?Contained(folder,relative):null;
        if(originalFile==null&&originalHash==null)return null;
        if(originalHash!=null){
            string objectFile=FindBackupObject(originalHash);
            if(!File.Exists(objectFile)){
                if(missingBackups==null||missingBackups.Add(objectFile))
                    WriteEvent("WARN","W_BACKUP_MISSING","A compressed backup object is missing ("+originalHash.Substring(0,12)+"); the pre-install original could not be restored.",new{hash=originalHash});
                return null;
            }
        } else if(!File.Exists(originalFile)) {
            if(missingBackups==null||missingBackups.Add(originalFile))
                WriteEvent("WARN","W_BACKUP_MISSING","A backed-up original file is missing ("+relative+"); it could not be restored.",new{file=relative});
            return null;
        }
        Directory.CreateDirectory(scratch);string target=Path.Combine(scratch,Guid.NewGuid().ToString("N"));
        if(originalHash!=null)RestoreBackupObject(originalHash,target);else File.Copy(originalFile,target);
        return target;
    }
    static void RemoveEmptyManagedDirectories(string root) {
        if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return;
        foreach(string sub in Directory.GetDirectories(root))RemoveEmptyManagedDirectories(sub);
        if(!Directory.EnumerateFileSystemEntries(root).Any()){try{Directory.Delete(root,false);}catch{}}
    }
    static void UninstallGame(string executable,bool forceRemoveModified=false) {
        executable=Path.GetFullPath(executable);
        string folder=Path.GetDirectoryName(executable);
        if(!Directory.Exists(folder)){
            ForgetGame(executable);
            WriteEvent("INFO","GAME_REMOVED","Game folder is no longer on disk; removed the entry from Installed games.",new{executable=executable,folderMissing=true});
            return;
        }
        EnsureGameClosed(executable);
        var m=ReadGameManifest(folder)??ReadProfileManifest(executable);
        if(m==null||m.files==null||string.IsNullOrEmpty(m.executable)||!SameExecutable(m.executable,executable)){
            if(!File.Exists(executable)||forceRemoveModified){
                ForgetGame(executable);
                WriteEvent("INFO","GAME_REMOVED","Removed the unmanaged or missing game entry from Installed games.",new{executable=executable,executableMissing=!File.Exists(executable),forced=forceRemoveModified});
                return;
            }
            throw new AppError("E_GAME_IDENTITY",54,"A matching managed installation is required. Enable force removal or use Forget game to bypass.");
        }
        string backup=Path.Combine(BackupRoot,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-uninstall-"+Guid.NewGuid().ToString("N"));
        string scratch=Path.Combine(DataRoot,"uninstall-"+Guid.NewGuid().ToString("N"));int removed=0,kept=0;
        // Resolve and validate every target and original before touching the game.
        var originals=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var missingBackups=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try {
            foreach(var entry in m.files){string target=Contained(folder,entry.Key);if(target.Equals(Path.GetFullPath(executable),StringComparison.OrdinalIgnoreCase))throw new AppError("E_GAME_OVERWRITE",50,"The manifest includes the game executable.");
                originals[entry.Key]=OriginalBeforeInstall(m,folder,entry.Key,scratch,missingBackups);
            }
            using(var gameLock=LockGameFolder(folder))
            using(var tx=new FileTransaction(folder,backup)) {
                foreach(var entry in m.files){string target=Contained(folder,entry.Key);if(!File.Exists(target))continue;
                    bool config=entry.Key.Equals("OptiScaler.ini",StringComparison.OrdinalIgnoreCase)||entry.Key.EndsWith(".changelog.md",StringComparison.OrdinalIgnoreCase);
                    if(Hash(target)!=entry.Value&&!config){
                        if(!forceRemoveModified){kept++;WriteEvent("WARN","UNINSTALL_MODIFIED","Kept a modified file: "+entry.Key,null);continue;}
                        WriteEvent("WARN","W_UNINSTALL_FORCED","Force-removing modified managed file (backed up first): "+entry.Key,new{file=entry.Key,backup=backup});
                    }
                    if(originals[entry.Key]!=null)tx.Put(originals[entry.Key],entry.Key);else tx.Remove(entry.Key);removed++;
                }
                if(kept==0)tx.Remove("OptiScaler-Tools.install.json");tx.Commit();
                if(kept==0)RemoveEmptyManagedDirectories(Contained(folder,"OptiScaler"));
            }
            try{RemoveLmbOverrides(executable,m.lmbOverrides);}catch(Exception e){WriteEvent("WARN","W_LMB_SETTINGS","OptiScaler was removed, but its lines are still in lmb.toml.",new{code=ErrorCode(e),error=DescribeException(e)});}
            if(kept==0)ForgetGame(executable);else RecordGameResult(executable,"Removal incomplete","W_UNINSTALL_MODIFIED");WriteEvent(kept>0?"WARN":"INFO","GAME_REMOVED","OptiScaler removed: "+removed+" files removed/restored, "+kept+" modified files kept. Edited INI is retained in the uninstall backup.",new{executable=executable,backup=backup,kept=kept,missingBackups=missingBackups.Count,forced=forceRemoveModified});
        }finally{if(Directory.Exists(scratch))Directory.Delete(scratch,true);}
    }
}
