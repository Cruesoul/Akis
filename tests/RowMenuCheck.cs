using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Akis {
    class RowMenuCheck {
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        static void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
        static void Click(DataGridView grid, string label) {
            grid.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(x => x.Text == label).PerformClick();
        }
        static void Confirm(string title, Action action, bool yes) {
            using (var timer = new Timer { Interval = 40 }) {
                timer.Tick += delegate {
                    IntPtr hwnd = FindWindow("#32770", title);
                    uint pid; GetWindowThreadProcessId(hwnd, out pid);
                    if (pid != System.Diagnostics.Process.GetCurrentProcess().Id) return;
                    PostMessage(hwnd, 0x111, new IntPtr(yes ? 6 : 7), IntPtr.Zero);
                    timer.Stop();
                };
                timer.Start(); action();
            }
        }
        static Button FindClear(Control parent) {
            foreach(Control c in parent.Controls) {
                if(c is Button && c.Text=="Kuyruğu temizle")return (Button)c;
                var found=FindClear(c);if(found!=null)return found;
            }
            return null;
        }
        [STAThread] static void Main() {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "akis-menu-" + Guid.NewGuid().ToString("N"))).FullName;
            foreach (string key in new[] { "Root", "Jobs", "Config" })
                typeof(App).GetField(key, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null,
                    key == "Root" ? root : Path.Combine(root, key == "Jobs" ? "queue" : "settings.json"));
            App.Write(App.Config, new Options { Folder = root, Paused = true });
            var job = App.Add(new Request { url="https://example.test/file.txt" });
            job.Target=Path.Combine(root, "file (2).txt"); File.WriteAllText(job.Target, "keep"); job.State="done"; App.Save(job);
            Application.EnableVisualStyles();
            using (var form = new MainWindow()) {
                form.Show(); Application.DoEvents();
                var grid = (DataGridView)typeof(MainWindow).GetField("grid", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                Click(grid, "Tekrar indir");
                var repeat = (Job)grid.SelectedRows[0].Tag;
                Check(repeat.Id != job.Id && repeat.Url == job.Url && repeat.State == "queued" && File.Exists(job.Target), "repeat");
                File.WriteAllText(repeat.PartPath(), "partial"); Click(grid, "Listeden sil");
                Check(File.Exists(repeat.PartPath()) && grid.Rows.Count == 1, "list only");
                grid.CurrentCell = grid.Rows[0].Cells[0]; Confirm("Listeden ve klasörden sil",delegate { Click(grid,"Listeden ve klasörden sil"); },false);
                Check(grid.Rows.Count == 1 && File.Exists(job.Target), "decline");
                Confirm("Listeden ve klasörden sil",delegate { Click(grid,"Listeden ve klasörden sil"); },true);
                Check(grid.Rows.Count == 0 && !File.Exists(job.Target) && File.Exists(repeat.PartPath()), "confirmed delete");
                var queued=App.Add(new Request {url="https://example.test/queued.zip"});
                var done=App.Add(new Request {url="https://example.test/keep.zip"});
                done.Target=Path.Combine(root,done.Name);File.WriteAllText(done.Target,"keep");done.State="done";App.Save(done);
                var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                typeof(MainWindow).GetMethod("RefreshQueue",flags).Invoke(form,null);
                grid.SelectAll();
                var speed=(ToolStripMenuItem)grid.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i=>i.Text=="Dosyaya özel hız sınırı");
                speed.DropDownItems.Cast<ToolStripItem>().Single(i=>i.Text=="1 MB/sn").PerformClick();
                Check(grid.Rows.Cast<DataGridViewRow>().All(r=>((Job)r.Tag).FileRate==1048576),"batch rate");
                ((TextBox)typeof(MainWindow).GetField("search",flags).GetValue(form)).Text=done.Name;
                Check(grid.Rows.Cast<DataGridViewRow>().Count(r=>r.Visible)==1,"filter");
                var clear=FindClear(form);
                Confirm("Kuyruğu temizle",clear.PerformClick,false);
                Check(grid.Rows.Count==2,"clear declined");
                Confirm("Kuyruğu temizle",clear.PerformClick,true);
                Check(grid.Rows.Count==0 && File.Exists(done.Target) && !File.Exists(Path.Combine(App.Jobs,queued.Id+".json")),"clear includes hidden, retains file");
            }
            Console.WriteLine("PASS repeat, partial retained, delete declined, exact target deleted");
        }
    }
}
