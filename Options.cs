// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.Kernel;

namespace WireSensei
{
    internal static class Options
    {
        internal static string LastTiming="Open WireSensei from a wire first.";
        static Preferences P=>Preferences.Current;
        static readonly Keys[] keys={Keys.Control|Keys.Shift|Keys.K,Keys.Control|Keys.Shift|Keys.J,Keys.Control|Keys.Shift|Keys.L,Keys.None,Keys.Tab};
        static readonly string[] labels={"Ctrl + Shift + K","Ctrl + Shift + J","Ctrl + Shift + L","Off"};
        static ToolStripMenuItem launch;
        static void RegisterShortcut(){
            if(launch==null || launch.IsDisposed)return;
            bool conflict=Conflict(Hotkey);
            launch.Enabled=P.Enabled;
            launch.ShortcutKeys=P.Enabled && !conflict && P.Shortcut<3?Hotkey:Keys.None;
            launch.ShortcutKeyDisplayString=conflict?"Shortcut in use":P.Shortcut==4?"Tab, Tab":P.Shortcut==5?new KeysConverter().ConvertToString(Hotkey):"";
        }
        internal static Keys Hotkey=>P.Shortcut==5?(Allowed((Keys)P.CustomKey)?(Keys)P.CustomKey:Keys.None):keys[P.Shortcut];
        static MenuStrip editorMenu;
        internal static bool Conflict(Keys key){
            if(key==Keys.None || editorMenu==null || editorMenu.IsDisposed)return false;
            bool Used(ToolStripItemCollection items){
                foreach(var item in items.OfType<ToolStripMenuItem>()){
                    if(item.Name=="WireSensei.Options")continue;
                    if(item.ShortcutKeys==key || (item.HasDropDownItems && Used(item.DropDownItems)))return true;
                }
                return false;
            }
            return Used(editorMenu.Items);
        }
        internal static bool Install()
        {
            var editor=Instances.DocumentEditor;
            if(editor==null) return false;
            var menu=editor.MainMenuStrip ?? editor.Controls.OfType<MenuStrip>().FirstOrDefault();
            if(menu==null) return false;
            editorMenu=menu;
            if(menu.Items.ContainsKey("WireSensei.Options")) return true;
            var root=new ToolStripMenuItem("WireSensei"){Name="WireSensei.Options"};
            launch=new ToolStripMenuItem("Open search",null,(s,e)=>Startup.OpenSearch());
            root.DropDownItems.Add(launch);
            root.DropDownOpening+=(s,e)=>Build(root);
            menu.Items.Add(root);
            LearningMenu.Start();
            RegisterShortcut();
            return true;
        }
        static void Save()
        {
            try { P.Save(Preferences.FileName); }
            catch(Exception ex){ MessageBox.Show("Could not save WireSensei settings. "+ex.Message); }
        }
        static void Build(ToolStripMenuItem menu)
        {
            while(menu.DropDownItems.Count>1) {
                var old=menu.DropDownItems[1];
                menu.DropDownItems.RemoveAt(1);
                old.Dispose();
            }
            menu.DropDownItems.Add(new ToolStripMenuItem("Enabled",null,(s,e)=>{
                P.Enabled=!P.Enabled;Startup.Toggle();RegisterShortcut();Save();
            }){Checked=P.Enabled});
            LearningMenu.Add(menu);
            RegisterShortcut();
            menu.DropDownItems.Add("Options…",null,(s,e)=>Settings());
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add("Assign group from selection…",null,(s,e)=>Edit(null,true));
            var groups=new ToolStripMenuItem("Manage groups"){Enabled=P.Groups.Count>0};
            menu.DropDownItems.Add(groups);
            foreach(var group in P.Groups.OrderBy(g=>g.Name)){
                var item=new ToolStripMenuItem(group.ToString().Replace("&","&&"));
                groups.DropDownItems.Add(item);
                item.DropDownItems.Add("Rename or change alias…",null,(s,e)=>Edit(group,false));
                item.DropDownItems.Add("Replace members with selection…",null,(s,e)=>Edit(group,true));
                item.DropDownItems.Add("Delete group…",null,(s,e)=>{
                    if(MessageBox.Show("Remove "+group+" from WireSensei?","Delete group",MessageBoxButtons.YesNo)==DialogResult.Yes){
                        P.Groups.Remove(group); Save();
                    }
                });
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add("Last popup timing…",null,(s,e)=>MessageBox.Show(LastTiming,"WireSensei timing"));
            menu.DropDownItems.Add("About WireSensei…",null,(s,e)=>{
                using(var dialog=About())dialog.ShowDialog(Instances.DocumentEditor);
            });
        }
        static Form About()
        {
            var info=new Info();
            var version=typeof(Info).Assembly.GetName().Version.ToString(3);
            var dialog=new Form{Text="About WireSensei",FormBorderStyle=FormBorderStyle.FixedDialog,
                StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,
                AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=SystemColors.Window,
                ForeColor=SystemColors.WindowText,Font=SystemFonts.MessageBoxFont};
            var panel=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(20)};
            void Line(string text)=>panel.Controls.Add(new Label{AutoSize=true,Text=text,Margin=new Padding(3,8,3,4)});
            void Link(string text,string url){
                var link=new LinkLabel{Text=text,AutoSize=true,AccessibleDescription=url,Margin=new Padding(3,4,3,4)};
                link.LinkClicked+=(s,e)=>{
                    try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
                    catch(Exception){MessageBox.Show(dialog,"Open this address in your browser\n"+url,"WireSensei");}
                };
                panel.Controls.Add(link);
            }
            Line("WireSensei   ·   "+version+" beta   ·   Grasshopper 1 for Rhino "+Rhino.RhinoApp.ExeVersion);
            Line("Created by "+info.AuthorName+"   ·   © "+info.AuthorName);
            Link("GitHub  /  taqialdean",info.AuthorContact);
            Link("WireSensei repository",info.AuthorContact+"/WireSensei");
            Line("Inspired by wire search in Blender Geometry Nodes\nand reusable groups in Polymita.");
            Line("GNU GPL v3 only   ·   No warranty");
            Link("Attribution and Rhino linking permission",info.AuthorContact+"/WireSensei/blob/v"+version+"/NOTICE");
            Link("License and source code",info.AuthorContact+"/WireSensei/tree/v"+version);
            var close=new Button{Text="Close",AutoSize=true,DialogResult=DialogResult.OK,Margin=new Padding(3,14,3,3)};
            panel.Controls.Add(close);
            dialog.Controls.Add(panel);
            dialog.AcceptButton=close;
            dialog.CancelButton=close;
            return dialog;
        }
        static Form settings;
        static readonly Color accent=Color.FromArgb(17,121,115);
        static Form Window(string title,int width,int height){
            return new Form{Text=title,ClientSize=new Size(width,height),Font=new Font("Segoe UI",9.5f),
                BackColor=Color.White,ForeColor=Color.FromArgb(32,38,43),ShowInTaskbar=false,
                FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,
                MaximizeBox=false,MinimizeBox=false,AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi};
        }
        static T Put<T>(Form f,T c,int x,int y,int w,int h=31) where T:Control{
            c.SetBounds(x,y,w,h);f.Controls.Add(c);return c;
        }
        static Label LabelAt(Form f,string text,int x,int y,int w,bool strong=false){
            var l=Put(f,new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft},x,y,w);
            if(strong)l.Font=new Font(f.Font,FontStyle.Bold);
            return l;
        }
        static Button Btn(Form f,string text,int x,int y,int w,Action action,bool primary=false){
            var b=Put(f,new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=primary?accent:Color.White,
                ForeColor=primary?Color.White:f.ForeColor},x,y,w);
            b.FlatAppearance.BorderColor=primary?accent:Color.LightGray;
            b.Click+=(s,e)=>action();return b;
        }
        static void Tabs(Form f,string[] names,int x,int y,int width,int active,Action<int> changed){
            var buttons=new List<Button>();
            void SelectTab(int index){
                for(int j=0;j<buttons.Count;j++){
                    buttons[j].BackColor=j==index?Color.FromArgb(221,241,239):Color.White;
                    buttons[j].FlatAppearance.BorderColor=j==index?accent:Color.LightGray;
                }
                changed(index);
            }
            for(int j=0;j<names.Length;j++){
                int k=j;
                buttons.Add(Btn(f,names[k],x+k*width/names.Length,y,width/names.Length,()=>SelectTab(k)));
            }
            SelectTab(active);
        }
        static bool Allowed(Keys key){
            var code=key&Keys.KeyCode;
            var mods=key&Keys.Modifiers;
            return (code>=Keys.F1 && code<=Keys.F24 && code!=Keys.F4) ||
                ((mods&Keys.Control)!=0 && ((code>=Keys.A && code<=Keys.Z)||(code>=Keys.D0 && code<=Keys.D9)) &&
                !(mods==Keys.Control && "ACVXZYSNOPF".Contains(code.ToString())));
        }
        static void Settings(){
            if(settings!=null && !settings.IsDisposed){settings.Activate();return;}
            var f=settings=Window("WireSensei   /   Options",526,590);
            f.FormBorderStyle=FormBorderStyle.Sizable;
            f.MaximizeBox=true;
            int custom=P.CustomKey;
            LabelAt(f,"Canvas search shortcut",20,18,176,true);
            var shortcut=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},197,21,184);
            shortcut.Items.AddRange(labels);shortcut.Items.Add("Tab, Tab");
            string KeyName()=>new KeysConverter().ConvertToString((Keys)custom);
            shortcut.Items.Add(custom==0?"Custom…":KeyName());shortcut.SelectedIndex=P.Shortcut;
            var hint=LabelAt(f,"",20,50,486);hint.ForeColor=accent;
            var record=Btn(f,"Record",390,18,116,()=>{});
            bool recording=false;
            void CheckKey(){
                var key=shortcut.SelectedIndex==5?(Keys)custom:keys[shortcut.SelectedIndex];
                hint.Text=shortcut.SelectedIndex==5 && !Allowed(key)?"Record a Ctrl combination or function key.":
                    Conflict(key)?"Already assigned in Grasshopper.":key==Keys.Tab?"Press Tab twice within 450 ms.":key==Keys.None?"Search shortcut off":"No Grasshopper menu conflict detected.";
            }
            shortcut.SelectedIndexChanged+=(s,e)=>CheckKey();CheckKey();
            record.Click+=(s,e)=>{recording=true;hint.Text="Press Ctrl + a letter or digit, a function key, or Tab for double Tab.";};
            record.Leave+=(s,e)=>{recording=false;CheckKey();};
            record.PreviewKeyDown+=(s,e)=>{if(recording)e.IsInputKey=true;};
            record.KeyDown+=(s,e)=>{
                if(!recording)return;
                e.SuppressKeyPress=true;
                if(e.KeyCode==Keys.ControlKey || e.KeyCode==Keys.ShiftKey || e.KeyCode==Keys.Menu)return;
                if(e.KeyData==Keys.Tab)shortcut.SelectedIndex=4;
                else if(Allowed(e.KeyData)){
                    custom=(int)e.KeyData;shortcut.Items[5]=KeyName();shortcut.SelectedIndex=5;
                }else if(e.KeyCode!=Keys.Escape){hint.Text="Choose Ctrl + letter or digit, F1–F24 (except F4), or Tab.";return;}
                recording=false;CheckKey();
            };
            LabelAt(f,"Appearance",20,85,200,true);
            LabelAt(f,"Layout",20,121,80);
            int layout=P.Layout;
            Tabs(f,new[]{"Grasshopper","Minimal","Soft"},104,121,402,layout,i=>layout=i);
            LabelAt(f,"Palette",20,166,80);
            var styles=P.Styles.ToList();
            var colors=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=23},104,167,168);
            var stock=Theme.Presets.Concat(new[]{new Theme("Custom",P.Paper,P.Ink,P.Highlight)}).ToList();
            Swatch At(int i){
                if(i>=stock.Count)return styles[i-stock.Count];
                var t=stock[i];return new Swatch{Name=t.Name,Paper=t.Paper.ToArgb(),Ink=t.Ink.ToArgb(),Highlight=t.Highlight.ToArgb()};
            }
            colors.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                e.DrawBackground();var t=At(e.Index).Render();int x=e.Bounds.X+4;
                foreach(var c in new[]{t.Paper,t.Ink,t.Highlight}){
                    int y=e.Bounds.Y+e.Bounds.Height/2-5;
                    using(var brush=new SolidBrush(c))e.Graphics.FillEllipse(brush,x,y,10,10);
                    e.Graphics.DrawEllipse(Pens.Silver,x,y,10,10);x+=13;
                }
                TextRenderer.DrawText(e.Graphics,t.Name,f.Font,new Rectangle(x,e.Bounds.Y,e.Bounds.Right-x,e.Bounds.Height),e.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            };
            void RefreshColors(int index){
                colors.Items.Clear();for(int i=0;i<stock.Count+styles.Count;i++)colors.Items.Add(At(i).Name);
                colors.SelectedIndex=index;
            }
            RefreshColors(P.Theme>=8?stock.Count+P.Theme-8:P.Theme);
            Form editor=null;
            void Change(bool fresh,bool duplicate){
                if(editor!=null && !editor.IsDisposed){editor.Activate();return;}
                int i=colors.SelectedIndex;
                var src=At(fresh?0:i);
                int target=fresh||duplicate||i<stock.Count?styles.Count:i-stock.Count;
                string name=fresh?"New palette":src.Name+(target==styles.Count?" copy":"");
                bool Taken(string n)=>Enumerable.Range(0,stock.Count+styles.Count).Any(j=>j!=target+stock.Count && string.Equals(At(j).Name,n,StringComparison.OrdinalIgnoreCase));
                string initial=name;
                for(int n=2;Taken(initial);n++)initial=name+" "+n;
                editor=EditPalette(src,initial,Taken,result=>{
                    if(target==styles.Count)styles.Add(result);else styles[target]=result;
                    RefreshColors(stock.Count+target);
                });
                editor.Show(f);
            }
            Btn(f,"+ New",280,166,63,()=>Change(true,false));
            Btn(f,"Duplicate",350,166,88,()=>Change(false,true));
            Btn(f,"Edit",445,166,61,()=>Change(false,false));
            Put(f,new Panel{BackColor=Color.Gainsboro},20,213,486,1);
            var list=Put(f,new ListBox{HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle},20,274,486,131);
            var originals=P.Pins.Where(x=>x.Scope=="*").ToList();
            var favorites=originals.ToList();
            var groups=P.Groups.ToList();var originalGroups=groups.ToList();
            bool groupMode=false;
            void Reload(){
                list.Items.Clear();
                if(groupMode)list.Items.AddRange(groups.ToArray());else list.Items.AddRange(favorites.ToArray());
            }
            Tabs(f,new[]{"Favorites","Groups"},20,229,206,0,i=>{groupMode=i==1;Reload();});
            Btn(f,"+ Add from selection",235,229,175,()=>{
                if(groupMode)Edit(null,true,groups,f);
                else{
                    var selected=Instances.ActiveCanvas?.Document?.SelectedObjects().Where(o=>o is IGH_Component || o is IGH_Param).ToList();
                    if(selected==null || selected.Count==0){MessageBox.Show(f,"Select components on the canvas first.");return;}
                    foreach(var o in selected)if(!favorites.Any(p=>p.Id==o.ComponentGuid))
                        favorites.Add(new Pin{Id=o.ComponentGuid,Name=o.Name,Scope="*"});
                }
                Reload();
            });
            Btn(f,"Remove",418,229,88,()=>{
                int i=list.SelectedIndex;if(i<0)return;
                if(groupMode)groups.RemoveAt(i);else favorites.RemoveAt(i);Reload();
            });
            LabelAt(f,"Select components on the canvas while Options is open.",20,408,486);
            var smart=Put(f,new CheckBox{Text="Smart connections",Checked=P.SmartConnections,Font=new Font(f.Font,FontStyle.Bold)},20,447,270);
            LabelAt(f,"Allow fallback connections for generic Geometry and Data.",20,478,486);
            var menu=new ContextMenuStrip();
            f.Disposed+=(s,e)=>menu.Dispose();
            Btn(f,"Learning…",20,535,114,()=>{
                while(menu.Items.Count>0)menu.Items[0].Dispose();
                LearningMenu.Fill(menu.Items);menu.Show(f,20,565);
            });
            f.CancelButton=Btn(f,"Cancel",294,535,100,()=>f.Close());
            Btn(f,"Save",406,535,100,()=>{
                if(editor!=null && !editor.IsDisposed){editor.Activate();return;}
                int k=shortcut.SelectedIndex;var key=k==5?(Keys)custom:keys[k];
                if((k==5 && !Allowed(key)) || (Conflict(key) && (k!=P.Shortcut || key!=Hotkey))){CheckKey();shortcut.Focus();return;}
                var merged=P.Groups.Except(originalGroups.Except(groups)).ToList();
                foreach(var g in groups.Except(originalGroups)){
                    if(merged.Any(x=>x.Alias==g.Alias)){MessageBox.Show(f,"Alias already in use: "+g.Alias);return;}
                    merged.Add(g);
                }
                var pins=P.Pins.Except(originals.Except(favorites)).ToList();
                foreach(var p in favorites.Except(originals))if(!pins.Any(x=>x.Scope=="*" && x.Id==p.Id))pins.Add(p);
                var next=P.Copy();
                next.Groups=merged;next.Pins=pins;next.Layout=layout;next.Styles=styles;
                next.Theme=colors.SelectedIndex<stock.Count?colors.SelectedIndex:8+colors.SelectedIndex-stock.Count;
                next.SmartConnections=smart.Checked;next.Shortcut=k;next.CustomKey=custom;
                try{next.Save(Preferences.FileName);}catch(Exception ex){MessageBox.Show(f,ex.Message);return;}
                P.Groups=merged;P.Pins=pins;P.Layout=layout;P.Styles=styles;P.Theme=next.Theme;
                P.SmartConnections=smart.Checked;P.Shortcut=k;P.CustomKey=custom;
                RegisterShortcut();f.Close();
            },true);
            f.MinimumSize=f.Size;
            foreach(Control c in f.Controls){
                var vertical=c.Top>=408?AnchorStyles.Bottom:AnchorStyles.Top;
                c.Anchor=vertical|AnchorStyles.Left;
                if(c==list)c.Anchor|=AnchorStyles.Bottom|AnchorStyles.Right;
                else if(c==shortcut || c==colors || c is Panel || c==hint)
                    c.Anchor|=AnchorStyles.Right;
                else if(c.Left>=280 || (c.Top==229 && c.Left>=235))
                    c.Anchor=vertical|AnchorStyles.Right;
            }
            var layouts=f.Controls.OfType<Button>().Where(b=>b.Top==121).OrderBy(b=>b.Left).ToArray();
            foreach(var b in layouts)b.Anchor=AnchorStyles.Left|AnchorStyles.Top;
            f.Resize+=(s,e)=>{
                int start=colors.Left,span=record.Right-start;
                for(int i=0;i<layouts.Length;i++){
                    layouts[i].Left=start+span*i/3;
                    layouts[i].Width=span*(i+1)/3-span*i/3;
                }
            };
            f.Show(Instances.DocumentEditor);
        }
        static Form EditPalette(Swatch src,string initial,Func<string,bool> taken,Action<Swatch> apply){
            var f=Window("Edit palette",396,441);
            LabelAt(f,"Name",18,15,68);
            var name=Put(f,new TextBox{Text=initial,MaxLength=36},88,18,290);
            var colors=new[]{src.Paper,src.Ink,src.Highlight};
            var cube=Put(f,new Cube(),18,147,360,182);
            LabelAt(f,"Color",18,103,100,true);
            LabelAt(f,"Preview",18,342,80,true);
            var preview=LabelAt(f,"    Curve       /       Params",102,342,276);
            int index=0;
            Swatch Result()=>new Swatch{Name=name.Text.Trim(),Paper=colors[0],Ink=colors[1],Highlight=colors[2]};
            void Refresh(){
                var t=Result().Render();
                preview.BackColor=t.Highlight;preview.ForeColor=t.Ink;
                foreach(var c in f.Controls.OfType<Button>())c.Invalidate();
            }
            cube.Changed=c=>{colors[index]=c.ToArgb();Refresh();};
            Tabs(f,new[]{"Background","Text","Selection"},18,57,360,0,i=>{
                index=i;cube.Set(Color.FromArgb(colors[i]));Refresh();
            });
            int slot=0;
            foreach(var b in f.Controls.OfType<Button>().OrderBy(x=>x.Left)){
                int k=slot++;b.Padding=new Padding(14,0,0,0);
                b.Paint+=(s,e)=>{
                    var box=new Rectangle(6,b.Height/2-5,10,10);
                    using(var brush=new SolidBrush(Color.FromArgb(colors[k])))e.Graphics.FillEllipse(brush,box);
                    e.Graphics.DrawEllipse(Pens.Silver,box);
                };
            }
            Tabs(f,new[]{"HSV","RGB"},192,103,186,0,i=>{cube.Rgb=i==1;cube.Invalidate();});
            f.CancelButton=Btn(f,"Cancel",186,392,92,()=>f.Close());
            Btn(f,"Apply",286,392,92,()=>{
                var result=Result();var t=result.Render();
                if(result.Name=="" || taken(result.Name)){MessageBox.Show(f,"Choose a unique palette name.");return;}
                if(t.Ink==t.Paper || t.Ink==t.Highlight){MessageBox.Show(f,"Choose a distinct text color.");return;}
                apply(result);f.Close();
            },true);
            return f;
        }
        sealed class Cube:Control{
            internal bool Rgb;
            internal Action<Color> Changed;
            double h,s,v;
            Color color;
            int drag=-1;
            public Cube(){DoubleBuffered=true;ResizeRedraw=true;AccessibleName="Color cube and channel sliders";}
            internal void Set(Color c){
                color=c;
                int max=Math.Max(c.R,Math.Max(c.G,c.B)),min=Math.Min(c.R,Math.Min(c.G,c.B));
                if(max!=min)h=c.GetHue()/360.0;
                s=max==0?0:1.0-min/(double)max;v=max/255.0;Invalidate();
            }
            static int Byte(double x)=>(int)Math.Round(255*Math.Max(0,Math.Min(1,x)));
            internal static Color Hsv(double hue,double sat,double val){
                double Channel(int n){
                    double k=(n+hue*6)%6;
                    return val*(1-sat*Math.Max(0,Math.Min(1,Math.Min(k,4-k))));
                }
                return Color.FromArgb(Byte(Channel(5)),Byte(Channel(3)),Byte(Channel(1)));
            }
            Color Channel(int i,double x){
                if(i==3)return Color.FromArgb(Byte(x),color);
                if(Rgb)return Color.FromArgb(i==0?Byte(x):color.R,i==1?Byte(x):color.G,i==2?Byte(x):color.B);
                return Hsv(i==0?x:h,i==0?1:i==1?x:s,i==2?x:1);
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.ScaleTransform(Width/360f,Height/182f);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var hue=Hsv(h,1,1);
                var far=Hsv((h+.12)%1,1,1);
                void Face(Point[] pts,Color a,Color b,float angle){
                    using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(4,6,169,170),a,b,angle))
                        g.FillPolygon(brush,pts);
                    using(var pen=new Pen(Color.FromArgb(65,Color.Black)))g.DrawPolygon(pen,pts);
                }
                Face(new[]{new Point(5,40),new Point(38,7),new Point(172,7),new Point(139,40)},Color.White,far,0);
                Face(new[]{new Point(139,40),new Point(172,7),new Point(172,141),new Point(139,174)},far,Color.Black,90);
                var rect=new Rectangle(5,40,134,134);
                using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(rect,Color.White,hue,0f))g.FillRectangle(brush,rect);
                using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(rect,Color.Transparent,Color.Black,90f))g.FillRectangle(brush,rect);
                g.DrawRectangle(Pens.Silver,rect);
                void Thumb(double x,double y){
                    var ring=new RectangleF((float)x-5,(float)y-5,10,10);
                    using(var p=new Pen(Color.FromArgb(110,Color.Black),4))g.DrawEllipse(p,ring);
                    using(var p=new Pen(Color.White,2))g.DrawEllipse(p,ring);
                }
                Thumb(5+134*s,174-134*v);Thumb(139+33*h,40-33*h);
                var labels=Rgb?new[]{"Red","Green","Blue","Opacity"}:new[]{"Hue","Saturation","Value","Opacity"};
                var values=Rgb?new[]{color.R/255d,color.G/255d,color.B/255d,color.A/255d}:new[]{h,s,v,color.A/255d};
                using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel))
                for(int i=0;i<4;i++){
                    int y=27+44*i;
                    g.DrawString(labels[i],font,Brushes.Black,192,y-22);
                    if(i==3)using(var check=new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.LargeCheckerBoard,Color.LightGray,Color.White))
                        g.FillRectangle(check,194,y,158,8);
                    using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(194,y,158,8),Channel(i,0),Channel(i,1),0f)){
                        if(i==0 && !Rgb)brush.InterpolationColors=new System.Drawing.Drawing2D.ColorBlend(7){
                            Colors=Enumerable.Range(0,7).Select(j=>Channel(0,j/6d)).ToArray(),
                            Positions=Enumerable.Range(0,7).Select(j=>j/6f).ToArray()};
                        g.FillRectangle(brush,194,y,158,8);
                    }
                    Thumb(194+158*values[i],y+4);
                }
            }
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                double x=e.X*360d/Width,y=e.Y*182d/Height;
                drag=x>=186?Math.Min(3,(int)y/44):x>139 || y<40?4:5;
                Capture=true;OnMouseMove(e);
            }
            protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=-1;base.OnMouseCaptureChanged(e);}
            protected override void OnMouseMove(MouseEventArgs e){
                if(drag<0 || !Capture)return;
                double Clamp(double t)=>Math.Min(1,Math.Max(0,t));
                double x=e.X*360d/Width,y=e.Y*182d/Height,t=Clamp((x-194)/158);
                if(drag==3)color=Channel(3,t);
                else if(drag<3 && Rgb)Set(Color.FromArgb(color.A,Channel(drag,t)));
                else{
                    if(drag==5){s=Clamp((x-5)/134);v=Clamp((174-y)/134);}
                    else if(drag==4)h=Clamp((x-139+40-y)/66);
                    else if(drag==0)h=t;else if(drag==1)s=t;else v=t;
                    color=Color.FromArgb(color.A,Hsv(h,s,v));
                }
                Changed?.Invoke(color);Invalidate();
            }
        }
        static Form Dialog(string title)
        {
            var f=new Form{Text=title,ClientSize=new Size(378,196),Font=new Font("Segoe UI",10),
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
                StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
            var save=new Button{Text="Save",DialogResult=DialogResult.OK,UseVisualStyleBackColor=true};
            var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,UseVisualStyleBackColor=true};
            save.SetBounds(270,148,90,32); cancel.SetBounds(170,148,90,32);
            f.Controls.AddRange(new Control[]{save,cancel}); f.CancelButton=cancel; f.AcceptButton=save;
            return f;
        }
        internal static int ChooseFeed(Collection group,List<IGH_DocumentObject> objects,bool reverse)
        {
            var feeds=group.Boundaries.Where(e=>e.Outgoing==reverse).GroupBy(e=>e.Feed).ToArray();
            if(feeds.Length==0)return -1;
            if(feeds.Length==1)return feeds[0].Key;
            using(var f=Dialog(reverse?"Choose the group output":"Choose the group input")){
                var list=new ListBox{HorizontalScrollbar=true};
                list.SetBounds(14,12,348,130);
                foreach(var feed in feeds)
                    list.Items.Add(string.Join(" + ",feed.Select(e=>
                        (e.Member+1)+". "+objects[e.Member].NickName+" / "+GroupTemplate.Endpoint(objects,e).Name+
                        " ["+(e.Port+1)+"]")));
                list.SelectedIndex=0;
                list.DoubleClick+=(s,e)=>f.DialogResult=DialogResult.OK;
                ((Button)f.AcceptButton).Text="Connect";
                f.Controls.Add(list);
                return f.ShowDialog(Instances.DocumentEditor)==DialogResult.OK && list.SelectedIndex>=0
                    ? feeds[list.SelectedIndex].Key : -2;
            }
        }
        static void Edit(Collection old,bool replace,List<Collection> staged=null,Form owner=null)
        {
            var selected=replace?Instances.ActiveCanvas?.Document?.SelectedObjects()
                .Where(o=>o is IGH_Component || o is IGH_Param)
                .OrderBy(o=>o.Attributes.Pivot.X).ThenBy(o=>o.Attributes.Pivot.Y).ToList():null;
            var members=replace?selected?.Select(o=>o.ComponentGuid).ToList():old.Members;
            if(members==null || members.Count==0){MessageBox.Show("Select components or parameters on the Grasshopper canvas first.");return;}
            using(var f=Dialog(old==null?"Assign group from selection":"Edit group")){
                var name=new TextBox{Text=old?.Name??"",MaxLength=60,TabIndex=0};
                var alias=new TextBox{Text=old?.Alias??"",MaxLength=25,TabIndex=1};
                name.SetBounds(110,18,250,28);alias.SetBounds(110,58,250,28);
                f.Controls.AddRange(new Control[]{new Label{Text="Name",Left=18,Top=21,Width=90},
                    new Label{Text="Alias   @",Left=18,Top=61,Width=90},name,alias,
                    new Label{Text=replace?members.Count+" components   ·   Save current settings and wires":"Keep the existing group contents",Left=18,Top=104,Width=346}});
                f.Shown+=(s,e)=>name.Focus();
                while(f.ShowDialog(owner??(Form)Instances.DocumentEditor)==DialogResult.OK){
                    string key=alias.Text.Trim().TrimStart('@').ToLowerInvariant();
                    if(name.Text.Trim()=="" || !P.CanUse(key,old) || staged?.Any(x=>x.Alias==key)==true){
                        MessageBox.Show("Enter a name and a unique alias of 1–24 letters (a–z), digits, underscores or hyphens. The aliases cr, tr and gr are reserved.");
                        continue;
                    }
                    int slot=old==null?P.Groups.Count:P.Groups.IndexOf(old);
                    try{
                        var group=replace?GroupTemplate.Capture(selected):new Collection{
                            Members=old.Members,Positions=old.Positions,Wires=old.Wires,
                            Boundaries=old.Boundaries,States=old.States};
                        group.Name=name.Text.Trim();group.Alias=key;
                        if(staged!=null){staged.Add(group);break;}
                        if(old==null)P.Groups.Add(group);else P.Groups[slot]=group;
                        try{P.Save(Preferences.FileName);}
                        catch{
                            if(old==null)P.Groups.Remove(group);else P.Groups[slot]=old;
                            throw;
                        }
                        break;
                    }catch(Exception ex){MessageBox.Show("Could not save this group. "+ex.Message,"WireSensei");}
                }
            }
        }
    }
}
