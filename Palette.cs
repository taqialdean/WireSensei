// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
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
            const int Batch=12;
            Entry[] lastTips;
            List<Entry> matches=new List<Entry>();
            bool updating;
            IEnumerator<Entry> cursor;
            public void Reset(List<Entry> data,Entry[] tips)
            {
                if(ReferenceEquals(lastTips,tips) && ReferenceEquals(matches,data) && Items.Count>0){
                    if(TopIndex!=0)TopIndex=0;
                    if(SelectedIndex!=0)SelectedIndex=0;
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
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        static extern int GetStyle(IntPtr hwnd,int index);
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowLongW")]
        static extern int SetStyle(IntPtr hwnd,int index,int style);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr hwnd,int color,byte alpha,int flags);
        bool layered;
        void ApplyOpacity(){
            const int extended=-20,layer=0x80000;
            if(theme.Opacity==255 && !layered)return;
            int style=GetStyle(Handle,extended);
            if(theme.Opacity<255){
                SetStyle(Handle,extended,style|layer);
                // Keep search reachable even when the background swatch is fully transparent.
                layered=SetLayeredWindowAttributes(Handle,0,Math.Max((byte)64,theme.Opacity),2);
                if(layered)return;
            }
            SetStyle(Handle,extended,style & ~layer);
            layered=false;
        }
        internal Func<Guid,Bitmap> GetIcon {get;set;}
        internal Func<string,List<Entry>,List<Entry>> NativeSearch {get;set;}
        internal void RefreshIcons()=>results.Invalidate();
        int layout=-1;
        bool Native=>layout!=2;
        List<Entry> entries;
        Entry[] predictions;
        string scope;
        Button favoriteFilter;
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
            if(Native){
                using(var brush=new SolidBrush(query.BackColor))
                    e.Graphics.FillRectangle(brush,query.Left-9,query.Top-6,query.Width+18,query.Height+12);
                using(var pen=new Pen(Color.FromArgb(55,theme.Ink))){
                    e.Graphics.DrawRectangle(pen,query.Left-9,query.Top-6,query.Width+18,query.Height+12);
                    e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
                }
                return;
            }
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
            string[] shortcuts={"","@cr","@tr","@gr","@fv"};
            string[] labels={"All","Curves","Transform","Groups","★"};
            int[] widths={40,78,94,68,34};
            for(int i=0;i<shortcuts.Length;i++){
                string alias=shortcuts[i];
                int width=widths[i];
                if(left+width>340){left=14;top+=35;}
                var b=new Button{Text=labels[i],FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false};
                b.FlatAppearance.BorderSize=0;
                b.SetBounds(left,top,width,29);
                left+=width+3;
                b.Tag=alias;
                if(i==1 || i==2) shortcutsByType[i-1]=b;
                if(i==4)favoriteFilter=b;
                b.Font=new Font("Segoe UI",9);
                b.AutoEllipsis=true;
                b.Paint+=(sender,args)=>{
                    if(!ActiveFilter(b))return;
                    using(var pen=new Pen(theme.Ink,2))
                        args.Graphics.DrawLine(pen,7,b.Height-2,b.Width-7,b.Height-2);
                };
                b.Click+=(s,e)=>Filter((string)b.Tag);
                Controls.Add(b);
            }
            results.SetBounds(14,top+38,326,272);
            results.BorderStyle=BorderStyle.None; results.DrawMode=DrawMode.OwnerDrawFixed;
            results.ItemHeight=34; results.AccessibleName="Components and groups";
            results.DrawItem+=(s,e)=>{
                if(e.Index<0 || e.Index>=results.Items.Count || theme==null) return;
                var entry=(Entry)results.Items[e.Index];
                bool chosen=(e.State & DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(theme.Paper)) e.Graphics.FillRectangle(brush,e.Bounds);
                if(chosen){
                    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using(var path=Round(Rectangle.Inflate(e.Bounds,-1,-1),Native?5:20))
                    using(var brush=new SolidBrush(theme.Highlight)) e.Graphics.FillPath(brush,path);
                }
                var rect=e.Bounds;
                int size=rect.Height*4/5;
                var icon=entry.Group==null?GetIcon?.Invoke(entry.Id):null;
                var box=new Rectangle(rect.Left+5,rect.Top+(rect.Height-size)/2,size,size);
                if(icon!=null)e.Graphics.DrawImage(icon,box);
                else {
                    using(var pen=new Pen(theme.Ink)){
                        var tile=Rectangle.Inflate(box,-5,-6);
                        e.Graphics.DrawRectangle(pen,tile);
                        if(entry.Group!=null){tile.Offset(3,-3);e.Graphics.DrawRectangle(pen,tile);}
                        else e.Graphics.DrawLine(pen,tile.Left+3,tile.Top+5,tile.Right-3,tile.Top+5);
                    }
                }
                var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
                int split=rect.Right-rect.Width/3;
                var nameRect=Rectangle.FromLTRB(box.Right+5,rect.Top,split,rect.Bottom);
                var categoryRect=Rectangle.FromLTRB(split,rect.Top,rect.Right-6,rect.Bottom);
                TextRenderer.DrawText(e.Graphics,entry.Name,Font,nameRect,theme.Ink,flags);
                TextRenderer.DrawText(e.Graphics,entry.Group==null?entry.Category:"Place all ("+entry.Group.Members.Count+")",
                    status.Font,categoryRect,theme.Ink,flags|TextFormatFlags.Right);
            };
            status.SetBounds(18,top+317,320,26);
            status.Font=new Font("Segoe UI",9);
            ClientSize=new Size(354,top+349);
            query.TextChanged+=(s,e)=>{if(!resetting) RefreshList();};

            results.MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Right)return;
                int index=results.IndexFromPoint(e.Location);
                if(index>=0){
                    results.SelectedIndex=index;
                    if(ModifierKeys==Keys.Control)ToggleFavorite();
                }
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
            SizeChanged+=(s,e)=>{if(!Native && Width>32 && Height>32) Clip(this,32);};
            Prepare(data,type,reverse,pick,tips);
        }
        int session;
        public void Dismiss()
        {
            session++;
            Loading=false;
            pendingText=null;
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
        bool ActiveFilter(Button b){
            var text=query.Text.TrimStart();
            return (string)b.Tag==""?!text.StartsWith("@"):text.Split(' ')[0].Equals((string)b.Tag,StringComparison.OrdinalIgnoreCase);
        }
        void ToggleFavorite(){
            var item=results.SelectedItem as Entry;
            if(item==null || item.Group!=null || item.Recipe!=null)return;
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
        internal bool Loading {get;private set;}
        string pendingText;
        internal void BeginLoading(){
            Loading=true;
            pendingText=null;
            status.Text="Loading components… You can start typing.";
        }
        void QueuePick(){
            if(!Visible || !IsHandleCreated || pendingPick==session)return;
            int current=session;
            pendingPick=current;
            // Let previously translated text reach the edit control and unwind host key processing.
            BeginInvoke((Action)(()=>{
                if(pendingPick==current)pendingPick=-1;
                if(IsDisposed || !Visible || session!=current)return;
                if(Loading){pendingText=query.Text;return;}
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
            if(Loading){pendingText=null;return;}
            var hits=Preferences.Current.Query(entries,query.Text,reverseSearch,NativeSearch);
            results.Reset(hits,string.IsNullOrWhiteSpace(query.Text)?predictions:null);
            foreach(var b in Controls.OfType<Button>()){
                b.BackColor=ActiveFilter(b)?theme.Highlight:layout==1?theme.Paper:theme.Soft;
                b.Invalidate();
            }
            bool groups=query.Text.Trim().Split(' ')[0].Equals("@gr",StringComparison.OrdinalIgnoreCase);
            status.Text=hits.Count==1 && hits[0].Recipe!=null?"Enter to create "+hits[0].Recipe.Kind:
                groups?(hits.Count==0?"No groups found   ·   WireSensei menu to create":"Enter to place all    ·    Shift + click to browse"):
                hits.Count+" results    ·    Ctrl + right-click to favorite";
        }
        internal void Shortcuts(Context primary,Context secondary){
            var choices=new[]{primary,secondary};
            for(int i=0;i<2;i++){
                var choice=choices[i];
                var button=shortcutsByType[i];
                string alias=choice?.Alias??"tr";
                string token=(Preferences.Current.Groups.Any(g=>g.Alias==alias)?"@:":"@")+alias;
                button.Tag=token;
                button.Text=choice?.Label??"Transform";
            }
        }

        internal void PrimeRows(List<Entry> data,Entry[] tips)=>results.Reset(data,tips);
        public void Prepare(List<Entry> data,string type,bool reverse,Action<Entry> pick,Entry[] tips=null,Context primary=null,Context extra=null){
            scope=type==null?"Start":(reverse?"Into ":"From ")+type;
            predictions=tips;
            var old=theme;
            entries=data;select=pick;theme=Theme.Active;
            bool layoutChanged=old==null || layout!=Preferences.Current.Layout;
            if(layoutChanged){
                layout=Preferences.Current.Layout;
                if(Native)Region=null;else Clip(this,32);
                foreach(var b in Controls.OfType<Button>()){
                    if(Native)b.Region=null;else Clip(b,b.Height);
                    b.FlatAppearance.BorderSize=layout==0?1:0;
                }
                heading.Dock=Native?DockStyle.Top:DockStyle.None;
                heading.TextAlign=ContentAlignment.MiddleLeft;
                if(Native){heading.Height=query.Top-14;heading.Padding=new Padding(14,0,0,0);}
                else{heading.SetBounds(query.Left-7,12,query.Width+18,24);heading.Padding=Padding.Empty;}
            }
            favoriteFilter.Tag=Preferences.Current.FavoritesToken;
            favoriteFilter.Text="★";
            reverseSearch=reverse;
            Shortcuts(primary??Context.For(type),extra==primary?null:extra);
            if(layoutChanged || old.Paper!=theme.Paper || old.Ink!=theme.Ink || old.Highlight!=theme.Highlight){
                BackColor=results.BackColor=theme.Paper;
                ForeColor=query.ForeColor=results.ForeColor=theme.Ink;
                heading.BackColor=layout==1?theme.Paper:theme.Soft;
                heading.ForeColor=theme.Ink;
                query.BackColor=theme.Soft;
                foreach(var b in Controls.OfType<Button>()){
                    b.FlatAppearance.BorderColor=theme.Highlight;
                    b.FlatAppearance.MouseOverBackColor=theme.Highlight;
                }
            }
            favoriteFilter.AccessibleName="Favorites";
            heading.Text="WireSensei     /     "+scope;
            bool resume=Loading;
            Loading=false;
            if(!resume && query.TextLength>0){resetting=true;query.Clear();resetting=false;}
            RefreshList();
            if(resume && pendingText==query.Text && query.TextLength>0)QueuePick();
            pendingText=null;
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
            ApplyOpacity();
            Show();
            query.Focus();
            int opened=session;
            BeginInvoke((Action)(()=>{
                if(!IsDisposed && opened==session && Visible && Parent.Focused) query.Focus();
            }));
            // Prioritize keyboard input and visible rows. Windows coalesces
            // the remaining label and button paints on the next message pass.
            query.Update();
            results.Update();
        }
    }
}
