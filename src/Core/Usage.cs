using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;

// Local usage and performance journal. It is written only on this PC (output/.logs/usage), never uploaded,
// and exists to plan optimisations from real daily use: how long startup and operations take, where the
// UI thread stalls, which pages and actions are used, network speed, warnings and storage growth.
// Schema v1, one JSON object per line: {v, ts, run, ver, up, kind, name, ms, data}.
internal static partial class Program
{
    const int UsageSchema = 1;
    const int UsageRetentionDays = 180;
    static bool UsageEnabled;
    static readonly string UsageRunId = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
    static readonly Stopwatch UsageClock = Stopwatch.StartNew();
    static readonly object UsageGate = new object();
    static readonly List<string> usagePending = new List<string>();
    static System.Threading.Timer usageFlushTimer;
    static int usageWriteFailures;
    static string UsageRoot { get { return Path.Combine(LogsRoot, "usage"); } }
    static string AppVersion { get { return typeof(Program).Assembly.GetName().Version.ToString(3); } }

    static void StartUsageLog(bool enabled)
    {
        UsageEnabled = enabled;
        if (!enabled) return;
        usageWriteFailures = 0;
        PruneUsageLogs(DateTime.Now);
        if (usageFlushTimer == null) usageFlushTimer = new System.Threading.Timer(_ => FlushUsage(), null, 5000, 5000);
    }

    static void StopUsageLog()
    {
        FlushUsage();
        if (usageFlushTimer != null) { usageFlushTimer.Dispose(); usageFlushTimer = null; }
        UsageEnabled = false;
    }

    // Never throws and never blocks on disk: lines are queued and written by the flush timer.
    static void Usage(string kind, string name, double? ms = null, object data = null)
    {
        if (!UsageEnabled) return;
        string line;
        try
        {
            line = Json.Serialize(new Dictionary<string, object> {
                {"v", UsageSchema}, {"ts", DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture)}, {"run", UsageRunId}, {"ver", AppVersion},
                {"up", Math.Round(UsageClock.Elapsed.TotalSeconds, 1)}, {"kind", kind}, {"name", name},
                {"ms", ms == null ? (object)null : Math.Round(ms.Value, 1)}, {"data", data}
            });
        }
        catch { return; }
        lock (UsageGate) { usagePending.Add(line); if (usagePending.Count >= 500) FlushUsageLocked(); }
    }

    sealed class UsageScope : IDisposable
    {
        readonly string kind, name; readonly Func<object> data; readonly Stopwatch watch = Stopwatch.StartNew(); bool done;
        internal UsageScope(string kind, string name, Func<object> data) { this.kind = kind; this.name = name; this.data = data; }
        public void Dispose() { if (done) return; done = true; object payload = null; try { if (data != null) payload = data(); } catch { } Usage(kind, name, watch.Elapsed.TotalMilliseconds, payload); }
    }
    static IDisposable UsageTimer(string kind, string name, Func<object> data = null) { return new UsageScope(kind, name, data); }

    static void FlushUsage() { lock (UsageGate) FlushUsageLocked(); }
    static void FlushUsageLocked()
    {
        if (usagePending.Count == 0) return;
        try
        {
            Directory.CreateDirectory(UsageRoot);
            File.AppendAllLines(Path.Combine(UsageRoot, "usage-" + DateTime.Now.ToString("yyyy-MM") + ".jsonl"), usagePending, new UTF8Encoding(false));
            usagePending.Clear();
        }
        catch
        {
            // A locked or read-only folder must not affect the app; give up after repeated failures.
            if (++usageWriteFailures >= 5) { usagePending.Clear(); UsageEnabled = false; }
        }
    }

    static int PruneUsageLogs(DateTime now)
    {
        int removed = 0;
        try
        {
            if (!Directory.Exists(UsageRoot)) return 0;
            foreach (string file in Directory.GetFiles(UsageRoot, "usage-*.jsonl"))
            {
                DateTime month;
                string stamp = Path.GetFileNameWithoutExtension(file).Substring(6);
                if (DateTime.TryParseExact(stamp, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out month) && month.AddMonths(1) < now.AddDays(-UsageRetentionDays))
                { File.Delete(file); removed++; }
            }
        }
        catch { }
        return removed;
    }

    // Context shared with exception and stall records; set by the window.
    static string UsagePage, UsageLastAction;
    static bool usageExitRecorded;

    static string Shorten(string text, int length) { if (text == null) return null; text = text.Replace("\r", " ").Replace("\n", " "); return text.Length <= length ? text : text.Substring(0, length) + "…"; }
    static string FirstFrame(Exception error)
    {
        if (error == null || error.StackTrace == null) return null;
        string frame = error.StackTrace.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0);
        return Shorten(frame, 200);
    }
    static double MillisecondsSinceProcessStart()
    {
        try { using (var process = Process.GetCurrentProcess()) return (DateTime.Now - process.StartTime).TotalMilliseconds; } catch { return 0; }
    }
    // Environment.OSVersion reports 6.2 to apps without a compatibility manifest; the registry has the real build.
    static string WindowsBuild()
    {
        try
        {
            using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                if (key != null) return Convert.ToString(key.GetValue("CurrentBuild")) + "." + Convert.ToString(key.GetValue("UBR"));
        }
        catch { }
        return Environment.OSVersion.Version.ToString();
    }
    static object MemoryInfo()
    {
        using (var process = Process.GetCurrentProcess())
            return new { workingSetMb = process.WorkingSet64 / 1048576, peakWorkingSetMb = process.PeakWorkingSet64 / 1048576, privateMb = process.PrivateMemorySize64 / 1048576, gcHeapMb = GC.GetTotalMemory(false) / 1048576, handles = process.HandleCount, threads = process.Threads.Count };
    }
    static void RecordUsageExit()
    {
        if (!UsageEnabled || usageExitRecorded) return;
        usageExitRecorded = true;
        try { Usage("app", "exit", UsageClock.Elapsed.TotalMilliseconds, MemoryInfo()); } catch { }
        StopUsageLog();
    }

    static StorageSummary MeasureStorageTracked(string protectedPath, string reason)
    {
        var watch = Stopwatch.StartNew();
        var stats = MeasureStorage(protectedPath);
        Usage("perf", "measure-storage", watch.Elapsed.TotalMilliseconds, new { reason = reason });
        Usage("storage", "snapshot", null, new { reason = reason, total = stats.TotalBytes, cache = stats.CacheBytes, old = stats.OldFilesBytes, pathTracing = stats.PathTracingBytes, orphan = stats.OrphanBytes, dedup = stats.DeduplicableBytes, reclaimable = stats.ReclaimableBytes });
        return stats;
    }

    // One storage snapshot per day, measured off the UI thread, so growth is visible even without opening Settings.
    static void DailyStorageSnapshot()
    {
        if (!UsageEnabled) return;
        string marker = Path.Combine(UsageRoot, ".storage-day");
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        try { if (File.Exists(marker) && File.ReadAllText(marker).Trim() == today) return; } catch { }
        try
        {
            MeasureStorageTracked(null, "daily");
            Directory.CreateDirectory(UsageRoot);
            File.WriteAllText(marker, today);
        }
        catch (Exception error) { Usage("event", "USAGE_STORAGE_SKIPPED", null, new { level = "WARN", message = Shorten(DescribeException(error), 240) }); }
    }

    // Records how long each request takes until its headers arrive. Only host and first path segment are kept:
    // no query strings, tokens or headers. Ranged segments of one download are covered by the "download" record.
    sealed class UsageHttpHandler : System.Net.Http.DelegatingHandler
    {
        protected override async System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, System.Threading.CancellationToken token)
        {
            if (!UsageEnabled || request.Headers.Range != null || request.RequestUri == null) return await base.SendAsync(request, token);
            string[] segments = request.RequestUri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string name = request.Method + " " + request.RequestUri.Host + (segments.Length > 0 ? "/" + segments[0] : "");
            var watch = Stopwatch.StartNew();
            try
            {
                var response = await base.SendAsync(request, token);
                long? length = response.Content == null ? null : response.Content.Headers.ContentLength;
                Usage("net", name, watch.Elapsed.TotalMilliseconds, new { success = response.IsSuccessStatusCode, status = (int)response.StatusCode, bytes = length ?? 0, headersOnly = true });
                return response;
            }
            catch (Exception error) { Usage("net", name, watch.Elapsed.TotalMilliseconds, new { success = false, error = error.GetType().Name, headersOnly = true }); throw; }
        }
    }

    // ---- Report -------------------------------------------------------------------------------------

    sealed class UsageEvent
    {
        internal DateTimeOffset Time; internal string Run, Version, Kind, Name; internal double? Ms; internal Dictionary<string, object> Data;
        internal string Text(string key) { object value; return Data != null && Data.TryGetValue(key, out value) && value != null ? Convert.ToString(value, CultureInfo.InvariantCulture) : null; }
        internal double? Number(string key) { double result; string text = Text(key); return text != null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ? result : (double?)null; }
        internal bool Flag(string key) { return string.Equals(Text(key), "true", StringComparison.OrdinalIgnoreCase); }
    }

    static List<UsageEvent> ReadUsageEvents(DateTimeOffset since, out int malformed)
    {
        var events = new List<UsageEvent>(); malformed = 0;
        if (!Directory.Exists(UsageRoot)) return events;
        foreach (string file in Directory.GetFiles(UsageRoot, "usage-*.jsonl").OrderBy(x => x, StringComparer.Ordinal))
            foreach (string line in File.ReadLines(file))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var row = Json.Deserialize<Dictionary<string, object>>(line);
                    var item = new UsageEvent {
                        Time = DateTimeOffset.Parse(Convert.ToString(row["ts"], CultureInfo.InvariantCulture), CultureInfo.InvariantCulture),
                        Run = Convert.ToString(row["run"]), Version = row.ContainsKey("ver") ? Convert.ToString(row["ver"]) : "?",
                        Kind = Convert.ToString(row["kind"]), Name = Convert.ToString(row["name"]),
                        Ms = row.ContainsKey("ms") && row["ms"] != null ? Convert.ToDouble(row["ms"], CultureInfo.InvariantCulture) : (double?)null,
                        Data = row.ContainsKey("data") ? row["data"] as Dictionary<string, object> : null
                    };
                    if (item.Time >= since) events.Add(item);
                }
                catch { malformed++; }
            }
        return events;
    }

    static double Percentile(IEnumerable<double> values, double p)
    {
        var sorted = values.OrderBy(x => x).ToArray();
        if (sorted.Length == 0) return 0;
        double rank = p * (sorted.Length - 1); int low = (int)Math.Floor(rank), high = (int)Math.Ceiling(rank);
        return sorted[low] + (sorted[high] - sorted[low]) * (rank - low);
    }

    // A stall long after the last click (window restored, PC woken) is not caused by that click.
    static string StallContext(UsageEvent stall)
    {
        string action = stall.Text("lastAction"); double? since = stall.Number("sinceAction");
        string cause = action == null ? "startup or no action yet" : since != null && since.Value > 30 ? "idle (last action over 30 s earlier)" : action;
        return (stall.Text("page") ?? "?") + " · " + cause;
    }
    static string Ms(double value) { return value >= 10000 ? (value / 1000).ToString("F1", CultureInfo.InvariantCulture) + " s" : Math.Round(value).ToString(CultureInfo.InvariantCulture) + " ms"; }
    static string Cell(string text) { return (text ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " "); }

    static string BuildUsageReport(int days, DateTimeOffset? now = null)
    {
        var end = now ?? DateTimeOffset.Now; int malformed;
        var events = ReadUsageEvents(end.AddDays(-days), out malformed);
        var text = new StringBuilder();
        Action<string> line = s => text.AppendLine(s);
        line("# OptiScaler Tools usage report");
        line("");
        line("Generated " + end.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " for the last " + days + " days. Source: `output/.logs/usage/usage-*.jsonl` (local only, schema v" + UsageSchema + ").");
        if (malformed > 0) line("Skipped " + malformed + " unreadable lines.");
        line("");
        if (events.Count == 0) { line("No usage was recorded in this period."); return text.ToString(); }

        var runs = events.GroupBy(x => x.Run).ToList();
        var starts = events.Where(x => x.Kind == "app" && x.Name == "ready" && x.Ms != null).ToList();
        var exits = events.Where(x => x.Kind == "app" && x.Name == "exit").ToList();
        var hints = new List<string>();

        line("## Overview");
        line("");
        line("| Metric | Value |"); line("|---|---|");
        line("| App runs | " + runs.Count + " |");
        line("| Days with use | " + events.Select(x => x.Time.LocalDateTime.Date).Distinct().Count() + " |");
        line("| Versions | " + string.Join(", ", events.Select(x => x.Version).Distinct()) + " |");
        if (exits.Count > 0) line("| Median session | " + Ms(Percentile(exits.Where(x => x.Ms != null).Select(x => x.Ms.Value), 0.5)) + " |");
        line("| Runs without a clean exit | " + runs.Count(r => r.Key != UsageRunId && !r.Any(x => x.Kind == "app" && x.Name == "exit")) + " |");
        line("");

        if (starts.Count > 0)
        {
            line("## Startup");
            line("");
            line("Time from process start to the first rendered window, and its phases.");
            line("");
            line("| Phase | Runs | Median | p95 | Max |"); line("|---|---|---|---|---|");
            foreach (var group in events.Where(x => x.Kind == "startup" && x.Ms != null).GroupBy(x => x.Name).Concat(new[] { starts.GroupBy(x => "ready (total)").First() }))
            {
                var values = group.Select(x => x.Ms.Value).ToList();
                line("| " + group.Key + " | " + values.Count + " | " + Ms(Percentile(values, 0.5)) + " | " + Ms(Percentile(values, 0.95)) + " | " + Ms(values.Max()) + " |");
            }
            line("");
            double p95 = Percentile(starts.Select(x => x.Ms.Value), 0.95);
            if (p95 > 3000) hints.Add("Startup p95 is " + Ms(p95) + ". Look at the slowest startup phase above.");
        }

        var ops = events.Where(x => x.Kind == "op").ToList();
        if (ops.Count > 0)
        {
            line("## Operations");
            line("");
            line("| Operation | Count | Failed | Warnings | Median | p95 | Max | Failure codes |"); line("|---|---|---|---|---|---|---|---|");
            foreach (var group in ops.GroupBy(x => x.Name).OrderByDescending(g => g.Count()))
            {
                var values = group.Where(x => x.Ms != null).Select(x => x.Ms.Value).ToList();
                int failed = group.Count(x => !x.Flag("success")), warned = group.Count(x => x.Flag("warning"));
                string codes = string.Join(", ", group.Where(x => !x.Flag("success")).GroupBy(x => x.Text("code") ?? "?").OrderByDescending(g => g.Count()).Select(g => g.Key + " ×" + g.Count()));
                line("| " + Cell(group.Key) + " | " + group.Count() + " | " + failed + " | " + warned + " | " + Ms(Percentile(values, 0.5)) + " | " + Ms(Percentile(values, 0.95)) + " | " + Ms(values.DefaultIfEmpty(0).Max()) + " | " + Cell(codes) + " |");
                if (group.Count() >= 3 && failed * 5 > group.Count()) hints.Add("`" + group.Key + "` fails in " + (100 * failed / group.Count()) + "% of runs (" + codes + ").");
            }
            line("");
        }

        var stalls = events.Where(x => x.Kind == "ui" && x.Name == "stall" && x.Ms != null).ToList();
        line("## Responsiveness");
        line("");
        if (stalls.Count == 0) line("No UI-thread stalls of 250 ms or more were recorded.");
        else
        {
            line(stalls.Count + " stalls of the UI thread (≥ 250 ms), median " + Ms(Percentile(stalls.Select(x => x.Ms.Value), 0.5)) + ", worst " + Ms(stalls.Max(x => x.Ms.Value)) + ".");
            line("");
            line("| Context (page · last action) | Stalls | Total | Worst |"); line("|---|---|---|---|");
            foreach (var group in stalls.GroupBy(x => StallContext(x)).OrderByDescending(g => g.Sum(x => x.Ms.Value)).Take(12))
                line("| " + Cell(group.Key) + " | " + group.Count() + " | " + Ms(group.Sum(x => x.Ms.Value)) + " | " + Ms(group.Max(x => x.Ms.Value)) + " |");
            var worst = stalls.GroupBy(x => StallContext(x)).OrderByDescending(g => g.Sum(x => x.Ms.Value)).First();
            if (worst.Count() >= 3 || worst.Max(x => x.Ms.Value) >= 1000) hints.Add("The UI thread stalls most in " + worst.Key + " (" + worst.Count() + "×, worst " + Ms(worst.Max(x => x.Ms.Value)) + "). Move that work off the UI thread.");
        }
        line("");

        var perf = events.Where(x => x.Kind == "perf" && x.Ms != null).ToList();
        if (perf.Count > 0)
        {
            line("## UI work timings");
            line("");
            line("| Work | Count | Median | p95 | Max | Median size (items or px) |"); line("|---|---|---|---|---|---|");
            foreach (var group in perf.GroupBy(x => x.Name).OrderByDescending(g => g.Sum(x => x.Ms.Value)))
            {
                var values = group.Select(x => x.Ms.Value).ToList(); var items = group.Select(x => x.Number("items")).Where(x => x != null).Select(x => x.Value).ToList();
                line("| " + Cell(group.Key) + " | " + values.Count + " | " + Ms(Percentile(values, 0.5)) + " | " + Ms(Percentile(values, 0.95)) + " | " + Ms(values.Max()) + " | " + (items.Count == 0 ? "" : Percentile(items, 0.5).ToString("0", CultureInfo.InvariantCulture)) + " |");
                double p95 = Percentile(values, 0.95);
                if (p95 >= 100) hints.Add("`" + group.Key + "` takes " + Ms(p95) + " at p95.");
            }
            line("");
        }

        var net = events.Where(x => x.Kind == "net").ToList();
        if (net.Count > 0)
        {
            line("## Network");
            line("");
            line("Requests show time until the response headers arrive; `download` rows cover whole files."); line(""); line("| Request | Count | Failed | Median | p95 | Downloaded | Median speed |"); line("|---|---|---|---|---|---|---|");
            foreach (var group in net.GroupBy(x => x.Name).OrderByDescending(g => g.Count()))
            {
                var values = group.Where(x => x.Ms != null).Select(x => x.Ms.Value).ToList();
                double bytes = group.Where(x => !x.Flag("headersOnly")).Select(x => x.Number("bytes") ?? 0).Sum();
                var speeds = group.Where(x => (x.Number("bytes") ?? 0) > 0 && (x.Ms ?? 0) > 0 && !x.Flag("cached") && !x.Flag("headersOnly")).Select(x => x.Number("bytes").Value / 1048576.0 / (x.Ms.Value / 1000)).ToList();
                int failed = group.Count(x => x.Data != null && x.Data.ContainsKey("success") && !x.Flag("success"));
                line("| " + Cell(group.Key) + " | " + group.Count() + " | " + failed + " | " + Ms(Percentile(values, 0.5)) + " | " + Ms(Percentile(values, 0.95)) + " | " + FormatBytes((long)bytes) + " | " + (speeds.Count == 0 ? "" : Percentile(speeds, 0.5).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s") + " |");
            }
            line("");
        }

        var pages = events.Where(x => x.Kind == "ui" && x.Name == "page" && x.Ms != null).ToList();
        var clicks = events.Where(x => x.Kind == "ui" && x.Name == "click").ToList();
        if (pages.Count > 0 || clicks.Count > 0)
        {
            line("## How the app is used");
            line("");
            if (pages.Count > 0)
            {
                line("| Page | Visits | Time spent |"); line("|---|---|---|");
                foreach (var group in pages.GroupBy(x => x.Text("from") ?? "?").OrderByDescending(g => g.Sum(x => x.Ms.Value)))
                    line("| " + Cell(group.Key) + " | " + group.Count() + " | " + Ms(group.Sum(x => x.Ms.Value)) + " |");
                line("");
            }
            if (clicks.Count > 0)
            {
                line("Most used controls:");
                line("");
                line("| Control | Where | Uses |"); line("|---|---|---|");
                foreach (var group in clicks.GroupBy(x => (x.Text("label") ?? "?") + "\u0001" + (x.Text("page") ?? "?")).OrderByDescending(g => g.Count()).Take(20))
                { var parts = group.Key.Split('\u0001'); line("| " + Cell(parts[0]) + " | " + Cell(parts[1]) + " | " + group.Count() + " |"); }
                line("");
            }
        }

        var warnings = events.Where(x => x.Kind == "event").ToList();
        var errors = events.Where(x => x.Kind == "error").ToList();
        if (warnings.Count > 0 || errors.Count > 0)
        {
            line("## Warnings and errors");
            line("");
            if (warnings.Count > 0)
            {
                line("| Level | Code | Count | Last message |"); line("|---|---|---|---|");
                foreach (var group in warnings.GroupBy(x => (x.Text("level") ?? "?") + "\u0001" + x.Name).OrderByDescending(g => g.Count()).Take(25))
                { var parts = group.Key.Split('\u0001'); line("| " + parts[0] + " | " + Cell(parts[1]) + " | " + group.Count() + " | " + Cell(group.Last().Text("message")) + " |"); }
                line("");
            }
            if (errors.Count > 0)
            {
                line("Unexpected exceptions (the app stayed open):");
                line("");
                foreach (var error in errors.OrderByDescending(x => x.Time).Take(10))
                    line("- " + error.Time.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " `" + error.Name + "` " + Cell(error.Text("type")) + ": " + Cell(error.Text("message")) + " (page " + (error.Text("page") ?? "?") + ", last action " + (error.Text("lastAction") ?? "none") + ")");
                line("");
                hints.Add(errors.Count + " unexpected exceptions were caught. Each one is a missing local error handler.");
            }
        }

        var memory = exits.Where(x => x.Number("peakWorkingSetMb") != null).Select(x => x.Number("peakWorkingSetMb").Value).ToList();
        if (memory.Count > 0)
        {
            line("## Memory");
            line("");
            line("Peak working set per run: median " + Percentile(memory, 0.5).ToString("0", CultureInfo.InvariantCulture) + " MB, max " + memory.Max().ToString("0", CultureInfo.InvariantCulture) + " MB.");
            line("");
            if (memory.Max() > 600) hints.Add("A run peaked at " + memory.Max().ToString("0", CultureInfo.InvariantCulture) + " MB of memory. Check artwork decoding and log retention.");
        }

        var storage = events.Where(x => x.Kind == "storage").OrderBy(x => x.Time).ToList();
        if (storage.Count > 0)
        {
            line("## Storage");
            line("");
            line("| Date | Total | Cache | Old files | Unused Path Tracing | Reclaimable |"); line("|---|---|---|---|---|---|");
            foreach (var snapshot in storage.GroupBy(x => x.Time.LocalDateTime.Date).Select(g => g.Last()).Reverse().Take(10))
                line("| " + snapshot.Time.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " | " + FormatBytes((long)(snapshot.Number("total") ?? 0)) + " | " + FormatBytes((long)(snapshot.Number("cache") ?? 0)) + " | " + FormatBytes((long)(snapshot.Number("old") ?? 0)) + " | " + FormatBytes((long)(snapshot.Number("pathTracing") ?? 0)) + " | " + FormatBytes((long)(snapshot.Number("reclaimable") ?? 0)) + " |");
            line("");
            double reclaimable = storage.Last().Number("reclaimable") ?? 0;
            if (reclaimable > 1073741824) hints.Add(FormatBytes((long)reclaimable) + " can be reclaimed with Settings → Optimize storage.");
        }

        var library = events.Where(x => x.Kind == "library").OrderBy(x => x.Time).LastOrDefault();
        if (library != null)
        {
            line("## Library (latest snapshot)");
            line("");
            line("| Games | Update available | Needs attention | Missing | Path Tracing | With artwork | Load methods |"); line("|---|---|---|---|---|---|---|");
            line("| " + library.Text("games") + " | " + library.Text("updates") + " | " + library.Text("attention") + " | " + library.Text("missing") + " | " + library.Text("pathTracing") + " | " + library.Text("artwork") + " | " + Cell(library.Text("proxies")) + " |");
            line("");
        }

        line("## Optimisation hints");
        line("");
        if (hints.Count == 0) line("Nothing stands out in this period.");
        foreach (string hint in hints) line("- " + hint);
        return text.ToString();
    }

    static string WriteUsageReport(int days)
    {
        FlushUsage();
        Directory.CreateDirectory(UsageRoot);
        string path = Path.Combine(UsageRoot, "usage-report.md");
        File.WriteAllText(path, BuildUsageReport(days), new UTF8Encoding(false));
        return path;
    }
}
