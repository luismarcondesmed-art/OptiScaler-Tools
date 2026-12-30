using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;

// DLSS Enabler has no public download the app can use without an account, so updates pick up the
// newest build the user has already downloaded.
internal static partial class Program
{
    const long MaxDlssEnablerBytes = 256L * 1024 * 1024;

    // Tests set this; without it, test mode never reads the real Downloads folder.
    static string DlssEnablerDownloadsOverride;

    static string DlssEnablerHeldVersionPath { get { return Path.Combine(DataRoot, "dlss-enabler-held-version.txt"); } }

    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

    // The folder can be moved to another drive, so it is not assumed to be under the user profile.
    static string UserDownloadsFolder()
    {
        if (DlssEnablerDownloadsOverride != null || TestMode) return DlssEnablerDownloadsOverride;
        IntPtr value = IntPtr.Zero;
        try
        {
            return SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out value) == 0
                ? Marshal.PtrToStringUni(value) : null;
        }
        finally { Marshal.FreeCoTaskMem(value); }
    }

    // The numeric version of a DLSS Enabler DLL, or null for any other file.
    static Version DlssEnablerVersion(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            if (!string.Equals((info.ProductName ?? "").Trim(), "DLSS Enabler", StringComparison.OrdinalIgnoreCase)) return null;
            var version = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
            return version > new Version(0, 0, 0, 0) ? version : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    // Going back to an older build by hand is a choice: keep the newer one from returning by itself.
    static void RememberDlssEnablerChoice(Version previous, Version current)
    {
        try
        {
            if (previous != null && current != null && current < previous)
            {
                var held = HeldDlssEnablerVersion();
                Directory.CreateDirectory(DataRoot);
                File.WriteAllText(DlssEnablerHeldVersionPath, (held != null && held > previous ? held : previous).ToString());
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static Version HeldDlssEnablerVersion()
    {
        try
        {
            Version held;
            return File.Exists(DlssEnablerHeldVersionPath) && Version.TryParse(File.ReadAllText(DlssEnablerHeldVersionPath).Trim(), out held) ? held : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    static bool ReadableLocalFile(string path)
    {
        // 0x400000: a cloud file that would be downloaded just by reading it.
        return ((int)File.GetAttributes(path) & ((int)(FileAttributes.ReparsePoint | FileAttributes.Offline) | 0x400000)) == 0;
    }

    static IEnumerable<string> DlssEnablerDownloadFiles(string folder)
    {
        var folders = new List<string> { folder };
        folders.AddRange(Directory.GetDirectories(folder).Where(x =>
            Path.GetFileName(x).IndexOf("enabler", StringComparison.OrdinalIgnoreCase) >= 0
            && (File.GetAttributes(x) & FileAttributes.ReparsePoint) == 0));
        foreach (string current in folders)
        {
            string[] files;
            try { files = Directory.GetFiles(current); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (string file in files)
            {
                string extension = Path.GetExtension(file);
                if (extension.Equals(".dll", StringComparison.OrdinalIgnoreCase) || extension.Equals(".zip", StringComparison.OrdinalIgnoreCase)) yield return file;
            }
        }
    }

    // Returns the DLL itself, or the one inside a ZIP extracted to the scratch folder.
    static IEnumerable<string> DlssEnablerCandidates(string file, string scratch)
    {
        if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return new[] { file };
        var found = new List<string>();
        using (var zip = ZipFile.OpenRead(file))
            foreach (var entry in zip.Entries)
            {
                if (!entry.Name.Equals("version.dll", StringComparison.OrdinalIgnoreCase)
                    && !entry.Name.Equals("dlss-enabler.dll", StringComparison.OrdinalIgnoreCase)
                    && !entry.Name.Equals("dlss-enabler-headless.dll", StringComparison.OrdinalIgnoreCase)) continue;
                if (entry.Length == 0 || entry.Length > MaxDlssEnablerBytes) continue;
                Directory.CreateDirectory(scratch);
                string target = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".dll");
                entry.ExtractToFile(target);
                found.Add(target);
            }
        return found;
    }

    // Applies the newest DLSS Enabler from the Downloads folder when it is newer than the one in use.
    // A problem here never stops the update of the games.
    static bool RefreshDlssEnablerFromDownloads()
    {
        string scratch = Path.Combine(DataRoot, "enabler-" + Guid.NewGuid().ToString("N"));
        try
        {
            string folder = UserDownloadsFolder();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;
            string source = ResolveDlssEnablerSource();
            var current = source == null ? null : DlssEnablerVersion(source);
            // A local file without a readable version was placed there on purpose and cannot be compared.
            if (source != null && current == null) return false;

            var best = current;
            var held = HeldDlssEnablerVersion();
            if (held != null && (best == null || held > best)) best = held;
            string selected = null, origin = null;
            foreach (string file in DlssEnablerDownloadFiles(folder))
            {
                try
                {
                    if (!ReadableLocalFile(file)) continue;
                    foreach (string candidate in DlssEnablerCandidates(file, scratch))
                    {
                        var version = DlssEnablerVersion(candidate);
                        if (version == null || best != null && version <= best || !IsAmd64Dll(candidate)) continue;
                        best = version; selected = candidate; origin = file;
                    }
                }
                // Unfinished, damaged or locked downloads are common in this folder.
                catch (IOException) { }
                catch (InvalidDataException) { }
                catch (UnauthorizedAccessException) { }
                catch (NotSupportedException) { }
            }
            if (selected == null)
            {
                WriteEvent("INFO", "DLSS_ENABLER_CURRENT", "No newer DLSS Enabler was found in the Downloads folder.", new { version = current == null ? null : current.ToString() });
                return false;
            }
            WriteEvent("INFO", "DLSS_ENABLER_FOUND", "Using DLSS Enabler " + best + " from " + Path.GetFileName(origin) + " in the Downloads folder.",
                new { file = origin, version = best.ToString(), previous = current == null ? null : current.ToString() });
            UpdateDlssEnabler(selected);
            return true;
        }
        catch (Exception e)
        {
            WriteEvent("WARN", "W_DLSS_ENABLER_DOWNLOADS", "Could not update DLSS Enabler from the Downloads folder. Continuing with the current one.", new { error = DescribeException(e), code = ErrorCode(e) });
            return false;
        }
        finally { DeleteScratch(scratch); }
    }
}
