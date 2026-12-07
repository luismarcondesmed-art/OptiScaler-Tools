using System;
using System.IO;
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
            string before=CachedReleaseNotes();fixture.Fail=true;bool failed=false;try{RefreshReleaseNotes().GetAwaiter().GetResult();}catch{failed=true;}
            Check(failed&&CachedReleaseNotes()==before,"A failed online request preserves the last saved release notes");
        }finally{Http.Dispose();Http=previousHttp;Root=previous;}
    }
}
