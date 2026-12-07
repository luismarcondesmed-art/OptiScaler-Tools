using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
internal static partial class Program {
    sealed class ArtworkFixture:HttpMessageHandler {
        internal int ApiCalls,ImageCalls;internal bool Fail,TokenLeaked,WrongMatch;internal string Endpoint;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellation){
            if(request.RequestUri.Host=="www.steamgriddb.com"){
                ApiCalls++;Endpoint=request.RequestUri.AbsoluteUri;
                if(request.Headers.Authorization==null||request.Headers.Authorization.Scheme!="Bearer")throw new Exception("Missing artwork API authentication.");
                if(Fail)return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                if(Endpoint.Contains("autocomplete"))return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Json.Serialize(new ArtworkResponse<ArtworkGame>{success=true,data=new[]{new ArtworkGame{id=5,name=WrongMatch?"Other Game":"TestGame"}}}))});
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Json.Serialize(new ArtworkResponse<ArtworkImage>{success=true,data=new[]{new ArtworkImage{id=8,score=100,nsfw=true,width=1920,height=620,url="https://cdn2.steamgriddb.com/hero/skip.jpg"},new ArtworkImage{id=7,score=50,width=1920,height=620,url="https://cdn2.steamgriddb.com/hero/test.png",author=new ArtworkAuthor{name="Fixture Artist"}}}}))});
            }
            ImageCalls++;TokenLeaked=request.Headers.Authorization!=null;
            using(var bitmap=new System.Drawing.Bitmap(1200,400))using(var stream=new MemoryStream()){bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Png);return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(stream.ToArray())});}
        }
    }
    static void ArtworkTests(string dir){
        string previous=Root;var previousHttp=Http;var fixture=new ArtworkFixture();string env=Environment.GetEnvironmentVariable("STEAMGRIDDB_API_KEY");
        try{
            Root=dir;Organize();Environment.SetEnvironmentVariable("STEAMGRIDDB_API_KEY",null);SaveArtworkToken("test-token-for-artwork-fixture");
            Check(ArtworkToken()=="test-token-for-artwork-fixture"&&!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(UserProfileRoot,"steamgriddb.key"))).Contains("test-token"),"Artwork credentials are protected by Windows and recovered without plaintext storage");
            Http=new HttpClient(fixture);string folder=Path.Combine(dir,"steamapps","common","TestGame","bin");Directory.CreateDirectory(folder);string exe=Path.Combine(folder,"TestGame.exe");File.WriteAllBytes(exe,PeFixture());
            File.WriteAllText(Path.Combine(dir,"steamapps","appmanifest_123.acf"),"\"AppState\" { \"appid\" \"123\" \"installdir\" \"TestGame\" }");
            Check(DetectSteamId(exe)=="123","Artwork detects the exact Steam App ID from the installation manifest, including nested executables");
            var game=new InstalledGame{Executable=exe,Name="TestGame"};string file=FetchArtwork(game).GetAwaiter().GetResult();
            Check(File.Exists(file)&&ReadArtwork(exe).imageId==7&&fixture.Endpoint.Contains("heroes/steam/123")&&!fixture.TokenLeaked,"Automatic artwork uses Steam identity, filters unsuitable images and keeps the API token off the CDN request");
            int before=fixture.ApiCalls;FetchArtwork(game).GetAwaiter().GetResult();Check(fixture.ApiCalls==before&&fixture.ImageCalls==1,"Cached backgrounds avoid repeat API calls and image downloads");
            var other=new InstalledGame{Executable=Path.Combine(dir,"OtherGame.exe"),Name="TestGame"};SaveArtwork(other.Executable,new ArtworkRecord{gameId=5});FetchArtwork(other).GetAwaiter().GetResult();Check(fixture.ImageCalls==1&&CachedArtwork(other.Executable)==file,"Games referencing the same hero share one cached image");
            fixture.Fail=true;bool refused=false;try{FetchArtwork(game,true).GetAwaiter().GetResult();}catch(AppError e){refused=e.Code=="E_ARTWORK_AUTH";}Check(refused&&CachedArtwork(exe)==file&&File.Exists(file),"Invalid credentials are reported without deleting an existing background");fixture.Fail=false;
            var ambiguous=new InstalledGame{Executable=Path.Combine(dir,"Ambiguous.exe"),Name="Unknown"};fixture.WrongMatch=true;refused=false;try{FetchArtwork(ambiguous).GetAwaiter().GetResult();}catch(AppError e){refused=e.Code=="E_ARTWORK_MATCH";}Check(refused,"Ambiguous game matches require explicit selection instead of applying another game's background");
            Check(!TrustedArtworkUrl("https://example.com/hero.jpg")&&!TrustedArtworkUrl("http://cdn2.steamgriddb.com/hero.jpg")&&TrustedArtworkUrl("https://cdn2.steamgriddb.com/hero.jpg"),"Artwork image requests accept HTTPS SteamGridDB CDN URLs only");
        }finally{Http.Dispose();Http=previousHttp;Root=previous;Environment.SetEnvironmentVariable("STEAMGRIDDB_API_KEY",env);}
    }
}
