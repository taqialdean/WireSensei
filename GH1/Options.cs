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
        internal static void RegisterShortcut(){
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
            // Same relative order as GH2: Enabled, Smart connections, Popup motion.
            menu.DropDownItems.Add(new ToolStripMenuItem("Smart connections",null,(s,e)=>{
                P.SmartConnections=!P.SmartConnections;Save();
            }){Checked=P.SmartConnections});
            var motion=new ToolStripMenuItem("Popup motion");
            foreach(int duration in new[]{-1,0,60,90}){
                string label=duration==-1?"System (60 ms)":duration==0?"Instant":duration==60?"Subtle (60 ms)":"Soft (90 ms)";
                motion.DropDownItems.Add(new ToolStripMenuItem(label,null,(s,e)=>{
                    P.PopupMotionMs=duration;Save();
                }){Checked=P.PopupMotionMs==duration});
            }
            menu.DropDownItems.Add(motion);
            menu.DropDownItems.Add(new ToolStripSeparator());
            LearningMenu.Add(menu);
            // Appearance shortcuts ordered like Options -> Appearance:
            // Design, Rail (GH1 has no preview layout).
            var designMenu=new ToolStripMenuItem("Design");
            for(int i=0;i<UiStyle.DesignCount;i++){
                int index=i;
                designMenu.DropDownItems.Add(new ToolStripMenuItem(UiStyle.DesignNames[i],null,(s,e)=>{
                    P.Design=index;Save();
                }){Checked=P.EffectiveDesign==index});
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(designMenu);
            var railMenu=new ToolStripMenuItem("Rail");
            for(int i=0;i<UiStyle.RailModeCount;i++){
                int index=i;
                railMenu.DropDownItems.Add(new ToolStripMenuItem(UiStyle.RailModeNames[i],null,(s,e)=>{
                    P.RailMode=index;Save();
                }){Checked=P.RailMode==index});
            }
            menu.DropDownItems.Add(railMenu);
            menu.DropDownItems.Add("Options...",null,(s,e)=>Settings());
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add("Assign group from selection...",null,(s,e)=>Edit(null,true));
            var groups=new ToolStripMenuItem("Manage groups"){Enabled=P.Groups.Count>0};
            menu.DropDownItems.Add(groups);
            foreach(var group in P.Groups.OrderBy(g=>g.Name)){
                var item=new ToolStripMenuItem(group.ToString().Replace("&","&&"));
                groups.DropDownItems.Add(item);
                item.DropDownItems.Add("Rename or change alias...",null,(s,e)=>Edit(group,false));
                item.DropDownItems.Add("Replace members with selection...",null,(s,e)=>Edit(group,true));
                item.DropDownItems.Add("Delete group...",null,(s,e)=>{
                    if(MessageBox.Show("Remove "+group+" from WireSensei?","Delete group",MessageBoxButtons.YesNo)==DialogResult.Yes){
                        P.Groups.Remove(group); Save();
                    }
                });
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add("Last popup timing...",null,(s,e)=>MessageBox.Show(LastTiming,"WireSensei timing"));
            menu.DropDownItems.Add("About WireSensei...",null,(s,e)=>{
                using(var dialog=About())dialog.ShowDialog(Instances.DocumentEditor);
            });
        }
        /// <summary>Returns the branded WinForms About dialog (real logo on cream, links, keyboard reachable).</summary>
        static Form About() => new AboutDialog();
        /// <summary>Active modeless Options window; reused until closed.</summary>
        static OptionsDialog settings;
        /// <summary>Returns the key represented by a shortcut index and legacy custom key code.</summary>
        internal static Keys ShortcutKey(int shortcut,int customKey)=>
            shortcut==5?(Allowed((Keys)customKey)?(Keys)customKey:Keys.None):keys[Math.Max(0,Math.Min(keys.Length-1,shortcut))];
        /// <summary>Returns the user-facing label for a shortcut index and custom key code.</summary>
        internal static string ShortcutDisplay(int shortcut,int customKey){
            if(shortcut==4)return "Tab, Tab";
            if(shortcut==5)return Allowed((Keys)customKey)?new KeysConverter().ConvertToString((Keys)customKey):"Record…";
            return labels[Math.Max(0,Math.Min(labels.Length-1,shortcut))];
        }
        /// <summary>
        /// Allowed recorded shortcuts: Ctrl + a letter/digit (optionally with
        /// Shift, excluding system/edit shortcuts) or unmodified F1-F24 except F4.
        /// </summary>
        internal static bool Allowed(Keys key){
            var code=key&Keys.KeyCode;
            var mods=key&Keys.Modifiers;
            return (mods==Keys.None && code>=Keys.F1 && code<=Keys.F24 && code!=Keys.F4) ||
                ((mods&Keys.Control)!=0 && ((code>=Keys.A && code<=Keys.Z)||(code>=Keys.D0 && code<=Keys.D9)) &&
                !(mods==Keys.Control && "ACVXZYSNOPF".Contains(code.ToString())));
        }
        /// <summary>Cycles the fixed shortcut choices (Tab Tab, three Ctrl presets, Off).</summary>
        internal static int CycleShortcut(int shortcut){
            switch(shortcut){case 4:return 0;case 0:return 1;case 1:return 2;case 2:return 3;default:return 4;}
        }
        /// <summary>
        /// Returns keyboard focus to the active GH1 canvas after a modeless
        /// WireSensei window closes so the double-Tab search shortcut works
        /// immediately without requiring an extra canvas click.
        /// </summary>
        internal static void FocusCanvas(){
            try{
                var canvas=Instances.ActiveCanvas;
                if(canvas==null || canvas.IsDisposed || !canvas.Visible)return;
                var editor=Instances.DocumentEditor;
                if(editor!=null && !editor.IsDisposed){
                    if(editor.WindowState==FormWindowState.Minimized)editor.WindowState=FormWindowState.Normal;
                    editor.Activate();
                }
                canvas.Focus();
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }
        /// <summary>Opens the redesigned Options window modelessly (one instance), keeping the canvas usable.</summary>
        static void Settings(){
            if(settings!=null && !settings.IsDisposed){settings.Activate();return;}
            var dialog=new OptionsDialog();
            settings=dialog;
            dialog.FormClosed+=(s,e)=>{if(ReferenceEquals(settings,dialog))settings=null;};
            var editor=Instances.DocumentEditor;
            if(editor!=null && !editor.IsDisposed)dialog.Show(editor);else dialog.Show();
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
        internal static void Edit(Collection old,bool replace,List<Collection> staged=null,Form owner=null)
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
                    new Label{Text=replace?members.Count+" components   -   Save current settings and wires":"Keep the existing group contents",Left=18,Top=104,Width=346}});
                f.Shown+=(s,e)=>name.Focus();
                while(f.ShowDialog(owner??(Form)Instances.DocumentEditor)==DialogResult.OK){
                    string key=alias.Text.Trim().TrimStart('@').ToLowerInvariant();
                    if(name.Text.Trim()=="" || !P.CanUse(key,old) || staged?.Any(x=>x.Alias==key)==true){
                        MessageBox.Show("Enter a name and a unique alias of 1-24 letters (a-z), digits, underscores or hyphens. The aliases cr, tr and gr are reserved.");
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


