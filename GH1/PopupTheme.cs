// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Drawing;

namespace WireSensei
{
    /// <summary>
    /// Resolved colors and shape tokens for one GH1 popup surface. This is the
    /// System.Drawing WinForms port of GH2's PaletteTheme (0.2.20+): GH1 now
    /// shares the three GH2 designs (Grasshopper, Minimal, Soft), the bottom
    /// search field and the Follow-GH2 / six-accent / custom-palette colors.
    /// Only design names, accent colors and base constants come from UiStyle.
    /// </summary>
    internal sealed class PopupTheme
    {
        /// <summary>True for the compact native-style Grasshopper list card.</summary>
        internal bool Grasshopper;
        /// <summary>True for the flat white Minimal design.</summary>
        internal bool Minimal;
        /// <summary>True for the rounded Soft design.</summary>
        internal bool SoftStyle;
        /// <summary>True when the accent follows GH2's own defaults.</summary>
        internal bool FollowGrasshopper;
        /// <summary>Selected design, accent and resolved custom palette index (diagnostics).</summary>
        internal int Design, AccentIndex;

        /// <summary>Card paper/background color.</summary>
        internal Color Paper;
        /// <summary>Primary text and icon tint color.</summary>
        internal Color Ink;
        /// <summary>Secondary text, category and muted color.</summary>
        internal Color Muted;
        /// <summary>Hairline rule color.</summary>
        internal Color Rule;
        /// <summary>One-pixel card edge color.</summary>
        internal Color Edge;
        /// <summary>Primary accent color.</summary>
        internal Color Accent;
        /// <summary>Darker accent used for secondary accents.</summary>
        internal Color AccentDeep;
        /// <summary>Soft accent tint derived from the design colors.</summary>
        internal Color Highlight;
        /// <summary>Hover row fill.</summary>
        internal Color HoverFill;
        /// <summary>Hover row ink.</summary>
        internal Color HoverInk;
        /// <summary>Focus/search accent color.</summary>
        internal Color Focus;
        /// <summary>Bottom search field fill.</summary>
        internal Color SearchFill;
        /// <summary>Bottom search underline/border color.</summary>
        internal Color SearchBorder;
        /// <summary>Search field text color.</summary>
        internal Color SearchInk;
        /// <summary>Magnifier glyph color.</summary>
        internal Color Magnifier;
        /// <summary>Accent-derived color of the small favorite star beside row names.</summary>
        internal Color FavoriteStar;
        /// <summary>Selected row fill top color.</summary>
        internal Color SelectionTop;
        /// <summary>Selected row fill bottom color.</summary>
        internal Color SelectionBottom;
        /// <summary>Selected row title color.</summary>
        internal Color SelectionInk;
        /// <summary>Selected row category color.</summary>
        internal Color SelectionMuted;
        /// <summary>Selected row/capsule border color.</summary>
        internal Color SelectionBorder;
        /// <summary>Minimal's selected-row left bar color.</summary>
        internal Color SelectionBar;
        /// <summary>Preview frame fill (reserved for metadata preview styling).</summary>
        internal Color FrameFill;
        /// <summary>Preview frame border (reserved for metadata preview styling).</summary>
        internal Color FrameBorder;
        /// <summary>Scrollbar track color.</summary>
        internal Color Track;
        /// <summary>Scrollbar thumb color.</summary>
        internal Color Thumb;
        /// <summary>Soft drop shadow tint.</summary>
        internal Color ShadowColor;

        /// <summary>List card corner radius.</summary>
        internal float ListCardRadius;
        /// <summary>Selected/hover row radius.</summary>
        internal float RowRadius;
        /// <summary>Preview frame radius.</summary>
        internal float FrameRadius;
        /// <summary>Search field corner radius.</summary>
        internal float SearchRadius;
        /// <summary>Search underline/border thickness.</summary>
        internal float SearchBorderWidth;
        /// <summary>True when the search field is only a bottom accent underline.</summary>
        internal bool SearchUnderline;
        /// <summary>True when the selected row receives a filled highlight.</summary>
        internal bool SelectedFilled;
        /// <summary>True when categories are uppercase (Minimal).</summary>
        internal bool UppercaseCategory;
        /// <summary>True when the design normally casts a soft shadow (no pixel-alpha shadow in GH1).</summary>
        internal bool HasShadow;
        /// <summary>Shadow depth in logical pixels.</summary>
        internal float ShadowDepth;
        /// <summary>Shadow base alpha.</summary>
        internal int ShadowAlpha;
        /// <summary>Opaque palette opacity from the legacy Swatch Paper alpha channel.</summary>
        internal byte Opacity=255;

        /// <summary>Resolves the theme from current GH1 preferences (design and accent).</summary>
        internal PopupTheme(Preferences prefs) : this(prefs==null?0:prefs.EffectiveDesign,prefs==null?0:prefs.EffectiveAccent,CustomAt(prefs)) { }

        /// <summary>Resolves the custom Swatch selected by an accent index, or null for built-ins/out of range.</summary>
        static Swatch CustomAt(Preferences prefs)
        {
            if(prefs==null || prefs.Styles==null)return null;
            int index=prefs.EffectiveAccent-UiStyle.AccentCount;
            return index>=0 && index<prefs.Styles.Count?prefs.Styles[index]:null;
        }

        /// <summary>Resolves the theme from explicit design, accent and optional custom palette choices.</summary>
        internal PopupTheme(int design,int accent,Swatch custom)
        {
            Design=UiStyle.ClampDesign(design);
            Grasshopper=Design==UiStyle.DesignGrasshopper;
            Minimal=Design==UiStyle.DesignMinimal;
            SoftStyle=Design==UiStyle.DesignSoft;
            bool useCustom=custom!=null;
            int builtIn=accent>=0 && accent<UiStyle.AccentCount?accent:UiStyle.AccentFollowGrasshopper;
            AccentIndex=useCustom?(accent>=UiStyle.AccentCount?accent:UiStyle.AccentCount):builtIn;
            FollowGrasshopper=!useCustom && UiStyle.FollowsGrasshopper(builtIn);
            Accent=useCustom?SafeColor(custom.Highlight):Color.FromArgb(UiStyle.AccentColor(builtIn));
            if(FollowGrasshopper && !Grasshopper)Accent=Color.FromArgb(47,111,237);
            AccentDeep=Mix(Accent,Color.Black,0.20);

            if(useCustom){
                // Legacy GH1 Swatch colors may carry alpha: Render blends them
                // against the opaque paper and returns the window opacity, which
                // preserves user opacity while the new design owns the shapes.
                Theme rendered=custom.Render();
                Opacity=rendered.Opacity;
                ApplyCustom(rendered.Paper,rendered.Ink,rendered.Highlight);
                return;
            }
            if(FollowGrasshopper && Grasshopper){
                ApplyNativeDefault();
                return;
            }
            if(Minimal){
                ApplyMinimal();
                return;
            }
            if(SoftStyle){
                if(FollowGrasshopper){
                    // Default Soft design: white sheet, solid #98C9FF capsule
                    // selection, cool #D7DFE8 hover, 16 px list fillet and a
                    // radius-14 bottom search near-capsule with a thin blue line.
                    ApplyCustom(Color.White,Color.FromArgb(17,20,24),Accent);
                    Color selection=Color.FromArgb(152,201,255);
                    Color searchBlue=Color.FromArgb(28,126,214);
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
                    Highlight=Mix(Paper,selection,0.18);
                    FrameFill=Mix(Paper,selection,0.09);
                    FrameBorder=Mix(Paper,selection,0.26);
                    ListCardRadius=16;RowRadius=15;FrameRadius=4;
                    SelectedFilled=true;UppercaseCategory=false;
                    HasShadow=true;ShadowDepth=20;ShadowAlpha=42;ShadowColor=Ink;
                    return;
                }
                // Accent-tinted Soft keeps the same 16/14 px fillets while the
                // selection fill becomes an accent gradient.
                ApplyCustom(Color.White,Color.FromArgb(17,20,24),Accent);
                SelectionTop=Mix(Paper,Accent,0.14);
                SelectionBottom=Mix(Paper,Accent,0.24);
                SelectionInk=Ink;
                SelectionMuted=Muted;
                return;
            }
            // Native-style Grasshopper with a manual accent: cool-grey card,
            // accent-tinted selection gradient and neutral bottom search field.
            Paper=Color.FromArgb(248,249,250);
            Ink=Color.FromArgb(33,37,41);
            Muted=Color.FromArgb(92,99,106);
            Rule=Mix(Paper,Ink,0.10);
            Edge=Color.FromArgb(213,218,223);
            // Native GH2 bottom search strip: full-width flat white field with
            // no outline, fillet or inset padding around it.
            SearchFill=Color.White;
            SearchBorder=Color.FromArgb(0,0,0,0);
            SearchInk=Ink;
            Magnifier=Color.FromArgb(52,58,64);
            FavoriteStar=Mix(Accent,Ink,0.15);
            Focus=Accent;
            SearchBorderWidth=0f;SearchRadius=0;SearchUnderline=false;
            SelectionTop=Mix(Paper,Accent,0.15);
            SelectionBottom=Mix(Paper,Accent,0.22);
            SelectionInk=Ink;
            SelectionMuted=Mix(Ink,Accent,0.45);
            SelectionBorder=Mix(Paper,Accent,0.45);
            HoverFill=Mix(Paper,Accent,0.09);
            HoverInk=Ink;
            Thumb=Accent;
            FavoriteStar=Mix(Accent,Ink,0.15);
            SelectionBar=Color.FromArgb(0,0,0,0);
            Highlight=SelectionBottom;
            FrameFill=Color.White;
            FrameBorder=Color.FromArgb(198,204,210);
            Track=Mix(Paper,Ink,0.10);
            ShadowColor=Color.FromArgb(20,25,30);
            ListCardRadius=2;RowRadius=0;FrameRadius=3;
            SelectedFilled=true;UppercaseCategory=false;
            HasShadow=true;ShadowDepth=14;ShadowAlpha=46;
        }

        /// <summary>Builds the flat Minimal design tokens around the selected accent.</summary>
        void ApplyMinimal()
        {
            Paper=Color.White;
            Ink=Color.FromArgb(17,20,24);
            Muted=Color.FromArgb(118,126,135);
            Rule=Color.FromArgb(236,238,240);
            Edge=Color.FromArgb(213,218,223);
            SearchFill=Paper;
            SearchBorder=Accent;
            SearchInk=Ink;
            Magnifier=Ink;
            FavoriteStar=Mix(Accent,Ink,0.15);
            Focus=Accent;
            SearchBorderWidth=2;SearchRadius=0;SearchUnderline=true;
            SelectionTop=Paper;SelectionBottom=Paper;
            SelectionInk=Color.FromArgb(14,17,20);
            SelectionMuted=Color.FromArgb(95,102,110);
            SelectionBorder=Color.FromArgb(0,0,0,0);
            SelectionBar=Accent;
            HoverFill=Color.FromArgb(250,250,250);
            HoverInk=Color.FromArgb(31,36,41);
            Highlight=Mix(Paper,Accent,0.10);
            FrameFill=Color.FromArgb(252,252,251);
            FrameBorder=Color.FromArgb(213,218,223);
            Track=Color.FromArgb(236,238,240);
            Thumb=Ink;
            ShadowColor=Color.Black;
            ListCardRadius=2;RowRadius=0;FrameRadius=0;
            SelectedFilled=false;UppercaseCategory=true;
            HasShadow=false;ShadowDepth=0;ShadowAlpha=0;
        }

        /// <summary>Applies custom colors over the selected design's shape tokens (GH2 0.2.20 logic).</summary>
        void ApplyCustom(Color paper,Color ink,Color sel)
        {
            Paper=paper;
            Ink=ink;
            Muted=Mix(ink,paper,0.46);
            Rule=Mix(paper,ink,0.10);
            Edge=Mix(paper,ink,0.20);
            Track=Mix(paper,ink,0.10);
            Thumb=sel;
            SelectionInk=ContrastInk(sel);
            SelectionMuted=Mix(SelectionInk,sel,0.30);
            SelectionBorder=Mix(sel,ink,0.32);
            HoverFill=Mix(paper,sel,0.10);
            HoverInk=ink;
            Magnifier=Mix(ink,paper,0.25);
            // Favorite star derives from the custom selection accent and ink.
            FavoriteStar=Mix(sel,ink,0.20);
            Focus=sel;
            FrameBorder=Mix(paper,ink,0.22);
            Highlight=Mix(paper,sel,0.18);
            SelectionBar=Color.FromArgb(0,0,0,0);
            SelectionTop=Mix(sel,paper,0.06);
            SelectionBottom=sel;
            if(Minimal){
                SearchFill=paper;
                SearchBorder=sel;
                SearchInk=ink;
                SearchBorderWidth=2;SearchRadius=0;SearchUnderline=true;
                SelectionTop=paper;SelectionBottom=paper;
                SelectionBar=sel;
                HoverFill=Mix(paper,ink,0.04);
                HoverInk=ink;
                SelectedFilled=false;UppercaseCategory=true;
                ListCardRadius=2;RowRadius=0;FrameRadius=0;
                FrameFill=Mix(paper,ink,0.025);
                HasShadow=false;ShadowDepth=0;ShadowAlpha=0;ShadowColor=Color.Black;
            }else if(SoftStyle){
                // Soft custom/accent shape: list 16 px, preview 4 px, capsule
                // rows and the radius-14 near-capsule bottom search field.
                SearchFill=Mix(paper,sel,0.10);
                SearchBorder=Mix(paper,sel,0.30);
                SearchInk=ink;
                SearchBorderWidth=1.5f;SearchRadius=14;SearchUnderline=false;
                SelectedFilled=true;UppercaseCategory=false;
                ListCardRadius=16;RowRadius=15;FrameRadius=4;
                FrameFill=Mix(paper,sel,0.09);
                FrameBorder=Mix(paper,sel,0.26);
                HoverFill=Mix(paper,sel,0.08);
                HasShadow=true;ShadowDepth=20;ShadowAlpha=42;ShadowColor=ink;
            }else{
                // Grasshopper stays native: flat full-width white bottom search strip.
                SearchFill=Color.White;
                SearchBorder=Color.FromArgb(0,0,0,0);
                SearchInk=ink;
                SearchBorderWidth=0f;SearchRadius=0;SearchUnderline=false;
                SelectedFilled=true;UppercaseCategory=false;
                ListCardRadius=2;RowRadius=0;FrameRadius=3;
                FrameFill=Mix(paper,sel,0.04);
                FrameBorder=Mix(paper,ink,0.22);
                HoverFill=Mix(paper,sel,0.10);
                HasShadow=true;ShadowDepth=14;ShadowAlpha=46;ShadowColor=ink;
            }
        }

        /// <summary>"Follow GH2" defaults: native grey/blue card with a thin blue bottom search outline.</summary>
        void ApplyNativeDefault()
        {
            ApplyCustom(Color.FromArgb(222,226,230),Color.FromArgb(33,37,41),Color.FromArgb(150,200,255));
            Color blue=Color.FromArgb(28,126,214);
            if(Minimal){
                SearchFill=Paper;
                SearchBorder=blue;
            }else if(SoftStyle){
                SearchFill=Mix(Paper,Color.White,0.55);
                SearchBorder=blue;
                SearchBorderWidth=0.5f;
            }else{
                // Grasshopper native card: flat full-width white bottom strip (no outline/fillet).
                SearchFill=Color.White;
                SearchBorder=Color.FromArgb(0,0,0,0);
                SearchBorderWidth=0f;
                SearchRadius=0;
            }
        }

        /// <summary>Blends two opaque colors through the shared UiStyle math.</summary>
        internal static Color Mix(Color from,Color to,double amount)
        {
            int argb=UiStyle.Blend(from.ToArgb(),to.ToArgb(),amount);
            return Color.FromArgb(255,(argb>>16)&255,(argb>>8)&255,argb&255);
        }

        /// <summary>Returns an opaque color from an ARGB integer without throwing on alpha.</summary>
        static Color SafeColor(int argb)=>Color.FromArgb(255,(argb>>16)&255,(argb>>8)&255,argb&255);

        /// <summary>Returns readable near-white or near-black ink for a filled selection color.</summary>
        static Color ContrastInk(Color background)
        {
            double lum=0.2126*background.R+0.7152*background.G+0.0722*background.B;
            return lum<140?Color.White:Color.FromArgb(17,20,24);
        }
    }
}
