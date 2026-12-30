using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

internal static partial class Program
{
    static string DlssEnablerFolder { get { return Path.Combine(SourceRoot, "dlssenabler"); } }
    static string DlssEnablerCanonicalPath { get { return Path.Combine(DlssEnablerFolder, "version.dll"); } }
    static string DlssEnablerAlternatePath { get { return Path.Combine(DlssEnablerFolder, "dlss-enabler-headless.dll"); } }

    static string ResolveDlssEnablerSource()
    {
        if (File.Exists(DlssEnablerCanonicalPath)) return DlssEnablerCanonicalPath;
        if (File.Exists(DlssEnablerAlternatePath)) return DlssEnablerAlternatePath;
        return null;
    }

    static bool IsAmd64Dll(string path)
    {
        try
        {
            using (var f = File.OpenRead(path))
            using (var r = new BinaryReader(f))
            {
                if (f.Length < 64 || r.ReadUInt16() != 0x5a4d) return false;
                f.Position = 0x3c;
                int pe = r.ReadInt32();
                if (pe < 64 || pe > f.Length - 24) return false;
                f.Position = pe;
                if (r.ReadUInt32() != 0x4550) return false;
                if (r.ReadUInt16() != 0x8664) return false;
                f.Position = pe + 22;
                ushort characteristics = r.ReadUInt16();
                return (characteristics & 0x2000) != 0;
            }
        }
        catch { return false; }
    }

    internal sealed class DlssEnablerInfo
    {
        public bool Exists;
        public string SourcePath;
        public string Version;
        public long SizeBytes;
        public DateTime LastWriteUtc;
        public string Summary;
    }

    internal sealed class DlssEnablerUpdateResult
    {
        public string TargetPath;
        public string Sha256;
        public string Version;
        public long SizeBytes;
        public bool SyncedLatestPackage;
        public string LatestPackageName;
    }

    static string ReadDllVersion(string path)
    {
        try
        {
            var vi = FileVersionInfo.GetVersionInfo(path);
            string version = !string.IsNullOrWhiteSpace(vi.FileVersion) ? vi.FileVersion.Trim() : (vi.ProductVersion ?? "").Trim();
            return string.IsNullOrWhiteSpace(version) ? null : version;
        }
        catch { return null; }
    }

    static DlssEnablerInfo ReadDlssEnablerInfo()
    {
        string source = ResolveDlssEnablerSource();
        if (string.IsNullOrEmpty(source) || !File.Exists(source))
        {
            return new DlssEnablerInfo
            {
                Exists = false,
                Summary = "DLSS Enabler missing (select version.dll or place it in source/dlssenabler)"
            };
        }
        var fi = new FileInfo(source);
        string version = ReadDllVersion(source);
        string summary = !string.IsNullOrEmpty(version)
            ? "DLSS Enabler " + version + "  \u00B7  " + FormatBytes(fi.Length)
            : "DLSS Enabler ready  \u00B7  " + FormatBytes(fi.Length) + "  \u00B7  " + fi.LastWriteTime.ToString("yyyy-MM-dd");
        return new DlssEnablerInfo
        {
            Exists = true,
            SourcePath = source,
            Version = version,
            SizeBytes = fi.Length,
            LastWriteUtc = fi.LastWriteTimeUtc,
            Summary = summary
        };
    }

    static void ClearReadOnlyIfExists(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            var attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
        }
        catch { }
    }

    static DlssEnablerUpdateResult UpdateDlssEnabler(string selectedFilePath)
    {
        if (string.IsNullOrWhiteSpace(selectedFilePath))
            throw new AppError("E_SOURCE_ENABLER", 53, "Select a DLSS Enabler DLL file (version.dll or dlss-enabler-headless.dll).");
        string full = Path.GetFullPath(selectedFilePath);
        if (!File.Exists(full))
            throw new AppError("E_SOURCE_ENABLER", 53, "The selected DLSS Enabler file was not found: " + full);
        if ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
            throw new AppError("E_PATH_LINK", 50, "Linked files are not supported: " + full);
        var info = new FileInfo(full);
        if (info.Length == 0)
            throw new AppError("E_SOURCE_ENABLER", 53, "The selected DLSS Enabler file is empty.");
        if (!IsAmd64Dll(full))
            throw new AppError("E_SOURCE_ENABLER", 53, "Select a valid 64-bit Windows DLL (version.dll or dlss-enabler-headless.dll) from DLSS Enabler.");

        string replaced = ResolveDlssEnablerSource();
        var previousVersion = replaced == null ? null : DlssEnablerVersion(replaced);
        Directory.CreateDirectory(DlssEnablerFolder);
        string target = DlssEnablerCanonicalPath;
        if (!string.Equals(full, Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
        {
            string temp = Path.Combine(DlssEnablerFolder, "version.dll.tmp-" + Guid.NewGuid().ToString("N"));
            try
            {
                File.Copy(full, temp, true);
                ClearReadOnlyIfExists(temp);
                ClearReadOnlyIfExists(target);
                if (File.Exists(target)) File.Delete(target);
                File.Move(temp, target);
            }
            finally
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            }
        }
        if (File.Exists(DlssEnablerAlternatePath) && !string.Equals(Path.GetFullPath(DlssEnablerAlternatePath), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
        {
            try { ClearReadOnlyIfExists(DlssEnablerAlternatePath); File.Delete(DlssEnablerAlternatePath); } catch { }
        }

        string sha256 = Hash(target);
        string version = ReadDllVersion(target);
        RememberDlssEnablerChoice(previousVersion, DlssEnablerVersion(target));
        long size = new FileInfo(target).Length;
        bool syncedLatest = false;
        string latestName = null;

        string latest = LatestBuild();
        if (!string.IsNullOrEmpty(latest) && Directory.Exists(latest))
        {
            string optiDir = Directory.Exists(Path.Combine(latest, "OptiScaler"))
                ? Path.Combine(latest, "OptiScaler")
                : Path.Combine(latest, "optiscaler");
            Directory.CreateDirectory(optiDir);
            string packageDst = Path.Combine(optiDir, "dlss-enabler-headless.dll");
            ClearReadOnlyIfExists(packageDst);
            if (File.Exists(packageDst)) File.Delete(packageDst);
            CopyOrLinkReadOnly(target, packageDst);
            syncedLatest = true;
            latestName = Path.GetFileName(latest);

            string metaPath = Path.Combine(latest, "instalacao.json");
            if (File.Exists(metaPath))
            {
                try
                {
                    var meta = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(metaPath));
                    if (meta != null)
                    {
                        meta["versionSha256"] = sha256;
                        File.WriteAllText(metaPath, Json.Serialize(meta));
                    }
                }
                catch { }
            }
        }

        WriteEvent("INFO", "DLSS_ENABLER_UPDATED",
            "DLSS Enabler updated (" + (string.IsNullOrEmpty(version) ? FormatBytes(size) : "v" + version + ", " + FormatBytes(size)) + ")"
            + (syncedLatest ? " and synced to " + latestName + "." : "."),
            new { path = target, sha256 = sha256, version = version, bytes = size, syncedLatest = syncedLatest, latestPackage = latestName });

        return new DlssEnablerUpdateResult
        {
            TargetPath = target,
            Sha256 = sha256,
            Version = version,
            SizeBytes = size,
            SyncedLatestPackage = syncedLatest,
            LatestPackageName = latestName
        };
    }
}
