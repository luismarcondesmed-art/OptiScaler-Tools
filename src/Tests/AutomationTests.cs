using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

internal static partial class Program
{
    static void AutomationTests(string dir)
    {
        string previous = Root;
        try
        {
            Root = dir;
            Organize();

            Check(IsNewerNightly("nightly-20261105-120000", "nightly-20261101-090000")
                && !IsNewerNightly("nightly-20261101-090000", "nightly-20261105-120000")
                && !IsNewerNightly("nightly-20261105-120000", "nightly-20261105-120000")
                && IsNewerNightly("nightly-20261105", "custom-build")
                && !IsNewerNightly(null, "nightly-20261105")
                && !IsNewerNightly("nightly-20261105", null),
                "Nightly comparison flags only newer or different official builds");

            CacheReleaseNotes(new Release { tag_name = "nightly-20261201-080000", body = "Fixture", html_url = "https://github.com/optiscaler/OptiScaler-nightly/releases/tag/nightly-20261201-080000" });
            Check(LatestKnownNightly() == "nightly-20261201-080000", "The latest known nightly is read from the release-notes cache for offline use");

            string folder = Path.Combine(dir, "update-badge");
            Directory.CreateDirectory(folder);
            string executable = Path.Combine(folder, "Badge.exe");
            File.WriteAllBytes(executable, PeFixture());
            File.WriteAllText(Path.Combine(folder, "OptiScaler.ini"), "[FrameGen]\nEnabled=auto\n");
            var manifest = new GameManifest { executable = executable, optiscaler = "nightly-20261101-090000", proxy = "dxgi", files = new System.Collections.Generic.Dictionary<string, string>() };
            File.WriteAllText(Path.Combine(folder, "OptiScaler-Tools.install.json"), Json.Serialize(manifest));
            var game = new InstalledGame { Executable = executable, OptiScaler = manifest.optiscaler, LastResult = "Installed" };
            Check(game.Status == "Update available" && game.UpdateAvailable, "A managed game with an older nightly reports Update available");
            game.LastResult = "Failed";
            Check(game.Status == "Failed" && !game.UpdateAvailable, "A failed result stays visible instead of the update badge");
            manifest.pathTracing = true;
            File.WriteAllText(Path.Combine(folder, "OptiScaler-Tools.install.json"), Json.Serialize(manifest));
            game.LastResult = "Installed";
            Check(!game.UpdateAvailable, "Path Tracing installations are not flagged for official nightly updates");
            Check(!Json.Serialize(new GameLibrary { games = { game } }).Contains("UpdateAvailable"), "The computed update flag is not written to the game library");

            string badgeIni = Path.Combine(folder, "OptiScaler.ini");
            Check(GameIssueKind(game) == null && game.PrimaryAction == "configure" && game.PrimaryLabel == "Configure", "A healthy game has no issue and offers Configure as its next step");
            File.Delete(badgeIni);
            Check(GameIssueKind(game) == "missing-ini" && game.Status == "Configuration missing" && game.PrimaryAction == "repair", "A missing INI is reported and offers Repair");
            File.WriteAllText(badgeIni, "[FrameGen]\nEnabled=auto\n");
            game.ErrorCode = "W_UNINSTALL_MODIFIED";
            Check(GameIssueKind(game) == "uninstall-modified" && game.PrimaryAction == "repair", "Files kept during removal are reported with their fix");
            game.ErrorCode = null;
            string manifestPath = Path.Combine(folder, "OptiScaler-Tools.install.json");
            File.Move(manifestPath, manifestPath + ".moved");
            Check(GameIssueKind(game) == "missing-manifest" && game.PrimaryAction == "repair", "A missing installation record offers Repair");
            File.Move(manifestPath + ".moved", manifestPath);
            game.Executable = Path.Combine(folder, "Moved.exe");
            Check(GameIssueKind(game) == "missing-exe" && game.PrimaryAction == "locate" && game.PrimaryLabel == "Locate", "A moved executable offers Locate first");
            game.Executable = executable;
            string serialized = Json.Serialize(new GameLibrary { games = { game } });
            Check(!serialized.Contains("PrimaryAction") && !serialized.Contains("NeedsAttention"), "Computed card actions are not written to the game library");

            string toml = Path.Combine(dir, "check-updates.toml");
            File.WriteAllText(toml, "[app]\ncheck_updates = false\n");
            Check(!AppSettings.Load(toml).Bool("app.check_updates") && new AppSettings().Bool("app.check_updates"), "check_updates is configurable in TOML and enabled by default");
            File.WriteAllText(toml, "[app]\ncheck_updates = \"sometimes\"\n");
            bool rejected = false;
            try { AppSettings.Load(toml); } catch (AppError e) { rejected = e.Code == "E_CONFIG"; }
            Check(rejected, "check_updates rejects values other than true or false");

            string self = Path.GetDirectoryName(Path.GetFullPath(typeof(Program).Assembly.Location));
            string empty = Path.Combine(dir, "no-process");
            Directory.CreateDirectory(empty);
            Check(RunningProcessIn(self, true) != null && RunningProcessIn(empty) == null, "Process detection finds programs running from a folder and ignores folders without them");

            string running = Path.Combine(dir, "running-game");
            Directory.CreateDirectory(running);
            string runningExe = Path.Combine(running, "Running.exe");
            File.WriteAllBytes(runningExe, PeFixture());
            string ping = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "PING.EXE");
            if (File.Exists(ping))
            {
                string stand = Path.Combine(running, "GameProcess.exe");
                File.Copy(ping, stand);
                using (var process = Process.Start(new ProcessStartInfo(stand, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    try
                    {
                        bool blocked = false;
                        try { EnsureGameClosed(runningExe); } catch (AppError e) { blocked = e.Code == "E_GAME_RUNNING" && e.Message.Contains("GameProcess.exe"); }
                        Check(blocked, "File operations stop with E_GAME_RUNNING while a program runs from the game folder");

                        string package = Path.Combine(BuildsRoot, "test-automation");
                        Directory.CreateDirectory(package);
                        File.WriteAllBytes(Path.Combine(package, "OptiScaler.dll"), PeFixture());
                        File.WriteAllText(Path.Combine(package, "OptiScaler.ini"), "[FrameGen]\nEnabled=auto\n");
                        File.WriteAllText(Path.Combine(package, "instalacao.json"), "{\"optiscaler\":\"automation\"}");
                        blocked = false;
                        try { InstallGame(runningExe, package, "dxgi", "off").GetAwaiter().GetResult(); } catch (AppError e) { blocked = e.Code == "E_GAME_RUNNING"; }
                        Check(blocked && !File.Exists(Path.Combine(running, "dxgi.dll")) && ReadGameManifest(running) == null, "Installation into a running game is refused before any file is copied");
                    }
                    finally
                    {
                        try { if (!process.HasExited) { process.Kill(); } process.WaitForExit(5000); } catch (InvalidOperationException) { }
                    }
                }

                EnsureGameClosed(runningExe);
                Check(true, "File operations continue once the game process has exited");
            }
        }
        finally
        {
            Root = previous;
        }
    }
}
