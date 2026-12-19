// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and additional permission for Rhino 9 and Grasshopper 1.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WireSensei
{
    internal sealed class Palette : UserControl, IMessageFilter
    {
        // Keep ordinary text, editing commands and cursor motion inside the edit control.
        sealed class SearchBox : TextBox
        {
            protected override void WndProc(ref Message m)
            {
                // A queued character can arrive after Enter has already closed the palette.
                if(m.Msg>=0x100 && m.Msg<=0x103 && !Visible)return;
                if((m.Msg==0x100 || m.Msg==0x102) && m.WParam.ToInt32()==13 && Parent is Palette palette){
                    palette.QueuePick();return;
                }
                if(m.Msg==0x100 && Parent is Palette owner && owner.QueueArrow((Keys)m.WParam.ToInt32()))return;
                base.WndProc(ref m);
            }
            protected override bool IsInputKey(Keys key)
            {
                var k=key & Keys.KeyCode;
                if(k==Keys.Left || k==Keys.Right || k==Keys.Home || k==Keys.End) return true;
                return base.IsInputKey(key);
            }
            protected override bool ProcessCmdKey(ref Message msg, Keys key)
            {
                var p=Parent as Palette;
                if(p!=null && p.Navigate(key)) return true;
                if((key & Keys.Alt)==0 && (key & Keys.KeyCode)!=Keys.Tab) return false;
                return base.ProcessCmdKey(ref msg,key);
            }
        }
        readonly SearchBox query=new SearchBox();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool TranslateMessage(ref NativeMessage msg);
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr key,IntPtr flags);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct NativeMessage {
            public IntPtr hwnd;
            public int message;
            public IntPtr key,flags;
            public uint time;
            public Point position;
            public uint reserved;
        }
        bool filtering;
        protected override void OnVisibleChanged(EventArgs e){
            base.OnVisibleChanged(e);
            if(Visible && !filtering){Application.AddMessageFilter(this);filtering=true;}
            else if(!Visible) StopFiltering();
        }
        void StopFiltering(){
            if(filtering){Application.RemoveMessageFilter(this);filtering=false;}
        }
        protected override void Dispose(bool disposing){
            if(disposing)StopFiltering();
            base.Dispose(disposing);
        }
        // Only handle the edit control's own messages while it has keyboard focus.
        // Translate once using the active Windows keyboard layout, before editor shortcuts.
        public bool PreFilterMessage(ref Message m){
            if((m.Msg==0x100 || m.Msg==0x101) && Visible &&
                (m.WParam.ToInt32()==(int)Keys.Up || m.WParam.ToInt32()==(int)Keys.Down) &&
                ((ContainsFocus && (m.HWnd==query.Handle || m.HWnd==results.Handle)) ||
                (Parent!=null && Parent.Focused && m.HWnd==Parent.Handle))){
                if(m.Msg==0x100)QueueArrow((Keys)m.WParam.ToInt32());
                return true;
            }
            if((m.Msg==0x100 || m.Msg==0x102) && m.WParam.ToInt32()==13 && Visible &&
                ((ContainsFocus && (m.HWnd==query.Handle || m.HWnd==results.Handle)) ||
                (Parent!=null && Parent.Focused && m.HWnd==Parent.Handle))){
                if((m.LParam.ToInt64()&0x40000000)==0)QueuePick();
                return true;
            }
            if(m.Msg<0x100 || m.Msg>0x102 || !query.Focused || m.HWnd!=query.Handle) return false;
            var key=(Keys)m.WParam.ToInt32();
            if(m.Msg==0x100){
                if(key==Keys.Tab)return false;
                if(Navigate(key))return true;
                var native=new NativeMessage{hwnd=m.HWnd,message=m.Msg,key=m.WParam,flags=m.LParam};
                TranslateMessage(ref native);
            }
            SendMessage(m.HWnd,m.Msg,m.WParam,m.LParam);
            return true;
        }
        // Stop the editor's KeyPreview from seeing keys addressed to palette children.
        protected override bool ProcessKeyPreview(ref Message m)
        {
            if(Visible && ContainsFocus && m.Msg>=0x100 && m.Msg<=0x103) return false;
            return base.ProcessKeyPreview(ref m);
        }
        // Keep the native list small on the first paint. Append as the user scrolls.
        sealed class ResultList : ListBox
        {
            const int Batch=24;
            Entry[] lastTips;
            List<Entry> matches=new List<Entry>();
            bool updating;
            IEnumerator<Entry> cursor;
            public void Reset(List<Entry> data,Entry[] tips)
            {
                if(ReferenceEquals(lastTips,tips) && ReferenceEquals(matches,data) && Items.Count>0){
                    TopIndex=0;
                    SelectedIndex=0;
                    return;
                }
                updating=true;
                BeginUpdate();
                try {
                    matches=data;
                    lastTips=tips;
                    cursor?.Dispose();
                    cursor=tips==null?null:SocketSuggestions.Ordered(data,tips).GetEnumerator();
                    Items.Clear();
                    Append();
                    if(Items.Count>0) SelectedIndex=0;
                } finally { EndUpdate(); updating=false; }
            }
            void Append()
            {
                int end=Math.Min(Items.Count+Batch,matches.Count);
                while(Items.Count<end){
                    if(cursor==null)Items.Add(matches[Items.Count]);
                    else if(cursor.MoveNext())Items.Add(cursor.Current);
                    else break;
                }
            }
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if(updating || IsDisposed || matches==null || Items.Count>=matches.Count) return;
                // Vertical scroll, mouse wheel, keyboard, or selection changes.
                if(m.Msg!=0x115 && m.Msg!=0x20A && m.Msg!=0x100 && m.Msg!=0x186 && m.Msg!=0xF) return;
                updating=true;
                try {
                    if(Math.Max(TopIndex,SelectedIndex)>=Items.Count-8) {
                        BeginUpdate();
                        try { Append(); } finally { EndUpdate(); }
                    }
                } finally { updating=false; }
            }
        }
        readonly ResultList results=new ResultList();
        readonly Label heading=new Label();
        readonly Label status=new Label();
        Theme theme;
        List<Entry> entries;
        Entry[] predictions;
        string scope;
        Button favoriteFilter,star;
        Action<Entry> select;
        bool resetting;
        bool reverseSearch;
        readonly Button[] shortcutsByType=new Button[2];
        static System.Drawing.Drawing2D.GraphicsPath Round(Rectangle r,int d)
        {
            var path=new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure(); return path;
        }
        static void Clip(Control c,int d)
        {
            using(var path=Round(c.ClientRectangle,d)) c.Region=new Region(path);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(theme==null) return;
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var path=Round(new Rectangle(0,0,Width-1,Height-1),32))
            using(var pen=new Pen(Color.FromArgb(85,theme.Ink))) e.Graphics.DrawPath(pen,path);
            using(var path=Round(new Rectangle(query.Left-10,query.Top-7,query.Width+20,query.Height+14),24))
            using(var brush=new SolidBrush(theme.Soft)) e.Graphics.FillPath(brush,path);
        }
        public Palette(List<Entry> data,string type,bool reverse,Action<Entry> pick,Entry[] tips=null)
        {
            SuspendLayout();
            AccessibleName="WireSensei";
            Visible=false;
            DoubleBuffered=true;
            Font=new Font("Segoe UI",10);
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            heading.AutoEllipsis=true;
            heading.SetBounds(18,12,322,24);
            query.BorderStyle=BorderStyle.None;
            query.SetBounds(25,49,304,22);
            query.AccessibleName="Search components or groups";
            Controls.AddRange(new Control[]{heading,query,results,status});
            int left=14,top=82;
            string[] shortcuts={"","@cr","@tr","@gr","@fv","star"};
            string[] labels={"All","Curves  @cr","Transform  @tr","Groups  @gr","★  @fv","☆"};
            int[] widths={54,112,148,132,110,72};
            for(int i=0;i<shortcuts.Length;i++){
                string alias=shortcuts[i];
                int width=widths[i];
                if(left+width>340){left=14;top+=35;}
                var b=new Button{Text=labels[i],FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false};
                b.FlatAppearance.BorderSize=0;
                b.SetBounds(left,top,width,29);
                left+=width+6;
                b.Tag=alias;
                if(i==1 || i==2) shortcutsByType[i-1]=b;
                if(i==4)favoriteFilter=b;
                if(i==5){
                    star=b;
                    b.AccessibleName="Toggle favorite";
                    b.Click+=(s,e)=>ToggleFavorite();
                }else b.Click+=(s,e)=>Filter((string)b.Tag);
                Controls.Add(b);
            }
            results.SetBounds(14,top+38,326,240);
            results.BorderStyle=BorderStyle.None; results.DrawMode=DrawMode.OwnerDrawFixed;
            results.ItemHeight=30; results.AccessibleName="Components and groups";
            results.DrawItem+=(s,e)=>{
                if(e.Index<0 || e.Index>=results.Items.Count || theme==null) return;
                var entry=(Entry)results.Items[e.Index];
                bool chosen=(e.State & DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(theme.Paper)) e.Graphics.FillRectangle(brush,e.Bounds);
                if(chosen){
                    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using(var path=Round(Rectangle.Inflate(e.Bounds,-1,-1),20))
                    using(var brush=new SolidBrush(theme.Highlight)) e.Graphics.FillPath(brush,path);
                }
                var text=entry.Group==null?(entry.Priority>0?"•  ":"   ")+entry:"Place all ("+entry.Group.Members.Count+")   "+entry.Group;
                TextRenderer.DrawText(e.Graphics,text,Font,Rectangle.Inflate(e.Bounds,-8,0),theme.Ink,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            };
            status.SetBounds(18,top+282,320,26);
            status.Font=new Font("Segoe UI",9);
            ClientSize=new Size(354,top+314);
            query.TextChanged+=(s,e)=>{if(!resetting) RefreshList();};
            results.SelectedIndexChanged+=(s,e)=>UpdateFavorite();
            results.MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Right)return;
                int index=results.IndexFromPoint(e.Location);
                if(index>=0)results.SelectedIndex=index;
            };
            results.MouseClick+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                int index=results.IndexFromPoint(e.Location);
                if(index>=0)Pick(results.Items[index] as Entry);
            };
            Leave+=(s,e)=>{
                if(!IsHandleCreated || Disposing || !Visible) return;
                int id=session;
                BeginInvoke((Action)(()=>{
                    if(IsDisposed || session!=id || ContainsFocus || !Visible) return;
                    if(Parent!=null && Parent.Focused && FindForm()?.ContainsFocus==true)
                        query.Focus();
                    else Dismiss();
                }));
            };
            ResumeLayout(true);
            SizeChanged+=(s,e)=>{if(Width>32 && Height>32) Clip(this,32);};
            Clip(this,32);
            foreach(var b in Controls.OfType<Button>()) Clip(b,b.Height);
            Prepare(data,type,reverse,pick,tips);
        }
        int session;
        public void Dismiss()
        {
            session++;
            select=null;
            Hide();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            return Navigate(key) || base.ProcessCmdKey(ref msg,key);
        }
        bool Navigate(Keys key)
        {
            if(key==Keys.Escape) { Dismiss(); return true; }
            if(key==Keys.Enter) { QueuePick(); return true; }
            return QueueArrow(key);
        }
        bool QueueArrow(Keys key){
            if((key!=Keys.Up && key!=Keys.Down) || !Visible || !IsHandleCreated)return false;
            // TranslateMessage queues WM_CHAR. Move after filtering, in the same FIFO as Enter.
            int current=session;
            BeginInvoke((Action)(()=>{
                if(IsDisposed || !Visible || session!=current || results.Items.Count==0)return;
                results.SelectedIndex=Math.Min(results.Items.Count-1,Math.Max(0,results.SelectedIndex+(key==Keys.Up?-1:1)));
            }));
            return true;
        }
        void Filter(string token){
            query.Text=token==""?"":token+" ";
            query.Focus();query.Select(query.TextLength,0);
        }
        void UpdateFavorite(){
            var item=results.SelectedItem as Entry;
            bool valid=item!=null && item.Group==null;
            star.Enabled=valid;
            star.Text=valid && Preferences.Current.IsFavorite(item.Id)?"★":"☆";
        }
        void ToggleFavorite(){
            var item=results.SelectedItem as Entry;
            if(item==null || item.Group!=null)return;
            var prefs=Preferences.Current;
            prefs.ToggleFavorite(item);
            try{prefs.Save(Preferences.FileName);}
            catch(Exception ex){prefs.ToggleFavorite(item);MessageBox.Show(ex.Message,"Could not save preference");return;}
            RefreshList();
            int found=results.Items.IndexOf(item);
            if(found>=0)results.SelectedIndex=found;
            query.Focus();
        }
        int pendingPick=-1;
        void QueuePick(){
            if(!Visible || !IsHandleCreated || pendingPick==session)return;
            int current=session;
            pendingPick=current;
            // Let previously translated text reach the edit control and unwind host key processing.
            BeginInvoke((Action)(()=>{
                if(pendingPick==current)pendingPick=-1;
                if(IsDisposed || !Visible || session!=current)return;
                if(results.SelectedIndex<0 && results.Items.Count>0)results.SelectedIndex=0;
                Pick(results.SelectedItem as Entry);
            }));
        }
        void Pick(Entry item){
            if(item==null || !Visible || select==null)return;
            if(item.Group!=null && (ModifierKeys & Keys.Shift)!=0){Filter("@"+item.Group.Alias);return;}
            var callback=select;
            Dismiss();callback?.Invoke(item);
        }
        void RefreshList(){
            var hits=Preferences.Current.Results(entries,query.Text,reverseSearch);
            results.Reset(hits,string.IsNullOrWhiteSpace(query.Text)?predictions:null);
            UpdateFavorite();
            bool groups=query.Text.Trim().Split(' ')[0].Equals("@gr",StringComparison.OrdinalIgnoreCase);
            status.Text=groups?(hits.Count==0?"No groups found   ·   WireSensei menu to create":"Enter to place all    ·    Shift + click to browse"):
                hits.Count+" results    ·    Right-click to select, then ☆";
        }
        internal void Shortcuts(Context primary,Context secondary){
            var choices=new[]{primary,secondary};
            for(int i=0;i<2;i++){
                var choice=choices[i];
                var button=shortcutsByType[i];
                string alias=choice?.Alias??"tr";
                string token=(Preferences.Current.Groups.Any(g=>g.Alias==alias)?"@:":"@")+alias;
                button.Tag=token;
                button.Text=(choice?.Label??"Transform")+"  "+token;
            }
        }

        public void Prepare(List<Entry> data,string type,bool reverse,Action<Entry> pick,Entry[] tips=null,Context primary=null,Context extra=null){
            scope=type==null?"Start":(reverse?"Into ":"From ")+type;
            predictions=tips;
            entries=data;select=pick;theme=Theme.Active;
            favoriteFilter.Tag=Preferences.Current.FavoritesToken;
            favoriteFilter.Text="★  "+favoriteFilter.Tag;
            reverseSearch=reverse;
            Shortcuts(primary??Context.For(type),extra==primary?null:extra);
            BackColor=results.BackColor=theme.Paper;
            ForeColor=query.ForeColor=results.ForeColor=theme.Ink;
            query.BackColor=theme.Soft;
            foreach(var b in Controls.OfType<Button>()){
                b.BackColor=theme.Soft;b.FlatAppearance.MouseOverBackColor=theme.Highlight;
            }
            heading.Text="WireSensei     /     "+scope;
            resetting=true;query.Clear();resetting=false;
            RefreshList();
        }
        int normalHeight;
        public void Open(Control canvas,Point point)
        {
            session++;
            if(Parent!=canvas) canvas.Controls.Add(this);
            if(normalHeight==0) normalHeight=Height;
            var area=canvas.ClientRectangle;
            int height=Math.Min(normalHeight,Math.Max(results.Top+results.ItemHeight+40,area.Height));
            SuspendLayout();
            Height=height;
            status.Top=height-status.Height-6;
            results.Height=status.Top-results.Top-4;
            Location=new Point(Math.Max(0,Math.Min(point.X,area.Width-Width)),
                Math.Max(0,Math.Min(point.Y,area.Height-Height)));
            ResumeLayout(false);
            BringToFront();
            Show();
            query.Focus();
            int opened=session;
            BeginInvoke((Action)(()=>{
                if(!IsDisposed && opened==session && Visible && Parent.Focused) query.Focus();
            }));
            Update();
            foreach(Control c in Controls) c.Update();
        }
    }
}
