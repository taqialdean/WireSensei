// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// Redesigned GH1 custom palette editor modeled on the GH2 editor: 682×698
    /// white Minimal sheet, name underline, Background/Text/Selection role
    /// tabs, a 3D colour cube + channel sliders (RGB/HSV with opacity), live
    /// preview card, selected-colour readout and Cancel/Apply footer. Apply
    /// returns a copy to the Options draft; the settings file is written only
    /// when Options itself is applied or saved.
    /// </summary>
    internal sealed class PaletteEditorDialog : Form
    {
        readonly Swatch target;
        readonly Action<Swatch> apply;
        readonly Func<string,bool> nameTaken;
        readonly bool isNew;
        readonly TextBox nameBox=new TextBox();
        /// <summary>Picker colour space: 0 RGB, 1 HSV (driven by the button-style toggle).</summary>
        int mode;
        readonly PalettePicker picker=new PalettePicker();
        readonly PaletteEditorView view;
        readonly Font nameFont=new Font("Segoe UI",11f,FontStyle.Regular);

        /// <summary>Creates the editor for an editable copy of a Swatch.</summary>
        internal PaletteEditorDialog(Swatch palette,bool isNew,Action<Swatch> apply,Func<string,bool> nameTaken)
        {
            target=OptionsDraft.Clone(palette)??new Swatch{Name="Custom palette",Paper=unchecked((int)0xFFFFFFFF),Ink=Color.FromArgb(17,20,24).ToArgb(),Highlight=Color.Teal.ToArgb()};
            this.apply=apply;
            this.nameTaken=nameTaken;
            this.isNew=isNew;
            Text=isNew?"New palette":"Edit palette";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;
            ClientSize=new Size(682,698);
            BackColor=Color.White;
            view=new PaletteEditorView(this,target,isNew){Dock=DockStyle.Fill};
            Controls.Add(view);

            // Name field sits over the painted underline; the view paints the
            // NAME caption, hairline and validation message around it.
            nameBox.BorderStyle=BorderStyle.None;
            nameBox.BackColor=Color.White;
            nameBox.ForeColor=Color.FromArgb(17,20,24);
            nameBox.Font=nameFont;
            nameBox.MaxLength=32;
            nameBox.Text=target.Name??"";
            nameBox.SetBounds(34,91,332,24);
            nameBox.TextChanged+=(s,e)=>{target.Name=nameBox.Text??"";view.ClearError();view.Invalidate();};
            view.Controls.Add(nameBox);

            // Functional GH1 3D cube/slider picker occupies the same visual slot
            // as GH2's native picker; GH1 has no GH2 ColourPickerControl.
            picker.SetBounds(30,230,302,390);
            picker.Changed=c=>{view.RoleColor=c.ToArgb();view.Invalidate();};
            view.Controls.Add(picker);
            SyncPicker();
            Shown+=(s,e)=>{nameBox.Focus();nameBox.SelectAll();};
            KeyPreview=true;
            KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape){e.Handled=true;Close();}
                else if(e.KeyCode==Keys.Enter && !nameBox.Focused){e.Handled=true;Apply();}
            };
        }

        /// <summary>Releases the local name-field font.</summary>
        protected override void Dispose(bool disposing)
        {
            if(disposing)nameFont.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Current picker colour space (0 = RGB, 1 = HSV) for diagnostics.</summary>
        internal int Mode=>mode;

        /// <summary>Switches between RGB (0) and HSV (1) from the button-style toggle and repaints.</summary>
        internal void SelectMode(int index)
        {
            index=Math.Max(0,Math.Min(1,index));
            if(index==mode)return;
            mode=index;
            picker.Rgb=mode==0;
            picker.Invalidate();
            view.Invalidate();
        }

        /// <summary>Keeps the picker synced with the currently edited role colour and mode.</summary>
        internal void SyncPicker()
        {
            picker.SetColor(Color.FromArgb(view.RoleColor));
            picker.Rgb=mode==0;
            picker.Invalidate();
        }

        /// <summary>Validates the name and returns the edited Swatch to the Options draft.</summary>
        internal void Apply()
        {
            string name=(nameBox.Text??"").Trim();
            if(name.Length==0){view.SetError("Enter a palette name.");return;}
            if(name.Length>32)name=name.Substring(0,32);
            if(nameTaken!=null && nameTaken(name)){view.SetError("That palette name is already in use.");return;}
            target.Name=name;
            try{apply?.Invoke(OptionsDraft.Clone(target));}catch(Exception ex){Debug.WriteLine(ex);}
            Close();
        }
    }

    /// <summary>
    /// Custom-painted interior of the GH1 palette editor. It paints everything
    /// except the overlaid native name field, RGB/HSV selector and picker.
    /// </summary>
    internal sealed class PaletteEditorView : Control
    {
        readonly PaletteEditorDialog dialog;
        readonly Swatch target;
        readonly bool isNew;
        readonly Font h1Font=new Font("Segoe UI",16f,FontStyle.Bold);
        readonly Font subFont=new Font("Segoe UI",9.5f,FontStyle.Regular);
        readonly Font captionFont=new Font("Segoe UI",8.5f,FontStyle.Bold);
        readonly Font bodyFont=new Font("Segoe UI",10f,FontStyle.Regular);
        readonly Font bodyBoldFont=new Font("Segoe UI",10f,FontStyle.Bold);
        readonly Font smallFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Font hexFont=new Font("Segoe UI",12f,FontStyle.Bold);
        readonly Color ink=Color.FromArgb(17,20,24);
        readonly Color muted=Color.FromArgb(118,126,135);
        readonly Color hair=Color.FromArgb(236,238,240);
        readonly Color edge=Color.FromArgb(213,218,223);
        int role=2; // 0 Background, 1 Text, 2 Selection
        int hoverMode=-1;
        string error="";

        /// <summary>Builds the painted editor interior for a Swatch copy.</summary>
        internal PaletteEditorView(PaletteEditorDialog dialog,Swatch target,bool isNew)
        {
            this.dialog=dialog;
            this.target=target;
            this.isNew=isNew;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            BackColor=Color.White;
            MouseMove+=(s,e)=>{
                int next=-1;var modes=ModeRects();
                for(int i=0;i<modes.Length;i++)if(modes[i].Contains(e.Location)){next=i;break;}
                if(next!=hoverMode){hoverMode=next;Cursor=next>=0?Cursors.Hand:Cursors.Default;Invalidate();}
            };
            MouseLeave+=(s,e)=>{if(hoverMode!=-1){hoverMode=-1;Cursor=Cursors.Default;Invalidate();}};
            MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                var p=e.Location;
                var modes=ModeRects();
                for(int i=0;i<modes.Length;i++)if(modes[i].Contains(p)){dialog.SelectMode(i);return;}
                var roles=RoleRects();
                for(int i=0;i<roles.Length;i++)if(roles[i].Contains(p)){SelectRole(i);return;}
                if(ApplyRect.Contains(p)){dialog.Apply();return;}
                if(CancelRect.Contains(p)){dialog.Close();return;}
            };
        }

        /// <summary>Releases fonts with the view.</summary>
        protected override void Dispose(bool disposing)
        {
            if(disposing){
                h1Font.Dispose();subFont.Dispose();captionFont.Dispose();bodyFont.Dispose();bodyBoldFont.Dispose();
                smallFont.Dispose();hexFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Sets an inline validation message under the name/role area.</summary>
        internal void SetError(string message){error=message??"";Invalidate();}
        /// <summary>Clears the inline validation message.</summary>
        internal void ClearError(){if(!string.IsNullOrEmpty(error)){error="";Invalidate();}}

        /// <summary>Gets or sets the ARGB value of the active Background/Text/Selection role.</summary>
        internal int RoleColor
        {
            get{return role==0?target.Paper:role==1?target.Ink:target.Highlight;}
            set{if(role==0)target.Paper=value;else if(role==1)target.Ink=value;else target.Highlight=value;}
        }

        Color Accent=>Color.FromArgb(target.Highlight);

        /// <summary>Selects a role tab and loads its colour into the picker.</summary>
        void SelectRole(int next)
        {
            role=next;
            dialog.SyncPicker();
            ClearError();
            Invalidate();
        }

        /// <summary>Formats an ARGB color as #RRGGBB for the readout.</summary>
        static string Hex(int argb)=>"#"+(argb&0xffffff).ToString("X6");

        /// <summary>Clickable role-tab rectangles matching the GH2 editor geometry.</summary>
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

        /// <summary>Paints the editor interior with System.Drawing.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            float w=Width,h=Height;
            g.Clear(Color.White);
            var accent=Accent;
            var rendered=target.Render();
            var paper=rendered.Paper;
            var paletteInk=rendered.Ink;
            var previewAccent=rendered.Highlight;

            Gh1Draw.Text(g,h1Font,ink,isNew?"New palette":"Edit palette",30,28);
            Gh1Draw.Text(g,subFont,muted,"Choose a role, then drag in the picker to update its color and opacity.",30,54);
            Gh1Draw.Spaced(g,captionFont,muted,"NAME",30,82,1.5f);
            using(var pen=new Pen(edge,1.2f))g.DrawLine(pen,30,118,370,118);
            if(!string.IsNullOrEmpty(error))Gh1Draw.Text(g,smallFont,Color.FromArgb(180,35,24),error,30,131);

            // Role tabs: active role bold with a 2 px accent underline.
            string[] roles={"Background","Text","Selection"};
            var rects=RoleRects();
            for(int i=0;i<3;i++){
                bool active=i==role;
                Gh1Draw.Text(g,active?bodyBoldFont:bodyFont,active?ink:muted,roles[i],rects[i].X+6,161);
                if(active)using(var pen=new Pen(accent,2f))g.DrawLine(pen,rects[i].X+4,172,rects[i].X+rects[i].Width-6,172);
            }

            // Text-button RGB / HSV toggle matching the footer's Apply / Cancel:
            // active mode is bold ink with a 2 px accent underline, the other
            // plain muted-grey text. No pill fills; hover only adds a faint
            // background so both words stay clearly clickable.
            string[] modeNames={"RGB","HSV"};
            var modeRects=ModeRects();
            for(int i=0;i<2;i++){
                bool selected=dialog.Mode==i, hov=hoverMode==i;
                if(hov)Gh1Draw.FillRound(g,new RectangleF(modeRects[i].X+22,modeRects[i].Y+1,modeRects[i].Width-44,modeRects[i].Height-2),2f,Color.FromArgb(250,250,250));
                var font=selected?bodyBoldFont:bodyFont;
                Color textColor=selected?ink:muted;
                float cx=modeRects[i].X+modeRects[i].Width/2f, cy=modeRects[i].Y+modeRects[i].Height/2f;
                float tw=Gh1Draw.Measure(g,font,modeNames[i]);
                Gh1Draw.TextCentered(g,font,textColor,modeNames[i],cx,cy-2);
                if(selected)using(var pen=new Pen(accent,2f))
                    g.DrawLine(pen,cx-tw/2f-3,cy+11,cx+tw/2f+3,cy+11);
            }

            // Preview column at x=362 (leaves room for the 302 px picker).
            const float rx=362;
            float rw=w-rx-30;
            Gh1Draw.Spaced(g,captionFont,muted,"PREVIEW",rx,190,1.5f);
            var card=new RectangleF(rx,204,rw,112);
            Gh1Draw.FillRound(g,card,8f,paper);
            Gh1Draw.DrawRound(g,card,8f,Gh1Draw.Mix(paper,paletteInk,0.22),1f);
            Gh1Draw.Text(g,bodyBoldFont,paletteInk,"WireSensei",rx+12,220);
            var field=new RectangleF(rx+12,231,rw-24,18);
            Gh1Draw.FillRound(g,field,6f,Gh1Draw.Mix(paper,paletteInk,0.25));
            Gh1Draw.DrawRound(g,field,6f,Gh1Draw.Mix(paper,paletteInk,0.25),1f);
            var sel=new RectangleF(rx+12,255,rw-24,20);
            Gh1Draw.FillRound(g,sel,4f,previewAccent);
            Gh1Draw.Text(g,smallFont,Gh1Draw.ContrastInk(previewAccent),"Divide By Count",rx+18,265);
            Gh1Draw.Text(g,smallFont,paletteInk,"Divide Curve",rx+12,287);
            Gh1Draw.Text(g,smallFont,Gh1Draw.Mix(paletteInk,paper,0.42),"Divides a curve into equal segments.",rx+12,302);

            Gh1Draw.Spaced(g,captionFont,muted,"SELECTED COLOR",rx,342,1.5f);
            Gh1Draw.Text(g,hexFont,ink,Hex(RoleColor),rx,364);
            int rgb=RoleColor;
            Gh1Draw.Text(g,smallFont,muted,"Opacity  "+Math.Round(((uint)rgb>>24)*100/255.0)+"%",rx,386);
            string[] dotNames={"Background","Text","Selection"};
            int[] dotColors={target.Paper,target.Ink,target.Highlight};
            for(int i=0;i<3;i++){
                float cy=412+i*22;
                bool active=i==role;
                using(var b=new SolidBrush(Color.FromArgb(dotColors[i])))g.FillEllipse(b,rx,cy-7,14,14);
                using(var pen=new Pen(active?ink:edge,active?1.6f:1f))g.DrawEllipse(pen,rx,cy-7,14,14);
                Gh1Draw.Text(g,smallFont,active?ink:muted,dotNames[i]+"  "+Hex(dotColors[i]),rx+22,cy);
            }

            // Footer rule, Cancel and accent-underlined Apply.
            float fy=h-58;
            using(var pen=new Pen(hair,1f))g.DrawLine(pen,0,fy,w,fy);
            var cancel=CancelRect;var apply=ApplyRect;
            Gh1Draw.TextCentered(g,bodyFont,muted,"Cancel",cancel.X+cancel.Width/2,cancel.Y+16);
            Gh1Draw.TextCentered(g,bodyBoldFont,ink,"Apply",apply.X+apply.Width/2,apply.Y+16);
            using(var pen=new Pen(accent,2f))g.DrawLine(pen,apply.X+8,apply.Y+28,apply.Right-8,apply.Y+28);
        }
    }

    /// <summary>
    /// Functional GH1 custom colour picker in the palette editor: a 3D cube
    /// (saturation/value front face, hue top/right faces) above four RGB or
    /// HSV channel sliders with a final opacity channel. It keeps the GH1
    /// alpha-preserving Swatch model while matching the GH2 editor slot.
    /// </summary>
    internal sealed class PalettePicker : Control
    {
        /// <summary>True in RGB slider mode; false in HSV mode.</summary>
        internal bool Rgb;
        /// <summary>Invoked whenever the selected color changes by mouse drag.</summary>
        internal Action<Color> Changed;
        Color color=Color.White;
        double h0,s=1,v=1;
        int drag=-1;
        const float CubeScale=1.45f, CubeOffsetX=26f, CubeOffsetY=8f;

        /// <summary>Builds the double-buffered picker control.</summary>
        internal PalettePicker()
        {
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            AccessibleName="Color cube and channel sliders";
        }

        /// <summary>Loads a color and derives its HSV coordinates for the cube and sliders.</summary>
        internal void SetColor(Color c)
        {
            color=c;
            int max=Math.Max(c.R,Math.Max(c.G,c.B)),min=Math.Min(c.R,Math.Min(c.G,c.B));
            if(max!=min)h0=c.GetHue()/360.0;
            s=max==0?0:1.0-min/(double)max;
            v=max/255.0;
            Invalidate();
        }

        static int Byte(double x)=>(int)Math.Round(255*Math.Max(0,Math.Min(1,x)));

        /// <summary>Builds a color from HSV with the current alpha channel.</summary>
        internal static Color Hsv(double hue,double sat,double val)
        {
            double Channel(int n){
                double k=(n+hue*6)%6;
                return val*(1-sat*Math.Max(0,Math.Min(1,Math.Min(k,4-k))));
            }
            return Color.FromArgb(Byte(Channel(5)),Byte(Channel(3)),Byte(Channel(1)));
        }

        /// <summary>Returns the gradient endpoint for one channel of the current mode.</summary>
        Color Channel(int i,double x)
        {
            if(i==3)return Color.FromArgb(Byte(x),color);
            if(Rgb)return Color.FromArgb(i==0?Byte(x):color.R,i==1?Byte(x):color.G,i==2?Byte(x):color.B);
            return Hsv(i==0?x:h0,i==0?1:i==1?x:s,i==2?x:1);
        }

        /// <summary>Paints the 3D cube plus four channel slider bars.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.FromArgb(243,244,246));

            // Cube area: translate/scale the classic GH1 cube geometry into the top 302×270 slot.
            var cubeState=g.Save();
            g.TranslateTransform(CubeOffsetX,CubeOffsetY);
            g.ScaleTransform(CubeScale,CubeScale);
            var hue=Hsv(h0,1,1);
            var far=Hsv((h0+.12)%1,1,1);
            void Face(Point[] pts,Color a,Color b,float angle){
                using(var brush=new LinearGradientBrush(new Rectangle(4,6,169,170),a,b,angle))g.FillPolygon(brush,pts);
                using(var pen=new Pen(Color.FromArgb(65,Color.Black)))g.DrawPolygon(pen,pts);
            }
            Face(new[]{new Point(5,40),new Point(38,7),new Point(172,7),new Point(139,40)},Color.White,far,0);
            Face(new[]{new Point(139,40),new Point(172,7),new Point(172,141),new Point(139,174)},far,Color.Black,90);
            var rect=new Rectangle(5,40,134,134);
            using(var brush=new LinearGradientBrush(rect,Color.White,hue,0f))g.FillRectangle(brush,rect);
            using(var brush=new LinearGradientBrush(rect,Color.Transparent,Color.Black,90f))g.FillRectangle(brush,rect);
            g.DrawRectangle(Pens.Silver,rect);
            void Thumb(double x,double y){
                var ring=new RectangleF((float)x-5,(float)y-5,10,10);
                using(var p=new Pen(Color.FromArgb(110,Color.Black),4))g.DrawEllipse(p,ring);
                using(var p=new Pen(Color.White,2))g.DrawEllipse(p,ring);
            }
            Thumb(5+134*s,174-134*v);
            Thumb(139+33*h0,40-33*h0);
            g.Restore(cubeState);

            // Four full-width channel bars under the cube, labeled RGB or HSV.
            var labels=Rgb?new[]{"Red","Green","Blue","Opacity"}:new[]{"Hue","Saturation","Value","Opacity"};
            var values=Rgb?new[]{color.R/255d,color.G/255d,color.B/255d,color.A/255d}:new[]{h0,s,v,color.A/255d};
            using(var font=new Font("Segoe UI",8.5f,FontStyle.Regular)){
                for(int i=0;i<4;i++){
                    int y=282+i*26;
                    var bar=new RectangleF(18,y,266,15);
                    if(i==3){
                        using(var check=new HatchBrush(HatchStyle.LargeCheckerBoard,Color.LightGray,Color.White))g.FillRectangle(check,bar);
                        using(var brush=new LinearGradientBrush(bar,Color.FromArgb(0,color),Color.FromArgb(255,color),0f))g.FillRectangle(brush,bar);
                    }else{
                        using(var brush=new LinearGradientBrush(bar,Channel(i,0),Channel(i,1),0f)){
                            if(i==0 && !Rgb){
                                brush.InterpolationColors=new ColorBlend(7){
                                    Colors=new[]{Channel(0,0),Channel(0,1/6d),Channel(0,2/6d),Channel(0,3/6d),Channel(0,4/6d),Channel(0,5/6d),Channel(0,1)},
                                    Positions=new[]{0f,1/6f,2/6f,3/6f,4/6f,5/6f,1f}
                                };
                            }
                            g.FillRectangle(brush,bar);
                        }
                    }
                    using(var pen=new Pen(Color.FromArgb(180,190,200),1f))g.DrawRectangle(pen,bar.X,bar.Y,bar.Width,bar.Height);
                    // Slider thumb line and value label inside the bar.
                    float tx=bar.X+(float)(bar.Width*values[i]);
                    using(var pen=new Pen(Color.White,2f))g.DrawLine(pen,tx,y+2,tx,y+13);
                    using(var pen=new Pen(Color.FromArgb(90,0,0,0),1f))g.DrawLine(pen,tx,y+2,tx,y+13);
                    string text=i==3?"Opacity  "+(int)Math.Round(values[i]*255):labels[i]+"  "+values[i].ToString("0.000");
                    var textColor=i==3?Color.FromArgb(30,34,38):labels[i]=="Hue"||labels[i]=="Red"?Color.White:(i==2&&Rgb?Color.White:Color.FromArgb(30,34,38));
                    Gh1Draw.Text(g,font,textColor,text,bar.X+7,y+bar.Height/2f);
                }
            }
        }

        /// <summary>Starts dragging either the cube (SV/hue) or one channel slider.</summary>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            if(e.Y>=278){
                int row=(e.Y-282)/26;
                drag=10+Math.Max(0,Math.Min(3,row));
                Capture=true;OnMouseMove(e);return;
            }
            double x=(e.X-CubeOffsetX)/CubeScale, y=(e.Y-CubeOffsetY)/CubeScale;
            if(x>=5 && x<=139 && y>=40 && y<=174)drag=5; // saturation/value face
            else if(x>=139 || y<40)drag=0;              // hue faces
            else return;
            Capture=true;OnMouseMove(e);
        }

        /// <summary>Ends slider/cube dragging when mouse capture is lost.</summary>
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if(!Capture)drag=-1;
            base.OnMouseCaptureChanged(e);
        }

        /// <summary>Applies a cube or slider drag to the stored color and notifies the editor.</summary>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(drag<0 || !Capture)return;
            double Clamp(double t)=>Math.Min(1,Math.Max(0,t));
            if(drag>=10){
                int row=drag-10;
                double slider=Clamp((e.X-18)/266.0);
                if(row==3)color=Color.FromArgb(Byte(slider),color.R,color.G,color.B);
                else if(Rgb){
                    if(row==0)color=Color.FromArgb(color.A,Byte(slider),color.G,color.B);
                    else if(row==1)color=Color.FromArgb(color.A,color.R,Byte(slider),color.B);
                    else color=Color.FromArgb(color.A,color.R,color.G,Byte(slider));
                }else{
                    if(row==0)h0=slider;else if(row==1)s=slider;else v=slider;
                    color=Color.FromArgb(color.A,Hsv(h0,s,v));
                }
                Changed?.Invoke(color);Invalidate();return;
            }
            double cx=(e.X-CubeOffsetX)/CubeScale, cy=(e.Y-CubeOffsetY)/CubeScale;
            if(drag==0)h0=Clamp((cx-139+40-cy)/66);
            else{s=Clamp((cx-5)/134);v=Clamp((174-cy)/134);}
            color=Color.FromArgb(color.A,Hsv(h0,s,v));
            Changed?.Invoke(color);Invalidate();
        }
    }
}
