using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
internal static partial class Program {
    sealed class UnavailablePatcher : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));}
    }
    static void ManagementTests(string dir) {
        string previous=Root;var previousHttp=Http;
        try {
            Root=dir;Organize();
            Check(ExtractChanges("Intro\n### Changes in the Last 24 Hours\n- Fix one\n\n> Detail\n### Downloads\nOther")=="- Fix one\n\n> Detail","Changelog extracts only the matching 24-hour section including commit details");
            Check(ExtractChanges(null).Contains("No release description")&&ExtractChanges("Other notes")=="Other notes","Missing release sections have explicit offline-friendly fallback text");
            Release actual;using(var reader=new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("NightlyReleaseFixture.json")))actual=Json.Deserialize<Release>(reader.ReadToEnd());
            string actualNotes=ExtractChanges(actual.body);
            Check(actual.body[0]=='\uFEFF'&&actualNotes.Contains("c220ad9e")&&actualNotes.Contains("e0a48594")&&!actualNotes.Contains("does not contain"),"Actual nightly-20261023 API response with a BOM yields all seven change entries");
            Check(ExtractChanges("\uFEFF### Changes in the Last 24 Hours").Contains("No changes were listed"),"A BOM-prefixed empty heading without a final newline is recognized");
            string package=Path.Combine(BuildsRoot,"test-management");Directory.CreateDirectory(package);File.WriteAllBytes(Path.Combine(package,"OptiScaler.dll"),PeFixture());File.WriteAllText(Path.Combine(package,"OptiScaler.ini"),"[FrameGen]\nEnabled=auto\n[Plugins]\nLoadAsiPlugins=auto\n");File.WriteAllText(Path.Combine(package,"instalacao.json"),"{\"optiscaler\":\"management\"}");
            SaveReleaseNotes(new Release{tag_name="nightly-example",body="### Changes in the Last 24 Hours\n- Fix example",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/nightly-example"},package);
            Check(File.ReadAllText(Path.Combine(package,"OptiScaler-Tools.changelog.md")).Contains("Fix example"),"Release changes are persisted with their exact package for offline use");
            string folder=Path.Combine(dir,"game");Directory.CreateDirectory(folder);string executable=Path.Combine(folder,"Selected.exe");File.WriteAllBytes(executable,PeFixture());File.WriteAllBytes(Path.Combine(folder,"Supported-Win64-Shipping.exe"),PeFixture());
            Http=new HttpClient(new PatcherFixture());InstallGame(executable,package,"dxgi","auto").GetAwaiter().GetResult();
            Check(ReadGameManifest(folder).patcher=="installed-rolling"&&new IniDocument(Path.Combine(folder,"OptiScaler.ini")).Get("Plugins","LoadAsiPlugins")=="true","Patcher checks sibling executables as the official setup does and enables ASI loading");
            RefreshGamePatcher(executable).GetAwaiter().GetResult();Check(ReadGameManifest(folder).patcher=="installed-rolling"&&ReadGameManifest(folder).patcherMode=="auto","Per-game patcher retry installs dynamically and records its mode without updating the nightly");
            Http.Dispose();Http=new HttpClient(new UnavailablePatcher());
            Check(AddPatcher(executable,package,"auto").GetAwaiter().GetResult()=="retained-local"&&File.Exists(Path.Combine(package,"OptiScaler","plugins","OptiPatcher.asi")),"A failed online patcher update preserves an existing valid installed patcher");
            string ini=Path.Combine(folder,"OptiScaler.ini");File.AppendAllText(ini,"\n[Custom]\nKeep=yes\n");string before=File.ReadAllText(ini);
            Directory.CreateDirectory(Path.Combine(SourceRoot,"asi_loader"));File.WriteAllBytes(Path.Combine(SourceRoot,"asi_loader","asiloader.dll"),PeFixture());
            ChangeGameProxy(executable,"asi");Check(ReadGameManifest(folder).proxy=="asi"&&!File.Exists(Path.Combine(folder,"dxgi.dll"))&&File.Exists(Path.Combine(folder,"version.dll"))&&File.ReadAllText(ini)==before,"Changing proxy uses the installed binary and keeps INI and version without a download");
            ChangeGameProxy(executable,"winmm");Check(!File.Exists(Path.Combine(folder,"OptiScaler.asi"))&&!File.Exists(Path.Combine(folder,"version.dll"))&&File.Exists(Path.Combine(folder,"winmm.dll")),"Changing away from ASI removes only the managed ASI loader");
            File.WriteAllText(Path.Combine(folder,"unrelated.dll"),"keep");UninstallGame(executable);
            Check(File.Exists(executable)&&File.Exists(Path.Combine(folder,"unrelated.dll"))&&!File.Exists(Path.Combine(folder,"winmm.dll"))&&!File.Exists(ini)&&ReadLibrary().games.Count==0,"Uninstall removes managed files across proxy changes, backs up edited INI and keeps game and unrelated files");
            Check(Directory.GetFiles(BackupRoot,"OptiScaler.ini",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x)==before),"Uninstall keeps the edited INI in its transaction backup");
            string staged=Path.Combine(dir,"staged-files");Directory.CreateDirectory(staged);foreach(string name in new[]{"OptiScaler.ini","OptiScaler.ini~RF1a2b3c4d.TMP","OPTISCALER.INI~RF2BFFDA.TMP.tmp","note.tmp"})File.WriteAllText(Path.Combine(staged,name),"x");
            Check(StagedFiles(staged).Select(Path.GetFileName).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"OptiScaler.ini","note.tmp"}),"Temporary files Windows creates while saving an INI never enter an installation");
            string identical=Path.Combine(dir,"identical");Directory.CreateDirectory(identical);string identicalExe=Path.Combine(identical,"Same.exe");File.WriteAllBytes(identicalExe,PeFixture());File.Copy(Path.Combine(package,"OptiScaler.ini"),Path.Combine(identical,"OptiScaler.ini"));
            InstallGame(identicalExe,package,"dxgi","off").GetAwaiter().GetResult();UninstallGame(identicalExe);Check(File.Exists(Path.Combine(identical,"OptiScaler.ini")),"Uninstall keeps pre-existing identical files that were never changed by installation");
            string other=Path.Combine(dir,"originals");Directory.CreateDirectory(other);string exe2=Path.Combine(other,"Other.exe");File.WriteAllBytes(exe2,PeFixture());File.WriteAllText(Path.Combine(other,"OptiScaler.ini"),"before-first-install");
            InstallGame(exe2,package,"dxgi","off").GetAwaiter().GetResult();InstallGame(exe2,package,"dxgi","off",true).GetAwaiter().GetResult();UninstallGame(exe2);
            Check(File.ReadAllText(Path.Combine(other,"OptiScaler.ini"))=="before-first-install","Uninstall restores pre-install originals through multiple installation transactions");
            InstallGame(exe2,package,"dxgi","off").GetAwaiter().GetResult();File.WriteAllText(Path.Combine(other,"dxgi.dll"),"modified-by-another-mod");UninstallGame(exe2);
            Check(File.ReadAllText(Path.Combine(other,"dxgi.dll"))=="modified-by-another-mod"&&ReadGameManifest(other)!=null&&ReadLibrary().games.Any(x=>x.Executable==exe2&&x.ErrorCode=="W_UNINSTALL_MODIFIED"),"Uninstall preserves DLLs modified by another tool");

            // Migrated backup under a renamed/different legacy workspace identity still restores pre-install originals.
            string renamedGame=Path.Combine(dir,"renamed-legacy");Directory.CreateDirectory(renamedGame);string renamedExe=Path.Combine(renamedGame,"Renamed.exe");File.WriteAllBytes(renamedExe,PeFixture());
            File.WriteAllText(Path.Combine(renamedGame,"OptiScaler.ini"),"pre-install-before-rename");
            InstallGame(renamedExe,package,"dxgi","off").GetAwaiter().GetResult();
            var renamedManifest=ReadGameManifest(renamedGame);
            string foreignLegacy=Path.Combine(BackupRoot,"legacy-renamedworkspace01","20261022-155533-5d92295f");
            Directory.CreateDirectory(Path.GetDirectoryName(foreignLegacy));
            Directory.Move(renamedManifest.backup,foreignLegacy);
            renamedManifest.backup=Path.Combine(dir,"old-moved-root","output",".backups","20261022-155533-5d92295f");
            File.WriteAllText(Path.Combine(renamedGame,"OptiScaler-Tools.install.json"),Json.Serialize(renamedManifest));
            UninstallGame(renamedExe);
            Check(!File.Exists(Path.Combine(renamedGame,"dxgi.dll"))&&File.ReadAllText(Path.Combine(renamedGame,"OptiScaler.ini"))=="pre-install-before-rename","Uninstall resolves legacy backups across renamed or junctioned workspaces");

            // Multi-update chain where the oldest backup folder was deleted still removes all managed files cleanly without DirectoryNotFoundException.
            string missingHistory=Path.Combine(dir,"missing-history");Directory.CreateDirectory(missingHistory);string missingExe=Path.Combine(missingHistory,"MissingHistory.exe");File.WriteAllBytes(missingExe,PeFixture());
            string packageV2=Path.Combine(BuildsRoot,"test-management-v2");Directory.CreateDirectory(Path.Combine(packageV2,"OptiScaler","streamline"));
            byte[] v2Dll=PeFixture().Concat(new byte[]{1,2,3,4}).ToArray();
            File.WriteAllBytes(Path.Combine(packageV2,"OptiScaler.dll"),v2Dll);
            File.WriteAllText(Path.Combine(packageV2,"OptiScaler","streamline","sl.test.dll"),"streamline-v2");
            File.WriteAllText(Path.Combine(packageV2,"OptiScaler.ini"),"[FrameGen]\nEnabled=auto\n[Plugins]\nLoadAsiPlugins=auto\n");
            File.WriteAllText(Path.Combine(packageV2,"instalacao.json"),"{\"optiscaler\":\"management-v2\"}");
            InstallGame(missingExe,package,"dxgi","off").GetAwaiter().GetResult();
            string deletedFirstBackup=ReadGameManifest(missingHistory).backup;
            Directory.Delete(deletedFirstBackup,true);
            InstallGame(missingExe,packageV2,"dxgi","off",true).GetAwaiter().GetResult();
            File.AppendAllText(Path.Combine(missingHistory,"OptiScaler.ini"),"\n[User]\nCustom=preserve-in-uninstall-backup\n");
            ChangeGameProxy(missingExe,"winmm");
            Check(File.Exists(Path.Combine(missingHistory,"winmm.dll"))&&!File.Exists(Path.Combine(missingHistory,"dxgi.dll")),"Changing proxy succeeds when an older backup folder in the history chain was deleted");
            UninstallGame(missingExe);
            Check(!File.Exists(Path.Combine(missingHistory,"winmm.dll"))&&!File.Exists(Path.Combine(missingHistory,"OptiScaler.ini"))&&!Directory.Exists(Path.Combine(missingHistory,"OptiScaler"))&&ReadGameManifest(missingHistory)==null,"Uninstall completes without DirectoryNotFoundException when an older backup folder is missing and removes empty OptiScaler folders");

            // Uninstalling a game whose folder was already uninstalled from Windows/Steam removes the stale library entry without E_GAME_IDENTITY.
            string deletedGameDir=Path.Combine(dir,"already-uninstalled-game");Directory.CreateDirectory(deletedGameDir);string deletedGameExe=Path.Combine(deletedGameDir,"Dawnwalker.exe");File.WriteAllBytes(deletedGameExe,PeFixture());
            InstallGame(deletedGameExe,package,"dxgi","off").GetAwaiter().GetResult();
            Directory.Delete(deletedGameDir,true);
            UninstallGame(deletedGameExe);
            Check(!ReadLibrary().games.Any(x=>x.Executable.Equals(deletedGameExe,StringComparison.OrdinalIgnoreCase)),"Uninstall removes a registered game whose folder is no longer on disk without E_GAME_IDENTITY");

            // Uninstalling when OptiScaler-Tools.install.json in the game folder was deleted recovers installation.json from the universal profile.
            string profileRecoveredDir=Path.Combine(dir,"profile-manifest-recovery");Directory.CreateDirectory(profileRecoveredDir);string profileRecoveredExe=Path.Combine(profileRecoveredDir,"Recovered.exe");File.WriteAllBytes(profileRecoveredExe,PeFixture());
            InstallGame(profileRecoveredExe,package,"dxgi","off").GetAwaiter().GetResult();
            File.Delete(Path.Combine(profileRecoveredDir,"OptiScaler-Tools.install.json"));
            File.Delete(profileRecoveredExe); // Simulate Steam uninstall leaving mod files behind.
            UninstallGame(profileRecoveredExe);
            Check(!File.Exists(Path.Combine(profileRecoveredDir,"dxgi.dll"))&&!File.Exists(Path.Combine(profileRecoveredDir,"OptiScaler.ini"))&&!ReadLibrary().games.Any(x=>x.Executable.Equals(profileRecoveredExe,StringComparison.OrdinalIgnoreCase)),"Uninstall recovers the saved profile manifest to clean leftover mod files when the local manifest or game executable was removed");

            // Automatic recovery when a game update wipes local manifest and INI while profile retains both.
            string patchWipedDir=Path.Combine(dir,"patch-wiped");Directory.CreateDirectory(patchWipedDir);string patchWipedExe=Path.Combine(patchWipedDir,"Hogwarts.exe");File.WriteAllBytes(patchWipedExe,PeFixture());
            File.WriteAllText(Path.Combine(DataRoot,"ultima_versao_baixada.txt"),"test-management-v2");
            InstallGame(patchWipedExe,package,"dxgi","off").GetAwaiter().GetResult();
            File.AppendAllText(Path.Combine(patchWipedDir,"OptiScaler.ini"),"\n[Custom]\nKeepAfterPatch=yes\n");
            SnapshotEditedGame(Path.Combine(patchWipedDir,"OptiScaler.ini"));
            File.Delete(Path.Combine(patchWipedDir,"OptiScaler-Tools.install.json"));
            File.Delete(Path.Combine(patchWipedDir,"OptiScaler.ini"));
            UpdateOneGame(patchWipedExe,false,false,packageV2).GetAwaiter().GetResult();
            Check(ReadGameManifest(patchWipedDir)!=null&&new IniDocument(Path.Combine(patchWipedDir,"OptiScaler.ini")).Get("Custom","KeepAfterPatch")=="yes","Update automatically recovers wiped local manifest and INI from the saved user profile without E_GAME_IDENTITY");

            // Explicit bypass when BOTH local and profile manifests are gone (forceReinstall).
            File.Delete(Path.Combine(patchWipedDir,"OptiScaler-Tools.install.json"));
            File.Delete(Path.Combine(GameProfileDirectory(patchWipedExe),"installation.json"));
            bool identityFailed=false;try{UpdateOneGame(patchWipedExe,false,false,packageV2,false).GetAwaiter().GetResult();}catch(AppError e){identityFailed=e.Code=="E_GAME_IDENTITY";}
            Check(identityFailed,"Update still enforces E_GAME_IDENTITY when both local and profile manifests are missing and bypass is off");
            UpdateOneGame(patchWipedExe,false,false,packageV2,true).GetAwaiter().GetResult();
            Check(ReadGameManifest(patchWipedDir)!=null&&ReadGameManifest(patchWipedDir).optiscaler=="management-v2","Repair / Reinstall bypass recovers cleanly from E_GAME_IDENTITY");

            // Explicit proxy loader repair bypass for E_PROXY_CHANGED.
            string activeLoader=ReadGameManifest(patchWipedDir).proxy=="asi"?"OptiScaler.asi":ReadGameManifest(patchWipedDir).proxy=="winmm"?"winmm.dll":"dxgi.dll";
            File.WriteAllText(Path.Combine(patchWipedDir,activeLoader),"externally-modified-loader");
            bool proxyChanged=false;try{ChangeGameProxy(patchWipedExe,"winmm",false);}catch(AppError e){proxyChanged=e.Code=="E_PROXY_CHANGED";}
            Check(proxyChanged,"ChangeGameProxy rejects a modified loader when repair bypass is off");
            ChangeGameProxy(patchWipedExe,"winmm",true);
            Check(ReadGameManifest(patchWipedDir).proxy=="winmm"&&File.Exists(Path.Combine(patchWipedDir,"winmm.dll")),"ChangeGameProxy bypass repairs a modified loader from the prepared package");

            // Explicit force-remove bypass for W_UNINSTALL_MODIFIED (still backs up modified file).
            File.WriteAllText(Path.Combine(patchWipedDir,"winmm.dll"),"modified-by-user");
            UninstallGame(patchWipedExe,true);
            Check(!File.Exists(Path.Combine(patchWipedDir,"winmm.dll"))&&ReadGameManifest(patchWipedDir)==null&&!ReadLibrary().games.Any(x=>SameExecutable(x.Executable,patchWipedExe))&&Directory.GetFiles(BackupRoot,"winmm.dll",SearchOption.AllDirectories).Any(x=>File.ReadAllText(x)=="modified-by-user"),"Force uninstall bypass backs up and removes modified managed files cleanly");
        }finally{if(Http!=previousHttp)Http.Dispose();Http=previousHttp;Root=previous;}
    }
}
