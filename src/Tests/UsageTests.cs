using System;
using System.IO;
using System.Linq;
using System.Globalization;

internal static partial class Program
{
    static void UsageLogTests(string ws)
    {
        string savedRoot = Root; bool savedEnabled = UsageEnabled;
        try
        {
            Root = ws; Directory.CreateDirectory(ws);
            string journal = Path.Combine(UsageRoot, "usage-" + DateTime.Now.ToString("yyyy-MM") + ".jsonl");

            UsageEnabled = false;
            Usage("op", "ignored", 5);
            FlushUsage();
            Check(!File.Exists(journal), "Usage journal writes nothing while disabled");

            UsageEnabled = true;
            Usage("startup", "library-scan", 120);
            Usage("app", "ready", 2400, new { theme = "dark" });
            for (int i = 0; i < 4; i++) Usage("op", "game-update", 30000 + i * 1000, new { success = i != 0, warning = i == 1, code = i == 0 ? "E_NETWORK" : "OK" });
            Usage("op", "game-update", 5000, new { success = false, warning = false, code = "E_NETWORK" });
            Usage("ui", "stall", 1800, new { page = "Installed games", lastAction = "Settings" });
            Usage("ui", "stall", 400, new { page = "Installed games", lastAction = "Settings" });
            Usage("ui", "click", 35, new { label = "Settings", page = "Installed games", control = "Button" });
            Usage("ui", "page", 60000, new { from = "Installed games", to = "Configuration" });
            Usage("perf", "measure-storage", 900, new { reason = "settings" });
            Usage("net", "download", 4000, new { success = true, bytes = 41943040L, asset = "fixture.7z" });
            Usage("net", "GET api.github.com/repos", 300, new { success = true, status = 200, bytes = 1000, headersOnly = true });
            Usage("event", "ARTWORK_UNAVAILABLE", null, new { level = "WARN", message = "Fixture | warning" });
            Usage("error", "E_UI_UNHANDLED", null, new { type = "System.InvalidOperationException", message = "Fixture failure", page = "Configuration", lastAction = "Save" });
            Usage("storage", "snapshot", null, new { total = 3221225472L, cache = 1048576L, old = 0L, pathTracing = 2147483648L, reclaimable = 2148532224L });
            Usage("library", "snapshot", 12, new { games = 10, updates = 2, attention = 1, missing = 0, pathTracing = 0, artwork = 9, proxies = "dxgi ×8, winmm ×2" });
            Usage("app", "exit", 3600000, new { peakWorkingSetMb = 350 });
            FlushUsage();
            File.AppendAllText(journal, "not json\n");

            string report = BuildUsageReport(30);
            Check(File.Exists(journal) && File.ReadAllLines(journal).Count(x => x.StartsWith("{")) == 19, "Usage journal appends one JSON line per event");
            Check(report.Contains("| App runs | 1 |") && report.Contains("Skipped 1 unreadable lines"), "Usage report counts runs and skips malformed lines");
            Check(report.Contains("| game-update | 5 | 2 | 1 |") && report.Contains("E_NETWORK ×2"), "Usage report summarises operation counts, failures, warnings and codes");
            Check(report.Contains("Installed games · Settings | 2 |") && report.Contains("The UI thread stalls most in Installed games · Settings"), "Usage report groups UI stalls by page and last action and turns them into a hint");
            Check(report.Contains("`game-update` fails in 40%"), "Usage report flags operations that fail often");
            Check(report.Contains("| download | 1 | 0 |") && report.Contains("10.0 MB/s") && report.Contains("| GET api.github.com/repos | 1 | 0 |"), "Usage report shows download speed and request latency");
            Check(report.Contains("Fixture / warning") && report.Contains("Fixture failure"), "Usage report lists warnings and unexpected exceptions with table-safe text");
            Check(report.Contains("can be reclaimed with Settings") && report.Contains("dxgi ×8, winmm ×2"), "Usage report shows storage growth and the library snapshot");
            Check(BuildUsageReport(30, DateTimeOffset.Now.AddDays(60)).Contains("No usage was recorded in this period."), "Usage report honours the reporting window");

            string old = Path.Combine(UsageRoot, "usage-" + DateTime.Now.AddMonths(-9).ToString("yyyy-MM") + ".jsonl");
            File.WriteAllText(old, "");
            Check(PruneUsageLogs(DateTime.Now) == 1 && !File.Exists(old) && File.Exists(journal), "Usage journal keeps about 180 days and removes older months");

            string written = WriteUsageReport(30);
            Check(File.Exists(written) && Path.GetFileName(written) == "usage-report.md", "Usage report is saved beside the journal");

            UsageEnabled = true;
            Check(new AppSettings().Bool("app.usage_log"), "Usage diagnostics are on by default and configurable");
        }
        finally { UsageEnabled = savedEnabled; Root = savedRoot; }
    }
}
