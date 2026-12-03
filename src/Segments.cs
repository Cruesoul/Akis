using System;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Akis {
    static class Segments {
        const int Block=2*1024*1024;
        internal static bool Supported(long bytes,long offset,string validator,string ranges){
            return bytes-offset>=2L*Block && validator!=null && validator.StartsWith("\"") &&
                String.Equals(ranges,"bytes",StringComparison.OrdinalIgnoreCase);
        }
        static byte[] Read(Uri url,long start,int count,long total,string tag,CancellationToken token){
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.Timeout=30000;req.ReadWriteTimeout=45000;req.UserAgent="Akis/1.0";
            req.AddRange(start,start+count-1);req.Headers["If-Range"]=tag;
            using(token.Register(req.Abort))
            using(var res=(HttpWebResponse)req.GetResponse()){
                ContentRangeHeaderValue range;
                if(res.StatusCode!=HttpStatusCode.PartialContent || res.Headers["ETag"]!=tag ||
                    !ContentRangeHeaderValue.TryParse(res.Headers["Content-Range"],out range) ||
                    range.Unit!="bytes" || range.From!=start || range.To!=start+count-1 || range.Length!=total)
                    throw new IOException("Sunucu parçalı aktarım için dosya aralığını doğrulamadı.");
                byte[] data=new byte[count];
                using(var input=res.GetResponseStream()){
                    int pos=0;
                    while(pos<count){
                        int n=input.Read(data,pos,count-pos);
                        if(n==0)throw new EndOfStreamException();
                        pos+=n;
                    }
                    if(input.ReadByte()!=-1)throw new IOException("Parça beklenenden uzun.");
                }
                return data;
            }
        }
        // Only contiguous, validated pairs reach the partial file, including on cancellation.
        internal static bool Download(Job job,Uri url,long offset,long total,string tag,CancellationToken token,Action<long,long> progress){
            job.Total=total;job.Validator=tag;App.Save(job);
            var limiter=new RateLimiter(job);
            using(var file=new FileStream(job.PartPath(),offset==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.Read)){
                progress(offset,total);
                while(offset<total){
                    token.ThrowIfCancellationRequested();
                    long start=offset;
                    int first=(int)Math.Min(Block,total-start);
                    int second=(int)Math.Min(Block,total-start-first);
                    var a=Task.Run(()=>Read(url,start,first,total,tag,token));
                    var b=Task.Run(()=>second==0?new byte[0]:Read(url,start+first,second,total,tag,token));
                    try{Task.WaitAll(a,b);}
                    catch(AggregateException){token.ThrowIfCancellationRequested();return false;}
                    foreach(var block in new[]{a.Result,b.Result}){
                        for(int pos=0;pos<block.Length;){
                            token.ThrowIfCancellationRequested();
                            int count=Math.Min(limiter.Chunk(81920),block.Length-pos);
                            limiter.Pace(count,token);file.Write(block,pos,count);pos+=count;offset+=count;
                            progress(offset,total);
                        }
                    }
                }
                file.Flush(true);
                return true;
            }
        }
    }
}
