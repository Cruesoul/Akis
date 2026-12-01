using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Akis {
    // FFmpeg reads the browser's short-lived VOD playlists on loopback.
    // Segment transfers still go directly from FFmpeg to their original HTTP(S) URLs.
    sealed class PlaylistInputs : IDisposable {
        readonly TcpListener listener;
        readonly Thread thread;
        readonly string prefix = "/" + Guid.NewGuid().ToString("N") + "/";
        readonly byte[] video, audio;
        volatile bool closing;
        public readonly string VideoUrl, AudioUrl;

        public static void Validate(string list) {
            if (list == null) return;
            if (list.Length > 524288 || !list.StartsWith("#EXTM3U\n") || !list.TrimEnd().EndsWith("#EXT-X-ENDLIST"))
                throw new IOException("Eksik yayın listesi.");
            foreach (string line in list.Split('\n')) {
                if (line.Length == 0) continue;
                if (!line.StartsWith("#")) { ValidateUri(line); continue; }
                if (line.StartsWith("#EXT-X-MAP:")) {
                    var match = Regex.Match(line, "^#EXT-X-MAP:URI=\"([^\"]+)\"(?:,BYTERANGE=\"[0-9@]+\")?$");
                    if (!match.Success) throw new IOException("Geçersiz başlangıç parçası.");
                    ValidateUri(match.Groups[1].Value);
                } else if (!Regex.IsMatch(line, @"^(?:#EXTM3U$|#EXTINF:|#EXT-X-(?:VERSION:|TARGETDURATION:|MEDIA-SEQUENCE:|DISCONTINUITY$|DISCONTINUITY-SEQUENCE:|BYTERANGE:|ENDLIST$|PLAYLIST-TYPE:|INDEPENDENT-SEGMENTS$))"))
                    throw new IOException("Desteklenmeyen yayın etiketi.");
            }
        }
        static void ValidateUri(string value) {
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute,out uri) || (uri.Scheme != "http" && uri.Scheme != "https") || uri.UserInfo.Length != 0)
                throw new IOException("Geçersiz medya parçası adresi.");
        }
        public PlaylistInputs(Job j) {
            VideoUrl = j.Url; AudioUrl = j.AudioUrl;
            if (j.VideoList == null && j.AudioList == null) return;
            Validate(j.VideoList); Validate(j.AudioList);
            video = j.VideoList == null ? null : Encoding.UTF8.GetBytes(j.VideoList);
            audio = j.AudioList == null ? null : Encoding.UTF8.GetBytes(j.AudioList);
            listener = new TcpListener(IPAddress.Loopback,0); listener.Start();
            string root = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + prefix;
            if (video != null) VideoUrl = root + "video.m3u8";
            if (audio != null) AudioUrl = root + "audio.m3u8";
            thread = new Thread(Serve) { IsBackground = true }; thread.Start();
        }
        void Serve() {
            while (!closing) {
                try {
                    using (var client = listener.AcceptTcpClient())
                    using (var stream = client.GetStream()) {
                        client.ReceiveTimeout = client.SendTimeout = 2000;
                        // Only the request line is needed. Never buffer an unbounded header.
                        var line = new StringBuilder();
                        for (int i = 0; i < 512; i++) {
                            int ch = stream.ReadByte(); if (ch < 0 || ch == 10) break;
                            if (ch != 13) line.Append((char)ch);
                        }
                        string[] parts = line.ToString().Split(' ');
                        // Drain headers before closing the socket so Windows sends a FIN, not a reset.
                        bool emptyLine = true, complete = false;
                        for (int i = 0; i < 16384; i++) {
                            int ch = stream.ReadByte();
                            if (ch < 0) break;
                            if (ch == 10 && emptyLine) { complete = true; break; }
                            if (ch != 13) emptyLine = ch == 10;
                        }
                        byte[] body = null;
                        if (complete && parts.Length == 3 && parts[0] == "GET") {
                            if (parts[1] == prefix + "video.m3u8") body = video;
                            if (parts[1] == prefix + "audio.m3u8") body = audio;
                        }
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 " + (body == null ? "404 Not Found" : "200 OK") +
                            "\r\nConnection: close\r\nContent-Type: application/vnd.apple.mpegurl\r\nContent-Length: " + (body == null ? 0 : body.Length) + "\r\n\r\n");
                        stream.Write(header,0,header.Length); if (body != null) stream.Write(body,0,body.Length);
                    }
                } catch (IOException) {} catch (SocketException) { if (closing) return; }
                catch (ObjectDisposedException) { return; }
            }
        }
        public void Dispose() {
            if (listener == null) return;
            closing = true; listener.Stop(); thread.Join();
        }
    }
}
