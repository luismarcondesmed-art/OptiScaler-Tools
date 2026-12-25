using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
internal static partial class Program {
    static string NotesCachePath {get{return Path.Combine(DataRoot,"latest-release-notes.md");}}
    static string NormalizeNotes(string text){return (text??"").Replace("\uFEFF","").Replace("\r\n","\n").Replace("\r","\n").Trim();}
    static string ExtractChanges(string body) {
        string normalized=NormalizeNotes(body);
        if(normalized.Length==0)return "No release description was provided by GitHub.";
        var heading=Regex.Match(normalized,@"(?im)^\s*(#{1,6})\s*Changes (?:in the Last \d+ Hours|Since the Last Nightly)[^\n]*(?:\n|$)");
        // Some releases use 48 hours or a plain 'No changes' message. Keep upstream text.
        if(!heading.Success)return normalized;
        string remainder=normalized.Substring(heading.Index+heading.Length);
        var next=Regex.Match(remainder,@"(?m)^#{1,"+heading.Groups[1].Length+@"}\s+");
        string changes=(next.Success?remainder.Substring(0,next.Index):remainder).Trim();
        return changes.Length==0?"No changes were listed for this release.":changes;
    }
    static string FormatReleaseNotes(Release release){
        string body=NormalizeNotes(release.body);
        return release.tag_name+"\n\n"+(body.Length==0?"No release description was provided by GitHub.":body)+"\n\nSource: "+release.html_url;
    }
    static string CachedReleaseNotes(){try{return File.Exists(NotesCachePath)?File.ReadAllText(NotesCachePath):null;}catch{return null;}}
    static void CacheReleaseNotes(Release release){
        Directory.CreateDirectory(DataRoot);string temp=NotesCachePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,FormatReleaseNotes(release));if(File.Exists(NotesCachePath))File.Replace(temp,NotesCachePath,null);else File.Move(temp,NotesCachePath);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static async Task<Release> RefreshReleaseNotes() {
        // /latest excludes nightly pre-releases. Use the same release collection as downloads.
        var releases=await ReleasesFor("optiscaler/OptiScaler-nightly");var release=releases[0];
        CacheChangelog(releases);
        CacheReleaseNotes(release);
        WriteEvent("INFO","LATEST_RELEASE_NOTES","Fetched latest release notes: "+release.tag_name,new{version=release.tag_name,url=release.html_url});
        return release;
    }
    static void SaveReleaseNotes(Release release,string package) {
        File.WriteAllText(Path.Combine(package,"OptiScaler-Tools.changelog.md"),FormatReleaseNotes(release));
        CacheReleaseNotes(release);
        WriteEvent("INFO","RELEASE_CHANGES",FormatReleaseNotes(release),new{version=release.tag_name,url=release.html_url});
    }
}
