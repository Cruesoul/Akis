using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Akis {
    static class YouTube {
        internal static string VideoId(Uri uri) {
            if (uri.Scheme != "https" || !uri.IsDefaultPort) return null;
            string id;
            if (uri.Host == "youtu.be") id = uri.AbsolutePath.TrimStart('/');
            else if (uri.Host == "www.youtube.com" || uri.Host == "youtube.com" || uri.Host == "m.youtube.com") {
                if (uri.AbsolutePath == "/watch") id = Regex.Match(uri.Query, @"[?&]v=([^&]*)").Groups[1].Value;
                else if (uri.AbsolutePath.StartsWith("/shorts/")) id = uri.AbsolutePath.Substring(8);
                else return null;
            } else return null;
            return Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z") ? id : null;
        }
        internal sealed class Format {
            public string format_id { get; set; }
            public int? width { get; set; }
            public int? height { get; set; }
            public string acodec { get; set; }
            public string vcodec { get; set; }
            public bool? has_drm { get; set; }
            public long? filesize { get; set; }
            public double? filesize_approx { get; set; }
            public long Bytes { get { return filesize ?? (long)(filesize_approx ?? 0); } }
        }
        internal static bool ValidFormat(string value) {
            return value == null || Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{1,40}(?:\+[A-Za-z0-9_-]{1,40})?\z");
        }
        const string FormatFields = ".:.{format_id,width,height,acodec,vcodec,has_drm,filesize,filesize_approx}";
        internal static object Qualities(string url) {
            Uri uri;
            string id = Uri.TryCreate(url, UriKind.Absolute, out uri) ? VideoId(uri) : null;
            if (id == null) throw new IOException("YouTube video adresi geçersiz.");
            string tools = Path.Combine(Path.GetDirectoryName(App.Exe), "youtube-tools");
            var info = new ProcessStartInfo(Path.Combine(tools, "yt-dlp.exe"), "--ignore-config --no-plugin-dirs --no-playlist --no-warnings " +
                "--socket-timeout 12 --extractor-retries 1 --js-runtimes \"node:" + Path.Combine(tools,"node.exe") +
                "\" -S res,fps --simulate --print \"%(formats" + FormatFields + ")j\" -- https://www.youtube.com/watch?v=" + id) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(info)) {
                string data = process.StandardOutput.ReadToEnd(); process.WaitForExit();
                if (process.ExitCode != 0) throw new IOException("Çözünürlükler alınamadı.");
                var formats = new JavaScriptSerializer().Deserialize<Format[]>(data)
                    .Where(f => f.has_drm != true && f.format_id != null && ValidFormat(f.format_id)).ToList();
                var audio = formats.LastOrDefault(f => f.vcodec == "none" && !String.IsNullOrEmpty(f.acodec) && f.acodec != "none");
                return formats.Where(f => f.height > 0 && f.width > 0 && f.vcodec != null && f.vcodec != "none" &&
                    (f.acodec != "none" || audio != null)).GroupBy(f => Math.Min(f.height.Value, f.width.Value))
                    .OrderByDescending(g => g.Key).Select(g => {
                        var v = g.Last(); var a = v.acodec == "none" ? audio : null;
                        return new { quality = v.format_id + (a == null ? "" : "+" + a.format_id), resolution = g.Key,
                            bytes = v.Bytes > 0 && (a == null || a.Bytes > 0) ? v.Bytes + (a == null ? 0 : a.Bytes) : 0 };
                    }).ToArray();
            }
        }
        internal static string Stage(Job j) { return Path.Combine(j.Folder, ".akis-yt-" + j.Id); }
        internal static void ClearStage(string stage) {
            if (!Directory.Exists(stage)) return;
            if ((File.GetAttributes(stage) & FileAttributes.ReparsePoint) != 0) throw new IOException("Geçersiz geçici klasör.");
            foreach (string file in Directory.GetFiles(stage, "media.*")) File.Delete(file);
            Directory.Delete(stage);
        }
        internal static void Download(Job job, CancellationToken token, Action<long,long> progress, Action<string> phase) {
            string id = VideoId(new Uri(job.Url));
            if (id == null) throw new IOException("Geçerli bir YouTube video bağlantısı girin.");
            string app = Path.GetDirectoryName(App.Exe), tools = Path.Combine(app, "youtube-tools");
            string stage = Stage(job);
            Directory.CreateDirectory(stage);
            if ((File.GetAttributes(stage) & FileAttributes.ReparsePoint) != 0) throw new IOException("Geçersiz geçici klasör.");
            if (!ValidFormat(job.Quality)) throw new IOException("Video kalitesi geçersiz.");
            bool audioOnly = job.Quality == "audio";
            while (true) {
                token.ThrowIfCancellationRequested();
                // The global setting historically applies to direct file downloads only.
                int rate = Math.Max(0, job.FileRate);
                // Merging can be interrupted. Rebuild the container from the retained original tracks.
                foreach (string merged in Directory.GetFiles(stage, "media.*.mkv")) File.Delete(merged);
                var info = new ProcessStartInfo(Path.Combine(tools, "yt-dlp.exe"),
                    (rate > 0 ? "--limit-rate " + rate + " " : "") +
                    "--ignore-config --no-plugin-dirs --no-playlist --no-cache-dir --encoding utf-8 --newline --progress --no-simulate " +
                    "--match-filters \"!is_live & !is_upcoming\" --socket-timeout 20 --retries 2 --fragment-retries 2 " +
                    "--js-runtimes \"node:" + Path.Combine(tools, "node.exe") + "\" --ffmpeg-location \"" + app + "\" " +
                    "--continue --keep-video -S res,fps -f \"" + (audioOnly ? "ba[ext=m4a]/ba" : job.Quality ?? "bv*+ba/b") + "\" " + (audioOnly ? "" : "--merge-output-format mkv --remux-video mkv ") +
                    "--print \"after_move:OUTPUT %(filepath)s\" --print \"before_dl:TITLE %(title)s\" --print \"before_dl:PLAN %(requested_formats" + FormatFields + ")j\" --progress-template \"postprocess:MERGE %(info.id)s\" --print \"post_process:MERGE %(id)s\" --progress-template \"download:BYTES %(info.format_id)s %(progress.downloaded_bytes)s %(progress.total_bytes)s %(progress.status)s\" " +
                    "-o media.%(format_id)s.%(ext)s -- https://www.youtube.com/watch?v=" + id) {
                    WorkingDirectory = stage, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                string title = null, failure = null, resultPath = null;
                Exception spaceError = null; bool spaceChecked = false;
                Format[] tracks = null;
                using (var process = new Process { StartInfo = info }) {
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                        if (e.Data == null) return;
                        if (e.Data.StartsWith("OUTPUT ")) resultPath = e.Data.Substring(7);
                        if (e.Data.StartsWith("TITLE ")) title = e.Data.Substring(6);
                        if (e.Data.StartsWith("PLAN [")) tracks = new JavaScriptSerializer().Deserialize<Format[]>(e.Data.Substring(5));
                        if (e.Data.StartsWith("MERGE ")) phase(audioOnly ? "Kaydediliyor" : "Birleştiriliyor");
                        if (!e.Data.StartsWith("BYTES ")) return;
                        var fields = e.Data.Split(' '); long bytes, total;
                        if (fields.Length != 5 || !long.TryParse(fields[2], out bytes)) return;
                        if (!long.TryParse(fields[3], out total)) total = -1;
                        int index = tracks == null ? -1 : Array.FindIndex(tracks, f => f.format_id == fields[1]);
                        phase(audioOnly || index >= 0 && tracks[index].vcodec == "none" ? "Ses indiriliyor" : "Görüntü indiriliyor");
                        if (index >= 0) {
                            if (total > 0) tracks[index].filesize = total;
                            bytes += tracks.Take(index).Sum(f => f.Bytes);
                            total = tracks.All(f => f.Bytes > 0) ? tracks.Sum(f => f.Bytes) : -1;
                        }
                        if (!spaceChecked && total > 0) {
                            try { QueueTools.Space(stage, total, bytes, !audioOnly); }
                            catch (IOException ex) { Interlocked.Exchange(ref spaceError, ex); }
                            spaceChecked = true;
                        }
                        progress(bytes, total);
                        if (fields[4] == "finished" && (tracks == null || index == tracks.Length - 1)) phase(audioOnly ? "Kaydediliyor" : "Birleştiriliyor");
                    };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                        if (e.Data != null && e.Data.StartsWith("ERROR:")) failure = e.Data;
                    };
                    token.ThrowIfCancellationRequested();
                    process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
                    bool restartForRate = false;
                    while (!process.WaitForExit(200)) {
                        if (!token.IsCancellationRequested && Interlocked.CompareExchange(ref spaceError, null, null) == null && rate == Math.Max(0, job.FileRate)) continue;
                        restartForRate = !token.IsCancellationRequested && spaceError == null;
                        using (var kill = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                            "/PID " + process.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true })) kill.WaitForExit();
                        process.WaitForExit(); token.ThrowIfCancellationRequested(); if (spaceError != null) throw spaceError;
                    }
                    process.WaitForExit(); token.ThrowIfCancellationRequested(); if (spaceError != null) throw spaceError;
                    if (restartForRate) continue;
                    if (process.ExitCode != 0) {
                        if (Regex.IsMatch(failure ?? "", "timed out|connection reset|temporarily unavailable", RegexOptions.IgnoreCase))
                            throw new TemporaryFailure("YouTube bağlantısı kesildi.");
                        throw new IOException("YouTube videosu alınamadı. " + Regex.Replace(failure ?? "Kaynağın herkese açık olduğunu kontrol edin.", @"https?://\S+", "[adres]"));
                    }
                }
                string output = resultPath == null ? null : Path.GetFullPath(Path.Combine(stage,resultPath));
                if (output != null && !String.Equals(Path.GetDirectoryName(output), Path.GetFullPath(stage), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Geçersiz çıktı konumu.");
                if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new IOException("Tamamlanmış video bulunamadı. Canlı veya yaklaşan yayınlar desteklenmiyor.");
                if (!String.IsNullOrWhiteSpace(title)) job.Name = App.SafeName(title) + Path.GetExtension(output);
                if (File.Exists(job.PartPath())) File.Delete(job.PartPath());
                File.Move(output, job.PartPath());
                ClearStage(stage);
                return;
            }
        }
    }
}
