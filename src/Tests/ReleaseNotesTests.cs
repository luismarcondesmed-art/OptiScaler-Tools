using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
internal static partial class Program {
    sealed class NotesFixture : HttpMessageHandler {
        internal int Requests;internal bool Fail;internal string LastUrl;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            Requests++;LastUrl=request.RequestUri.AbsoluteUri;
            if(Fail)throw new InvalidOperationException("Offline fixture");
            var asset=new Asset{name="OptiScaler.7z"};
            var releases=new[]{new Release{tag_name="nightly-old",published_at="2026-10-25T09:00:00Z",assets=new[]{asset},body="old"},new Release{tag_name="nightly-new",published_at="2026-10-28T09:00:00Z",assets=new[]{asset},body="\uFEFFNo changes in the last 24 hours.",html_url="https://github.com/optiscaler/OptiScaler-nightly/releases/tag/nightly-new"},new Release{tag_name="draft",draft=true,published_at="2026-10-29T09:00:00Z",assets=new[]{asset}}};
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Json.Serialize(releases))});
        }
    }
    static void ReleaseNotesTests(string dir){
        string previous=Root;var previousHttp=Http;var fixture=new NotesFixture();
        try{
            Root=dir;Http=new HttpClient(fixture);Organize();
            Check(LatestBuild()==null,"Release-notes fixture starts without any prepared package");
            var latest=RefreshReleaseNotes().GetAwaiter().GetResult();
            Check(latest.tag_name=="nightly-new"&&fixture.Requests==1&&fixture.LastUrl.EndsWith("/releases?per_page=10"),"Notes query the latest published nightly collection, ignore drafts and do not request a local tag or stable-only endpoint");
            Check(CachedReleaseNotes().Contains("nightly-new")&&CachedReleaseNotes().Contains("No changes in the last 24 hours.")&&!Directory.Exists(DownloadsRoot),"Latest upstream description is cached without downloading an archive or requiring a package");
            Check(ExtractChanges("### Changes in the Last 48 Hours\n- Fix from two days")=="- Fix from two days","Changes sections support 48-hour release summaries");
            Check(FormatReleaseNotes(new Release{tag_name="nightly",body="A different upstream format"}).Contains("A different upstream format"),"Unrecognized upstream formatting is displayed instead of reported missing");
            Check(ReadChangelog().Select(x=>x.tag).SequenceEqual(new[]{"nightly-new","nightly-old"}),"Every published nightly returned by GitHub enters the changelog, newest first");
            CacheChangelog(new[]{new Release{tag_name="nightly-newer",published_at="2026-10-30T09:00:00Z",body="b"},new Release{tag_name="nightly-new",published_at="2026-10-28T09:00:00Z",body="edited"}});
            Check(ReadChangelog().Select(x=>x.tag).SequenceEqual(new[]{"nightly-newer","nightly-new","nightly-old"})&&ReadChangelog()[1].body=="edited","The changelog keeps versions GitHub no longer lists and refreshes the ones it does");
            var parsed=ParseNightlyChanges("\uFEFF### Changes Since the Last Nightly\r\n\r\n- [be683657](https://github.com/optiscaler/OptiScaler/commit/be683657) Fix stack overflow during upscaler init (#1379) (Shiko_Tre)\r\n\r\n  > Runs on a **larger** stack.  \r\n  >  \r\n  > Closes #1379  \r\n  > Co-authored-by: Someone <someone@example.com>\r\n- [444b5ee1](https://github.com/optiscaler/OptiScaler/commit/444b5ee1) Add GT-16-Rich (experimental) (cdozdil)\r\n- [0b9bfde2](https://github.com/optiscaler/OptiScaler/commit/0b9bfde2) Clang fix (TheRazerMD)\r\n- [586c83c8](https://github.com/optiscaler/OptiScaler/commit/586c83c8) FG Overlap: expand support of generic capture (FakeMichau)\r\n\r\n<!-- last-sha: 586c83c8 -->");
            Check(parsed.Select(x=>x.Kind).SequenceEqual(new[]{"fix","new","internal","improved"})&&parsed[0].Title=="Fix stack overflow during upscaler init"&&parsed[0].Author=="Shiko_Tre"&&parsed[1].Title=="Add GT-16-Rich (experimental)","Commit lines become typed changes without hash, issue number or author in the title");
            Check(parsed[0].Details=="Runs on a larger stack."&&!parsed.Any(x=>(x.Title+x.Details).Contains("@")||(x.Title+x.Details).Contains("last-sha")),"Details drop co-author e-mails, closing keywords and workflow markers");
            Check(ParseNightlyChanges("A different upstream format").Single().Title=="A different upstream format"&&ParseNightlyChanges("").Count==0&&ParseNightlyChanges(null).Count==0,"Unknown formats stay visible as plain text");
            var history=new[]{"nightly-20261225","nightly-20261224","nightly-20261223"}.Select(x=>new NightlyRelease{tag=x}).ToList();
            Check(ReleasesAfter("nightly-20261223",history).Count==2&&ReleasesAfter("nightly-20261225",history).Count==0&&ReleasesAfter("custom",history)==null&&NightlyTitle(history[0])=="December 25, 2026","The changelog counts the versions a game has not received");
            File.WriteAllText(ChangelogPath,"{broken");Check(ReadChangelog().Count==0,"A damaged changelog cache is ignored");
            string before=CachedReleaseNotes();fixture.Fail=true;bool failed=false;try{RefreshReleaseNotes().GetAwaiter().GetResult();}catch{failed=true;}
            Check(failed&&CachedReleaseNotes()==before,"A failed online request preserves the last saved release notes");
        }finally{Http.Dispose();Http=previousHttp;Root=previous;}
    }
}
