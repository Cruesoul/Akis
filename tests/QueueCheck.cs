using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Akis {
    class QueueCheck {
        static T Field<T>(MainWindow form, string name) {
            return (T)typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
        }
        [STAThread] static void Main() {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "akis-queue-" + Guid.NewGuid().ToString("N"))).FullName;
            foreach (string key in new[] { "Root", "Jobs", "Config" })
                typeof(App).GetField(key, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null,
                    key == "Root" ? root : Path.Combine(root, key == "Jobs" ? "queue" : "settings.json"));
            App.Write(App.Config, new Options { Folder = root, Paused = true });
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            string url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
            var paths = new List<string>();
            var responses = Task.Run(delegate {
                for (int i = 0; i < 4; i++) {
                    using (var client = server.AcceptTcpClient())
                    using (var stream = client.GetStream())
                    using (var reader = new StreamReader(stream)) {
                        paths.Add(reader.ReadLine().Split(' ')[1]);
                        while (!String.IsNullOrEmpty(reader.ReadLine())) { }
                        if (i == 1) {
                            byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 32768\r\nConnection: close\r\n\r\n");
                            stream.Write(header,0,header.Length);
                            byte[] block=new byte[1024];
                            for(int n=0;n<32;n++) { stream.Write(block,0,block.Length); Thread.Sleep(140); }
                            continue;
                        }
                        string status = i == 0 ? "503 Service Unavailable" : "200 OK";
                        byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Length: 1\r\nConnection: close\r\n\r\nx");
                        stream.Write(response, 0, response.Length);
                    }
                }
            });
            foreach (string name in new[] { "a", "b", "c" }) App.Add(new Request { url = url + name });
            Application.EnableVisualStyles();
            try {
                using (var form = new MainWindow()) {
                    form.Show();
                    var grid = Field<DataGridView>(form, "grid");
                    Application.DoEvents();
                    if (grid.Rows.Count != 3) throw new Exception("Expected three queue entries, got " + grid.Rows.Count);
                    var row = grid.Rows.Cast<DataGridViewRow>().Single(r => ((Job)r.Tag).Name == "c");
                    grid.CurrentCell = row.Cells[0];
                    grid.ContextMenuStrip.Items[0].PerformClick();
                    Field<Button>(form, "pauseQueue").PerformClick();
                    bool sawLiveRow=false;
                    var time = Stopwatch.StartNew();
                    while (!File.Exists(Path.Combine(root, "c")) && time.Elapsed.TotalSeconds < 28) {
                        Application.DoEvents();
                        var live=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>r.Height==grid.RowTemplate.Height && r.Tag==Field<Job>(form,"active"));
                        if(live!=null && Convert.ToString(live.Cells[4].Value).EndsWith("/sn") &&
                            Field<string>(form,"remainingTime").Length>0 && live.Cells[5].Value is int && (int)live.Cells[5].Value>0 && (int)live.Cells[5].Value<100 && grid.Columns[5].DisplayIndex==1)sawLiveRow=true;
                        Thread.Sleep(20);
                    }
                    if (!responses.IsCompleted || !File.Exists(Path.Combine(root, "c"))) throw new Exception("Retry timed out");
                    if(!sawLiveRow)throw new Exception("Active queue row did not show speed, progress and ETA");
                    responses.GetAwaiter().GetResult();
                    if (String.Join(",", paths) != "/c,/a,/b,/c") throw new Exception("Unexpected order " + String.Join(",", paths));
                    Console.WriteLine("PASS priority, queue advances during backoff, automatic HTTP 503 retry");
                }
            } finally { server.Stop(); }
        }
    }
}

