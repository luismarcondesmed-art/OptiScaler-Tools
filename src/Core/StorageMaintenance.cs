using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

internal static partial class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    [StructLayout(LayoutKind.Sequential)]
    struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(IntPtr hFile, out ByHandleFileInformation lpFileInformation);

    internal sealed class StorageSummary
    {
        public long TotalBytes;
        public long CacheBytes;
        public int CacheFiles;
        public long OldFilesBytes;
        public int OldPackages;
        public int OldLogs;
        public long OrphanBytes;
        public int OrphanFiles;
        public long DeduplicableBytes;
        public int DeduplicableFiles;
        public long PathTracingBytes;
        public int PathTracingPackages;
        public long ReclaimableBytes { get { return CacheBytes + OldFilesBytes + OrphanBytes + DeduplicableBytes + PathTracingBytes; } }
    }

    internal sealed class StorageCleanResult
    {
        public int FilesRemoved;
        public int DirectoriesRemoved;
        public int FilesDeduplicated;
        public long BytesFreed;
        public void Add(StorageCleanResult other)
        {
            if (other == null) return;
            FilesRemoved += other.FilesRemoved;
            DirectoriesRemoved += other.DirectoriesRemoved;
            FilesDeduplicated += other.FilesDeduplicated;
            BytesFreed += other.BytesFreed;
        }
    }

    static bool IsReparse(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch { return true; }
    }

    static bool TryFileId(string path, out uint volume, out ulong index)
    {
        volume = 0; index = 0;
        if (!File.Exists(path) || IsReparse(path)) return false;
        IntPtr handle = CreateFileW(path, 0, 7, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return false;
        try
        {
            ByHandleFileInformation info;
            if (!GetFileInformationByHandle(handle, out info)) return false;
            volume = info.VolumeSerialNumber;
            index = ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
            return true;
        }
        finally { CloseHandle(handle); }
    }

    static bool SamePhysicalFile(string left, string right)
    {
        uint v1, v2; ulong i1, i2;
        return TryFileId(left, out v1, out i1) && TryFileId(right, out v2, out i2) && v1 == v2 && i1 == i2;
    }

    static void CopyOrLinkReadOnly(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        if (!IsReparse(source))
        {
            string temp = target + ".hl-" + Guid.NewGuid().ToString("N");
            string prev = target + ".old-" + Guid.NewGuid().ToString("N");
            bool movedPrev = false;
            try
            {
                if (CreateHardLinkW(temp, source, IntPtr.Zero))
                {
                    if (File.Exists(target)) { File.Move(target, prev); movedPrev = true; }
                    File.Move(temp, target);
                    if (movedPrev) try { File.Delete(prev); } catch { }
                    return;
                }
            }
            catch
            {
                if (movedPrev && !File.Exists(target) && File.Exists(prev))
                    try { File.Move(prev, target); } catch { }
            }
            finally
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
                if (File.Exists(prev) && File.Exists(target)) try { File.Delete(prev); } catch { }
            }
        }
        File.Copy(source, target, true);
    }

    static void CopyTreeReadOnly(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            string target = Path.Combine(to, Path.GetFileName(file));
            if (file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) CopyOrLinkReadOnly(file, target);
            else File.Copy(file, target, true);
        }
        foreach (string dir in Directory.GetDirectories(from))
            CopyTreeReadOnly(dir, Path.Combine(to, Path.GetFileName(dir)));
    }

    static bool TryDeduplicateFile(string source, string target, out long savedBytes)
    {
        savedBytes = 0;
        if (!File.Exists(source) || !File.Exists(target) || IsReparse(source) || IsReparse(target)) return false;
        if (SamePhysicalFile(source, target)) return false;
        long length = new FileInfo(target).Length;
        if (length == 0 || new FileInfo(source).Length != length) return false;
        if (!string.Equals(Hash(source), Hash(target), StringComparison.OrdinalIgnoreCase)) return false;
        string temp = target + ".hl-" + Guid.NewGuid().ToString("N");
        string prev = target + ".old-" + Guid.NewGuid().ToString("N");
        bool movedPrev = false;
        try
        {
            if (!CreateHardLinkW(temp, source, IntPtr.Zero)) return false;
            File.Move(target, prev);
            movedPrev = true;
            File.Move(temp, target);
            try { File.Delete(prev); } catch { }
            savedBytes = length;
            return true;
        }
        catch
        {
            if (movedPrev && !File.Exists(target) && File.Exists(prev))
                try { File.Move(prev, target); } catch { }
            return false;
        }
        finally
        {
            if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            if (File.Exists(prev) && File.Exists(target)) try { File.Delete(prev); } catch { }
        }
    }

    static IEnumerable<string> SafeEnumerateFiles(string root)
    {
        if (!Directory.Exists(root) || IsReparse(root)) yield break;
        string[] files;
        try { files = Directory.GetFiles(root); } catch { yield break; }
        foreach (string file in files) if (!IsReparse(file)) yield return file;
        string[] dirs;
        try { dirs = Directory.GetDirectories(root); } catch { yield break; }
        foreach (string dir in dirs)
        {
            if (IsReparse(dir)) continue;
            foreach (string nested in SafeEnumerateFiles(dir)) yield return nested;
        }
    }

    static long SafeDirectoryBytes(string folder, out int fileCount, HashSet<string> seenInodes = null)
    {
        long total = 0; fileCount = 0;
        foreach (string file in SafeEnumerateFiles(folder))
        {
            try
            {
                if (seenInodes != null)
                {
                    uint vol; ulong idx;
                    if (TryFileId(file, out vol, out idx) && !seenInodes.Add(vol + ":" + idx)) continue;
                }
                total += new FileInfo(file).Length;
                fileCount++;
            }
            catch { }
        }
        return total;
    }

    static bool SafeDeleteFile(string path, string allowedRoot, StorageCleanResult result)
    {
        try
        {
            if (!File.Exists(path) || IsReparse(path) || !UnderDirectory(path, allowedRoot)) return false;
            long size = new FileInfo(path).Length;
            File.Delete(path);
            result.FilesRemoved++;
            result.BytesFreed += size;
            return true;
        }
        catch { return false; }
    }

    static bool SafeDeleteDirectory(string folder, string allowedRoot, StorageCleanResult result)
    {
        try
        {
            if (!Directory.Exists(folder) || IsReparse(folder) || !UnderDirectory(folder, allowedRoot)) return false;
            int files;
            long size = SafeDirectoryBytes(folder, out files);
            Directory.Delete(folder, true);
            result.DirectoriesRemoved++;
            result.FilesRemoved += files;
            result.BytesFreed += size;
            return true;
        }
        catch { return false; }
    }

    static List<string> FindSupersededPackages(string protectedPath = null)
    {
        var result = new List<string>();
        if (!Directory.Exists(BuildsRoot) || IsReparse(BuildsRoot)) return result;
        string latest = LatestBuild();
        foreach (string dir in Directory.GetDirectories(BuildsRoot))
        {
            string name = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(name) || name.StartsWith(".") || name.Equals("path-tracing", StringComparison.OrdinalIgnoreCase)) continue;
            if (IsReparse(dir) || !File.Exists(Path.Combine(dir, "instalacao.json"))) continue;
            var meta = ReadPreparedPackage(dir);
            if (meta != null && meta.IsPathTracing) continue;
            if (!string.IsNullOrEmpty(latest) && SameDirectory(dir, latest)) continue;
            if (!string.IsNullOrEmpty(protectedPath) && UnderDirectory(protectedPath, dir)) continue;
            result.Add(dir);
        }
        return result;
    }

    // Path Tracing packages are experimental builds that pile up (about 600 MB each). Keep every package a
    // registered game uses and the newest one for each set of supported games; the rest can be removed.
    // If the installed-games list cannot be read, nothing is considered unused.
    static List<string> FindUnusedPathTracingPackages(string protectedPath = null)
    {
        var result = new List<string>();
        var inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var game in ReadLibrary().games)
            {
                var manifest = ReadGameManifest(game.Folder) ?? ReadProfileManifest(game.Executable);
                if (manifest == null || !UsesPathTracingPackage(manifest)) continue;
                if (!string.IsNullOrEmpty(manifest.optiscaler)) inUse.Add(manifest.optiscaler);
                var installed = InstalledPathTracingPackage(manifest);
                if (installed != null) inUse.Add(Path.GetFileName(installed.Folder));
            }
        }
        catch { return result; }
        var packages = new List<PreparedPackage>();
        foreach (string root in PathTracingRoots())
        {
            if (!Directory.Exists(root) || IsReparse(root)) continue;
            foreach (string dir in Directory.GetDirectories(root))
            {
                if (IsReparse(dir) || !IsInstallablePackage(dir)) continue;
                var package = ReadPreparedPackage(dir);
                if (package != null && package.IsPathTracing) packages.Add(package);
            }
        }
        foreach (var group in packages.GroupBy(x => string.Join("|", x.pathTracingExecutables.Select(e => e.ToLowerInvariant()).OrderBy(e => e, StringComparer.Ordinal))))
        {
            var newest = group.OrderByDescending(x => x.linkedUtc ?? "", StringComparer.Ordinal).ThenByDescending(x => x.optiscaler, StringComparer.Ordinal).First();
            foreach (var package in group)
            {
                if (package == newest || inUse.Contains(package.optiscaler) || inUse.Contains(Path.GetFileName(package.Folder))) continue;
                if (!string.IsNullOrEmpty(protectedPath) && UnderDirectory(protectedPath, package.Folder)) continue;
                result.Add(package.Folder);
            }
        }
        return result;
    }

    // Bytes that deleting the folders would really free: files hard-linked from kept folders are not counted.
    static long UniqueBytes(IEnumerable<string> folders, IEnumerable<string> keptRoots, out int fileCount)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var removed = new HashSet<string>(folders, StringComparer.OrdinalIgnoreCase);
        int ignored;
        foreach (string kept in keptRoots.Where(Directory.Exists))
            foreach (string file in SafeEnumerateFiles(kept))
            {
                if (removed.Any(folder => UnderDirectory(file, folder))) continue;
                uint vol; ulong idx; if (TryFileId(file, out vol, out idx)) seen.Add(vol + ":" + idx);
            }
        long total = 0; fileCount = 0;
        foreach (string folder in removed) { total += SafeDirectoryBytes(folder, out ignored, seen); fileCount += ignored; }
        return total;
    }

    static StorageCleanResult RemoveUnusedPathTracingPackages(string protectedPath = null)
    {
        var result = new StorageCleanResult();
        var unused = FindUnusedPathTracingPackages(protectedPath);
        if (unused.Count == 0) return result;
        int files;
        long unique = UniqueBytes(unused, new[] { SourceRoot, BuildsRoot }.Concat(PathTracingRoots()), out files);
        foreach (string package in unused)
        {
            var scratch = new StorageCleanResult();
            if (SafeDeleteDirectory(package, Path.GetDirectoryName(package), scratch)) { result.DirectoriesRemoved++; result.FilesRemoved += scratch.FilesRemoved; }
        }
        result.BytesFreed = result.DirectoriesRemoved == unused.Count ? unique : 0;
        WriteEvent("INFO", "STORAGE_PATH_TRACING_REMOVED", "Removed " + result.DirectoriesRemoved + " unused Path Tracing package" + (result.DirectoriesRemoved == 1 ? "" : "s") + ".",
            new { packages = unused.Select(Path.GetFileName).ToArray(), bytes = result.BytesFreed });
        return result;
    }

    static List<string> FindOldLogFiles(int keepSessions)
    {
        var oldFiles = new List<string>();
        if (!Directory.Exists(LogsRoot) || IsReparse(LogsRoot)) return oldFiles;
        var protectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "latest-run.json" };
        if (TestMode)
        {
            protectedNames.Add("tests.log");
            protectedNames.Add("tests.jsonl");
            protectedNames.Add("test-results.txt");
            protectedNames.Add("test-errors.txt");
        }
        var groups = new Dictionary<string, List<FileInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(LogsRoot))
        {
            if (IsReparse(file)) continue;
            string name = Path.GetFileName(file);
            if (protectedNames.Contains(name)) continue;
            string ext = Path.GetExtension(name);
            if (ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) || name.Equals("storage-cleanup.json", StringComparison.OrdinalIgnoreCase))
            {
                oldFiles.Add(file);
                continue;
            }
            if (!ext.Equals(".log", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".jsonl", StringComparison.OrdinalIgnoreCase)) continue;
            string stem = Path.GetFileNameWithoutExtension(name);
            if (!TestMode && (stem.Equals("tests", StringComparison.OrdinalIgnoreCase) || stem.Equals("application", StringComparison.OrdinalIgnoreCase)))
            {
                oldFiles.Add(file);
                continue;
            }
            if (!string.IsNullOrEmpty(SessionId) && stem.Equals(SessionId, StringComparison.OrdinalIgnoreCase)) continue;
            List<FileInfo> list;
            if (!groups.TryGetValue(stem, out list)) { list = new List<FileInfo>(); groups[stem] = list; }
            list.Add(new FileInfo(file));
        }
        var ordered = groups.OrderByDescending(g => g.Value.Max(f => f.LastWriteTimeUtc)).ToList();
        for (int i = Math.Max(0, keepSessions); i < ordered.Count; i++)
            foreach (var info in ordered[i].Value) oldFiles.Add(info.FullName);
        return oldFiles;
    }

    static IEnumerable<KeyValuePair<string, string>> DeduplicablePackagePairs(string packageFolder)
    {
        if (string.IsNullOrEmpty(packageFolder) || !Directory.Exists(packageFolder) || IsReparse(packageFolder)) yield break;
        string opti = Path.Combine(packageFolder, "optiscaler");
        if (!Directory.Exists(opti) || IsReparse(opti)) yield break;
        string enabler = ResolveDlssEnablerSource();
        string targetEnabler = Path.Combine(opti, "dlss-enabler-headless.dll");
        if (!string.IsNullOrEmpty(enabler) && File.Exists(enabler) && File.Exists(targetEnabler))
            yield return new KeyValuePair<string, string>(enabler, targetEnabler);
        string amd = Path.Combine(SourceRoot, "amd_files");
        if (Directory.Exists(amd) && !IsReparse(amd))
            foreach (string file in Directory.GetFiles(amd, "*.dll"))
            {
                string target = Path.Combine(opti, Path.GetFileName(file));
                if (File.Exists(target)) yield return new KeyValuePair<string, string>(file, target);
            }
        string targetStreamline = Path.Combine(opti, "streamline");
        if (Directory.Exists(StreamlineRoot) && !IsReparse(StreamlineRoot) && Directory.Exists(targetStreamline) && !IsReparse(targetStreamline))
            foreach (string file in Directory.GetFiles(StreamlineRoot, "*.dll"))
            {
                string target = Path.Combine(targetStreamline, Path.GetFileName(file));
                if (File.Exists(target)) yield return new KeyValuePair<string, string>(file, target);
            }
    }

    static HashSet<string> ReferencedArtworkFiles()
    {
        var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Action<ArtworkRecord> record = r =>
        {
            if (r == null || r.imageId <= 0) return;
            referenced.Add("sgdb-" + r.imageId + ".cover");
            referenced.Add("hero-" + r.imageId + ".png");
            referenced.Add("icon-" + r.imageId + ".png");
        };
        try { foreach (var game in ReadLibrary().games) record(ReadArtwork(game.Executable)); } catch { }
        if (Directory.Exists(UserProfileRoot) && !IsReparse(UserProfileRoot))
        {
            foreach (string dir in Directory.GetDirectories(UserProfileRoot))
            {
                if (Path.GetFileName(dir).StartsWith(".") || IsReparse(dir)) continue;
                string meta = Path.Combine(dir, "artwork.json");
                if (!File.Exists(meta)) continue;
                try { record(Json.Deserialize<ArtworkRecord>(File.ReadAllText(meta))); } catch { }
            }
        }
        return referenced;
    }

    static List<string> FindOrphanArtworkFiles()
    {
        var orphans = new List<string>();
        if (!Directory.Exists(ArtworkRoot) || IsReparse(ArtworkRoot)) return orphans;
        var keep = ReferencedArtworkFiles();
        foreach (string file in Directory.GetFiles(ArtworkRoot))
        {
            if (IsReparse(file)) continue;
            string name = Path.GetFileName(file);
            if (name.StartsWith("preview-", StringComparison.OrdinalIgnoreCase)) continue; // handled as cache
            if ((name.StartsWith("sgdb-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("hero-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("icon-", StringComparison.OrdinalIgnoreCase))
                && !keep.Contains(name))
                orphans.Add(file);
        }
        return orphans;
    }

    static List<string> FindOrphanBackupObjects()
    {
        var orphans = new List<string>();
        if (!Directory.Exists(BackupObjectRoot) || IsReparse(BackupObjectRoot)) return orphans;
        var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(BackupRoot)) roots.Add(Path.GetFullPath(BackupRoot));
        foreach (string ws in KnownWorkspaces())
        {
            string b = Path.Combine(ws, "output", ".backups");
            if (Directory.Exists(b)) roots.Add(Path.GetFullPath(b));
        }
        foreach (string root in roots)
        {
            foreach (string file in SafeEnumerateFiles(root))
            {
                if (!Path.GetFileName(file).Equals("transaction.json", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var doc = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
                    if (doc == null) return new List<string>(); // fail-safe: abort if any journal unreadable
                    object compObj;
                    if (doc.TryGetValue("compressedOriginals", out compObj) && compObj is Dictionary<string, object>)
                    {
                        foreach (var kv in (Dictionary<string, object>)compObj)
                        {
                            string hash = Convert.ToString(kv.Value);
                            if (!string.IsNullOrWhiteSpace(hash)) referenced.Add(hash);
                        }
                    }
                }
                catch { return new List<string>(); } // fail-safe
            }
        }
        foreach (string gz in Directory.GetFiles(BackupObjectRoot, "*.gz"))
        {
            if (IsReparse(gz)) continue;
            string hash = Path.GetFileNameWithoutExtension(gz);
            if (!referenced.Contains(hash)) orphans.Add(gz);
        }
        return orphans;
    }

    static List<string> FindLegacyMigratedDuplicates()
    {
        var duplicates = new List<string>();
        string marker = Path.Combine(UserProfileRoot, ".migrations", ArtworkIdentity(Path.Combine(Root, "workspace.exe")) + ".done");
        if (!File.Exists(marker)) return duplicates;
        string profileIndex = Path.Combine(UserProfileRoot, "installed-games.json");
        if (File.Exists(profileIndex))
        {
            foreach (string legacy in new[] { Path.Combine(DataRoot, "installed-games.json"), Path.Combine(DataRoot, "installed-games.json.bak") })
                if (File.Exists(legacy) && !IsReparse(legacy)) duplicates.Add(legacy);
        }
        string profileKey = Path.Combine(UserProfileRoot, "steamgriddb.key");
        string legacyKey = Path.Combine(DataRoot, "steamgriddb.key");
        if (File.Exists(profileKey) && File.Exists(legacyKey) && !IsReparse(legacyKey))
        {
            try { if (string.Equals(Hash(profileKey), Hash(legacyKey), StringComparison.OrdinalIgnoreCase)) duplicates.Add(legacyKey); } catch { }
        }
        return duplicates;
    }

    static bool IsTempArtifact(string name)
    {
        return name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".part", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase);
    }

    static StorageSummary MeasureStorage(string protectedPath = null)
    {
        var s = new StorageSummary();
        int ignored;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        s.TotalBytes += SafeDirectoryBytes(SourceRoot, out ignored, seen);
        s.TotalBytes += SafeDirectoryBytes(BuildsRoot, out ignored, seen);
        foreach (string root in PathTracingRoots())
            if (!UnderDirectory(root, BuildsRoot)) s.TotalBytes += SafeDirectoryBytes(root, out ignored, seen);
        if (!UnderDirectory(UserProfileRoot, SourceRoot) && !UnderDirectory(UserProfileRoot, BuildsRoot))
            s.TotalBytes += SafeDirectoryBytes(UserProfileRoot, out ignored, seen);

        // Cache: downloads + preview thumbnails + release-notes cache + temp leftovers
        int dlFiles;
        s.CacheBytes += SafeDirectoryBytes(DownloadsRoot, out dlFiles);
        s.CacheFiles += dlFiles;
        if (Directory.Exists(ArtworkRoot) && !IsReparse(ArtworkRoot))
            foreach (string thumb in Directory.GetFiles(ArtworkRoot, "preview-*.png"))
                if (!IsReparse(thumb)) { try { s.CacheBytes += new FileInfo(thumb).Length; s.CacheFiles++; } catch { } }
        foreach (string note in new[] { Path.Combine(DataRoot, "latest-release-notes.md"), Path.Combine(DataRoot, "latest-release-notes.json"), ChangelogPath })
            if (File.Exists(note) && !IsReparse(note)) { try { s.CacheBytes += new FileInfo(note).Length; s.CacheFiles++; } catch { } }
        if (Directory.Exists(DataRoot) && !IsReparse(DataRoot))
        {
            foreach (string dir in Directory.GetDirectories(DataRoot))
            {
                string name = Path.GetFileName(dir);
                if (name.StartsWith(".build-", StringComparison.OrdinalIgnoreCase) || name.StartsWith(".streamline-", StringComparison.OrdinalIgnoreCase))
                {
                    int n; s.CacheBytes += SafeDirectoryBytes(dir, out n); s.CacheFiles += n;
                }
            }
            foreach (string file in Directory.GetFiles(DataRoot))
                if (!IsReparse(file) && IsTempArtifact(Path.GetFileName(file))) { try { s.CacheBytes += new FileInfo(file).Length; s.CacheFiles++; } catch { } }
        }

        // Old files: superseded prepared nightlies + old log sessions + legacy logs + package .bak
        foreach (string pkg in FindSupersededPackages(protectedPath))
        {
            int n; s.OldFilesBytes += SafeDirectoryBytes(pkg, out n); s.OldPackages++;
        }
        foreach (string log in FindOldLogFiles(5))
        {
            try { s.OldFilesBytes += new FileInfo(log).Length; s.OldLogs++; } catch { }
        }
        string legacyLogs = Path.Combine(LogsRoot, "legacy");
        if (Directory.Exists(legacyLogs) && !IsReparse(legacyLogs))
        {
            int n; s.OldFilesBytes += SafeDirectoryBytes(legacyLogs, out n); s.OldLogs += n;
        }
        string latest = LatestBuild();
        if (!string.IsNullOrEmpty(latest))
        {
            string pkgBak = Path.Combine(latest, "OptiScaler.ini.bak");
            if (File.Exists(pkgBak) && !IsReparse(pkgBak)) { try { s.OldFilesBytes += new FileInfo(pkgBak).Length; } catch { } }
        }

        // Orphans + legacy migrated duplicates
        foreach (string file in FindOrphanArtworkFiles().Concat(FindOrphanBackupObjects()).Concat(FindLegacyMigratedDuplicates()))
        {
            try { s.OrphanBytes += new FileInfo(file).Length; s.OrphanFiles++; } catch { }
        }

        var unusedPathTracing = FindUnusedPathTracingPackages(protectedPath);
        if (unusedPathTracing.Count > 0)
        {
            int n; s.PathTracingBytes = UniqueBytes(unusedPathTracing, new[] { SourceRoot, BuildsRoot }.Concat(PathTracingRoots()), out n);
            s.PathTracingPackages = unusedPathTracing.Count;
        }

        // Deduplicable DLL copies in the retained latest nightly
        foreach (var pair in DeduplicablePackagePairs(latest))
        {
            try
            {
                if (!SamePhysicalFile(pair.Key, pair.Value) && new FileInfo(pair.Key).Length == new FileInfo(pair.Value).Length)
                {
                    s.DeduplicableBytes += new FileInfo(pair.Value).Length;
                    s.DeduplicableFiles++;
                }
            }
            catch { }
        }
        return s;
    }

    static StorageCleanResult ClearAppCache()
    {
        var result = new StorageCleanResult();
        if (Directory.Exists(DownloadsRoot) && !IsReparse(DownloadsRoot))
        {
            foreach (string file in SafeEnumerateFiles(DownloadsRoot).ToArray())
                SafeDeleteFile(file, DownloadsRoot, result);
            foreach (string dir in Directory.GetDirectories(DownloadsRoot))
                if (!IsReparse(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                    try { Directory.Delete(dir, false); } catch { }
        }
        if (Directory.Exists(ArtworkRoot) && !IsReparse(ArtworkRoot))
        {
            foreach (string thumb in Directory.GetFiles(ArtworkRoot, "preview-*.png"))
                SafeDeleteFile(thumb, ArtworkRoot, result);
        }
        foreach (string note in new[] { Path.Combine(DataRoot, "latest-release-notes.md"), Path.Combine(DataRoot, "latest-release-notes.json"), ChangelogPath })
            SafeDeleteFile(note, DataRoot, result);
        if (Directory.Exists(DataRoot) && !IsReparse(DataRoot))
        {
            foreach (string dir in Directory.GetDirectories(DataRoot))
            {
                string name = Path.GetFileName(dir);
                if (name.StartsWith(".build-", StringComparison.OrdinalIgnoreCase) || name.StartsWith(".streamline-", StringComparison.OrdinalIgnoreCase))
                    SafeDeleteDirectory(dir, DataRoot, result);
            }
            foreach (string file in Directory.GetFiles(DataRoot))
                if (IsTempArtifact(Path.GetFileName(file))) SafeDeleteFile(file, DataRoot, result);
        }
        if (Directory.Exists(BuildsRoot) && !IsReparse(BuildsRoot))
        {
            foreach (string file in Directory.GetFiles(BuildsRoot))
                if (IsTempArtifact(Path.GetFileName(file))) SafeDeleteFile(file, BuildsRoot, result);
        }
        WriteEvent("INFO", "STORAGE_CACHE_CLEARED", "Cleared cache: freed " + FormatBytes(result.BytesFreed) + " (" + result.FilesRemoved + " files).",
            new { files = result.FilesRemoved, directories = result.DirectoriesRemoved, bytes = result.BytesFreed });
        return result;
    }

    static StorageCleanResult RemoveOldFiles(int keepLogSessions = 5, string protectedPath = null)
    {
        var result = new StorageCleanResult();
        foreach (string pkg in FindSupersededPackages(protectedPath))
            SafeDeleteDirectory(pkg, BuildsRoot, result);
        foreach (string log in FindOldLogFiles(keepLogSessions))
            SafeDeleteFile(log, LogsRoot, result);
        string legacyLogs = Path.Combine(LogsRoot, "legacy");
        if (Directory.Exists(legacyLogs)) SafeDeleteDirectory(legacyLogs, LogsRoot, result);
        foreach (string parent in new[] { BuildsRoot, DataRoot })
        {
            if (!Directory.Exists(parent) || IsReparse(parent)) continue;
            foreach (string dir in Directory.GetDirectories(parent))
                if (Path.GetFileName(dir).IndexOf(".backup-", StringComparison.OrdinalIgnoreCase) >= 0)
                    SafeDeleteDirectory(dir, parent, result);
        }
        string latest = LatestBuild();
        if (!string.IsNullOrEmpty(latest))
            SafeDeleteFile(Path.Combine(latest, "OptiScaler.ini.bak"), BuildsRoot, result);
        WriteEvent("INFO", "STORAGE_OLD_REMOVED", "Removed old files: freed " + FormatBytes(result.BytesFreed) + " (" + result.FilesRemoved + " files, " + result.DirectoriesRemoved + " folders).",
            new { files = result.FilesRemoved, directories = result.DirectoriesRemoved, bytes = result.BytesFreed });
        return result;
    }

    static StorageCleanResult OptimizeStorage(string protectedPath = null)
    {
        var result = new StorageCleanResult();
        result.Add(ClearAppCache());
        result.Add(RemoveOldFiles(3, protectedPath));
        foreach (string art in FindOrphanArtworkFiles())
            SafeDeleteFile(art, ArtworkRoot, result);
        foreach (string gz in FindOrphanBackupObjects())
            SafeDeleteFile(gz, BackupObjectRoot, result);
        foreach (string dup in FindLegacyMigratedDuplicates())
            SafeDeleteFile(dup, DataRoot, result);
        result.Add(RemoveUnusedPathTracingPackages(protectedPath));
        string latest = LatestBuild();
        foreach (var pair in DeduplicablePackagePairs(latest))
        {
            long saved;
            if (TryDeduplicateFile(pair.Key, pair.Value, out saved))
            {
                result.FilesDeduplicated++;
                result.BytesFreed += saved;
            }
        }
        WriteEvent("INFO", "STORAGE_OPTIMIZED", "Storage optimized: freed " + FormatBytes(result.BytesFreed) + " (" + result.FilesRemoved + " files removed, " + result.FilesDeduplicated + " deduplicated).",
            new { files = result.FilesRemoved, directories = result.DirectoriesRemoved, deduplicated = result.FilesDeduplicated, bytes = result.BytesFreed });
        return result;
    }

    static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024L * 1024) return (bytes / 1024.0).ToString("F1") + " KB";
        if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("F1") + " MB";
        return (bytes / 1073741824.0).ToString("F2") + " GB";
    }
}
