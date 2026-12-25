using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Readable history of the OptiScaler nightlies. Each release only lists its own commits, so the releases seen by
// every online check are kept together; that is what answers "what changes if I update from version X".
internal static partial class Program
{
    const int ChangelogLimit = 60;

    internal sealed class NightlyRelease
    {
        public string tag { get; set; }
        public string published { get; set; }
        public string url { get; set; }
        public string body { get; set; }
    }

    internal sealed class NightlyChange
    {
        // "new", "fix", "improved" or "internal"
        internal string Kind, Title, Author, Url, Details;
    }

    static string ChangelogPath { get { return Path.Combine(DataRoot, "nightly-changelog.json"); } }

    static List<NightlyRelease> ReadChangelog()
    {
        try
        {
            if (!File.Exists(ChangelogPath)) return new List<NightlyRelease>();
            var saved = Json.Deserialize<List<NightlyRelease>>(File.ReadAllText(ChangelogPath));
            return saved == null ? new List<NightlyRelease>() : saved.Where(x => x != null && !string.IsNullOrWhiteSpace(x.tag)).ToList();
        }
        catch (IOException) { return new List<NightlyRelease>(); }
        catch (UnauthorizedAccessException) { return new List<NightlyRelease>(); }
        catch (ArgumentException) { return new List<NightlyRelease>(); }
        catch (InvalidOperationException) { return new List<NightlyRelease>(); }
    }

    // GitHub returns the newest releases only; older ones already seen stay in the history.
    static void CacheChangelog(IEnumerable<Release> releases)
    {
        var fresh = releases.Select(x => new NightlyRelease { tag = x.tag_name, published = x.published_at, url = x.html_url, body = x.body }).ToList();
        var merged = fresh.Concat(ReadChangelog().Where(x => !fresh.Any(y => y.tag == x.tag)))
            .OrderByDescending(x => x.published ?? "", StringComparer.Ordinal).Take(ChangelogLimit).ToList();
        Directory.CreateDirectory(DataRoot);
        string temp = ChangelogPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, Json.Serialize(merged));
            if (File.Exists(ChangelogPath)) File.Replace(temp, ChangelogPath, null); else File.Move(temp, ChangelogPath);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // Commit list written by the nightly workflow: "- [hash](url) Title (Author)" with an optional "> details" quote.
    // Anything else is shown as plain text, so an unexpected format is never hidden.
    static List<NightlyChange> ParseNightlyChanges(string body)
    {
        string text = Regex.Replace(NormalizeNotes(ExtractChanges(body)), @"<!--.*?-->", "", RegexOptions.Singleline);
        var changes = new List<NightlyChange>();
        // ExtractChanges answers an empty description with a sentence of its own, which is not a change.
        if (NormalizeNotes(body).Length == 0 || text.Trim() == "No changes were listed for this release.") return changes;
        var details = new Dictionary<NightlyChange, List<string>>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            if (line.StartsWith(">") && changes.Count > 0)
            {
                string note = CleanMarkdown(line.TrimStart('>', ' '));
                if (note.Length > 0 && !Regex.IsMatch(note, @"^(-{3,}|(co-authored-by|signed-off-by)\b.*|(close|closes|fixes|resolves) #\d+)$", RegexOptions.IgnoreCase))
                    details[changes[changes.Count - 1]].Add(note);
                continue;
            }
            var change = new NightlyChange();
            string title = Regex.Replace(line.TrimStart('>', ' '), @"^[-*]\s+", "");
            var commit = Regex.Match(title, @"^\[[0-9a-f]{6,40}\]\((?<url>https://[^)\s]+)\)\s*(?<rest>.+)$", RegexOptions.IgnoreCase);
            if (commit.Success)
            {
                change.Url = commit.Groups["url"].Value;
                title = commit.Groups["rest"].Value;
                var author = Regex.Match(title, @"\s*\((?<name>[^()]+)\)$");
                if (author.Success && !author.Groups["name"].Value.StartsWith("#"))
                {
                    change.Author = author.Groups["name"].Value;
                    title = title.Substring(0, author.Index);
                }
                title = Regex.Replace(title, @"(\s*\(#\d+\))+$", "");
            }
            title = CleanMarkdown(title);
            if (title.Length == 0) continue;
            change.Title = char.ToUpperInvariant(title[0]) + title.Substring(1);
            change.Kind = ChangeKind(title);
            changes.Add(change);
            details[change] = new List<string>();
        }
        foreach (var change in changes) if (details[change].Count > 0) change.Details = string.Join("\n", details[change]);
        return changes;
    }

    static string CleanMarkdown(string text)
    {
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");
        text = Regex.Replace(text, @"^[-*]\s+", "\u2022 ");
        return text.Replace("**", "").Replace("`", "").Trim();
    }

    // The upstream titles have no labels, so the first verb decides. Unknown wording counts as an improvement.
    static string ChangeKind(string title)
    {
        Func<string, bool> has = pattern => Regex.IsMatch(title, pattern, RegexOptions.IgnoreCase);
        if (has(@"^(clang|compiler|build|ci|merge|refactor|clean ?up|bump|format|readme|docs?)\b|\b(clang|compiler)\b|^fix(ed)? (the )?build\b")) return "internal";
        if (has(@"^(more )?(fix\w*|correct\w*|avoid\w*|prevent\w*|hack|revert\w*|workaround|guard)\b|\b(crash\w*|leak\w*|hangs?|overflow)\b")) return "fix";
        if (has(@"^(add\w*|allow\w*|implement\w*|introduc\w*|enabl\w*|new|support)\b")) return "new";
        return "improved";
    }

    static DateTime? NightlyDate(NightlyRelease release)
    {
        DateTime date;
        string stamp = NightlyStamp(release.tag);
        if (stamp != null && DateTime.TryParseExact(stamp.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return date;
        return DateTime.TryParse(release.published, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out date) ? date.ToLocalTime().Date : (DateTime?)null;
    }

    static string NightlyTitle(NightlyRelease release)
    {
        var date = NightlyDate(release);
        return date == null ? release.tag : date.Value.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
    }

    // Releases a game on the given nightly has not received yet. Null when the version is not a dated nightly.
    static List<NightlyRelease> ReleasesAfter(string installed, IEnumerable<NightlyRelease> releases)
    {
        return NightlyStamp(installed ?? "") == null ? null : releases.Where(x => NightlyStamp(x.tag) != null && IsNewerNightly(x.tag, installed)).ToList();
    }

    static string Plural(int count, string noun) { return count + " " + noun + (count == 1 ? "" : "s"); }
}
