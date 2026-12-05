using System;
using System.IO;
using System.Reflection;

namespace Akis {
    class SecurityAuditCheck {
        static void Reject<T>(string label, Action check) where T : Exception {
            try { check(); }
            catch (T) { Console.WriteLine("PASS " + label); return; }
            throw new Exception("Accepted: " + label);
        }

        static void Main(string[] args) {
            string root = Directory.CreateDirectory(Path.Combine(args[0], Guid.NewGuid().ToString("N"))).FullName;
            foreach (string field in new[] { "Root", "Config", "Jobs" }) {
                string path = field == "Root" ? root : Path.Combine(root, field);
                typeof(App).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, path);
            }
            App.Write(App.Config, new Options { Folder = root, Paused = true });
            Reject<EndOfStreamException>("incomplete native frame", delegate {
                using (var reader = new BinaryReader(new MemoryStream(new byte[] { 4, 0, 0, 0, 32 }))) App.ReadMessage(reader);
            });
            Reject<IOException>("empty native frame", delegate {
                using (var reader = new BinaryReader(new MemoryStream(new byte[4]))) App.ReadMessage(reader);
            });
            Reject<IOException>("unfinished playlist", delegate { PlaylistInputs.Validate("#EXTM3U\n"); });
            Reject<IOException>("relative segment", delegate { PlaylistInputs.Validate("#EXTM3U\nclip.ts\n#EXT-X-ENDLIST"); });
            Reject<IOException>("unrecognized quality", delegate {
                App.Add(new Request { url = "https://example.invalid/clip", quality = "two choices" });
            });
            if (Directory.Exists(App.Jobs) && Directory.GetFiles(App.Jobs).Length != 0)
                throw new Exception("Rejected request persisted");
            var job = App.Add(new Request { url = "https://example.invalid/file?ticket=AUDIT_FIXTURE_27" });
            string json = File.ReadAllText(Path.Combine(App.Jobs, job.Id + ".json"));
            Console.WriteLine("OBS cleartext fixture in queue = " + json.Contains("AUDIT_FIXTURE_27"));
            string part = Path.Combine(root, "sample.part"), target = Path.Combine(root, "sample.bin");
            File.WriteAllText(part, "audit");
            Transfer.MarkInternetFile(part);
            File.Move(part, target);
            Console.WriteLine("MOTW_FILE " + target);
        }
    }
}
