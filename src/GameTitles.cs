using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading.Tasks;
internal static partial class Program {
    internal sealed class SteamIdentity {public string id;public string name;}
    internal sealed class GameTitle {public string title{get;set;}public string source{get;set;}public bool manual{get;set;}public string checkedUtc{get;set;}}
    internal sealed class SingleArtworkGame {public bool success{get;set;}public ArtworkGame data{get;set;}}
    static string GameTitlePath(string executable){return Path.Combine(GameProfileDirectory(executable),"title.json");}
    static GameTitle ReadGameTitle(string executable){try{return Json.Deserialize<GameTitle>(File.ReadAllText(GameTitlePath(executable)));}catch{return null;}}
    static bool UsableGameTitle(string name){return !string.IsNullOrWhiteSpace(name)&&name.Trim().Length<=180&&!Regex.IsMatch(name.Trim(),@"(?i)^(game|launcher|shipping|unreal(game| engine)?|bootstrap(packagedgame)?|ue[45](game)?|application|microsoft.*)$");}
    static SteamIdentity DetectSteamIdentity(string executable){
        var parent=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(executable)));string textId=null;
        for(int depth=0;parent!=null&&depth<12;depth++,parent=parent.Parent){
            string idFile=Path.Combine(parent.FullName,"steam_appid.txt");
            if(textId==null&&File.Exists(idFile)&&new FileInfo(idFile).Length<128){string id=File.ReadAllText(idFile).Trim();if(Regex.IsMatch(id,@"^[1-9][0-9]{0,9}$"))textId=id;}
            if(!parent.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase))continue;
            foreach(string file in Directory.GetFiles(parent.FullName,"appmanifest_*.acf")){
                if(new FileInfo(file).Length>1024*1024)continue;string text=File.ReadAllText(file);
                var install=Regex.Match(text,"\"installdir\"\\s*\"([^\"]+)\"");var id=Regex.Match(text,"\"appid\"\\s*\"([0-9]+)\"");var name=Regex.Match(text,"\"name\"\\s*\"([^\"]+)\"");
                if(!install.Success||!id.Success)continue;string folder=Path.GetFullPath(Path.Combine(parent.FullName,"common",install.Groups[1].Value));
                if(UnderDirectory(executable,folder))return new SteamIdentity{id=id.Groups[1].Value,name=name.Success?name.Groups[1].Value:null};
            }
        }return new SteamIdentity{id=textId};
    }
    static string HumanGameName(string executable){
        string name=Path.GetFileNameWithoutExtension(executable);name=Regex.Replace(name,@"(?i)([-_](win64|wingdk)[-_]shipping|[-_](win64|x64|shipping))$","");
        if(!UsableGameTitle(name)){
            var parent=new DirectoryInfo(Path.GetDirectoryName(executable));for(int i=0;parent!=null&&i<6;i++,parent=parent.Parent){if(UsableGameTitle(parent.Name)&&!Regex.IsMatch(parent.Name,@"(?i)^(bin(aries)?|win(32|64)|x64|release|shipping|engine|games|steamapps|common)$")){name=parent.Name;break;}}
        }
        name=Regex.Replace(name,@"([a-z])([A-Z])","$1 $2");name=Regex.Replace(name,@"([a-zA-Z])([0-9])","$1 $2");return Regex.Replace(name.Replace('_',' '),@"\s+"," ").Trim();
    }
    static GameTitle LocalGameTitle(InstalledGame game){
        var saved=ReadGameTitle(game.Executable);if(saved!=null&&saved.manual&&UsableGameTitle(saved.title))return saved;
        try{var steam=DetectSteamIdentity(game.Executable);if(UsableGameTitle(steam.name))return new GameTitle{title=steam.name,source="Steam installation"};}catch{ }
        var artwork=ReadArtwork(game.Executable);if(artwork!=null&&UsableGameTitle(artwork.title))return new GameTitle{title=artwork.title,source="SteamGridDB"};
        if(saved!=null&&UsableGameTitle(saved.title))return saved;
        try{string product=FileVersionInfo.GetVersionInfo(game.Executable).ProductName;if(UsableGameTitle(product))return new GameTitle{title=product.Trim(),source="Game metadata"};}catch{ }
        if(UsableGameTitle(game.Name)&&!game.Name.Equals(Path.GetFileNameWithoutExtension(game.Executable),StringComparison.OrdinalIgnoreCase))return new GameTitle{title=game.Name,source=game.NameSource??"Saved game name"};
        return new GameTitle{title=HumanGameName(game.Executable),source="Local name estimate"};
    }
    static void ApplyGameTitle(InstalledGame game){var title=LocalGameTitle(game);game.Name=title.title;game.NameSource=title.source;}
    static void SaveGameTitle(string executable,string name,string source,bool manual){
        if(!UsableGameTitle(name))throw new AppError("E_GAME_NAME",54,"Enter a game title between 1 and 180 characters.");
        using(var gate=LibraryLock()){
            var previous=ReadGameTitle(executable);if(!manual&&previous!=null&&previous.manual)return;
            WriteProfileText(GameTitlePath(executable),Json.Serialize(new GameTitle{title=name.Trim(),source=source,manual=manual,checkedUtc=DateTime.UtcNow.ToString("o")}));
            var library=ReadLibrary();foreach(var game in library.games.Where(x=>x.Executable.Equals(executable,StringComparison.OrdinalIgnoreCase)))ApplyGameTitle(game);SaveLibrary(library);
        }
    }
    static void ResetGameTitle(string executable){using(var gate=LibraryLock()){string file=GameTitlePath(executable);if(File.Exists(file))File.Delete(file);var library=ReadLibrary();var game=library.games.FirstOrDefault(x=>x.Executable.Equals(executable,StringComparison.OrdinalIgnoreCase));if(game!=null){game.Name=Path.GetFileNameWithoutExtension(executable);game.NameSource=null;ApplyGameTitle(game);}SaveLibrary(library);}}
    static async Task<ArtworkGame> LookupArtworkGame(string endpoint){var json=await ArtworkApiBody(endpoint);var response=Json.Deserialize<SingleArtworkGame>(json);if(response==null||!response.success||response.data==null||!UsableGameTitle(response.data.name))throw new AppError("E_GAME_MATCH",54,"No game title was found for this identifier.");return response.data;}
    static async Task ResolveGameTitleOnline(InstalledGame game){
        var local=LocalGameTitle(game);if(local.manual||local.source=="Steam installation"||local.source=="SteamGridDB")return;
        var artwork=ReadArtwork(game.Executable);var steam=DetectSteamIdentity(game.Executable);ArtworkGame match=null;
        if(artwork!=null&&artwork.gameId>0)match=await LookupArtworkGame("games/id/"+artwork.gameId);
        else if(steam.id!=null)match=await LookupArtworkGame("games/steam/"+steam.id);
        else{
            var matches=await SearchArtworkGames(HumanGameName(game.Executable));string normalized=NormalizeGameName(HumanGameName(game.Executable));var exact=matches.Where(x=>NormalizeGameName(x.name)==normalized).ToArray();if(exact.Length==0&&normalized.Length>=6)exact=matches.Where(x=>NormalizeGameName(x.name).EndsWith(normalized,StringComparison.Ordinal)).ToArray();if(exact.Length==1)match=exact[0];
        }
        if(match==null)throw new AppError("E_GAME_MATCH",54,"Select the correct game under More > Game name and identification.");
        SaveGameTitle(game.Executable,match.name,"SteamGridDB",false);var record=artwork??new ArtworkRecord();record.gameId=match.id;record.title=match.name;record.steamId=steam.id;SaveArtwork(game.Executable,record);
    }
}
