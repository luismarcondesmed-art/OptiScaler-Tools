using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static partial class Program
{
    sealed class PreparedPackage
    {
        public string optiscaler { get; set; }
        public string versionSha256 { get; set; }
        public string linkedUtc { get; set; }
        public string[] pathTracingExecutables { get; set; }
        internal string Folder;
        internal bool IsPathTracing { get { return pathTracingExecutables != null; } }

        internal bool Supports(string executable)
        {
            return !IsPathTracing || pathTracingExecutables.Contains(Path.GetFileName(executable), StringComparer.OrdinalIgnoreCase);
        }
    }

    static PreparedPackage ReadPreparedPackage(string folder)
    {
        try
        {
            var package = Json.Deserialize<PreparedPackage>(File.ReadAllText(Path.Combine(folder, "instalacao.json")));
            if (package == null || string.IsNullOrWhiteSpace(package.optiscaler)) return null;
            package.Folder = folder;
            return package;
        }
        catch { return null; }
    }

    static bool IsInstallablePackage(string folder)
    {
        return File.Exists(Path.Combine(folder, "OptiScaler.dll")) && File.Exists(Path.Combine(folder, "OptiScaler.ini"));
    }

    static string[] PathTracingRoots()
    {
        return new[] { Path.Combine(Root, "cp2077_rrfork", "output"), Path.Combine(BuildsRoot, "path-tracing") };
    }

    static IEnumerable<PreparedPackage> PathTracingPackages(string executable)
    {
        return PathTracingRoots().Where(Directory.Exists).SelectMany(Directory.GetDirectories)
            .Where(IsInstallablePackage).Select(ReadPreparedPackage)
            .Where(x => x != null && x.IsPathTracing && x.Supports(executable))
            .OrderByDescending(x => x.linkedUtc, StringComparer.Ordinal).ThenByDescending(x => x.optiscaler, StringComparer.Ordinal);
    }

    const string LegacyCyberpunkPackage = "nightly-20261105-cp2077-rr";

    static bool UsesPathTracingPackage(GameManifest manifest)
    {
        if (manifest == null) return false;
        if (manifest.pathTracing) return true;
        // Earlier Cyberpunk builds were registered before manifests recorded a package channel.
        return string.Equals(manifest.optiscaler, LegacyCyberpunkPackage, StringComparison.OrdinalIgnoreCase)
            || System.Text.RegularExpressions.Regex.IsMatch(manifest.optiscaler ?? "", @"^nightly-20261105-\d{6}-cp2077-", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    static PreparedPackage InstalledPathTracingPackage(GameManifest manifest)
    {
        if (!UsesPathTracingPackage(manifest)) return null;
        var packages = PathTracingPackages(manifest.executable);
        if (!manifest.pathTracing && string.Equals(manifest.optiscaler, LegacyCyberpunkPackage, StringComparison.OrdinalIgnoreCase))
            return packages.FirstOrDefault();
        return packages.FirstOrDefault(x => string.Equals(x.optiscaler, manifest.optiscaler, StringComparison.OrdinalIgnoreCase));
    }

    static string GameUpdatePackage(GameManifest manifest, string requested)
    {
        if (requested != null) return requested.Length == 0 ? LatestBuild() : requested;
        if (!UsesPathTracingPackage(manifest)) return LatestBuild();
        var package = NewerPathTracingPackage(manifest) ?? InstalledPathTracingPackage(manifest);
        if (package == null)
            throw new AppError("E_PACKAGE", 30, "No Path Tracing package for this game is available. Choose the latest official nightly in Update OptiScaler, or add a package.");
        return package.Folder;
    }

    // Updating a Path Tracing game moves to its newest build, never to an official nightly, which has no Ray Regeneration.
    static PreparedPackage NewerPathTracingPackage(GameManifest manifest)
    {
        if (!UsesPathTracingPackage(manifest)) return null;
        var newest = PathTracingPackages(manifest.executable).FirstOrDefault();
        var installed = InstalledPathTracingPackage(manifest);
        if (newest == null || installed == null) return newest;
        return string.CompareOrdinal(newest.linkedUtc ?? "", installed.linkedUtc ?? "") > 0 ? newest : null;
    }

    // The version an update would install, or null when the game is current.
    static string GameUpdateTarget(InstalledGame game)
    {
        if (game == null || !File.Exists(game.Executable)) return null;
        var manifest = ReadGameManifest(game.Folder);
        if (manifest == null) return null;
        if (UsesPathTracingPackage(manifest))
        {
            var newer = NewerPathTracingPackage(manifest);
            return newer == null ? null : newer.optiscaler;
        }
        string latest = LatestKnownNightly();
        return IsNewerNightly(latest, manifest.optiscaler ?? game.OptiScaler) ? latest : null;
    }

    // Prepared official nightlies, newest first, so a game can also return to an earlier version.
    static IEnumerable<PreparedPackage> OfficialPackages()
    {
        if (!Directory.Exists(BuildsRoot)) return new PreparedPackage[0];
        return Directory.GetDirectories(BuildsRoot).Where(IsInstallablePackage).Select(ReadPreparedPackage)
            .Where(x => x != null && !x.IsPathTracing)
            .OrderByDescending(x => NightlyStamp(x.optiscaler) ?? "", StringComparer.Ordinal);
    }
}
