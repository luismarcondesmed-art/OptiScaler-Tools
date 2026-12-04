using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
internal static partial class Program {
    sealed class TitleFixture:HttpMessageHandler {
        internal int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){Requests++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Json.Serialize(new SingleArtworkGame{success=true,data=new ArtworkGame{id=42,name="Official Database Game"}}))});}
    }
    static void GameTitleTests(string dir){
        string previous=Root;var previousHttp=Http;
        try{
            Root=dir;Organize();
            string folder=Path.Combine(dir,"steamapps","common","Exact Game","Binaries","Win64");Directory.CreateDirectory(folder);string exe=Path.Combine(folder,"Generic-Win64-Shipping.exe");File.WriteAllBytes(exe,PeFixture());
            File.WriteAllText(Path.Combine(dir,"steamapps","appmanifest_123.acf"),"\"AppState\" { \"appid\" \"123\" \"name\" \"The Official Steam Title\" \"installdir\" \"Exact Game\" }");
            var manifest=new GameManifest{executable=exe,proxy="dxgi",optiscaler="test",files=new System.Collections.Generic.Dictionary<string,string>()};RegisterGame(manifest);
            Check(ReadLibrary().games.Single().Name=="The Official Steam Title"&&ReadLibrary().games.Single().NameSource=="Steam installation","Steam manifest identity supplies the actual title instead of a generic Shipping executable name");
            string profile=GameProfileDirectory(exe);SaveGameTitle(exe,"My custom title","Custom name",true);RegisterGame(manifest);
            Check(ReadLibrary().games.Single().Name=="My custom title"&&GameProfileDirectory(exe)==profile,"Custom names survive reinstall/update without changing the executable identity or profile folder");
            ResetGameTitle(exe);Check(ReadLibrary().games.Single().Name=="The Official Steam Title","Resetting a custom name restores automatic identification");
            var other=new InstalledGame{Executable=Path.Combine(dir,"Dawnwalker.exe"),Name="Dawnwalker"};SaveArtwork(other.Executable,new ArtworkRecord{gameId=9,title="The Blood of Dawnwalker"});ApplyGameTitle(other);
            Check(other.Name=="The Blood of Dawnwalker"&&other.NameSource=="SteamGridDB","Previously matched artwork provides its database title offline without another API request");
            string plain=Path.Combine(dir,"DatabaseGame.exe");File.WriteAllBytes(plain,PeFixture());File.WriteAllText(Path.Combine(dir,"steam_appid.txt"),"456");SaveArtworkToken("test-token-for-title-fixture");var handler=new TitleFixture();Http=new HttpClient(handler);
            var online=new InstalledGame{Executable=plain,Name="DatabaseGame"};ResolveGameTitleOnline(online).GetAwaiter().GetResult();ApplyGameTitle(online);
            Check(online.Name=="Official Database Game"&&handler.Requests==1,"A known Steam App ID resolves through the SteamGridDB game database");
            ResolveGameTitleOnline(online).GetAwaiter().GetResult();Check(handler.Requests==1,"Cached database names work offline and do not trigger repeated lookups");
            Check(HumanGameName(Path.Combine(dir,"Cyberpunk2077.exe"))=="Cyberpunk 2077"&&HumanGameName(Path.Combine(dir,"MyGame-Win64-Shipping.exe"))=="My Game","Fallback labels strip technical executable suffixes and format readable game names");
        }finally{if(Http!=previousHttp)Http.Dispose();Http=previousHttp;Root=previous;}
    }
}
