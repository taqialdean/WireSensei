// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Branded About dialog for the Grasshopper 2 plugin: a calm cream card
    /// built around the real brush-ring logo, version/author facts, license
    /// lines and keyboard-reachable links. Layout, palette and states mirror
    /// the GH1 About dialog so both hosts look and behave like one product.
    /// All rectangles come from one measured layout block so paint and hit
    /// regions cannot drift apart.
    /// </summary>
    internal sealed class AboutDialog : Dialog
    {
        // Layout block (logical pixels). Width is fixed; height is derived
        // from the measured content so wrapping never clips the footer.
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

        readonly Font versionFont=SystemFonts.Bold(9.5f);
        readonly Font bodyFont=SystemFonts.Default(9f);
        readonly Font linkFont=SystemFonts.Default(10f);
        readonly Font smallFont=SystemFonts.Default(8.25f);
        readonly Font buttonFont=SystemFonts.Bold(10f);
        readonly Font brandFont=SystemFonts.Bold(22f);

        readonly string versionLine, authorLine, licenseLine, noteLine, inspiration;
        readonly string[] linkTexts, linkUrls, inspirationLines, noteLines;
        readonly RectangleF logoRect, versionRect, authorRect, inspirationRect, licenseRect, noteRect, buttonRect;
        readonly RectangleF[] linkRects;
        readonly float contentCenterX;
        int hoverLink=-1, focusLink=-1;
        bool hoverClose, focusClose;
        readonly Drawable view;

        /// <summary>Builds the dialog, measures its content and positions every element in reading order.</summary>
        internal AboutDialog()
        {
            var version=UiStyle.VersionLabel(typeof(WirePlugin).Assembly.GetName().Version);
            versionLine="WireSensei  \u00b7  "+version+" beta  \u00b7  Grasshopper 2 for Rhino "+Rhino.RhinoApp.ExeVersion;
            authorLine="Created by Taqieddin  \u00b7  \u00a9 Taqieddin";
            inspiration="Inspired by wire search in Blender Geometry Nodes and reusable groups in Polymita.";
            licenseLine="GNU GPL v3 only  \u00b7  No warranty";
            noteLine="Settings and learning for this plugin are stored separately from Grasshopper 1.";
            linkTexts=new[]{
                "GitHub / taqialdean",
                "WireSensei repository",
                "Attribution and Rhino linking permission",
                "License and source code"
            };
            linkUrls=new[]{
                "https://github.com/taqialdean",
                "https://github.com/taqialdean/WireSensei",
                "https://github.com/taqialdean/WireSensei/blob/main/NOTICE",
                "https://github.com/taqialdean/WireSensei/tree/main"
            };

            Title="About WireSensei";
            Resizable=false;
            ShowInTaskbar=false;
            Padding=new Padding(0);
            BackgroundColor=Cream;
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

            // 3) Wrapped description blocks measured with the real fonts; the
            // WrapLines helper measures through Font.MeasureString only.
            var ins=UiDraw.WrapLines(null,bodyFont,inspiration,LogoMaxW);
            inspirationLines=ins.Count==0?new[]{inspiration}:ins.ToArray();
            inspirationRect=new RectangleF(PadX,cursor,LogoMaxW,inspirationLines.Length*BodyLineH);
            cursor+=inspirationRect.Height+BlockGap;
            licenseRect=new RectangleF(PadX,cursor,LogoMaxW,BodyLineH);
            cursor+=BodyLineH+2f;
            var note=UiDraw.WrapLines(null,smallFont,noteLine,LogoMaxW);
            noteLines=note.Count==0?new[]{noteLine}:note.ToArray();
            noteRect=new RectangleF(PadX,cursor,LogoMaxW,noteLines.Length*NoteLineH);
            cursor+=noteRect.Height+BottomGap;

            // 4) Single centred footer action (text button with accent underline).
            float buttonW=buttonFont.MeasureString("Close").Width+36f;
            buttonRect=new RectangleF(contentCenterX-buttonW/2f,cursor,buttonW,ButtonH);
            cursor+=ButtonH+PadBottom;
            ClientSize=new Size(CardW,(int)Math.Ceiling(cursor));

            // One custom-painted surface handles all states; no native stock
            // LinkButton/Button controls remain to clash with the brand card.
            view=new Drawable{TabStop=true,BackgroundColor=Cream,Size=ClientSize};
            view.Paint+=(s,e)=>PaintCard(e.Graphics);
            view.MouseMove+=(s,e)=>OnPointerMove(e.Location);
            view.MouseLeave+=(s,e)=>ClearHover();
            view.MouseDown+=(s,e)=>OnPointerDown(e);
            view.KeyDown+=(s,e)=>HandleKey(e);
            Shown+=(s,e)=>{try{view.Focus();}catch(Exception ex){Debug.WriteLine(ex);}};
            KeyDown+=(s,e)=>{if(e.Key==Keys.Escape){e.Handled=true;Close();}};
            Content=view;
        }

        /// <summary>Paints the whole cream card in reading order with hover and focus states.</summary>
        void PaintCard(Graphics g)
        {
            g.Clear(Cream);
            var logo=Branding.FullLogo;
            if(logo!=null)g.DrawImage(logo,logoRect);
            else UiDraw.DrawTextCentered(g,brandFont,Ink,"WireSensei",contentCenterX,logoRect.Y+logoRect.Height/2f);

            UiDraw.DrawTextCentered(g,versionFont,Ink,versionLine,contentCenterX,versionRect.Y+versionRect.Height/2f);
            UiDraw.DrawTextCentered(g,bodyFont,Muted,authorLine,contentCenterX,authorRect.Y+authorRect.Height/2f);

            for(int i=0;i<linkRects.Length;i++){
                var r=linkRects[i];
                bool hovered=i==hoverLink, focused=i==focusLink;
                if(hovered)UiDraw.FillRound(g,new RectangleF(r.X,r.Y+1,r.Width,r.Height-2),4,HoverFill);
                if(focused)UiDraw.DrawRound(g,new RectangleF(r.X+1,r.Y+2,r.Width-2,r.Height-4),4,Accent,2f);
                float w=linkFont.MeasureString(linkTexts[i]).Width;
                float x=contentCenterX-w/2f, cy=r.Y+r.Height/2f;
                UiDraw.DrawText(g,linkFont,hovered||focused?AccentDeep:Ink,linkTexts[i],x,cy);
                using(var pen=new Pen(Accent,hovered||focused?2f:1f))
                    g.DrawLine(pen,x,r.Bottom-3.5f,x+w,r.Bottom-3.5f);
            }

            for(int i=0;i<inspirationLines.Length;i++)
                UiDraw.DrawTextCentered(g,bodyFont,Ink,inspirationLines[i],contentCenterX,inspirationRect.Y+BodyLineH*(i+0.5f));
            UiDraw.DrawTextCentered(g,bodyFont,Ink,licenseLine,contentCenterX,licenseRect.Y+licenseRect.Height/2f);
            for(int i=0;i<noteLines.Length;i++)
                UiDraw.DrawTextCentered(g,smallFont,Muted,noteLines[i],contentCenterX,noteRect.Y+NoteLineH*(i+0.5f));

            // Footer text button: bold ink label + 2 px accent underline, faint
            // hover fill and a clear keyboard focus ring.
            if(hoverClose)UiDraw.FillRound(g,buttonRect,4,HoverFill);
            if(focusClose)UiDraw.DrawRound(g,new RectangleF(buttonRect.X+1,buttonRect.Y+1,buttonRect.Width-2,buttonRect.Height-2),4,Accent,2f);
            float cw=buttonFont.MeasureString("Close").Width;
            float cx=buttonRect.X+(buttonRect.Width-cw)/2f, ccy=buttonRect.Y+buttonRect.Height/2f-1f;
            UiDraw.DrawText(g,buttonFont,Ink,"Close",cx,ccy);
            using(var pen=new Pen(Accent,2f))
                g.DrawLine(pen,cx,buttonRect.Bottom-5.5f,cx+cw,buttonRect.Bottom-5.5f);
        }

        /// <summary>Updates hover highlight and pointer cursor over links and Close.</summary>
        void OnPointerMove(PointF p)
        {
            int hover=-1;
            for(int i=0;i<linkRects.Length;i++)if(linkRects[i].Contains(p)){hover=i;break;}
            bool overClose=buttonRect.Contains(p);
            if(hover!=hoverLink || overClose!=hoverClose){
                hoverLink=hover; hoverClose=overClose;
                view.Cursor=(hover>=0 || overClose)?Cursors.Pointer:Cursors.Default;
                view.Invalidate();
            }
        }

        /// <summary>Clears hover feedback when the pointer leaves the card.</summary>
        void ClearHover()
        {
            if(hoverLink!=-1 || hoverClose){
                hoverLink=-1; hoverClose=false; view.Cursor=Cursors.Default; view.Invalidate();
            }
        }

        /// <summary>Clicking a link row opens it; clicking Close dismisses the dialog.</summary>
        void OnPointerDown(MouseEventArgs e)
        {
            if((e.Buttons & MouseButtons.Primary)==0)return;
            try{view.Focus();}catch(Exception ex){Debug.WriteLine(ex);}
            for(int i=0;i<linkRects.Length;i++)
                if(linkRects[i].Contains(e.Location)){focusLink=i;focusClose=false;view.Invalidate();OpenLink(linkUrls[i]);return;}
            if(buttonRect.Contains(e.Location)){Close();return;}
        }

        /// <summary>Tab / Shift+Tab cycle through links and Close; Enter/Space activate; Esc closes.</summary>
        void HandleKey(KeyEventArgs e)
        {
            if(e.Key==Keys.Escape){e.Handled=true;Close();return;}
            if(e.Key==Keys.Tab){CycleFocus(e.Shift);e.Handled=true;return;}
            if(e.Key==Keys.Enter || e.Key==Keys.Space){if(ActivateFocused())e.Handled=true;}
        }

        /// <summary>Moves keyboard focus to the next/previous link row or the Close button (wraps around).</summary>
        internal void CycleFocus(bool backward)
        {
            int total=linkRects.Length+1;
            int current=focusClose?linkRects.Length:focusLink;
            int next=current<0?(backward?total-1:0):(current+(backward?-1:1)+total)%total;
            if(next==linkRects.Length){focusLink=-1;focusClose=true;}
            else {focusLink=next;focusClose=false;}
            view.Invalidate();
        }

        /// <summary>Activates the focused element: opens a focused link, or closes when Close is focused.</summary>
        internal bool ActivateFocused()
        {
            if(focusLink>=0 && focusLink<linkRects.Length){OpenLink(linkUrls[focusLink]);return true;}
            if(focusClose){Close();return true;}
            return false;
        }

        /// <summary>Opens an external address in the default browser.</summary>
        static void OpenLink(string url)
        {
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception ex){Debug.WriteLine(ex);}
        }
    }
}
