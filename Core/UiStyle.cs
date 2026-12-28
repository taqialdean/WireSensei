// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;

namespace WireSensei
{
    /// <summary>
    /// Host-neutral interface style choices shared by WireSensei menus,
    /// options and palettes. Only names, indices, geometry constants and
    /// plain ARGB colors live here so every host can present the same choices
    /// with its own toolkit.
    /// </summary>
    internal static class UiStyle
    {
        /// <summary>Layout 0: list card with the full preview and description sidebar.</summary>
        internal const int LayoutDetailed=0;
        /// <summary>Layout 1: list card with the compact preview-only sidebar (176x100).</summary>
        internal const int LayoutPreviewOnly=1;
        /// <summary>Layout 2: list card only, with no preview sidebar.</summary>
        internal const int LayoutNoSidebar=2;
        /// <summary>Number of supported popup layouts.</summary>
        internal const int LayoutCount=3;
        /// <summary>User-facing layout names in index order.</summary>
        internal static readonly string[] LayoutNames={"Preview & description","Preview only","No sidebar"};
        /// <summary>One-line explanations shown in the Options dialog.</summary>
        internal static readonly string[] LayoutDescriptions={
            "Component drawing, name, category and description.",
            "Only the component drawing beside the results.",
            "Search results without a preview pane."
        };

        /// <summary>Shared popup geometry (logical pixels), narrowed toward native Grasshopper proportions.</summary>
        internal const int ListWidth=280;
        /// <summary>Width of the compact floating Grasshopper preview card.</summary>
        internal const int NativePreviewWidth=224;
        /// <summary>Width of the small compact fixed sidebar preview card.</summary>
        internal const int CompactSidebarWidth=176;
        /// <summary>Width of the fixed sidebar preview card.</summary>
        internal const int SidebarWidth=224;
        /// <summary>Gap between the list and the floating preview card.</summary>
        internal const int NativeGap=8;
        /// <summary>Gap between the list and a fixed sidebar card.</summary>
        internal const int SidebarGap=8;
        /// <summary>Standard list card height for Minimal and Soft designs.</summary>
        internal const int CardHeight=372;
        /// <summary>Compact native-style Grasshopper list card height (8 rows + bottom search field).</summary>
        internal const int GhListHeight=12*GhRowHeight+26;
        /// <summary>Height of the content-hugging floating/sidebar preview card.</summary>
        internal const int PreviewCardHeight=236;
        /// <summary>Height of the even smaller compact-sidebar preview card.</summary>
        internal const int CompactPreviewHeight=100;
        /// <summary>Visible list rows in a standard-height card.</summary>
        internal const int VisibleRows=8;
        /// <summary>Row height in Minimal/Soft list cards.</summary>
        internal const int RowHeight=32;
        /// <summary>Row height in the native-like Grasshopper list card.</summary>
        internal const int GhRowHeight=25;

        /// <summary>Design: Grasshopper native OpenColor-inspired card (default).</summary>
        internal const int DesignGrasshopper=0;
        /// <summary>Design: flat white Minimal card with hairlines.</summary>
        internal const int DesignMinimal=1;
        /// <summary>Design: warm rounded Soft card with tonal surfaces.</summary>
        internal const int DesignSoft=2;
        /// <summary>Number of supported design styles.</summary>
        internal const int DesignCount=3;
        /// <summary>User-facing design style names in index order.</summary>
        internal static readonly string[] DesignNames={"Grasshopper","Minimal","Soft"};

        /// <summary>
        /// Compact user-facing version label ("0.3.0" for assembly 0.3.0.0).
        /// A non-zero fourth part is kept if a future build uses revision numbers
        /// (for example "0.3.0.1"), while the combined 0.3.0 package shows "0.3.0".
        /// </summary>
        internal static string VersionLabel(Version version)
        {
            if(version==null)return "";
            return version.Revision>0?version.ToString(4):version.Major+"."+version.Minor+"."+version.Build;
        }

        /// <summary>Accent index: follow Grasshopper 2's own amber-gold/blue accent (default).</summary>
        internal const int AccentFollowGrasshopper=0;
        /// <summary>Accent index for wire-teal.</summary>
        internal const int AccentTeal=1;
        /// <summary>Accent index for blue.</summary>
        internal const int AccentBlue=2;
        /// <summary>Accent index for violet.</summary>
        internal const int AccentViolet=3;
        /// <summary>Accent index for amber.</summary>
        internal const int AccentAmber=4;
        /// <summary>Accent index for rose.</summary>
        internal const int AccentRose=5;
        /// <summary>Accent index for graphite.</summary>
        internal const int AccentGraphite=6;
        /// <summary>Number of supported color accents.</summary>
        internal const int AccentCount=7;
        /// <summary>User-facing accent names in index order.</summary>
        internal static readonly string[] AccentNames={"Follow GH2","Teal","Blue","Violet","Amber","Rose","Graphite"};
        /// <summary>Opaque ARGB accent colors indexed like <see cref="AccentNames"/>.</summary>
        internal static readonly int[] AccentArgb={
            unchecked((int)0xFFF59F00),
            unchecked((int)0xFF117973),
            unchecked((int)0xFF2F6FED),
            unchecked((int)0xFF6D4AC4),
            unchecked((int)0xFFB86A00),
            unchecked((int)0xFFB43B63),
            unchecked((int)0xFF505862)
        };

        /// <summary>Rail placement: detached compact card at the top-left of the catalog.</summary>
        internal const int RailFloating=0;
        /// <summary>Rail placement: full-height docked strip joined to the left edge of the catalog card.</summary>
        internal const int RailSticking=1;
        /// <summary>Rail placement: hidden rail; @fv/@gr tokens still work.</summary>
        internal const int RailNone=2;
        /// <summary>Number of supported rail placements.</summary>
        internal const int RailModeCount=3;
        /// <summary>
        /// User-facing rail placement names in index order. "Detached" is the
        /// separate top-left card (persisted as RailFloating/ShowRail+RailFloating)
        /// and "Docked" is the strip joined to the list card (persisted as
        /// RailSticking/ShowRail). The stored keys stay unchanged so existing
        /// settings keep their choice.
        /// </summary>
        internal static readonly string[] RailModeNames={"Detached","Docked","No rail"};

        /// <summary>Clamps a stored layout index to a valid choice.</summary>
        internal static int ClampLayout(int value)=>Math.Max(0,Math.Min(LayoutCount-1,value));
        /// <summary>Clamps a stored design index to a valid choice.</summary>
        internal static int ClampDesign(int value)=>Math.Max(0,Math.Min(DesignCount-1,value));
        /// <summary>Clamps a stored accent index to a valid choice.</summary>
        internal static int ClampAccent(int value)=>Math.Max(0,Math.Min(AccentCount-1,value));
        /// <summary>True when the accent follows Grasshopper 2's own palette.</summary>
        internal static bool FollowsGrasshopper(int index)=>ClampAccent(index)==AccentFollowGrasshopper;
        /// <summary>Returns the opaque ARGB accent color for an accent index.</summary>
        internal static int AccentColor(int index)=>AccentArgb[ClampAccent(index)];

        /// <summary>
        /// Linear blend of two opaque ARGB colors per channel, rounded to a
        /// byte. Hosts use it for selection and hover tints derived from an
        /// accent without duplicating color math.
        /// </summary>
        internal static int Blend(int from,int to,double amount)
        {
            double t=Math.Max(0,Math.Min(1,amount));
            int r=BlendChannel((from>>16)&255,(to>>16)&255,t);
            int g=BlendChannel((from>>8)&255,(to>>8)&255,t);
            int b=BlendChannel(from&255,to&255,t);
            return unchecked((int)(0xFF000000u|((uint)r<<16)|((uint)g<<8)|(uint)b));
        }

        /// <summary>Blends one 0-255 color channel with rounding.</summary>
        static int BlendChannel(int from,int to,double t)=>(int)Math.Round(from*(1-t)+to*t);
    }

    /// <summary>
    /// A user-defined palette saved in GH2 preferences. Colors are opaque ARGB
    /// values for the background (paper), text (ink) and selection/accent.
    /// Shape/design tokens still come from the selected Design style.
    /// </summary>
    public sealed class CustomPalette
    {
        /// <summary>Display name chosen by the user.</summary>
        public string Name="Custom palette";
        /// <summary>Background/paper color as opaque ARGB.</summary>
        public int Paper=unchecked((int)0xFFFFFFFF);
        /// <summary>Text/ink color as opaque ARGB.</summary>
        public int Ink=unchecked((int)0xFF212529);
        /// <summary>Selection/accent color as opaque ARGB.</summary>
        public int Highlight=unchecked((int)0xFFF59F00);

        /// <summary>Returns an independent copy for editing or persistence.</summary>
        public CustomPalette Clone()=>new CustomPalette{Name=Name,Paper=Paper,Ink=Ink,Highlight=Highlight};
    }}
