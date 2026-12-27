// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// Draft copy of every GH1 option edited in the redesigned Options window.
    /// The view edits only this draft; live GH1 preferences and options.xml are
    /// written only on Apply/Save, so Cancel and Escape leave them untouched.
    /// </summary>
    internal sealed class OptionsDraft
    {
        /// <summary>Master switch for the drag popup and search shortcut.</summary>
        internal bool Enabled=true;
        /// <summary>Automatic compatible socket wiring.</summary>
        internal bool SmartConnections=true;
        /// <summary>Apply saved GH1 learning in suggestions.</summary>
        internal bool StatisticalRanking=true;
        /// <summary>Record new wires that stay connected for two seconds.</summary>
        internal bool ContinuousLearning=false;
        /// <summary>Popup visual design (GH1 default: Grasshopper).</summary>
        internal int Design=UiStyle.DesignGrasshopper;
        /// <summary>Accent/palette index (GH1 default: Follow GH2; 7+ selects a custom Swatch).</summary>
        internal int Accent=UiStyle.AccentFollowGrasshopper;
        /// <summary>Canvas search shortcut index (Tab, Tab by default).</summary>
        internal int Shortcut=4;
        /// <summary>WinForms Keys value when <see cref="Shortcut"/> equals 5.</summary>
        internal int CustomKey;
        /// <summary>Whether the Favorites/Groups rail is shown beside the popup.</summary>
        internal bool ShowRail=true;
        /// <summary>True for the compact Detached rail card (default); false for the full-height Docked card.</summary>
        internal bool RailFloating=true;
        /// <summary>
        /// Three-way rail placement used by the Appearance cards and live preview:
        /// Detached, Docked or No rail. The two legacy booleans
        /// remain canonical so existing options.xml files keep their choice.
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
        /// <summary>Draft favorites list (Scope="*" pins), edited on the Favorites &amp; Groups tab.</summary>
        internal List<Pin> Favorites=new List<Pin>();
        /// <summary>Draft groups list (Collection references), edited on the Favorites &amp; Groups tab.</summary>
        internal List<Collection> Groups=new List<Collection>();
        /// <summary>Draft copy of the user's custom GH1 Swatches; never written until Apply/Save.</summary>
        internal List<Swatch> Styles=new List<Swatch>();

        /// <summary>Copies live GH1 preferences into the draft, normalising appearance and cloning custom Swatches.</summary>
        internal void LoadFrom(Preferences prefs)
        {
            if(prefs==null)return;
            prefs.NormalizeAppearance();
            Enabled=prefs.Enabled;
            SmartConnections=prefs.SmartConnections;
            StatisticalRanking=prefs.StatisticalRanking;
            ContinuousLearning=prefs.ContinuousLearning;
            Design=prefs.EffectiveDesign;
            Accent=prefs.EffectiveAccent;
            Shortcut=prefs.Shortcut;
            CustomKey=prefs.CustomKey;
            ShowRail=prefs.ShowRail;
            RailFloating=prefs.RailFloating;
            Favorites=new List<Pin>();
            if(prefs.Pins!=null)foreach(var pin in prefs.Pins)
                if(pin!=null && pin.Scope=="*")Favorites.Add(new Pin{Id=pin.Id,Name=pin.Name,Scope=pin.Scope});
            Groups=prefs.Groups==null?new List<Collection>():new List<Collection>(prefs.Groups);
            Styles=new List<Swatch>();
            if(prefs.Styles!=null)foreach(var s in prefs.Styles)if(s!=null)Styles.Add(Clone(s));
        }

        /// <summary>Returns a copy of one custom Swatch so draft edits never touch live preferences.</summary>
        internal static Swatch Clone(Swatch source)
            =>source==null?null:new Swatch{Name=source.Name,Paper=source.Paper,Ink=source.Ink,Highlight=source.Highlight};

        /// <summary>Resets draft choices to GH1 defaults (Grasshopper, Follow GH2, Detached rail, Tab Tab) while keeping custom palettes.</summary>
        internal void Reset()
        {
            Enabled=true;
            SmartConnections=true;
            StatisticalRanking=true;
            ContinuousLearning=false;
            Design=UiStyle.DesignGrasshopper;
            Accent=UiStyle.AccentFollowGrasshopper;
            Shortcut=4;
            CustomKey=0;
            ShowRail=true;
            RailFloating=true;
            // Favorites, groups and custom palettes are user data and are kept.
        }

        /// <summary>Writes the draft fields into the live GH1 preferences object (caller saves the file).</summary>
        internal void StoreTo(Preferences prefs)
        {
            if(prefs==null)return;
            prefs.Enabled=Enabled;
            prefs.SmartConnections=SmartConnections;
            prefs.StatisticalRanking=StatisticalRanking;
            prefs.ContinuousLearning=ContinuousLearning;
            prefs.Design=UiStyle.ClampDesign(Design);
            prefs.Shortcut=Shortcut;
            prefs.CustomKey=CustomKey;
            prefs.ShowRail=ShowRail;
            prefs.RailFloating=RailFloating;
            prefs.Groups=Groups==null?new List<Collection>():new List<Collection>(Groups);
            var pins=new List<Pin>();
            if(prefs.Pins!=null)foreach(var pin in prefs.Pins)if(pin!=null && pin.Scope!="*")pins.Add(pin);
            if(Favorites!=null)foreach(var pin in Favorites)if(pin!=null)pins.Add(new Pin{Id=pin.Id,Name=pin.Name,Scope="*"});
            prefs.Pins=pins;
            var copied=new List<Swatch>();
            if(Styles!=null)foreach(var s in Styles)if(s!=null)copied.Add(Clone(s));
            prefs.Styles=copied;
            int accent=Accent;
            if(accent<0 || accent>=UiStyle.AccentCount+copied.Count)
                accent=accent>=UiStyle.AccentCount && copied.Count>0?UiStyle.AccentCount+copied.Count-1:UiStyle.AccentFollowGrasshopper;
            prefs.Accent=accent;
        }
    }

    /// <summary>
    /// Modeless, resizable GH1 Options window styled like the GH2 Options
    /// dialog: one custom-painted Minimal white sheet with rail, General /
    /// Learning / Appearance tabs, rectangular switches, footer actions and
    /// live preview. Only GH1's own preferences are edited; groups, pins,
    /// learning history and GH2 files are never touched.
    /// </summary>
    internal sealed class OptionsDialog : Form
    {
        readonly OptionsView view;
        /// <summary>Draft values edited by the view; exposed for diagnostics and tests.</summary>
        internal readonly OptionsDraft Draft=new OptionsDraft();
        bool appliedSinceOpen;

        /// <summary>Builds the dialog from current GH1 preferences without changing them.</summary>
        internal OptionsDialog()
        {
            Text="WireSensei Options";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            MaximizeBox=true;MinimizeBox=true;
            ShowInTaskbar=false;
            ClientSize=new Size(1080,720);
            MinimumSize=new Size(920,620);
            FormBorderStyle=FormBorderStyle.Sizable;
            BackColor=Color.White;
            DoubleBuffered=true;
            Draft.LoadFrom(Preferences.Current);
            view=new OptionsView(this,Draft){Dock=DockStyle.Fill};
            Controls.Add(view);
            Shown+=(s,e)=>view.Focus();
            FormClosed+=(s,e)=>Options.FocusCanvas();
            KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape && !view.RecordingShortcut){e.Handled=true;e.SuppressKeyPress=true;Close();}
            };
        }

        /// <summary>True when recording a shortcut should consume Escape instead of closing the window.</summary>
        internal bool IsRecordingShortcut=>view.RecordingShortcut;

        /// <summary>
        /// Validates the shortcut against GH1's allowed keys and Grasshopper
        /// menu conflicts, then stores and saves the draft into GH1 preferences.
        /// Returns false and shows the inline error when validation or saving fails.
        /// </summary>
        internal bool Apply()
        {
            var prefs=Preferences.Current;
            if(Draft.Shortcut==5 && !Options.Allowed((Keys)Draft.CustomKey)){
                view.SetError("Record a Ctrl combination or function key, or choose Tab, Tab.");
                return false;
            }
            var key=Options.ShortcutKey(Draft.Shortcut,Draft.CustomKey);
            if(Options.Conflict(key) && (Draft.Shortcut!=prefs.Shortcut || key!=Options.Hotkey)){
                view.SetError("That shortcut is already assigned in Grasshopper.");
                return false;
            }
            // Write the candidate to disk first; only commit it to the live
            // preferences object when saving succeeded, so a failed save leaves
            // the running session consistent with the previous file.
            var candidate=prefs.Copy();
            Draft.StoreTo(candidate);
            try{candidate.Save(Preferences.FileName);}
            catch(Exception ex){
                view.SetError("Could not save WireSensei settings. "+ex.Message);
                return false;
            }
            Draft.StoreTo(prefs);
            if(!Draft.ContinuousLearning)Startup.Active()?.ForgetPending();
            Options.RegisterShortcut();
            view.ClearError();
            appliedSinceOpen=true;
            return true;
        }

        /// <summary>Resets the draft controls to GH1 defaults without saving (custom palettes stay).</summary>
        internal void LoadDefaults()
        {
            Draft.Reset();
            view.ClearError();
            view.Invalidate();
        }

        /// <summary>Reloads the draft from live preferences after an external menu toggle.</summary>
        internal void RefreshFromPreferences()
        {
            Draft.LoadFrom(Preferences.Current);
            view.Invalidate();
        }

        /// <summary>Selects one tab (0 General, 1 Learning, 2 Appearance) for navigation or tests.</summary>
        internal void ShowTab(int tab)=>view.SelectTab(tab);

        /// <summary>True if Apply succeeded at least once during this dialog session.</summary>
        internal bool Applied=>appliedSinceOpen;
    }
}
