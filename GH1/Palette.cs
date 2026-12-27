// WireSensei by Taqieddin — https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// GH1 canvas search popup. This is the WinForms counterpart of the GH2
    /// 0.2.20 popup: the same Grasshopper, Minimal and Soft designs, bottom
    /// search field, dimensions, corners, colors and scrollbar geometry. It
    /// keeps GH1's own search data, groups, favorites, quick-create recipes,
    /// startup Enter handling and separate settings/learning profile. GH1
    /// component proxies expose only icons (no GH2 preview bitmap), so no
    /// preview pane is drawn here.
    /// </summary>
    internal sealed class Palette : UserControl, IMessageFilter
    {
        /// <summary>Native single-line edit control that owns all typed text and caret motion.</summary>
        sealed class SearchBox : TextBox
        {
            /// <summary>Suppresses stale text messages after the popup hid and routes Enter/arrows to the palette.</summary>
            protected override void WndProc(ref Message m)
            {
                // A queued character can arrive after Enter has already closed the palette.
                if(m.Msg>=0x100 && m.Msg<=0x103 && !Visible)return;
                if((m.Msg==0x100 || m.Msg==0x102) && m.WParam.ToInt32()==13 && Parent is Palette palette){
                    // Enter is picked after translated input unwinds, in FIFO order.
                    palette.QueuePick();return;
                }
                if(m.Msg==0x100 && Parent is Palette owner && owner.QueueArrow((Keys)m.WParam.ToInt32()))return;
                base.WndProc(ref m);
            }

            /// <summary>Lets Left/Right/Home/End edit the query instead of moving dialog focus.</summary>
            protected override bool IsInputKey(Keys key)
            {
                var k=key & Keys.KeyCode;
                if(k==Keys.Left || k==Keys.Right || k==Keys.Home || k==Keys.End) return true;
                return base.IsInputKey(key);
            }

            /// <summary>Gives palette navigation priority over ordinary text-box command handling.</summary>
            protected override bool ProcessCmdKey(ref Message msg, Keys key)
            {
                var p=Parent as Palette;
                if(p!=null && p.Navigate(key)) return true;
                if((key & Keys.Alt)==0 && (key & Keys.KeyCode)!=Keys.Tab) return false;
                return base.ProcessCmdKey(ref msg,key);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool TranslateMessage(ref NativeMessage msg);
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
        static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr key,string text);
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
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

        readonly SearchBox query=new SearchBox();
        /// <summary>Resolved colors/radii for this popup opening.</summary>
        PopupTheme theme;
        /// <summary>Fonts matching the GH2 Eto system-font roles; recreated only for the control lifetime.</summary>
        readonly Font titleFont=new Font("Segoe UI",10.5f,FontStyle.Bold);
        readonly Font nameFont=new Font("Segoe UI",10f,FontStyle.Regular);
        readonly Font nameBoldFont=new Font("Segoe UI",10f,FontStyle.Bold);
        readonly Font smallFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Font queryFont=new Font("Segoe UI",10.5f,FontStyle.Regular);
        bool filtering;
        int _session;
        /// <summary>Current catalog entries, active filters and search hits.</summary>
        List<Entry> entries;
        /// <summary>Socket tips used only for ordering an empty query.</summary>
        Entry[] predictions;
        /// <summary>Current filtered/ranked result rows; only the visible window is painted.</summary>
        List<Entry> matches=new List<Entry>();
        /// <summary>Selected row index in <see cref="matches"/>, or -1 when empty.</summary>
        int selected=-1;
        /// <summary>First visible row index.</summary>
        int scroll;
        /// <summary>Row currently under the pointer, or -1.</summary>
        int hover=-1;
        /// <summary>Search scope/type passed by the listener (null for the shortcut search).</summary>
        string scopeType;
        /// <summary>True when the popup searches backwards from an input socket.</summary>
        bool reverseSearch;
        /// <summary>Callback that receives the chosen row after dismissal.</summary>
        Action<Entry> select;
        /// <summary>Placeholder text drawn natively by the edit control when empty.</summary>
        const string Placeholder="Search components…";
        /// <summary>Radius of the small favorite star drawn after a favorited row name.</summary>
        const float FavoriteStarRadius=4.5f;
        /// <summary>Gap between a row name and its favorite star.</summary>
        const float FavoriteStarGap=4.5f;
        /// <summary>Horizontal room reserved for the favorite star and gap when fitting a row name.</summary>
        const float FavoriteStarReserve=FavoriteStarGap+FavoriteStarRadius*2f+1f;

        /// <summary>Lazily supplies native component icon bitmaps from the listener's UI-thread cache.</summary>
        internal Func<Guid,Bitmap> GetIcon {get;set;}
        /// <summary>Optional host search alias used by GH1's shared catalog query.</summary>
        internal Func<string,List<Entry>,List<Entry>> NativeSearch {get;set;}

        /// <summary>Layered-window opacity support used by the popup's 60/90 ms opening fade.</summary>
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        static extern int GetStyle(IntPtr hwnd,int index);
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowLongW")]
        static extern int SetStyle(IntPtr hwnd,int index,int style);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr hwnd,int color,byte alpha,int flags);
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
        static extern bool ReadAnimationSetting(uint action,uint unused,out int enabled,uint flags);
        /// <summary>Opening fade timer; name is kept because existing diagnostics inspect it.</summary>
        readonly Timer fade=new Timer{Interval=15};
        readonly System.Diagnostics.Stopwatch fadeClock=new System.Diagnostics.Stopwatch();
        /// <summary>Opening fade duration chosen for the current popup.</summary>
        int fadeDuration;
        int fadeSession;
        byte targetAlpha;
        bool layered;
        /// <summary>Edit-control guard so programmatic text resets do not trigger search refreshes.</summary>
        bool resetting;

        /// <summary>Reads the user's popup motion preference; -1 follows Windows animation settings.</summary>
        static int MotionDuration(){
            int preference=Preferences.Current.PopupMotionMs;
            if(preference==0 || preference==60 || preference==90)return preference;
            // SPI_GETCLIENTAREAANIMATION. Respect reduced motion when available.
            return ReadAnimationSetting(0x1042,0,out int enabled,0) && enabled==0?0:60;
        }

        /// <summary>Applies one layered-window alpha value, using the overlay style only when translucent.</summary>
        bool SetAlpha(byte alpha){
            const int extended=-20,layer=0x80000;
            if(!layered){
                if(alpha==255)return true;
                int style=GetStyle(Handle,extended);
                SetStyle(Handle,extended,style|layer);
                layered=true;
            }
            if(SetLayeredWindowAttributes(Handle,0,alpha,2))return true;
            SetStyle(Handle,extended,GetStyle(Handle,extended)&~layer);
            layered=false;
            return false;
        }

        /// <summary>Starts the opening fade from the configured motion or instant fallback.</summary>
        void PrepareOpening(){
            StopFade();
            targetAlpha=Math.Max((byte)64,theme==null?(byte)255:theme.Opacity);
            fadeDuration=MotionDuration();
            byte first=fadeDuration==0?targetAlpha:PopupMotion.OpeningAlpha(targetAlpha,0);
            if(!SetAlpha(first) || first==targetAlpha)return;
            fadeSession=_session;
            fadeClock.Restart();
            fade.Start();
        }

        /// <summary>Advances the ease-out opening fade on each timer tick.</summary>
        void StepFade(object sender,EventArgs args){
            if(!fade.Enabled)return;
            if(fadeSession!=_session || !Visible || !IsHandleCreated){StopFade();return;}
            double t=fadeClock.Elapsed.TotalMilliseconds/fadeDuration;
            if(t>=1){FinishFade();return;}
            if(!SetAlpha(PopupMotion.OpeningAlpha(targetAlpha,t)))StopFade();
        }

        /// <summary>Stops the fade timer without changing the current alpha.</summary>
        void StopFade(){
            fade.Stop();
            fadeClock.Reset();
        }

        /// <summary>Ensures the fully opaque target alpha (or palette opacity) is applied.</summary>
        void FinishFade(){
            if(!fade.Enabled)return;
            StopFade();
            if(IsHandleCreated)SetAlpha(targetAlpha);
        }

        /// <summary>Removes layered style state when the popup handle is destroyed.</summary>
        protected override void OnHandleDestroyed(EventArgs e){
            StopFade();
            layered=false;
            base.OnHandleDestroyed(e);
        }

        /// <summary>Optional callback invoked when the popup becomes hidden so the host can resume deferred timer work.</summary>
        internal Action OnHidden = null;

        /// <summary>Starts/stops the automation message filter as the popup becomes visible/hidden.</summary>
        protected override void OnVisibleChanged(EventArgs e){
            base.OnVisibleChanged(e);
            if(Visible && !filtering){Application.AddMessageFilter(this);filtering=true;}
            else if(!Visible){StopFiltering();StopFade();OnHidden?.Invoke();}
        }

        /// <summary>Removes the automation message filter exactly once.</summary>
        void StopFiltering(){
            if(filtering){Application.RemoveMessageFilter(this);filtering=false;}
        }

        /// <summary>Releases timers, fonts and the message filter with the popup.</summary>
        protected override void Dispose(bool disposing){
            if(disposing){
                StopFiltering();
                fade.Dispose();
                titleFont.Dispose();nameFont.Dispose();nameBoldFont.Dispose();smallFont.Dispose();queryFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Translates the canvas's physical key messages into the search box
        /// before Grasshopper shortcuts see them. Only keys addressed to this
        /// popup's canvas/edit control are handled; other editors and text
        /// fields keep their normal input untouched.
        /// </summary>
        public bool PreFilterMessage(ref Message m){
            // Dismiss the opening fade as soon as the user types or clicks the popup.
            if(fade.Enabled && (m.Msg==0x100 || m.Msg==0x201 || m.Msg==0x204) &&
                (m.HWnd==query.Handle || m.HWnd==Handle))FinishFade();
            // The filter is installed for every application message while the popup
            // is visible. Only keyboard messages carry a key in WParam; other
            // messages may hold a pointer-sized value whose unchecked 32-bit read
            // would overflow (and crash the UI thread). Read WParam only for keys.
            if(m.Msg<0x100 || m.Msg>0x102)return false;
            int wp=unchecked((int)m.WParam.ToInt64());
            // The editor can briefly refocus the canvas between Show and our deferred
            // focus check. Route only text keys for this canvas, never another editor.
            if(Visible && Parent!=null &&
                Parent.IsHandleCreated && ((m.HWnd==Parent.Handle && Parent.Focused) || query.Focused) &&
                (Control.ModifierKeys&(Keys.Control|Keys.Alt))==0){
                var code=(Keys)wp;
                if(m.HWnd==Parent.Handle && (Parent.Focused || query.Focused) &&
                    (m.Msg==0x102 || (code>=Keys.D0 && code<=Keys.Z) ||
                    (code>=Keys.NumPad0 && code<=Keys.Divide) ||
                    (code>=Keys.OemSemicolon && code<=Keys.OemBackslash) ||
                    code==Keys.Space || code==Keys.Back || code==Keys.Escape) &&
                    (query.Focused || query.Focus())) m.HWnd=query.Handle;
            }
            // Arrow and paging presses on the canvas while the popup owns focus
            // are consumed here so they never leak to Grasshopper. Enter has
            // its own block below so it reaches QueuePick rather than paging.
            var navKey=(Keys)wp;
            if((m.Msg==0x100 || m.Msg==0x101) && Visible && IsNavigationKey(navKey) && navKey!=Keys.Enter &&
                (query.Focused && m.HWnd==query.Handle || Parent!=null && Parent.Focused && m.HWnd==Parent.Handle)){
                if(m.Msg==0x100)QueueArrow(navKey);
                return true;
            }
            if((m.Msg==0x100 || m.Msg==0x102) && wp==13 && Visible &&
                (query.Focused && m.HWnd==query.Handle || Parent!=null && Parent.Focused && m.HWnd==Parent.Handle)){
                if(m.Msg==0x100 && (m.LParam.ToInt64()&0x40000000)==0)QueuePick();
                return true;
            }
            if(!query.Focused || m.HWnd!=query.Handle) return false;
            var key=(Keys)wp;
            if(m.Msg==0x100){
                if(key==Keys.Tab)return false;
                if(Navigate(key))return true;
                var native=new NativeMessage{hwnd=m.HWnd,message=m.Msg,key=m.WParam,flags=m.LParam};
                TranslateMessage(ref native);
            }
            SendMessage(m.HWnd,m.Msg,m.WParam,m.LParam);
            return true;
        }

        /// <summary>Stops the editor's KeyPreview from seeing keys addressed to palette children.</summary>
        protected override bool ProcessKeyPreview(ref Message m)
        {
            if(Visible && ContainsFocus && m.Msg>=0x100 && m.Msg<=0x103) return false;
            return base.ProcessKeyPreview(ref m);
        }

        /// <summary>True for keys that move the popup selection or commit the popup.</summary>
        static bool IsNavigationKey(Keys key){
            var k=key&Keys.KeyCode;
            return k==Keys.Up || k==Keys.Down || k==Keys.PageUp || k==Keys.PageDown ||
                k==Keys.Home || k==Keys.End || k==Keys.Enter;
        }

        /// <summary>Builds the popup control, creates the native search field and loads the first rows.</summary>
        public Palette(List<Entry> data,string type,bool reverse,Action<Entry> pick,Entry[] tips=null)
        {
            SuspendLayout();
            fade.Tick+=StepFade;
            AccessibleName="WireSensei";
            Visible=false;
            // We paint the complete rounded card in OnPaint; a clipped Region
            // keeps the corners transparent over the Grasshopper canvas.
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            DoubleBuffered=true;
            Font=new Font("Segoe UI",10);
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            query.BorderStyle=BorderStyle.None;
            query.AccessibleName="Search components or groups";
            query.HandleCreated+=(s,e)=>SetPlaceholder();
            query.TextChanged+=(s,e)=>{if(!resetting){FinishFade();RefreshList();}};
            Controls.Add(query);
            ResumeLayout(false);
            Prepare(data,type,reverse,pick,tips);
        }

        /// <summary>Restores the native cue-banner placeholder over the painted search field.</summary>
        void SetPlaceholder(){
            try{if(IsHandleCreated && query.IsHandleCreated)SendMessage(query.Handle,0x1501,(IntPtr)1,Placeholder);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }

        /// <summary>Creates a rounded-rectangle path; radius is clamped to half the smaller side.</summary>
        static GraphicsPath RoundRect(RectangleF r,float radius)
        {
            var path=new GraphicsPath();
            float d=Math.Min(Math.Max(0,radius)*2,Math.Min(r.Width,r.Height));
            if(d<=0.01f){path.AddRectangle(r);return path;}
            path.AddArc(r.X,r.Y,d,d,180,90);
            path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Fills a rounded rectangle with a solid color.</summary>
        static void FillRound(Graphics g,RectangleF r,float radius,Color color)
        {
            using(var path=RoundRect(r,radius))
            using(var brush=new SolidBrush(color))g.FillPath(brush,path);
        }

        /// <summary>Fills a rounded rectangle with a vertical top-to-bottom gradient.</summary>
        static void FillGradientRound(Graphics g,RectangleF r,float radius,Color top,Color bottom)
        {
            using(var path=RoundRect(r,radius))
            using(var brush=new LinearGradientBrush(r,top,bottom,90f))g.FillPath(brush,path);
        }

        /// <summary>Draws a rounded rectangle outline.</summary>
        static void DrawRound(Graphics g,RectangleF r,float radius,Color color,float width)
        {
            using(var path=RoundRect(r,radius))
            using(var pen=new Pen(color,width))g.DrawPath(pen,path);
        }

        /// <summary>Measures text with the same generic typographic metrics used for painting.</summary>
        static float Measure(Graphics g,Font font,string text)
        {
            if(string.IsNullOrEmpty(text))return 0;
            return g.MeasureString(text,font,10000,StringFormat.GenericTypographic).Width;
        }

        /// <summary>Draws left-aligned text vertically centred on centerY.</summary>
        static void DrawText(Graphics g,Font font,Color color,string text,float x,float centerY)
        {
            if(string.IsNullOrEmpty(text))return;
            var size=g.MeasureString(text,font,10000,StringFormat.GenericTypographic);
            using(var brush=new SolidBrush(color))
                g.DrawString(text,font,brush,x,centerY-size.Height/2f,StringFormat.GenericTypographic);
        }

        /// <summary>Draws right-aligned text so its right edge sits at right.</summary>
        static void DrawTextRight(Graphics g,Font font,Color color,string text,float right,float centerY)
            =>DrawText(g,font,color,text,right-Measure(g,font,text),centerY);

        /// <summary>Draws text centred around centerX.</summary>
        static void DrawTextCentered(Graphics g,Font font,Color color,string text,float centerX,float centerY)
            =>DrawText(g,font,color,text,centerX-Measure(g,font,text)/2f,centerY);

        /// <summary>Measures text with extra tracking per character (Minimal categories).</summary>
        static float SpacedWidth(Graphics g,Font font,string text,float tracking)
        {
            if(string.IsNullOrEmpty(text))return 0;
            float width=0;
            foreach(var ch in text)width+=Measure(g,font,ch.ToString())+tracking;
            return Math.Max(0,width-tracking);
        }

        /// <summary>Draws letter-spaced text starting at x, vertically centred on centerY.</summary>
        static void DrawSpaced(Graphics g,Font font,Color color,string text,float x,float centerY,float tracking)
        {
            if(string.IsNullOrEmpty(text))return;
            using(var brush=new SolidBrush(color)){
                var size=g.MeasureString("Ag",font,10000,StringFormat.GenericTypographic);
                float y=centerY-size.Height/2f, cx=x;
                foreach(var ch in text){
                    var s=ch.ToString();
                    g.DrawString(s,font,brush,cx,y,StringFormat.GenericTypographic);
                    cx+=Measure(g,font,s)+tracking;
                }
            }
        }

        /// <summary>Shortens text with an ellipsis until it fits maxWidth pixels.</summary>
        static string Fit(Graphics g,Font font,string text,float maxWidth)
        {
            text=text??"";
            if(maxWidth<=0)return "";
            if(Measure(g,font,text)<=maxWidth)return text;
            const string ellipsis="…";
            int lo=0, hi=text.Length;
            while(lo<hi){
                int mid=(lo+hi+1)/2;
                var candidate=text.Substring(0,mid).TrimEnd()+ellipsis;
                if(Measure(g,font,candidate)<=maxWidth)lo=mid; else hi=mid-1;
            }
            return lo<=0?ellipsis:text.Substring(0,lo).TrimEnd()+ellipsis;
        }

        /// <summary>Resolves geometry, theme colors, edit bounds and the clipped rounded region.</summary>
        void ApplyThemeLayout()
        {
            theme=new PopupTheme(Preferences.Current);
            var th=theme;
            // Geometry copied from GH2 Palette.cs 0.2.20: Grasshopper 254x326
            // with 12 rows, Minimal 280x372 with 9 rows from y=43, Soft 280x372
            // with 8 rows from y=60. Every design places search at the bottom.
            int width=th.Grasshopper?254:280;
            int height=th.Grasshopper?326:372;
            int rows=th.Grasshopper?12:th.Minimal?9:8;
            int rowH=th.Grasshopper?25:th.Minimal?31:32;
            int top=th.Grasshopper?0:th.Minimal?43:60;
            int inset=th.Minimal?10:8;
            int icons=th.Minimal?20:22;
            int sLeft=th.Grasshopper?0:12;
            int sWidth=width-2*sLeft;
            int sHeight=th.Grasshopper?26:34;
            int sTop=th.Grasshopper?height-sHeight:height-sHeight-12;
            int qLeft=th.Grasshopper?24:40;
            int qTop=th.Grasshopper?sTop+3:sTop+(sHeight-20)/2;
            int qWidth=th.Grasshopper?sWidth-qLeft-8:sWidth-50;
            bool showRail=Preferences.Current.ShowRail;
            bool railFloating=showRail && Preferences.Current.RailFloating;
            int railW=th.Grasshopper?32:th.SoftStyle?42:34;
            int railTab=th.Grasshopper?24:th.SoftStyle?30:28;
            // Left rail in every state: Sticking is docked to the list card,
            // Floating is separated by the standard 8 px gap, and No rail
            // restores the original list-only width.
            int listX=showRail?(railFloating?railW+8:railW):0;
            int blockW=showRail?listX+width:width;
            int windowWidth=blockW;
            int qLeftAbs=listX+qLeft;
            SetGeometry(width,windowWidth,height,top,rowH,rows,top+rows*rowH,inset,icons,sLeft,sWidth,sHeight,sTop,qLeftAbs,qTop,qWidth,showRail,railW,railFloating,listX,railTab,blockW);
            BackColor=th.Paper;
            ForeColor=th.Ink;
            query.BackColor=th.SearchFill;
            query.ForeColor=th.SearchInk;
            query.SetBounds(QueryLeft,QueryTop,QueryWidth,20);
            query.Font=queryFont;
            // Sticking draws one continuous rounded silhouette for the rail and
            // list; Floating draws two cards with a transparent 8 px gap.
            Region region;
            if(showRail && !railFloating){
                using(var combined=RoundRect(new RectangleF(0,0,blockW,height),th.ListCardRadius))
                    region=new Region(combined);
            }else{
                using(var listPath=RoundRect(new RectangleF(listX,0,width,height),th.ListCardRadius))
                    region=new Region(listPath);
                if(showRail){
                    var rail=RailCardRect();
                    using(var railPath=RoundRect(rail,th.ListCardRadius))region.Union(railPath);
                }
            }
            var old=Region;
            Region=region;
            old?.Dispose();
            if(IsHandleCreated)SetPlaceholder();
        }

        /// <summary>
        /// Updates the resolved popup geometry fields after a theme change.
        /// Kept separate from painting so every method reads the same numbers.
        /// </summary>
        int _listWidth=280,_cardHeight=372,_listTop=60,_rowHeight=32,_visibleRows=8,_listHeight=256,_rowInset=8,_iconSize=22;
        int _searchLeft=12,_searchTop=326,_searchHeight=34,_searchWidth=256,_queryLeft=40,_queryTop=333,_queryWidth=206;
        /// <summary>Total control width: left rail (when visible) plus unchanged list card (plus preview gap if any).</summary>
        int _windowWidth=280;
        /// <summary>Left-rail geometry: width, visibility, floating state, square tab size, list offset and block width.</summary>
        int _railWidth,_showRail,_railFloating,_railTabSize=24,_listX,_railX,_blockWidth=280;
        /// <summary>Hovered rail symbol index (0 Favorites, 1 Groups) or -1.</summary>
        int hoverRail=-1;
        // Public-in-class aliases keep the paint code short while the backing
        // fields above are the single source of truth updated in one place.
        int ListWidth=>_listWidth; int CardHeight=>_cardHeight; int ListTop=>_listTop; int RowHeight=>_rowHeight;
        int VisibleRows=>_visibleRows; int ListHeight=>_listHeight; int RowInset=>_rowInset; int IconSize=>_iconSize;
        int SearchLeft=>_searchLeft; int SearchTop=>_searchTop; int SearchHeight=>_searchHeight; int SearchWidth=>_searchWidth;
        int QueryLeft=>_queryLeft; int QueryTop=>_queryTop; int QueryWidth=>_queryWidth;
        int WindowWidth=>_windowWidth;
        /// <summary>Left edge of the list content inside the popup window (right of the left rail when visible).</summary>
        int ListX=>_listX;
        /// <summary>Width of the rail (when visible) plus the unchanged list card.</summary>
        int BlockWidth=>_blockWidth;

        /// <summary>Stores the resolved design/rail geometry and resizes the popup when it changed.</summary>
        void SetGeometry(int width,int windowWidth,int height,int listTop,int rowHeight,int visibleRows,int listHeight,int rowInset,
            int iconSize,int searchLeft,int searchWidth,int searchHeight,int searchTop,int queryLeft,int queryTop,int queryWidth,
            bool showRail,int railWidth,bool railFloating,int listX,int railTabSize,int blockWidth)
        {
            _listWidth=width;_windowWidth=windowWidth;_cardHeight=height;_listTop=listTop;_rowHeight=rowHeight;_visibleRows=visibleRows;
            _listHeight=listHeight;_rowInset=rowInset;_iconSize=iconSize;_searchLeft=searchLeft;_searchTop=searchTop;
            _searchHeight=searchHeight;_searchWidth=searchWidth;_queryLeft=queryLeft;_queryTop=queryTop;_queryWidth=queryWidth;
            _showRail=showRail?1:0;_railWidth=railWidth;_railFloating=railFloating?1:0;
            _railTabSize=railTabSize;_listX=listX;_railX=0;_blockWidth=blockWidth;
            if(ClientSize.Width!=windowWidth || ClientSize.Height!=height)Size=new Size(windowWidth,height);
        }

        /// <summary>
        /// Bounds of the left Favorites/Groups rail: a compact detached card
        /// aligned to the top-left of the list (Detached / legacy RailFloating),
        /// or the full-height docked strip on the left of the shared list card
        /// (Docked / legacy RailSticking).
        /// </summary>
        RectangleF RailCardRect()
        {
            if(_showRail==0)return RectangleF.Empty;
            if(_railFloating!=0){
                // Top-aligned with the list card, matching Docked's top-left rail tabs.
                float stack=8f*2+_railTabSize*2+4f;
                return new RectangleF(_railX,0,_railWidth,stack);
            }
            return new RectangleF(_railX,0,_railWidth,CardHeight);
        }

        /// <summary>Bounds of one square symbol button inside the left rail (Favorites = 0, Groups = 1).</summary>
        RectangleF RailTabRect(int i)
        {
            var card=RailCardRect();
            return new RectangleF(card.X+(_railWidth-_railTabSize)/2f,card.Y+8f+i*(_railTabSize+4f),_railTabSize,_railTabSize);
        }

        /// <summary>Full-width hit band for one rail symbol so the slim strip stays easy to click.</summary>
        RectangleF RailHitRect(int i)
        {
            var tab=RailTabRect(i);
            return new RectangleF(_railX,tab.Y-2,_railWidth,tab.Height+4);
        }

        /// <summary>Rail symbol under a client point (0 Favorites, 1 Groups), or -1.</summary>
        int RailAt(Point p)
        {
            if(_showRail==0)return -1;
            for(int i=0;i<2;i++)if(RailHitRect(i).Contains(p))return i;
            return -1;
        }

        /// <summary>Which rail tab matches the current query token: 0 Favorites, 1 Groups/alias, -1 All.</summary>
        int ActiveRail()
        {
            string q=(query.Text??"").Trim();
            if(q.Length==0)return -1;
            if(QueryGrammar.IsToken(q,"@:fv"))return 0;
            string token=QueryGrammar.FirstToken(q);
            var prefs=Preferences.Current;
            // A saved group alias that happens to be @fv wins on the exact
            // token, matching Preferences.Results; @:fv still opens favorites.
            if(token.Length>1 && token[0]=='@' && prefs!=null && (prefs.Groups??new List<Collection>()).Any(g=>string.Equals("@"+g.Alias,token,StringComparison.OrdinalIgnoreCase)))return 1;
            if(QueryGrammar.IsToken(q,"@fv"))return 0;
            if(QueryGrammar.IsToken(q,"@gr"))return 1;
            return -1;
        }

        /// <summary>Paints the left Favorites/Groups rail symbols using the active design's selection/hover grammar and accent.</summary>
        void PaintRail(Graphics g)
        {
            if(_showRail==0)return;
            var th=theme;
            if(_railFloating==0 && !th.SoftStyle){
                // Docked strip: thin inset divider where the rail meets the list.
                using(var pen=new Pen(th.Rule,1f))
                    g.DrawLine(pen,ListX-0.5f,8f,ListX-0.5f,CardHeight-8f);
            }
            int active=ActiveRail();
            for(int i=0;i<2;i++){
                var tab=RailTabRect(i);
                bool sel=i==active, hov=i==hoverRail;
                Color ink;
                if(th.SoftStyle){
                    if(sel){
                        // Soft capsules: solid or accent-tinted selection pill, matching rows.
                        if(th.SelectionTop.ToArgb()==th.SelectionBottom.ToArgb())
                            FillRound(g,tab,tab.Height/2f,th.SelectionTop);
                        else
                            FillGradientRound(g,tab,tab.Height/2f,th.SelectionTop,th.SelectionBottom);
                        if(th.SelectionBorder.A>8)DrawRound(g,tab,tab.Height/2f,th.SelectionBorder,1f);
                        ink=th.SelectionInk;
                    }else if(hov){
                        FillRound(g,tab,tab.Height/2f,th.HoverFill);
                        ink=th.HoverInk;
                    }else ink=th.Muted;
                }else if(th.Grasshopper){
                    if(sel)FillGradientRound(g,tab,2f,th.SelectionTop,th.SelectionBottom);
                    else if(hov)FillRound(g,tab,2f,th.HoverFill);
                    ink=sel?th.SelectionInk:(hov?th.HoverInk:th.Muted);
                }else{
                    // Minimal: accent bar beside the active symbol, faint hover square, no fill at rest.
                    if(sel){
                        Color barColor=th.SelectionBar.A>0?th.SelectionBar:th.Accent;
                        using(var bar=new SolidBrush(barColor))
                            g.FillRectangle(bar,_railX+1f,tab.Y+(tab.Height-16f)/2f,2.5f,16f);
                    }else if(hov)FillRound(g,tab,2f,th.HoverFill);
                    ink=sel?th.Ink:(hov?th.HoverInk:th.Muted);
                }
                DrawRailIcon(g,i,tab.X+tab.Width/2f,tab.Y+tab.Height/2f,tab.Height,ink);
            }
        }

        /// <summary>Draws the star (Favorites) or overlapping-squares (Groups) rail glyph, optically centered.</summary>
        static void DrawRailIcon(Graphics g,int item,float cx,float cy,float box,Color color)
        {
            if(item==0){
                DrawStar(g,cx,cy,box*0.25f,color);
                return;
            }
            using(var b=new SolidBrush(color)){
                // Two overlapping rounded squares form the Groups glyph, matching the Options preview.
                float s=box*0.30f,off=s*0.133f,rad=s*0.22f;
                using(var p1=RoundRect(new RectangleF(cx-off,cy-s+off,s,s),rad))g.FillPath(b,p1);
                using(var p2=RoundRect(new RectangleF(cx-s+off,cy-off,s,s),rad))g.FillPath(b,p2);
            }
        }

        /// <summary>
        /// Draws a filled five-point star centred optically at (cx, cy). Shared
        /// by the rail symbol and the small star beside favorited row names.
        /// </summary>
        static void DrawStar(Graphics g,float cx,float cy,float outerRadius,Color color)
        {
            using(var b=new SolidBrush(color)){
                var pts=new PointF[10];
                float outer=outerRadius,inner=outer*0.45f;
                // Nudge down slightly so the star's visual mass centres in the box.
                float oy=cy+outer*0.072f;
                for(int k=0;k<10;k++){
                    double a=(-90+k*36)*Math.PI/180, r=k%2==0?outer:inner;
                    pts[k]=new PointF(cx+(float)(Math.Cos(a)*r),oy+(float)(Math.Sin(a)*r));
                }
                g.FillPolygon(b,pts);
            }
        }

        /// <summary>True when an ordinary component row is marked as a GH1 favorite.</summary>
        static bool IsFavoriteEntry(Entry entry)
        {
            if(entry==null || entry.Group!=null || entry.Recipe!=null || entry.Id==Guid.Empty)return false;
            var prefs=Preferences.Current;
            return prefs!=null && prefs.IsFavorite(entry.Id);
        }

        /// <summary>Toggles the Favorites or Groups search token from a rail click.</summary>
        void ClickRail(int item)
        {
            int active=ActiveRail();
            query.Text=active==item?"":(item==0?Preferences.Current.FavoritesToken:"@gr");
            query.Focus();query.Select(query.TextLength,0);
        }

        /// <summary>Repaints the native icon rows after the listener finishes loading icons.</summary>
        internal void RefreshIcons()=>Invalidate();

        /// <summary>Index of the result row under a palette client point, or -1 outside the list.</summary>
        int RowAt(Point p)
        {
            float rowMinX=ListX+(theme.Grasshopper?0:(theme.SoftStyle?ListLeft()+1:ListLeft()));
            if(p.X<rowMinX || p.X>=ListX+ListWidth-2)return -1;
            if(p.Y<ListTop || p.Y>=ListTop+ListHeight)return -1;
            int index=scroll+(p.Y-ListTop)/RowHeight;
            return index>=0 && index<matches.Count?index:-1;
        }

        /// <summary>Left padding of standard rows (Grasshopper has no side inset).</summary>
        int ListLeft()=>6;

        /// <summary>Paints the visible part of the whole popup.</summary>
        protected override void OnPaintBackground(PaintEventArgs e){ }

        /// <summary>Paints card, header, rows, scrollbar and bottom search field like GH2 0.2.20.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(theme==null)return;
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            g.Clear(theme.Paper);
            var th=theme;
            bool detachedRail=_showRail!=0 && _railFloating!=0;
            bool dockedRail=_showRail!=0 && _railFloating==0;
            // Sticking: the rail is a docked strip sharing one continuous card
            // silhouette with the list card. Floating: a detached card with the
            // standard 8 px gap and its own rounded border. No rail: list card only.
            if(dockedRail){
                using(var path=RoundRect(new RectangleF(0,0,BlockWidth-1,CardHeight-1),th.ListCardRadius))
                using(var pen=new Pen(th.Edge,1f))g.DrawPath(pen,path);
            }else{
                if(detachedRail){
                    var rail=RailCardRect();
                    using(var path=RoundRect(new RectangleF(rail.X,rail.Y,rail.Width-1,rail.Height-1),th.ListCardRadius))
                    using(var pen=new Pen(th.Edge,1f))g.DrawPath(pen,path);
                }
                using(var path=RoundRect(new RectangleF(ListX,0,ListWidth-1,CardHeight-1),th.ListCardRadius))
                using(var pen=new Pen(th.Edge,1f))g.DrawPath(pen,path);
            }

            // Minimal and Soft keep the WireSensei title and scope header at
            // the top of the list (right of a docked rail). Grasshopper is headerless.
            if(!th.Grasshopper){
                DrawText(g,titleFont,th.Ink,"WireSensei",ListX+12,21);
                string scope=string.IsNullOrEmpty(scopeType)?"Start":(reverseSearch?"Into ":"From ")+scopeType;
                string fitted=Fit(g,smallFont,scope,ListWidth-24);
                DrawTextRight(g,smallFont,th.Muted,fitted,ListX+ListWidth-12,21);
            }

            if(matches.Count==0){
                string message=Loading?"Loading components…":QueryLooksLikeGroups()?"No groups found":"No matching components";
                DrawTextCentered(g,Loading?smallFont:nameFont,th.Muted,message,ListX+ListWidth/2f,ListTop+ListHeight/2f);
                if(Loading)DrawTextCentered(g,smallFont,th.Muted,"You can start typing.",ListX+ListWidth/2f,ListTop+ListHeight/2f+16);
            }else if(th.Grasshopper)PaintNativeRows(g);
            else PaintStandardRows(g);

            if(matches.Count>VisibleRows)PaintScrollbar(g);
            DrawSearchField(g);
            PaintRail(g);
        }

        /// <summary>True while the typed query targets the groups list.</summary>
        bool QueryLooksLikeGroups()=>QueryGrammar.IsToken(query.Text,"@gr");

        /// <summary>Paints the compact native-style 12-row Grasshopper list.</summary>
        void PaintNativeRows(Graphics g)
        {
            var th=theme;
            const int nativeIcon=20;
            g.SetClip(new RectangleF(ListX,ListTop,ListWidth,ListHeight));
            for(int j=0;j<VisibleRows;j++){
                int index=scroll+j;
                if(index>=matches.Count)break;
                float y=ListTop+j*RowHeight;
                var row=new RectangleF(ListX,y,ListWidth,RowHeight);
                bool isSelected=index==selected, isHover=index==hover;
                if(isSelected)FillGradientRound(g,row,2f,th.SelectionTop,th.SelectionBottom);
                else if(isHover)FillRound(g,row,2f,th.HoverFill);
                else if((j&1)==1)FillRound(g,row,2f,PopupTheme.Mix(th.Paper,th.Ink,0.055));
                var entry=matches[index];
                float ix=ListX+5, iy=y+(RowHeight-nativeIcon)/2f;
                var icon=entry.Group==null&&entry.Recipe==null?GetIcon?.Invoke(entry.Id):null;
                if(icon!=null)g.DrawImage(icon,new RectangleF(ix,iy,nativeIcon,nativeIcon));
                else DrawFallbackIcon(g,ix,iy,nativeIcon);
                float tx=ix+nativeIcon+8;
                Color ink=isSelected?th.SelectionInk:isHover?th.HoverInk:th.Ink;
                bool favorite=IsFavoriteEntry(entry);
                var rowFont=isSelected?nameBoldFont:nameFont;
                string name=Fit(g,rowFont,entry.Name??"",ListWidth-(tx-ListX)-10-(favorite?FavoriteStarReserve:0f));
                DrawText(g,rowFont,ink,name,tx,y+RowHeight/2f);
                // Small accent star directly after favorited names (GH1 parity
                // with GH2): selection ink on filled rows, accent-derived otherwise.
                if(favorite)
                    DrawStar(g,tx+Measure(g,rowFont,name)+FavoriteStarGap+FavoriteStarRadius,y+RowHeight/2f,FavoriteStarRadius,
                        isSelected&&th.SelectedFilled?th.SelectionInk:th.FavoriteStar);
            }
            g.ResetClip();
        }

        /// <summary>Paints the Minimal (9 rows, no rules) and Soft (8 capsule rows) lists.</summary>
        void PaintStandardRows(Graphics g)
        {
            var th=theme;
            float rowLeft=ListX+(th.SoftStyle?ListLeft()+1:ListLeft());
            float rowWidth=th.SoftStyle?ListWidth-2*(ListLeft()+1):ListWidth-ListLeft()-RowInset;
            int icon=IconSize;
            g.SetClip(new RectangleF(ListX,ListTop,ListWidth,ListHeight));
            for(int j=0;j<VisibleRows;j++){
                int index=scroll+j;
                if(index>=matches.Count)break;
                float y=ListTop+j*RowHeight;
                var rowRect=new RectangleF(rowLeft,y+1,rowWidth,RowHeight-2);
                bool isSelected=index==selected, isHover=index==hover;
                if(isSelected){
                    if(th.SelectedFilled){
                        // Soft default: solid #98C9FF capsule; accent/custom
                        // palettes keep the gradient and optional 1 px border.
                        if(th.SelectionTop.ToArgb()==th.SelectionBottom.ToArgb())FillRound(g,rowRect,th.RowRadius,th.SelectionTop);
                        else FillGradientRound(g,rowRect,th.RowRadius,th.SelectionTop,th.SelectionBottom);
                        if(th.SoftStyle && th.SelectionBorder.A>8)DrawRound(g,rowRect,th.RowRadius,th.SelectionBorder,1f);
                    }else{
                        // Minimal: no fill, only the 3x16 px accent left bar at the list edge.
                        using(var bar=new SolidBrush(th.SelectionBar))
                            g.FillRectangle(bar,ListX,y+(RowHeight-16)/2f,3f,16f);
                    }
                }else if(isHover){
                    if(th.Minimal){
                        using(var fill=new SolidBrush(th.HoverFill))g.FillRectangle(fill,ListX,y,ListWidth,RowHeight);
                    }else FillRound(g,rowRect,th.RowRadius,th.HoverFill);
                }
                var entry=matches[index];
                float iconX=ListX+(th.SoftStyle?ListLeft()+6:ListLeft()+5), iconY=y+(RowHeight-icon)/2f;
                var bmp=entry.Group==null&&entry.Recipe==null?GetIcon?.Invoke(entry.Id):null;
                if(bmp!=null)g.DrawImage(bmp,new RectangleF(iconX,iconY,icon,icon));
                else DrawFallbackIcon(g,iconX,iconY,icon);
                float textLeft=iconX+icon+7;
                float right=rowLeft+rowWidth-8;
                string category=entry.Category??"";
                bool upper=th.UppercaseCategory;
                bool favorite=IsFavoriteEntry(entry);
                float categoryWidth=category.Length==0?0:Math.Min(rowWidth*0.36f,
                    (upper?SpacedWidth(g,smallFont,category.ToUpperInvariant(),1.1f):Measure(g,smallFont,category))+6);
                float nameMax=Math.Max(20,right-textLeft-categoryWidth-6-(favorite?FavoriteStarReserve:0f));
                float centerY=y+RowHeight/2f;
                bool nameBold=isSelected && th.Minimal;
                Color nameInk=isSelected?th.SelectionInk:isHover?th.HoverInk:th.Ink;
                var rowFont=nameBold?nameBoldFont:nameFont;
                string name=Fit(g,rowFont,entry.Name??"",nameMax);
                float nameWidth=Measure(g,rowFont,name);
                DrawText(g,rowFont,nameInk,name,textLeft,centerY);
                if(favorite)
                    DrawStar(g,textLeft+nameWidth+FavoriteStarGap+FavoriteStarRadius,centerY,FavoriteStarRadius,
                        isSelected&&th.SelectedFilled?th.SelectionInk:th.FavoriteStar);
                if(category.Length>0){
                    Color catInk=isSelected?th.SelectionMuted:th.Muted;
                    string cat=upper?category.ToUpperInvariant():category;
                    if(upper){
                        float spaced=SpacedWidth(g,smallFont,cat,1.1f);
                        while(spaced>categoryWidth && cat.Length>1){
                            cat=cat.Substring(0,cat.Length-1);
                            spaced=SpacedWidth(g,smallFont,cat,1.1f);
                        }
                        DrawSpaced(g,smallFont,catInk,cat,right-spaced,centerY,1.1f);
                    }else{
                        string catText=Fit(g,smallFont,cat,categoryWidth);
                        DrawTextRight(g,smallFont,catInk,catText,right,centerY);
                    }
                }
            }
            g.ResetClip();
        }

        /// <summary>Draws the thin design-specific scrollbar track and proportional thumb.</summary>
        void PaintScrollbar(Graphics g)
        {
            var th=theme;
            float sw=th.Minimal?2f:th.SoftStyle?4f:3f;
            float trackX=ListX+ListWidth-5-sw;
            // Minimal's 2 px thumb runs from below the header to just above
            // the search; Soft starts 4 px below its first row; Grasshopper
            // uses a 6 px top inset and near-full row height.
            float trackTop=th.Minimal?ListTop+5:th.SoftStyle?ListTop+4:ListTop+6;
            float trackHeight=th.Minimal?SearchTop-2-trackTop:ListHeight-12;
            using(var track=new SolidBrush(th.Track))g.FillRectangle(track,trackX,trackTop,sw,trackHeight);
            float thumbHeight=Math.Max(16,trackHeight*VisibleRows/matches.Count);
            float thumbY=trackTop+(trackHeight-thumbHeight)*(scroll/(float)Math.Max(1,matches.Count-VisibleRows));
            using(var thumb=new SolidBrush(th.Thumb))g.FillRectangle(thumb,trackX,thumbY,sw,thumbHeight);
        }

        /// <summary>
        /// Draws the bottom search field: native Grasshopper uses a full-width
        /// flat white strip with no outline or fillet; Minimal is an underline;
        /// Soft keeps its rounded white field with a thin accent outline.
        /// </summary>
        void DrawSearchField(Graphics g)
        {
            var th=theme;
            var field=new RectangleF(ListX+SearchLeft,SearchTop,SearchWidth,SearchHeight);
            if(th.Grasshopper){
                // Clip to the list card silhouette so the full-width white strip
                // keeps the card's rounded corners while staying edge-to-edge.
                using(var clip=RoundRect(new RectangleF(ListX,0,ListWidth,CardHeight),th.ListCardRadius)){
                    var state=g.Save();
                    g.SetClip(clip,CombineMode.Intersect);
                    using(var fill=new SolidBrush(th.SearchFill))g.FillRectangle(fill,field);
                    g.Restore(state);
                }
            }else if(th.SearchUnderline){
                using(var pen=new Pen(th.SearchBorder,th.SearchBorderWidth))
                    g.DrawLine(pen,field.X,field.Bottom-1,field.Right,field.Bottom-1);
            }else{
                using(var path=RoundRect(field,th.SearchRadius)){
                    using(var fill=new SolidBrush(th.SearchFill))g.FillPath(fill,path);
                    using(var pen=new Pen(th.SearchBorder,th.SearchBorderWidth))g.DrawPath(pen,path);
                }
            }
            // Magnifier glyph matches GH2's position (smaller in Grasshopper's 25 px field).
            float cx=ListX+(th.Grasshopper?SearchLeft+12:SearchLeft+13), cy=SearchTop+SearchHeight/2f;
            float radius=th.Grasshopper?4.5f:5f;
            using(var pen=new Pen(th.Magnifier,1.7f)){
                g.DrawEllipse(pen,cx-radius,cy-radius-0.5f,radius*1.75f,radius*1.75f);
                g.DrawLine(pen,cx+radius*0.42f,cy+radius*0.48f,cx+radius*1.2f,cy+radius*1.25f);
            }
        }

        /// <summary>Neutral fallback glyph for group rows, quick-create rows or missing icons.</summary>
        void DrawFallbackIcon(Graphics g,float x,float y,int size)
        {
            using(var pen=new Pen(theme.Muted,1f)){
                g.DrawRectangle(pen,x+2,y+4,size-6,size-7);
                g.DrawLine(pen,x+6,y+size/2f,x+size-6,y+size/2f);
            }
        }

        /// <summary>Highlights the row under the pointer and moves the selection there.</summary>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(!Visible)return;
            int rail=RailAt(e.Location);
            int next=rail>=0?-1:RowAt(e.Location);
            if(rail!=hoverRail || next!=hover){
                hoverRail=rail;hover=next;
                if(next>=0)selected=next;
                Cursor=(rail>=0 || next>=0)?Cursors.Hand:Cursors.Default;
                Invalidate();
            }
        }

        /// <summary>Clears the hover highlight when the pointer leaves the popup.</summary>
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if(hover!=-1 || hoverRail!=-1){hover=-1;hoverRail=-1;Cursor=Cursors.Default;Invalidate();}
        }

        /// <summary>Left click on a rail tab toggles Favorites/Groups; right click toggles favorite on a row.</summary>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(!Visible)return;
            int rail=RailAt(e.Location);
            if(e.Button==MouseButtons.Left && rail>=0){ClickRail(rail);return;}
            int index=RowAt(e.Location);
            if(e.Button==MouseButtons.Left){
                if(index>=0){
                    selected=index;hover=index;Invalidate();
                    Pick(matches[index]);
                }else query.Focus();
            }else if(e.Button==MouseButtons.Right){
                if(index>=0){
                    selected=index;Invalidate();
                    if((ModifierKeys&Keys.Control)!=0)ToggleFavorite();
                }
            }
        }

        /// <summary>Scrolls three rows per wheel step and keeps the panel hover cleared.</summary>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(!Visible || matches.Count<=VisibleRows)return;
            int delta=e.Delta>0?-3:3;
            scroll=Math.Max(0,Math.Min(matches.Count-VisibleRows,scroll+delta));
            hover=-1;Invalidate();
            if(e is HandledMouseEventArgs handled)handled.Handled=true;
        }

        /// <summary>Session counter invalidates queued UI callbacks from older popup openings.</summary>
        int CurrentSession=>_session;

        /// <summary>Dismisses the popup and invalidates queued picks/navigation callbacks.</summary>
        public void Dismiss()
        {
            _session++;
            Loading=false;
            pendingText=null;
            pendingPick=-1;
            StopFade();
            select=null;
            Cursor=Cursors.Default;
            Hide();
        }

        /// <summary>Lets Escape/Enter/arrows on the palette itself reach navigation.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            return Navigate(key) || base.ProcessCmdKey(ref msg,key);
        }

        /// <summary>Handles one navigation key immediately; false lets normal typing proceed.</summary>
        bool Navigate(Keys key)
        {
            if(key==Keys.Escape){Dismiss();return true;}
            if(key==Keys.Enter){QueuePick();return true;}
            return QueueArrow(key);
        }

        /// <summary>Defers row movement until after the current key message unwinds.</summary>
        bool QueueArrow(Keys key)
        {
            if(!IsNavigationKey(key) || key==Keys.Enter || !Visible || !IsHandleCreated)return false;
            // TranslateMessage queues WM_CHAR. Move after filtering, in the same FIFO as Enter.
            int current=_session;
            BeginInvoke((Action)(()=>{
                if(IsDisposed || !Visible || _session!=current || matches.Count==0)return;
                MoveSelection(key);
            }));
            return true;
        }

        /// <summary>Moves the selection by one row, page or to either end and reveals it.</summary>
        void MoveSelection(Keys key)
        {
            if(matches.Count==0)return;
            int current=selected<0?0:selected;
            int step=key==Keys.Up?-1:key==Keys.Down?1:key==Keys.PageUp?-VisibleRows:key==Keys.PageDown?VisibleRows:
                key==Keys.Home?-matches.Count:key==Keys.End?matches.Count:0;
            int next=Math.Max(0,Math.Min(matches.Count-1,current+step));
            selected=next;
            if(selected<scroll)scroll=selected;
            else if(selected>=scroll+VisibleRows)scroll=selected-VisibleRows+1;
            scroll=Math.Max(0,Math.Min(scroll,Math.Max(0,matches.Count-VisibleRows)));
            hover=-1;
            Invalidate();
        }

        /// <summary>Filters the query to a group alias and puts the caret back in the search box.</summary>
        void Filter(string token)
        {
            query.Text=token==""?"":token+" ";
            query.Focus();query.Select(query.TextLength,0);
        }

        /// <summary>Toggles the favorite star for the selected ordinary component and saves settings.</summary>
        void ToggleFavorite()
        {
            if(selected<0 || selected>=matches.Count)return;
            var item=matches[selected];
            if(item==null || item.Group!=null || item.Recipe!=null)return;
            var prefs=Preferences.Current;
            prefs.ToggleFavorite(item);
            try{prefs.Save(Preferences.FileName);}
            catch(Exception ex){prefs.ToggleFavorite(item);MessageBox.Show(ex.Message,"Could not save preference");return;}
            var keep=item;
            RefreshList();
            int found=matches.IndexOf(keep);
            if(found>=0){selected=found;EnsureSelectedVisible();}
            query.Focus();
            Invalidate();
        }

        /// <summary>Scrolls the minimum amount needed to keep the selected row visible.</summary>
        void EnsureSelectedVisible()
        {
            if(selected<0)return;
            if(selected<scroll)scroll=selected;
            else if(selected>=scroll+VisibleRows)scroll=selected-VisibleRows+1;
            scroll=Math.Max(0,Math.Min(scroll,Math.Max(0,matches.Count-VisibleRows)));
            hover=-1;
        }

        int pendingPick=-1;
        /// <summary>True while the component catalog is still loading and the popup accepts early typing.</summary>
        internal bool Loading {get;private set;}
        string pendingText;

        /// <summary>Shows a loading message while keeping the native search box ready for typing.</summary>
        internal void BeginLoading()
        {
            Loading=true;
            pendingText=null;
            matches=new List<Entry>();
            selected=-1;scroll=0;hover=-1;
            Invalidate();
        }

        /// <summary>Queues Enter in the same UI FIFO as typed characters so typed recipes pick correctly.</summary>
        void QueuePick()
        {
            if(!Visible || !IsHandleCreated || pendingPick==_session)return;
            int current=_session;
            pendingPick=current;
            // Let previously translated text reach the edit control and unwind host key processing.
            BeginInvoke((Action)(()=>{
                if(pendingPick==current)pendingPick=-1;
                if(IsDisposed || !Visible || _session!=current)return;
                if(Loading){pendingText=query.Text;return;}
                if(selected<0 && matches.Count>0)selected=0;
                if(selected>=0 && selected<matches.Count)Pick(matches[selected]);
            }));
        }

        /// <summary>Commits one row, or Shift-clicks a group to browse its members by alias.</summary>
        void Pick(Entry item)
        {
            if(item==null || !Visible || select==null)return;
            if(item.Group!=null && (ModifierKeys & Keys.Shift)!=0){Filter("@"+item.Group.Alias);return;}
            var callback=select;
            Dismiss();callback?.Invoke(item);
        }

        /// <summary>Recomputes matches from the shared query engine and resets scrolling/selection.</summary>
        void RefreshList()
        {
            if(Loading){pendingText=null;return;}
            var hits=Preferences.Current.Query(entries??new List<Entry>(),query.Text,reverseSearch,NativeSearch);
            if(string.IsNullOrWhiteSpace(query.Text) && predictions!=null)
                matches=SocketSuggestions.Ordered(hits,predictions).ToList();
            else matches=hits as List<Entry>??hits.ToList();
            selected=matches.Count>0?0:-1;
            scroll=0;hover=-1;
            Invalidate();
        }

        /// <summary>Pre-ranks rows while the user is still dragging so opening stays fast.</summary>
        internal void PrimeRows(List<Entry> data,Entry[] tips)
        {
            entries=data;predictions=tips;RefreshList();
        }

        /// <summary>
        /// Prepares the popup for a socket drag or shortcut search. If the
        /// catalog was still loading, preserves typed text and honours Enter
        /// pressed during loading once rows become available.
        /// </summary>
        public void Prepare(List<Entry> data,string type,bool reverse,Action<Entry> pick,Entry[] tips=null,Context primary=null,Context extra=null)
        {
            scopeType=type;
            predictions=tips;
            entries=data;select=pick;reverseSearch=reverse;
            bool resume=Loading;
            Loading=false;
            ApplyThemeLayout();
            if(!resume && query.TextLength>0){
                resetting=true;query.Clear();resetting=false;
            }
            RefreshList();
            if(resume && pendingText==query.Text && query.TextLength>0)QueuePick();
            pendingText=null;
        }

        /// <summary>
        /// Shows the popup at the release/shortcut point clamped inside the
        /// canvas, starts the fade and gives the search field keyboard focus.
        /// </summary>
        public void Open(Control canvas,Point point)
        {
            _session++;
            if(Parent!=canvas)canvas.Controls.Add(this);
            var area=canvas.ClientRectangle;
            Location=new Point(Math.Max(0,Math.Min(point.X,Math.Max(0,area.Width-WindowWidth))),
                Math.Max(0,Math.Min(point.Y,Math.Max(0,area.Height-CardHeight))));
            BringToFront();
            PrepareOpening();
            // Install the filter and route input before the first synchronous paint.
            Show();
            query.Focus();
            int opened=_session;
            BeginInvoke((Action)(()=>{
                if(!IsDisposed && opened==_session && Visible && Parent!=null && Parent.Focused)query.Focus();
            }));
            // Paint the background before child controls. Never hide/reopen for catalog completion.
            Update();
            query.Update();
        }
    }
}
