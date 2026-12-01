using System;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
namespace Akis {
 class ThemeCheck {
  static T Field<T>(MainWindow w,string n){return (T)typeof(MainWindow).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(w);}
  [STAThread] static void Main(){
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"akis-style-"+Guid.NewGuid().ToString("N"))).FullName;
   foreach(string n in new[]{"Root","Jobs","Config"})typeof(App).GetField(n,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,n=="Root"?root:Path.Combine(root,n=="Jobs"?"queue":"settings.json"));
   if(App.Settings().Theme!="Performans")throw new Exception("Fresh install theme");
   App.Write(App.Config,new Options{Folder=root,Paused=true});
   foreach(string n in new[]{"LibreOffice.msi","İstanbul Boğazı.mkv","Eski Reklamlar.m4a"}){var j=App.Add(new Request{url="https://example.test/"+Uri.EscapeDataString(n),name=n});if(n.EndsWith("mkv")){j.State="done";j.Total=59123456;App.Save(j);}}
   Application.EnableVisualStyles();
   using(var w=new MainWindow()){
    w.Show();Application.DoEvents();
    var grid=Field<DataGridView>(w,"grid");grid.CurrentCell=grid.Rows.Cast<DataGridViewRow>().First(r=>((Job)r.Tag).State=="done").Cells[0];
    var limit=(ToolStripMenuItem)grid.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i=>i.Text=="Dosyaya özel hız sınırı");
    limit.DropDownItems.Cast<ToolStripItem>().Single(i=>i.Text=="1 MB/sn").PerformClick();
    if(((Job)grid.CurrentRow.Tag).FileRate!=1048576) throw new Exception("Incorrect MB/sn limit");
    var selected=((Job)grid.CurrentRow.Tag).Id;
    var tray=Field<ContextMenuStrip>(w,"trayMenu");
    var menu=(ToolStripMenuItem)tray.Items.Cast<ToolStripItem>().Single(i=>i.Text=="Tema");
    foreach(var name in new[]{"Performans","Arşiv","Sinema"}){
     menu.DropDownItems.Cast<ToolStripItem>().Single(i=>i.Text==name).PerformClick();Application.DoEvents();
     if(App.Settings().Theme!=name||grid.Rows.Count!=3||((Job)grid.CurrentRow.Tag).Id!=selected||!grid.Visible||grid.Height<75)throw new Exception(name);
     using(var image=new Bitmap(w.ClientSize.Width,w.ClientSize.Height)){w.DrawToBitmap(image,w.ClientRectangle);image.Save(Path.Combine(root,name+".png"));}
     w.Size=w.MinimumSize;Application.DoEvents();if(grid.Height<55||grid.Width<350)throw new Exception("Small "+name);w.Size=new Size(820,404);Application.DoEvents();
    }
   }
   using(var w=new MainWindow()){if(Field<Options>(w,"options").Theme!="Sinema")throw new Exception("Restart");}
   Console.WriteLine("PASS three menu selections, queue selection, compact layout and restart: "+root);
  }
 }
}
