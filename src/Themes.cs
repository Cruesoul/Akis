using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Akis {
    partial class MainWindow {
        TableLayoutPanel page, shell, body;
        FlowLayoutPanel nav;
        Label brand;
        Button add;
        ThemePanel inspector;

        Color accent, surface, selection;

        readonly Font archiveHeading = new Font("Georgia", 16, FontStyle.Bold);
        readonly Font darkHeading = new Font("Segoe UI", 16, FontStyle.Bold);
        static readonly string[] Themes = {"Performans","Arşiv","Sinema"};
        sealed class ThemePanel : Panel {
            public ThemePanel() { DoubleBuffered=true; ResizeRedraw=true; }
        }
        void AddThemeMenu(ToolStripItemCollection items) {
            var themes = new ToolStripMenuItem("Tema"); items.Add(themes);
            foreach(string value in Themes) {
                string name=value;
                themes.DropDownItems.Add(name,null,delegate {
                    string previous=options.Theme;
                    try { options.Theme=name; App.Write(App.Config,options); ApplyTheme(); }
                    catch(Exception e) { options.Theme=previous; ApplyTheme(); MessageBox.Show(this,e.Message,"Tema"); }
                });
            }
            themes.DropDownOpening+=delegate {
                foreach(ToolStripMenuItem item in themes.DropDownItems)item.Checked=item.Text==options.Theme;
            };
        }
        void InitializeThemes() {
            Controls.Remove(page);
            shell=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            nav=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(5,8,0,0)};
            nav.Controls.Add(new Label{Text="Akış",Font=archiveHeading,Height=41,Width=96});
            string[] links={"İndirmeler","İndiriliyor","Bekleyenler","Tamamlanan","Hatalı"};
            int[] filters={0,1,2,4,5};
            for(int i=0;i<links.Length;i++){
                int index=filters[i];
                var button=ButtonFor(links[i],delegate {filter.SelectedIndex=index;});
                button.AutoSize=false;button.Width=102;button.TextAlign=ContentAlignment.MiddleLeft;button.Tag=index;
                nav.Controls.Add(button);
            }
            filter.SelectedIndexChanged+=delegate{HighlightNav();};
            shell.Controls.Add(nav,0,0);shell.Controls.Add(page,1,0);Controls.Add(shell);
            body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));
            body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(grid,0,0);
            page.Controls.Add(body,0,3);
            inspector=new ThemePanel{Margin=new Padding(0,1,0,3),Dock=DockStyle.Fill,AccessibleRole=AccessibleRole.Graphic};
            inspector.Paint+=PaintInspector; body.Controls.Add(inspector,1,0);
            grid.RowPostPaint+=PaintFileCard;
            grid.CellPainting+=PaintProgressCell;
            Resize+=delegate{LayoutTheme();};
            ApplyTheme();
            FormClosed+=delegate{archiveHeading.Dispose();darkHeading.Dispose();};
        }
        static Color C(string hex){return ColorTranslator.FromHtml(hex);}
        void ApplyTheme(){
            if(!Themes.Contains(options.Theme))options.Theme="Performans";
            bool archive=options.Theme=="Arşiv", cinema=options.Theme=="Sinema";
            BackColor=C(archive?"#F8F7F4":cinema?"#071F24":"#10151C");
            ForeColor=C(archive?"#19233A":"#F2F6F6");
            surface=C(archive?"#FFFFFF":cinema?"#123439":"#1D262F");
            selection=C(archive?"#DCE6FF":cinema?"#195054":"#364332");
            accent=C(archive?"#234FE6":cinema?"#FF846D":"#C3F447");
            SetPalette(page);SetPalette(nav);nav.BackColor=surface;
            brand.Text=archive?"İndirmeler":"Akış";brand.Font=archive?archiveHeading:darkHeading;brand.ForeColor=archive?ForeColor:accent;
            add.BackColor=accent;add.ForeColor=archive?Color.White:C("#101D20");inspector.BackColor=surface;
            grid.BackgroundColor=surface; grid.GridColor=BackColor;
            var header=grid.ColumnHeadersDefaultCellStyle;header.BackColor=surface;header.SelectionBackColor=surface;header.ForeColor=ForeColor;
            grid.DefaultCellStyle.BackColor=surface;grid.DefaultCellStyle.ForeColor=ForeColor;
            grid.DefaultCellStyle.SelectionBackColor=selection;grid.DefaultCellStyle.SelectionForeColor=ForeColor;
            grid.ColumnHeadersVisible=!cinema;grid.RowTemplate.Height=cinema?44:archive?29:26;
            foreach(DataGridViewRow row in grid.Rows)row.Height=grid.RowTemplate.Height;
            detail.ForeColor=ForeColor;
            HighlightNav(); LayoutTheme();inspector.Invalidate();Selection();
        }
        void SetPalette(Control root){
            root.BackColor=BackColor;root.ForeColor=ForeColor;
            foreach(Control c in root.Controls){
                if(c==grid || c==inspector)continue;
                if(c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel){SetPalette(c);continue;}
                c.ForeColor=ForeColor;
                c.BackColor=c is Button || c is TextBox || c is ComboBox ? surface : BackColor;
            }
        }
        void HighlightNav(){
            foreach(var b in nav.Controls.OfType<Button>()){
                b.BackColor=(int)b.Tag==filter.SelectedIndex?selection:surface;
                b.ForeColor=(int)b.Tag==filter.SelectedIndex?accent:ForeColor;
            }
            nav.Controls[0].BackColor=surface;
        }
        void LayoutTheme(){
            if(inspector==null || WindowState==FormWindowState.Minimized)return;
            bool archive=options.Theme=="Arşiv",wide=ClientSize.Width>=794;
            bool side=archive && wide;
            page.SuspendLayout();body.SuspendLayout();shell.SuspendLayout();
            nav.Visible=side;shell.ColumnStyles[0].Width=side?114:0;
            body.ColumnStyles[1].Width=side?144:0;
            inspector.Visible=side;
            shell.ResumeLayout(true);body.ResumeLayout(true);page.ResumeLayout(true);
            inspector.Invalidate();
        }
        void Caption(Graphics g,string text,Rectangle bounds,float size,Color color,bool bold=false){
            if(bounds.Width<=0 || bounds.Height<=0)return;
            using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular))
                TextRenderer.DrawText(g,text??"",f,bounds,color,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
        void PaintFileCard(object sender, DataGridViewRowPostPaintEventArgs e){
            if(options.Theme!="Sinema")return;
            var row=grid.Rows[e.RowIndex];var job=row.Tag as Job;if(job==null)return;
            Rectangle r=e.RowBounds;
            using(var background=new SolidBrush(BackColor))e.Graphics.FillRectangle(background,r);
            r.Inflate(-1,-1);
            using(var bg=new SolidBrush(row.Selected?selection:surface))e.Graphics.FillRectangle(bg,r);
            int x=r.X+8, y=r.Y+2;
            string type=Path.GetExtension(job.Name).TrimStart('.').ToUpperInvariant();
            using(var badge=new SolidBrush(BackColor))e.Graphics.FillRectangle(badge,x,y,40,r.Height-4);
            Caption(e.Graphics,type,new Rectangle(x+3,y,37,r.Height-4),8,accent,true);
            int left=x+48, right=r.Right-185;
            int barWidth=Math.Min(100,Math.Max(40,(right-left)/4));
            DrawProgress(e.Graphics,row.Cells[5].Value,new Rectangle(right-barWidth-8,y+4,barWidth,25));
            int nameWidth=right-left-barWidth-14;
            Caption(e.Graphics,job.Name,new Rectangle(left,y,nameWidth,21),10,ForeColor,true);
            Caption(e.Graphics,job.Source+"   ·   "+Convert.ToString(row.Cells[2].Value),new Rectangle(left,y+20,nameWidth,17),8.5f,ForeColor);
            Caption(e.Graphics,Convert.ToString(row.Cells[3].Value),new Rectangle(right,y,178,20),9,accent);
            if(IsRunning(job))Caption(e.Graphics,running[job].rateText+"   "+running[job].remainingTime,new Rectangle(right,y+20,178,17),8.5f,ForeColor);
        }
        void PaintInspector(object sender,PaintEventArgs e){
            var g=e.Graphics;int w=inspector.ClientSize.Width,h=inspector.ClientSize.Height;
            if(w<30 || h<30)return;
            Job j=Selected()??running.Keys.FirstOrDefault();
            string name=j==null?"İndirme kuyruğu boş":j.Name;
            string state=j==null?"":Convert.ToString(rows.ContainsKey(j.Id)?rows[j.Id].Cells[2].Value:j.State);
            string amount=j==null?"":Convert.ToString(rows.ContainsKey(j.Id)?rows[j.Id].Cells[3].Value:"");
            var ink=ForeColor;
            Caption(g,"DOSYA AYRINTILARI",new Rectangle(8,5,w-16,18),8,accent,true);
            Caption(g,name,new Rectangle(8,25,w-16,24),10,ink,true);
            Caption(g,state,new Rectangle(8,51,w-16,20),9,ink);
            Caption(g,amount,new Rectangle(8,73,w-16,18),8.5f,ink);
            if(j!=null){
                Caption(g,"Kayıt klasörü",new Rectangle(8,102,w-16,18),8,accent,true);
                using(var f=new Font("Segoe UI",9)) TextRenderer.DrawText(g,j.Folder,f,new Rectangle(8,123,w-16,Math.Max(24,h-128)),ink,TextFormatFlags.WordBreak|TextFormatFlags.PathEllipsis|TextFormatFlags.NoPrefix);
            }
        }
        void PaintProgressCell(object sender,DataGridViewCellPaintingEventArgs e){
            if(e.RowIndex<0 || e.ColumnIndex!=5 || options.Theme=="Sinema")return;
            e.Paint(e.ClipBounds,DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            DrawProgress(e.Graphics,e.Value,Rectangle.Inflate(e.CellBounds,-4,-2));
            e.Handled=true;
        }
        void DrawProgress(Graphics g,object value,Rectangle bounds){
            if(!(value is int) || bounds.Width<5 || bounds.Height<5)return;
            int percent=(int)value;
            if(percent<0){
                Caption(g,"—",bounds,8,ForeColor);
                return;
            }
            int height=Math.Min(bounds.Height,18);
            var track=new Rectangle(bounds.X,bounds.Y+(bounds.Height-height)/2,bounds.Width,height);
            bool themed=ProgressBarRenderer.IsSupported && !SystemInformation.HighContrast;
            if(themed)ProgressBarRenderer.DrawHorizontalBar(g,track);
            else {g.FillRectangle(SystemBrushes.Window,track);ControlPaint.DrawBorder(g,track,SystemColors.WindowFrame,ButtonBorderStyle.Solid);}
            var fill=Rectangle.Inflate(track,-2,-2);
            fill.Width=fill.Width*percent/100;
            if(fill.Width>0){
                if(themed)ProgressBarRenderer.DrawHorizontalChunks(g,fill);
                else g.FillRectangle(SystemBrushes.Highlight,fill);
            }
            var format=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            string label="%"+percent;
            TextRenderer.DrawText(g,label,grid.Font,track,themed?Color.Black:SystemColors.WindowText,format);
            if(!themed && fill.Width>0){
                var saved=g.Save();g.IntersectClip(fill);
                TextRenderer.DrawText(g,label,grid.Font,track,SystemColors.HighlightText,format|TextFormatFlags.PreserveGraphicsClipping);
                g.Restore(saved);
            }
        }
    }
}
