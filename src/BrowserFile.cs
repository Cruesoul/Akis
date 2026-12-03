using System;
using System.IO;

namespace Akis {
    static class BrowserFile {
        internal static void Receive(Request request,BinaryReader input,BinaryWriter output){
            Uri url;
            if(!QueueTools.Link(request.url??"",out url) || url.Scheme!="https")
                throw new IOException("Oturumlu dosya için HTTPS adresi gerekiyor.");
            string name=App.SafeName(request.name);
            var job=new Job{Id=Guid.NewGuid().ToString("N"),Name=name,Url=url.AbsoluteUri,Kind="file",
                Source="Tarayıcı oturumu",Folder=QueueTools.Folder(App.Settings(),name),Created=DateTime.UtcNow.Ticks};
            Directory.CreateDirectory(job.Folder);
            long expected=request.expectedBytes;
            QueueTools.Space(job.Folder,expected,0,false);
            string part=job.PartPath();
            try{
                using(var file=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    while(true){
                        App.Reply(output,new {ok=true});
                        var msg=App.ReadMessage(input);
                        if(msg.action=="finish")break;
                        if(msg.action!="chunk" || msg.data==null || msg.data.Length>128*1024)throw new IOException("Geçersiz dosya parçası.");
                        var bytes=Convert.FromBase64String(msg.data);
                        if(bytes.Length==0 || (expected>=0 && file.Position+bytes.Length>expected))throw new IOException("Dosya boyutu değişti.");
                        file.Write(bytes,0,bytes.Length);
                    }
                    if(expected>=0 && expected!=file.Length)throw new IOException("Dosya eksik geldi.");
                    file.Flush(true);job.Total=file.Length;
                }
                Transfer.MarkInternetFile(part);
                while(true){
                    job.Target=Transfer.AvailableName(job.Folder,job.Name);
                    try{File.Move(part,job.Target);break;}
                    catch(IOException){if(!File.Exists(job.Target) && !Directory.Exists(job.Target))throw;}
                }
                job.Ready=true;job.State="done";job.Finished=DateTime.UtcNow.Ticks;
                App.Save(job);
            }finally{if(File.Exists(part))File.Delete(part);}
        }
    }
}
