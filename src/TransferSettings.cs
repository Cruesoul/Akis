using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Akis {
    partial class MainWindow {
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        uint clipboardSequence=GetClipboardSequenceNumber();
        bool clipboardPrompt, updatingEngine;

        void AddTransferSettings(ToolStripItemCollection menu) {
            var parallel=new ToolStripMenuItem("Eşzamanlı indirme sayısı");
            menu.Add(parallel);
            for(int n=1;n<=3;n++) {
                int count=n;
                parallel.DropDownItems.Add(n.ToString(),null,delegate {
                    options.Concurrent=count;App.Write(App.Config,options);RefreshQueue();
                });
            }
            parallel.DropDownOpening+=delegate {
                for(int i=0;i<3;i++)((ToolStripMenuItem)parallel.DropDownItems[i]).Checked=options.Concurrent==i+1;
            };
            var parts=new ToolStripMenuItem("Büyük dosyalarda parçalı indirme");
            var clipboard=new ToolStripMenuItem("Panodaki bağlantıları öner");
            var update=new ToolStripMenuItem("yt-dlp motorunu güncelle");
            menu.Add(parts); menu.Add(clipboard); menu.Add(update);
            ((ContextMenuStrip)parts.Owner).Opening+=delegate {
                parts.Checked=options.Segmented; clipboard.Checked=options.WatchClipboard;
                update.Enabled=!updatingEngine && !running.Keys.Any(j=>j.Kind=="ytpage");
            };
            parts.Click+=delegate {options.Segmented=!options.Segmented;App.Write(App.Config,options);};
            clipboard.Click+=delegate {
                clipboardSequence=GetClipboardSequenceNumber();
                options.WatchClipboard=!options.WatchClipboard;App.Write(App.Config,options);
            };
            update.Click+=delegate {UpdateEngine();};
        }
        void CheckClipboard(){
            if(!options.WatchClipboard || clipboardPrompt || closing)return;
            uint sequence=GetClipboardSequenceNumber();
            if(sequence==clipboardSequence)return;
            string text;
            try {text=Clipboard.GetText();} catch(ExternalException){return;}
            clipboardSequence=sequence;
            Uri url;
            if(text.Length>8192 || !QueueTools.Link(text.Trim(),out url) || !String.IsNullOrEmpty(url.UserInfo) ||
                jobs.Values.Any(j=>j.Url==url.AbsoluteUri))return;
            clipboardPrompt=true;
            try{
                if(MessageBox.Show("Panodaki bağlantı Akış kuyruğuna eklensin mi?\n\n"+url.GetLeftPart(UriPartial.Path),
                    "Akış · "+url.Host,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                    App.Add(new Request {url=url.AbsoluteUri,source="manual"});RefreshQueue();
                }
            }catch(Exception error){MessageBox.Show(error.Message,"Akış");}
            finally{clipboardPrompt=false;}
        }
        async void UpdateEngine(){
            if(updatingEngine || running.Keys.Any(j=>j.Kind=="ytpage"))return;
            updatingEngine=true;
            try{
                string exe=Path.Combine(Path.GetDirectoryName(App.Exe),"youtube-tools","yt-dlp.exe");
                var info=new ProcessStartInfo(exe,"--ignore-config --no-plugin-dirs -U"){
                    WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
                    RedirectStandardOutput=true,RedirectStandardError=true
                };
                string result=await Task.Run(async delegate{
                    using(var p=Process.Start(info)){
                        var output=p.StandardOutput.ReadToEndAsync(); var errors=p.StandardError.ReadToEndAsync();
                        await Task.WhenAll(output,errors);p.WaitForExit();
                        if(p.ExitCode!=0)throw new IOException("Güncelleme başarısız. "+errors.Result.Trim());
                        return output.Result.Trim();
                    }
                });
                if(!IsDisposed)MessageBox.Show(this,result,"yt-dlp güncellemesi");
            }catch(Exception error){if(!IsDisposed)MessageBox.Show(this,error.Message,"yt-dlp güncellemesi");}
            finally{updatingEngine=false;}
        }
    }
}
