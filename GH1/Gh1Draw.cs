// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WireSensei
{
    /// <summary>
    /// System.Drawing ports of the GH2 UiDraw helpers shared by the redesigned
    /// GH1 Options, palette editor and statistics windows. All coordinates are
    /// logical pixels and every method runs on the WinForms UI thread.
    /// </summary>
    internal static class Gh1Draw
    {
        /// <summary>Builds a rounded-rectangle path; radius is clamped to half the smaller side.</summary>
        internal static GraphicsPath RoundRect(RectangleF r,float radius)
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
        internal static void FillRound(Graphics g,RectangleF r,float radius,Color color)
        {
            using(var path=RoundRect(r,radius))
            using(var brush=new SolidBrush(color))g.FillPath(brush,path);
        }

        /// <summary>Draws a rounded rectangle outline.</summary>
        internal static void DrawRound(Graphics g,RectangleF r,float radius,Color color,float width=1f)
        {
            using(var path=RoundRect(r,radius))
            using(var pen=new Pen(color,width))g.DrawPath(pen,path);
        }

        /// <summary>Fills a rounded rectangle with a vertical top-to-bottom gradient.</summary>
        internal static void FillGradientRound(Graphics g,RectangleF r,float radius,Color top,Color bottom)
        {
            if(top.ToArgb()==bottom.ToArgb()){FillRound(g,r,radius,top);return;}
            using(var path=RoundRect(r,radius))
            using(var brush=new LinearGradientBrush(r,top,bottom,90f))g.FillPath(brush,path);
        }

        /// <summary>Layered translucent rounded fills approximating the soft shadow used by GH2 cards.</summary>
        internal static void Shadow(Graphics g,RectangleF r,float radius,float depth,int alpha,Color color)
        {
            if(depth<=0 || alpha<=0)return;
            const int layers=4;
            for(int i=layers;i>=1;i--){
                float grow=depth*i/layers;
                int a=Math.Max(1,alpha/(i*2));
                var shadow=new RectangleF(r.X-grow*0.45f,r.Y+Math.Max(1f,depth*0.25f),r.Width+grow*0.9f,r.Height+grow*0.55f);
                using(var path=RoundRect(shadow,radius+Math.Min(grow*0.35f,8f)))
                using(var brush=new SolidBrush(Alpha(color,a)))g.FillPath(brush,path);
            }
        }

        /// <summary>Measures text with generic typographic metrics (no GDI+ padding).</summary>
        internal static float Measure(Graphics g,Font font,string text)
        {
            if(string.IsNullOrEmpty(text))return 0;
            return g.MeasureString(text,font,10000,StringFormat.GenericTypographic).Width;
        }

        /// <summary>Draws left-aligned text vertically centred on centerY.</summary>
        internal static void Text(Graphics g,Font font,Color color,string text,float x,float centerY)
        {
            if(string.IsNullOrEmpty(text))return;
            var size=g.MeasureString(text,font,10000,StringFormat.GenericTypographic);
            using(var brush=new SolidBrush(color))
                g.DrawString(text,font,brush,x,centerY-size.Height/2f,StringFormat.GenericTypographic);
        }

        /// <summary>Draws right-aligned text whose right edge sits at right.</summary>
        internal static void TextRight(Graphics g,Font font,Color color,string text,float right,float centerY)
            =>Text(g,font,color,text,right-Measure(g,font,text),centerY);

        /// <summary>Draws text centred horizontally on centerX.</summary>
        internal static void TextCentered(Graphics g,Font font,Color color,string text,float centerX,float centerY)
            =>Text(g,font,color,text,centerX-Measure(g,font,text)/2f,centerY);

        /// <summary>Approximate rendered width of a word space for letter-spaced captions.</summary>
        static float SpaceWidth(Font font)=>font.SizeInPoints*96f/72f*0.28f;

        /// <summary>Measures text including extra tracking per character.</summary>
        internal static float SpacedWidth(Graphics g,Font font,string text,float tracking)
        {
            if(string.IsNullOrEmpty(text))return 0;
            float width=0;
            foreach(var ch in text)width+=(ch==' '?SpaceWidth(font):Measure(g,font,ch.ToString()))+tracking;
            return Math.Max(0,width-tracking);
        }

        /// <summary>Draws letter-spaced text starting at x, vertically centred on centerY.</summary>
        internal static void Spaced(Graphics g,Font font,Color color,string text,float x,float centerY,float tracking)
        {
            if(string.IsNullOrEmpty(text))return;
            using(var brush=new SolidBrush(color)){
                var size=g.MeasureString("Ag",font,10000,StringFormat.GenericTypographic);
                float y=centerY-size.Height/2f, cx=x;
                foreach(var ch in text){
                    if(ch==' '){cx+=SpaceWidth(font)+tracking;continue;}
                    var s=ch.ToString();
                    g.DrawString(s,font,brush,cx,y,StringFormat.GenericTypographic);
                    cx+=Measure(g,font,s)+tracking;
                }
            }
        }

        /// <summary>Shortens text with an ellipsis until it fits maxWidth pixels.</summary>
        internal static string Fit(Graphics g,Font font,string text,float maxWidth)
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

        /// <summary>Wraps text to maxWidth, splitting long words by characters so nothing overflows.</summary>
        internal static List<string> Wrap(Graphics g,Font font,string text,float maxWidth)
        {
            var lines=new List<string>();
            if(string.IsNullOrWhiteSpace(text) || maxWidth<=0)return lines;
            var words=text.Trim().Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            var current="";
            foreach(var word in words){
                var candidate=current.Length==0?word:current+" "+word;
                if(Measure(g,font,candidate)<=maxWidth){current=candidate;continue;}
                if(current.Length>0){lines.Add(current);current="";}
                if(Measure(g,font,word)<=maxWidth){current=word;continue;}
                var piece="";
                foreach(var ch in word){
                    if(piece.Length>0 && Measure(g,font,piece+ch)>maxWidth){lines.Add(piece);piece="";}
                    piece+=ch;
                }
                current=piece;
            }
            if(current.Length>0)lines.Add(current);
            return lines;
        }

        /// <summary>Blends two opaque colors through the shared UiStyle math.</summary>
        internal static Color Mix(Color from,Color to,double amount)
        {
            int argb=UiStyle.Blend(from.ToArgb(),to.ToArgb(),amount);
            return Color.FromArgb(255,(argb>>16)&255,(argb>>8)&255,argb&255);
        }

        /// <summary>Returns a copy of a color with a new alpha channel.</summary>
        internal static Color Alpha(Color color,int alpha)
            =>Color.FromArgb(Math.Max(0,Math.Min(255,alpha)),color.R,color.G,color.B);

        /// <summary>Returns readable near-white or near-black text for a filled color.</summary>
        internal static Color ContrastInk(Color background)
        {
            double lum=0.2126*background.R+0.7152*background.G+0.0722*background.B;
            return lum<140?Color.White:Color.FromArgb(17,20,24);
        }

        /// <summary>Draws the small magnifier glyph used in search/filter fields.</summary>
        internal static void Magnifier(Graphics g,Color color,float cx,float cy,float radius,float stroke=1.7f)
        {
            using(var pen=new Pen(color,stroke)){
                g.DrawEllipse(pen,cx-radius,cy-radius-0.5f,radius*1.75f,radius*1.75f);
                g.DrawLine(pen,cx+radius*0.42f,cy+radius*0.48f,cx+radius*1.2f,cy+radius*1.25f);
            }
        }
    }
}
