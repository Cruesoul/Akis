using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Akis {
    static class PostVideo {
        sealed class Media {
            public string url { get; set; }
            public string id { get; set; }
            public double? duration { get; set; }
            public int? height { get; set; }
        }
        internal static object Resolve(string post, bool facebook) {
            string pattern=facebook ? @"\Ahttps://www\.facebook\.com/(?:reel/[0-9]{1,20}|watch/\?v=[0-9]{1,20})\z" :
                @"\Ahttps://x\.com/[A-Za-z0-9_]{1,15}/status/[0-9]{1,20}(?:/video/[1-4])?\z";
            if (post == null || !Regex.IsMatch(post,pattern))throw new IOException("Gönderi adresi geçersiz.");
            var exe = Path.Combine(Path.GetDirectoryName(App.Exe), "youtube-tools", "yt-dlp.exe");
            var start = new ProcessStartInfo(exe, "--ignore-config --no-plugin-dirs --no-cache-dir --no-playlist --no-warnings --simulate " +
                "--socket-timeout 7 --extractor-retries 0 --retries 0 --encoding utf-8 -f \"best[protocol=https][ext=mp4]\" " +
                "--print \"%(.{url,id,duration,height})j\" -- " + post) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, StandardOutputEncoding=Encoding.UTF8
            };
            using (var process=Process.Start(start)) {
                var output=process.StandardOutput.ReadToEndAsync();
                if(!process.WaitForExit(24000)){
                    using(var kill=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),
                        "/PID "+process.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true}))kill.WaitForExit();
                    throw new IOException("Gönderi zamanında yanıt vermedi.");
                }
                if(process.ExitCode!=0)throw new IOException("Gönderinin video adresi alınamadı.");
                var media=new JavaScriptSerializer().Deserialize<Media>(output.GetAwaiter().GetResult().Trim());
                Uri uri;
                if(media==null || !Uri.TryCreate(media.url,UriKind.Absolute,out uri) || uri.Scheme!="https" ||
                    (facebook ? !uri.Host.EndsWith(".fbcdn.net",StringComparison.OrdinalIgnoreCase) : uri.Host!="video.twimg.com") || uri.UserInfo.Length!=0 || !uri.IsDefaultPort ||
                    !uri.AbsolutePath.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Gönderi için doğrudan MP4 bulunamadı.");
                return new {ok=true,url=uri.AbsoluteUri,id=media.id,duration=media.duration,height=media.height};
            }
        }
    }
}
