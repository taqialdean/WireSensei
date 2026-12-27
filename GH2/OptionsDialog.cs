// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Draft copy of every GH2 option edited in the Options window. The view
    /// edits this draft; nothing is written or saved until Apply/Save, so Cancel
    /// and Escape leave the live preferences untouched.
    /// </summary>
    internal sealed class OptionsDraft
    {
        /// <summary>Master switch for the drag popup.</summary>
        internal bool Enabled=true;
        /// <summary>Automatic compatible socket wiring.</summary>
        internal bool SmartConnections=true;
        /// <summary>Apply saved GH2 learning in suggestions.</summary>
        internal bool StatisticalRanking=true;
        /// <summary>Record new wires that stay connected for two seconds.</summary>
        internal bool ContinuousLearning=false;
        /// <summary>Popup layout index.</summary>
        internal int Layout=UiStyle.LayoutDetailed;
        /// <summary>Popup visual design index.</summary>
        internal int Design=UiStyle.DesignGrasshopper;
        /// <summary>Accent/palette index (0 = follow Grasshopper 2; 7+ = custom palette).</summary>
        internal int Accent=UiStyle.AccentFollowGrasshopper;
        /// <summary>Canvas search shortcut choice (Tab, Tab by default).</summary>
        internal int Shortcut=Gh2Shortcut.DoubleTab;
        /// <summary>Canonical custom shortcut text when Shortcut selects Custom.</summary>
        internal string CustomShortcut="";
        /// <summary>Whether the Favorites/Groups rail is shown beside results.</summary>
        internal bool ShowRail=true;
        /// <summary>True for the compact Detached rail card (default); false for the full-height Docked card.</summary>
        internal bool RailFloating=true;
        /// <summary>
        /// Three-way rail placement used by the Appearance cards and live preview:
        /// Floating (detached), Sticking (docked) or No rail. The two legacy booleans
        /// remain canonical so existing WireSensei-GH2.ghs files keep their choice.
        /// </summary>
        internal int RailMode
        {
            get=>!ShowRail?UiStyle.RailNone:(RailFloating?UiStyle.RailFloating:UiStyle.RailSticking);
            set
            {
                RailFloating=value==UiStyle.RailFloating;
                ShowRail=value!=UiStyle.RailNone;
            }
        }
        /// <summary>Draft favorite component proxy IDs.</summary>
        internal List<Guid> Favorites=new List<Guid>();
        /// <summary>Draft saved groups.</summary>
        internal List<Gh2Group> Groups=new List<Gh2Group>();
        /// <summary>Draft copy of the user's custom palettes, edited via New/Duplicate/Edit.</summary>
        internal List<CustomPalette> Palettes=new List<CustomPalette>();

        /// <summary>Copies the live GH2 preferences into this draft, clamping style indices.</summary>
        internal void LoadFrom(Gh2Preferences prefs)
        {
            if(prefs==null)return;
            Enabled=prefs.Enabled;
            SmartConnections=prefs.SmartConnections;
            StatisticalRanking=prefs.StatisticalRanking;
            ContinuousLearning=prefs.ContinuousLearning;
            Layout=UiStyle.ClampLayout(prefs.Layout);
            Design=UiStyle.ClampDesign(prefs.Design);
            Palettes.Clear();
            foreach(var p in prefs.Palettes)Palettes.Add(p.Clone());
            Accent=prefs.ClampAccentSelection(prefs.Accent);
            Shortcut=Gh2Shortcut.Clamp(prefs.Shortcut);
            CustomShortcut=Gh2Shortcut.CleanCustom(prefs.CustomShortcut);
            ShowRail=prefs.ShowRail;
            RailFloating=prefs.RailFloating;
            Favorites=new List<Guid>(prefs.Favorites??new List<Guid>());
            Groups=new List<Gh2Group>();
            if(prefs.Groups!=null)foreach(var g in prefs.Groups)if(g!=null)Groups.Add(g.Clone());
        }

        /// <summary>Resets the draft to the default choices without saving; custom palettes are kept.</summary>
        internal void Reset()
        {
            Enabled=true;
            SmartConnections=true;
            StatisticalRanking=true;
            ContinuousLearning=false;
            Layout=UiStyle.LayoutDetailed;
            Design=UiStyle.DesignGrasshopper;
            Accent=UiStyle.AccentFollowGrasshopper;
            Shortcut=Gh2Shortcut.DoubleTab;
            CustomShortcut="";
            ShowRail=true;
            RailFloating=true;
            // Favorites, groups and custom palettes are user data and stay.
        }

        /// <summary>Writes the draft values into the live GH2 preferences (before Save).</summary>
        internal void StoreTo(Gh2Preferences prefs)
        {
            if(prefs==null)return;
            prefs.Enabled=Enabled;
            prefs.SmartConnections=SmartConnections;
            prefs.StatisticalRanking=StatisticalRanking;
            prefs.ContinuousLearning=ContinuousLearning;
            prefs.Layout=UiStyle.ClampLayout(Layout);
            prefs.Design=UiStyle.ClampDesign(Design);
            var copied=new List<CustomPalette>();
            foreach(var p in Palettes)if(p!=null)copied.Add(p.Clone());
            prefs.Palettes=copied;
            prefs.Accent=prefs.ClampAccentSelection(Accent);
            prefs.Shortcut=Gh2Shortcut.Clamp(Shortcut);
            prefs.CustomShortcut=Gh2Shortcut.CleanCustom(CustomShortcut);
            prefs.ShowRail=ShowRail;
            prefs.RailFloating=RailFloating;
            prefs.Favorites=Favorites==null?new List<Guid>():new List<Guid>(Favorites);
            var copiedGroups=new List<Gh2Group>();
            if(Groups!=null)foreach(var g in Groups)if(g!=null)copiedGroups.Add(g.Clone());
            prefs.Groups=copiedGroups;
        }
    }

    /// <summary>
    /// Modeless, resizable GH2 Options window. It always uses the Minimal
    /// design (white sheet, hairlines, letter-spaced captions, accent rule and
    /// rectangular switches) across its General, Learning and Appearance tabs,
    /// while the Appearance tab lets the user choose how the popup itself looks.
    /// Only the dedicated GH2 preferences file is written; GH1 stays separate.
    /// </summary>
    internal sealed class OptionsDialog : Form
    {
        readonly Gh2Preferences prefs;
        readonly Action saved;
        readonly OptionsView view;
        /// <summary>Draft values edited by the view; exposed for diagnostics and tests.</summary>
        internal readonly OptionsDraft Draft=new OptionsDraft();

        /// <summary>Builds the dialog from current GH2 preferences without callbacks (diagnostics/tests).</summary>
        internal OptionsDialog(Gh2Preferences prefs) : this(prefs,null,null) { }

        /// <summary>Builds the dialog with a save callback only.</summary>
        internal OptionsDialog(Gh2Preferences prefs,Action saved) : this(prefs,saved,null) { }

        /// <summary>
        /// Builds the dialog from current GH2 preferences with callbacks for
        /// menu sync and opening the learning statistics window.
        /// </summary>
        internal OptionsDialog(Gh2Preferences prefs,Action saved,Action openStatistics)
        {
            this.prefs=prefs;
            this.saved=saved;
            Title="WireSensei Options";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            Resizable=true;
            Maximizable=true;
            Minimizable=true;
            ShowInTaskbar=false;
            ClientSize=new Size(1080,720);
            MinimumSize=new Size(920,620);
            BackgroundColor=Color.FromArgb(255,255,255);
            Draft.LoadFrom(prefs);
            view=new OptionsView(this,Draft,openStatistics);
            Content=view;
            Shown+=(s,e)=>view.Focus();
            KeyDown+=(s,e)=>{if(e.Key==Keys.Escape && !view.RecordingShortcut){e.Handled=true;Close();}};
        }

        /// <summary>
        /// Copies the draft into the live GH2 preferences, saves the dedicated
        /// `.ghs` file, drops unconfirmed learning when continuous learning is
        /// off, and notifies the menu to refresh its check marks.
        /// </summary>
        internal void Apply()
        {
            Draft.StoreTo(prefs);
            prefs.Save();
            if(!Draft.ContinuousLearning)Gh2Learning.ForgetPending();
            try{saved?.Invoke();}catch(Exception ex){Debug.WriteLine(ex);}
        }

        /// <summary>Resets the draft controls to defaults without saving anything.</summary>
        internal void LoadDefaults()
        {
            Draft.Reset();
            view.Invalidate();
        }

        /// <summary>Reloads the draft from live preferences after an external change (menu toggles).</summary>
        internal void RefreshFromPreferences()
        {
            Draft.LoadFrom(prefs);
            view.Invalidate();
        }

        /// <summary>Selects one tab (0 General, 1 Learning, 2 Appearance) for navigation or tests.</summary>
        internal void ShowTab(int tab)=>view.SelectTab(tab);
    }
}
