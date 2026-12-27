// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Resolved design tokens for one GH2 surface (popup, Options or
    /// Statistics): layout, design style, accent and every surface/border/
    /// selection color and radius derived from them. All three designs render
    /// their search field at the bottom of the list card. Following Grasshopper
    /// 2 uses the native grey/blue OpenColor palette for Grasshopper, the blue
    /// accent for Minimal and a cool blue capsule treatment for Soft; Minimal
    /// is an ink-on-paper sheet with hairlines and Soft is a rounded capsule
    /// style. Only the choice names, indices and accent colors come from UiStyle.
    /// </summary>
    internal sealed class PaletteTheme
    {
        /// <summary>Layout: Grasshopper style with a floating hover preview card.</summary>
        internal const int LayoutNative=UiStyle.LayoutDetailed;
        /// <summary>Layout: compact fixed right-hand preview sidebar.</summary>
        internal const int LayoutCompact=UiStyle.LayoutPreviewOnly;
        /// <summary>Layout: wider fixed right-hand preview sidebar.</summary>
        internal const int LayoutNoSidebar=UiStyle.LayoutNoSidebar;
        /// <summary>User-facing layout names for Options.</summary>
        internal static readonly string[] LayoutNames=UiStyle.LayoutNames;
        /// <summary>User-facing design style names for Options.</summary>
        internal static readonly string[] DesignNames=UiStyle.DesignNames;
        /// <summary>User-facing accent names for Options.</summary>
        internal static readonly string[] AccentNames=UiStyle.AccentNames;

        /// <summary>Selected layout index.</summary>
        internal int Layout;
        /// <summary>Selected design style index.</summary>
        internal int Design;
        /// <summary>Selected accent index (0 = follow Grasshopper 2).</summary>
        internal int AccentIndex;
        /// <summary>True for the default Grasshopper design.</summary>
        internal bool Grasshopper;
        /// <summary>True for the flat Minimal design.</summary>
        internal bool Minimal;
        /// <summary>True for the rounded Soft design.</summary>
        internal bool SoftStyle;
        /// <summary>True when the accent follows Grasshopper 2's own palette (native grey/blue for Grasshopper, blue for Minimal and Soft).</summary>
        internal bool FollowGrasshopper;

        /// <summary>Card/background paper color.</summary>
        internal Color Paper;
        /// <summary>Primary text/icon color.</summary>
        internal Color Ink;
        /// <summary>Secondary text, captions and status color.</summary>
        internal Color Muted;
        /// <summary>Status-line text color.</summary>
        internal Color StatusInk;
        /// <summary>Hairline separator color.</summary>
        internal Color Rule;
        /// <summary>One-pixel card border color (never a dark outline).</summary>
        internal Color Edge;
        /// <summary>Primary accent (follows Grasshopper 2 gold by default).</summary>
        internal Color Accent;
        /// <summary>Darker accent used for badges, borders and hover ink.</summary>
        internal Color AccentDeep;
        /// <summary>Soft fill derived from the accent.</summary>
        internal Color Highlight;
        /// <summary>Hover row fill.</summary>
        internal Color HoverFill;
        /// <summary>Hover row title color.</summary>
        internal Color HoverInk;
        /// <summary>Focus color for the search field (blue when following GH2).</summary>
        internal Color Focus;
        /// <summary>Search field fill.</summary>
        internal Color SearchFill;
        /// <summary>Search field border (or underline) color.</summary>
        internal Color SearchBorder;
        /// <summary>Typed query text color.</summary>
        internal Color SearchInk;
        /// <summary>Magnifier icon color.</summary>
        internal Color Magnifier;
        /// <summary>Painted search placeholder color when the query is empty.</summary>
        internal Color Placeholder;
        /// <summary>Accent-derived color of the small favorite star beside row names.</summary>
        internal Color FavoriteStar;
        /// <summary>Selected row fill gradient top.</summary>
        internal Color SelectionTop;
        /// <summary>Selected row fill gradient bottom.</summary>
        internal Color SelectionBottom;
        /// <summary>Selected row title color.</summary>
        internal Color SelectionInk;
        /// <summary>Selected row category color.</summary>
        internal Color SelectionMuted;
        /// <summary>Selected row outline color (may be transparent).</summary>
        internal Color SelectionBorder;
        /// <summary>Left accent bar color on the selected row (Minimal); transparent when unused.</summary>
        internal Color SelectionBar;

        /// <summary>Preview image frame fill.</summary>
        internal Color FrameFill;
        /// <summary>Preview image frame border.</summary>
        internal Color FrameBorder;
        /// <summary>Preview title color.</summary>
        internal Color TitleInk;
        /// <summary>Preview subtitle color.</summary>
        internal Color SubInk;
        /// <summary>Preview description color.</summary>
        internal Color DescInk;
        /// <summary>Scrollbar track color.</summary>
        internal Color Track;
        /// <summary>Scrollbar thumb color.</summary>
        internal Color Thumb;
        /// <summary>Drop shadow tint.</summary>
        internal Color ShadowColor;

        /// <summary>Outer card corner radius (also the preview card radius; Soft keeps a small preview radius).</summary>
        internal float CardRadius;
        /// <summary>Outer corner radius of the list card; Soft uses a larger fillet here than on its preview card.</summary>
        internal float ListCardRadius;
        /// <summary>Row highlight corner radius.</summary>
        internal float RowRadius;
        /// <summary>Preview frame corner radius.</summary>
        internal float FrameRadius;
        /// <summary>Search field corner radius.</summary>
        internal float SearchRadius;
        /// <summary>Search field border or underline thickness.</summary>
        internal float SearchBorderWidth;
        /// <summary>True when the search field draws only a bottom accent underline.</summary>
        internal bool SearchUnderline;
        /// <summary>True when the selected row is filled (Grasshopper and Soft).</summary>
        internal bool SelectedFilled;
        /// <summary>True when a small COMPONENTS caption precedes the rows (unused in the bottom-search layout).</summary>
        internal bool ShowsSectionLabel;
        /// <summary>True when row categories/titles use uppercase captions (Minimal).</summary>
        internal bool UppercaseCategory;
        /// <summary>True when cards cast a soft layered shadow.</summary>
        internal bool HasShadow;
        /// <summary>Shadow depth in logical pixels.</summary>
        internal float ShadowDepth;
        /// <summary>Shadow base alpha.</summary>
        internal int ShadowAlpha;

        /// <summary>Resolves tokens from current GH2 preferences (including a selected custom palette).</summary>
        internal PaletteTheme(Gh2Preferences prefs) : this(prefs==null?0:prefs.Layout,prefs==null?0:prefs.Design,prefs==null?0:prefs.Accent,prefs==null?null:prefs.CustomPaletteAt(prefs.Accent)) { }

        /// <summary>Resolves tokens from explicit layout, design and built-in accent indices.</summary>
        internal PaletteTheme(int layout,int design,int accent) : this(layout,design,accent,null) { }

        /// <summary>
        /// Resolves tokens from explicit layout, design, accent index and an
        /// optional custom palette. A custom palette overrides Paper, Ink and
        /// the accent (Highlight); the Design still controls shape, radius,
        /// shadow and search-field form.
        /// </summary>
        internal PaletteTheme(int layout,int design,int accent,CustomPalette custom)
        {
            Layout=UiStyle.ClampLayout(layout);
            Design=UiStyle.ClampDesign(design);
            AccentIndex=custom!=null?Math.Max(0,accent):UiStyle.ClampAccent(accent);
            Grasshopper=Design==UiStyle.DesignGrasshopper;
            Minimal=Design==UiStyle.DesignMinimal;
            SoftStyle=Design==UiStyle.DesignSoft;
            FollowGrasshopper=custom==null && UiStyle.FollowsGrasshopper(AccentIndex);
            Accent=custom!=null?Color.FromArgb(custom.Highlight):Color.FromArgb(UiStyle.AccentColor(AccentIndex));
            // Minimal and Soft no longer use the old gold Follow-GH2 accent:
            // their default is the blue accent #2F6FED while the Grasshopper
            // design keeps its native grey/blue palette below.
            if(FollowGrasshopper && !Grasshopper)Accent=Color.FromArgb(47,111,237);
            var black=Color.FromArgb(0,0,0);
            AccentDeep=UiDraw.Mix(Accent,black,0.20);
            if(custom!=null){
                ApplyCustom(custom);
                return;
            }
            if(FollowGrasshopper && Grasshopper){
                // Default palette = native Grasshopper 2 search colors (OpenColor):
                // light cool-grey panel, dark ink and the tentative blue selection.
                ApplyNativeDefault();
                return;
            }

            if(Minimal)
            {
                // Minimal: pure white sheet, hairlines, no fills at rest, no shadow.
                Paper=Color.FromArgb(255,255,255);
                Ink=Color.FromArgb(17,20,24);
                Muted=Color.FromArgb(118,126,135);
                StatusInk=Muted;
                Rule=Color.FromArgb(236,238,240);
                Edge=Color.FromArgb(213,218,223);
                SearchFill=Paper;
                SearchBorder=Accent;
                SearchInk=Ink;
                Magnifier=Ink;
                Placeholder=UiDraw.Mix(Ink,Paper,0.50f);
                FavoriteStar=UiDraw.Mix(Accent,Ink,0.15f);
                Focus=Accent;
                SearchBorderWidth=2;SearchRadius=0;SearchUnderline=true;
                SelectionTop=Paper;SelectionBottom=Paper;
                SelectionInk=Color.FromArgb(14,17,20);
                SelectionMuted=Color.FromArgb(95,102,110);
                SelectionBorder=Color.FromArgb(0,0,0,0);
                SelectionBar=Accent;
                HoverFill=Color.FromArgb(250,250,250);
                HoverInk=Color.FromArgb(31,36,41);
                Highlight=UiDraw.Mix(Paper,Accent,0.10);
                FrameFill=Color.FromArgb(252,252,251);
                FrameBorder=Color.FromArgb(213,218,223);
                TitleInk=Ink;
                SubInk=Color.FromArgb(138,145,153);
                DescInk=Color.FromArgb(75,85,99);
                Track=Color.FromArgb(236,238,240);
                Thumb=Ink;
                ShadowColor=black;
                CardRadius=2;ListCardRadius=2;RowRadius=0;FrameRadius=0;
                SelectedFilled=false;ShowsSectionLabel=false;UppercaseCategory=true;
                HasShadow=false;ShadowDepth=0;ShadowAlpha=0;
                return;
            }

            if(SoftStyle)
            {
                if(FollowGrasshopper)
                {
                    // Default Soft design: white card with a small fillet, solid
                    // light-blue capsule rows, a cool blue-grey hover tint and a
                    // rounded blue-outlined bottom search field.
                    ApplyCustom(new CustomPalette{
                        Paper=unchecked((int)0xFFFFFFFF),Ink=unchecked((int)0xFF111418),Highlight=Accent.ToArgb()
                    });
                    var selection=Color.FromArgb(152,201,255);
                    var searchBlue=Color.FromArgb(28,126,214);
                    SearchFill=Paper;
                    SearchBorder=searchBlue;
                    SearchBorderWidth=0.5f;
                    SearchRadius=14;
                    SearchUnderline=false;
                    Focus=searchBlue;
                    Thumb=Accent;
                    SelectionTop=selection;
                    SelectionBottom=selection;
                    SelectionInk=Color.FromArgb(17,20,24);
                    SelectionMuted=Muted;
                    SelectionBorder=Color.FromArgb(0,0,0,0);
                    HoverFill=Color.FromArgb(215,223,232);
                    HoverInk=Ink;
                    Highlight=UiDraw.Mix(Paper,selection,0.18);
                    FrameFill=UiDraw.Mix(Paper,selection,0.09);
                    FrameBorder=UiDraw.Mix(Paper,selection,0.26);
                    CardRadius=4;ListCardRadius=16;RowRadius=15;FrameRadius=4;
                    SelectedFilled=true;ShowsSectionLabel=false;UppercaseCategory=false;
                    HasShadow=true;ShadowDepth=20;ShadowAlpha=42;ShadowColor=Ink;
                    return;
                }
                // Other accents keep Soft's accent-tinted selection and hover
                // while sharing the same filleted capsule shape as the default.
                ApplyCustom(new CustomPalette{
                    Paper=unchecked((int)0xFFFFFFFF),Ink=unchecked((int)0xFF111418),Highlight=Accent.ToArgb()
                });
                SelectionTop=UiDraw.Mix(Paper,Accent,0.14);
                SelectionBottom=UiDraw.Mix(Paper,Accent,0.24);
                SelectionInk=Ink;
                SelectionMuted=Muted;
                return;
            }

            // Grasshopper: native OpenColor-inspired light cool-grey card with
            // no dark boundary, amber-gold selection and blue focus/hover.
            Paper=Color.FromArgb(248,249,250);
            Ink=Color.FromArgb(33,37,41);
            Muted=Color.FromArgb(92,99,106);
            StatusInk=Muted;
            Rule=UiDraw.Mix(Paper,Ink,0.10);
            Edge=Color.FromArgb(213,218,223);
            // Native GH2 bottom search strip: full-width flat white field with
            // no outline, fillet or inset padding around it.
            SearchFill=Color.FromArgb(255,255,255);
            SearchBorder=Color.FromArgb(0,0,0,0);
            SearchInk=Ink;
            Magnifier=Color.FromArgb(52,58,64);
            Placeholder=UiDraw.Mix(Ink,Paper,0.50f);
            FavoriteStar=UiDraw.Mix(Accent,Ink,0.15f);
            Focus=Accent;
            SearchBorderWidth=0f;SearchRadius=0;SearchUnderline=false;
            if(FollowGrasshopper)
            {
                SelectionTop=Color.FromArgb(255,212,59);
                SelectionBottom=Color.FromArgb(252,196,25);
                SelectionInk=Color.FromArgb(27,20,0);
                SelectionMuted=Color.FromArgb(92,68,0);
                SelectionBorder=Color.FromArgb(230,119,0);
                // Hover uses the same accent tint formula as every other design
                // (no separate blue) so colours stay unified across styles.
                HoverFill=UiDraw.Mix(Paper,Accent,0.09);
                HoverInk=Ink;
                Thumb=Accent;
            }
            else
            {
                SelectionTop=UiDraw.Mix(Paper,Accent,0.15);
                SelectionBottom=UiDraw.Mix(Paper,Accent,0.22);
                SelectionInk=Ink;
                SelectionMuted=UiDraw.Mix(Ink,Accent,0.45);
                SelectionBorder=UiDraw.Mix(Paper,Accent,0.45);
                HoverFill=UiDraw.Mix(Paper,Accent,0.09);
                HoverInk=Ink;
                Thumb=Accent;
            }
            SelectionBar=Color.FromArgb(0,0,0,0);
            Highlight=SelectionBottom;
            FrameFill=Color.FromArgb(255,255,255);
            FrameBorder=Color.FromArgb(198,204,210);
            TitleInk=Ink;
            SubInk=Muted;
            DescInk=Color.FromArgb(52,58,64);
            Track=UiDraw.Mix(Paper,Ink,0.10);
            ShadowColor=Color.FromArgb(20,25,30);
            CardRadius=2;ListCardRadius=2;RowRadius=0;FrameRadius=3;
            SelectedFilled=true;ShowsSectionLabel=false;UppercaseCategory=false;
            HasShadow=true;ShadowDepth=14;ShadowAlpha=46;
        }

        /// <summary>True when the preview card/sidebar height should be the compact Grasshopper height.</summary>
        internal bool CompactPreview=>Grasshopper;

        /// <summary>
        /// Applies a user-defined palette (Background, Text, Selection) on top
        /// of the selected design's shape tokens. Derived colors are mixed from
        /// those three so surfaces, dividers, hover and preview frames stay
        /// coherent; selection text picks a contrasting ink automatically.
        /// </summary>
        void ApplyCustom(CustomPalette custom)
        {
            var paper=Color.FromArgb(custom.Paper);
            var ink=Color.FromArgb(custom.Ink);
            var sel=Color.FromArgb(custom.Highlight);
            Paper=paper;
            Ink=ink;
            Muted=UiDraw.Mix(ink,paper,0.46);
            StatusInk=Muted;
            Rule=UiDraw.Mix(paper,ink,0.10);
            Edge=UiDraw.Mix(paper,ink,0.20);
            Track=UiDraw.Mix(paper,ink,0.10);
            Thumb=sel;
            SelectionInk=ContrastInk(sel);
            SelectionMuted=UiDraw.Mix(SelectionInk,sel,0.30);
            SelectionBorder=UiDraw.Mix(sel,ink,0.32);
            HoverFill=UiDraw.Mix(paper,sel,0.10);
            HoverInk=ink;
            Magnifier=UiDraw.Mix(ink,paper,0.25);
            // Search placeholder and favorite star derive from the same three
            // palette roles so custom palettes and every accent stay coherent.
            Placeholder=UiDraw.Mix(ink,paper,0.50);
            FavoriteStar=UiDraw.Mix(sel,ink,0.20);
            Focus=sel;
            TitleInk=ink;
            SubInk=Muted;
            DescInk=UiDraw.Mix(ink,paper,0.18);
            Highlight=UiDraw.Mix(paper,sel,0.18);
            FrameBorder=UiDraw.Mix(paper,ink,0.22);
            SelectionBar=Color.FromArgb(0,0,0,0);
            SelectionTop=UiDraw.Mix(sel,paper,0.06);
            SelectionBottom=sel;

            if(Minimal)
            {
                SearchFill=paper;
                SearchBorder=sel;
                SearchInk=ink;
                SearchBorderWidth=2;SearchRadius=0;SearchUnderline=true;
                SelectionTop=paper;SelectionBottom=paper;
                SelectionBar=sel;
                HoverFill=UiDraw.Mix(paper,ink,0.04);
                HoverInk=ink;
                SelectedFilled=false;ShowsSectionLabel=false;UppercaseCategory=true;
                CardRadius=2;ListCardRadius=2;RowRadius=0;FrameRadius=0;
                FrameFill=UiDraw.Mix(paper,ink,0.025);
                HasShadow=false;ShadowDepth=0;ShadowAlpha=0;ShadowColor=Color.FromArgb(0,0,0);
            }
            else if(SoftStyle)
            {
                // Accent-tinted Soft shape: the list card has the larger Soft
                // fillet, the preview card keeps the small radius, rows stay full
                // capsules and the bottom search field is a near-capsule.
                SearchFill=UiDraw.Mix(paper,sel,0.10);
                SearchBorder=UiDraw.Mix(paper,sel,0.30);
                SearchInk=ink;
                SearchBorderWidth=1.5f;SearchRadius=14;SearchUnderline=false;
                SelectedFilled=true;ShowsSectionLabel=false;UppercaseCategory=false;
                CardRadius=4;ListCardRadius=16;RowRadius=15;FrameRadius=4;
                FrameFill=UiDraw.Mix(paper,sel,0.09);
                FrameBorder=UiDraw.Mix(paper,sel,0.26);
                HoverFill=UiDraw.Mix(paper,sel,0.08);
                HasShadow=true;ShadowDepth=20;ShadowAlpha=42;ShadowColor=ink;
            }
            else
            {
                // Grasshopper stays native: flat full-width white bottom search strip.
                SearchFill=Color.FromArgb(255,255,255);
                SearchBorder=Color.FromArgb(0,0,0,0);
                SearchInk=ink;
                SearchBorderWidth=0f;SearchRadius=0;SearchUnderline=false;
                SelectedFilled=true;ShowsSectionLabel=false;UppercaseCategory=false;
                CardRadius=2;ListCardRadius=2;RowRadius=0;FrameRadius=3;
                FrameFill=UiDraw.Mix(paper,sel,0.04);
                FrameBorder=UiDraw.Mix(paper,ink,0.22);
                HoverFill=UiDraw.Mix(paper,sel,0.10);
                HasShadow=true;ShadowDepth=14;ShadowAlpha=46;ShadowColor=ink;
            }
        }

        /// <summary>
        /// Default "Follow GH2" palette, taken from the native GH2 search list:
        /// light cool-grey background (#DEE2E6), dark ink (#212529) and the
        /// tentative blue selection (#96C8FF) with a blue search outline.
        /// Applied as the default colors in every design style.
        /// </summary>
        void ApplyNativeDefault()
        {
            ApplyCustom(new CustomPalette{
                Name="Follow GH2",
                Paper=unchecked((int)0xFFDEE2E6),
                Ink=unchecked((int)0xFF212529),
                Highlight=unchecked((int)0xFF96C8FF)
            });
            var blue=Color.FromArgb(28,126,214);
            if(Minimal){
                SearchFill=Paper;
                SearchBorder=blue;
            }else if(SoftStyle){
                SearchFill=UiDraw.Mix(Paper,Color.FromArgb(255,255,255),0.55);
                SearchBorder=blue;
            }else{
                // Grasshopper: native flat full-width white bottom search strip (no outline/fillet).
                SearchFill=Color.FromArgb(255,255,255);
                SearchBorder=Color.FromArgb(0,0,0,0);
                SearchBorderWidth=0f;SearchRadius=0;
            }
        }

        /// <summary>Returns a readable ink (near-white or near-black) for a filled selection color.</summary>
        static Color ContrastInk(Color background)
        {
            int argb=background.ToArgb();
            double lum=0.2126*((argb>>16)&255)+0.7152*((argb>>8)&255)+0.0722*(argb&255);
            return lum<140?Color.FromArgb(255,255,255):Color.FromArgb(17,20,24);
        }
    }
}
