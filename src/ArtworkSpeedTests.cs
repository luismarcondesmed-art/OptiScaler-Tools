using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
internal static partial class Program {
    sealed class ArtworkSpeedFixture:HttpMessageHandler {
        internal int Active,Maximum,Requests;
        readonly byte[] image;
        internal ArtworkSpeedFixture(){using(var bitmap=new System.Drawing.Bitmap(64,64))using(var stream=new MemoryStream()){bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Png);image=stream.ToArray();}}
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            int active=Interlocked.Increment(ref Active);Interlocked.Increment(ref Requests);int previous;
            do{previous=Maximum;if(previous>=active)break;}while(Interlocked.CompareExchange(ref Maximum,active,previous)!=previous);
            try{await Task.Delay(40,token);return new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(image)};}finally{Interlocked.Decrement(ref Active);}
        }
    }
    sealed partial class MainWindow {
        async Task TestArtworkPrefetch(){
            string cacheTest=Path.Combine(Root,"preview-retention-test");Directory.CreateDirectory(cacheTest);
            string oldPreview=Path.Combine(cacheTest,"preview-icon-old.png"),kept=Path.Combine(cacheTest,"preview-icon-active.png"),original=Path.Combine(cacheTest,"hero-original.png");
            foreach(string file in new[]{oldPreview,kept,original}){File.WriteAllText(file,"fixture");File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddDays(-40));}
            TrimPreviewCache(cacheTest,new[]{Path.GetFileName(kept)});
            Check(!File.Exists(oldPreview)&&File.Exists(kept)&&File.Exists(original),"Preview retention removes expired thumbnails while preserving active candidates and originals");
            var previous=Http;var fixture=new ArtworkSpeedFixture();Http=new HttpClient(fixture);
            try{
                var images=Enumerable.Range(0,10).Select(i=>new ArtworkImage{id=90000+i,url="https://cdn2.steamgriddb.com/test/full-"+i,thumb="https://cdn2.steamgriddb.com/test/thumb-"+i}).ToArray();
                foreach(var image in images){string file=Path.Combine(ArtworkRoot,"preview-icon-"+image.id+".png");if(File.Exists(file))File.Delete(file);}
                var first=DownloadChosenArtwork(images[0],true,true);var duplicate=DownloadChosenArtwork(images[0],true,true);
                Check(object.ReferenceEquals(first,duplicate),"Concurrent requests for the same preview share one download");
                var paths=await Task.WhenAll(new[]{first}.Concat(images.Skip(1).Select(x=>DownloadChosenArtwork(x,true,true))));
                Check(fixture.Requests==10&&fixture.Maximum>1&&fixture.Maximum<=4,"Ten previews download in parallel with at most four simultaneous transfers");
                Check(paths.All(File.Exists),"All ten prefetched previews are stored locally");
                await Task.WhenAll(images.Select(x=>DownloadChosenArtwork(x,true,true)));Check(fixture.Requests==10,"Reopening cached previews performs no additional image requests");
            }finally{Http.Dispose();Http=previous;}
        }
    }
}
