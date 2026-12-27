// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// Branded About dialog for the Grasshopper 1 plugin: a calm cream card
    /// built around the real brush-ring logo, version/author facts, license
    /// lines and keyboard-reachable links, mirroring the GH2 About content in
    /// WinForms. Every rectangle comes from one measured layout block so the
    /// painted text and the mouse/keyboard hit rectangles cannot drift apart.
    /// </summary>
    internal sealed class AboutDialog : Form
    {
        // Layout block (logical pixels). The card width is fixed; height is
        // derived from the measured content so wrapping never clips a line.
        const int CardW=472, PadX=32, PadTop=20, PadBottom=18;
        const int LogoMaxW=408, LogoMaxH=246;
        const int VersionH=18, AuthorH=16, LinkH=24, BodyLineH=17, NoteLineH=15, ButtonH=30;
        const int LinkGap=10, BlockGap=4, BottomGap=12;

        // Brand palette sampled from the real artwork so the embedded logo
        // bitmap blends into the card without a visible rectangle seam.
        static readonly Color Cream=Color.FromArgb(253,247,240);
        static readonly Color Ink=Color.FromArgb(33,37,41);
        static readonly Color Muted=Color.FromArgb(96,96,94);
        static readonly Color Accent=Color.FromArgb(208,49,14);
        static readonly Color AccentDeep=Color.FromArgb(160,36,10);
        static readonly Color HoverFill=Color.FromArgb(250,239,229);

        readonly Font versionFont=new Font("Segoe UI",9.5f,FontStyle.Bold);
        readonly Font bodyFont=new Font("Segoe UI",9f,FontStyle.Regular);
        readonly Font linkFont=new Font("Segoe UI",10f,FontStyle.Regular);
        readonly Font smallFont=new Font("Segoe UI",8.25f,FontStyle.Regular);
        readonly Font buttonFont=new Font("Segoe UI",10f,FontStyle.Bold);
        readonly Font brandFont=new Font("Segoe UI",22f,FontStyle.Bold);

        readonly string versionLine, authorLine, licenseLine, noteLine, inspiration;
        readonly string[] linkTexts, linkUrls;
        readonly RectangleF logoRect, versionRect, authorRect, inspirationRect, licenseRect, noteRect, buttonRect;
        readonly RectangleF[] linkRects;
        readonly string[] inspirationLines, noteLines;
        readonly float contentCenterX;
        int hoverLink=-1, focusLink=-1;
        bool hoverClose, focusClose;

        /// <summary>Builds the dialog, measures its content and positions every element in reading order.</summary>
        internal AboutDialog()
        {
            var info=new Info();
            var version=UiStyle.VersionLabel(typeof(Info).Assembly.GetName().Version);
            versionLine="WireSensei  \u00b7  "+version+" beta  \u00b7  Grasshopper 1 for Rhino "+Rhino.RhinoApp.ExeVersion;
            authorLine="Created by "+info.AuthorName+"  \u00b7  \u00a9 "+info.AuthorName;
            inspiration="Inspired by wire search in Blender Geometry Nodes and reusable groups in Polymita.";
            licenseLine="GNU GPL v3 only  \u00b7  No warranty";
            noteLine="Settings and learning for this plugin are stored separately from Grasshopper 2.";
            linkTexts=new[]{
                "GitHub / taqialdean",
                "WireSensei repository",
                "Attribution and Rhino linking permission",
                "License and source code"
            };
            linkUrls=new[]{
                info.AuthorContact,
                info.AuthorContact+"/WireSensei",
                info.AuthorContact+"/WireSensei/blob/main/NOTICE",
                info.AuthorContact+"/WireSensei/tree/main"
            };

            Text="About WireSensei";
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false; MinimizeBox=false; ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;
            BackColor=Cream;
            DoubleBuffered=true;
            KeyPreview=true;
            Font=bodyFont;
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            contentCenterX=PadX+LogoMaxW/2f;

            // 1) Logo: uniform contain fit inside the max box, never upscaled
            // beyond the native 720x480 artwork; centred in the content column.
            float cursor=PadTop;
            float logoW=LogoMaxW, logoH=64f;
            var logo=Branding.FullLogo;
            if(logo!=null){
                float scale=Math.Min(1f,Math.Min(LogoMaxW/(float)logo.Width,LogoMaxH/(float)logo.Height));
                logoW=logo.Width*scale; logoH=logo.Height*scale;
            }
            logoRect=new RectangleF(PadX+(LogoMaxW-logoW)/2f,cursor,logoW,logoH);
            cursor+=logoH+8f;

            // 2) Facts: version, author, then the four links as full-width rows.
            versionRect=new RectangleF(PadX,cursor,LogoMaxW,VersionH); cursor+=VersionH+2f;
            authorRect=new RectangleF(PadX,cursor,LogoMaxW,AuthorH); cursor+=AuthorH+LinkGap;
            linkRects=new RectangleF[linkTexts.Length];
            for(int i=0;i<linkTexts.Length;i++){
                linkRects[i]=new RectangleF(PadX,cursor,LogoMaxW,LinkH);
                cursor+=LinkH;
            }
            cursor+=8f;

            // 3) Wrapped description blocks measured with the real fonts.
            using(var g=CreateGraphics()){
                var ins=Gh1Draw.Wrap(g,bodyFont,inspiration,LogoMaxW);
                inspirationLines=ins.Count==0?new[]{inspiration}:ins.ToArray();
                var note=Gh1Draw.Wrap(g,smallFont,noteLine,LogoMaxW);
                noteLines=note.Count==0?new[]{noteLine}:note.ToArray();
                inspirationRect=new RectangleF(PadX,cursor,LogoMaxW,inspirationLines.Length*BodyLineH);
                cursor+=inspirationRect.Height+BlockGap;
                licenseRect=new RectangleF(PadX,cursor,LogoMaxW,BodyLineH);
                cursor+=BodyLineH+2f;
                noteRect=new RectangleF(PadX,cursor,LogoMaxW,noteLines.Length*NoteLineH);
                cursor+=noteRect.Height+BottomGap;
                // 4) Single centred footer action (text button with accent underline).
                float buttonW=Gh1Draw.Measure(g,buttonFont,"Close")+36f;
                buttonRect=new RectangleF(contentCenterX-buttonW/2f,cursor,buttonW,ButtonH);
                cursor+=ButtonH+PadBottom;
                ClientSize=new Size(CardW,(int)Math.Ceiling(cursor));
            }
        }

        /// <summary>Paints the cream card; no child controls are used so every state is drawn by hand.</summary>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Cream);
        }

        /// <summary>Draws logo, facts, link rows and footer in their reading order with hover/focus states.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;

            var logo=Branding.FullLogo;
            if(logo!=null)g.DrawImage(logo,logoRect);
            else Gh1Draw.TextCentered(g,brandFont,Ink,"WireSensei",contentCenterX,logoRect.Y+logoRect.Height/2f);

            Gh1Draw.TextCentered(g,versionFont,Ink,versionLine,contentCenterX,versionRect.Y+versionRect.Height/2f);
            Gh1Draw.TextCentered(g,bodyFont,Muted,authorLine,contentCenterX,authorRect.Y+authorRect.Height/2f);

            for(int i=0;i<linkRects.Length;i++){
                var r=linkRects[i];
                bool hovered=i==hoverLink, focused=i==focusLink;
                if(hovered)Gh1Draw.FillRound(g,new RectangleF(r.X,r.Y+1,r.Width,r.Height-2),4,HoverFill);
                if(focused){
                    using(var path=Gh1Draw.RoundRect(new RectangleF(r.X+1,r.Y+2,r.Width-2,r.Height-4),4))
                    using(var pen=new Pen(Accent,2f))g.DrawPath(pen,path);
                }
                float w=Gh1Draw.Measure(g,linkFont,linkTexts[i]);
                float x=contentCenterX-w/2f, cy=r.Y+r.Height/2f;
                Gh1Draw.Text(g,linkFont,hovered||focused?AccentDeep:Ink,linkTexts[i],x,cy);
                using(var pen=new Pen(Accent,hovered||focused?2f:1f))
                    g.DrawLine(pen,x,r.Bottom-3.5f,x+w,r.Bottom-3.5f);
            }

            for(int i=0;i<inspirationLines.Length;i++)
                Gh1Draw.TextCentered(g,bodyFont,Ink,inspirationLines[i],contentCenterX,inspirationRect.Y+BodyLineH*(i+0.5f));
            Gh1Draw.TextCentered(g,bodyFont,Ink,licenseLine,contentCenterX,licenseRect.Y+licenseRect.Height/2f);
            for(int i=0;i<noteLines.Length;i++)
                Gh1Draw.TextCentered(g,smallFont,Muted,noteLines[i],contentCenterX,noteRect.Y+NoteLineH*(i+0.5f));

            // Footer text button: bold ink label + 2 px accent underline, faint
            // hover fill and a clear keyboard focus ring.
            if(hoverClose)Gh1Draw.FillRound(g,buttonRect,4,HoverFill);
            if(focusClose){
                using(var path=Gh1Draw.RoundRect(new RectangleF(buttonRect.X+1,buttonRect.Y+1,buttonRect.Width-2,buttonRect.Height-2),4))
                using(var pen=new Pen(Accent,2f))g.DrawPath(pen,path);
            }
            float cw=Gh1Draw.Measure(g,buttonFont,"Close");
            float cx=buttonRect.X+(buttonRect.Width-cw)/2f, ccy=buttonRect.Y+buttonRect.Height/2f-1f;
            Gh1Draw.Text(g,buttonFont,Ink,"Close",cx,ccy);
            using(var pen=new Pen(Accent,2f))
                g.DrawLine(pen,cx,buttonRect.Bottom-5.5f,cx+cw,buttonRect.Bottom-5.5f);
        }

        /// <summary>Moves the visible keyboard focus between the four links and the Close button (index 4).</summary>
        void SetFocusIndex(int index)
        {
            int total=linkRects.Length+1;
            if(index<0 || index>=total){focusLink=-1;focusClose=false;}
            else if(index==linkRects.Length){focusLink=-1;focusClose=true;}
            else {focusLink=index;focusClose=false;}
            Invalidate();
        }

        /// <summary>Tab / Shift+Tab cycle through links and Close; Enter/Space activate; Esc closes.</summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int total=linkRects.Length+1;
            if(e.KeyCode==Keys.Escape){Close();e.Handled=true;return;}
            if(e.KeyCode==Keys.Tab){
                int current=focusClose?linkRects.Length:focusLink;
                int next;
                if(current<0)next=e.Shift?total-1:0;
                else next=(current+(e.Shift?-1:1)+total)%total;
                SetFocusIndex(next);
                e.Handled=true; e.SuppressKeyPress=true;
                return;
            }
            if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){
                if(focusLink>=0 && focusLink<linkRects.Length)OpenLink(linkUrls[focusLink]);
                else if(focusClose)Close();
                e.Handled=true;
                return;
            }
            base.OnKeyDown(e);
        }

        /// <summary>Updates hover highlight and hand cursor as the pointer moves over links or Close.</summary>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hover=-1;
            for(int i=0;i<linkRects.Length;i++)if(linkRects[i].Contains(e.Location)){hover=i;break;}
            bool overClose=buttonRect.Contains(e.Location);
            if(hover!=hoverLink || overClose!=hoverClose){
                hoverLink=hover; hoverClose=overClose;
                Cursor=(hover>=0 || overClose)?Cursors.Hand:Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        /// <summary>Clears hover feedback when the pointer leaves the card.</summary>
        protected override void OnMouseLeave(EventArgs e)
        {
            if(hoverLink!=-1 || hoverClose){
                hoverLink=-1; hoverClose=false; Cursor=Cursors.Default; Invalidate();
            }
            base.OnMouseLeave(e);
        }

        /// <summary>Clicking a link row opens it; clicking Close dismisses the dialog.</summary>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Left){
                for(int i=0;i<linkRects.Length;i++)
                    if(linkRects[i].Contains(e.Location)){SetFocusIndex(i);OpenLink(linkUrls[i]);return;}
                if(buttonRect.Contains(e.Location)){Close();return;}
            }
            base.OnMouseDown(e);
        }

        /// <summary>Opens an external address in the default browser, falling back to a plain message.</summary>
        void OpenLink(string url)
        {
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(this,"Open this address in your browser\n"+url,"WireSensei");}
        }
    }
}
