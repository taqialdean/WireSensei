// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WireSensei.GH2
{
    /// <summary>
    /// GH2-only user preferences stored in a dedicated Grasshopper settings
    /// file (`WireSensei-GH2.ghs`). It never reads or writes GH1 preferences,
    /// groups or learning profiles.
    /// </summary>
    internal sealed class Gh2Preferences
    {
        /// <summary>Settings base name passed to SettingsFile.InDefaultFolder.</summary>
        internal const string FileName="WireSensei-GH2";

        /// <summary>Master switch for opening the WireSensei popup from socket drags.</summary>
        internal bool Enabled=true;
        /// <summary>Whether Placement.Add may add the automatic compatible wire.</summary>
        internal bool SmartConnections=true;
        /// <summary>
        /// Whether the popup shows a preview pane. This is derived from the
        /// Preview layout only: the "No sidebar" layout hides the preview and
        /// every other layout shows it. The old General "Show previews" switch
        /// was removed; the derived value is still written to .ghs so older
        /// builds loading the same file keep matching behaviour.
        /// </summary>
        internal bool ShowPreview=>Layout!=UiStyle.LayoutNoSidebar;
        /// <summary>Whether saved GH2 learning scores are applied to suggestions.</summary>
        internal bool StatisticalRanking=true;
        /// <summary>Whether confirmed remembered wires are recorded to the GH2 profile.</summary>
        internal bool ContinuousLearning=false;
        /// <summary>Popup opening motion in ms: -1 follows Windows animation settings, 0 Instant, 60 Subtle, 90 Soft.</summary>
        internal int PopupMotionMs=-1;
        /// <summary>Popup layout (Grasshopper floating, compact sidebar or sidebar).</summary>
        internal int Layout=UiStyle.LayoutDetailed;
        /// <summary>Visual design (Grasshopper, Minimal or Soft).</summary>
        internal int Design=UiStyle.DesignGrasshopper;
        /// <summary>Color accent index (0 = Follow GH2; 1-6 built-in; 7+ selects a custom palette).</summary>
        internal int Accent=UiStyle.AccentFollowGrasshopper;
        /// <summary>Canvas shortcut that opens component search without a dragged wire (default Tab, Tab).</summary>
        internal int Shortcut=Gh2Shortcut.DoubleTab;
        /// <summary>Canonical custom shortcut text when <see cref="Shortcut"/> is <see cref="Gh2Shortcut.Custom"/>.</summary>
        internal string CustomShortcut="";
        /// <summary>Whether the Favorites / Groups rail card is shown beside the popup list (default on).</summary>
        internal bool ShowRail=true;
        /// <summary>True for the compact Detached rail card (default); false for the full-height Docked card.</summary>
        internal bool RailFloating=true;

        /// <summary>Three-way rail placement mapped over ShowRail/RailFloating for menus and previews.</summary>
        internal int RailMode
        {
            get=>!ShowRail?UiStyle.RailNone:(RailFloating?UiStyle.RailFloating:UiStyle.RailSticking);
            set
            {
                RailFloating=value==UiStyle.RailFloating;
                ShowRail=value!=UiStyle.RailNone;
            }
        }
        /// <summary>Favorite component proxy IDs shown by the rail and the @fv query.</summary>
        internal List<Guid> Favorites=new List<Guid>();
        /// <summary>Reusable GH2 groups saved from canvas selections, shown by @gr/@alias and the rail.</summary>
        internal List<Gh2Group> Groups=new List<Gh2Group>();
        /// <summary>User-defined palettes (Background, Text, Selection), stored in the GH2 `.ghs` file.</summary>
        internal List<CustomPalette> Palettes=new List<CustomPalette>();

        /// <summary>Returns the custom palette selected by an accent index, or null for built-in accents.</summary>
        internal CustomPalette CustomPaletteAt(int accentIndex)
        {
            int index=accentIndex-UiStyle.AccentCount;
            return index>=0 && index<Palettes.Count?Palettes[index]:null;
        }

        /// <summary>Keeps the accent selection valid after palettes are added, removed or loaded.</summary>
        internal int ClampAccentSelection(int accentIndex)
        {
            if(accentIndex>=0 && accentIndex<UiStyle.AccentCount)return accentIndex;
            int max=UiStyle.AccentCount+Palettes.Count-1;
            return accentIndex>=UiStyle.AccentCount && accentIndex<=max?accentIndex:UiStyle.AccentFollowGrasshopper;
        }

        /// <summary>Underlying GH2 settings file, or null when unavailable.</summary>
        readonly Grasshopper2.SettingsFile file;
        static Gh2Preferences current;

        /// <summary>
        /// Shared live preferences for the running GH2 session. Loaded once on
        /// first use from the GH2 settings folder and reused by the menu,
        /// listener, placement and palette.
        /// </summary>
        internal static Gh2Preferences Current
        {
            get
            {
                if(current==null)current=LoadDefault();
                return current;
            }
        }

        /// <summary>Creates an in-memory/default instance when no settings file is available.</summary>
        Gh2Preferences(Grasshopper2.SettingsFile file)
        {
            this.file=file;
        }

        /// <summary>
        /// Loads preferences from the dedicated GH2 settings folder. Missing
        /// files and read errors fall back to the default enabled settings.
        /// </summary>
        static Gh2Preferences LoadDefault()
        {
            try
            {
                var settings=Grasshopper2.SettingsFile.InDefaultFolder(FileName);
                if(settings!=null)return Load(settings);
            }
            catch(Exception ex){Debug.WriteLine(ex);}
            return new Gh2Preferences(null);
        }

        /// <summary>
        /// Loads preferences from an explicit path. Used by the isolated test
        /// harness so automation never touches the user's real GH2 settings file.
        /// </summary>
        internal static Gh2Preferences LoadAt(string path)
        {
            try
            {
                var settings=new Grasshopper2.SettingsFile(path);
                return Load(settings);
            }
            catch(Exception ex)
            {
                Debug.WriteLine(ex);
                return new Gh2Preferences(null);
            }
        }

        /// <summary>Reads all known keys from an opened settings file with enabled defaults.</summary>
        static Gh2Preferences Load(Grasshopper2.SettingsFile settings)
        {
            var prefs=new Gh2Preferences(settings);
            try
            {
                settings.TryLoadSettingsFromFile();
                prefs.Enabled=settings.Get("Enabled",true);
                prefs.SmartConnections=settings.Get("SmartConnections",true);
                // Preview visibility is governed by the Layout index below;
                // any legacy ShowPreview value in an old .ghs is ignored.
                prefs.StatisticalRanking=settings.Get("StatisticalRanking",true);
                prefs.ContinuousLearning=settings.Get("ContinuousLearning",false);
                int motion=settings.Get("PopupMotionMs",-1);
                prefs.PopupMotionMs=(motion==0 || motion==60 || motion==90)?motion:-1;
                // Style choices are shared indices validated by UiStyle so
                // stored files from newer/older builds always stay in range.
                prefs.Layout=UiStyle.ClampLayout(settings.Get("Layout",UiStyle.LayoutDetailed));
                prefs.Design=UiStyle.ClampDesign(settings.Get("Design",UiStyle.DesignGrasshopper));
                prefs.Palettes=DecodePalettes(settings.Get("Palettes",""));
                prefs.Accent=prefs.ClampAccentSelection(settings.Get("Accent",UiStyle.AccentFollowGrasshopper));
                prefs.Shortcut=Gh2Shortcut.Clamp(settings.Get("Shortcut",Gh2Shortcut.DoubleTab));
                prefs.CustomShortcut=Gh2Shortcut.CleanCustom(settings.Get("CustomShortcut",""));
                prefs.ShowRail=settings.Get("ShowRail",true);
                // Fresh/default GH2 uses the Detached rail card (true).
                prefs.RailFloating=settings.Get("RailFloating",true);
                prefs.Favorites=Gh2Groups.DecodeFavorites(settings.Get("Favorites",""));
                prefs.Groups=Gh2Groups.DecodeGroups(settings.Get("Groups",""));
            }
            catch(Exception ex){Debug.WriteLine(ex);}
            return prefs;
        }

        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
        static extern bool ReadAnimationSetting(uint action,uint unused,out int enabled,uint flags);

        /// <summary>
        /// Resolves the opening fade duration: explicit 0/60/90 ms choices are
        /// used as-is; -1 follows the Windows client-area animation setting
        /// (60 ms when enabled, Instant when animations are off), matching GH1.
        /// </summary>
        internal static int ResolveMotionMs(int preference)
        {
            if(preference==0 || preference==60 || preference==90)return preference;
            try{
                // SPI_GETCLIENTAREAANIMATION; reduced-motion systems return 0.
                return ReadAnimationSetting(0x1042,0,out int enabled,0) && enabled==0?0:60;
            }catch(Exception ex){Debug.WriteLine(ex);return 60;}
        }

        /// <summary>Duration in milliseconds for the current GH2 popup motion preference.</summary>
        internal static int MotionDurationMs()=>ResolveMotionMs(Current.PopupMotionMs);

        /// <summary>Restores all GH2 options to their enabled defaults without saving yet.</summary>
        internal void ResetDefaults()
        {
            Enabled=true;
            SmartConnections=true;
            StatisticalRanking=true;
            ContinuousLearning=false;
            PopupMotionMs=-1;
            Layout=UiStyle.LayoutDetailed;
            Design=UiStyle.DesignGrasshopper;
            Accent=UiStyle.AccentFollowGrasshopper;
            Shortcut=Gh2Shortcut.DoubleTab;
            CustomShortcut="";
            ShowRail=true;
            RailFloating=true;
            // Favorites, groups and custom palettes are user data; Reset defaults keeps them.
        }

        /// <summary>
        /// Serialises custom palettes into one `.ghs` string value: each entry
        /// is base64(name).RRGGBBAA.RRGGBBAA.RRGGBBAA separated by semicolons.
        /// </summary>
        internal static string EncodePalettes(List<CustomPalette> palettes)
        {
            if(palettes==null || palettes.Count==0)return "";
            var sb=new StringBuilder();
            foreach(var p in palettes){
                if(p==null || string.IsNullOrWhiteSpace(p.Name))continue;
                if(sb.Length>0)sb.Append(';');
                sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(p.Name.Trim())));
                sb.Append('.').Append(p.Paper.ToString("X8"));
                sb.Append('.').Append(p.Ink.ToString("X8"));
                sb.Append('.').Append(p.Highlight.ToString("X8"));
            }
            return sb.ToString();
        }

        /// <summary>Parses the custom palette string, skipping malformed entries.</summary>
        internal static List<CustomPalette> DecodePalettes(string text)
        {
            var list=new List<CustomPalette>();
            if(string.IsNullOrWhiteSpace(text))return list;
            foreach(var entry in text.Split(';')){
                try{
                    var parts=entry.Split('.');
                    if(parts.Length!=4)continue;
                    string name=Encoding.UTF8.GetString(Convert.FromBase64String(parts[0])).Trim();
                    if(name.Length==0)continue;
                    int paper=(int)Convert.ToUInt32(parts[1],16);
                    int ink=(int)Convert.ToUInt32(parts[2],16);
                    int highlight=(int)Convert.ToUInt32(parts[3],16);
                    if(list.Count>=64)break;
                    list.Add(new CustomPalette{Name=name,Paper=paper,Ink=ink,Highlight=highlight});
                }catch(Exception ex){Debug.WriteLine(ex);}
            }
            return list;
        }

        /// <summary>
        /// Writes the GH2 keys to the dedicated `.ghs` file. Errors are logged
        /// to debug output and never block placement or the dialog.
        /// </summary>
        internal void Save()
        {
            if(file==null)return;
            try
            {
                file.Set("Enabled",Enabled);
                file.Set("SmartConnections",SmartConnections);
                file.Set("ShowPreview",ShowPreview);
                file.Set("StatisticalRanking",StatisticalRanking);
                file.Set("ContinuousLearning",ContinuousLearning);
                file.Set("PopupMotionMs",PopupMotionMs);
                file.Set("Layout",Layout);
                file.Set("Design",Design);
                file.Set("Accent",ClampAccentSelection(Accent));
                file.Set("Palettes",EncodePalettes(Palettes));
                file.Set("Shortcut",Gh2Shortcut.Clamp(Shortcut));
                file.Set("CustomShortcut",Gh2Shortcut.CleanCustom(CustomShortcut));
                file.Set("ShowRail",ShowRail);
                file.Set("RailFloating",RailFloating);
                file.Set("Favorites",Gh2Groups.EncodeFavorites(Favorites));
                file.Set("Groups",Gh2Groups.EncodeGroups(Groups));
                file.TrySaveSettingsToFile();
            }
            catch(Exception ex){Debug.WriteLine(ex);}
        }
    }
}
