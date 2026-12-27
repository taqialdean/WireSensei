// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Grasshopper2.Framework;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Modeless learning statistics window for Grasshopper 2. Its interior is
    /// custom-painted in the Grasshopper (OpenColor-inspired) style approved
    /// for statistics: title/subtitle, styled filter field and refresh button,
    /// four summary tiles with status chips, and a designed table of learned
    /// source/target pairs with native component icons and vote bars. It reads
    /// only the separate GH2 learning profile, never GH1 files.
    /// </summary>
    internal sealed class StatisticsForm : Form
    {
        /// <summary>Native borderless filter field drawn inside the painted search box.</summary>
        internal readonly TextBox filter=new TextBox();
        readonly PixelLayout layout=new PixelLayout();
        readonly StatisticsView view;

        /// <summary>Builds the statistics window and loads the current GH2 scores.</summary>
        internal StatisticsForm()
        {
            Title="Learning statistics";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            Resizable=true;
            ShowInTaskbar=false;
            ClientSize=new Size(1080,720);
            MinimumSize=new Size(880,560);
            BackgroundColor=Color.FromArgb(248,249,250);
            view=new StatisticsView(this);
            filter.ShowBorder=false;
            filter.BackgroundColor=Color.FromArgb(255,255,255);
            filter.TextColor=Color.FromArgb(33,37,41);
            filter.Font=SystemFonts.Default(10);
            filter.PlaceholderText="Filter components";
            filter.TextChanged+=(s,e)=>view.SetFilter(filter.Text);
            layout.Add(view,0,0);
            layout.Add(filter,0,0);
            Content=layout;
            SizeChanged+=(s,e)=>LayoutChildren();
            Shown+=(s,e)=>LayoutChildren();
            Closed+=(s,e)=>view.DisposeAssets();
            LayoutChildren();
        }

        /// <summary>Keeps the painted view and the native filter field aligned while resizing.</summary>
        void LayoutChildren()
        {
            var size=ClientSize;
            if(size.Width<1 || size.Height<1)return;
            view.Size=size;
            var r=view.FilterTextRect(size);
            filter.Size=new Size((int)Math.Round(Math.Max(20,r.Width)),(int)Math.Round(r.Height));
            layout.Move(filter,new Point((int)Math.Round(r.X),(int)Math.Round(r.Y)));
            view.Invalidate();
        }

        /// <summary>Re-reads the GH2 learning profile and rebuilds the table (Refresh action).</summary>
        internal void Reload()=>view.Reload();

        /// <summary>Number of rows currently visible after filtering (for diagnostics/tests).</summary>
        internal int VisibleRowCount=>view.VisibleCount;

        /// <summary>Summary line describing the profile and learning switches (diagnostics/tests).</summary>
        internal string SummaryText=>view.SummaryText;
    }

    /// <summary>
    /// Custom-painted statistics interior. All drawing is on the UI thread.
    /// Rows use the original component icon bitmaps from Grasshopper or
    /// plugins via ObjectProxy.Icon.DrawToBitmap; a neutral outline is shown
    /// only when a component has no icon. Wheel scrolling moves through up to
    /// 1,000 filtered entries.
    /// </summary>
    internal sealed class StatisticsView : Drawable
    {
        const float PadX=26f, PadTop=22f, FooterH=64f, TileH=68f, TileGap=12f;
        const float FilterW=246f, FilterH=36f, ToolSize=36f, ToolGap=8f;
        const float HeadRowH=34f, RowH=38f;
        readonly StatisticsForm owner;
        readonly PaletteTheme theme=new PaletteTheme(UiStyle.LayoutDetailed,UiStyle.DesignGrasshopper,UiStyle.AccentFollowGrasshopper);
        readonly Font h1Font=SystemFonts.Bold(16.5f);
        readonly Font subFont=SystemFonts.Default(9.5f);
        readonly Font tileLabelFont=SystemFonts.Bold(7.5f);
        readonly Font tileNumFont=SystemFonts.Bold(21);
        readonly Font tileSmallFont=SystemFonts.Default(8.5f);
        readonly Font chipFont=SystemFonts.Bold(7.5f);
        readonly Font headFont=SystemFonts.Bold(7.5f);
        readonly Font rowFont=SystemFonts.Default(9.75f);
        readonly Font rowPortFont=SystemFonts.Default(9);
        readonly Font rowVotesFont=SystemFonts.Bold(9.75f);
        readonly Font btnFont=SystemFonts.Bold(9.5f);
        readonly Font emptyTitleFont=SystemFonts.Bold(11);
        readonly Font smallFont=SystemFonts.Default(8.5f);
        readonly Color white=Color.FromArgb(255,255,255);
        readonly Color tileHead=Color.FromArgb(241,243,245);

        /// <summary>One learned direction shown as a row (source socket → suggested target).</summary>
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
        int definitions,uses,eligible,maxFiles;
        string filterText="";
        int scroll,hoverRow=-1;
        bool hoverRefresh,hoverClose;
        bool disposed;

        /// <summary>Number of rows visible after filtering (capped at 1,000).</summary>
        internal int VisibleCount=>visible.Count;
        /// <summary>Summary line describing the profile and learning switches.</summary>
        internal string SummaryText{get;private set;}=string.Empty;

        /// <summary>Builds the view and loads the current GH2 profile.</summary>
        internal StatisticsView(StatisticsForm owner)
        {
            this.owner=owner;
            BackgroundColor=Color.FromArgb(248,249,250);
            Paint+=OnPaint;
            MouseMove+=OnMouseMove;
            MouseLeave+=(s,e)=>{
                if(hoverRow!=-1 || hoverRefresh || hoverClose){
                    hoverRow=-1;hoverRefresh=false;hoverClose=false;Cursor=Cursors.Default;Invalidate();
                }
            };
            MouseDown+=(s,e)=>{
                if((e.Buttons & MouseButtons.Primary)==0)return;
                if(RefreshRect(Width,Height).Contains(e.Location)){Reload();return;}
                if(CloseRect(Width,Height).Contains(e.Location)){owner.Close();return;}
            };
            MouseWheel+=(s,e)=>{
                if(visible.Count<=MaxVisible(Height))return;
                float raw=e.Delta.Height!=0?e.Delta.Height:e.Delta.Width;
                if(raw==0)return;
                int delta=raw>0?-3:3;
                scroll=Math.Max(0,Math.Min(MaxVisible(Height)>0?visible.Count-MaxVisible(Height):0,scroll+delta));
                hoverRow=-1;
                e.Handled=true;
                Invalidate();
            };
            Reload();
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
        /// <summary>Re-reads the separate GH2 learning profile and rebuilds summary and rows.</summary>
        internal void Reload()
        {
            try{
                var profile=Gh2Learning.Snapshot();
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
                var prefs=Gh2Preferences.Current;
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
                        SourceName=Name(tip.Owner),TargetName=Name(tip.Target),
                        Port=(tip.Reverse?"Input ":"Output ")+(tip.Port+1),Files=tip.Files
                    });
                    if(tip.Files>maxFiles)maxFiles=tip.Files;
                }
                SummaryText=string.Format(
                    "{0} definitions  \u00b7  {1} recorded wires  \u00b7  {2} eligible directions. Recording {3}; statistical ranking {4}.",
                    definitions,uses,eligible,prefs.ContinuousLearning?"on":"off",prefs.StatisticalRanking?"on":"off");
            }catch(Exception ex){
                definitions=uses=eligible=maxFiles=0;
                all.Clear();
                SummaryText="Could not read the GH2 learning profile: "+ex.Message;
            }
            ApplyFilter();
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

        /// <summary>Resolves a proxy ID to its component name, cached per view.</summary>
        string Name(Guid id)
        {
            string name;
            if(names.TryGetValue(id,out name))return name;
            try{
                var proxy=ObjectProxies.FindById(id);
                name=proxy?.Nomen?.Name;
            }catch(Exception ex){Debug.WriteLine(ex);name=null;}
            if(string.IsNullOrEmpty(name))name=id.ToString();
            names[id]=name;
            return name;
        }

        /// <summary>
        /// Returns the component's original icon bitmap at 20 px on white,
        /// cached per proxy ID. The glyph is never recolored or replaced.
        /// </summary>
        Bitmap IconFor(Guid id)
        {
            if(disposed)return null;
            Bitmap icon;
            if(icons.TryGetValue(id,out icon))return icon;
            try{
                icon=ObjectProxies.FindById(id)?.Icon?.DrawToBitmap(new Size(20,20),2,white);
            }catch(Exception ex){Debug.WriteLine(ex);icon=null;}
            icons[id]=icon;
            return icon;
        }

        /// <summary>Disposes cached icon bitmaps when the window closes.</summary>
        internal void DisposeAssets()
        {
            if(disposed)return;
            disposed=true;
            foreach(var icon in icons.Values)icon?.Dispose();
            icons.Clear();
        }

        // ------------------------------------------------------------ input
        /// <summary>Updates hover highlights for rows and tool buttons.</summary>
        void OnMouseMove(object sender,MouseEventArgs e)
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
                Cursor=pointer?Cursors.Pointer:Cursors.Default;
                Invalidate();
            }
        }

        // ------------------------------------------------------------ paint
        /// <summary>Paints the complete statistics window interior.</summary>
        void OnPaint(object sender,PaintEventArgs e)
        {
            var g=e.Graphics;
            g.AntiAlias=true;
            float w=Width, h=Height;
            using(var bg=new SolidBrush(theme.Paper))g.FillRectangle(bg,0,0,w,h);

            // Header: title, subtitle, filter field and refresh button.
            UiDraw.DrawText(g,h1Font,theme.Ink,"Learning statistics",PadX,PadTop+14);
            UiDraw.DrawText(g,subFont,theme.Muted,"Grasshopper 2 \u00b7 stored separately from Grasshopper 1",PadX,PadTop+38);
            var field=FilterFieldRect(w);
            UiDraw.FillRound(g,field,5f,white);
            UiDraw.DrawRound(g,field,5f,Color.FromArgb(201,206,212),1.5f);
            using(var pen=new Pen(theme.Muted,1.8f)){
                float gx=field.X+18, gy=field.Y+field.Height/2f;
                g.DrawEllipse(pen,gx-5f,gy-5.5f,9f,9f);
                g.DrawLine(pen,gx+2.2f,gy+2.4f,gx+5.8f,gy+6f);
            }
            var refresh=RefreshRect(w,h);
            UiDraw.FillRound(g,refresh,5f,hoverRefresh?tileHead:white);
            UiDraw.DrawRound(g,refresh,5f,Color.FromArgb(201,206,212),1.5f);
            DrawRefreshIcon(g,refresh);

            // Summary tiles.
            float tilesW=w-2*PadX, tileW=(tilesW-3*TileGap)/4f;
            var prefs=Gh2Preferences.Current;
            for(int i=0;i<4;i++){
                var r=new RectangleF(PadX+i*(tileW+TileGap),TilesTop,tileW,TileH);
                UiDraw.FillRound(g,r,6f,white);
                UiDraw.DrawRound(g,r,6f,theme.Edge,1f);
                string label=i==0?"DEFINITIONS":i==1?"RECORDED WIRES":i==2?"ELIGIBLE DIRECTIONS":"STATUS";
                UiDraw.DrawSpaced(g,tileLabelFont,theme.Muted,label,r.X+14,r.Y+16,1.2f);
                if(i<3){
                    string number=i==0?definitions.ToString():i==1?uses.ToString():eligible.ToString();
                    string caption=i==0?"saved locally":i==1?"confirmed after 2 s":"at least two uses";
                    UiDraw.DrawText(g,tileNumFont,theme.Ink,number,r.X+14,r.Y+44);
                    float nw=tileNumFont.MeasureString(number).Width;
                    UiDraw.DrawText(g,tileSmallFont,theme.Muted,UiDraw.Fit(g,tileSmallFont,caption,Math.Max(10,r.Width-28-nw-6)),r.X+14+nw+7,r.Y+48);
                }else{
                    float cx=r.X+14;
                    cx+=DrawChip(g,cx,r.Y+44,prefs.ContinuousLearning?"Recording on":"Recording off",prefs.ContinuousLearning)+6;
                    DrawChip(g,cx,r.Y+44,prefs.StatisticalRanking?"Ranking on":"Ranking off",prefs.StatisticalRanking);
                }
            }

            // Table card.
            float tableTop=TableTop, tableBottom=TableBottom(h);
            var table=new RectangleF(PadX,tableTop,tilesW,Math.Max(60,tableBottom-tableTop));
            UiDraw.FillRound(g,table,6f,white);
            UiDraw.DrawRound(g,table,6f,theme.Edge,1f);
            using(var clip=UiDraw.RoundRect(table,6f)){
                // header row
                g.SetClip(clip);
                using(var headBg=new SolidBrush(tileHead))g.FillRectangle(headBg,table.X+1,table.Y+1,table.Width-2,HeadRowH-1);
                using(var rule=new Pen(theme.Rule,1f))g.DrawLine(rule,table.X+1,table.Y+HeadRowH,table.Right-1,table.Y+HeadRowH);
                float wSrc=table.Width*0.28f, wPort=table.Width*0.14f, wTgt=table.Width*0.28f;
                float xSrc=table.X+14, xPort=table.X+wSrc, xTgt=table.X+wSrc+wPort;
                float votesRight=table.Right-14;
                float hy=table.Y+HeadRowH/2f;
                UiDraw.DrawSpaced(g,headFont,theme.Muted,"SOURCE",xSrc,hy,1.2f);
                UiDraw.DrawSpaced(g,headFont,theme.Muted,"TARGET PORT",xTgt+wTgt,hy,1.2f);
                UiDraw.DrawSpaced(g,headFont,theme.Muted,"SOURCE PORT",xPort,hy,1.2f);
                UiDraw.DrawSpaced(g,headFont,theme.Muted,"SUGGESTED TARGET",xTgt,hy,1.2f);
                float vw=UiDraw.SpacedWidth(g,headFont,"VOTES",1.2f);
                UiDraw.DrawSpaced(g,headFont,theme.Muted,"VOTES",votesRight-vw,hy,1.2f);

                // rows area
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
                            using(var bg=new SolidBrush(UiDraw.Mix(theme.Paper,theme.Accent,0.12)))g.FillRectangle(bg,table.X+1,y,table.Width-2,RowH);
                            using(var bar=new SolidBrush(theme.Accent))g.FillRectangle(bar,table.X+1,y,2f,RowH);
                        }
                        using(var rule=new Pen(theme.Rule,1f))
                            g.DrawLine(rule,table.X+10,y+RowH-1,table.Right-10,y+RowH-1);
                        float cy=y+RowH/2f;
                        // source icon + name
                        var srcIcon=IconFor(row.SourceId);
                        if(srcIcon!=null)g.DrawImage(srcIcon,new RectangleF(xSrc,cy-10,20,20));
                        else DrawIconFallback(g,xSrc,cy-9);
                        UiDraw.DrawText(g,rowFont,theme.Ink,UiDraw.Fit(g,rowFont,row.SourceName,wSrc-14-20-9-8),xSrc+28,cy);
                        // port
                        UiDraw.DrawText(g,rowPortFont,theme.Muted,UiDraw.Fit(g,rowPortFont,row.Port,wPort-10),xPort,cy);
                        // target icon + name
                        UiDraw.DrawText(g,rowPortFont,theme.Muted,UiDraw.Fit(g,rowPortFont,row.TargetPort,table.Width*.14f-8),xTgt+wTgt,cy);
                        var tgtIcon=IconFor(row.TargetId);
                        if(tgtIcon!=null)g.DrawImage(tgtIcon,new RectangleF(xTgt,cy-10,20,20));
                        else DrawIconFallback(g,xTgt,cy-9);
                        UiDraw.DrawText(g,rowFont,theme.Ink,UiDraw.Fit(g,rowFont,row.TargetName,wTgt-20-9-8),xTgt+28,cy);
                        // votes + strength bar
                        float barX=votesRight-barW;
                        var track=new RectangleF(barX,cy-2.5f,barW,5);
                        UiDraw.FillRound(g,track,2.5f,Color.FromArgb(237,240,242));
                        float fraction=maxFiles>0?Math.Max(0.06f,Math.Min(1f,row.Files/(float)maxFiles)):0f;
                        if(fraction>0){
                            using(var fill=new SolidBrush(theme.Accent))
                                UiDraw.FillRound(g,new RectangleF(barX,cy-2.5f,Math.Max(4,barW*fraction),5),2.5f,fill);
                        }
                        string votes=row.Files.ToString();
                        float numW=rowVotesFont.MeasureString(votes).Width;
                        UiDraw.DrawText(g,rowVotesFont,theme.Ink,votes,barX-10-numW,cy);
                    }
                }
                g.ResetClip();
                // scrollbar when more rows than fit
                if(visible.Count>maxVis && maxVis>0){
                    float trackTop=firstRow+6, trackH=Math.Max(20,tableBottom-firstRow-12);
                    float trackX=table.X+table.Width-7;
                    UiDraw.FillRound(g,new RectangleF(trackX,trackTop,4,trackH),2f,Color.FromArgb(237,240,242));
                    float thumbH=Math.Max(20,trackH*maxVis/visible.Count);
                    float thumbY=trackTop+(trackH-thumbH)*(scroll/(float)Math.Max(1,visible.Count-maxVis));
                    using(var thumb=new SolidBrush(UiDraw.Alpha(theme.Accent,190)))
                        UiDraw.FillRound(g,new RectangleF(trackX,thumbY,4,thumbH),2f,thumb);
                }
                g.ResetClip();
            }

            // Footer note + Close button.
            string note=visible.Count>=1000?"Showing first 1000 entries \u00b7 Filter matches component names"
                :(all.Count==0?"No entries yet \u00b7 Filter matches component names"
                :"Showing all "+visible.Count+" entries \u00b7 Filter matches component names");
            UiDraw.DrawText(g,smallFont,theme.Muted,note,PadX,h-FooterH/2f);
            var close=CloseRect(w,h);
            UiDraw.FillRound(g,close,5f,hoverClose?tileHead:white);
            UiDraw.DrawRound(g,close,5f,theme.Ink,1.5f);
            string closeText="Close";
            float cw=btnFont.MeasureString(closeText).Width;
            UiDraw.DrawText(g,btnFont,theme.Ink,closeText,close.X+(close.Width-cw)/2f,close.Y+close.Height/2f);
        }

        /// <summary>Draws a chip with a leading status dot (amber for on, warm grey for off).</summary>
        float DrawChip(Graphics g,float x,float centerY,string text,bool on)
        {
            float tw=chipFont.MeasureString(text).Width;
            float width=tw+24, height=22;
            var r=new RectangleF(x,centerY-height/2f,width,height);
            UiDraw.FillRound(g,r,height/2f,on?Color.FromArgb(255,232,179):Color.FromArgb(241,231,214));
            using(var dot=new SolidBrush(on?Color.FromArgb(230,119,0):Color.FromArgb(180,155,120)))
                g.FillEllipse(dot,x+9,centerY-3.5f,7,7);
            UiDraw.DrawText(g,chipFont,on?Color.FromArgb(122,75,0):Color.FromArgb(122,106,86),text,x+20,centerY);
            return width;
        }

        /// <summary>Draws the circular-arrow refresh glyph inside its button.</summary>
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
        {
            UiDraw.DrawRound(g,new RectangleF(x+1,y+1,18,18),3f,theme.Muted,1f);
        }

        /// <summary>Draws the empty-state message inside the table.</summary>
        void DrawEmptyState(Graphics g,RectangleF table,float firstRow,bool noProfile)
        {
            float cx=table.X+table.Width/2f;
            float cy=firstRow+(table.Bottom-firstRow)/2f;
            string title=noProfile?"No learned connections yet":"No entries match the filter";
            string hint=noProfile?"Enable Continuous learning and keep a new wire connected for 2 seconds.":"Try a different component name.";
            UiDraw.DrawTextCentered(g,emptyTitleFont,theme.Ink,title,cx,cy-10);
            var lines=UiDraw.WrapLines(g,smallFont,hint,Math.Max(80,table.Width-80));
            float ly=cy+12;
            foreach(var line in lines){
                UiDraw.DrawTextCentered(g,smallFont,theme.Muted,line,cx,ly);
                ly+=16;
            }
        }
    }
}
