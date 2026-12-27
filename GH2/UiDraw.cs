// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Shared Eto drawing helpers for the redesigned GH2 popup, Options and
    /// Statistics windows: rounded paths, soft layered shadows, text fitting,
    /// wrapping and letter-spaced captions. All coordinates are logical pixels
    /// and all calls run on the UI thread.
    /// </summary>
    internal static class UiDraw
    {
        /// <summary>Builds a rounded rectangle path; radius is clamped to half the smaller side.</summary>
        internal static GraphicsPath RoundRect(RectangleF r,float radius)
        {
            var path=new GraphicsPath();
            float d=Math.Min(Math.Max(0,radius)*2,Math.Min(r.Width,r.Height));
            if(d<=0.01f){
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X,r.Y,d,d,180,90);
            path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Fills a rounded rectangle with a brush.</summary>
        internal static void FillRound(Graphics g,RectangleF r,float radius,Brush brush)
        {
            using(var path=RoundRect(r,radius))g.FillPath(brush,path);
        }

        /// <summary>Fills a rounded rectangle with a solid color.</summary>
        internal static void FillRound(Graphics g,RectangleF r,float radius,Color color)
        {
            using(var brush=new SolidBrush(color))FillRound(g,r,radius,brush);
        }

        /// <summary>Draws a rounded rectangle outline.</summary>
        internal static void DrawRound(Graphics g,RectangleF r,float radius,Color color,float width=1f)
        {
            using(var path=RoundRect(r,radius))
            using(var pen=new Pen(color,width))
                g.DrawPath(pen,path);
        }

        /// <summary>Fills a rounded rectangle with a vertical top-to-bottom gradient.</summary>
        internal static void FillGradientRound(Graphics g,RectangleF r,float radius,Color top,Color bottom)
        {
            using(var path=RoundRect(r,radius))
            using(var brush=new LinearGradientBrush(r,top,bottom,90f))
                g.FillPath(brush,path);
        }

        /// <summary>
        /// Soft drop shadow approximation: layered translucent rounded fills
        /// offset downward. Eto has no blur, so three or four low-alpha layers
        /// imitate a diffuse shadow. Never used by the Minimal design.
        /// </summary>
        internal static void Shadow(Graphics g,RectangleF r,float radius,float depth,int alpha,Color color)
        {
            if(depth<=0 || alpha<=0)return;
            const int layers=4;
            for(int i=layers;i>=1;i--){
                float grow=depth*i/layers;
                int a=Math.Max(1,alpha/(i*2));
                var shadow=new RectangleF(r.X-grow*0.45f,r.Y+Math.Max(1f,depth*0.25f),r.Width+grow*0.9f,r.Height+grow*0.55f);
                using(var path=RoundRect(shadow,radius+Math.Min(grow*0.35f,8f)))
                using(var brush=new SolidBrush(ToColor(a,color)))
                    g.FillPath(brush,path);
            }
        }

        /// <summary>Draws text left-aligned in a horizontal band, vertically centred.</summary>
        internal static void DrawText(Graphics g,Font font,Brush brush,string text,float x,float centerY)
        {
            if(string.IsNullOrEmpty(text))return;
            float height=font.MeasureString("Ag").Height;
            g.DrawText(font,brush,x,centerY-height/2f,text);
        }

        /// <summary>Draws text left-aligned with a solid color brush.</summary>
        internal static void DrawText(Graphics g,Font font,Color color,string text,float x,float centerY)
        {
            using(var brush=new SolidBrush(color))DrawText(g,font,brush,text,x,centerY);
        }

        /// <summary>Draws text right-aligned so its right edge sits at right.</summary>
        internal static void DrawTextRight(Graphics g,Font font,Brush brush,string text,float right,float centerY)
        {
            if(string.IsNullOrEmpty(text))return;
            DrawText(g,font,brush,text,right-font.MeasureString(text).Width,centerY);
        }

        /// <summary>Draws text centred horizontally around centerX.</summary>
        internal static void DrawTextCentered(Graphics g,Font font,Brush brush,string text,float centerX,float centerY)
        {
            if(string.IsNullOrEmpty(text))return;
            DrawText(g,font,brush,text,centerX-font.MeasureString(text).Width/2f,centerY);
        }

        /// <summary>Draws text centred horizontally around centerX with a solid color brush.</summary>
        internal static void DrawTextCentered(Graphics g,Font font,Color color,string text,float centerX,float centerY)
        {
            using(var brush=new SolidBrush(color))DrawTextCentered(g,font,brush,text,centerX,centerY);
        }

        /// <summary>Measures letter-spaced text (used for Minimal captions and the brand wordmark).</summary>
        internal static float SpacedWidth(Graphics g,Font font,string text,float tracking)
        {
            if(string.IsNullOrEmpty(text))return 0;
            float width=0;
            foreach(var ch in text)width+=font.MeasureString(ch.ToString()).Width+tracking;
            return Math.Max(0,width-tracking);
        }

        /// <summary>Draws letter-spaced text starting at x, vertically centred on centerY.</summary>
        internal static void DrawSpaced(Graphics g,Font font,Brush brush,string text,float x,float centerY,float tracking)
        {
            if(string.IsNullOrEmpty(text))return;
            float y=centerY-font.MeasureString("Ag").Height/2f;
            float cx=x;
            foreach(var ch in text){
                var s=ch.ToString();
                g.DrawText(font,brush,cx,y,s);
                cx+=font.MeasureString(s).Width+tracking;
            }
        }

        /// <summary>Draws letter-spaced text with a solid color brush.</summary>
        internal static void DrawSpaced(Graphics g,Font font,Color color,string text,float x,float centerY,float tracking)
        {
            using(var brush=new SolidBrush(color))DrawSpaced(g,font,brush,text,x,centerY,tracking);
        }

        /// <summary>
        /// Shortens text with an ellipsis until it fits in maxWidth logical
        /// pixels; used for row names, categories and captions.
        /// </summary>
        internal static string Fit(Graphics g,Font font,string text,float maxWidth)
        {
            text=text??"";
            if(maxWidth<=0)return "";
            if(font.MeasureString(text).Width<=maxWidth)return text;
            const string ellipsis="\u2026";
            int lo=0, hi=text.Length;
            while(lo<hi){
                int mid=(lo+hi+1)/2;
                var candidate=text.Substring(0,mid).TrimEnd()+ellipsis;
                if(font.MeasureString(candidate).Width<=maxWidth)lo=mid;
                else hi=mid-1;
            }
            return lo<=0?ellipsis:text.Substring(0,lo).TrimEnd()+ellipsis;
        }

        /// <summary>
        /// Wraps text to maxWidth, splitting on whitespace and breaking an
        /// overlong single word by characters so it never overflows.
        /// </summary>
        internal static List<string> WrapLines(Graphics g,Font font,string text,float maxWidth)
        {
            var lines=new List<string>();
            if(string.IsNullOrWhiteSpace(text) || maxWidth<=0)return lines;
            var words=text.Trim().Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            var current="";
            foreach(var word in words){
                var candidate=current.Length==0?word:current+" "+word;
                if(font.MeasureString(candidate).Width<=maxWidth){current=candidate;continue;}
                if(current.Length>0){lines.Add(current);current="";}
                if(font.MeasureString(word).Width<=maxWidth){current=word;continue;}
                var piece="";
                foreach(var ch in word){
                    if(piece.Length>0 && font.MeasureString(piece+ch).Width>maxWidth){
                        lines.Add(piece);piece="";
                    }
                    piece+=ch;
                }
                current=piece;
            }
            if(current.Length>0)lines.Add(current);
            return lines;
        }

        /// <summary>Blends two opaque colors through the shared UiStyle math.</summary>
        internal static Color Mix(Color from,Color to,double amount)=>
            ToColor((int)Math.Round(255*(from.A+(to.A-from.A)*Math.Max(0,Math.Min(1,amount)))),
                Color.FromArgb(UiStyle.Blend(from.ToArgb(),to.ToArgb(),amount)));

        /// <summary>Returns the color with its alpha channel replaced.</summary>
        internal static Color Alpha(Color color,int alpha)=>ToColor(alpha,color);

        /// <summary>
        /// Rebuilds a color from an alpha and an existing color. Eto's
        /// Color.FromArgb takes (red, green, blue, alpha) - not ARGB - so
        /// channels are extracted from ToArgb() and passed in RGBA order.
        /// </summary>
        static Color ToColor(int alpha,Color color)
        {
            int argb=color.ToArgb();
            return Color.FromArgb((argb>>16)&255,(argb>>8)&255,argb&255,Math.Max(0,Math.Min(255,alpha)));
        }
    }
}
