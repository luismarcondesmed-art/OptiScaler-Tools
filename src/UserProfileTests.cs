using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
internal static partial class Program {
    static void UserProfileTests(string dir){
        string oldRoot=Root,oldOverride=ProfileRootOverride;var oldSettings=Settings;
        try{
            Settings=new AppSettings();ProfileRootOverride=Path.Combine(dir,"roaming","optiscaler_tool");Root=Path.Combine(dir,"first-copy");
            string exe=Path.Combine(dir,"games","Shared Game","Game.exe");Directory.CreateDirectory(Path.GetDirectoryName(exe));File.WriteAllBytes(exe,PeFixture());File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"OptiScaler.ini"),"[Test]\nValue=original\n");
            var game=new InstalledGame{Executable=exe,Name="Shared Game",Proxy="dxgi",OptiScaler="nightly-shared"};Directory.CreateDirectory(DataRoot);File.WriteAllText(Path.Combine(DataRoot,"installed-games.json"),Json.Serialize(new GameLibrary{games=new List<InstalledGame>{game}}));
            string oldArt=Path.Combine(SourceRoot,"artwork");Directory.CreateDirectory(oldArt);File.WriteAllText(Path.Combine(oldArt,"sgdb-7.cover"),"one-shared-image");File.WriteAllText(Path.Combine(oldArt,ArtworkIdentity(exe)+".json"),Json.Serialize(new ArtworkRecord{imageId=7,gameId=5}));
            string oldBackup=Path.Combine(BuildsRoot,".backups","old-transaction");Directory.CreateDirectory(oldBackup);File.WriteAllText(Path.Combine(oldBackup,"transaction.json"),"{}");
            Organize();
            Check(ReadLibrary().games.Count==1&&File.Exists(Path.Combine(GameProfileDirectory(exe),"game.json"))&&File.Exists(Path.Combine(GameProfileDirectory(exe),"OptiScaler.ini")),"Legacy installations migrate into one roaming profile with a per-game record and INI snapshot");
            Check(CachedArtwork(exe)!=null&&File.ReadAllText(CachedArtwork(exe))=="one-shared-image"&&!File.Exists(Path.Combine(oldArt,"sgdb-7.cover")),"Legacy artwork moves into the shared profile cache without leaving a second image copy");
            Check(Directory.Exists(ResolveProfileBackup(oldBackup))&&UnderDirectory(ResolveProfileBackup(oldBackup),BackupRoot),"Existing rollback history remains resolvable after moving into the roaming profile");
            string firstDirectory=GameProfileDirectory(exe),firstLibrary=LibraryPath,firstBackup=BackupRoot;Root=Path.Combine(dir,"second-copy");Organize();
            Check(LibraryPath==firstLibrary&&GameProfileDirectory(exe)==firstDirectory&&BackupRoot==firstBackup&&ReadLibrary().games.Count==1,"A second executable workspace uses the same game library, profile and backup store");
            File.WriteAllText(Path.Combine(game.Folder,"OptiScaler.ini"),"[Test]\nValue=edited\n");SnapshotEditedGame(Path.Combine(game.Folder,"OptiScaler.ini"));Check(File.ReadAllText(Path.Combine(firstDirectory,"OptiScaler.ini")).Contains("edited"),"Editing a managed INI refreshes its universal profile snapshot");
            ForgetGame(exe);Root=Path.Combine(dir,"first-copy");Settings.Values["game.executable"]=exe;Organize();DiscoverGames();Check(ReadLibrary().games.Count==0,"Legacy migration is idempotent and cannot resurrect a forgotten game from another app copy");
            Check(GameProfileDirectory(exe)!=GameProfileDirectory(Path.Combine(dir,"other","Game.exe")),"Games with the same executable name receive distinct safe profile folders");
            Root=Path.Combine(dir,"broken-copy");Directory.CreateDirectory(DataRoot);File.WriteAllText(Path.Combine(DataRoot,"installed-games.json"),"{broken");bool rejected=false;try{Organize();}catch(AppError e){rejected=e.Code=="E_GAME_LIBRARY";}Check(rejected&&ReadLibrary().games.Count==0,"A broken legacy index is preserved and does not overwrite the universal library");
        }finally{Root=oldRoot;ProfileRootOverride=oldOverride;Settings=oldSettings;}
    }
}
