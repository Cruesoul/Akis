using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Akis {
    public class Request {
        public long expectedBytes { get; set; }
        public string quality { get; set; }
        public string action { get; set; }
        public string url { get; set; }
        public string audioUrl { get; set; }
        public string videoList { get; set; }
        public string audioList { get; set; }
        public double? duration { get; set; }
        public string name { get; set; }
        public string kind { get; set; }
        public string source { get; set; }
        public string id { get; set; }
        public string[] ids { get; set; }
        public int size { get; set; }
        public string data { get; set; }
    }
    public class Job {
        public volatile int FileRate = -1;
        public string Quality;
        public long Started, Finished, ExpectedBytes;
        public int Attempts;
        public bool VerifyRenewal;
        public List<string> History = new List<string>();
        public string Id, Url, AudioUrl, VideoList, AudioList, Name, Kind, Source, State, Error, Folder, Target, Validator;
        public long Created, Priority, RetryAt, Total = -1;
        public int Retries;
        public double Duration;
        public bool Ready, UseCurl;
        public string PartPath() { return Path.Combine(Folder, ".akis-" + Id + (Kind == "hls" ? ".part.mkv" : ".part")); }
    }
    public class Options {
        public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Akış");
        public int Concurrent=1;
        public bool Segmented, WatchClipboard;
        public string Theme = "Performans";
        public bool Paused, Quiet;
        public int SpeedLimit, StartMinute = 120, EndMinute = 420;
        public bool Schedule, SortFolders;
        public string Rules = "Videolar=mp4,mkv,webm,mov,avi\nArşivler=zip,rar,7z,tar,gz\nMüzik=m4a,mp3,opus,flac,ogg\nBelgeler=pdf,docx,xlsx";
    }
    static class App {
        internal const string Host = "com.akis.downloads";
        internal const string Extension = "pfkgocoljajnbkpdennhpiefmfhemhck";
        internal const string MutexName = @"Local\Akis.Queue.9C3AE09B";
        internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AkisIndirme");
        internal static readonly string Jobs = Path.Combine(Root, "queue");
        internal static readonly string Config = Path.Combine(Root, "settings.json");
        internal static readonly string Exe = Assembly.GetExecutingAssembly().Location;
        internal static T Read<T>(string path) {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var reader = new StreamReader(f)) return new JavaScriptSerializer().Deserialize<T>(reader.ReadToEnd());
        }
        internal static void Write(string path, object value) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                byte[] data = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value));
                using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { f.Write(data, 0, data.Length); f.Flush(true); }
                if (!MoveFileEx(temp, path, 0x1 | 0x8))
                    throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, SetLastError=true)]
        internal static extern bool MoveFileEx(string existing, string replacement, int flags);
        internal static void Save(Job job) { lock (job) Write(Path.Combine(Jobs, job.Id + ".json"), job); }
        internal static Options Settings() { return File.Exists(Config) ? Read<Options>(Config) : new Options(); }
        internal static string SafeName(string name) {
            name = Regex.Replace(name ?? "", @"[\\/:*?""<>|\x00-\x1f]", "_").Trim().TrimEnd('.');
            if (name.Length > 140) name = name.Substring(0, 140).TrimEnd(' ', '.');
            if (name.Length == 0) name = "indirme";
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])(\s*\.|$)", RegexOptions.IgnoreCase)) name = "_" + name;
            return name;
        }
        internal static Job Add(Request request) {
            bool duplicate;
            return Add(request, out duplicate);
        }
        internal static Job Add(Request request, out bool duplicate, bool repeatCompleted = false, string overrideFolder = null, int fileRate = -1) {
            duplicate = false;
            Uri uri;
            if (request.url == null || request.url.Length > 32768 || !Uri.TryCreate(request.url.Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") || uri.UserInfo.Length != 0) throw new Exception("Geçerli bir HTTP veya HTTPS bağlantısı girin.");
            string videoId = YouTube.VideoId(uri);
            if (!YouTube.ValidFormat(request.quality) || (request.quality != null && videoId == null)) throw new IOException("Video kalitesi geçersiz.");
            if (videoId != null) uri = new Uri("https://www.youtube.com/watch?v=" + videoId);
            if (request.kind == "ytpage" && videoId == null) throw new IOException("YouTube video adresi geçersiz.");
            bool hls = request.kind == "hls" || uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
            bool facebook = request.kind == "fbmp4" && uri.Scheme == "https" && uri.Host.EndsWith(".fbcdn.net", StringComparison.OrdinalIgnoreCase);
            bool youtube = request.kind == "ytmedia" && uri.Scheme == "https" && uri.Host.EndsWith(".googlevideo.com", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath == "/videoplayback";
            Uri audio = null;
            if (request.audioUrl != null && (!(hls || facebook || youtube) || request.audioUrl.Length > 32768 ||
                !Uri.TryCreate(request.audioUrl, UriKind.Absolute, out audio) || audio.Scheme != "https" ||
                (facebook ? !audio.Host.EndsWith(".fbcdn.net", StringComparison.OrdinalIgnoreCase) : youtube ?
                 !audio.Host.EndsWith(".googlevideo.com", StringComparison.OrdinalIgnoreCase) || audio.AbsolutePath != "/videoplayback" : audio.Host != uri.Host) ||
                audio.UserInfo.Length != 0)) throw new Exception("Geçersiz ses kaynağı.");
            string name = SafeName(String.IsNullOrWhiteSpace(request.name) ? Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath)) : request.name);
            if (videoId != null) name = SafeName(String.IsNullOrWhiteSpace(request.name) ? "YouTube-" + videoId : Path.GetFileNameWithoutExtension(name)) + ".mkv";
            if (hls || youtube) name = SafeName(Path.GetFileNameWithoutExtension(name)) + ".mkv";
            if (request.videoList != null || request.audioList != null) {
                if (!hls || (request.audioList != null && audio == null)) throw new IOException("Geçersiz yayın listesi.");
                PlaylistInputs.Validate(request.videoList); PlaylistInputs.Validate(request.audioList);
            }
            string id = request.id ?? Guid.NewGuid().ToString("N");
            if (!Regex.IsMatch(id, @"\A[a-f0-9]{32}\z")) throw new Exception("Geçersiz kayıt numarası.");
            if (videoId != null && request.quality == "audio") name = Path.ChangeExtension(name, ".m4a");
            Job job = new Job { FileRate = fileRate, ExpectedBytes = Math.Max(0, request.expectedBytes), Quality = request.quality, Id = id, Url = uri.AbsoluteUri, AudioUrl = audio == null ? null : audio.AbsoluteUri, Name = name, Kind = videoId != null ? "ytpage" : hls ? "hls" : facebook ? "fbmp4" : youtube ? "ytmedia" : "file",
                VideoList = request.videoList, AudioList = request.audioList, Duration = request.duration.GetValueOrDefault(),
                Source = request.source == "video" ? "Video" : request.source == "manual" ? "Elle" : "Tarayıcı", State = "queued",
                Folder = overrideFolder ?? QueueTools.Folder(Settings(), name), Created = DateTime.UtcNow.Ticks };
            using (var gate = new Mutex(false, MutexName + ".Add")) {
                try { gate.WaitOne(); } catch (AbandonedMutexException) { }
                try {
                    Directory.CreateDirectory(Jobs);
                    foreach (string path in Directory.EnumerateFiles(Jobs, "*.json")) {
                        Job existing;
                        try { existing = Read<Job>(path); } catch (FileNotFoundException) { continue; }
                        if (existing.Created >= job.Created) job.Created = existing.Created + 1;
                        if (existing.Id == id || (existing.Url == job.Url && existing.Quality == job.Quality && existing.AudioUrl == job.AudioUrl && existing.Kind == job.Kind &&
                            existing.VideoList == job.VideoList && existing.AudioList == job.AudioList &&
                            existing.State != "error" && (existing.State != "done" || (!repeatCompleted && File.Exists(existing.Target))))) {
                            duplicate = true; return existing;
                        }
                    }
                    Save(job); return job;
                } finally { gate.ReleaseMutex(); }
            }
        }
        internal static void Register() {
            string manifest = Path.Combine(Root, Host + ".json");
            Write(manifest, new { name = Host, description = "Akis indirme yoneticisi", path = Exe, type = "stdio",
                allowed_origins = new [] { "chrome-extension://" + Extension + "/" } });
            foreach (var prefix in new [] { @"Software\Google\Chrome", @"Software\Chromium", @"Software\Opera Software" })
                using (var key = Registry.CurrentUser.CreateSubKey(prefix + @"\NativeMessagingHosts\" + Host)) key.SetValue("", manifest);
        }
        internal static void EnsureWindow(bool quiet) {
            EventWaitHandle reveal;
            if (EventWaitHandle.TryOpenExisting(MutexName + ".Show", out reveal)) {
                using (reveal) { if (!quiet) SignalWindow(reveal); }
            }
            else Process.Start(new ProcessStartInfo(Exe, quiet ? "--background" : "") { UseShellExecute = false });
        }
        internal static Request ReadMessage(BinaryReader input) {
            int size = input.ReadInt32();
            if (size < 2 || size > 2097152) throw new IOException("Geçersiz mesaj boyutu.");
            byte[] bytes = input.ReadBytes(size);
            if (bytes.Length != size) throw new EndOfStreamException();
            return new JavaScriptSerializer().Deserialize<Request>(Encoding.UTF8.GetString(bytes));
        }
        internal static void Reply(BinaryWriter output, object reply) {
            byte[] bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(reply));
            output.Write(bytes.Length); output.Write(bytes); output.Flush();
        }
        static void SaveRecording(Request request, BinaryReader input, BinaryWriter output) {
            if (request.size < 4 || request.size > 256 * 1024 * 1024 ||
                !Regex.IsMatch(request.name ?? "", @"\AYouTube-(reklam|kayit)-[0-9]{10,16}\.webm\z"))
                throw new IOException("Geçersiz WebM kaydı.");
            string folder = QueueTools.Folder(Settings(), request.name);
            Directory.CreateDirectory(folder);
            string part = Path.Combine(folder, ".akis-" + Guid.NewGuid().ToString("N") + ".part");
            try {
                using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    while (file.Length < request.size) {
                        Reply(output, new { ok = true });
                        Request next = ReadMessage(input);
                        if (next.action != "chunk") throw new IOException("Kayıt aktarımı kesildi.");
                        byte[] data = Convert.FromBase64String(next.data ?? "");
                        if (data.Length == 0 || file.Length + data.Length > request.size ||
                            (file.Length == 0 && (data.Length < 4 || data[0] != 0x1a || data[1] != 0x45 || data[2] != 0xdf || data[3] != 0xa3)))
                            throw new IOException("Geçersiz WebM verisi.");
                        file.Write(data, 0, data.Length);
                    }
                    file.Flush(true);
                }
                Transfer.MarkInternetFile(part);
                while (true) {
                    string target = Transfer.AvailableName(folder, request.name);
                    try { File.Move(part, target); break; }
                    catch (IOException) { if (!File.Exists(target) && !Directory.Exists(target)) throw; }
                }
            } finally { if (File.Exists(part)) File.Delete(part); }
        }
        static void Native() {
            using (var input = new BinaryReader(Console.OpenStandardInput()))
            using (var output = new BinaryWriter(Console.OpenStandardOutput())) {
                object reply;
                try {
                    var r = ReadMessage(input);
                    if (r.action == "ping") reply = new { ok = true };
                    else if (r.action == "xvideo" || r.action == "fbvideo") reply = PostVideo.Resolve(r.url,r.action == "fbvideo");
                    else if (r.action == "qualities") reply = new { ok = true, formats = YouTube.Qualities(r.url) };
                    else if (r.action == "sessionFile") { BrowserFile.Receive(r,input,output); EnsureWindow(Settings().Quiet); reply=new {ok=true}; }
                    else if (r.action == "recording") { SaveRecording(r,input,output); reply = new { ok = true }; }
                    else if (r.action == "status" && r.ids != null && r.ids.Length <= 200) {
                        var states = new Dictionary<string,string>();
                        foreach (string id in r.ids) {
                            if (id == null || !Regex.IsMatch(id, @"\A[a-f0-9]{32}\z")) throw new Exception("Geçersiz kayıt numarası.");
                            string file = Path.Combine(Jobs, id + ".json");
                            try { states[id] = Read<Job>(file).State; }
                            catch (FileNotFoundException) { states[id] = "missing"; }
                            catch (DirectoryNotFoundException) { states[id] = "missing"; }
                        }
                        reply = new { ok = true, states = states };
                    } else if (r.action == "add") {
                        bool duplicate;
                        var job = Add(r, out duplicate);
                        if (duplicate) Write(Path.Combine(Root, "selection.json"), job.Id);
                        EnsureWindow(Settings().Quiet);
                        reply = new { ok = true, id = job.Id, duplicate = duplicate, paused = Settings().Paused };
                    } else throw new Exception("Bilinmeyen istek.");
                } catch (Exception e) { reply = new { ok = false, error = e.Message }; }
                Reply(output, reply);
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr window, int command);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int processId);
        internal static void RevealWindow(Form form) {
            form.Show();
            ShowWindow(form.Handle, form.WindowState == FormWindowState.Minimized ? 9 : 5);
            if (!SetForegroundWindow(form.Handle)) {
                form.TopMost = true;
                form.BringToFront();
                form.TopMost = false;
                form.Activate();
            }
        }
        static void SignalWindow(EventWaitHandle reveal) {
            using (var current = Process.GetCurrentProcess())
                foreach (var p in Process.GetProcessesByName(current.ProcessName))
                    using (p) {
                        try {
                            if (p.Id != current.Id && p.SessionId == current.SessionId && p.MainWindowHandle != IntPtr.Zero)
                                AllowSetForegroundWindow(p.Id);
                        } catch (InvalidOperationException) { }
                    }
            reveal.Set();
        }
        [STAThread] static void Main(string[] args) {
            if (args.Length > 0 && args[0] == "chrome-extension://" + Extension + "/") { Native(); return; }
            if (args.Length == 1 && args[0] == "--register") { Register(); return; }
            bool background = args.Length == 1 && args[0] == "--background";
            if (args.Length > 0 && !background) return;
            bool owner;
            using (var reveal = new EventWaitHandle(false, EventResetMode.AutoReset, MutexName + ".Show"))
            using (var mutex = new Mutex(true, MutexName, out owner)) {
                if (!owner) {
                    if (!background) SignalWindow(reveal);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try {
                    Directory.CreateDirectory(Jobs); Register();
                    using (var form = new MainWindow())
                    using (var timer = new System.Windows.Forms.Timer { Interval = 200 }) {
                        if (background) { form.ShowInTaskbar = false; form.Opacity = 0; }
                        form.Shown += delegate { form.BeginInvoke(new Action(delegate {
                            if (background) { form.Hide(); form.ShowInTaskbar = true; form.Opacity = 1; }
                            else RevealWindow(form);
                        })); };
                        timer.Tick += delegate { if (reveal.WaitOne(0)) RevealWindow(form); };
                        timer.Start(); Application.Run(form);
                    }
                }
                catch (Exception e) { MessageBox.Show(e.Message, "Akış", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
