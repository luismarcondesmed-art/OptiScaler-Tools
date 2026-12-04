using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Phase 1 automation helpers: update availability, running-game protection and
// automatic package preparation for installs.
internal static partial class Program
{
    static string latestNightlyValue;
    static DateTime latestNightlyStamp;

    // Latest nightly tag seen by the most recent online check. The release-notes cache starts
    // with the tag, so this also works offline after one successful check.
    static string LatestKnownNightly()
    {
        try
        {
            if (!File.Exists(NotesCachePath))
            {
                return null;
            }

            DateTime stamp = File.GetLastWriteTimeUtc(NotesCachePath);
            if (stamp != latestNightlyStamp)
            {
                string notes = CachedReleaseNotes() ?? "";
                string first = notes.Replace("\r\n", "\n").Split('\n')[0].Trim();
                latestNightlyValue = first.Length == 0 ? null : first;
                latestNightlyStamp = stamp;
            }

            return latestNightlyValue;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A different tag counts as newer, except when both are dated nightly tags and the
    // installed one is the same age or newer.
    static bool IsNewerNightly(string latest, string installed)
    {
        if (string.IsNullOrWhiteSpace(latest) || string.IsNullOrWhiteSpace(installed))
        {
            return false;
        }

        if (latest.Equals(installed, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string latestStamp = NightlyStamp(latest);
        string installedStamp = NightlyStamp(installed);
        if (latestStamp != null && installedStamp != null)
        {
            return string.CompareOrdinal(latestStamp, installedStamp) > 0;
        }

        return true;
    }

    static string NightlyStamp(string tag)
    {
        var match = Regex.Match(tag, @"^nightly-(\d{8})(?:-(\d{6}))?", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return null;
        }

        return match.Groups[1].Value + (match.Groups[2].Success ? match.Groups[2].Value : "000000");
    }

    // Path Tracing builds are chosen explicitly per game and are never flagged.
    static bool GameUpdateAvailable(InstalledGame game)
    {
        if (game == null || !File.Exists(game.Executable))
        {
            return false;
        }

        var manifest = ReadGameManifest(game.Folder);
        if (manifest == null || manifest.pathTracing)
        {
            return false;
        }

        return IsNewerNightly(LatestKnownNightly(), manifest.optiscaler ?? game.OptiScaler);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

    // CloseHandle is declared in UserProfile.cs.

    const uint ProcessQueryLimitedInformation = 0x1000;

    static string ProcessImagePath(int processId)
    {
        IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var name = new StringBuilder(1024);
            int size = name.Capacity;
            return QueryFullProcessImageName(handle, 0, name, ref size) ? name.ToString(0, size) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    // Returns the file name of a process started from the folder or its subfolders, or null.
    // This application's own processes (GUI and setup worker) are ignored unless includeSelf is set.
    static string RunningProcessIn(string folder, bool includeSelf = false)
    {
        string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string self = Path.GetFullPath(typeof(Program).Assembly.Location);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                string path;
                try
                {
                    path = ProcessImagePath(process.Id);
                }
                catch (Exception)
                {
                    continue;
                }

                if (path == null || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!includeSelf && path.Equals(self, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return Path.GetFileName(path);
            }
        }

        return null;
    }

    // Stops before any file in the game folder is changed while the game is running.
    static void EnsureGameClosed(string executable)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(executable));
        if (!Directory.Exists(folder))
        {
            return;
        }

        string running = RunningProcessIn(folder);
        if (running != null)
        {
            throw new AppError("E_GAME_RUNNING", 50, running + " is running from the game folder. Close the game, then try again. No files were changed.");
        }
    }

    // Prepares the newest nightly for an install. When the online check or preparation fails but
    // a prepared package already exists, that package is used and a warning is recorded.
    static string PrepareLatestForInstall()
    {
        using (var gate = AcquireLock())
        {
            Organize();
            try
            {
                Install().GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                string existing = LatestBuild();
                if (existing == null)
                {
                    throw;
                }

                WriteEvent("WARN", "W_PACKAGE_FALLBACK", "Could not check or prepare the latest nightly. Installing the newest prepared package instead.", new { package = Path.GetFileName(existing), error = DescribeException(e), code = ErrorCode(e) });
            }
        }

        string latest = LatestBuild();
        if (latest == null)
        {
            throw new AppError("E_PACKAGE", 30, "No OptiScaler package could be prepared for installation.");
        }

        return latest;
    }
}
