using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;

namespace Akis {
    static class Transfer {
        internal static string AvailableName(string folder, string name) {
            string path = Path.Combine(folder, name);
            for (int n = 2; File.Exists(path) || Directory.Exists(path); n++)
                path = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
            return path;
        }
        internal static void Run(Job j, CancellationToken token, Action<long,long> progress) {
            RunWithProgress(j, token, progress, null);
        }
        internal static void RunWithProgress(Job j, CancellationToken token, Action<long,long> progress, Action<double> mediaProgress, Action<string> phase = null) {
            Directory.CreateDirectory(j.Folder);
            if (!j.Ready) {
                long retained = File.Exists(j.PartPath()) ? new FileInfo(j.PartPath()).Length : 0;
                if(j.Kind=="ytpage" && Directory.Exists(YouTube.Stage(j))) retained=Array.ConvertAll(Directory.GetFiles(YouTube.Stage(j),"media.*"), f=>new FileInfo(f).Length).Sum();
                QueueTools.Space(j.Folder, j.ExpectedBytes, retained, j.Kind == "ytpage" && j.Quality != "audio");
                if (j.Kind == "ytpage") YouTube.Download(j, token, progress, phase ?? delegate {});
                else if (j.Kind == "hls" || j.Kind == "fbmp4" || j.Kind == "ytmedia") StreamVideo(j, token, progress, mediaProgress);
                else if (j.UseCurl) DownloadWithCurl(j, token, progress);
                else {
                    try { DownloadFile(j, token, progress); }
                    catch (WebException e) {
                        token.ThrowIfCancellationRequested();
                        if (j.VerifyRenewal || e.Status != WebExceptionStatus.ReceiveFailure && e.Status != WebExceptionStatus.SendFailure &&
                            e.Status != WebExceptionStatus.ConnectionClosed && e.Status != WebExceptionStatus.KeepAliveFailure &&
                            e.Status != WebExceptionStatus.SecureChannelFailure) throw;
                        DownloadWithCurl(j, token, progress);
                    }
                }
                MarkInternetFile(j.PartPath());
                j.Ready = true;
                j.Target = AvailableName(j.Folder, j.Name);
                App.Save(j);
            }
            // Recover the short interval between moving the file and saving its final state.
            if (!File.Exists(j.PartPath()) && File.Exists(j.Target)) return;
            while (true) {
                try { File.Move(j.PartPath(), j.Target); break; }
                catch (IOException) {
                    if (!File.Exists(j.PartPath()) || (!File.Exists(j.Target) && !Directory.Exists(j.Target))) throw;
                    j.Target = AvailableName(j.Folder, j.Name); App.Save(j);
                }
            }
        }
        internal static void DownloadWithCurl(Job j, CancellationToken token, Action<long,long> progress) {
            string curl = Path.Combine(Environment.SystemDirectory, "curl.exe");
            if (!File.Exists(curl)) throw new IOException("Sunucuyla bağlantı kapandı. İkinci aktarım için Windows curl.exe bulunamadı.");
            string part = j.PartPath();
            long offset = File.Exists(part) ? new FileInfo(part).Length : 0;
            string headers = part + ".headers";
            j.UseCurl = true; App.Save(j);
            progress(offset, j.Total);
            if (offset > 0 && j.Total == offset && j.Validator != null) return;
            var info = new ProcessStartInfo(curl, "-q --silent --fail --location --globoff --proto =http,https --proto-redir =http,https " +
                "--connect-timeout 30 --speed-time 60 --speed-limit 1 --dump-header \"" + headers + "\" " +
                (offset > 0 ? "--range " + offset + "- " : "") + "--url \"" + new Uri(j.Url).AbsoluteUri + "\"") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
            };
            try {
                using (var process = Process.Start(info))
                using (token.Register(delegate { StopProcess(process); })) {
                    try {
                        var input = process.StandardOutput.BaseStream;
                        byte[] buffer = new byte[81920];
                        var limiter = new RateLimiter(j);
                        int n = input.Read(buffer, 0, limiter.Chunk(buffer.Length));
                        token.ThrowIfCancellationRequested();
                        if (n == 0) process.WaitForExit();
                        var fields = new System.Collections.Specialized.NameValueCollection(StringComparer.OrdinalIgnoreCase);
                        int status = 0;
                        using (var file = new FileStream(headers, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (var reader = new StreamReader(file)) {
                            string line;
                            while ((line = reader.ReadLine()) != null) {
                                if (line.StartsWith("HTTP/")) {
                                    fields.Clear(); int.TryParse(line.Split(' ')[1], out status);
                                } else {
                                    int colon = line.IndexOf(':');
                                    if (colon > 0) fields[line.Substring(0, colon)] = line.Substring(colon + 1).Trim();
                                }
                            }
                        }
                        if (status >= 400) throw Recovery.Http(status);
                        if (n == 0) CheckCurlExit(process);
                        long total;
                        if (!long.TryParse(fields["Content-Length"], out total)) total = -1;
                        string validator = fields["ETag"];
                        if (validator == null || !validator.StartsWith("\"")) validator = fields["Last-Modified"];
                        if (status == 206) {
                            ContentRangeHeaderValue range;
                            if (!ContentRangeHeaderValue.TryParse(fields["Content-Range"], out range) || range.Unit != "bytes" ||
                                range.From != offset || !range.Length.HasValue || range.To != range.Length - 1 ||
                                (offset > 0 && (j.Validator == null || validator != j.Validator || (j.Total >= 0 && range.Length != j.Total))))
                                throw new IOException("Dosya sürümü veya devam aralığı doğrulanamadı. Kısmi dosya korundu.");
                            total = range.Length.Value;
                        } else if (status != 200 || offset > 0) throw new IOException("Sunucu devam isteğini karşılamadı. Kısmi dosya korundu.");
                        if ((fields["Content-Type"] ?? "").StartsWith("text/html", StringComparison.OrdinalIgnoreCase) &&
                            !Regex.IsMatch(j.Name, @"\.html?$", RegexOptions.IgnoreCase)) throw new IOException("Sunucu dosya yerine bir web sayfası döndürdü.");
                        QueueTools.Space(j.Folder, total, offset, false);
                        j.Total = total; j.Validator = validator; App.Save(j);
                        using (var output = new FileStream(part, FileMode.Append, FileAccess.Write, FileShare.Read)) {

                            long count = offset;
                            progress(count, total);
                            while (n > 0) {
                                token.ThrowIfCancellationRequested();
                                limiter.Pace(n, token); output.Write(buffer, 0, n); count += n; progress(count, total);
                                n = input.Read(buffer, 0, limiter.Chunk(buffer.Length));
                            }
                            token.ThrowIfCancellationRequested();
                            process.WaitForExit(); CheckCurlExit(process);
                            if (total >= 0 && count != total) throw new TemporaryFailure("Dosya eksik geldi. Yeniden deneyin.");
                            output.Flush(true);
                        }
                    } finally { StopProcess(process); process.WaitForExit(); }
                }
            } finally { if (File.Exists(headers)) File.Delete(headers); }
        }
        static void StopProcess(Process process) {
            try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) {}
        }
        static void CheckCurlExit(Process process) {
            if (Array.IndexOf(new [] { 5, 6, 7, 18, 28, 52, 55, 56 }, process.ExitCode) >= 0)
                throw new TemporaryFailure("Bağlantı kesildi (curl " + process.ExitCode + ").");
            if (process.ExitCode != 0) throw new IOException("Aktarım başarısız (curl " + process.ExitCode + ").");
        }
        internal static void MarkInternetFile(string path) {
            // NTFS keeps the Internet zone on the final file when the partial file is renamed.
            using (var handle = CreateFile(path + ":Zone.Identifier", 0x40000000, 1, IntPtr.Zero, 2, 0, IntPtr.Zero)) {
                if (handle.IsInvalid) {
                    int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    if (error == 123 || error == 50 || error == 1) return; // Filesystem without alternate streams.
                    throw new Win32Exception(error);
                }
                using (var s = new FileStream(handle, FileAccess.Write)) {
                    var data = System.Text.Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                    s.Write(data, 0, data.Length);
                }
            }
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, SetLastError=true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);
        static string Validator(HttpWebResponse r) {
            string etag = r.Headers["ETag"];
            return etag != null && etag.StartsWith("\"") ? etag : r.Headers["Last-Modified"];
        }
        static void DownloadFile(Job j, CancellationToken token, Action<long,long> progress) {
            string part = j.PartPath();
            long offset = File.Exists(part) && !String.IsNullOrEmpty(j.Validator) ? new FileInfo(part).Length : 0;
            if (j.VerifyRenewal && File.Exists(part) && new FileInfo(part).Length > 0 &&
                (offset == 0 || !j.Validator.StartsWith("\"") || j.Total <= 0))
                throw new IOException("Kısmi dosyanın sürümü doğrulanamıyor. Yeni bağlantıyı ayrı bir indirme olarak ekleyin.");
            bool segmented=App.Settings().Segmented;
            for (int attempt = 0; attempt < 2; attempt++) {
                token.ThrowIfCancellationRequested();
                var req = (HttpWebRequest)WebRequest.Create(j.Url);
                req.UserAgent = "Akis/1.0";
                req.Timeout = 30000; req.ReadWriteTimeout = 45000;
                if (offset > 0) { req.AddRange(offset); req.Headers["If-Range"] = j.Validator; }
                using (token.Register(req.Abort)) {
                    HttpWebResponse res;
                    try { res = (HttpWebResponse)req.GetResponse(); }
                    catch (WebException e) {
                        token.ThrowIfCancellationRequested();
                        using (var failed = e.Response as HttpWebResponse) {
                            if (!j.VerifyRenewal && offset > 0 && failed != null && (int)failed.StatusCode == 416) { offset = 0; continue; }
                            if (failed != null) throw Recovery.Http((int)failed.StatusCode);
                        }
                        throw;
                    }
                    using (res) {
                        string validator = Validator(res);
                        long total = res.ContentLength;
                        if (res.StatusCode == HttpStatusCode.PartialContent) {
                            ContentRangeHeaderValue range;
                            if (!ContentRangeHeaderValue.TryParse(res.Headers["Content-Range"], out range) || range.Unit != "bytes" ||
                                range.From != offset || !range.Length.HasValue || range.To != range.Length - 1 ||
                                (offset > 0 && (j.Validator != validator || j.VerifyRenewal && j.Total != range.Length))) {
                                if (offset > 0 && !j.VerifyRenewal) { offset = 0; continue; }
                                throw new IOException("Sunucu geçersiz bir dosya aralığı döndürdü.");
                            }
                            total = range.Length.Value;
                        } else if (res.StatusCode == HttpStatusCode.OK) {
                            if (j.VerifyRenewal && offset > 0) throw new IOException("Yeni kaynak dosya sürümünü ve devam aralığını doğrulamadı. Kısmi dosya korundu.");
                            offset = 0;
                        }
                        else throw new IOException("Beklenmeyen HTTP yanıtı: " + (int)res.StatusCode);
                        if (res.ContentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) &&
                            !Regex.IsMatch(j.Name, @"\.html?$", RegexOptions.IgnoreCase))
                            throw new IOException("Bağlantı bir web sayfası döndürdü. Doğrudan dosya bağlantısı veya tarayıcı oturumu gerekebilir.");
                        ContentDispositionHeaderValue header;
                        if (ContentDispositionHeaderValue.TryParse(res.Headers["Content-Disposition"], out header)) {
                            string suggested = header.FileNameStar ?? header.FileName;
                            if (!String.IsNullOrWhiteSpace(suggested)) j.Name = App.SafeName(suggested.Trim('"'));
                        }
                        QueueTools.Space(j.Folder, total, offset, false);
                        j.VerifyRenewal = false;
                        if(segmented && Segments.Supported(total,offset,validator,res.Headers["Accept-Ranges"])){
                            var final=res.ResponseUri;
                            res.Close();
                            if(Segments.Download(j,final,offset,total,validator,token,progress))return;
                            segmented=false;
                            offset=new FileInfo(part).Length;
                            attempt=-1;
                            continue;
                        }
                        using (var output = new FileStream(part, offset == 0 ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.Read)) {
                            j.Validator = validator; j.Total = total; App.Save(j);
                            byte[] buffer = new byte[81920];
                            var limiter = new RateLimiter(j);
                            long count = offset;
                            progress(count, total);
                            using (var input = res.GetResponseStream()) {
                                int n;
                                while ((n = input.Read(buffer, 0, limiter.Chunk(buffer.Length))) > 0) {
                                    token.ThrowIfCancellationRequested(); limiter.Pace(n, token); output.Write(buffer, 0, n); count += n; progress(count, total);
                                }
                            }
                            if (total >= 0 && count != total) throw new TemporaryFailure("Dosya eksik geldi. Yeniden deneyin.");
                            output.Flush(true);
                        }
                        return;
                    }
                }
            }
            throw new IOException("Dosya aktarımı başlatılamadı.");
        }
        static void StreamVideo(Job j, CancellationToken token, Action<long,long> progress, Action<double> mediaProgress) {
            using (var lists = new PlaylistInputs(j)) StreamVideo(j, lists, token, progress, mediaProgress);
        }
        static string MediaInput(Job j, string snapshot) {
            string options = j.Kind == "ytmedia" ? "-format_whitelist mov,matroska,webm" : j.Kind == "fbmp4" ? "-f mov" : "-f hls";
            if (j.Kind == "hls" && snapshot != null) {
                bool jpegSegments = false;
                foreach (string line in snapshot.Split('\n')) {
                    if (line.StartsWith("#EXT-X-MAP:")) { jpegSegments = false; break; }
                    if (line.Length == 0 || line[0] == '#') continue;
                    string ext = Path.GetExtension(new Uri(line).AbsolutePath).ToLowerInvariant();
                    if (ext != ".jpg" && ext != ".jpeg") { jpegSegments = false; break; }
                    jpegSegments = true;
                }
                if (jpegSegments) options += " -allowed_segment_extensions jpg,jpeg -extension_picky 0 -format_whitelist hls,mpegts -seg_format_options format_whitelist=mpegts";
            }
            return " -protocol_whitelist http,https,tcp,tls,crypto " + options + " -i \"";
        }
        static void StreamVideo(Job j, PlaylistInputs lists, CancellationToken token, Action<long,long> progress, Action<double> mediaProgress) {
            string local = Path.Combine(Path.GetDirectoryName(App.Exe), "ffmpeg.exe");
            string part = j.PartPath();
            // Both paths are quoted. Windows paths cannot contain quotes and Uri encodes them in URLs.
            bool facebook = j.Kind == "fbmp4";
            var start = new ProcessStartInfo(File.Exists(local) ? local : "ffmpeg.exe",
                "-nostdin -hide_banner -loglevel error -progress pipe:1 -xerror -y" + MediaInput(j,j.VideoList) + new Uri(lists.VideoUrl).AbsoluteUri +
                "\"" + (String.IsNullOrEmpty(lists.AudioUrl) ? " -map 0:v:0 -map 0:a:0?" :
                MediaInput(j,j.AudioList) + new Uri(lists.AudioUrl).AbsoluteUri + "\" -map 0:v:0 -map 1:a:0") +
                " -c copy " + (facebook ? "-movflags +faststart -f mp4" : "-f matroska") + " \"" + part + "\"") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true
            };
            using (var p = new Process { StartInfo = start }) {
                string reason = null; int httpStatus = 0;
                double duration = j.Duration;
                if (duration <= 0 && j.VideoList != null) {
                    foreach (Match m in Regex.Matches(j.VideoList, @"(?m)^#EXTINF:([0-9.]+)")) {
                        double seconds;
                        if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) duration += seconds;
                    }
                }
                p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                    long micros;
                    if (mediaProgress != null && duration > 0 && e.Data != null && e.Data.StartsWith("out_time_us=") &&
                        long.TryParse(e.Data.Substring(12), out micros)) mediaProgress(micros / 1000000.0 / duration);
                };
                p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                    if (e.Data == null) return;
                    var http = Regex.Match(e.Data, @"(?:HTTP error|Server returned|HTTP/\d\.\d)\s+([45]\d\d)",RegexOptions.IgnoreCase);
                    if (http.Success) Interlocked.Exchange(ref httpStatus, int.Parse(http.Groups[1].Value));
                    string message = http.Success ? "Yayın sunucusu HTTP " + http.Groups[1].Value + " döndürdü." : null;
                    if (message == null && Regex.IsMatch(e.Data,@"allowed_(?:segment_)?extensions|mismatches allowed extensions",RegexOptions.IgnoreCase))
                        message = "FFmpeg medya parçasının uzantısını desteklemiyor.";
                    if (message != null) Interlocked.CompareExchange(ref reason, message, null);
                };
                try { p.Start(); } catch (Win32Exception e) {
                    if (e.NativeErrorCode == 2) throw new IOException("HLS için ffmpeg.exe dosyasını Akis.exe yanına koyun veya PATH'e ekleyin.");
                    throw;
                }
                try {
                    p.BeginErrorReadLine(); p.BeginOutputReadLine();
                    while (!p.WaitForExit(250)) {
                        token.ThrowIfCancellationRequested();
                        if (File.Exists(part)) progress(new FileInfo(part).Length, -1);
                    }
                    token.ThrowIfCancellationRequested();
                    p.WaitForExit();
                    if (p.ExitCode != 0 && httpStatus > 0) throw Recovery.Http(httpStatus);
                    if (p.ExitCode != 0 || !File.Exists(part) || new FileInfo(part).Length == 0)
                        throw new IOException(reason ?? "FFmpeg yayın listesini veya medya parçalarını okuyamadı (çıkış kodu " + p.ExitCode + ").");
                } finally { if (!p.HasExited) { p.Kill(); p.WaitForExit(); } }
            }
        }
    }
}
