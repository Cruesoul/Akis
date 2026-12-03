using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Akis {
    class SessionFileCheck {
        static void Main(){
            string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"akis-session-"+Guid.NewGuid().ToString("N"))).FullName;
            foreach(string key in new[]{"Root","Jobs","Config"})
                typeof(App).GetField(key,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,key=="Root"?root:Path.Combine(root,key=="Jobs"?"queue":"settings.json"));
            App.Write(App.Config,new Options{Folder=root});
            byte[] data={10,20,30};
            foreach(bool truncate in new[]{true,false}){
                using(var wire=new MemoryStream())using(var responses=new MemoryStream()){
                    var writer=new BinaryWriter(wire);
                    App.Reply(writer,new {action="chunk",data=Convert.ToBase64String(data)});
                    App.Reply(writer,new {action="finish"});wire.Position=0;
                    try{
                        BrowserFile.Receive(new Request{url="https://example.test/member/file",name="member.bin",expectedBytes=truncate?4:3},new BinaryReader(wire),new BinaryWriter(responses));
                        if(truncate)throw new Exception("Truncated file accepted");
                    }catch(IOException){if(!truncate)throw;}
                    if(Directory.GetFiles(root,"*.part").Length!=0 || File.Exists(Path.Combine(root,"member.bin"))==truncate)throw new Exception("Interrupted stream cleanup");
                }
            }
            var job=App.Read<Job>(Directory.GetFiles(App.Jobs,"*.json").Single());
            if(job.State!="done" || !File.ReadAllBytes(job.Target).SequenceEqual(data))throw new Exception("Session stream mismatch");
            Console.WriteLine("PASS session file persistence, byte match and incomplete transfer cleanup");
        }
    }
}
