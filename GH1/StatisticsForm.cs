// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.Kernel;

namespace WireSensei
{
    /// <summary>
    /// Modeless GH1 learning statistics window styled like the GH2 statistics
    /// window: native Grasshopper grey sheet, title/subtitle, filter field and
    /// refresh button, four summary tiles with status chips, and a designed
    /// table with source/target columns, native component icons and vote bars.
    /// It reads only the GH1 learning profile and never GH2 files.
    /// </summary>
    internal sealed class StatisticsForm : Form
    {
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
        static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr key,string text);
        /// <summary>Native borderless filter field drawn inside the painted search box.</summary>
        internal readonly TextBox filter=new TextBox();
        readonly StatisticsView view;

        /// <summary>Builds the resizable statistics window and loads current GH1 scores.</summary>
        internal StatisticsForm()
        {
            Text="Learning statistics";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            MaximizeBox=true;MinimizeBox=true;
            ShowInTaskbar=false;
            ClientSize=new Size(1080,720);
            MinimumSize=new Size(880,560);
            BackColor=Color.FromArgb(248,249,250);
            view=new StatisticsView(this){Dock=DockStyle.Fill};
            Controls.Add(view);
            filter.BorderStyle=BorderStyle.None;
            filter.BackColor=Color.White;
            filter.ForeColor=Color.FromArgb(33,37,41);
            filter.Font=new Font("Segoe UI",10f);
            filter.AccessibleName="Filter components";
            filter.HandleCreated+=(s,e)=>{try{SendMessage(filter.Handle,0x1501,(IntPtr)1,"Filter components");}catch{}};
            filter.TextChanged+=(s,e)=>{view.SetFilter(filter.Text);};
            Controls.Add(filter);
            filter.BringToFront();
            SizeChanged+=(s,e)=>{LayoutChildren();};
            Shown+=(s,e)=>{LayoutChildren();view.Focus();};
            Closed+=(s,e)=>{view.DisposeAssets();filter.Dispose();Options.FocusCanvas();};
            LayoutChildren();
        }

        /// <summary>Aligns the native filter field with its painted box inside the view.</summary>
        void LayoutChildren()
        {
            if(view.Width<1 || view.Height<1)return;
            PlaceFilter();
        }

        /// <summary>Positions and sizes the borderless edit box over the painted filter field.</summary>
        void PlaceFilter()
        {
            var r=view.FilterTextRect(view.Size);
            filter.SetBounds((int)Math.Round(r.X),(int)Math.Round(r.Y),(int)Math.Round(Math.Max(20,r.Width)),(int)Math.Round(r.Height));
        }

        /// <summary>Lets the view ask the owner to re-align the native filter text box after a layout change.</summary>
        internal void AlignFilter()
        {
            if(IsHandleCreated && !IsDisposed)PlaceFilter();
        }

        /// <summary>Re-reads the GH1 learning profile and rebuilds the table (Refresh action).</summary>
        internal void Reload()=>view.Reload();

        /// <summary>Number of rows currently visible after filtering (diagnostics/tests).</summary>
        internal int VisibleRowCount=>view.VisibleCount;

        /// <summary>Summary line describing the profile and learning switches (diagnostics/tests).</summary>
        internal string SummaryText=>view.SummaryText;
    }

    /// <summary>
    /// Custom-painted interior of the GH1 statistics window. Mirrors the GH2
    /// StatisticsView geometry and colors using System.Drawing; component icons
    /// are the original Grasshopper/plugin bitmaps cached at 20 px.
    /// </summary>
    internal sealed class StatisticsView : Control
    {
        const float PadX=26f, PadTop=22f, FooterH=64f, TileH=68f, TileGap=12f;
        const float FilterW=246f, FilterH=36f, ToolSize=36f, ToolGap=8f;
        const float HeadRowH=34f, RowH=38f;
        readonly StatisticsForm owner;
        readonly PopupTheme theme=new PopupTheme(UiStyle.DesignGrasshopper,UiStyle.AccentFollowGrasshopper,null);
        readonly Font h1Font=new Font("Segoe UI",16f,FontStyle.Bold);
        readonly Font subFont=new Font("Segoe UI",9.5f,FontStyle.Regular);
        readonly Font tileLabelFont=new Font("Segoe UI",7.5f,FontStyle.Bold);
        readonly Font tileNumFont=new Font("Segoe UI",21f,FontStyle.Bold);
        readonly Font tileSmallFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Font chipFont=new Font("Segoe UI",7.5f,FontStyle.Bold);
        readonly Font headFont=new Font("Segoe UI",7.5f,FontStyle.Bold);
        readonly Font rowFont=new Font("Segoe UI",9.5f,FontStyle.Regular);
        readonly Font rowPortFont=new Font("Segoe UI",9f,FontStyle.Regular);
        readonly Font rowVotesFont=new Font("Segoe UI",9.5f,FontStyle.Bold);
        readonly Font btnFont=new Font("Segoe UI",9.5f,FontStyle.Bold);
        readonly Font emptyTitleFont=new Font("Segoe UI",11f,FontStyle.Bold);
        readonly Font smallFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Color white=Color.White;
        readonly Color tileHead=Color.FromArgb(241,243,245);

        /// <summary>One learned direction shown as a table row.</summary>
        sealed class Row
        {
            internal Guid SourceId,TargetId;
            internal string SourceName,TargetName,Port,TargetPort;
            internal int Files;
        }
        readonly List<Row> all=new List<Row>();
        readonly List<Row> visible=new List<Row>();
        readonly Dictionary<Guid,Bitmap> icons=new Dictionary<Guid,Bitmap>();
        readonly Dictionary<Guid,string> names=new Dictionary<Guid,string>();
        Dictionary<Guid,IGH_ObjectProxy> proxies;
        int definitions,uses,eligible,maxFiles;
        string filterText="";
        int scroll,hoverRow=-1;
        bool hoverRefresh,hoverClose,disposed;

        /// <summary>Number of rows visible after filtering (capped at 1,000).</summary>
        internal int VisibleCount=>visible.Count;
        /// <summary>Summary line describing the profile and learning switches.</summary>
        internal string SummaryText{get;private set;}=string.Empty;

        /// <summary>Builds the double-buffered view and loads current GH1 scores.</summary>
        internal StatisticsView(StatisticsForm owner)
        {
            this.owner=owner;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            DoubleBuffered=true;
            BackColor=Color.FromArgb(248,249,250);
            MouseMove+=(s,e)=>HandleMouseMove(e);
            MouseLeave+=(s,e)=>{
                if(hoverRow!=-1 || hoverRefresh || hoverClose){hoverRow=-1;hoverRefresh=false;hoverClose=false;Cursor=Cursors.Default;Invalidate();}
            };
            MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                if(RefreshRect(Width,Height).Contains(e.Location)){Reload();return;}
                if(CloseRect(Width,Height).Contains(e.Location)){owner.Close();return;}
            };
            MouseWheel+=(s,e)=>{
                if(visible.Count<=MaxVisible(Height))return;
                int delta=e.Delta>0?-3:3;
                scroll=Math.Max(0,Math.Min(MaxVisible(Height)>0?visible.Count-MaxVisible(Height):0,scroll+delta));
                hoverRow=-1;Invalidate();
                if(e is HandledMouseEventArgs handled)handled.Handled=true;
            };
            Reload();
        }

        /// <summary>Releases fonts and icon copies with the view.</summary>
        protected override void Dispose(bool disposing)
        {
            if(disposing){
                DisposeAssets();
                h1Font.Dispose();subFont.Dispose();tileLabelFont.Dispose();tileNumFont.Dispose();
                tileSmallFont.Dispose();chipFont.Dispose();headFont.Dispose();rowFont.Dispose();
                rowPortFont.Dispose();rowVotesFont.Dispose();btnFont.Dispose();emptyTitleFont.Dispose();smallFont.Dispose();
            }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------ layout geometry
        float TilesTop=>PadTop+70f;
        float TableTop=>TilesTop+TileH+14f;
        float TableBottom(float h)=>h-FooterH;
        int MaxVisible(float h)
        {
            float area=TableBottom(h)-TableTop-HeadRowH;
            return Math.Max(0,(int)(area/RowH));
        }
        RectangleF FilterFieldRect(float w)
        {
            float refreshX=w-PadX-ToolSize;
            float filterX=refreshX-ToolGap-FilterW;
            return new RectangleF(filterX,PadTop+2,FilterW,FilterH);
        }
        /// <summary>Inner native TextBox rectangle placed inside the painted filter field.</summary>
        internal RectangleF FilterTextRect(Size size)
        {
            var f=FilterFieldRect(size.Width);
            return new RectangleF(f.X+32,f.Y+7,Math.Max(20,f.Width-40),f.Height-14);
        }
        RectangleF RefreshRect(float w,float h)
        {
            var f=FilterFieldRect(w);
            return new RectangleF(f.Right+ToolGap,PadTop+2,ToolSize,ToolSize);
        }
        RectangleF CloseRect(float w,float h)=>new RectangleF(w-PadX-80,h-50,80,32);

        // ------------------------------------------------------------ data
        /// <summary>Re-reads the GH1 learning profile and rebuilds summary and rows.</summary>
        internal void Reload()
        {
            try{
                var profile=LearningMenu.ProfileSnapshot();
                var scores=profile.Scores();
                var endpoints=new Dictionary<string,SortedSet<int>>();
                void Remember(string key,string opposite){
                    if(!endpoints.TryGetValue(key,out var ports))endpoints[key]=ports=new SortedSet<int>();
                    ports.Add(LearningProfile.Parse(opposite).Port+1);
                }
                foreach(var wire in profile.Uses){
                    Remember(wire.Forward,wire.Backward);
                    Remember(wire.Backward,wire.Forward);
                }
                var prefs=Preferences.Current;
                definitions=profile.Documents.Count;
                uses=profile.Uses.Count;
                all.Clear();
                eligible=0;maxFiles=0;
                foreach(var tip in scores){
                    if(tip.Files>=2)eligible++;
                    string key=LearningProfile.Vote(tip.Owner,tip.Port,tip.Reverse,tip.Target);
                    string targetPort=endpoints.TryGetValue(key,out var ports)
                        ?(tip.Reverse?"Output ":"Input ")+string.Join(", ",ports):"Unrecorded";
                    all.Add(new Row{TargetPort=targetPort,
                        SourceId=tip.Owner,TargetId=tip.Target,
                        SourceName=ComponentName(tip.Owner),TargetName=ComponentName(tip.Target),
                        Port=(tip.Reverse?"Input ":"Output ")+(tip.Port+1),Files=tip.Files
                    });
                    if(tip.Files>maxFiles)maxFiles=tip.Files;
                }
                SummaryText=string.Format(
                    "{0} definitions  ·  {1} recorded wires  ·  {2} eligible directions. Recording {3}; statistical ranking {4}.",
                    definitions,uses,eligible,prefs.ContinuousLearning?"on":"off",prefs.StatisticalRanking?"on":"off");
            }catch(Exception ex){
                definitions=uses=eligible=maxFiles=0;
                all.Clear();
                SummaryText="Could not read the GH1 learning profile: "+ex.Message;
            }
            ApplyFilter();
            owner.AlignFilter();
        }

        /// <summary>Applies the filter text to the loaded rows (first 1,000 matches).</summary>
        void ApplyFilter()
        {
            visible.Clear();
            string term=(filterText??"").Trim();
            foreach(var row in all){
                if(term.Length>0 &&
                   row.SourceName.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 &&
                   row.TargetName.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                visible.Add(row);
                if(visible.Count>=1000)break;
            }
            int max=MaxVisible(Height);
            if(scroll>Math.Max(0,visible.Count-max))scroll=Math.Max(0,visible.Count-max);
            hoverRow=-1;
            Invalidate();
        }

        /// <summary>Updates the filter text and visible rows.</summary>
        internal void SetFilter(string text)
        {
            filterText=text??"";
            ApplyFilter();
        }

        /// <summary>Resolves a component ID to its catalog name, cached per view.</summary>
        string ComponentName(Guid id)
        {
            string name;
            if(names.TryGetValue(id,out name))return name;
            try{name=Startup.Active()?.ComponentName(id);}
            catch(Exception ex){Debug.WriteLine(ex);name=null;}
            if(string.IsNullOrEmpty(name) || Guid.TryParse(name,out _))
                name=ProxyFor(id)?.Desc?.Name??name??id.ToString();
            if(string.IsNullOrEmpty(name))name=id.ToString();
            names[id]=name;
            return name;
        }

        /// <summary>Finds the installed object proxy for one component ID, building a lookup once.</summary>
        IGH_ObjectProxy ProxyFor(Guid id)
        {
            if(proxies==null){
                proxies=new Dictionary<Guid,IGH_ObjectProxy>();
                try{foreach(var p in Instances.ComponentServer.ObjectProxies)if(p!=null && p.Guid!=Guid.Empty)proxies[p.Guid]=p;}
                catch(Exception ex){Debug.WriteLine(ex);}
            }
            proxies.TryGetValue(id,out var proxy);
            return proxy;
        }

        /// <summary>Returns the original component icon bitmap at 20 px, cached per ID.</summary>
        Bitmap IconFor(Guid id)
        {
            if(disposed)return null;
            if(icons.TryGetValue(id,out var icon))return icon;
            try{
                var source=ProxyFor(id)?.Icon;
                icon=source==null?null:new Bitmap(source,20,20);
            }catch(Exception ex){Debug.WriteLine(ex);icon=null;}
            icons[id]=icon;
            return icon;
        }

        /// <summary>Disposes cached icon copies when the window closes.</summary>
        internal void DisposeAssets()
        {
            if(disposed)return;
            disposed=true;
            foreach(var icon in icons.Values)icon?.Dispose();
            icons.Clear();
        }

        // ------------------------------------------------------------ input
        /// <summary>Updates hover highlights for rows and tool buttons.</summary>
        void HandleMouseMove(MouseEventArgs e)
        {
            var p=e.Location;
            int nextRow=-1;
            int maxVis=MaxVisible(Height);
            float firstRow=TableTop+HeadRowH;
            if(p.X>=PadX && p.X<=Width-PadX && p.Y>=firstRow && p.Y<TableBottom(Height)){
                int slot=(int)((p.Y-firstRow)/RowH);
                int index=scroll+slot;
                if(slot>=0 && slot<maxVis && index>=0 && index<visible.Count)nextRow=index;
            }
            bool nextRefresh=RefreshRect(Width,Height).Contains(p);
            bool nextClose=CloseRect(Width,Height).Contains(p);
            bool pointer=nextRefresh||nextClose;
            if(nextRow!=hoverRow || nextRefresh!=hoverRefresh || nextClose!=hoverClose){
                hoverRow=nextRow;hoverRefresh=nextRefresh;hoverClose=nextClose;
                Cursor=pointer?Cursors.Hand:Cursors.Default;
                Invalidate();
            }
        }

        // ------------------------------------------------------------ paint
        /// <summary>Paints the complete statistics window interior.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            float w=Width, h=Height;
            g.Clear(theme.Paper);

            // Header: title, subtitle, filter field and refresh button.
            Gh1Draw.Text(g,h1Font,theme.Ink,"Learning statistics",PadX,PadTop+14);
            Gh1Draw.Text(g,subFont,theme.Muted,"Grasshopper 1 · stored separately from Grasshopper 2",PadX,PadTop+38);
            var field=FilterFieldRect(w);
            Gh1Draw.FillRound(g,field,5f,white);
            Gh1Draw.DrawRound(g,field,5f,Color.FromArgb(201,206,212),1.5f);
            Gh1Draw.Magnifier(g,theme.Muted,field.X+18,field.Y+field.Height/2f,5f,1.8f);
            var refresh=RefreshRect(w,h);
            Gh1Draw.FillRound(g,refresh,5f,hoverRefresh?tileHead:white);
            Gh1Draw.DrawRound(g,refresh,5f,Color.FromArgb(201,206,212),1.5f);
            DrawRefreshIcon(g,refresh);

            // Summary tiles.
            float tilesW=w-2*PadX, tileW=(tilesW-3*TileGap)/4f;
            var prefs=Preferences.Current;
            for(int i=0;i<4;i++){
                var r=new RectangleF(PadX+i*(tileW+TileGap),TilesTop,tileW,TileH);
                Gh1Draw.FillRound(g,r,6f,white);
                Gh1Draw.DrawRound(g,r,6f,theme.Edge,1f);
                string label=i==0?"DEFINITIONS":i==1?"RECORDED WIRES":i==2?"ELIGIBLE DIRECTIONS":"STATUS";
                Gh1Draw.Spaced(g,tileLabelFont,theme.Muted,label,r.X+14,r.Y+16,1.2f);
                if(i<3){
                    string number=i==0?definitions.ToString():i==1?uses.ToString():eligible.ToString();
                    string caption=i==0?"saved locally":i==1?"confirmed after 2 s":"at least two uses";
                    Gh1Draw.Text(g,tileNumFont,theme.Ink,number,r.X+14,r.Y+44);
                    float nw=Gh1Draw.Measure(g,tileNumFont,number);
                    Gh1Draw.Text(g,tileSmallFont,theme.Muted,Gh1Draw.Fit(g,tileSmallFont,caption,Math.Max(10,r.Width-28-nw-6)),r.X+14+nw+7,r.Y+48);
                }else{
                    float cx=r.X+14;
                    cx+=DrawChip(g,cx,r.Y+44,prefs.ContinuousLearning?"Recording on":"Recording off",prefs.ContinuousLearning)+6;
                    DrawChip(g,cx,r.Y+44,prefs.StatisticalRanking?"Ranking on":"Ranking off",prefs.StatisticalRanking);
                }
            }

            // Table card with header row, rows and scrollbar.
            float tableTop=TableTop, tableBottom=TableBottom(h);
            var table=new RectangleF(PadX,tableTop,tilesW,Math.Max(60,tableBottom-tableTop));
            Gh1Draw.FillRound(g,table,6f,white);
            Gh1Draw.DrawRound(g,table,6f,theme.Edge,1f);
            using(var clip=Gh1Draw.RoundRect(table,6f)){
                g.SetClip(clip);
                using(var headBg=new SolidBrush(tileHead))g.FillRectangle(headBg,table.X+1,table.Y+1,table.Width-2,HeadRowH-1);
                using(var rule=new Pen(theme.Rule,1f))g.DrawLine(rule,table.X+1,table.Y+HeadRowH,table.Right-1,table.Y+HeadRowH);
                float wSrc=table.Width*0.28f, wPort=table.Width*0.14f, wTgt=table.Width*0.28f;
                float xSrc=table.X+14, xPort=table.X+wSrc, xTgt=table.X+wSrc+wPort;
                float votesRight=table.Right-14;
                float hy=table.Y+HeadRowH/2f;
                Gh1Draw.Spaced(g,headFont,theme.Muted,"SOURCE",xSrc,hy,1.2f);
                Gh1Draw.Spaced(g,headFont,theme.Muted,"TARGET PORT",xTgt+wTgt,hy,1.2f);
                Gh1Draw.Spaced(g,headFont,theme.Muted,"SOURCE PORT",xPort,hy,1.2f);
                Gh1Draw.Spaced(g,headFont,theme.Muted,"SUGGESTED TARGET",xTgt,hy,1.2f);
                float vw=Gh1Draw.SpacedWidth(g,headFont,"VOTES",1.2f);
                Gh1Draw.Spaced(g,headFont,theme.Muted,"VOTES",votesRight-vw,hy,1.2f);

                float firstRow=tableTop+HeadRowH;
                g.SetClip(new RectangleF(table.X+1,firstRow,table.Width-2,Math.Max(0,tableBottom-firstRow-1)));
                int maxVis=MaxVisible(h);
                if(visible.Count==0){
                    DrawEmptyState(g,table,firstRow,all.Count==0);
                }else{
                    float barW=Math.Min(74,Math.Max(34,table.Width*0.07f));
                    for(int slot=0;slot<maxVis;slot++){
                        int index=scroll+slot;
                        if(index>=visible.Count)break;
                        var row=visible[index];
                        float y=firstRow+slot*RowH;
                        bool hov=index==hoverRow;
                        if(hov){
                            using(var bg=new SolidBrush(Gh1Draw.Mix(theme.Paper,theme.Accent,0.12)))g.FillRectangle(bg,table.X+1,y,table.Width-2,RowH);
                            using(var bar=new SolidBrush(theme.Accent))g.FillRectangle(bar,table.X+1,y,2f,RowH);
                        }
                        using(var rule=new Pen(theme.Rule,1f))
                            g.DrawLine(rule,table.X+10,y+RowH-1,table.Right-10,y+RowH-1);
                        float cy=y+RowH/2f;
                        // Source icon/name, source port, suggested target port/icon/name, vote count and bar.
                        var srcIcon=IconFor(row.SourceId);
                        if(srcIcon!=null)g.DrawImage(srcIcon,new RectangleF(xSrc,cy-10,20,20));
                        else DrawIconFallback(g,xSrc,cy-9);
                        Gh1Draw.Text(g,rowFont,theme.Ink,Gh1Draw.Fit(g,rowFont,row.SourceName,wSrc-14-20-9-8),xSrc+28,cy);
                        Gh1Draw.Text(g,rowPortFont,theme.Muted,Gh1Draw.Fit(g,rowPortFont,row.Port,wPort-10),xPort,cy);
                        Gh1Draw.Text(g,rowPortFont,theme.Muted,Gh1Draw.Fit(g,rowPortFont,row.TargetPort,table.Width*.14f-8),xTgt+wTgt,cy);
                        var tgtIcon=IconFor(row.TargetId);
                        if(tgtIcon!=null)g.DrawImage(tgtIcon,new RectangleF(xTgt,cy-10,20,20));
                        else DrawIconFallback(g,xTgt,cy-9);
                        Gh1Draw.Text(g,rowFont,theme.Ink,Gh1Draw.Fit(g,rowFont,row.TargetName,wTgt-20-9-8),xTgt+28,cy);
                        float barX=votesRight-barW;
                        Gh1Draw.FillRound(g,new RectangleF(barX,cy-2.5f,barW,5),2.5f,Color.FromArgb(237,240,242));
                        float fraction=maxFiles>0?Math.Max(0.06f,Math.Min(1f,row.Files/(float)maxFiles)):0f;
                        if(fraction>0)Gh1Draw.FillRound(g,new RectangleF(barX,cy-2.5f,Math.Max(4,barW*fraction),5),2.5f,theme.Accent);
                        string votes=row.Files.ToString();
                        float numW=Gh1Draw.Measure(g,rowVotesFont,votes);
                        Gh1Draw.Text(g,rowVotesFont,theme.Ink,votes,barX-10-numW,cy);
                    }
                }
                g.ResetClip();
                if(visible.Count>maxVis && maxVis>0){
                    float trackTop=firstRow+6, trackH=Math.Max(20,tableBottom-firstRow-12);
                    float trackX=table.X+table.Width-7;
                    Gh1Draw.FillRound(g,new RectangleF(trackX,trackTop,4,trackH),2f,Color.FromArgb(237,240,242));
                    float thumbH=Math.Max(20,trackH*maxVis/visible.Count);
                    float thumbY=trackTop+(trackH-thumbH)*(scroll/(float)Math.Max(1,visible.Count-maxVis));
                    Gh1Draw.FillRound(g,new RectangleF(trackX,thumbY,4,thumbH),2f,Gh1Draw.Alpha(theme.Accent,190));
                }
                g.ResetClip();
            }

            // Footer note + Close button.
            string note=visible.Count>=1000?"Showing first 1000 entries · Filter matches component names"
                :(all.Count==0?"No entries yet · Filter matches component names"
                :"Showing all "+visible.Count+" entries · Filter matches component names");
            Gh1Draw.Text(g,smallFont,theme.Muted,note,PadX,h-FooterH/2f);
            var close=CloseRect(w,h);
            Gh1Draw.FillRound(g,close,5f,hoverClose?tileHead:white);
            Gh1Draw.DrawRound(g,close,5f,theme.Ink,1.5f);
            Gh1Draw.TextCentered(g,btnFont,theme.Ink,"Close",close.X+close.Width/2f,close.Y+close.Height/2f);
        }

        /// <summary>Draws a status chip with a leading dot (amber for on, warm grey for off).</summary>
        float DrawChip(Graphics g,float x,float centerY,string text,bool on)
        {
            float tw=Gh1Draw.Measure(g,chipFont,text);
            float width=tw+24, height=22;
            var r=new RectangleF(x,centerY-height/2f,width,height);
            Gh1Draw.FillRound(g,r,height/2f,on?Color.FromArgb(255,232,179):Color.FromArgb(241,231,214));
            using(var dot=new SolidBrush(on?Color.FromArgb(230,119,0):Color.FromArgb(180,155,120)))
                g.FillEllipse(dot,x+9,centerY-3.5f,7,7);
            Gh1Draw.Text(g,chipFont,on?Color.FromArgb(122,75,0):Color.FromArgb(122,106,86),text,x+20,centerY);
            return width;
        }

        /// <summary>Draws the refresh circular-arrow glyph inside its button.</summary>
        void DrawRefreshIcon(Graphics g,RectangleF r)
        {
            float cx=r.X+r.Width/2f, cy=r.Y+r.Height/2f;
            using(var pen=new Pen(theme.Ink,1.8f)){
                g.DrawArc(pen,new RectangleF(cx-6,cy-6,12,12),-40,290);
                float ax=cx+4.6f, ay=cy-4.2f;
                g.DrawLine(pen,ax,ay,ax-4.4f,ay-0.4f);
                g.DrawLine(pen,ax,ay,ax+0.6f,ay+4.2f);
            }
        }

        /// <summary>Draws a neutral outline when a component has no usable icon bitmap.</summary>
        void DrawIconFallback(Graphics g,float x,float y)
            =>Gh1Draw.DrawRound(g,new RectangleF(x+1,y+1,18,18),3f,theme.Muted,1f);

        /// <summary>Draws the empty-state message inside the table.</summary>
        void DrawEmptyState(Graphics g,RectangleF table,float firstRow,bool noProfile)
        {
            float cx=table.X+table.Width/2f;
            float cy=firstRow+(table.Bottom-firstRow)/2f;
            string title=noProfile?"No learned connections yet":"No entries match the filter";
            string hint=noProfile?"Enable Continuous learning and keep a new wire connected for 2 seconds.":"Try a different component name.";
            Gh1Draw.TextCentered(g,emptyTitleFont,theme.Ink,title,cx,cy-10);
            var lines=Gh1Draw.Wrap(g,smallFont,hint,Math.Max(80,table.Width-80));
            float ly=cy+12;
            foreach(var line in lines){
                Gh1Draw.TextCentered(g,smallFont,theme.Muted,line,cx,ly);
                ly+=16;
            }
        }
    }
}
