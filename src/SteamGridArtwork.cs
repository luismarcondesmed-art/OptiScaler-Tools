using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
internal static partial class Program {
    internal sealed class ArtworkGame {public int id{get;set;}public string name{get;set;}}
    internal sealed class ArtworkImage : System.ComponentModel.INotifyPropertyChanged {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        [System.Web.Script.Serialization.ScriptIgnore] public System.Windows.Media.ImageSource PreviewImage {get{return previewImage;}set{previewImage=value;var handler=PropertyChanged;if(handler!=null)handler(this,new System.ComponentModel.PropertyChangedEventArgs("PreviewImage"));}}
        System.Windows.Media.ImageSource previewImage;
        public string thumb{get;set;}
public string Description{get{return width+" × "+height+" · "+(author==null?"Unknown":author.name)+" · #"+id;}}public int id{get;set;}public string url{get;set;}public int score{get;set;}public int width{get;set;}public int height{get;set;}public bool nsfw{get;set;}public bool humor{get;set;}public bool epilepsy{get;set;}public string mime{get;set;}public ArtworkAuthor author{get;set;}}
    internal sealed class ArtworkAuthor {public string name{get;set;}}
    internal sealed class ArtworkResponse<T> {public bool success{get;set;}public T[] data{get;set;}}
    internal sealed class ArtworkRecord {public int gameId{get;set;}public string steamId{get;set;}public string title{get;set;}public int imageId{get;set;}public string author{get;set;}public string source{get;set;}public string checkedUtc{get;set;}}
    static string ArtworkRoot{get{return Path.Combine(UserProfileRoot,".artwork");}}
    static string ArtworkIdentity(string executable){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(executable).ToLowerInvariant()))).Replace("-","").Substring(0,20);}
    static string ArtworkMetadataPath(string executable){return Path.Combine(GameProfileDirectory(executable),"artwork.json");}
    static ArtworkRecord ReadArtwork(string executable){try{return Json.Deserialize<ArtworkRecord>(File.ReadAllText(ArtworkMetadataPath(executable)));}catch{return null;}}
    static void SaveArtwork(string executable,ArtworkRecord record){WriteProfileText(ArtworkMetadataPath(executable),Json.Serialize(record));}
    static string ArtworkToken(){
        string token=Environment.GetEnvironmentVariable("STEAMGRIDDB_API_KEY");if(!string.IsNullOrWhiteSpace(token))return token.Trim();
        try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(UserProfileRoot,"steamgriddb.key")),null,DataProtectionScope.CurrentUser));}catch{return null;}
    }
    static void SaveArtworkToken(string token){
        if(string.IsNullOrWhiteSpace(token)||!Regex.IsMatch(token.Trim(),@"^[a-zA-Z0-9_-]{16,128}$"))throw new AppError("E_ARTWORK_KEY",10,"Enter a valid SteamGridDB API key.");
        Directory.CreateDirectory(UserProfileRoot);File.WriteAllBytes(Path.Combine(UserProfileRoot,"steamgriddb.key"),ProtectedData.Protect(Encoding.UTF8.GetBytes(token.Trim()),null,DataProtectionScope.CurrentUser));
    }
    static async Task<string> ArtworkApiBody(string endpoint){
        string token=ArtworkToken();if(string.IsNullOrWhiteSpace(token))throw new AppError("E_ARTWORK_KEY",10,"Configure your SteamGridDB API key under More > SteamGridDB artwork.");
        using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(18)))
        using(var request=new HttpRequestMessage(HttpMethod.Get,"https://www.steamgriddb.com/api/v2/"+endpoint)){
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            using(var response=await Http.SendAsync(request,cts.Token)){
                if(response.StatusCode==HttpStatusCode.Unauthorized)throw new AppError("E_ARTWORK_AUTH",20,"SteamGridDB rejected the API key. Update it in artwork settings.");
                if((int)response.StatusCode==429)throw new AppError("E_ARTWORK_RATE",20,"SteamGridDB rate limit reached. Cached backgrounds were kept; retry later.");
                response.EnsureSuccessStatusCode();return await response.Content.ReadAsStringAsync();
            }
        }
    }
    static async Task<T[]> ArtworkApi<T>(string endpoint){
        var result=Json.Deserialize<ArtworkResponse<T>>(await ArtworkApiBody(endpoint));
        if(result==null||!result.success)throw new AppError("E_ARTWORK_API",20,"SteamGridDB could not complete the artwork request.");return result.data??new T[0];
    }
    static async Task<ArtworkGame[]> SearchArtworkGames(string name){if(string.IsNullOrWhiteSpace(name))return new ArtworkGame[0];return await ArtworkApi<ArtworkGame>("search/autocomplete/"+Uri.EscapeDataString(name.Trim()));}
    static string NormalizeGameName(string name){return Regex.Replace(Regex.Replace(name??"",@"(?i)(-win64-shipping|-wingdk-shipping|_win64|_x64)$",""),@"[^\p{L}\p{N}]","").ToLowerInvariant();}
    static string DetectSteamId(string executable){return DetectSteamIdentity(executable).id;}
    static string CachedArtwork(string executable){var record=ReadArtwork(executable);if(record==null||record.imageId<=0)return null;string path=Path.Combine(ArtworkRoot,"sgdb-"+record.imageId+".cover");return File.Exists(path)?path:null;}
    static bool TrustedArtworkUrl(string url){Uri uri;return Uri.TryCreate(url,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.Host.EndsWith(".steamgriddb.com",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty(uri.UserInfo)&&uri.IsDefaultPort;}
    static void ValidateArtwork(string file){using(var stream=File.OpenRead(file)){var image=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);if(image.PixelWidth<640||image.PixelHeight<200||image.PixelWidth<=image.PixelHeight||image.PixelWidth>10000||image.PixelHeight>5000)throw new AppError("E_ARTWORK_IMAGE",21,"SteamGridDB returned an unsuitable background image.");}}
    static async Task<string> FetchArtwork(InstalledGame game,bool refresh=false){
        string cached=CachedArtwork(game.Executable);if(cached!=null&&!refresh)return cached;
        var record=ReadArtwork(game.Executable)??new ArtworkRecord();string endpoint;
        if(record.gameId>0)endpoint="heroes/game/"+record.gameId;
        else{
            string steamId=record.steamId??DetectSteamId(game.Executable);
            if(steamId!=null){record.steamId=steamId;endpoint="heroes/steam/"+steamId;}
            else{
                var results=await SearchArtworkGames(game.Name);string normalized=NormalizeGameName(game.Name);var matches=results.Where(x=>NormalizeGameName(x.name)==normalized).ToArray();
                if(matches.Length==0&&normalized.Length>=6)matches=results.Where(x=>NormalizeGameName(x.name).EndsWith(normalized,StringComparison.Ordinal)).ToArray();
                if(matches.Length!=1)throw new AppError("E_ARTWORK_MATCH",10,"Choose the correct game under More > SteamGridDB artwork before downloading a background.");
                record.gameId=matches[0].id;record.title=matches[0].name;endpoint="heroes/game/"+record.gameId;
            }
        }
        var images=await ArtworkApi<ArtworkImage>(endpoint+"?types=static&mimes=image%2Fjpeg,image%2Fpng&nsfw=false&humor=false&epilepsy=false&limit=20");
        var image=images.Where(x=>x.id>0&&!x.nsfw&&!x.humor&&!x.epilepsy&&x.width>x.height&&TrustedArtworkUrl(x.url)).OrderByDescending(x=>x.score).ThenBy(x=>x.width>2000?1:0).FirstOrDefault();
        if(image==null)throw new AppError("E_ARTWORK_EMPTY",20,"No suitable static hero image was found for this game.");
        Directory.CreateDirectory(ArtworkRoot);string target=Path.Combine(ArtworkRoot,"sgdb-"+image.id+".cover"),temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            bool valid=false;if(File.Exists(target))try{ValidateArtwork(target);valid=true;}catch{ }
            if(!valid){
                // Token is intentionally sent only to the API request, never the image CDN.
                using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(25)))
                using(var response=await Http.GetAsync(image.url,HttpCompletionOption.ResponseHeadersRead,cts.Token)){
                    response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>12*1024*1024)throw new AppError("E_ARTWORK_SIZE",21,"Artwork exceeds the 12 MB size limit.");
                    using(var input=await response.Content.ReadAsStreamAsync())using(var output=File.Create(temporary)){byte[] buffer=new byte[65536];long length=0;int count;while((count=await input.ReadAsync(buffer,0,buffer.Length,cts.Token))>0){length+=count;if(length>12*1024*1024)throw new AppError("E_ARTWORK_SIZE",21,"Artwork exceeds the 12 MB size limit.");await output.WriteAsync(buffer,0,count,cts.Token);}}
                }
                ValidateArtwork(temporary);if(File.Exists(target))File.Replace(temporary,target,null);else File.Move(temporary,target);
            }else ValidateArtwork(target);
            record.imageId=image.id;record.source=image.url;record.author=image.author==null?null:image.author.name;record.checkedUtc=DateTime.UtcNow.ToString("o");SaveArtwork(game.Executable,record);
            WriteEvent("INFO","ARTWORK_READY","SteamGridDB background cached.",new{imageId=image.id,steamId=record.steamId,gameId=record.gameId});return target;
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}
