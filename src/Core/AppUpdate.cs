using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

// Self-update from this app's own GitHub releases. Only the release GitHub marks as "Latest" is used, its
// OptiScaler-Tools.exe asset must match the SHA-256 digest GitHub reports, and the downloaded file must be a .NET
// assembly named OptiScaler-Tools whose version equals the release tag. The running executable is renamed to
// *.old (Windows allows renaming a running file), the new one takes its place, and the next start removes *.old.
internal static partial class Program
{
    const string AppRepository = "luismarcondesmed-art/OptiScaler-Tools";
    const string AppAssetName = "OptiScaler-Tools.exe";

    internal sealed class AppUpdateInfo
    {
        public string Tag, Notes, Url;
        public Version Version;
        public Asset Executable;
        public bool Newer;
    }

    static Version CurrentAppVersion { get { return typeof(Program).Assembly.GetName().Version; } }
    static string CurrentExecutable { get { return Assembly.GetEntryAssembly() != null ? Assembly.GetEntryAssembly().Location : typeof(Program).Assembly.Location; } }
    static string AppUpdateStaging { get { return Path.Combine(DataRoot, "app-update"); } }

    // "v2.1.0" → 2.1.0. Older date-style tags (v2026.10.22) are not app versions and never count as newer.
    static Version ParseAppVersion(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var match = Regex.Match(tag.Trim(), @"^v?(\d+)\.(\d+)(?:\.(\d+))?$", RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        int major = int.Parse(match.Groups[1].Value);
        if (major >= 1000) return null;
        return new Version(major, int.Parse(match.Groups[2].Value), match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0);
    }

    static Version Normalize(Version version) { return new Version(version.Major, version.Minor, Math.Max(0, version.Build)); }

    static async Task<AppUpdateInfo> CheckAppUpdate()
    {
        string body;
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
        using (var response = await Http.GetAsync("https://api.github.com/repos/" + AppRepository + "/releases/latest", cts.Token))
        {
            if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429) throw new AppError("E_APP_UPDATE_RATE", 20, "GitHub rate-limited the update check. Try again later.");
            if ((int)response.StatusCode == 404) throw new AppError("E_APP_UPDATE_NONE", 20, "No published OptiScaler Tools release was found on GitHub.");
            response.EnsureSuccessStatusCode();
            body = await response.Content.ReadAsStringAsync();
        }
        var info = ReadAppRelease(Json.Deserialize<Release>(body));
        WriteEvent("INFO", "APP_UPDATE_CHECKED", info.Newer ? "OptiScaler Tools " + info.Version + " is available (current " + Normalize(CurrentAppVersion) + ")." : "OptiScaler Tools is up to date (" + Normalize(CurrentAppVersion) + ").", new { tag = info.Tag, current = Normalize(CurrentAppVersion).ToString(), newer = info.Newer });
        return info;
    }

    static AppUpdateInfo ReadAppRelease(Release release)
    {
        var info = new AppUpdateInfo { Tag = release.tag_name, Notes = release.body, Url = release.html_url, Version = ParseAppVersion(release.tag_name) };
        info.Executable = release.assets == null ? null : release.assets.FirstOrDefault(x => string.Equals(x.name, AppAssetName, StringComparison.OrdinalIgnoreCase));
        info.Newer = info.Version != null && info.Executable != null && info.Version > Normalize(CurrentAppVersion);
        return info;
    }

    // The new file must be this app, in the version the release says; a renamed or foreign binary is refused.
    static void ValidateAppBinary(string path, Version expected)
    {
        AssemblyName name;
        try { name = AssemblyName.GetAssemblyName(path); }
        catch (BadImageFormatException) { throw new AppError("E_APP_UPDATE_INVALID", 21, "The downloaded file is not an OptiScaler Tools executable."); }
        // The assembly name follows the output file name, so identity comes from AssemblyTitle (the file description).
        if (!string.Equals(System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription, "OptiScaler Tools", StringComparison.Ordinal)) throw new AppError("E_APP_UPDATE_INVALID", 21, "The downloaded file is not an OptiScaler Tools executable.");
        if (Normalize(name.Version) != expected) throw new AppError("E_APP_UPDATE_INVALID", 21, "The downloaded executable is version " + Normalize(name.Version) + ", but the release is " + expected + ".");
    }

    // Antivirus software may still be reading an executable that was just downloaded, so a locked file is retried briefly.
    // Leftovers are harmless: the next update starts by removing them.
    static void DeleteStaging(string staging)
    {
        for (int attempt = 0; attempt < 10 && Directory.Exists(staging); attempt++)
        {
            try { Directory.Delete(staging, true); }
            catch (IOException) { Thread.Sleep(200); }
            catch (UnauthorizedAccessException) { Thread.Sleep(200); }
        }
    }

    static async Task<string> ApplyAppUpdate(AppUpdateInfo info, string target)
    {
        if (info == null || info.Executable == null || info.Version == null) throw new AppError("E_APP_UPDATE_NONE", 20, "The release has no OptiScaler-Tools.exe to install.");
        if (string.IsNullOrEmpty(info.Executable.digest) || !info.Executable.digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) throw new AppError("E_APP_UPDATE_INVALID", 21, "GitHub did not report a SHA-256 digest for the executable, so it cannot be verified.");
        target = Path.GetFullPath(target);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string staging = AppUpdateStaging;
        DeleteStaging(staging);
        string downloaded = await Download(info.Executable, staging);
        ValidateAppBinary(downloaded, info.Version);

        string old = target + ".old";
        if (File.Exists(old)) File.Delete(old);
        bool moved = false;
        try
        {
            if (File.Exists(target)) { File.Move(target, old); moved = true; }
            File.Copy(downloaded, target);
        }
        catch
        {
            if (moved && !File.Exists(target)) File.Move(old, target);
            throw;
        }
        DeleteStaging(staging);
        WriteEvent("INFO", "APP_UPDATE_INSTALLED", "OptiScaler Tools " + info.Version + " installed. The previous version is kept as " + Path.GetFileName(old) + " until the next start.", new { tag = info.Tag, target = target });
        return target;
    }

    // Runs at start: removes the previous executable left by an update and keeps the Windows "Installed apps" entry current.
    static void FinishAppUpdate()
    {
        try
        {
            string old = CurrentExecutable + ".old";
            for (int attempt = 0; attempt < 10 && File.Exists(old); attempt++)
            {
                try { File.Delete(old); }
                catch (IOException) { Thread.Sleep(300); }
                catch (UnauthorizedAccessException) { Thread.Sleep(300); }
            }
        }
        catch { }
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\OptiScalerTools", true))
            {
                string location = key == null ? null : key.GetValue("InstallLocation") as string;
                if (location != null && string.Equals(Path.GetFullPath(location).TrimEnd('\\'), Path.GetDirectoryName(CurrentExecutable).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    key.SetValue("DisplayVersion", Normalize(CurrentAppVersion).ToString());
            }
        }
        catch { }
    }
}
