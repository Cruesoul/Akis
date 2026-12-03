using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Akis {
    class ParallelCheck {
        static readonly byte[] data=Enumerable.Range(0,5*1024*1024+3).Select(i=>(byte)(i%251)).ToArray();
        static int ranged, stale;
        static void Serve(TcpClient client){
            using(client)using(var stream=client.GetStream())using(var reader=new StreamReader(stream)){
                string path=reader.ReadLine().Split(' ')[1]; int start=0,end=data.Length-1;bool range=false;
                for(string line;!String.IsNullOrEmpty(line=reader.ReadLine());){
                    if(line.StartsWith("Range: bytes=",StringComparison.OrdinalIgnoreCase)){
                        var bounds=line.Substring(13).Split('-');start=int.Parse(bounds[0]);
                        if(bounds[1]!="")end=int.Parse(bounds[1]);range=true;
                    }
                }
                string tag="\"v1\"";
                if(range){Interlocked.Increment(ref ranged);if(path=="/changed"){tag="\"different\"";Interlocked.Increment(ref stale);}}
                string header="HTTP/1.1 "+(range?"206 Partial Content":"200 OK")+"\r\nConnection: close\r\nETag: "+tag+
                    "\r\nAccept-Ranges: bytes\r\nContent-Type: application/octet-stream\r\nContent-Length: "+(end-start+1)+"\r\n"+
                    (range?"Content-Range: bytes "+start+"-"+end+"/"+data.Length+"\r\n":"")+"\r\n";
                byte[] h=Encoding.ASCII.GetBytes(header);stream.Write(h,0,h.Length);
                for(int pos=start;pos<=end;pos+=65536){
                    stream.Write(data,pos,Math.Min(65536,end-pos+1));
                    if(path.StartsWith("/slow"))Thread.Sleep(10);
                }
            }
        }
        static void Wait(Func<bool> until){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(!until() && clock.Elapsed.TotalSeconds<20){Application.DoEvents();Thread.Sleep(10);}
            if(!until())throw new Exception("Timed out");
        }
        [STAThread] static void Main(){
            string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"akis-parallel-"+Guid.NewGuid().ToString("N"))).FullName;
            foreach(string key in new[]{"Root","Jobs","Config"})
                typeof(App).GetField(key,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,key=="Root"?root:Path.Combine(root,key=="Jobs"?"queue":"settings.json"));
            var options=new Options{Folder=root,Segmented=true,Concurrent=3};App.Write(App.Config,options);
            var server=new TcpListener(IPAddress.Loopback,0);server.Start();
            var url="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/";
            Task.Run(delegate{try{while(true){var client=server.AcceptTcpClient();Task.Run(delegate{try{Serve(client);}catch(IOException){} });}}catch(SocketException){}});
            try{
                foreach(string name in new[]{"segmented","changed"}){
                    var j=App.Add(new Request{url=url+name});Transfer.Run(j,CancellationToken.None,delegate{});
                    if(!File.ReadAllBytes(j.Target).SequenceEqual(data))throw new Exception("Byte mismatch");
                    j.State="done";App.Save(j);
                }
                if(ranged<3 || stale==0)throw new Exception("Missing parallel range requests or validator fallback");
                options.Segmented=false;App.Write(App.Config,options);
                for(int i=0;i<3;i++)App.Add(new Request{url=url+"slow"+i});
                Application.EnableVisualStyles();
                using(var form=new MainWindow()){
                    form.Show();
                    var grid=(DataGridView)typeof(MainWindow).GetField("grid",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                    Func<Job[]> jobs=()=>grid.Rows.Cast<DataGridViewRow>().Select(r=>(Job)r.Tag).Where(j=>j.Name.StartsWith("slow")).ToArray();
                    Wait(()=>jobs().Count(j=>j.State=="running")==3);
                    var row=grid.Rows.Cast<DataGridViewRow>().First(r=>((Job)r.Tag).Name=="slow1");grid.CurrentCell=row.Cells[0];
                    var toggle=typeof(MainWindow).GetMethod("ToggleSelected",BindingFlags.Instance|BindingFlags.NonPublic);
                    toggle.Invoke(form,null);
                    Wait(()=>jobs().Count(j=>j.State=="done")==2 && ((Job)row.Tag).State=="paused");
                    toggle.Invoke(form,null);Wait(()=>jobs().All(j=>j.State=="done"));
                    if(jobs().Any(j=>!File.ReadAllBytes(j.Target).SequenceEqual(data)))throw new Exception("Concurrent output mismatch");
                }
                Console.WriteLine("PASS segmented bytes, changed validator fallback, three active jobs, independent pause and resume");
            }finally{server.Stop();}
        }
    }
}
