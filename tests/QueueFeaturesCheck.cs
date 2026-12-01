using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
namespace Akis {
    class QueueFeaturesCheck {
        static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
        [STAThread] static void Main(){
            string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"akis-features-"+Guid.NewGuid().ToString("N"))).FullName;
            foreach(string key in new[]{"Root","Jobs","Config"})
                typeof(App).GetField(key,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,key=="Root"?root:Path.Combine(root,key=="Jobs"?"queue":"settings.json"));
            var options=new Options{Folder=root,Paused=true,Schedule=true,StartMinute=1380,EndMinute=120,SortFolders=true};
            App.Write(App.Config,options);
            var day=DateTime.Today;
            Check(QueueTools.Allowed(options,day.AddHours(23)) && QueueTools.Allowed(options,day.AddHours(1)) && !QueueTools.Allowed(options,day.AddHours(2)),"overnight schedule");
            options.StartMinute=120;options.EndMinute=420;
            Check(QueueTools.Allowed(options,day.AddHours(2)) && !QueueTools.Allowed(options,day.AddHours(7)),"daytime schedule");
            bool shortage=false;try{QueueTools.Space(root,long.MaxValue,0,true);}catch(IOException){shortage=true;}
            Check(shortage,"insufficient disk space");
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            using(var w=new MainWindow()){
                w.Show();Application.DoEvents();
                Check(Directory.Exists(App.Jobs),"first launch with missing queue directory");
                using(var timer=new Timer{Interval=40}){
                    timer.Tick+=delegate{
                        var d=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Bağlantı ekle");if(d==null)return;
                        timer.Stop();d.Controls.OfType<TextBox>().Single().Lines=new[]{"https://example.test/a.zip","https://example.test/b.mp4","https://example.test/a.zip","broken"};
                        var preview=d.Controls.OfType<CheckedListBox>().Single();Check(preview.Items.Count==4 && preview.CheckedItems.Count==2,"batch preview");
                        d.Controls.OfType<Button>().Single(b=>b.Text=="Seçilenleri ekle").PerformClick();
                    };
                    timer.Start();typeof(MainWindow).GetMethod("BatchAdd",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(w,null);
                }
                var grid=(DataGridView)typeof(MainWindow).GetField("grid",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);
                Check(grid.Rows.Count==2,"batch count");grid.SelectAll();
                var list=grid.Rows.Cast<DataGridViewRow>().Select(r=>(Job)r.Tag).ToArray();
                Check(list.Any(j=>j.Folder==Path.Combine(root,"Arşivler")) && list.Any(j=>j.Folder==Path.Combine(root,"Videolar")),"folder rules");
                var method=typeof(MainWindow).GetMethod("BulkState",BindingFlags.NonPublic|BindingFlags.Instance);
                method.Invoke(w,new object[]{true});Check(list.All(j=>j.State=="paused"),"bulk pause");
                method.Invoke(w,new object[]{false});Check(list.All(j=>j.State=="queued"),"bulk resume");
            }
            Console.WriteLine("PASS batch preview, duplicate and invalid links, routing, bulk pause and resume, schedules, space check");
        }
    }
}
