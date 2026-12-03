using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;

namespace Akis {
    static class QueueTools {
        public static bool Allowed(Options o, DateTime time) {
            int now = time.Hour * 60 + time.Minute;
            return !o.Schedule || (o.StartMinute < o.EndMinute ? now >= o.StartMinute && now < o.EndMinute : now >= o.StartMinute || now < o.EndMinute);
        }
        internal static Dictionary<string,string> ParseRules(string rules) {
            var result = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in (rules ?? "").Split('\n').Select(s => s.Trim()).Where(s=>s.Length>0)) {
                var pair = line.Split('=');
                string folder = pair[0].Trim();
                if (pair.Length != 2 || folder != App.SafeName(folder) || folder == "." || folder == "..")
                    throw new IOException("Kural biçimi: Klasör=mp4,mkv");
                foreach (var item in pair[1].Split(',')) {
                    string ext = item.Trim().TrimStart('.');
                    if (!System.Text.RegularExpressions.Regex.IsMatch(ext, @"^[a-zA-Z0-9]+$") || result.ContainsKey(ext))
                        throw new IOException("Geçersiz veya yinelenen uzantı: " + ext);
                    result.Add(ext, folder);
                }
            }
            return result;
        }
        internal static string Folder(Options o,string name) {
            string folder;
            return o.SortFolders && ParseRules(o.Rules).TryGetValue(Path.GetExtension(name).TrimStart('.'),out folder) ? Path.Combine(o.Folder,folder) : o.Folder;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool GetDiskFreeSpaceEx(string path,out ulong available,out ulong capacity,out ulong free);
        internal static void Space(string dir,long total,long retained,bool merge) {
            if (total <= 0) return;
            ulong bytes=(ulong)Math.Max(0,total-retained)+(merge?(ulong)total:0);
            ulong available,capacity,free;
            if (GetDiskFreeSpaceEx(dir,out available,out capacity,out free) && available<bytes)
                throw new IOException("Kayıt sürücüsünde yeterli alan yok. Gereken boş alan: " + Math.Ceiling(bytes/1048576.0) + " MB.");
        }
        internal static bool Link(string input,out Uri uri) {
            return Uri.TryCreate(input,UriKind.Absolute,out uri) && (uri.Scheme=="https"||uri.Scheme=="http") && uri.UserInfo.Length==0 && input.Length<=32768;
        }
    }
    partial class MainWindow {
        static Form Dialog(string title,int width,int height) {
            return new Form {Text=title,ClientSize=new Size(width,height),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false};
        }
        void BatchAdd() {
            using (var d=Dialog("Bağlantı ekle",620,465)) {
                var label=new Label{Text="Her satıra bir bağlantı yapıştırın",Left=12,Top=10,AutoSize=true};
                var input=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Left=12,Top=32,Width=594,Height=110};
                var list=new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,Left=12,Top=150,Width=594,Height=210};
                var info=new Label{Left=12,Top=367,Width=596,Height=44};
                var links=new Dictionary<int,string>();
                input.TextChanged+=delegate {
                    list.Items.Clear(); links.Clear(); var seen=new HashSet<string>(); int ignored=0;
                    foreach(string text in input.Lines.Select(s=>s.Trim()).Where(s=>s.Length>0)) {
                        Uri uri;
                        if(!QueueTools.Link(text,out uri)){list.Items.Add("Geçersiz · "+text);ignored++;continue;}
                        string id=YouTube.VideoId(uri);
                        string url=id==null?uri.AbsoluteUri:"https://www.youtube.com/watch?v="+id;
                        if(!seen.Add(url)){list.Items.Add("Tekrar · "+text);ignored++;continue;}
                        bool inQueue=jobs.Values.Any(j=>j.Url==url && j.State!="error" && (j.State!="done" || File.Exists(j.Target)));
                        links.Add(list.Items.Count,url);list.Items.Add(inQueue?"Listede · "+text:text,true);
                    }
                    info.Text=links.Count+" geçerli bağlantı · "+ignored+" geçersiz veya tekrar";
                };
                list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){if(!links.ContainsKey(e.Index))e.NewValue=CheckState.Unchecked;};
                string destination=null;
                var folderBtn=ButtonFor("Hedef klasör seç",delegate{using(var f=new FolderBrowserDialog{SelectedPath=destination??options.Folder})
                    if(f.ShowDialog(d)==DialogResult.OK){destination=f.SelectedPath;info.Text="Hedef: "+destination;}});
                var add=ButtonFor("Seçilenleri ekle",delegate{
                    var selected=list.CheckedIndices.Cast<int>().Where(links.ContainsKey).ToArray();
                    if(selected.Length==0){info.Text="En az bir geçerli bağlantı seçin.";return;}
                    int added=0,duplicates=0; Job existing=null;
                    foreach(int i in selected){bool duplicate; var job=App.Add(new Request{url=links[i],source="manual"},out duplicate,false,destination);
                        if(duplicate){duplicates++;existing=job;}else added++;}
                    d.DialogResult=DialogResult.OK;
                    if(selected.Length==1 && existing!=null) BeginInvoke(new Action(delegate{RefreshQueue();Duplicate(existing);}));
                    else if(duplicates>0) MessageBox.Show(d,added+" eklendi · "+duplicates+" zaten listede.","Akış");
                });
                folderBtn.Location=new Point(12,415);add.Location=new Point(460,415);
                d.Controls.AddRange(new Control[]{label,input,list,info,folderBtn,add});d.ShowDialog(this);
            }
            RefreshQueue();
        }
        void QueueSettings() {
            using(var d=Dialog("Klasör kuralları ve zamanlama",490,344)){
                var sort=new CheckBox{Text="Dosya uzantısına göre klasör seç",Checked=options.SortFolders,Left=12,Top=10,Width=440};
                var help=new Label{Text="Her satırda klasör ve uzantılar (örnek: Videolar=mp4,mkv)",Left=12,Top=40,AutoSize=true};
                var rules=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,Text=(options.Rules??"").Replace("\r","").Replace("\n",Environment.NewLine),Left=12,Top=64,Width=460,Height=115};
                var schedule=new CheckBox{Text="Kuyruğu her gün yalnızca bu saatlerde çalıştır",Checked=options.Schedule,Left=12,Top=190,Width=465};
                var start=TimePicker(options.StartMinute,12);
                var end=TimePicker(options.EndMinute,220);
                var dash=new Label{Text="—",Left=175,Top=231,AutoSize=true};
                var save=ButtonFor("Kaydet",delegate{
                    QueueTools.ParseRules(rules.Text);
                    int a=start.Value.Hour*60+start.Value.Minute,b=end.Value.Hour*60+end.Value.Minute;
                    if(schedule.Checked && a==b)throw new IOException("Başlangıç ve bitiş saatleri farklı olmalı.");
                    options.StartMinute=a; options.EndMinute=b; options.Schedule=schedule.Checked; options.SortFolders=sort.Checked;options.Rules=rules.Text;
                    App.Write(App.Config,options);d.DialogResult=DialogResult.OK;
                });
                save.Location=new Point(370,288);d.Controls.AddRange(new Control[]{sort,help,rules,schedule,start,end,dash,save});d.ShowDialog(this);
            }
            RefreshQueue();
        }
        static DateTimePicker TimePicker(int minute,int x){return new DateTimePicker{Left=x,Top=225,Width=140,Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",ShowUpDown=true,Value=DateTime.Today.AddMinutes(minute)};}
        Job[] SelectedJobs(){return grid.SelectedRows.Cast<DataGridViewRow>().Where(r=>r.Visible).Select(r=>r.Tag as Job).Where(j=>j!=null).ToArray();}
        void BulkState(bool pause){
            foreach(var j in SelectedJobs()){
                if(IsRunning(j)){if(pause){running[j].individualPause=true;running[j].stop.Cancel();}continue;}
                if(pause && j.State=="queued") j.State="paused";
                else if(!pause && (j.State=="error"||j.State=="paused")){j.State="queued";j.RetryAt=0;j.Retries=0;j.Error=null;}
                else continue;
                App.Save(j);
            }
            RefreshQueue();
        }
        void BulkRemove(){ RemoveJobs(SelectedJobs(),false,false); }
        void RemoveJobs(Job[] selected,bool clear,bool disk){
            if(selected.Length==0 || confirmingRemoval || (disk && selected.Any(IsRunning)))return;
            int unfinished=selected.Count(j=>j.State!="done");
            string title=disk?"Listeden ve klasörden sil":clear?"Kuyruğu temizle":"Listeden sil";
            confirmingRemoval=true;
            try {
                if(clear || disk || selected.Length>1 || selected.Any(IsRunning)){
                    string message=selected.Length+" kayıt kuyruktan kaldırılsın mı?";
                    if(unfinished>0)message+="\n"+unfinished+" indirme henüz tamamlanmadı.";
                    if(selected.Any(IsRunning))message+=" Etkin indirme durdurulacak.";
                    message+=disk?"\nİndirilen dosyalar ve geçici parçalar kalıcı olarak silinecek.":"\nİndirilen dosyalar ve geçici parçalar diskte kalacak.";
                    if(disk && selected.Length==1)message+="\n"+StoredFile(selected[0]);
                    if(MessageBox.Show(this,message,title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                }
                foreach(var j in selected){
                    if(!jobs.ContainsKey(j.Id))continue;
                    if(IsRunning(j)){running[j].forgetAfterStop=true;running[j].individualPause=true;running[j].stop.Cancel();continue;}
                    if(disk){
                        string path=StoredFile(j);
                        if(j.Kind=="ytpage" && Directory.Exists(YouTube.Stage(j)))YouTube.ClearStage(YouTube.Stage(j));
                        if(File.Exists(path))File.Delete(path);
                    }
                    Forget(j);
                }
            } finally {confirmingRemoval=false;RefreshQueue();}
        }
        void Renew(Job j){
            if(IsRunning(j) || j.Kind!="file" || j.State=="done" || j.Ready)return;
            using(var d=Dialog("İndirme bağlantısını yenile",555,120)){
                var box=new TextBox{Left=12,Top=14,Width=530,Text=j.Url};
                var save=ButtonFor("Yeni bağlantıyla devam et",delegate{
                    Uri uri;if(!QueueTools.Link(box.Text.Trim(),out uri))throw new IOException("Geçerli bir HTTP veya HTTPS bağlantısı girin.");
                    if(IsRunning(j)||j.State=="done"||j.Ready)throw new IOException("Kayıt durumu değişti.");
                    j.VerifyRenewal=File.Exists(j.PartPath()) && new FileInfo(j.PartPath()).Length>0;
                    j.Url=uri.AbsoluteUri;j.UseCurl=false;j.Error=null;j.Retries=0;j.RetryAt=0;j.State="queued";App.Save(j);d.DialogResult=DialogResult.OK;
                });save.Location=new Point(12,56);d.Controls.AddRange(new Control[]{box,save});d.ShowDialog(this);
            }
            RefreshQueue();
        }
        static string When(long ticks){return ticks==0?"—":new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString("g");}
        void Details(Job j){
            using(var d=Dialog("İndirme ayrıntıları",610,345)){
                var lines=new List<string>{j.Name,j.Target??Path.Combine(j.Folder,j.Name),"Boyut: "+(j.Total>=0?SizeText(j.Total):"Bilinmiyor"),
                    "Eklendi: "+When(j.Created),"Başladı: "+When(j.Started),"Bitti: "+When(j.Finished),"Kaydedilen deneme: "+j.Attempts,"","Hata geçmişi"};
                if(j.History!=null)lines.AddRange(j.History);
                if(j.History==null||j.History.Count==0)lines.Add(j.Error??"Kayıtlı hata yok.");
                d.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Lines=lines.ToArray()});d.ShowDialog(this);
            }
        }
    }
}

