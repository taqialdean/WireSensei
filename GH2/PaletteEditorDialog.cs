// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Diagnostics;
using Eto.Forms;
using PickerControl=Grasshopper2.UI.ColourPicker.ColourPickerControl;
using PickerLayout=Grasshopper2.UI.ColourPicker.PickerLayout;
using Space=Grasshopper2.Types.Colour.Space;
using Colour=Grasshopper2.Types.Colour.Colour;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Custom palette editor opened from Options &gt; Appearance (New/Edit).
    /// Minimal design: name field, Background/Text/Selection role tabs, a
    /// native-GH2-style 3D colour cube picker (top face saturation/value, left
    /// face hue/value, right face hue/saturation), live preview card, hex/RGB
    /// readout and Cancel/Apply. Apply hands an edited copy back to the
    /// Options draft, which persists only when Options is saved.
    /// </summary>
    internal sealed class PaletteEditorDialog : Form
    {
        readonly CustomPalette target;
        readonly Action<CustomPalette> apply;
        readonly Func<string,bool> nameTaken;
        readonly TextBox nameBox=new TextBox();
        readonly PixelLayout layout=new PixelLayout();
        readonly PaletteEditorView view;
        readonly bool isNew;
        /// <summary>Picker colour space: 0 RGB, 1 HSV (driven by the button toggle).</summary>
        int mode;
        PickerControl picker;

        /// <summary>Current picker colour space (0 = RGB, 1 = HSV) for diagnostics.</summary>
        internal int Mode=>mode;

        /// <summary>Creates the editor for a copy of <paramref name="palette"/>.</summary>
        internal PaletteEditorDialog(CustomPalette palette,bool isNew,Action<CustomPalette> apply,Func<string,bool> nameTaken)
        {
            this.target=palette==null?new CustomPalette():palette.Clone();
            this.apply=apply;
            this.nameTaken=nameTaken;
            this.isNew=isNew;
            Title=isNew?"New palette":"Edit palette";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            Resizable=false;
            ShowInTaskbar=false;

            BackgroundColor=Color.FromArgb(255,255,255);
            view=new PaletteEditorView(this,target,isNew);
            nameBox.ShowBorder=false;
            nameBox.BackgroundColor=Color.FromArgb(255,255,255);
            nameBox.TextColor=Color.FromArgb(17,20,24);
            nameBox.Font=SystemFonts.Default(11);
            nameBox.PlaceholderText="Palette name";
            nameBox.MaxLength=32;
            nameBox.Text=target.Name;
            nameBox.TextChanged+=(s,e)=>{
                target.Name=nameBox.Text??"";
                view.ClearError();
                view.Invalidate();
            };
            layout.Add(view,0,0);
            layout.Add(nameBox,0,0);
            mode=0;
            BuildPicker();
            Content=layout;
            SizeChanged+=(s,e)=>LayoutChildren();
            Shown+=(s,e)=>{LayoutChildren();nameBox.Focus();};
            KeyDown+=(s,e)=>{
                if(e.Key==Keys.Escape){e.Handled=true;Close();}
                else if(e.Key==Keys.Enter && !nameBox.HasFocus){e.Handled=true;Apply();}
            };
            LayoutChildren();
        }

        /// <summary>
        /// Switches the picker between RGB (0) and HSV (1). Called by the
        /// painted button-style toggle in the editor view; the native picker is
        /// rebuilt in the new colour space and the selected button updates.
        /// </summary>
        internal void SelectMode(int index)
        {
            index=Math.Max(0,Math.Min(1,index));
            if(index==mode)return;
            mode=index;
            BuildPicker();
            view.Invalidate();
        }

        /// <summary>Builds/replaces the native colour picker for the current RGB or HSV mode.</summary>
        void BuildPicker()
        {
            if(picker!=null){
                // GH2 queues its final redraw on the UI dispatcher after input.
                var previous=picker;
                layout.Remove(previous);
                Application.Instance.AsyncInvoke(previous.Dispose);
            }
            var space=mode==1?Space.Hsv:Space.Rgb;
            picker=new PickerControl(Colour.FromEto(Color.FromArgb(view.RoleColor)),
                PickerLayout.ChannelSliders|PickerLayout.AlphaSlider,space,null,false);
            var size=picker.IdealSize;
            picker.Size=size;
            view.PreviewLeft=30+size.Width+30;
            ClientSize=new Size(view.PreviewLeft+320,Math.Max(540,230+size.Height+78));
            layout.Add(picker,30,230);
            var active=picker;
            picker.Picker.ImpliedColourChanged+=(s,e)=>{
                if(active!=picker)return;
                view.RoleColor=picker.Picker.ImpliedColour.ToArgb();
                view.Invalidate();
            };
            LayoutChildren();
        }

        internal void SyncPicker()=>BuildPicker();

        /// <summary>Aligns the native name field inside its painted underline box.</summary>
        void LayoutChildren()
        {
            var size=ClientSize;
            if(size.Width<1 || size.Height<1)return;
            view.Size=size;
            var r=view.NameTextRect(size);
            layout.Move(nameBox,new Point((int)r.X,(int)r.Y));
            nameBox.Size=new Size((int)r.Width,(int)r.Height);
            view.Invalidate();
        }

        /// <summary>Validates the name and hands the edited palette back to Options.</summary>
        internal void Apply()
        {
            string name=(nameBox.Text??"").Trim();
            if(name.Length==0){view.SetError("Enter a palette name.");return;}
            if(name.Length>32)name=name.Substring(0,32);
            if(nameTaken!=null && nameTaken(name)){view.SetError("That palette name is already in use.");return;}
            target.Name=name;
            try{apply?.Invoke(target.Clone());}catch(Exception ex){Debug.WriteLine(ex);}
            Close();
        }
    }

    /// <summary>Custom-painted palette editor interior with a 3D colour cube picker.</summary>
    internal sealed class PaletteEditorView : Drawable
    {
        internal int PreviewLeft;
        readonly PaletteEditorDialog dialog;
        readonly CustomPalette target;
        readonly bool isNew;
        readonly Font h1Font=SystemFonts.Bold(16);
        readonly Font subFont=SystemFonts.Default(9.5f);
        readonly Font captionFont=SystemFonts.Bold(8.5f);
        readonly Font bodyFont=SystemFonts.Default(10);
        readonly Font bodyBoldFont=SystemFonts.Bold(10);
        readonly Font smallFont=SystemFonts.Default(8.5f);
        readonly Font hexFont=SystemFonts.Bold(12);
        readonly Color ink=Color.FromArgb(17,20,24);
        readonly Color muted=Color.FromArgb(118,126,135);
        readonly Color hair=Color.FromArgb(236,238,240);
        readonly Color edge=Color.FromArgb(213,218,223);
        int role; // 0 Background, 1 Text, 2 Selection
        int hoverMode=-1;
        string error;

        /// <summary>Builds the picker for a palette copy and starts on the Selection color.</summary>
        internal PaletteEditorView(PaletteEditorDialog dialog,CustomPalette target,bool isNew)
        {
            this.dialog=dialog;
            this.target=target;
            this.isNew=isNew;
            TabStop=true;
            BackgroundColor=Color.FromArgb(255,255,255);
            role=2;
            Paint+=OnPaint;
            MouseDown+=OnMouseDown;
            MouseMove+=(s,e)=>{
                int next=-1;
                var modes=ModeRects();
                for(int i=0;i<modes.Length;i++)if(modes[i].Contains(e.Location)){next=i;break;}
                if(next!=hoverMode){hoverMode=next;Cursor=next>=0?Cursors.Pointer:Cursors.Default;Invalidate();}
            };
            MouseLeave+=(s,e)=>{if(hoverMode!=-1){hoverMode=-1;Cursor=Cursors.Default;Invalidate();}};
        }

        /// <summary>Inner text-box rectangle for the native name field.</summary>
        internal RectangleF NameTextRect(Size size)=>new RectangleF(34,91,332,24);
        /// <summary>Sets an inline validation message under the name field.</summary>
        internal void SetError(string message){error=message;Invalidate();}
        /// <summary>Clears the inline validation message when the name changes.</summary>
        internal void ClearError(){if(error!=null){error=null;Invalidate();}}

        internal int RoleColor
        {
            get{return role==0?target.Paper:role==1?target.Ink:target.Highlight;}
            set{
                if(role==0)target.Paper=value;else if(role==1)target.Ink=value;else target.Highlight=value;
            }
        }
        Color Accent=>Color.FromArgb(target.Highlight);

        void SelectRole(int next)
        {
            role=next;
            dialog.SyncPicker();
            Invalidate();
        }

        static string Hex(int argb)=>"#"+(argb&0xffffff).ToString("X6");

        // ------------------------------------------------------------ input
        RectangleF[] RoleRects()=>new[]{
            new RectangleF(24,142,108,34),
            new RectangleF(150,142,48,34),
            new RectangleF(210,142,92,34)
        };
        /// <summary>Two equal button-like segments for the RGB (left) and HSV (right) colour-space choice.</summary>
        RectangleF[] ModeRects()=>new[]{
            new RectangleF(30,188,147,26),
            new RectangleF(185,188,147,26)
        };
        RectangleF CancelRect=>new RectangleF(Width-30-62-10-58,Height-50,62,32);
        RectangleF ApplyRect=>new RectangleF(Width-30-62,Height-50,62,32);

        /// <summary>Starts dragging a cube face or clicks role/mode/footer controls.</summary>
        void OnMouseDown(object sender,MouseEventArgs e)
        {
            if((e.Buttons & MouseButtons.Primary)==0)return;
            Focus();
            var p=e.Location;
            var modes=ModeRects();
            for(int i=0;i<modes.Length;i++)if(modes[i].Contains(p)){dialog.SelectMode(i);return;}
            var roles=RoleRects();
            for(int i=0;i<roles.Length;i++)if(roles[i].Contains(p)){SelectRole(i);return;}
            if(ApplyRect.Contains(p)){dialog.Apply();return;}
            if(CancelRect.Contains(p)){dialog.Close();return;}
        }

        // ------------------------------------------------------------ paint
        /// <summary>Paints the editor interior: heading, name underline, role tabs, 3D cube picker, preview and footer.</summary>
        void OnPaint(object sender,PaintEventArgs e)
        {
            var g=e.Graphics;
            g.AntiAlias=true;
            float w=Width, h=Height;
            using(var bg=new SolidBrush(Color.FromArgb(255,255,255)))g.FillRectangle(bg,0,0,w,h);
            var accent=Accent;
            var paper=Color.FromArgb(target.Paper);
            var paletteInk=Color.FromArgb(target.Ink);

            UiDraw.DrawText(g,h1Font,ink,isNew?"New palette":"Edit palette",30,28);
            UiDraw.DrawText(g,subFont,muted,"Choose a role, then drag in the picker to update its color and opacity.",30,54);
            UiDraw.DrawSpaced(g,captionFont,muted,"NAME",30,82,1.5f);
            using(var pen=new Pen(edge,1.2f))g.DrawLine(pen,30,118,370,118);
            if(!string.IsNullOrEmpty(error))UiDraw.DrawText(g,smallFont,Color.FromArgb(180,35,24),error,30,132);

            // Role tabs: active role bold with a 2 px accent underline.
            string[] roles={"Background","Text","Selection"};
            var rects=RoleRects();
            for(int i=0;i<3;i++){
                bool active=i==role;
                UiDraw.DrawText(g,active?bodyBoldFont:bodyFont,active?ink:muted,roles[i],rects[i].X+6,161);
                if(active)using(var pen=new Pen(accent,2f))g.DrawLine(pen,rects[i].X+4,172,rects[i].X+rects[i].Width-6,172);
            }

            // Text-button RGB / HSV toggle in the same style as the footer's
            // Apply / Cancel: the active mode is bold ink with a 2 px accent
            // underline; the inactive mode is plain muted-grey text. Clicking
            // one switches the accent underline and greys the other.
            string[] modeNames={"RGB","HSV"};
            var modeRects=ModeRects();
            for(int i=0;i<2;i++){
                bool selected=dialog.Mode==i, hov=hoverMode==i;
                if(hov)UiDraw.FillRound(g,new RectangleF(modeRects[i].X+22,modeRects[i].Y+1,modeRects[i].Width-44,modeRects[i].Height-2),2f,Color.FromArgb(250,250,250));
                var font=selected?bodyBoldFont:bodyFont;
                Color textColor=selected?ink:muted;
                float cx=modeRects[i].X+modeRects[i].Width/2f, cy=modeRects[i].Y+modeRects[i].Height/2f;
                float tw=font.MeasureString(modeNames[i]).Width;
                UiDraw.DrawTextCentered(g,font,textColor,modeNames[i],cx,cy-2);
                if(selected)using(var pen=new Pen(accent,2f))
                    g.DrawLine(pen,cx-tw/2f-3,cy+11,cx+tw/2f+3,cy+11);
            }

            float rx=PreviewLeft, rw=w-rx-30;
            UiDraw.DrawSpaced(g,captionFont,muted,"PREVIEW",rx,190,1.5f);
            var card=new RectangleF(rx,204,rw,112);
            UiDraw.FillRound(g,card,8f,paper);
            UiDraw.DrawRound(g,card,8f,UiDraw.Mix(paper,paletteInk,0.22),1f);
            UiDraw.DrawText(g,bodyBoldFont,paletteInk,"WireSensei",rx+12,220);
            var field=new RectangleF(rx+12,231,rw-24,18);
            UiDraw.FillRound(g,field,6f,UiDraw.Mix(paper,UiDraw.Mix(paper,paletteInk,0.25),1f));
            UiDraw.DrawRound(g,field,6f,UiDraw.Mix(paper,paletteInk,0.25),1f);
            var sel=new RectangleF(rx+12,255,rw-24,20);
            UiDraw.FillRound(g,sel,4f,accent);
            UiDraw.DrawText(g,smallFont,ContrastInk(accent),"Divide By Count",rx+18,265);
            UiDraw.DrawText(g,smallFont,paletteInk,"Divide Curve",rx+12,287);
            UiDraw.DrawText(g,smallFont,UiDraw.Mix(paletteInk,paper,0.42),"Divides a curve into equal segments.",rx+12,302);

            UiDraw.DrawSpaced(g,captionFont,muted,"SELECTED COLOR",rx,342,1.5f);
            UiDraw.DrawText(g,hexFont,ink,Hex(RoleColor),rx,364);
            int rgb=RoleColor;
            UiDraw.DrawText(g,smallFont,muted,"Opacity  "+Math.Round(((uint)rgb>>24)*100/255.0)+"%",rx,386);
            string[] dotNames={"Background","Text","Selection"};
            int[] dotColors={target.Paper,target.Ink,target.Highlight};
            for(int i=0;i<3;i++){
                float cy=412+i*22;
                bool active=i==role;
                using(var b=new SolidBrush(Color.FromArgb(dotColors[i])))g.FillEllipse(b,rx,cy-7,14,14);
                using(var pen=new Pen(active?ink:edge,active?1.6f:1f))g.DrawEllipse(pen,rx,cy-7,14,14);
                UiDraw.DrawText(g,smallFont,active?ink:muted,dotNames[i]+"  "+Hex(dotColors[i]),rx+22,cy);
            }

            // Footer.
            float fy=h-58;
            using(var rule=new Pen(hair,1f))g.DrawLine(rule,0,fy,w,fy);
            var cancel=CancelRect; var apply=ApplyRect;
            UiDraw.DrawTextCentered(g,bodyFont,muted,"Cancel",cancel.X+cancel.Width/2,cancel.Y+16);
            UiDraw.DrawTextCentered(g,bodyBoldFont,ink,"Apply",apply.X+apply.Width/2,apply.Y+16);
            using(var pen=new Pen(accent,2f))g.DrawLine(pen,apply.X+8,apply.Y+28,apply.Right-8,apply.Y+28);
        }

        /// <summary>Returns a contrasting text color for a filled color.</summary>
        static Color ContrastInk(Color background)
        {
            int argb=background.ToArgb();
            double lum=0.2126*((argb>>16)&255)+0.7152*((argb>>8)&255)+0.0722*(argb&255);
            return lum<140?Color.FromArgb(255,255,255):Color.FromArgb(17,20,24);
        }
    }
}
