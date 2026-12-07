using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
internal static partial class Program {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateFileW(string lpFileName,uint dwDesiredAccess,uint dwShareMode,IntPtr lpSecurityAttributes,uint dwCreationDisposition,uint dwFlagsAndAttributes,IntPtr hTemplateFile);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandleW(IntPtr hFile,StringBuilder lpszFilePath,uint cchFilePath,uint dwFlags);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool CloseHandle(IntPtr hObject);

    static string CanonicalPath(string path){
        if(string.IsNullOrWhiteSpace(path))return "";
        string full=Path.GetFullPath(path).TrimEnd('\\');
        if(!Directory.Exists(full)&&!File.Exists(full))return full;
        IntPtr handle=CreateFileW(full,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero);
        if(handle==IntPtr.Zero||handle==new IntPtr(-1))return full;
        try{
            var sb=new StringBuilder(512);
            uint len=GetFinalPathNameByHandleW(handle,sb,(uint)sb.Capacity,0);
            if(len>=sb.Capacity){sb=new StringBuilder((int)len+1);len=GetFinalPathNameByHandleW(handle,sb,(uint)sb.Capacity,0);}
            if(len==0)return full;
            string resolved=sb.ToString();
            if(resolved.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase))resolved=@"\\"+resolved.Substring(8);
            else if(resolved.StartsWith(@"\\?\",StringComparison.OrdinalIgnoreCase))resolved=resolved.Substring(4);
            return resolved.TrimEnd('\\');
        }finally{CloseHandle(handle);}
    }
    static bool SameDirectory(string left,string right){
        if(string.IsNullOrWhiteSpace(left)||string.IsNullOrWhiteSpace(right))return false;
        if(Path.GetFullPath(left).TrimEnd('\\').Equals(Path.GetFullPath(right).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return true;
        return CanonicalPath(left).Equals(CanonicalPath(right),StringComparison.OrdinalIgnoreCase);
    }
    static bool SameExecutable(string left,string right){
        if(string.IsNullOrWhiteSpace(left)||string.IsNullOrWhiteSpace(right))return false;
        string fullLeft=Path.GetFullPath(left),fullRight=Path.GetFullPath(right);
        if(fullLeft.Equals(fullRight,StringComparison.OrdinalIgnoreCase))return true;
        return string.Equals(Path.GetFileName(fullLeft),Path.GetFileName(fullRight),StringComparison.OrdinalIgnoreCase)
            && SameDirectory(Path.GetDirectoryName(fullLeft),Path.GetDirectoryName(fullRight));
    }
    static string ProfileRootOverride;
    static string UserProfileRoot {get{return ProfileRootOverride??(TestMode?Path.Combine(Root,".user-profile"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"optiscaler_tool"));}}
    static string BackupRoot{get{return Path.Combine(UserProfileRoot,".backups");}}
    static string WorkspaceIdentity(string workspace){return ArtworkIdentity(Path.Combine(workspace,"workspace.exe"));}
    static string[] KnownWorkspaces(){string file=Path.Combine(UserProfileRoot,".workspaces.txt");return (File.Exists(file)?File.ReadAllLines(file):new string[0]).Concat(new[]{Path.GetFullPath(Root)}).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
    static bool UnderDirectory(string file,string folder){return Path.GetFullPath(file).StartsWith(Path.GetFullPath(folder).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
    static bool KnownBackupPath(string path){
        string full=Path.GetFullPath(path);
        if(UnderDirectory(full,BackupRoot))return true;
        if(KnownWorkspaces().Any(x=>UnderDirectory(full,Path.Combine(x,"output",".backups"))||UnderDirectory(CanonicalPath(full),Path.Combine(CanonicalPath(x),"output",".backups"))))return true;
        return Regex.IsMatch(full,@"(?i)[\\/]output[\\/]\.backups[\\/][0-9]{8}-[0-9]{6}-[a-z0-9-]+([\\/]|$)");
    }
    static string ResolveProfileBackup(string original){
        string full=Path.GetFullPath(original);
        if(UnderDirectory(full,BackupRoot))return full;
        foreach(string workspace in KnownWorkspaces()){
            string old=Path.Combine(workspace,"output",".backups");if(!UnderDirectory(full,old))continue;
            string relative=full.Substring(Path.GetFullPath(old).TrimEnd('\\').Length+1);string migrated=Contained(Path.Combine(BackupRoot,"legacy-"+WorkspaceIdentity(workspace)),relative);
            if(Directory.Exists(migrated))return migrated;
        }
        var legacyMatch=Regex.Match(full,@"(?i)[\\/]output[\\/]\.backups[\\/](.+)$");
        if(legacyMatch.Success&&Directory.Exists(BackupRoot)){
            string relative=legacyMatch.Groups[1].Value;
            foreach(string legacy in Directory.GetDirectories(BackupRoot,"legacy-*")){
                try{string candidate=Contained(legacy,relative);if(Directory.Exists(candidate))return candidate;}catch{}
            }
            try{string direct=Contained(BackupRoot,relative);if(Directory.Exists(direct))return direct;}catch{}
        }
        return full;
    }
    static string FindBackupObject(string hash){
        string current=BackupObjectPath(hash);if(File.Exists(current))return current;
        if(Directory.Exists(BackupRoot))foreach(string legacy in Directory.GetDirectories(BackupRoot,"legacy-*")){
            string migratedObj=Path.Combine(legacy,".objects",hash+".gz");if(File.Exists(migratedObj))return migratedObj;
        }
        foreach(string workspace in KnownWorkspaces())foreach(string folder in new[]{Path.Combine(BackupRoot,"legacy-"+WorkspaceIdentity(workspace),".objects"),Path.Combine(workspace,"output",".backups",".objects")}){string file=Path.Combine(folder,hash+".gz");if(File.Exists(file))return file;}
        return current;
    }
    static string GameProfileDirectory(string executable){
        string name=Regex.Replace(Path.GetFileNameWithoutExtension(executable),@"[^\p{L}\p{N}._-]","_");if(name.Length>60)name=name.Substring(0,60);
        return Path.Combine(UserProfileRoot,name+"-"+ArtworkIdentity(executable).Substring(0,10).ToLowerInvariant());
    }
    static void WriteProfileText(string path,string text){
        Directory.CreateDirectory(Path.GetDirectoryName(path));if(File.Exists(path)&&File.ReadAllText(path)==text)return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,text);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void CopyProfileFile(string source,string target){if(!File.Exists(source))return;if(File.Exists(target)&&Hash(source)==Hash(target))return;Directory.CreateDirectory(Path.GetDirectoryName(target));string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.Copy(source,temp);if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}finally{if(File.Exists(temp))File.Delete(temp);}}
    static void SaveGameProfile(InstalledGame game){
        string folder=GameProfileDirectory(game.Executable);WriteProfileText(Path.Combine(folder,"game.json"),Json.Serialize(game));
        CopyProfileFile(Path.Combine(game.Folder,"OptiScaler.ini"),Path.Combine(folder,"OptiScaler.ini"));
        CopyProfileFile(Path.Combine(game.Folder,"OptiScaler-Tools.install.json"),Path.Combine(folder,"installation.json"));
    }
    static void SnapshotEditedGame(string ini){
        using(var gate=LibraryLock()){var game=ReadLibrary().games.FirstOrDefault(x=>Path.Combine(x.Folder,"OptiScaler.ini").Equals(ini,StringComparison.OrdinalIgnoreCase));if(game!=null)SaveGameProfile(game);}
    }
    static void MigrateUserProfile(){
        if(TestMode&&Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar).Equals(AppRoot.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))return;
        using(var gate=LibraryLock()){
            string marker=Path.Combine(UserProfileRoot,".migrations",ArtworkIdentity(Path.Combine(Root,"workspace.exe"))+".done");if(File.Exists(marker))return;
            var library=ReadLibrary();string oldIndex=Path.Combine(DataRoot,"installed-games.json");
            if(File.Exists(oldIndex)){
                GameLibrary old;try{old=Json.Deserialize<GameLibrary>(File.ReadAllText(oldIndex));if(old==null||old.games==null||old.ignoredFolders==null)throw new Exception();}catch{throw new AppError("E_GAME_LIBRARY",54,"The legacy game library could not be migrated. Its file was kept intact.");}
                foreach(string ignored in old.ignoredFolders)if(!library.ignoredFolders.Contains(ignored,StringComparer.OrdinalIgnoreCase))library.ignoredFolders.Add(ignored);
                foreach(var game in old.games){if(game==null||string.IsNullOrWhiteSpace(game.Executable)||!Path.IsPathRooted(game.Executable))throw new AppError("E_GAME_LIBRARY",54,"The legacy library contains an invalid executable path.");if(!library.games.Any(x=>x.Folder.Equals(game.Folder,StringComparison.OrdinalIgnoreCase))&&!library.ignoredFolders.Contains(game.Folder,StringComparer.OrdinalIgnoreCase))library.games.Add(game);}
            }
            SaveLibrary(library);
            string oldBackups=Path.Combine(BuildsRoot,".backups"),migratedBackups=Path.Combine(BackupRoot,"legacy-"+WorkspaceIdentity(Root));
            if(Directory.Exists(oldBackups)&&!Directory.Exists(migratedBackups)){Directory.CreateDirectory(BackupRoot);try{Directory.Move(oldBackups,migratedBackups);}catch(IOException){/* Cross-volume history remains readable at its recorded workspace. */}}
            string oldArt=Path.Combine(SourceRoot,"artwork");
            foreach(var game in library.games){
                string identity=ArtworkIdentity(game.Executable);string oldMetadata=Path.Combine(oldArt,identity+".json");
                if(!File.Exists(ArtworkMetadataPath(game.Executable)))CopyProfileFile(oldMetadata,ArtworkMetadataPath(game.Executable));
                string manual=Path.Combine(GameProfileDirectory(game.Executable),"background.cover");if(!File.Exists(manual))CopyProfileFile(Path.Combine(oldArt,identity+".cover"),manual);
            }
            if(Directory.Exists(oldArt))foreach(string image in Directory.GetFiles(oldArt,"sgdb-*.cover")){
                string target=Path.Combine(ArtworkRoot,Path.GetFileName(image));Directory.CreateDirectory(ArtworkRoot);
                if(!File.Exists(target))File.Move(image,target);else if(Hash(image)==Hash(target))File.Delete(image);
            }
            string key=Path.Combine(UserProfileRoot,"steamgriddb.key");if(!File.Exists(key))CopyProfileFile(Path.Combine(DataRoot,"steamgriddb.key"),key);
            // Remember backup roots from older workspaces; existing rollback files remain intact.
            string roots=Path.Combine(UserProfileRoot,".workspaces.txt");var known=File.Exists(roots)?File.ReadAllLines(roots).ToList():new System.Collections.Generic.List<string>();if(!known.Contains(Path.GetFullPath(Root),StringComparer.OrdinalIgnoreCase)){known.Add(Path.GetFullPath(Root));WriteProfileText(roots,string.Join(Environment.NewLine,known));}
            WriteProfileText(marker,DateTime.UtcNow.ToString("o"));
        }
    }
}
