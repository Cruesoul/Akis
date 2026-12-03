using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Akis {
    partial class MainWindow : Form {
        static readonly Color Ink = Color.FromArgb(28, 42, 54), Teal = Color.FromArgb(0, 112, 104), Paper = Color.FromArgb(244, 247, 248);
        readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();
        readonly Dictionary<string, DataGridViewRow> rows = new Dictionary<string, DataGridViewRow>();
        sealed class QueueGrid : DataGridView {
            public QueueGrid() { DoubleBuffered = true; }
            protected override void OnMouseDown(MouseEventArgs e) {
                int index = HitTest(e.X, e.Y).RowIndex;
                if (e.Button == MouseButtons.Right && index >= 0 && Rows[index].Selected) return;
                base.OnMouseDown(e);
            }
        }
        readonly DataGridView grid = new QueueGrid();
        bool confirmingRemoval;

        readonly Label summary = new Label(), detail = new Label();
        readonly Button pauseQueue, toggle, remove, folder;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 450 };
        readonly Options options = App.Settings();
        sealed class Activity {
            internal readonly CancellationTokenSource stop=new CancellationTokenSource();
            internal readonly Stopwatch rateClock=new Stopwatch();
            internal bool individualPause, forgetAfterStop;
            internal string remainingTime="", rateText="—";
            internal volatile string transferPhase;
            internal long mediaProgress=-1, received=-1, length=-1, rateBaseline;
            internal double bytesPerSecond;
        }
        readonly Dictionary<Job,Activity> running=new Dictionary<Job,Activity>();
        bool IsRunning(Job job){return job!=null && running.ContainsKey(job);}
        void CancelAll(){foreach(var task in running.Values)task.stop.Cancel();}
        bool closing, exitRequested;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        readonly TextBox search = new TextBox { Width = 120, AccessibleName = "Dosya adı ara" };
        readonly ComboBox filter = new ComboBox { Width = 99, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Durum filtresi" };
        Job notificationJob;
        bool notificationOpensFolder;
        public MainWindow() {
            Text = "Akış • İndirme yöneticisi"; Icon = Icon.ExtractAssociatedIcon(App.Exe);
            Font = new Font("Segoe UI", 9); ForeColor = Ink; BackColor = Paper;
            Size = new Size(820, 404); MinimumSize = new Size(660, 335); StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ServicePointManager.DefaultConnectionLimit=Math.Max(8,ServicePointManager.DefaultConnectionLimit);
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)0;
            page = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 6), RowCount = 6, ColumnCount = 1 };
            foreach (int h in new [] { 34, 32, 27, -1, 32, 23 })
                page.RowStyles.Add(h < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, h));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); Controls.Add(page);
            var bar = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2, Margin = Padding.Empty };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            brand = new Label { Text = "Akış", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 16, FontStyle.Bold), ForeColor = Teal, AutoSize = false };
            bar.Controls.Add(brand, 0, 0); bar.Controls.Add(ButtonFor("Tarayıcı eklentisi", Integration), 1, 0); page.Controls.Add(bar, 0, 0);
            var actions = Strip();
            add = ButtonFor("＋  Bağlantı ekle", BatchAdd); add.BackColor = Teal; add.ForeColor = Color.White;
            actions.Controls.Add(add);
            pauseQueue = ButtonFor("", ToggleQueue); actions.Controls.Add(pauseQueue);
            actions.Controls.Add(ButtonFor("Kayıt klasörünü seç", ChooseFolder)); page.Controls.Add(actions, 0, 1);
            summary.Dock = DockStyle.Fill; summary.TextAlign = ContentAlignment.MiddleLeft; summary.Font = new Font(Font, FontStyle.Bold);
            var filters = Strip();
            filters.Controls.Add(new Label { Text = "Dosya ara", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
            filters.Controls.Add(search);
            filter.Items.AddRange(new [] { "Tümü", "İndiriliyor", "Bekliyor", "Duraklatıldı", "Tamamlandı", "Hatalı" });
            filter.SelectedIndex = 0; filters.Controls.Add(filter);
            summary.AutoSize = true; filters.Controls.Add(summary); page.Controls.Add(filters, 0, 2);
            search.TextChanged += delegate { ApplyFilter(); }; filter.SelectedIndexChanged += delegate { ApplyFilter(); };
            grid.Dock = DockStyle.Fill; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None;
            grid.RowHeadersVisible = false; grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.MultiSelect = true; grid.ReadOnly = true; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersDefaultCellStyle.BackColor = Ink; grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Ink; grid.ColumnHeadersHeight = 25;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Paper; grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 239, 233);
            grid.DefaultCellStyle.SelectionForeColor = Ink; grid.DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
            grid.RowTemplate.Height = 26;
            foreach (string title in new [] { "Dosya adı", "Kaynak", "Durum", "Boyut", "Hız", "İlerleme" }) {
                int i = grid.Columns.Add(title, title); grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; grid.Columns[i].FillWeight = new [] { 26, 9, 14, 23, 13, 15 }[i];
            }
            grid.Columns[5].DisplayIndex = 1;
            grid.Columns[1].MinimumWidth = 65;
            grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e) {
                if (e.RowIndex < 0) return;
                var j = grid.Rows[e.RowIndex].Tag as Job;
                if (j == null || j.State != "done") return;
                try {
                    if (!File.Exists(j.Target)) throw new IOException("Dosya kayıt konumunda bulunamadı.");
                    Process.Start(new ProcessStartInfo(j.Target) { UseShellExecute = true, Verb = "open" });
                } catch (Exception error) { MessageBox.Show(this, error.Message, "Dosya açılamadı"); }
            };
            grid.SelectionChanged += delegate { if (toggle != null) Selection(); };
            page.Controls.Add(grid, 0, 3);
            var selectedActions = Strip();
            toggle = ButtonFor("Duraklat", ToggleSelected); remove = ButtonFor("Listeden sil", BulkRemove);
            folder = ButtonFor("Klasörde göster", Reveal);
            selectedActions.Controls.AddRange(new Control[] { toggle, folder, remove, ButtonFor("Kuyruğu temizle", delegate { RemoveJobs(jobs.Values.ToArray(),true,false); }) }); page.Controls.Add(selectedActions, 0, 4);
            detail.Dock = DockStyle.Fill; detail.AutoEllipsis = true; detail.TextAlign = ContentAlignment.MiddleLeft; page.Controls.Add(detail, 0, 5);
            var rowMenu = new ContextMenuStrip();
            var nextItem = RowAction(rowMenu, "Sıradaki olarak indir", delegate(Job j) {
                long priority=DateTime.UtcNow.Ticks;
                foreach(var item in SelectedJobs().Where(x=>x.State=="queued")) { item.Priority=priority; App.Save(item); }
                RefreshQueue();
            });
            var showFolder=RowAction(rowMenu, "Klasörde göster", delegate { foreach(var group in SelectedJobs().GroupBy(x=>x.Folder,StringComparer.OrdinalIgnoreCase)) OpenFolder(group.First()); });
            var repeat = RowAction(rowMenu, "Tekrar indir", delegate { foreach(var item in SelectedJobs().Where(x=>x.State=="done").ToArray()) Repeat(item); });
            var pause = RowAction(rowMenu, "Duraklat", delegate { ToggleSelected(); });
            var fileSpeed = FileSpeedMenu(rowMenu);
            var copy = RowAction(rowMenu, "Bağlantıyı kopyala", delegate(Job j) { Clipboard.SetText(String.Join(Environment.NewLine,SelectedJobs().Select(x=>x.Url).Where(x=>!String.IsNullOrEmpty(x)))); });
            RowAction(rowMenu,"İndirme ayrıntıları",Details);
            var changeFolder = RowAction(rowMenu,"Bu indirmenin klasörünü seç",delegate(Job j) {
                using(var f=new FolderBrowserDialog { SelectedPath=j.Folder }) {
                    if(f.ShowDialog(this)==DialogResult.OK && CanChangeFolder(j)) { j.Folder=f.SelectedPath; App.Save(j); Selection(); }
                }
            });
            var renew = RowAction(rowMenu,"Bağlantıyı yenile",Renew);
            var bulkPause = RowAction(rowMenu,"Seçilenleri duraklat",delegate { BulkState(true); });
            var bulkResume = RowAction(rowMenu,"Seçilenleri sürdür",delegate { BulkState(false); });
            rowMenu.Items.Add(new ToolStripSeparator());
            var forget = RowAction(rowMenu, "Listeden sil", delegate { BulkRemove(); });
            var delete = RowAction(rowMenu, "Listeden ve klasörden sil", delegate { RemoveJobs(SelectedJobs(),false,true); });
            var selectAll=rowMenu.Items.Add("Tümünü seç",null,delegate { SelectVisibleRows(); });
            grid.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Control && e.KeyCode==Keys.A){SelectVisibleRows();e.SuppressKeyPress=true;}
            };
            rowMenu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                var j = Selected();
                if (j == null) { e.Cancel = true; return; }
                var selected=SelectedJobs();
                bool multi=selected.Length>1;
                foreach(ToolStripItem item in rowMenu.Items)item.Visible=!multi;
                selectAll.Visible=true;
                bulkPause.Visible=multi && selected.Any(x=>IsRunning(x) || x.State=="queued");
                bulkResume.Visible=multi && selected.Any(x=>x.State=="paused" || x.State=="error");
                forget.Visible=forget.Enabled=showFolder.Visible=copy.Visible=true;
                copy.Enabled=selected.Any(x=>!String.IsNullOrEmpty(x.Url));
                fileSpeed.Visible=true;
                fileSpeed.Enabled=selected.All(SupportsFileRate);
                fileSpeed.ToolTipText=fileSpeed.Enabled?"":"Seçimde hız sınırını desteklemeyen bir yayın var.";
                repeat.Visible=selected.Any(x=>x.State=="done");
                nextItem.Visible=selected.Any(x=>x.State=="queued");
                delete.Visible=true;
                delete.Enabled=selected.All(x=>!IsRunning(x)) && selected.Any(x=>File.Exists(StoredFile(x)) || (x.Kind=="ytpage" && Directory.Exists(YouTube.Stage(x))));
                if(multi)return;
                changeFolder.Visible=CanChangeFolder(j);
                renew.Visible=!IsRunning(j) && j.State!="done" && j.Kind=="file" && !j.Ready;
                nextItem.Visible = j.State == "queued";
                repeat.Visible = j.State == "done";
                pause.Visible = j.State != "done"; pause.Text = toggle.Text; pause.Enabled = toggle.Enabled;
                copy.Enabled = !String.IsNullOrEmpty(j.Url);
                forget.Enabled = true;
                delete.Enabled = !IsRunning(j) && (File.Exists(StoredFile(j)) || (j.Kind == "ytpage" && Directory.Exists(YouTube.Stage(j))));
            };
            grid.ContextMenuStrip = rowMenu;
            grid.MouseDown += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Right) return;
                var hit = grid.HitTest(e.X, e.Y);
                if (hit.RowIndex >= 0) { if (!grid.Rows[hit.RowIndex].Selected) grid.CurrentCell = grid.Rows[hit.RowIndex].Cells[0]; }
                else grid.ClearSelection();
            };
            timer.Tick += delegate { RefreshQueue(); CheckClipboard(); }; Shown += delegate { RefreshQueue(); timer.Start(); };
            tray.Icon = Icon; tray.Text = "Akış"; tray.ContextMenuStrip = trayMenu;
            trayMenu.Items.Add("Akış’ı aç", null, delegate { App.RevealWindow(this); });
            trayMenu.Items.Add("Çıkış", null, delegate { exitRequested = true; Close(); });
            RateLimiter.BytesPerSecond = options.SpeedLimit;
            var settings = new ContextMenuStrip();
            ConfigureMenu(settings.Items); ConfigureMenu(trayMenu.Items);
            var prefs = ButtonFor("Ayarlar", delegate { }); actions.Controls.Add(prefs);
            prefs.Click += delegate { settings.Show(prefs, 0, prefs.Height); };
            InitializeThemes();
            tray.BalloonTipClicked += delegate {
                if (notificationJob == null) return;
                if (notificationOpensFolder && File.Exists(notificationJob.Target)) OpenFolder(notificationJob);
                else { App.RevealWindow(this); SelectJob(notificationJob); }
            };
            tray.DoubleClick += delegate { App.RevealWindow(this); }; tray.Visible = true;
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
            FormClosed += delegate { timer.Stop(); timer.Dispose(); settings.Dispose(); rowMenu.Dispose(); tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (!exitRequested && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
                exitRequested = true;
                if (running.Count!=0) { e.Cancel = true; closing = true; Enabled = false; CancelAll(); }
            };
        }
        static bool SupportsFileRate(Job job) {
            return job.Kind == "file" || job.Kind == "ytpage" || String.IsNullOrEmpty(job.Kind);
        }
        ToolStripMenuItem FileSpeedMenu(ContextMenuStrip menu) {
            var speed = new ToolStripMenuItem("Dosyaya özel hız sınırı");
            menu.Items.Add(speed);
            int[] limits = { -1, 0, 5 * 1024, 100 * 1024, 500 * 1024, 1 << 20, 2 << 20, 5 << 20, 10 << 20 };

            for (int i = 0; i < limits.Length; i++) {
                var item = new ToolStripMenuItem(limits[i] < 0 ? "Varsayılan" : limits[i] == 0 ? "Sınırsız" : SizeText(limits[i]) + "/sn") { Tag = limits[i] };
                speed.DropDownItems.Add(item);
                item.Click += delegate(object sender, EventArgs e) {
                    foreach(var job in SelectedJobs().Where(SupportsFileRate)) {
                    int previous = job.FileRate;
                    try { job.FileRate = (int)((ToolStripItem)sender).Tag; App.Save(job); }
                    catch (Exception error) { job.FileRate = previous; MessageBox.Show(this, error.Message, "Akış"); break; }
                    }
                };
            }
            var previousRate = new ToolStripMenuItem { Enabled = false };
            speed.DropDownItems.Add(previousRate);
            speed.DropDownOpening += delegate {
                var job = Selected();
                if(job!=null && SelectedJobs().Any(x=>x.FileRate!=job.FileRate))job=null;
                bool legacy = job != null && !limits.Contains(job.FileRate);
                previousRate.Visible = legacy;
                if (legacy) previousRate.Text = "Mevcut: " + SizeText(job.FileRate) + "/sn";
                foreach (ToolStripMenuItem item in speed.DropDownItems) item.Checked = job != null && (item == previousRate ? legacy : job.FileRate == (int)item.Tag);
            };
            return speed;
        }
        void ConfigureMenu(ToolStripItemCollection menu) {
            AddThemeMenu(menu);
            AddTransferSettings(menu);
            menu.Add("Klasör kuralları ve zamanlama",null,delegate { QueueSettings(); });
            var speed = new ToolStripMenuItem("Dosya indirme hız sınırı"); menu.Add(speed);
            foreach (int rate in new [] { 0, 256 * 1024, 1024 * 1024, 2 * 1024 * 1024, 5 * 1024 * 1024 }) {
                int value = rate;
                var item = new ToolStripMenuItem(value == 0 ? "Sınırsız" : SizeText(value) + "/sn");
                item.Tag = value; speed.DropDownItems.Add(item);
                item.Click += delegate { options.SpeedLimit = value; RateLimiter.BytesPerSecond = value; App.Write(App.Config, options); };
            }
            speed.DropDownOpening += delegate {
                foreach (ToolStripMenuItem item in speed.DropDownItems) item.Checked = (int)item.Tag == options.SpeedLimit;
            };
            var quiet = new ToolStripMenuItem("Yeni indirmede yalnızca bildirim göster");
            menu.Add(quiet);
            ((ContextMenuStrip)quiet.Owner).Opening += delegate { quiet.Checked = options.Quiet; };
            quiet.Click += delegate { options.Quiet = !options.Quiet; App.Write(App.Config, options); };
        }
        void ApplyFilter() {
            string[] states = { "", "running", "queued", "paused", "done", "error" };
            foreach (var row in rows.Values) {
                var job = (Job)row.Tag;
                bool visible = (filter.SelectedIndex <= 0 || job.State == states[filter.SelectedIndex]) &&
                    job.Name.IndexOf(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;
                if(row.Visible!=visible)row.Visible=visible;
            }
            if (toggle != null) Selection();
        }
        void SelectVisibleRows() {
            foreach(DataGridViewRow row in grid.Rows)if(row.Visible)row.Selected=true;
        }
        void SelectJob(Job j) {
            search.Clear(); filter.SelectedIndex = 0;
            if (rows.ContainsKey(j.Id)) grid.CurrentCell = rows[j.Id].Cells[0];
        }
        void Notify(Job job, string title, bool openFolder) {
            notificationJob = job; notificationOpensFolder = openFolder;
            tray.ShowBalloonTip(4500, title, job.Name, ToolTipIcon.Info);
        }
        void Duplicate(Job job) {
            SelectJob(job);
            if (options.Quiet && !Visible) { Notify(job, "Dosya zaten listede", job.State == "done"); return; }
            if (job.State == "done" && File.Exists(job.Target)) {
                if (MessageBox.Show(this, job.Name + " daha önce indirildi. Klasörde gösterilsin mi?", "Dosya zaten var", MessageBoxButtons.YesNo) == DialogResult.Yes) OpenFolder(job);
            } else Notify(job, "İndirme zaten listede", false);
        }
        static FlowLayoutPanel Strip() { return new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty }; }
        static Button ButtonFor(string text, Action action) {
            var b = new Button { Text = text, AutoSize = true, Height = 25, Padding = new Padding(5, 0, 5, 0), FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, ForeColor = Ink, Margin = new Padding(0, 2, 5, 2), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0; b.Click += delegate { try { action(); } catch (Exception e) { MessageBox.Show(e.Message, "Akış"); } }; return b;
        }
        Job Selected() { return grid.SelectedRows.Count == 0 || !grid.SelectedRows[0].Visible ? null : grid.SelectedRows[0].Tag as Job; }
        void Integration() {
            App.Register();
            string path = Path.Combine(Path.GetDirectoryName(App.Exe), "extension");
            if (!Directory.Exists(path)) path = Path.Combine(Path.GetDirectoryName(App.Exe), "opera");
            if (MessageBox.Show(this, "Chrome’da chrome://extensions veya Opera’da opera://extensions sayfasını açın. Geliştirici modunu açıp “Paketlenmemiş uzantı yükle” seçeneğiyle şu klasörü seçin:\n\n" +
                path + "\n\nKlasör yolu panoya kopyalansın mı?", "Tarayıcı eklentisi", MessageBoxButtons.YesNo) == DialogResult.Yes) Clipboard.SetText(path);
        }
        bool CanChangeFolder(Job j) {
            return !IsRunning(j) && j.State!="done" && !j.Ready && !File.Exists(j.PartPath()) && !Directory.Exists(YouTube.Stage(j));
        }
        void ChooseFolder() {
            using (var dialog = new FolderBrowserDialog { SelectedPath = options.Folder, Description = "Yeni indirmelerin kaydedileceği klasörü seçin." })
                if (dialog.ShowDialog(this) == DialogResult.OK) { options.Folder = dialog.SelectedPath; App.Write(App.Config, options); Selection(); }
        }
        void Reveal() {
            var j = Selected(); if (j == null) return;
            OpenFolder(j);
        }
        static void OpenFolder(Job j) {
            if (j.Target != null && File.Exists(j.Target)) Process.Start("explorer.exe", "/select,\"" + j.Target + "\"");
            else { Directory.CreateDirectory(j.Folder); Process.Start("explorer.exe", "\"" + j.Folder + "\""); }
        }
        void ToggleQueue() {
            options.Paused = !options.Paused; App.Write(App.Config, options);
            if (options.Paused) CancelAll(); RefreshQueue();
        }
        void ToggleSelected() {
            var j = Selected(); if (j == null) return;
            if (IsRunning(j)) { running[j].individualPause = true; running[j].stop.Cancel(); }
            else { j.State = j.State == "queued" ? "paused" : "queued"; j.Error = null; j.RetryAt = 0; j.Retries = 0; App.Save(j); }
            RefreshQueue();
        }
        ToolStripItem RowAction(ContextMenuStrip menu, string text, Action<Job> action) {
            return menu.Items.Add(text, null, delegate {
                var job = Selected(); if (job == null) return;
                try { action(job); }
                catch (Exception e) { MessageBox.Show(this, e.Message, "Akış", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            });
        }
        void Repeat(Job j) {
            if (j.State != "done") return;
            bool duplicate;
            var job = App.Add(new Request { url = j.Url, audioUrl = j.AudioUrl, videoList = j.VideoList, audioList = j.AudioList,
                duration = j.Duration, quality = j.Quality, kind = j.Kind, name = j.Name, source = j.Source == "Video" ? "video" : "manual" }, out duplicate, true, null, j.FileRate);
            RefreshQueue();
            if (duplicate) Duplicate(job); else SelectJob(job);
        }
        static string StoredFile(Job j) {
            return j.State == "done" || (j.Ready && !File.Exists(j.PartPath())) ? j.Target : j.PartPath();
        }
        void Forget(Job j) {
            File.Delete(Path.Combine(App.Jobs, j.Id + ".json"));
            jobs.Remove(j.Id); grid.Rows.Remove(rows[j.Id]); rows.Remove(j.Id);
            if (notificationJob == j) notificationJob = null;
        }
        static string SizeText(long n) {
            double number = n; string[] units = { "B", "KB", "MB", "GB", "TB" }; int i = 0;
            while (number >= 1024 && i < units.Length - 1) { number /= 1024; i++; }
            return number.ToString(i == 0 ? "0" : "0.#") + " " + units[i];
        }
        void Selection() {
            var j = Selected();
            toggle.Enabled = j != null && j.State != "done" && (!IsRunning(j) || !running[j].stop.IsCancellationRequested);
            toggle.Text = j != null && j.State == "error" ? "Yeniden dene" : j != null && j.State == "paused" ? "Devam ettir" : "Duraklat";
            remove.Enabled = j != null; folder.Enabled = j != null;
            detail.Text = j == null ? "Kayıt klasörü  •  " + options.Folder : j.Error ?? (j.Target ?? Path.Combine(j.Folder, j.Name));
            if(grid.SelectedRows.Count>1){toggle.Enabled=false;folder.Enabled=false;remove.Enabled=true;detail.Text=grid.SelectedRows.Count+" kayıt seçildi";}
            detail.ForeColor = j != null && j.State == "error" ? (options.Theme=="Arşiv"?Color.Firebrick:Color.Salmon) : ForeColor;
            if (inspector!=null) inspector.Invalidate();
        }
        static void UpdateCell(DataGridViewCell cell,string value) { if(!Equals(cell.Value,value))cell.Value=value; }
        void RefreshQueue() {
            if (closing) return;
            bool allowed=QueueTools.Allowed(options,DateTime.Now);
            if(!allowed)CancelAll();
            Directory.CreateDirectory(App.Jobs);
            var added = new List<Job>();
            foreach (var file in Directory.EnumerateFiles(App.Jobs, "*.json")) {
                if (jobs.ContainsKey(Path.GetFileNameWithoutExtension(file))) continue;
                var j = App.Read<Job>(file);
                if (j.State == "running") { j.State = "queued"; App.Save(j); }
                added.Add(j);
            }
            foreach (var j in added.OrderBy(x => x.Created)) {
                jobs.Add(j.Id, j); var row = grid.Rows[grid.Rows.Add(j.Name, j.Source, "", "")]; row.Tag = j; rows.Add(j.Id, row);
            }
            if (running.Count==0) {
                tray.Text = options.Paused ? "Akış · Kuyruk duraklatıldı" : "Akış · Etkin indirme yok";
            }
            RateLimiter.DefaultTransfers=Math.Max(1,running.Keys.Count(j=>j.Kind=="file" && j.FileRate<0));
            if(running.Count>1)tray.Text=String.Join("\n",running.Keys.Select(j=>j.Name.Length>17?j.Name.Substring(0,16)+"…":j.Name));
            foreach (var j in jobs.Values) {
                var cells = rows[j.Id].Cells; if(!Equals(cells[0].Value,j.Name))cells[0].Value=j.Name;
                string state = "Bekliyor", amount = "—";
                int progress=j.State=="queued"?0:-1;
                if (j.State == "queued" && j.RetryAt > DateTime.UtcNow.Ticks)
                    state = "Tekrar denenecek · " + Math.Ceiling(TimeSpan.FromTicks(j.RetryAt - DateTime.UtcNow.Ticks).TotalSeconds) + " sn";
                else if (j.State == "queued" && j.Priority > 0) state = "Öncelikli";
                if (j.State == "paused") state = "Duraklatıldı";
                if (!IsRunning(j) && j.State!="done" && File.Exists(j.PartPath())) {
                    long partial=new FileInfo(j.PartPath()).Length;
                    amount=SizeText(partial)+(j.Total>0?" / "+SizeText(j.Total):"");
                    progress=j.Total>0?(int)Math.Min(99,100.0*partial/j.Total):-1;
                }
                if (j.State == "error") state = "Hata";
                if (j.State == "done") { state = "Tamamlandı"; progress=100; amount=j.Total>=0?SizeText(j.Total):"—"; }
                Activity task;
                if (running.TryGetValue(j,out task)) {
                    state = task.stop.IsCancellationRequested ? "Durduruluyor" : task.transferPhase ?? "İndiriliyor";
                    long bytes = Interlocked.Read(ref task.received), total = Interlocked.Read(ref task.length);
                    if (bytes >= 0 && (!task.rateClock.IsRunning || bytes < task.rateBaseline)) {
                        task.rateBaseline = bytes; task.rateClock.Restart(); task.bytesPerSecond = 0; task.rateText = "—";
                    } else if (task.rateClock.ElapsedMilliseconds >= 750) {
                        double measured = (bytes - task.rateBaseline) / task.rateClock.Elapsed.TotalSeconds;
                        task.bytesPerSecond = measured <= 0 || task.bytesPerSecond <= 0 ? measured : task.bytesPerSecond * 0.65 + measured * 0.35;
                        task.rateText = SizeText((long)task.bytesPerSecond) + "/sn";
                        task.rateBaseline = bytes; task.rateClock.Restart();
                    }
                    bytes = Math.Max(0, bytes);
                    long fraction = total > 0 ? (long)(1000.0 * bytes / total) : Interlocked.Read(ref task.mediaProgress);
                    string percent = fraction >= 0 ? "%" + (Math.Min(999, fraction) / 10) : "";
                    amount = SizeText(bytes) + (total > 0 ? " / " + SizeText(total) : "");
                    progress = fraction<0?-1:(int)(Math.Min(999,fraction)/10);
                    string eta = "";
                    if (task.bytesPerSecond > 0 && total > bytes && !task.stop.IsCancellationRequested && state != "Birleştiriliyor") {
                        double seconds = Math.Min(86400 * 365, (total - bytes) / task.bytesPerSecond);
                        var left = TimeSpan.FromSeconds(Math.Ceiling(seconds));
                        eta = "Kalan ≈ " + (left.TotalHours >= 1 ? (int)left.TotalHours + " sa " + left.Minutes + " dk" :
                            left.TotalMinutes >= 1 ? (int)left.TotalMinutes + " dk " + left.Seconds + " sn" : left.Seconds + " sn");
                    }
                    task.remainingTime = eta;
                    string name = j.Name.Length > 28 ? j.Name.Substring(0, 27) + "…" : j.Name;
                    if(running.Count==1)tray.Text = name + "\n" + (percent.Length > 0 ? percent : SizeText(bytes)) + "   ·   " + task.rateText;
                }
                UpdateCell(cells[2],state); UpdateCell(cells[3],amount); UpdateCell(cells[4],IsRunning(j)?task.rateText:"—");
                if(!Equals(cells[5].Value,progress)){
                    cells[5].Value=progress;
                    if(options.Theme=="Sinema")grid.InvalidateRow(rows[j.Id].Index);
                }
                cells[5].ToolTipText=IsRunning(j)?task.remainingTime:"";
            }
            ApplyFilter();
            string selectionPath = Path.Combine(App.Root, "selection.json");
            if (File.Exists(selectionPath)) {
                string id = App.Read<string>(selectionPath);
                Job selected;
                if (jobs.TryGetValue(id, out selected)) { File.Delete(selectionPath); Duplicate(selected); }
                else if (!File.Exists(Path.Combine(App.Jobs, id + ".json"))) File.Delete(selectionPath);
            }
            pauseQueue.Text = options.Paused ? "Kuyruğu başlat" : "Kuyruğu duraklat";
            summary.Text = "İndirme kuyruğu   ·   " + jobs.Count + " kayıt" + (options.Paused ? "   ·   Duraklatıldı" : allowed ? "" : "   ·   Zamanlama bekleniyor");
            Selection();
            if (!confirmingRemoval && !options.Paused && allowed && !updatingEngine) {
                var next = jobs.Values.Where(j => j.State == "queued" && j.RetryAt <= DateTime.UtcNow.Ticks).OrderByDescending(j => j.Priority).ThenBy(j => j.Created).Take(Math.Max(0,Math.Min(3,Math.Max(1,options.Concurrent))-running.Count)).ToArray();
                foreach(var job in next)StartJob(job);
            }
        }
        async void StartJob(Job j) {
            var task=new Activity();
            if(j.Kind=="ytpage")task.transferPhase="Hazırlanıyor";
            running.Add(j,task);
            try {
                if(j.Started==0)j.Started=DateTime.UtcNow.Ticks; j.Attempts++;
                j.State = "running"; j.RetryAt = 0; j.Error = null; App.Save(j);
                if (options.Quiet) Notify(j, "İndirme başladı", false);
                await Task.Run(delegate { Transfer.RunWithProgress(j, task.stop.Token, delegate(long count, long total) {
                    Interlocked.Exchange(ref task.received, count); Interlocked.Exchange(ref task.length, total);
                }, delegate(double ratio) { Interlocked.Exchange(ref task.mediaProgress, (long)(1000 * Math.Max(0, Math.Min(1, ratio)))); }, delegate(string phase) { task.transferPhase = phase; }); });
                j.Finished=DateTime.UtcNow.Ticks; j.State = "done"; j.Total = new FileInfo(j.Target).Length;
                Notify(j, "İndirme tamamlandı · Klasörde göster", true);
            } catch (Exception e) {
                if (task.stop.IsCancellationRequested) j.State = task.individualPause ? "paused" : "queued";
                else {
                    Recovery.Failed(j,e);
                    if(j.History==null)j.History=new List<string>();
                    j.History.Add(DateTime.Now.ToString("g")+" · "+j.Error);
                }
            } finally { running.Remove(j); task.stop.Dispose(); }
            App.Save(j);
            if(task.forgetAfterStop) {

                try { Forget(j); } catch(Exception error) { j.State="paused"; App.Save(j); MessageBox.Show(this,error.Message,"Listeden sil"); }
            }
            if (closing && running.Count==0) { timer.Stop(); Close(); }
        }
    }
}
