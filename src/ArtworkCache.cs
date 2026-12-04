using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
internal static partial class Program {
    // Only disposable thumbnail files. Never game artwork, originals or rollback data.
    static void TrimPreviewCache(string folder,IEnumerable<string> keepNames){
        if(!Directory.Exists(folder))return;
        var keep=new HashSet<string>(keepNames,StringComparer.OrdinalIgnoreCase);
        var files=new DirectoryInfo(folder).GetFiles("preview-*.png").OrderByDescending(x=>x.LastWriteTimeUtc).ToArray();
        long bytes=0;var cutoff=DateTime.UtcNow.AddDays(-30);
        foreach(var file in files){
            bytes+=file.Length;
            if(keep.Contains(file.Name))continue;
            if(bytes<=128L*1024*1024&&file.LastWriteTimeUtc>=cutoff)continue;
            try{long size=file.Length;file.Delete();bytes-=size;}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
