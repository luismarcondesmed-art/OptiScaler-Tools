using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

internal static partial class Program
{
    sealed class StorageJournal {public string[] files {get;set;}public Dictionary<string,string> compressedOriginals {get;set;}}
    static void StorageTests(string dir){
        string originalRoot=Root;Root=dir;
        try{
            Directory.CreateDirectory(dir);string input=Path.Combine(dir,"original.dll"),replacement=Path.Combine(dir,"replacement.dll");byte[] bytes=Enumerable.Range(0,262144).Select(x=>(byte)(x%127)).ToArray();File.WriteAllBytes(input,bytes);File.WriteAllBytes(replacement,bytes.Select(x=>(byte)(x^64)).ToArray());
            string game=Path.Combine(dir,"game"),backup=Path.Combine(dir,"backup-identical");Directory.CreateDirectory(game);string target=Path.Combine(game,"same.dll");File.Copy(input,target);DateTime before=new DateTime(2001,1,2,3,4,5,DateTimeKind.Utc);File.SetLastWriteTimeUtc(target,before);
            using(var transaction=new FileTransaction(game,backup)){transaction.Put(input,"same.dll");transaction.Commit();}
            Check(File.GetLastWriteTimeUtc(target)==before&&Json.Deserialize<StorageJournal>(File.ReadAllText(Path.Combine(backup,"transaction.json"))).files.Length==0,"Unchanged files are neither overwritten nor duplicated in installation backups");
            for(int i=0;i<2;i++){string folder=Path.Combine(dir,"changed-"+i);Directory.CreateDirectory(folder);File.Copy(input,Path.Combine(folder,"large.dll"));using(var transaction=new FileTransaction(folder,Path.Combine(dir,"backup-"+i))){transaction.Put(replacement,"large.dll");transaction.Commit();}}
            string hash=Hash(input),objectPath=BackupObjectPath(hash);Check(Directory.GetFiles(BackupObjectRoot,"*.gz").Length==1&&new FileInfo(objectPath).Length<bytes.Length&&Json.Deserialize<StorageJournal>(File.ReadAllText(Path.Combine(dir,"backup-1","transaction.json"))).compressedOriginals["large.dll"]==hash,"Identical large originals from different games share one verified compressed backup object");
            File.Copy(input,target,true);using(var transaction=new FileTransaction(game,Path.Combine(dir,"backup-rollback")))transaction.Put(replacement,"same.dll");Check(Hash(target)==hash,"A failed transaction restores large files from the compressed backup store");
            File.WriteAllText(objectPath,"damaged");File.WriteAllText(target,"keep destination");bool rejected=false;try{RestoreBackupObject(hash,target);}catch{rejected=true;}Check(rejected&&File.ReadAllText(target)=="keep destination"&&!Directory.GetFiles(game,"*.restore-*").Any(),"A damaged backup is rejected without replacing the destination or leaving decompression copies");
            StoreBackupObject(input);Check(ValidBackupObject(objectPath,hash),"A damaged shared object is repaired and verified before it is reused");
            string downloads=Path.Combine(dir,"downloads");Directory.CreateDirectory(downloads);File.WriteAllText(Path.Combine(downloads,"old.zip"),"old");File.WriteAllText(Path.Combine(downloads,"new.7z"),"new");File.WriteAllText(Path.Combine(downloads,"notes.txt"),"keep");PruneDownloads(downloads,"new.7z");Check(!File.Exists(Path.Combine(downloads,"old.zip"))&&File.Exists(Path.Combine(downloads,"new.7z"))&&File.Exists(Path.Combine(downloads,"notes.txt")),"Archive cleanup retains the selected nightly and does not remove other files");
            StorageMaintenanceTests(Path.Combine(dir,"maintenance"));
            using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(Program).Assembly.Location))Check(icon!=null&&icon.Width>=16,"The single executable contains the application icon");
        }finally{Root=originalRoot;}
    }

    static void StorageMaintenanceTests(string ws){
        string savedRoot=Root;string savedProfile=ProfileRootOverride;
        try{
            Root=ws;ProfileRootOverride=Path.Combine(ws,".user-profile");
            Directory.CreateDirectory(Path.Combine(DownloadsRoot,"optiscaler"));
            Directory.CreateDirectory(Path.Combine(SourceRoot,"dlssenabler"));
            Directory.CreateDirectory(Path.Combine(SourceRoot,"amd_files"));
            Directory.CreateDirectory(StreamlineRoot);
            Directory.CreateDirectory(ArtworkRoot);
            Directory.CreateDirectory(LogsRoot);
            Directory.CreateDirectory(Path.Combine(LogsRoot,"legacy"));
            Directory.CreateDirectory(BackupObjectRoot);

            // Seed cache files
            string dlArchive=Path.Combine(DownloadsRoot,"optiscaler","OptiScaler_test.7z");
            File.WriteAllBytes(dlArchive,new byte[32768]);
            string thumb=Path.Combine(ArtworkRoot,"preview-hero-99.png");
            File.WriteAllBytes(thumb,new byte[8192]);
            string keepArt=Path.Combine(ArtworkRoot,"sgdb-10.cover");
            File.WriteAllBytes(keepArt,new byte[4096]);
            string orphanArt=Path.Combine(ArtworkRoot,"sgdb-999.cover");
            File.WriteAllBytes(orphanArt,new byte[4096]);
            string notesCache=Path.Combine(DataRoot,"latest-release-notes.md");
            File.WriteAllText(notesCache,"cached notes");
            string tempDir=Path.Combine(DataRoot,".build-stale");
            Directory.CreateDirectory(tempDir);File.WriteAllText(Path.Combine(tempDir,"leftover.tmp"),"tmp");

            // Seed runtime sources
            byte[] dllPayload=Enumerable.Range(0,131072).Select(x=>(byte)(x%251)).ToArray();
            string srcEnabler=Path.Combine(SourceRoot,"dlssenabler","version.dll");
            string srcAmd=Path.Combine(SourceRoot,"amd_files","amdxcffx64.dll");
            string srcStream=Path.Combine(StreamlineRoot,"sl.interposer.dll");
            File.WriteAllBytes(srcEnabler,dllPayload);
            File.WriteAllBytes(srcAmd,dllPayload.Select(x=>(byte)(x^17)).ToArray());
            File.WriteAllBytes(srcStream,dllPayload.Select(x=>(byte)(x^33)).ToArray());

            // Seed 2 official nightlies + 1 Path Tracing package
            string oldPkg=Path.Combine(BuildsRoot,"nightly-20261001");
            string newPkg=Path.Combine(BuildsRoot,"nightly-20261106");
            string ptPkg=Path.Combine(BuildsRoot,"path-tracing","nightly-pt-cp2077");
            foreach(string p in new[]{oldPkg,newPkg,ptPkg}){
                Directory.CreateDirectory(Path.Combine(p,"optiscaler","streamline"));
                File.WriteAllText(Path.Combine(p,"OptiScaler.dll"),"dll");
                File.WriteAllText(Path.Combine(p,"OptiScaler.ini"),"[FrameGen]\nEnabled=auto\n");
            }
            File.WriteAllText(Path.Combine(oldPkg,"instalacao.json"),"{\"optiscaler\":\"nightly-20261001\"}");
            File.WriteAllText(Path.Combine(newPkg,"instalacao.json"),"{\"optiscaler\":\"nightly-20261106\"}");
            File.WriteAllText(Path.Combine(ptPkg,"instalacao.json"),"{\"optiscaler\":\"nightly-pt-cp2077\",\"pathTracingExecutables\":[\"Cyberpunk2077.exe\"]}");
            File.WriteAllText(Path.Combine(DataRoot,"ultima_versao_baixada.txt"),"nightly-20261106");
            File.WriteAllText(Path.Combine(newPkg,"OptiScaler.ini.bak"),"old bak");
            // Duplicate DLL copies inside latest package (to verify deduplication)
            File.Copy(srcEnabler,Path.Combine(newPkg,"optiscaler","dlss-enabler-headless.dll"),true);
            File.Copy(srcAmd,Path.Combine(newPkg,"optiscaler","amdxcffx64.dll"),true);
            File.Copy(srcStream,Path.Combine(newPkg,"optiscaler","streamline","sl.interposer.dll"),true);

            // Seed old and recent logs
            for(int i=1;i<=8;i++){
                string logFile=Path.Combine(LogsRoot,"session-"+i+".jsonl");
                File.WriteAllText(logFile,"{\"event\":\""+i+"\"}\n");
                File.SetLastWriteTimeUtc(logFile,DateTime.UtcNow.AddDays(-(10-i)));
            }
            File.WriteAllText(Path.Combine(LogsRoot,"latest-run.json"),"{}");
            File.WriteAllText(Path.Combine(LogsRoot,"build-dark.txt"),"old dev output");
            File.WriteAllText(Path.Combine(LogsRoot,"storage-cleanup.json"),"{}");
            File.WriteAllText(Path.Combine(LogsRoot,"legacy","old.log"),"legacy");

            // Seed registered game referencing sgdb-10.cover + active & orphan backup objects
            string gameExe=Path.Combine(ws,"FakeGame","Game.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(gameExe));
            File.WriteAllBytes(gameExe,PeFixture());
            var lib=new GameLibrary();
            lib.games.Add(new InstalledGame{Name="FakeGame",Executable=gameExe});
            SaveLibrary(lib);
            SaveArtwork(gameExe,new ArtworkRecord{gameId=1,imageId=10,title="FakeGame"});
            string activeHash=StoreBackupObject(srcEnabler);
            string orphanHash=StoreBackupObject(srcAmd);
            string txDir=Path.Combine(BackupRoot,"tx-active");
            Directory.CreateDirectory(txDir);
            File.WriteAllText(Path.Combine(txDir,"transaction.json"),"{\"files\":[],\"compressedOriginals\":{\"dxgi.dll\":\""+activeHash+"\"}}");

            // 1. MeasureStorage detects cache, old files, orphans, and deduplicable bytes
            var before=MeasureStorage();
            Check(before.CacheBytes>=32768+8192&&before.OldPackages==1&&before.OrphanFiles>=2&&before.DeduplicableFiles==3&&before.ReclaimableBytes>before.CacheBytes,"Storage measurement accurately accounts for cache, superseded packages, orphans and duplicate DLLs");

            // 2. ClearAppCache removes only cache and preserves packages, artwork, sources and backups
            var cacheCleared=ClearAppCache();
            Check(cacheCleared.BytesFreed>=32768+8192&&!File.Exists(dlArchive)&&!File.Exists(thumb)&&!File.Exists(notesCache)&&!Directory.Exists(tempDir)&&Directory.Exists(oldPkg)&&File.Exists(keepArt)&&File.Exists(srcStream),"Clear cache removes downloaded archives, preview thumbs and temp files without touching packages or artwork");

            // 3. RemoveOldFiles removes superseded nightly, legacy logs and old sessions while preserving latest nightly, Path Tracing and latest-run.json
            var oldRemoved=RemoveOldFiles(5);
            Check(oldRemoved.DirectoriesRemoved>=2&&!Directory.Exists(oldPkg)&&Directory.Exists(newPkg)&&Directory.Exists(ptPkg)&&File.Exists(Path.Combine(LogsRoot,"latest-run.json"))&&!File.Exists(Path.Combine(LogsRoot,"build-dark.txt"))&&!File.Exists(Path.Combine(LogsRoot,"storage-cleanup.json"))&&!Directory.Exists(Path.Combine(LogsRoot,"legacy"))&&!File.Exists(Path.Combine(newPkg,"OptiScaler.ini.bak"))&&Directory.GetFiles(LogsRoot,"session-*.jsonl").Length==5,"Delete old files removes superseded nightlies, leftover dev .txt logs and old sessions while retaining latest nightly, Path Tracing builds and recent logs");

            // 4. Fail-safe: unreadable transaction.json aborts orphan backup object deletion
            string badTx=Path.Combine(BackupRoot,"tx-corrupt");Directory.CreateDirectory(badTx);
            File.WriteAllText(Path.Combine(badTx,"transaction.json"),"{broken-json");
            Check(FindOrphanBackupObjects().Count==0,"Corrupted backup journal safely blocks orphan backup object pruning");
            Directory.Delete(badTx,true);

            // 5. OptimizeStorage removes orphan artwork, orphan backup object, and hard-link deduplicates latest package DLLs when NTFS hard links are permitted
            long totalBeforeOpt=MeasureStorage().TotalBytes;
            bool hardLinksSupported=false;
            string hlProbe=Path.Combine(ws,".hl-probe");
            try{hardLinksSupported=CreateHardLinkW(hlProbe,srcStream,IntPtr.Zero);}finally{if(File.Exists(hlProbe))File.Delete(hlProbe);}
            var opt=OptimizeStorage();
            Check(!File.Exists(orphanArt)&&File.Exists(keepArt)&&!File.Exists(BackupObjectPath(orphanHash))&&File.Exists(BackupObjectPath(activeHash))&&(!hardLinksSupported||(opt.FilesDeduplicated==3&&SamePhysicalFile(srcStream,Path.Combine(newPkg,"optiscaler","streamline","sl.interposer.dll"))))&&MeasureStorage().TotalBytes<totalBeforeOpt,"Optimize storage removes unreferenced artwork and backup objects and deduplicates identical package DLLs safely");

            // 6. Clearing source/streamline leaves hard-linked latest package DLL intact
            ClearStreamline();
            string linkedTarget=Path.Combine(newPkg,"optiscaler","streamline","sl.interposer.dll");
            Check(!Directory.Exists(StreamlineRoot)&&File.Exists(linkedTarget)&&new FileInfo(linkedTarget).Length==dllPayload.Length,"Prepared package DLLs remain intact after ClearStreamline even when hard-linked");

            // 7. Unused Path Tracing packages are removed; the newest per game set and those a game uses stay
            string ptRoot=Path.Combine(ws,"cp2077_rrfork","output");
            Func<string,string,string,string> seedPt=(name,linked,exe)=>{
                string p=Path.Combine(ptRoot,name);Directory.CreateDirectory(p);
                File.WriteAllText(Path.Combine(p,"OptiScaler.dll"),"dll-"+name);File.WriteAllText(Path.Combine(p,"OptiScaler.ini"),"[FrameGen]\n");File.WriteAllBytes(Path.Combine(p,"payload.bin"),new byte[65536]);
                File.WriteAllText(Path.Combine(p,"instalacao.json"),"{\"optiscaler\":\""+name+"\",\"linkedUtc\":\""+linked+"\",\"pathTracingExecutables\":[\""+exe+"\"]}");return p;};
            string ptOld=seedPt("pt-old","2026-11-01T00:00:00+00:00","Cyberpunk2077.exe");
            string ptInstalled=seedPt("pt-installed","2026-11-02T00:00:00+00:00","Cyberpunk2077.exe");
            string ptNewest=seedPt("pt-newest","2026-11-03T00:00:00+00:00","Cyberpunk2077.exe");
            string ptOther=seedPt("pt-other","2026-10-01T00:00:00+00:00","Other.exe");
            string cpExe=Path.Combine(ws,"Cyberpunk","Cyberpunk2077.exe");Directory.CreateDirectory(Path.GetDirectoryName(cpExe));File.WriteAllBytes(cpExe,PeFixture());
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(cpExe),"OptiScaler-Tools.install.json"),Json.Serialize(new GameManifest{executable=cpExe,optiscaler="pt-installed",pathTracing=true,files=new Dictionary<string,string>()}));
            var withCyberpunk=ReadLibrary();withCyberpunk.games.Add(new InstalledGame{Name="Cyberpunk 2077",Executable=cpExe});SaveLibrary(withCyberpunk);
            var ptMeasure=MeasureStorage();
            Check(ptMeasure.PathTracingPackages==2&&ptMeasure.PathTracingBytes>=65536&&ptMeasure.ReclaimableBytes>=ptMeasure.PathTracingBytes,"Storage measurement reports unused Path Tracing packages as reclaimable");
            File.Copy(LibraryPath,LibraryPath+".keep",true);File.WriteAllText(LibraryPath,"{broken");
            Check(FindUnusedPathTracingPackages().Count==0,"An unreadable installed-games list keeps every Path Tracing package");
            File.Copy(LibraryPath+".keep",LibraryPath,true);
            var ptOpt=OptimizeStorage();
            Check(!Directory.Exists(ptOld)&&!Directory.Exists(ptPkg)&&Directory.Exists(ptInstalled)&&Directory.Exists(ptNewest)&&Directory.Exists(ptOther)&&ptOpt.BytesFreed>=65536&&MeasureStorage().PathTracingPackages==0,
                  "Optimize storage removes unused Path Tracing packages and keeps the newest per game and any a game uses");
        }finally{Root=savedRoot;ProfileRootOverride=savedProfile;}
    }
}
