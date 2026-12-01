using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Akis {
    class TransferCheck {
        static void Check(bool ok, string text) { if (!ok) throw new Exception(text); }
        static int Main(string[] args) {
            string folder = args[0];
            typeof(App).GetField("Jobs", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, Path.Combine(folder, "queue"));
            typeof(App).GetField("Config", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, Path.Combine(folder, "opts.json"));
            App.Write(App.Config, new Options { Folder = folder, Paused = true });
            foreach (string scenario in new [] { "full", "resume", "changed", "renew-match", "renew-mismatch", "unsatisfiable", "truncated" }) {
                byte[] bytes = Enumerable.Range(0, scenario == "full" ? 2 * 1048576 : 65536).Select(i => (byte)(i % 251)).ToArray();
                var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                var j = App.Add(new Request { url = "http://127.0.0.1:" + port + "/video.mp4" });
                Check(App.Read<Job>(Path.Combine(App.Jobs, j.Id + ".json")).State == "queued", "Queue persistence");
                int offset = scenario.StartsWith("renew-") || scenario == "resume" || scenario == "changed" || scenario == "unsatisfiable" ? 101 : 0;
                if (offset > 0) { File.WriteAllBytes(j.PartPath(), bytes.Take(offset).ToArray()); j.Validator = "\"first\""; }
                if(scenario.StartsWith("renew-")) { j.VerifyRenewal=true; j.Total=bytes.Length; }
                var server = Task.Run(delegate {
                    for (int request = 0; request < (scenario == "unsatisfiable" ? 2 : 1); request++) {
                        using (TcpClient client = listener.AcceptTcpClient())
                        using (NetworkStream socket = client.GetStream())
                        using (var reader = new StreamReader(socket, Encoding.ASCII, false, 1024, true)) {
                            client.ReceiveTimeout = 4000;
                            string line; bool ranged = false, validator = false;
                            while (!String.IsNullOrEmpty(line = reader.ReadLine())) {
                                if (line.StartsWith("Range: bytes=101-", StringComparison.OrdinalIgnoreCase)) ranged = true;
                                if (line.StartsWith("If-Range: \"first\"", StringComparison.OrdinalIgnoreCase)) validator = true;
                            }
                            Check(ranged == (offset > 0 && request == 0) && ranged == validator, "Range and validator headers");
                            bool partial = scenario.StartsWith("renew-") || scenario == "resume", reject = scenario == "unsatisfiable" && request == 0;
                            int start = partial ? offset : 0;
                            string headers = "HTTP/1.1 " + (reject ? "416 Range Not Satisfiable" : partial ? "206 Partial Content" : "200 OK") +
                                "\r\nConnection: close\r\nContent-Type: video/mp4\r\nETag: " + (scenario == "changed" || scenario=="renew-mismatch" ? "\"second\"" : "\"first\"") +
                                (partial ? "\r\nContent-Range: bytes 101-65535/65536" : "") + "\r\nContent-Length: " + (reject ? 0 : bytes.Length-start) + "\r\n\r\n";
                            byte[] head = Encoding.ASCII.GetBytes(headers); socket.Write(head, 0, head.Length);
                            if (!reject) socket.Write(bytes, start, bytes.Length - start - (scenario == "truncated" ? 200 : 0));
                        }
                    }
                });
                try {
                    var elapsed = System.Diagnostics.Stopwatch.StartNew();
                    if (scenario == "full") {
                        RateLimiter.BytesPerSecond = 1;
                        j.FileRate = 1048576; App.Save(j);
                        Check(App.Read<Job>(Path.Combine(App.Jobs,j.Id+".json")).FileRate == 1048576, "Rate persistence");
                    }
                    bool failed = false;
                    try { Transfer.Run(j, CancellationToken.None, delegate {}); } catch (IOException) { failed = true; }
                    if (scenario == "full") {
                        RateLimiter.BytesPerSecond = 0;
                        Check(elapsed.ElapsedMilliseconds >= 1900 && elapsed.ElapsedMilliseconds < 8000, "1 MB/sn file rate");
                    }
                    Check(server.Wait(5000), "HTTP fixture stalled");
                    if (scenario=="renew-mismatch") Check(failed && File.ReadAllBytes(j.PartPath()).SequenceEqual(bytes.Take(offset)), "Renewal overwrote existing partial");
                    else if (scenario == "truncated") Check(failed && !j.Ready && File.Exists(j.PartPath()), "Truncated download was accepted");
                    else {
                        Check(!failed && File.ReadAllBytes(j.Target).SequenceEqual(bytes), "Bytes mismatch");
                        Check(!File.Exists(j.PartPath()), "Partial left behind");
                        Transfer.Run(j, CancellationToken.None, delegate {}); // Crash recovery after final rename.
                    }
                    Console.WriteLine("PASS " + scenario);
                } finally { listener.Stop(); }
            }
            Check(Directory.GetFiles(folder, "*.mp4").Length == 5, "Name collision");
            Check(App.SafeName("CON.txt") == "_CON.txt", "Reserved filename");
            Console.WriteLine("PASS collision, reserved filename and persistent queue");
            return 0;
        }
    }
}
