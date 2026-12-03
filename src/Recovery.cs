using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Akis {
    sealed class TemporaryFailure : IOException {
        internal TemporaryFailure(string message) : base(message) { }
    }
    static class Recovery {
        internal static IOException Http(int status) {
            string prefix = "HTTP " + status + " · ";
            if (status == 408 || status == 429 || status >= 500 && status <= 599)
                return new TemporaryFailure(prefix + "Sunucu şu anda yanıt veremiyor.");
            if (status == 401 || status == 403 || status == 404 || status == 410)
                return new IOException(prefix + "Kaynağı tarayıcıda açıp güncel indirme bağlantısını ekleyin.");
            return new IOException(prefix + "Sunucu isteği kabul etmedi. Bağlantıyı kontrol edin.");
        }
        internal static void Failed(Job job, Exception e) {
            bool transient = e is TemporaryFailure;
            for (Exception inner = e; inner != null; inner = inner.InnerException) {
                var web = inner as WebException;
                transient |= inner is SocketException || web != null &&
                    (web.Status == WebExceptionStatus.Timeout || web.Status == WebExceptionStatus.ConnectFailure ||
                     web.Status == WebExceptionStatus.ConnectionClosed || web.Status == WebExceptionStatus.ReceiveFailure ||
                     web.Status == WebExceptionStatus.SendFailure || web.Status == WebExceptionStatus.NameResolutionFailure);
            }
            int code = e.HResult & 65535;
            job.Error = code == 112 || code == 39 ? "Disk dolu. Kayıt sürücüsünde yer açıp yeniden deneyin." :
                e is UnauthorizedAccessException ? "Kayıt klasörüne yazılamadı. Klasörün yazma iznini kontrol edin." :
                transient && !(e is TemporaryFailure) ? "Bağlantı kesildi. İnternet bağlantınızı kontrol edin." : e.Message;
            if (transient && job.Retries < 3) {
                job.RetryAt = DateTime.UtcNow.AddSeconds(15 * (1 << job.Retries)).Ticks;
                job.Retries++; job.State = "queued";
            } else {
                job.State = "error"; job.RetryAt = 0;
                if (transient) job.Error += " Otomatik denemeler bitti. Yeniden dene düğmesini kullanabilirsiniz.";
            }
        }
    }
    sealed class RateLimiter {
        internal static volatile int BytesPerSecond;
        internal static volatile int DefaultTransfers=1;
        readonly Job job;
        internal RateLimiter(Job job) { this.job = job; }
        internal static int Limit(Job job) {
            int rate = job.FileRate;
            int shared=BytesPerSecond;
            return rate>=0?rate:shared<=0?0:Math.Max(1,shared/DefaultTransfers);
        }
        internal int Chunk(int capacity) {
            int rate = Limit(job);
            return rate > 0 ? Math.Max(1, Math.Min(capacity, rate / 4)) : capacity;
        }
        readonly Stopwatch clock = Stopwatch.StartNew();
        internal void Pace(int bytes, CancellationToken token) {
            int limit = Limit(job);
            while (limit > 0) {
                double left = bytes * 1000.0 / limit - clock.Elapsed.TotalMilliseconds;
                if (left <= 0) break;
                if (token.WaitHandle.WaitOne((int)Math.Min(80, Math.Ceiling(left)))) token.ThrowIfCancellationRequested();
                limit = Limit(job);
            }
            clock.Restart();
        }
    }
}
