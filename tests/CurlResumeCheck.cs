using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Akis {
    class CurlResumeCheck {
        static void Main(string[] args) {
            string folder = args[0];
            typeof(App).GetField("Jobs", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, folder);
            var job = new Job { Id = Guid.NewGuid().ToString("N"), Folder = folder, Name = "test.msi", Url = args[1], UseCurl = true };
            for (int i = 1; i <= 2; i++) {
                long before = File.Exists(job.PartPath()) ? new FileInfo(job.PartPath()).Length : 0;
                bool first = true;
                using (var stop = new CancellationTokenSource()) {
                    try {
                        Transfer.Run(job, stop.Token, delegate(long bytes, long total) {
                            if (first && bytes != before) throw new Exception("Wrong resume offset");
                            first = false;
                            if (bytes >= before + 1048576) stop.Cancel();
                        });
                        throw new Exception("Expected pause");
                    } catch (OperationCanceledException) {}
                }
                job = App.Read<Job>(Path.Combine(folder, job.Id + ".json"));
                long after = new FileInfo(job.PartPath()).Length;
                if (after < before + 1048576 || job.Total <= after) throw new Exception("Progress lost");
                Console.WriteLine("PASS " + before + " -> " + after + " / " + job.Total);
            }
            using (var actual = File.OpenRead(job.PartPath()))
            using (var expected = File.OpenRead(args[2])) {
                for (long i = 0; i < actual.Length; i++)
                    if (actual.ReadByte() != expected.ReadByte()) throw new Exception("Data mismatch");
            }
            Console.WriteLine("PASS resumed bytes match reference");
        }
    }
}
