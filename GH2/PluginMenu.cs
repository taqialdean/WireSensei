// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Grasshopper2.UI;
using Eto.Forms;

namespace WireSensei.GH2
{
    /// <summary>
    /// Installs one WireSensei top-level menu into the active GH2 editor menu
    /// and removes it when the listener disposes or the editor closes. The menu
    /// follows GH1's structure where GH2 supports the same feature: Open
    /// search with shortcut label, Enabled, Smart connections, Popup motion,
    /// Learning submenu (ranking/continuous/learn from profile export/import/
    /// reset/inspect/statistics), Options, group assignment and per-group
    /// management, appearance choices (Preview layout/Design/Accent), Last
    /// popup timing and About. GH1's "Learn from files..." (.gh/.ghx reader)
    /// is host-specific and intentionally omitted in GH2. Every entry edits
    /// only the dedicated GH2 preferences/profile.
    /// </summary>
    internal sealed class PluginMenu : IDisposable
    {
        readonly Editor editor;
        readonly Action openSearch;
        /// <summary>Top-level submenu inserted into Editor.Instance.Menu.</summary>
        internal readonly SubMenuItem Root;
        /// <summary>Open search action showing the current shortcut binding.</summary>
        internal readonly ButtonMenuItem OpenSearchItem;
        /// <summary>Modeless options dialog; one instance at a time.</summary>
        internal readonly ButtonMenuItem OptionsItem;
        /// <summary>Statistics window opener; one instance at a time.</summary>
        internal readonly ButtonMenuItem StatisticsItem;
        /// <summary>Command that saves the current GH2 canvas selection as a reusable group.</summary>
        internal readonly ButtonMenuItem GroupItem;
        /// <summary>Per-saved-group rename/alias, replace and delete submenu.</summary>
        internal readonly SubMenuItem ManageGroupsItem;
        /// <summary>About dialog opener.</summary>
        internal readonly ButtonMenuItem AboutItem;
        readonly CheckMenuItem enabledItem, smartItem, statisticalItem, continuousItem;
        readonly List<RadioMenuItem> layoutItems=new List<RadioMenuItem>();
        readonly List<RadioMenuItem> designItems=new List<RadioMenuItem>();
        readonly List<RadioMenuItem> railItems=new List<RadioMenuItem>();
        readonly List<RadioMenuItem> motionItems=new List<RadioMenuItem>();
        readonly Dictionary<RadioMenuItem,int> motionValues=new Dictionary<RadioMenuItem,int>();
        OptionsDialog optionsDialog;
        StatisticsForm statistics;
        bool disposed;

        /// <summary>
        /// Creates the submenu and attaches it to the editor's menu bar.
        /// Returns null when the menu is unavailable so the listener can keep
        /// working without a menu instead of failing attachment.
        /// </summary>
        internal static PluginMenu Attach(Editor editor,Action openSearch)
        {
            if(editor==null || editor.Menu==null)return null;
            var menu=new PluginMenu(editor,openSearch);
            try
            {
                editor.Menu.Items.Add(menu.Root);
                return menu;
            }
            catch(Exception ex)
            {
                WirePlugin.Report("Could not add WireSensei menu: "+ex.Message);
                return null;
            }
        }

        /// <summary>Builds the menu item tree and wires every click handler.</summary>
        PluginMenu(Editor editor,Action openSearch)
        {
            this.editor=editor;
            this.openSearch=openSearch;
            Root=new SubMenuItem{Text="WireSensei"};

            // Open search shortcut label and general popup switches.
            OpenSearchItem=new ButtonMenuItem();
            OpenSearchItem.Click+=(s,e)=>Run(()=>openSearch?.Invoke());
            enabledItem=Check("Enabled",ToggleEnabled);
            smartItem=Check("Smart connections",()=>ToggleValue((p,v)=>p.SmartConnections=v,p=>p.SmartConnections));

            // Popup motion: System (follows Windows animation, 60 ms), Instant,
            // Subtle (60 ms) and Soft (90 ms), matching GH1's motion choices.
            var motionMenu=new SubMenuItem{Text="Popup motion"};
            foreach(int duration in new[]{-1,0,60,90}){
                int value=duration;
                string label=duration==-1?"System (60 ms)":duration==0?"Instant":duration==60?"Subtle (60 ms)":"Soft (90 ms)";
                var item=Radio(label,()=>SetMotion(value),()=>Gh2Preferences.Current.PopupMotionMs==value);
                motionItems.Add(item);
                motionValues[item]=duration;
                motionMenu.Items.Add(item);
            }

            // Learning submenu mirrors GH1 where the GH2 profile supports it;
            // GH1's .gh/.ghx file importer is intentionally host-specific.
            statisticalItem=Check("Statistical learning",()=>ToggleValue((p,v)=>p.StatisticalRanking=v,p=>p.StatisticalRanking));
            continuousItem=Check("Continuous learning",()=>ToggleValue((p,v)=>p.ContinuousLearning=v,p=>p.ContinuousLearning));
            var learningMenu=new SubMenuItem{Text="Learning"};
            learningMenu.Items.Add(statisticalItem);
            learningMenu.Items.Add(continuousItem);
            var inspectItem=new ButtonMenuItem{Text="Inspect last ranking..."};
            inspectItem.Click+=(s,e)=>Run(InspectLastRanking);
            learningMenu.Items.Add(inspectItem);
            StatisticsItem=new ButtonMenuItem{Text="View statistics..."};
            StatisticsItem.Click+=(s,e)=>Run(OpenStatistics);
            learningMenu.Items.Add(StatisticsItem);
            var exportItem=new ButtonMenuItem{Text="Export profile..."};
            exportItem.Click+=(s,e)=>Run(ExportProfile);
            learningMenu.Items.Add(exportItem);
            var importItem=new ButtonMenuItem{Text="Import and merge profile..."};
            importItem.Click+=(s,e)=>Run(ImportProfile);
            learningMenu.Items.Add(importItem);
            var resetItem=new ButtonMenuItem{Text="Reset learning history..."};
            resetItem.Click+=(s,e)=>Run(ResetLearning);
            learningMenu.Items.Add(resetItem);

            // Options, group commands and per-group management.
            OptionsItem=new ButtonMenuItem{Text="Options..."};
            OptionsItem.Click+=(s,e)=>Run(OpenOptions);
            GroupItem=new ButtonMenuItem{Text="Assign group from selection..."};
            GroupItem.Click+=(s,e)=>Run(AssignGroupFromSelection);
            ManageGroupsItem=new SubMenuItem{Text="Manage groups"};

            // Appearance choices follow Options -> Appearance order: Design,
            // Rail, Preview layout. Accent/palette editing stays in Options.
            var designMenu=new SubMenuItem{Text="Design"};
            for(int i=0;i<UiStyle.DesignCount;i++){
                int index=i;
                var item=Radio(UiStyle.DesignNames[i],()=>SetDesign(index),()=>Gh2Preferences.Current.Design==index);
                designItems.Add(item);designMenu.Items.Add(item);
            }
            var railMenu=new SubMenuItem{Text="Rail"};
            for(int i=0;i<UiStyle.RailModeCount;i++){
                int index=i;
                var item=Radio(UiStyle.RailModeNames[i],()=>SetRail(index),()=>Gh2Preferences.Current.RailMode==index);
                railItems.Add(item);railMenu.Items.Add(item);
            }
            var layoutMenu=new SubMenuItem{Text="Preview layout"};
            for(int i=0;i<UiStyle.LayoutCount;i++){
                int index=i;
                var item=Radio(UiStyle.LayoutNames[i],()=>SetLayout(index),()=>Gh2Preferences.Current.Layout==index);
                layoutItems.Add(item);layoutMenu.Items.Add(item);
            }

            // Diagnostics and About follow GH1's bottom menu order.
            var timingItem=new ButtonMenuItem{Text="Last popup timing..."};
            timingItem.Click+=(s,e)=>Run(ShowLastTiming);
            AboutItem=new ButtonMenuItem{Text="About WireSensei..."};
            AboutItem.Click+=(s,e)=>Run(OpenAbout);

            Root.Items.Add(OpenSearchItem);
            Root.Items.Add(enabledItem);
            Root.Items.Add(smartItem);
            Root.Items.Add(motionMenu);
            Root.Items.Add(new SeparatorMenuItem());
            Root.Items.Add(learningMenu);
            Root.Items.Add(new SeparatorMenuItem());
            // Same relative order as GH1: appearance choices come after
            // Learning and before Options, with Options -> Assign -> Manage
            // -> separators -> Last popup timing -> About.
            Root.Items.Add(designMenu);
            Root.Items.Add(railMenu);
            Root.Items.Add(layoutMenu);
            Root.Items.Add(OptionsItem);
            Root.Items.Add(new SeparatorMenuItem());
            Root.Items.Add(GroupItem);
            Root.Items.Add(ManageGroupsItem);
            Root.Items.Add(new SeparatorMenuItem());
            Root.Items.Add(timingItem);
            Root.Items.Add(AboutItem);
            Sync();
        }

        /// <summary>Creates a checkable menu item bound to one safe handler.</summary>
        CheckMenuItem Check(string text,Action clicked)
        {
            var item=new CheckMenuItem{Text=text};
            item.Click+=(s,e)=>Run(clicked);
            return item;
        }

        /// <summary>Creates an exclusive radio-style item and its checked-state probe.</summary>
        RadioMenuItem Radio(string text,Action clicked,Func<bool> isChecked)
        {
            var item=new RadioMenuItem{Text=text};
            item.Click+=(s,e)=>Run(clicked);
            radioChecks[item]=isChecked;
            return item;
        }

        /// <summary>Checked-state probes for all radio items so Sync can refresh them.</summary>
        readonly Dictionary<RadioMenuItem,Func<bool>> radioChecks=new Dictionary<RadioMenuItem,Func<bool>>();

        /// <summary>Runs one menu action and reports failures to Rhino history.</summary>
        void Run(Action action)
        {
            try{action();}
            catch(Exception ex){WirePlugin.Report("Menu action failed: "+ex.Message);}
        }

        /// <summary>Refreshes every check/radio mark, shortcut label, per-group submenu and open Options dialog.</summary>
        internal void Sync()
        {
            var prefs=Gh2Preferences.Current;
            string shortcut=Gh2Shortcut.Display(prefs.Shortcut,prefs.CustomShortcut);
            OpenSearchItem.Text="Open search ("+shortcut+")";
            enabledItem.Checked=prefs.Enabled;
            smartItem.Checked=prefs.SmartConnections;
            statisticalItem.Checked=prefs.StatisticalRanking;
            continuousItem.Checked=prefs.ContinuousLearning;
            foreach(var pair in radioChecks)pair.Key.Checked=pair.Value();
            RebuildManageGroups();
            // Do not reload an open Options draft here: a menu toggle while the
            // dialog is open must not discard the user's unsaved edits.
        }

        /// <summary>Rebuilds the Manage groups submenu from the current saved groups.</summary>
        void RebuildManageGroups()
        {
            ManageGroupsItem.Items.Clear();
            var prefs=Gh2Preferences.Current;
            var groups=prefs.Groups??new List<Gh2Group>();
            ManageGroupsItem.Enabled=groups.Count>0;
            if(groups.Count==0){
                ManageGroupsItem.Items.Add(new ButtonMenuItem{Text="No saved groups",Enabled=false});
                return;
            }
            foreach(var group in groups.OrderBy(g=>g.Name??"",StringComparer.OrdinalIgnoreCase)){
                var saved=group;
                var item=new SubMenuItem{Text=saved.ToString()};
                var rename=new ButtonMenuItem{Text="Rename or change alias..."};
                rename.Click+=(s,e)=>Run(()=>EditGroup(saved,false));
                item.Items.Add(rename);
                var replace=new ButtonMenuItem{Text="Replace members with selection..."};
                replace.Click+=(s,e)=>Run(()=>EditGroup(saved,true));
                item.Items.Add(replace);
                var delete=new ButtonMenuItem{Text="Delete group..."};
                delete.Click+=(s,e)=>Run(()=>DeleteGroup(saved));
                item.Items.Add(delete);
                ManageGroupsItem.Items.Add(item);
            }
        }

        /// <summary>Saves the current GH2 canvas selection as a reusable group (name + alias prompt).</summary>
        void AssignGroupFromSelection()
        {
            try{
                var doc=editor?.Canvas?.Document;
                if(Gh2Groups.Selected(doc).Count==0){WirePlugin.Report("Select GH2 components on the canvas first to assign a group.");return;}
                var prefs=Gh2Preferences.Current;
                if(prefs.Groups.Count>=Gh2Groups.MaxGroups){WirePlugin.Report("WireSensei already has the maximum number of saved groups.");return;}
                if(!Gh2Groups.PromptGroup(editor,prefs,prefs.Groups,"Assign group from selection",out var name,out var alias))return;
                // Capture after the prompt so the snapshot reflects the current
                // canvas selection, including settings, internal wires and the
                // external boundary wires used when the group is placed from a drag.
                var group=Gh2Groups.CaptureGroup(doc,name,alias);
                if(group==null){WirePlugin.Report("Could not capture the selected GH2 components as a group.");return;}
                prefs.Groups.Add(group);
                prefs.Save();
                Sync();
                WirePlugin.Report("Saved group "+name+" (@"+alias+", "+group.Members.Length+" components, "+group.Boundaries.Count+" boundary wires).");
            }catch(Exception ex){WirePlugin.Report("Assign group failed: "+ex.Message);}
        }

        /// <summary>Renames a group/changes its alias or replaces its captured members from the canvas selection.</summary>
        void EditGroup(Gh2Group group,bool replaceMembers)
        {
            if(group==null)return;
            var prefs=Gh2Preferences.Current;
            var doc=editor?.Canvas?.Document;
            if(replaceMembers && Gh2Groups.Selected(doc).Count==0){
                WirePlugin.Report("Select GH2 components on the canvas first to replace group members.");
                return;
            }
            if(!Gh2Groups.PromptEditGroup(editor,prefs,group,out string name,out string alias))return;
            if(replaceMembers){
                var captured=Gh2Groups.CaptureGroup(doc,name,alias);
                if(captured==null){WirePlugin.Report("Could not capture the selected GH2 components as a group.");return;}
                int index=prefs.Groups.IndexOf(group);
                if(index>=0)prefs.Groups[index]=captured;else prefs.Groups.Add(captured);
                prefs.Save();
                Sync();
                WirePlugin.Report("Replaced group "+name+" (@"+alias+", "+captured.Members.Length+" components, "+captured.Boundaries.Count+" boundary wires).");
                return;
            }
            group.Name=name;
            group.Alias=alias;
            prefs.Save();
            Sync();
            WirePlugin.Report("Updated group "+name+" (@"+alias+").");
        }

        /// <summary>Deletes one saved group after an explicit Yes/No confirmation and saves the settings file.</summary>
        void DeleteGroup(Gh2Group group)
        {
            if(group==null)return;
            var prefs=Gh2Preferences.Current;
            var answer=Eto.Forms.MessageBox.Show(editor,"Remove "+group+" from WireSensei?","Delete group",Eto.Forms.MessageBoxButtons.YesNo);
            if(answer!=Eto.Forms.DialogResult.Yes)return;
            prefs.Groups.Remove(group);
            prefs.Save();
            Sync();
            WirePlugin.Report("Deleted group "+group.Name+".");
        }

        /// <summary>Toggles the master popup switch and saves GH2 preferences.</summary>
        void ToggleEnabled()=>ToggleValue((p,v)=>p.Enabled=v,p=>p.Enabled);

        /// <summary>
        /// Toggles one boolean preference, drops unconfirmed wire observations
        /// when continuous learning is off, saves it and refreshes the menu.
        /// </summary>
        void ToggleValue(Action<Gh2Preferences,bool> setter,Func<Gh2Preferences,bool> getter)
        {
            var prefs=Gh2Preferences.Current;
            setter(prefs,!getter(prefs));
            if(!prefs.ContinuousLearning)Gh2Learning.ForgetPending();
            prefs.Save();
            Sync();
        }

        /// <summary>Stores and saves the chosen popup motion duration in milliseconds.</summary>
        void SetMotion(int duration)
        {
            var prefs=Gh2Preferences.Current;
            prefs.PopupMotionMs=(duration==0 || duration==60 || duration==90)?duration:-1;
            prefs.Save();
            Sync();
        }

        /// <summary>Stores and saves the chosen preview layout index.</summary>
        void SetLayout(int index)
        {
            var prefs=Gh2Preferences.Current;
            // No sidebar hides the preview; the other layouts show it again.
            prefs.Layout=UiStyle.ClampLayout(index);
            prefs.Save();
            Sync();
        }

        /// <summary>Stores and saves the chosen design style index.</summary>
        void SetDesign(int index)
        {
            var prefs=Gh2Preferences.Current;
            prefs.Design=UiStyle.ClampDesign(index);
            prefs.Save();
            Sync();
        }

        /// <summary>Stores and saves the chosen three-way rail placement (Detached/Docked/No rail).</summary>
        void SetRail(int index)
        {
            var prefs=Gh2Preferences.Current;
            index=Math.Max(0,Math.Min(UiStyle.RailModeCount-1,index));
            prefs.ShowRail=index!=UiStyle.RailNone;
            prefs.RailFloating=index==UiStyle.RailFloating;
            prefs.Save();
            Sync();
        }

        /// <summary>Shows the most recent suggestion order (or a hint when search has not opened yet).</summary>
        void InspectLastRanking()
        {
            string text=string.IsNullOrEmpty(WirePlugin.LastRanking)
                ?"Open search from a component socket or the shortcut first."
                :WirePlugin.LastRanking;
            Eto.Forms.MessageBox.Show(editor,text,"WireSensei - Last ranking");
        }

        /// <summary>Shows the most recent popup timing/placement diagnostic.</summary>
        void ShowLastTiming()
        {
            string text=string.IsNullOrEmpty(WirePlugin.LastTiming)
                ?"Open WireSensei from a wire first."
                :WirePlugin.LastTiming;
            Eto.Forms.MessageBox.Show(editor,text,"WireSensei timing");
        }

        /// <summary>Exports the separate GH2 learning profile to a user-chosen .wslearn file.</summary>
        void ExportProfile()
        {
            using(var picker=new SaveFileDialog{FileName="WireSensei-GH2.wslearn"}){
                picker.Filters.Add(new FileFilter("WireSensei profile","*.wslearn"));
                if(picker.ShowDialog(editor)!=DialogResult.Ok)return;
                try{
                    string path=picker.FileName;
                    if(!path.EndsWith(".wslearn",StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a .wslearn file name.");
                    if(string.Equals(Path.GetFullPath(path),Path.GetFullPath(Gh2Learning.ActiveFilePath),StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a separate .wslearn file; the live profile is never overwritten by export.");
                    Gh2Learning.ExportTo(path);
                    Eto.Forms.MessageBox.Show(editor,"Profile exported. It contains component identifiers only; keep it private.","WireSensei");
                }catch(Exception ex){WirePlugin.Report("Profile export failed: "+ex.Message);}
            }
        }

        /// <summary>Reads a .wslearn profile and merges it into the separate GH2 learning profile.</summary>
        void ImportProfile()
        {
            using(var picker=new OpenFileDialog{Title="Choose a trusted WireSensei profile"}){
                picker.Filters.Add(new FileFilter("WireSensei profile","*.wslearn"));
                if(picker.ShowDialog(editor)!=DialogResult.Ok)return;
                try{
                    var before=Gh2Learning.Snapshot();
                    var merged=Gh2Learning.ImportAndMerge(picker.FileName);
                    Eto.Forms.MessageBox.Show(editor,"Merged profile: "+merged.Documents.Count+" definitions, "+merged.Uses.Count+" live wires.","WireSensei");
                }catch(Exception ex){WirePlugin.Report("Learning import failed: "+ex.Message);}
            }
        }

        /// <summary>Clears the separate GH2 learning history after confirmation without touching groups/favorites.</summary>
        void ResetLearning()
        {
            var answer=Eto.Forms.MessageBox.Show(editor,
                "Clear imported and recorded GH2 learning on this PC? This cannot be undone. Your groups, stars and settings stay.",
                "WireSensei",Eto.Forms.MessageBoxButtons.YesNo);
            if(answer!=Eto.Forms.DialogResult.Yes)return;
            Gh2Learning.ForgetPending();
            Gh2Learning.Update(null,true);
            Sync();
            WirePlugin.Report("GH2 learning history reset.");
        }

        /// <summary>
        /// Opens the modeless GH2 options window beside the editor, or brings
        /// the existing one forward. The canvas stays usable because the
        /// window is shown modelessly and only reads/writes GH2 preferences.
        /// </summary>
        void OpenOptions()
        {
            if(optionsDialog!=null && !optionsDialog.IsDisposed){
                optionsDialog.BringToFront();
                return;
            }
            var dialog=new OptionsDialog(Gh2Preferences.Current,Sync,OpenStatistics);
            optionsDialog=dialog;
            dialog.Closed+=(s,e)=>{if(ReferenceEquals(optionsDialog,dialog))optionsDialog=null;};
            dialog.Owner=editor;
            dialog.Show();
        }

        /// <summary>
        /// Opens the modeless GH2 learning statistics window, or brings the
        /// existing one forward.
        /// </summary>
        void OpenStatistics()
        {
            if(statistics!=null && !statistics.IsDisposed){
                statistics.BringToFront();
                return;
            }
            var form=new StatisticsForm();
            statistics=form;
            form.Closed+=(s,e)=>{if(ReferenceEquals(statistics,form))statistics=null;};
            form.Owner=editor;
            form.Show();
        }

        /// <summary>Shows the About dialog modally above the editor.</summary>
        void OpenAbout()
        {
            using(var dialog=new AboutDialog())
                dialog.ShowModal(editor);
        }

        /// <summary>
        /// Closes owned windows and removes the top-level menu item once; safe
        /// on editor shutdown.
        /// </summary>
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            try{if(optionsDialog!=null && !optionsDialog.IsDisposed)optionsDialog.Close();}
            catch(Exception ex){WirePlugin.Report("Could not close options: "+ex.Message);}
            try{if(statistics!=null && !statistics.IsDisposed)statistics.Close();}
            catch(Exception ex){WirePlugin.Report("Could not close statistics: "+ex.Message);}
            try{editor?.Menu?.Items.Remove(Root);}
            catch(Exception ex){WirePlugin.Report("Could not remove WireSensei menu: "+ex.Message);}
        }
    }
}
