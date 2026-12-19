// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and additional permission for Rhino 9 and Grasshopper 1.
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
        static readonly Keys[] keys={Keys.Control|Keys.Shift|Keys.K,Keys.Control|Keys.Shift|Keys.J,Keys.Control|Keys.Shift|Keys.L,Keys.None};
        static readonly string[] labels={"Ctrl + Shift + K","Ctrl + Shift + J","Ctrl + Shift + L","Off"};
        static ToolStripMenuItem launch;
        static void RegisterShortcut(){
            if(launch==null || launch.IsDisposed)return;
            bool conflict=Conflict(Hotkey);
            launch.Enabled=P.Enabled;
            launch.ShortcutKeys=P.Enabled && !conflict?Hotkey:Keys.None;
            launch.ShortcutKeyDisplayString=conflict?"Shortcut in use":"";
        }
        internal static Keys Hotkey=>keys[P.Shortcut];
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
            Line("WireSensei   ·   "+version+"   ·   Grasshopper 1 for Rhino 9");
            Line("Created by "+info.AuthorName+"   ·   © "+info.AuthorName);
            Link("GitHub  /  taqialdean",info.AuthorContact);
            Link("WireSensei repository",info.AuthorContact+"/WireSensei");
            Line("Inspired by wire search in Blender Geometry Nodes\nand reusable groups in Polymita.");
            Line("GNU GPL v3 only   ·   No warranty");
            Link("Attribution and Rhino linking permission",info.AuthorContact+"/WireSensei/blob/v0.1.0/NOTICE");
            Link("License and source code",info.AuthorContact+"/WireSensei/tree/v0.1.0");
            var close=new Button{Text="Close",AutoSize=true,DialogResult=DialogResult.OK,Margin=new Padding(3,14,3,3)};
            panel.Controls.Add(close);
            dialog.Controls.Add(panel);
            dialog.AcceptButton=close;
            dialog.CancelButton=close;
            return dialog;
        }
        static void Settings()
        {
            using(var f=Dialog("WireSensei   /   Options")){
                f.ClientSize=new Size(500,490);
                f.BackColor=Color.White;
                ((Button)f.AcceptButton).Location=new Point(386,438);
                ((Button)f.CancelButton).Location=new Point(286,438);
                var combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
                combo.Items.AddRange(labels);combo.SelectedIndex=P.Shortcut;combo.SetBounds(258,20,218,30);
                f.Controls.Add(combo);
                void Title(string text,int y){
                    f.Controls.Add(new Label{Text=text,Left=24,Top=y,Width=225,Height=25,Font=new Font("Segoe UI",10,FontStyle.Bold)});
                }
                Title("Canvas search shortcut",23);Title("Search palette",68);
                int chosen=P.Theme;
                int[] custom={P.Paper,P.Ink,P.Highlight};
                var tiles=new List<Button>();
                Action paint=()=>{
                    for(int i=0;i<tiles.Count;i++){
                        var t=i==6?new Theme("Custom",custom[0],custom[1],custom[2]):Theme.Presets[i];
                        var b=tiles[i];
                        b.Text=(i==chosen?"✓  ":"")+t.Name;
                        b.BackColor=t.Paper;b.ForeColor=t.Ink;
                        b.FlatAppearance.BorderColor=i==chosen?t.Ink:Color.LightGray;
                        b.FlatAppearance.BorderSize=i==chosen?2:1;
                        b.FlatAppearance.MouseOverBackColor=t.Highlight;
                        b.Tag=t;b.Invalidate();
                    }
                };
                for(int i=0;i<7;i++){
                    int k=i;
                    var b=new Button{FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(5,0,0,0)};
                    b.SetBounds(24+153*(i%3),96+44*(i/3),146,38);
                    b.Paint+=(s,e)=>{if(b.Tag is Theme t)using(var brush=new SolidBrush(t.Highlight))
                        e.Graphics.FillEllipse(brush,b.Width-29,b.Height/2-9,18,18);};
                    b.Click+=(s,e)=>{chosen=k;paint();};
                    tiles.Add(b);f.Controls.Add(b);
                }
                var edit=new Button{Text="Edit custom colors…",FlatStyle=FlatStyle.System};
                edit.SetBounds(177,184,199,38);
                edit.Click+=(s,e)=>{if(Custom(f,custom)){chosen=6;paint();}};
                f.Controls.Add(edit);paint();
                Title("Favorites",244);
                var learn=new Button{Text="Learning…"};
                learn.SetBounds(350,239,125,30);
                var learningTools=new ContextMenuStrip();
                f.Disposed+=(s,e)=>learningTools.Dispose();
                learn.Click+=(s,e)=>{
                    while(learningTools.Items.Count>0){
                        var old=learningTools.Items[0];
                        learningTools.Items.RemoveAt(0);old.Dispose();
                    }
                    LearningMenu.Fill(learningTools.Items);
                    learningTools.Show(learn,0,learn.Height);
                };
                f.Controls.Add(learn);
                var favorites=P.Pins.Where(x=>x.Scope=="*").ToList();
                var list=new ListBox{HorizontalScrollbar=true,IntegralHeight=false};
                list.SetBounds(24,277,452,104);list.Items.AddRange(favorites.ToArray());f.Controls.Add(list);
                var remove=new Button{Text="Remove",Enabled=false};
                remove.SetBounds(382,386,94,30);
                list.SelectedIndexChanged+=(s,e)=>remove.Enabled=list.SelectedIndex>=0;
                remove.Click+=(s,e)=>{if(list.SelectedIndex>=0){favorites.RemoveAt(list.SelectedIndex);list.Items.RemoveAt(list.SelectedIndex);}};
                f.Controls.Add(remove);
                f.Controls.Add(new Label{Text="Use ☆ on a result. Find favorites with @fv.",Left=24,Top=392,Width=350});
                while(f.ShowDialog(Instances.DocumentEditor)==DialogResult.OK){
                    if(Conflict(keys[combo.SelectedIndex]) && combo.SelectedIndex!=P.Shortcut){
                        MessageBox.Show("That shortcut is assigned in Grasshopper. Choose another or select Off.");continue;
                    }
                    P.Theme=chosen;P.Paper=custom[0];P.Ink=custom[1];P.Highlight=custom[2];
                    P.Shortcut=combo.SelectedIndex;P.Pins=P.Pins.Where(x=>x.Scope!="*").Concat(favorites).ToList();RegisterShortcut();Save();break;
                }
            }
        }
        static bool Custom(Form owner,int[] target)
        {
            int[] colors=(int[])target.Clone();
            string[] labels={"Background","Text","Selection"};
            using(var f=Dialog("Custom palette")){
                for(int i=0;i<3;i++){
                    int k=i;
                    var b=new Button{Text=labels[i],BackColor=Theme.RGB(colors[i]),FlatStyle=FlatStyle.Flat};
                    b.ForeColor=b.BackColor.GetBrightness()<0.5?Color.White:Color.Black;
                    b.SetBounds(18+i*116,22,110,52);
                    b.Click+=(s,e)=>{
                        using(var d=new ColorDialog{FullOpen=true,Color=b.BackColor}){
                            if(d.ShowDialog(f)!=DialogResult.OK) return;
                            colors[k]=d.Color.ToArgb()&0xffffff;
                            b.BackColor=d.Color;
                            b.ForeColor=b.BackColor.GetBrightness()<0.5?Color.White:Color.Black;
                        }
                    };
                    f.Controls.Add(b);
                }
                var preview=new Label{Text="  Curve     /     Params",TextAlign=ContentAlignment.MiddleLeft};
                preview.SetBounds(18,88,342,36); f.Controls.Add(preview);
                Action update=()=>{preview.BackColor=Theme.RGB(colors[2]);preview.ForeColor=Theme.RGB(colors[1]);f.BackColor=Theme.RGB(colors[0]);};
                foreach(var b in f.Controls.OfType<Button>().Where(x=>x.Top<80)) b.BackColorChanged+=(s,e)=>update();
                update();
                while(f.ShowDialog(owner)==DialogResult.OK){
                    if(colors[1]==colors[0] || colors[1]==colors[2]) { MessageBox.Show("Choose a distinct text color."); continue; }
                    colors.CopyTo(target,0);return true;
                }
            }
            return false;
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
        static void Edit(Collection old,bool replace)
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
                while(f.ShowDialog(Instances.DocumentEditor)==DialogResult.OK){
                    string key=alias.Text.Trim().TrimStart('@').ToLowerInvariant();
                    if(name.Text.Trim()=="" || !P.CanUse(key,old)){
                        MessageBox.Show("Enter a name and a unique alias of 1–24 letters (a–z), digits, underscores or hyphens. The aliases cr, tr and gr are reserved.");
                        continue;
                    }
                    int slot=old==null?P.Groups.Count:P.Groups.IndexOf(old);
                    try{
                        var group=replace?GroupTemplate.Capture(selected):new Collection{
                            Members=old.Members,Positions=old.Positions,Wires=old.Wires,
                            Boundaries=old.Boundaries,States=old.States};
                        group.Name=name.Text.Trim();group.Alias=key;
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
