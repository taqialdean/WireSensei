// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Search popup for Grasshopper 2. A borderless card is painted with Eto
    /// graphics and one native TextBox handles typing. Three selectable visual
    /// designs (Grasshopper, Minimal, Soft), three preview layouts and seven
    /// accents restyle the surface, search field, rows and preview card while
    /// component icons and previews remain the native Grasshopper/plugin
    /// bitmaps. GH2 keeps its own settings and learning profile.
    /// </summary>
    internal sealed class Palette : Form
    {
        // Logical-pixel geometry. Widths live in UiStyle so tests and docs follow
        // the narrowed list card (254 Grasshopper, 280 Minimal/Soft) and preview
        // panes (224 preview & description, 176 preview only, 224 sidebar).
        // Grasshopper uses 12 slim native-style rows, Soft 8 rows and Minimal
        // 9 rows (tighter 31 px rows). Every design keeps its search field at
        // the bottom of the list card and has no separate status line below
        // the rows (per the 0.2.20 edited SVGs).
        const int ListLeft=6, HeaderY=21, Margin=12, PreviewTop=8;
        /// <summary>Short dwell for the Grasshopper-style floating preview card.</summary>
        const double NativePreviewDelay=.08;
        /// <summary>Short dwell for the compact and wide sidebar previews.</summary>
        const double SidebarPreviewDelay=.10;
        /// <summary>Raster scale for previews; smaller bitmaps render faster and fit the compact cards.</summary>
        const float PreviewScale=1f;
        /// <summary>Padding requested from the native preview renderer.</summary>
        const int PreviewPadding=4;
        /// <summary>WPF text-view inset inside the borderless search box (padding and border are forced to zero).</summary>
        const float QueryTextInset=2f;
        /// <summary>Radius of the small favorite star drawn after a favorited row name.</summary>
        const float FavoriteStarRadius=4.5f;
        /// <summary>Gap between a row name and its favorite star.</summary>
        const float FavoriteStarGap=4.5f;
        /// <summary>Horizontal room reserved for the favorite star and gap when fitting a row name.</summary>
        const float FavoriteStarReserve=FavoriteStarGap+FavoriteStarRadius*2f+1f;
        /// <summary>Visible-row count the shared matcher should reach before the slower native host search is consulted.</summary>
        const int NativeEnrichBelow=12;
        /// <summary>Per-popup cache of native host-search hits keyed by typed text; cleared when it grows past 32 entries.</summary>
        readonly Dictionary<string,List<Entry>> nativeCache=new Dictionary<string,List<Entry>>(StringComparer.Ordinal);

        /// <summary>Resolved design, accent, layout and colors for this popup.</summary>
        readonly PaletteTheme theme;
        /// <summary>Chosen popup layout (Grasshopper floating, compact or sidebar).</summary>
        readonly int layoutMode;
        /// <summary>True for the Grasshopper design when a preview is docked or floating (shorter card).</summary>
        /// <summary>Resolved list/search/preview geometry for the chosen design and layout.</summary>
        readonly int listWidth=UiStyle.ListWidth, cardHeight, listTop, rowHeight, visibleRows, listHeight, rowInset;
        readonly int searchLeft, searchTop, searchHeight, searchWidth, queryLeft, queryTop, queryWidth, queryHeight;
        /// <summary>Small bitmaps rendered on demand for the rows currently painted.</summary>
        readonly Dictionary<Guid,Bitmap> icons=new Dictionary<Guid,Bitmap>();
        /// <summary>Bounded shared LRU cache of native preview bitmaps across popups.</summary>
        readonly PreviewCache previews=PreviewCache.Shared;
        /// <summary>Dwell timer: starts one preview render after pointer/keyboard settles.</summary>
        readonly UITimer previewTimer=new UITimer();
        /// <summary>Row currently shown in the floating preview card or sidebar.</summary>
        Entry previewEntry;
        /// <summary>Bitmap currently shown from previews; null means pending or metadata fallback.</summary>
        Bitmap previewImage;
        /// <summary>True while a delayed preview draw for previewEntry is pending.</summary>
        bool previewPending;
        /// <summary>Increments whenever the preview target changes; stale draws must not replace the pane.</summary>
        int previewSerial;
        readonly SolidBrush inkBrush;
        readonly SolidBrush mutedBrush;
        readonly SolidBrush hoverInkBrush;
        readonly Font titleFont=SystemFonts.Bold(11);
        readonly Font nameFont=SystemFonts.Default(10);
        readonly Font nameBoldFont=SystemFonts.Bold(10);
        readonly Font previewTitleFont=SystemFonts.Bold(11);
        readonly Font smallFont=SystemFonts.Default(9);
        readonly int iconSize;
        /// <summary>Resolved opening fade duration in ms (0 = instant) from Popup motion preferences.</summary>
        readonly int fadeDuration;
        readonly IParameter origin;
        readonly RankingJob job;
        readonly Context context;
        readonly Action<Entry> commit;
        readonly bool reverse;
        /// <summary>Whether preview UI is enabled for this popup.</summary>
        readonly bool showPreview;
        /// <summary>Whether the Favorites/Groups rail is shown and whether it is a detached Floating card.</summary>
        readonly bool showRail, railFloating;
        /// <summary>Rail strip width, square symbol button size and vertical padding/gap (left of the list in all states).</summary>
        readonly int railWidth, railTabSize, railPadTop=8, railTabGap=4;
        /// <summary>Left edge of the catalog list and of the rail block inside the popup window.</summary>
        readonly int listX, railX;
        /// <summary>Width occupied by the left rail (when visible) plus the unchanged list card.</summary>
        readonly int listBlockWidth;
        /// <summary>Rail view when no token is typed: 0 All, 1 Favorites, 2 Groups.</summary>
        int railMode;
        /// <summary>Hovered rail symbol (0 Favorites, 1 Groups) or -1.</summary>
        int hoverRail=-1;
        /// <summary>Current popup width; the Grasshopper layout expands/collapses with hover.</summary>
        int windowWidth;
        /// <summary>Window-space left edge of the native search TextBox, including the left rail/list offset (diagnostics).</summary>
        internal int QueryLeftInWindow=>listX+queryLeft;
        /// <summary>Left edge of the painted placeholder, matching the native text-view inset (diagnostics).</summary>
        internal float PlaceholderLeft=>listX+queryLeft+QueryTextInset;
        /// <summary>Vertical centre shared by the painted placeholder and the native search text (diagnostics).</summary>
        internal float PlaceholderCenterY=>queryTop+queryHeight/2f;
        Entry[] tips;
        List<Entry> catalog;
        /// <summary>Rows currently shown; read by the diagnostic driver.</summary>
        Entry[] rows=Array.Empty<Entry>();
        /// <summary>Native text field placed inside the painted search field.</summary>
        readonly TextBox query=new TextBox();
        readonly Drawable backdrop=new Drawable();
        readonly PixelLayout layout=new PixelLayout();
        readonly UITimer timer=new UITimer{Interval=.015};
        readonly Stopwatch clock=new Stopwatch();
        string pending;
        int selected=0, scroll=0, hover=-1;
        string status="Loading components\u2026 You can start typing.";
        bool closed;

        /// <summary>
        /// Builds the popup for one socket origin, or for the canvas shortcut
        /// when <paramref name="origin"/> is null. In shortcut mode the catalog
        /// starts from the general starter list and placing never adds a wire.
        /// The catalog job may still be running; rows refresh when it finishes,
        /// and early typed text is kept.
        /// </summary>
        internal Palette(RankingJob job,IParameter origin,bool reverse,Action<Entry> commit)
        {
            this.origin=origin;
            this.job=job;
            this.commit=commit;
            this.reverse=reverse;
            var prefs=Gh2Preferences.Current;
            fadeDuration=Gh2Preferences.ResolveMotionMs(prefs.PopupMotionMs);
            // Preview visibility is governed solely by the Preview layout: the
            // No sidebar choice hides the preview card; every other layout shows it.
            showPreview=prefs.Layout!=UiStyle.LayoutNoSidebar;
            theme=new PaletteTheme(prefs);
            layoutMode=theme.Layout;
            showRail=prefs.ShowRail;
            railFloating=prefs.RailFloating;
            // Left rail dimensions match the GH1 popup and the Options live preview.
            railWidth=theme.Grasshopper?32:theme.SoftStyle?42:34;
            railTabSize=theme.Grasshopper?24:theme.SoftStyle?30:28;

            // Geometry: all designs place the search field at the bottom of the
            // list card. Grasshopper keeps its compact grey panel with 12 slim
            // rows; Soft keeps 8 rows starting lower at y=60 to use the space
            // freed by the removed status line; Minimal fits 9 slightly tighter
            // 31 px rows from y=43. No design draws a status line now, so the
            // row block runs directly towards the bottom search field.
            cardHeight=theme.Grasshopper?UiStyle.GhListHeight:UiStyle.CardHeight;
            listWidth=theme.Grasshopper?254:UiStyle.ListWidth;
            visibleRows=theme.Grasshopper?12:theme.Minimal?9:UiStyle.VisibleRows;
            rowHeight=theme.Grasshopper?UiStyle.GhRowHeight:theme.Minimal?31:UiStyle.RowHeight;
            listTop=theme.Grasshopper?0:theme.Minimal?43:60;
            listHeight=visibleRows*rowHeight;
            // Rail on the LEFT in every state: Docked shares the list card
            // silhouette; Detached is separated by the standard 8 px card gap
            // and top-aligned with the list; No rail leaves the original width.
            railX=0;
            listX=showRail?(railFloating?railWidth+UiStyle.SidebarGap:railWidth):0;
            listBlockWidth=showRail?listX+listWidth:listWidth;
            rowInset=theme.Minimal?10:8;
            iconSize=theme.Minimal?20:22;
            // Bottom search: the Grasshopper design mirrors the native GH2
            // panel with a full-width flat white strip (no inset, fillet or
            // outline); Minimal/Soft keep their 12 px inset field/underline.
            if(theme.Grasshopper){
                searchLeft=0;
                searchWidth=listWidth;
                searchHeight=26;
                searchTop=cardHeight-searchHeight;
                queryLeft=24;
                queryTop=searchTop+3;
                queryWidth=searchWidth-queryLeft-8;
            }else{
                searchLeft=12;
                searchWidth=listWidth-2*searchLeft;
                searchHeight=34;
                searchTop=cardHeight-searchHeight-12;
                queryLeft=40;
                queryTop=searchTop+(searchHeight-20)/2;
                queryWidth=searchWidth-50;
            }
            queryHeight=20;

            previewTimer.Interval=layoutMode==UiStyle.LayoutDetailed?NativePreviewDelay:SidebarPreviewDelay;
            windowWidth=DesiredWidth();
            inkBrush=new SolidBrush(theme.Ink);
            mutedBrush=new SolidBrush(theme.Muted);
            hoverInkBrush=new SolidBrush(theme.HoverInk);
            context=origin==null?null:Context.For(Placement.TypeName(origin));

            // Fixed borderless card. The form owns the backdrop and the text
            // field only; everything else is drawn in the backdrop Paint event.
            // On WPF the window itself is made per-pixel transparent so only
            // the rounded cards float over the canvas - no opaque rectangular
            // backdrop appears behind their corners or in the gap between cards.
            Title="WireSensei \u00b7 GH2";
            if(Branding.AppIcon!=null)Icon=Branding.AppIcon;
            WindowStyle=WindowStyle.None;
            ShowInTaskbar=false;
            Resizable=false;
            bool transparent=EnableTransparency();
            ClientSize=new Size(windowWidth,cardHeight);
            BackgroundColor=transparent?Color.FromArgb(0,0,0,0):theme.Paper;

            query.ShowBorder=false;
            // The search field fill is already painted by DrawSearchField on
            // the backdrop. Keeping the native TextBox transparent lets the
            // painted placeholder show through behind typed text/caret.
            query.BackgroundColor=Color.FromArgb(0,0,0,0);
            query.TextColor=theme.SearchInk;
            query.Font=SystemFonts.Default(10.5f);
            // The placeholder is painted by DrawSearchField instead of the
            // native Eto/WPF watermark: Eto's watermark template uses its own
            // insets and sat off-position relative to the field and magnifier.
            // ConfigureQueryTextBox zeroes padding/border and centres the native
            // text vertically so typed text, caret and placeholder share a line.
            query.PlaceholderText="";
            ConfigureQueryTextBox();
            query.Size=new Size(queryWidth,queryHeight);

            backdrop.Size=new Size(windowWidth,cardHeight);
            backdrop.BackgroundColor=transparent?Color.FromArgb(0,0,0,0):theme.Paper;
            backdrop.Paint+=Paint;
            backdrop.MouseDown+=ListDown;
            backdrop.MouseMove+=ListMove;
            backdrop.MouseLeave+=ListLeave;
            backdrop.MouseWheel+=ListWheel;
            layout.Add(backdrop,0,0);
            // The native text field sits inside the list card's search field:
            // include listX so the rail on the left never shifts the typed text,
            // caret or placeholder over the magnifier (the 0.2.24 placement bug).
            layout.Add(query,new Point(listX+queryLeft,queryTop));
            Content=layout;

            query.TextChanged+=(s,e)=>{Opacity=1;pending=null;RefreshRows();};
            query.KeyDown+=(s,e)=>HandleKey(e);
            // Opening a separate window briefly takes activation from GH. Close
            // only when focus really left the palette and not for our own field.
            LostFocus+=(s,e)=>Application.Instance.AsyncInvoke(()=>{if(!closed && !query.HasFocus)Close();});
            Closed+=(s,e)=>{
                closed=true;timer.Stop();timer.Dispose();
                previewTimer.Stop();previewTimer.Dispose();
                previewImage=null;previewEntry=null;
                foreach(var icon in icons.Values)icon?.Dispose();
                icons.Clear();
                inkBrush.Dispose();mutedBrush.Dispose();hoverInkBrush.Dispose();
                // SystemFonts returns shared cached font objects; never dispose them here.
            };
            previewTimer.Elapsed+=(s,e)=>{
                // The dwell timer fires once after the highlighted/selected row
                // has settled; rendering stays on the UI thread and is cached.
                previewTimer.Stop();
                if(closed || previewEntry==null)return;
                RenderPreview(previewEntry,previewSerial);
            };
            timer.Elapsed+=(s,e)=>{
                // Opening fade: keep stepping opacity until the card is opaque.
                if(Opacity<1)Opacity=fadeDuration<=0?1.0:PopupMotion.OpeningAlpha(255,clock.Elapsed.TotalMilliseconds/fadeDuration)/255.0;
                // The catalog worker can finish after the popup opens. Refresh
                // rows then, and honour an Enter pressed while still loading.
                if(catalog==null && job.Done){
                    RefreshRows();
                    if(pending!=null && pending==query.Text){pending=null;Accept();if(closed)return;}
                }
                if(Opacity>=1 && job.Done)timer.Stop();
            };
        }


        /// <summary>
        /// Aligns the native Eto/WPF TextBox with the painted search field using
        /// reflection only (so the plugin keeps no direct WPF reference): zero
        /// padding/border, left content alignment and vertical centring keep
        /// typed text and the caret on the same centre line as the painted
        /// placeholder across all three designs. Non-WPF hosts ignore this.
        /// </summary>
        void ConfigureQueryTextBox()
        {
            try{
                var native=query.ControlObject;
                if(native==null)return;
                var type=native.GetType();
                var padding=type.GetProperty("Padding");
                if(padding!=null && padding.CanWrite){
                    var t=padding.PropertyType;
                    padding.SetValue(native,Activator.CreateInstance(t,new object[]{0.0,0.0,0.0,0.0}),null);
                }
                var border=type.GetProperty("BorderThickness");
                if(border!=null && border.CanWrite){
                    var t=border.PropertyType;
                    border.SetValue(native,Activator.CreateInstance(t,new object[]{0.0,0.0,0.0,0.0}),null);
                }
                var vertical=type.GetProperty("VerticalContentAlignment");
                if(vertical!=null && vertical.CanWrite)vertical.SetValue(native,Enum.Parse(vertical.PropertyType,"Center"),null);
                var horizontal=type.GetProperty("HorizontalContentAlignment");
                if(horizontal!=null && horizontal.CanWrite)horizontal.SetValue(native,Enum.Parse(horizontal.PropertyType,"Left"),null);
            }catch(Exception ex){Debug.WriteLine(ex);}
        }

        /// <summary>
        /// Makes the borderless WPF host window per-pixel transparent so only
        /// the painted rounded cards are visible over the canvas. Must run
        /// before the window is shown. Returns false on non-WPF hosts, where
        /// the form keeps the opaque paper background as a fallback.
        /// </summary>
        bool EnableTransparency()
        {
            try{
                var native=ControlObject;
                if(native==null)return false;
                PropertyInfo allows=null;
                for(var type=native.GetType();type!=null && allows==null;type=type.BaseType)
                    allows=type.GetProperty("AllowsTransparency",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(allows==null || !allows.CanWrite)return false;
                allows.SetValue(native,true,null);
                return true;
            }catch(Exception ex){Debug.WriteLine(ex);return false;}
        }

        /// <summary>
        /// Requests one native icon bitmap for a visible row. The bitmap is the
        /// component's original Grasshopper/plugin icon, only sized for the row;
        /// Eto calls this lazily while painting, never for the whole catalog.
        /// </summary>
        Image IconFor(Entry entry)
        {
            if(closed)return null;
            if(icons.TryGetValue(entry.Id,out var icon))return icon;
            try{
                icon=ObjectProxies.FindById(entry.Id)?.Icon?.DrawToBitmap(new Size(iconSize,iconSize),2,theme.Paper);
            }catch(Exception ex){Debug.WriteLine(ex);}
            icons[entry.Id]=icon;
            return icon;
        }

        /// <summary>
        /// Positions the card next to the screen drop point, loads rows for the
        /// current text, fades in and focuses the search field.
        /// </summary>
        internal void Open(Window owner,PointF p)
        {
            Owner=owner;
            var area=Screen.FromPoint(p).WorkingArea;
            Location=new Point(
                (int)Math.Max(area.Left,Math.Min(area.Right-windowWidth,p.X-24)),
                (int)Math.Max(area.Top,Math.Min(area.Bottom-cardHeight,p.Y-30)));
            RefreshRows();
            Opacity=fadeDuration<=0?1.0:PopupMotion.OpeningAlpha(255,0)/255.0;
            clock.Start();
            Show();
            if(closed)return;
            query.Focus();
            // GH can restore canvas focus right after the window appears; take
            // it back once on the next dispatcher turn so typing is not lost.
            Application.Instance.AsyncInvoke(()=>{if(!closed && Visible && !query.HasFocus)query.Focus();});
            timer.Start();
        }

        /// <summary>
        /// Returns cached GH2 native-search hits for the typed text, or asks
        /// HostSearch on a miss. Called only when the shared matcher found
        /// fewer rows than fill the visible list, so ordinary typing keeps its
        /// sub-millisecond path and repeated/backspaced queries reuse the cache.
        /// </summary>
        List<Entry> NativeHits(string text,List<Entry> ordered)
        {
            List<Entry> cached;
            if(nativeCache.TryGetValue(text,out cached))return cached;
            if(nativeCache.Count>=32)nativeCache.Clear();
            List<Entry> hits;
            try{hits=HostSearch.Find(text,ordered);}
            catch(Exception ex){hits=new List<Entry>();Debug.WriteLine(ex);}
            nativeCache[text]=hits;
            return hits;
        }

        /// <summary>
        /// Recomputes the visible rows from the current query. While the job is
        /// still running it only updates the status text.
        /// </summary>
        void RefreshRows()
        {
            if(!job.Done){
                status="Loading components\u2026 You can start typing.";
                rows=Array.Empty<Entry>();selected=-1;scroll=0;hover=-1;
                QueuePreview();
                return;
            }
            if(job.Error!=null){
                status="Catalog unavailable";
                rows=Array.Empty<Entry>();selected=-1;scroll=0;hover=-1;
                QueuePreview();
                return;
            }
            if(catalog==null){
                // A shortcut search has no socket context: start from the
                // general starter list and show no socket-specific tips.
                catalog=origin==null?job.Result.Start:job.Result.Get(context,reverse);
                tips=origin==null?null:NativeRules.Tips(job.Result,origin,context,reverse);
            }
            var ordered=SocketSuggestions.Ordered(catalog,tips).ToList();
            var prefs=Gh2Preferences.Current;
            // Quick-create syntax is parsed from the untrimmed text so Panel
            // recipes keep trailing spaces (//hello  ); token/rank search uses trim.
            string input=query.Text??"";
            string raw=input.Trim();
            var recipe=raw.Length==0?null:QuickCreate.Parse(input);
            int tokenMode=TokenMode(raw);
            if(raw.Length==0)tokenMode=railMode;
            else if(tokenMode==0)railMode=0;
            else railMode=tokenMode;
            IEnumerable<Entry> matches;
            if(tokenMode==2){
                // Groups view: explicit @gr list, @alias group + members, or
                // plain text filtering while the rail's Groups tab is active.
                var list=new List<Entry>();
                string term;
                Gh2Group aliasGroup=null;
                string first=QueryGrammar.FirstToken(raw);
                if(QueryGrammar.IsToken(raw,"@gr"))term=QueryGrammar.AfterToken(raw);
                else if(raw.Length>0 && raw[0]=='@'){
                    // Whole-token alias lookup: @group1 is a group alias, not @gr + "oup1".
                    aliasGroup=Gh2Groups.FindAlias(prefs,first.Substring(1));
                    term=aliasGroup!=null?QueryGrammar.AfterToken(raw):"";
                }else term=raw;
                if(aliasGroup!=null){
                    list.Add(Gh2Groups.Row(aliasGroup));
                    var allowed=new HashSet<Guid>(aliasGroup.Members??Array.Empty<Guid>());
                    var memberSource=ordered.Where(e=>allowed.Contains(e.Id));
                    list.AddRange(Search.Find(memberSource,term));
                }else{
                    list.AddRange(Gh2Groups.GroupRows(prefs,term));
                }
                matches=list;
            }else if(tokenMode==1){
                string term=QueryGrammar.AfterToken(raw);
                var favorites=Gh2Groups.FavoriteEntries(prefs,ordered);
                matches=Search.Find(favorites,term,alias=>NativeRules.FilterContext(favorites,alias,reverse,false));
            }else{
                // Shared grammar handles a leading @context token; GH2 supplies
                // verified chapter/section/ID membership through NativeRules.
                // A leading colon (@:cr, @:nu, …) asks for the shared GH1
                // curated directional list instead of the chapter filter.
                bool curatedList=raw.StartsWith("@:",StringComparison.Ordinal);
                var localMatches=Search.Find(ordered,raw,alias=>NativeRules.FilterContext(ordered,alias,reverse,curatedList)).ToList();
                // Plain typed text also consults GH2's own content-aware proxy
                // search (name, description, initials, rank) when the shared
                // matcher found fewer rows than fill the visible list; native
                // hits are appended in native order. Common queries never pay
                // the host-search cost; sparse/unknown queries get relevant
                // results instead of an empty or thin list. Context filters
                // (@...), quick-create recipes and pure symbol queries keep
                // their exact WireSensei grammar and are not mixed with it.
                if(recipe==null && raw.Length>0 && raw[0]!='@' && raw.Any(char.IsLetterOrDigit) && localMatches.Count<NativeEnrichBelow)
                    localMatches=Search.AppendNative(localMatches,NativeHits(raw,ordered));
                matches=localMatches;
                // A GH1 alias may also name a native parameter (e.g. Polyline).
                // Prefer a verified socket match, keeping both choices available.
                if(raw.Length>0 && tips!=null){
                    var exact=tips.FirstOrDefault(x=>string.Equals(x.Nick,raw,StringComparison.OrdinalIgnoreCase));
                    if(exact!=null)matches=new[]{exact}.Concat(matches.Where(x=>x!=exact));
                }
            }
            if(recipe!=null){
                // GH2 names the two panel-like quick objects after its native
                // components: quote prefix -> Text Input, // prefix -> Value.
                string quickName=recipe.Kind=="Panel"?(recipe.PanelStyle=="Text"?"Text Input":"Value"):recipe.Kind;
                var quick=new Entry{Name=quickName,Nick="",Category=recipe.Code.Length==0?"Create":recipe.Code,Recipe=recipe};
                matches=new[]{quick}.Concat(matches.Where(x=>x!=null && x.Recipe==null)).ToList();
            }
            rows=matches.Take(100).ToArray();
            selected=rows.Length>0?0:-1;
            scroll=0;hover=-1;hoverRail=-1;
            status=rows.Length==0?"No matches  \u00b7  Esc to cancel"
                :rows.Length+(rows.Length==1?" result":" results")+"  \u00b7  Enter or click to place";
            QueuePreview();
        }

        /// <summary>Total width of the list block: left rail (when visible) plus the unchanged list card.</summary>
        int ListBlockWidth=>listBlockWidth;
        /// <summary>Left edge of the preview pane/card for the current layout (after the rail + list block).</summary>
        int PreviewLeft=>listBlockWidth+UiStyle.SidebarGap;
        int PreviewWidth=>layoutMode==UiStyle.LayoutPreviewOnly?UiStyle.CompactSidebarWidth:UiStyle.SidebarWidth;
        RectangleF PreviewPaneRect()=>new RectangleF(PreviewLeft,0,PreviewWidth,
            layoutMode==UiStyle.LayoutPreviewOnly?UiStyle.CompactPreviewHeight:UiStyle.PreviewCardHeight);
        int DesiredWidth()=>showPreview?PreviewLeft+PreviewWidth:listBlockWidth;

        /// <summary>
        /// Bounds of the left Favorites/Groups rail: a compact detached card
        /// aligned to the top-left of the list (Detached / legacy RailFloating),
        /// or the full-height docked strip on the left of the shared list card
        /// (Docked / legacy RailSticking).
        /// </summary>
        RectangleF RailCardRect()
        {
            if(!showRail)return RectangleF.Empty;
            if(railFloating){
                // Top-aligned with the list card, matching Docked's top-left rail tabs.
                float h=railPadTop*2+railTabSize*2+railTabGap;
                return new RectangleF(railX,0,railWidth,h);
            }
            return new RectangleF(railX,0,railWidth,cardHeight);
        }

        /// <summary>Bounds of one square symbol button inside the left rail (Favorites = 0, Groups = 1).</summary>
        RectangleF RailTabRect(int i)
        {
            var card=RailCardRect();
            return new RectangleF(card.X+(railWidth-railTabSize)/2f,
                card.Y+railPadTop+i*(railTabSize+railTabGap),railTabSize,railTabSize);
        }

        /// <summary>Full-width hit band for one rail symbol so the slim strip stays easy to click.</summary>
        RectangleF RailHitRect(int i)
        {
            var tab=RailTabRect(i);
            return new RectangleF(railX,tab.Y-2,railWidth,tab.Height+4);
        }

        /// <summary>Rail symbol under a backdrop point (0 Favorites, 1 Groups), or -1.</summary>
        int RailAt(PointF p)
        {
            if(!showRail)return -1;
            for(int i=0;i<2;i++)if(RailHitRect(i).Contains(p))return i;
            return -1;
        }

        /// <summary>Mode implied by the current query token: 1 favorites, 2 groups/alias, 0 otherwise.</summary>
        int TokenMode(string raw)
        {
            raw=(raw??"").Trim();
            if(raw.Length==0)return 0;
            // Whole-token checks; a saved group alias such as "fv" or "group1"
            // is matched exactly and never shadowed by @fv/@gr prefix scans.
            string token=QueryGrammar.FirstToken(raw);
            var prefs=Gh2Preferences.Current;
            if(string.Equals(token,"@gr",StringComparison.OrdinalIgnoreCase))return 2;
            if(string.Equals(token,"@:fv",StringComparison.OrdinalIgnoreCase))return 1;
            if(token.Length>1 && token[0]=='@' && Gh2Groups.FindAlias(prefs,token.Substring(1))!=null)return 2;
            if(string.Equals(token,"@fv",StringComparison.OrdinalIgnoreCase))return 1;
            return 0;
        }

        /// <summary>Active rail tab index: from an explicit token, otherwise the current empty-query rail mode.</summary>
        int ActiveRail()
        {
            int token=TokenMode(query.Text);
            if(token>0)return token-1;
            return string.IsNullOrWhiteSpace(query.Text) && railMode>0?railMode-1:-1;
        }

        /// <summary>Toggles Favorites/Groups view; clicking the active tab returns to normal results.</summary>
        void ClickRail(int item)
        {
            int want=item+1;
            int active=ActiveRail()+1;
            railMode=active==want?0:want;
            if(!string.IsNullOrEmpty(query.Text))query.Text="";
            else RefreshRows();
            query.Focus();
        }

        void QueuePreview()
        {
            if(closed)return;
            previewTimer.Stop();
            if(!showPreview){
                previewEntry=null;
                previewImage=null;
                previewPending=false;
                
                backdrop.Invalidate();
                return;
            }
            previewSerial++;
            int index=hover>=0 && hover<rows.Length?hover:
                selected;
            var target=index>=0 && index<rows.Length?rows[index]:null;
            previewEntry=target;
            
            if(target==null){
                previewImage=null;
                previewPending=false;
                backdrop.Invalidate();
                return;
            }
            Bitmap cached;
            if(previews.TryGet(target.Id,out cached)){
                previewImage=cached;
                previewPending=false;
                backdrop.Invalidate();
                return;
            }
            previewImage=null;
            previewPending=true;
            backdrop.Invalidate();
            previewTimer.Start();
        }

        /// <summary>
        /// Renders one native GH2 preview on the UI thread and stores it in the
        /// shared bounded cache (including a null failure for metadata fallback).
        /// The native preview bitmap itself is unchanged; only the raster scale
        /// keeps the first render quick and fits the compact preview cards.
        /// Stale/warm-up requests fill the cache but never replace the pane.
        /// </summary>
        void RenderPreview(Entry entry,int ticket)
        {
            if(closed || !showPreview || entry==null)return;
            Bitmap rendered=null;
            try{
                var proxy=ObjectProxies.FindById(entry.Id);
                if(proxy!=null)rendered=proxy.Draw(PreviewScale,PreviewPadding,null);
            }catch(Exception ex){Debug.WriteLine(ex);}
            if(closed){
                rendered?.Dispose();
                return;
            }
            previews.Store(entry.Id,rendered);
            if(ticket!=previewSerial || !ReferenceEquals(entry,previewEntry))return;
            previewPending=false;
            previewImage=rendered;
            backdrop.Invalidate();
        }

        /// <summary>Draws a card surface with the given radius, soft shadow and light 1 px border (no dark outline).</summary>
        void DrawCard(Graphics g,RectangleF rect,bool floating,float radius)
        {
            if(theme.HasShadow)
                UiDraw.Shadow(g,rect,radius,theme.ShadowDepth*(floating?1.05f:1f),theme.ShadowAlpha,theme.ShadowColor);
            using(var path=UiDraw.RoundRect(rect,radius)){
                using(var fill=new SolidBrush(theme.Paper))g.FillPath(fill,path);
                using(var pen=new Pen(theme.Edge,1f))g.DrawPath(pen,path);
            }
        }

        /// <summary>
        /// Draws the complete popup: themed card(s), search field, rows and
        /// status. The Grasshopper layout draws one narrow card and adds a
        /// floating preview card only while a row is hovered; sidebar layouts
        /// draw one wider card with a fixed preview pane.
        /// </summary>
        void Paint(object sender,PaintEventArgs e)
        {
            if(closed)return;
            var g=e.Graphics;
            g.AntiAlias=true;
            // Soft's list card uses the larger 16 px fillet while its preview
            // card keeps the smaller 4 px radius; other designs share one radius.
            bool detachedRail=showRail && railFloating;
            bool dockedRail=showRail && !railFloating;
            if(dockedRail){
                // Sticking: the rail is a docked strip sharing one continuous
                // card silhouette with the list card (width = rail + unchanged list).
                DrawCard(g,new RectangleF(0,0,listBlockWidth,cardHeight),false,theme.ListCardRadius);
            }else{
                if(detachedRail)DrawCard(g,RailCardRect(),true,theme.ListCardRadius);
                DrawCard(g,new RectangleF(listX,0,listWidth,cardHeight),false,theme.ListCardRadius);
            }
            if(showPreview){
                var pane=PreviewPaneRect();
                DrawCard(g,pane,false,theme.CardRadius);
                PaintPreview(g,pane,false);
            }

            if(!theme.Grasshopper){
                // Minimal and Soft keep the WireSensei title and scope header at
                // the top of the list (right of the sticking rail when docked);
                // the search field moved to the bottom of the card and is painted
                // by DrawSearchField below, so rows start right under the header.
                UiDraw.DrawText(g,titleFont,theme.TitleInk,"WireSensei",listX+Margin,HeaderY);
                float titleWidth=titleFont.MeasureString("WireSensei").Width;
                string scope=origin==null?"All components":(reverse?"Into ":"From ")+Placement.TypeName(origin);
                float scopeLeft=listX+Margin+titleWidth+10;
                float scopeMax=Math.Max(10,listX+listWidth-Margin-scopeLeft);
                var fittedScope=UiDraw.Fit(g,smallFont,scope,scopeMax);
                float scopeWidth=smallFont.MeasureString(fittedScope).Width;
                UiDraw.DrawText(g,smallFont,theme.SubInk,fittedScope,listX+listWidth-Margin-scopeWidth,HeaderY);
            }

            // Rows are clipped to the list card (shifted right of the left rail)
            // so scrolling never spills into the rail, search field or preview.
            g.SetClip(new RectangleF(listX,listTop,listWidth,listHeight));
            if(rows.Length==0){
                string message=!job.Done?"Loading components\u2026":job.Error!=null?"Catalog unavailable":"No matching components";
                float tw=nameFont.MeasureString(message).Width;
                UiDraw.DrawText(g,nameFont,theme.Muted,message,listX+Math.Max(6,(listWidth-tw)/2f),listTop+listHeight/2f);
            }else if(theme.Grasshopper){
                PaintNativeRows(g);
            }else{
                PaintStandardRows(g);
            }
            if(rows.Length>0 && rows.Length>visibleRows){
                float sw=theme.Minimal?2f:theme.SoftStyle?4f:3f;
                float trackX=listX+listWidth-5-sw;
                // Minimal's 2 px scrollbar runs from just below the header down
                // to just above the bottom search field (rows no longer have a
                // status line); Soft's scrollbar sits 4 px below its first row.
                float trackTop=theme.Minimal?listTop+5:theme.SoftStyle?listTop+4:listTop+6;
                float trackHeight=theme.Minimal?searchTop-2-trackTop:listHeight-12;
                using(var track=new SolidBrush(theme.Track))g.FillRectangle(track,trackX,trackTop,sw,trackHeight);
                float thumbHeight=Math.Max(16,trackHeight*visibleRows/rows.Length);
                float thumbY=trackTop+(trackHeight-thumbHeight)*(scroll/(float)Math.Max(1,rows.Length-visibleRows));
                using(var thumb=new SolidBrush(theme.Thumb))g.FillRectangle(thumb,trackX,thumbY,sw,thumbHeight);
            }
            g.ResetClip();

            // Edited 0.2.20: Minimal and Soft no longer paint a status line; the
            // rows use that space and the search field sits directly below them.
            DrawSearchField(g);
            PaintRail(g);
        }

        /// <summary>
        /// Paints the search field shared by every design at the bottom of the
        /// list card. Grasshopper matches native GH2 with a full-width flat
        /// white strip without outline or fillet; Minimal draws a 2 px accent
        /// underline; Soft draws a rounded paper field with a thin outline. The
        /// native TextBox is positioned over this rectangle, so focus, typing,
        /// Enter, Escape and mouse clicks keep the same behaviour in all designs.
        /// </summary>
        void DrawSearchField(Graphics g)
        {
            var field=new RectangleF(listX+searchLeft,searchTop,searchWidth,searchHeight);
            if(theme.Grasshopper){
                // Clip to the list card silhouette so the full-width strip
                // keeps the card's rounded bottom corners while staying
                // edge-to-edge with no visible box/outline of its own.
                using(var clip=UiDraw.RoundRect(new RectangleF(listX,0,listWidth,cardHeight),theme.ListCardRadius)){
                    g.SetClip(clip);
                    using(var fill=new SolidBrush(theme.SearchFill))g.FillRectangle(fill,field);
                }
                g.ResetClip();
            }else if(theme.SearchUnderline){
                using(var pen=new Pen(theme.SearchBorder,theme.SearchBorderWidth))
                    g.DrawLine(pen,field.X,field.Bottom-1,field.Right,field.Bottom-1);
            }else{
                using(var path=UiDraw.RoundRect(field,theme.SearchRadius)){
                    using(var fill=new SolidBrush(theme.SearchFill))g.FillPath(fill,path);
                    using(var pen=new Pen(theme.SearchBorder,theme.SearchBorderWidth))g.DrawPath(pen,path);
                }
            }
            // Grasshopper's compact search sits slightly tighter than the 34 px
            // Minimal/Soft field, so its magnifier is a little smaller.
            DrawMagnifier(g,listX+(theme.Grasshopper?searchLeft+12:searchLeft+13),searchTop+searchHeight/2f,theme.Grasshopper?4.5f:5f);
            // Paint the placeholder ourselves so its inset and baseline match
            // the native TextBox text/caret exactly; the native watermark had
            // a different inset and shifted with the rail bug.
            if(string.IsNullOrEmpty(query.Text)){
                var placeholderFont=query.Font??SystemFonts.Default(10.5f);
                UiDraw.DrawText(g,placeholderFont,theme.Placeholder,"Search components\u2026",PlaceholderLeft,PlaceholderCenterY);
            }
        }

        /// <summary>Draws the small magnifier glyph used by the search field.</summary>
        void DrawMagnifier(Graphics g,float cx,float cy,float radius)
        {
            using(var pen=new Pen(theme.Magnifier,1.7f)){
                g.DrawEllipse(pen,cx-radius,cy-radius-0.5f,radius*1.75f,radius*1.75f);
                g.DrawLine(pen,cx+radius*0.42f,cy+radius*0.48f,cx+radius*1.2f,cy+radius*1.25f);
            }
        }

        /// <summary>
        /// Native-style Grasshopper rows: compact alternating grey strips,
        /// accent-blue selection fill, original component icons and names only
        /// (no category column), matching the native GH2 search list.
        /// </summary>
        void PaintNativeRows(Graphics g)
        {
            const int nativeIcon=20;
            float rowW=listWidth;
            for(int j=0;j<visibleRows;j++){
                int index=scroll+j;
                if(index>=rows.Length)break;
                float y=listTop+j*rowHeight;
                var row=new RectangleF(listX,y,rowW,rowHeight);
                bool isSelected=index==selected, isHover=index==hover;
                if(isSelected){
                    if(theme.SelectedFilled)UiDraw.FillGradientRound(g,row,2f,theme.SelectionTop,theme.SelectionBottom);
                    else using(var bar=new SolidBrush(theme.SelectionBar))g.FillRectangle(bar,row.X,y+4,3,rowHeight-9);
                }else if(isHover){
                    UiDraw.FillRound(g,row,2f,theme.HoverFill);
                }else if((j&1)==1){
                    UiDraw.FillRound(g,row,2f,UiDraw.Mix(theme.Paper,theme.Ink,0.055));
                }
                var entry=rows[index];
                float ix=listX+5, iy=y+(rowHeight-nativeIcon)/2f;
                var icon=IconFor(entry);
                if(icon!=null)g.DrawImage(icon,new RectangleF(ix,iy,nativeIcon,nativeIcon));
                else DrawFallbackIcon(g,ix,iy,nativeIcon);
                float tx=ix+nativeIcon+8, centerY=y+rowHeight/2f;
                var nameTextFont=isSelected?nameBoldFont:nameFont;
                bool favorite=IsFavorite(entry);
                float nameMax=listWidth-(tx-listX)-10-(favorite?FavoriteStarReserve:0f);
                string name=UiDraw.Fit(g,nameTextFont,entry.Name??"",nameMax);
                var brush=isSelected?new SolidBrush(theme.SelectionInk):(isHover?hoverInkBrush:inkBrush);
                try{
                    UiDraw.DrawText(g,nameTextFont,brush,name,tx,centerY);
                }finally{
                    if(isSelected)brush.Dispose();
                }
                if(favorite)
                    DrawStar(g,tx+nameTextFont.MeasureString(name).Width+FavoriteStarGap+FavoriteStarRadius,centerY,FavoriteStarRadius,
                        isSelected?theme.SelectionInk:theme.FavoriteStar);
            }
        }

        /// <summary>Minimal/Soft rows: icon + name + category with hover/selection fills (no hairline rules after 0.2.20).</summary>
        void PaintStandardRows(Graphics g)
        {
            // Minimal has no separator rules now; Soft never had them. Rows use
            // slightly different left padding: Soft is centred at x=7 (row width
            // 266, icon x=12, text x=41, category right edge 265), Minimal keeps
            // x=6 (row width 264, icon x=11, text x=38, right edge 262).
            float rowLeft=listX+(theme.SoftStyle?ListLeft+1:ListLeft);
            float rowWidth=theme.SoftStyle?listWidth-2*(ListLeft+1):(listWidth-ListLeft-rowInset);
            for(int j=0;j<visibleRows;j++){
                int index=scroll+j;
                if(index>=rows.Length)break;
                float y=listTop+j*rowHeight;
                var rowRect=new RectangleF(rowLeft,y+1,rowWidth,rowHeight-2);
                bool isSelected=index==selected, isHover=index==hover;
                if(isSelected){
                    if(theme.SelectedFilled){
                        // Soft's default selection is a solid capsule while
                        // accent-tinted Soft and custom palettes keep the subtle
                        // top-to-bottom gradient; only draw a border when opaque.
                        if(theme.SelectionTop.ToArgb()==theme.SelectionBottom.ToArgb())
                            UiDraw.FillRound(g,rowRect,theme.RowRadius,theme.SelectionTop);
                        else
                            UiDraw.FillGradientRound(g,rowRect,theme.RowRadius,theme.SelectionTop,theme.SelectionBottom);
                        if(theme.SoftStyle && theme.SelectionBorder.A>8)UiDraw.DrawRound(g,rowRect,theme.RowRadius,theme.SelectionBorder,1f);
                    }else{
                        using(var bar=new SolidBrush(theme.SelectionBar))
                            g.FillRectangle(bar,listX,y+(rowHeight-16)/2f,3f,16f);
                    }
                }else if(isHover){
                    if(theme.Minimal){
                        using(var fill=new SolidBrush(theme.HoverFill))g.FillRectangle(fill,listX,y,listWidth,rowHeight);
                    }else{
                        UiDraw.FillRound(g,rowRect,theme.RowRadius,theme.HoverFill);
                    }
                }
                var entry=rows[index];
                float iconX=listX+(theme.SoftStyle?ListLeft+6:ListLeft+5), iconY=y+(rowHeight-iconSize)/2f;
                var icon=IconFor(entry);
                if(icon!=null)g.DrawImage(icon,new RectangleF(iconX,iconY,iconSize,iconSize));
                else DrawFallbackIcon(g,iconX,iconY,iconSize);
                float textLeft=iconX+iconSize+7;
                float right=rowLeft+rowWidth-8;
                string category=entry.Category??"";
                bool upper=theme.UppercaseCategory;
                bool favorite=IsFavorite(entry);
                float categoryWidth=category.Length==0?0:Math.Min(rowWidth*0.36f,CategoryWidth(g,category,upper)+6);
                float nameMax=Math.Max(20,right-textLeft-categoryWidth-6-(favorite?FavoriteStarReserve:0f));
                float centerY=y+rowHeight/2f;
                var nameBrush=isSelected?new SolidBrush(theme.SelectionInk):isHover?hoverInkBrush:inkBrush;
                bool nameBold=isSelected && theme.Minimal;
                var nameTextFont=nameBold?nameBoldFont:nameFont;
                string rowName=UiDraw.Fit(g,nameTextFont,entry.Name??"",nameMax);
                float rowNameWidth=nameTextFont.MeasureString(rowName).Width;
                try{
                    UiDraw.DrawText(g,nameTextFont,nameBrush,rowName,textLeft,centerY);
                }finally{
                    if(isSelected)nameBrush.Dispose();
                }
                if(category.Length>0){
                    var catBrush=isSelected?new SolidBrush(theme.SelectionMuted):mutedBrush;
                    try{
                        string cat=upper?category.ToUpperInvariant():category;
                        if(upper){
                            float spaced=UiDraw.SpacedWidth(g,smallFont,cat,1.1f);
                            while(spaced>categoryWidth && cat.Length>1){
                                cat=cat.Substring(0,cat.Length-1);
                                spaced=UiDraw.SpacedWidth(g,smallFont,cat,1.1f);
                            }
                            UiDraw.DrawSpaced(g,smallFont,catBrush,cat,right-spaced,centerY,1.1f);
                        }else{
                            var catText=UiDraw.Fit(g,smallFont,cat,categoryWidth);
                            float w2=smallFont.MeasureString(catText).Width;
                            UiDraw.DrawText(g,smallFont,catBrush,catText,right-w2,centerY);
                        }
                    }finally{
                        if(isSelected)catBrush.Dispose();
                    }
                }
                // Small favorite star sits right after the name (image 12) and
                // uses the accent-derived token, or the selection ink on filled rows.
                if(IsFavorite(entry)){
                    var starInk=isSelected&&theme.SelectedFilled?theme.SelectionInk:theme.FavoriteStar;
                    DrawStar(g,textLeft+rowNameWidth+FavoriteStarGap+FavoriteStarRadius,centerY,FavoriteStarRadius,starInk);
                }
            }
        }

        /// <summary>
        /// Paints the preview card/pane content: title, category/section,
        /// native preview bitmap (or pending/no-preview message) and a short
        /// wrapped description. Typing never waits for this method.
        /// </summary>
        /// <summary>Measures a category label, including Minimal letter spacing.</summary>
        float CategoryWidth(Graphics g,string category,bool upper)
        {
            if(!upper)return smallFont.MeasureString(category).Width;
            return UiDraw.SpacedWidth(g,smallFont,category.ToUpperInvariant(),1.1f);
        }
        /// <summary>
        /// Paints the compact preview card content: title, category/section, a
        /// large native preview bitmap scaled to the frame (original aspect
        /// ratio, upscaled to fill when useful) and a short description.
        /// Typing never waits for this method.
        /// </summary>
        void PaintPreview(Graphics g,RectangleF pane,bool floating)
        {
            if(closed)return;
            float pad=layoutMode==UiStyle.LayoutPreviewOnly?8:10;
            float x=pane.X+pad, width=Math.Max(1,pane.Width-2*pad);
            var entry=previewEntry;
            if(entry==null){
                string hint=UiDraw.Fit(g,smallFont,layoutMode==UiStyle.LayoutPreviewOnly?"Hover to preview":"Hover a component to preview",width);
                float tw=smallFont.MeasureString(hint).Width;
                UiDraw.DrawText(g,smallFont,theme.SubInk,hint,x+Math.Max(0,(width-tw)/2f),pane.Y+pane.Height/2f);
                return;
            }
            if(layoutMode==UiStyle.LayoutPreviewOnly){
                var bounds=new RectangleF(x,pane.Y+pad,width,pane.Height-2*pad);
                if(previewImage!=null)DrawPreviewBitmap(g,previewImage,bounds);
                else UiDraw.DrawTextCentered(g,smallFont,theme.SubInk,previewPending?"Rendering preview…":"No visual preview",x+width/2,pane.Y+pane.Height/2);
                return;
            }
            float top=pane.Y+pad;
            UiDraw.DrawText(g,previewTitleFont,theme.TitleInk,UiDraw.Fit(g,previewTitleFont,entry.Name??"",width),x,top+7);
            string scope=entry.Category??"";
            if(!string.IsNullOrEmpty(entry.Section))scope=scope.Length==0?entry.Section:scope+" / "+entry.Section;
            UiDraw.DrawText(g,smallFont,theme.SubInk,UiDraw.Fit(g,smallFont,scope,width),x,top+24);
            float frameHeight=layoutMode==UiStyle.LayoutPreviewOnly?92:118;
            var frame=new RectangleF(x,top+36,width,frameHeight);
            using(var path=UiDraw.RoundRect(frame,theme.FrameRadius)){
                using(var fill=new SolidBrush(theme.FrameFill))g.FillPath(fill,path);
                using(var pen=new Pen(theme.FrameBorder,1f))g.DrawPath(pen,path);
            }
            if(previewImage!=null)DrawPreviewBitmap(g,previewImage,frame);
            else{
                string message=previewPending?"Rendering preview\u2026":"No visual preview";
                float tw=smallFont.MeasureString(message).Width;
                UiDraw.DrawText(g,smallFont,theme.SubInk,message,x+Math.Max(0,(width-tw)/2f),frame.Y+frame.Height/2f);
            }
            // Short description: at most three lines so the card stays compact.
            string info=entry.Info??"";
            if(info.Length==0)return;
            var lines=UiDraw.WrapLines(g,smallFont,info,width);
            float lineHeight=smallFont.MeasureString("Ag").Height+3;
            float centerY=frame.Bottom+9;
            float bottom=pane.Bottom-pad;
            int maxLines=3;
            foreach(var line in lines){
                if(maxLines--<=0 || centerY+lineHeight/2f>bottom)break;
                UiDraw.DrawText(g,smallFont,theme.DescInk,line,x,centerY);
                centerY+=lineHeight;
            }
        }

        /// <summary>
        /// Scales a cached preview bitmap into the image frame while preserving
        /// its aspect ratio. Small previews stay at their native pixel size
        /// (never enlarged and blurred); large previews are shrunk just enough
        /// to fit the frame with high-quality interpolation.
        /// </summary>
        static void DrawPreviewBitmap(Graphics g,Bitmap bitmap,RectangleF frame)
        {
            if(bitmap==null || bitmap.Width<=0 || bitmap.Height<=0)return;
            var dest=PreviewTarget(frame,bitmap.Width,bitmap.Height);
            var previous=g.ImageInterpolation;
            if(previous!=ImageInterpolation.High)g.ImageInterpolation=ImageInterpolation.High;
            try{g.DrawImage(bitmap,dest);}
            finally{if(previous!=ImageInterpolation.High)g.ImageInterpolation=previous;}
        }

        /// <summary>
        /// Computes where a native preview bitmap of the given pixel size is drawn
        /// inside the preview frame. The scale never exceeds 1.0 (no upscaling of
        /// small components); larger bitmaps scale down uniformly to fit inside
        /// the 4 px frame padding and stay centred. Exposed for geometry checks.
        /// </summary>
        internal static RectangleF PreviewTarget(RectangleF frame,float bitmapWidth,float bitmapHeight)
        {
            const float padding=4;
            float maxWidth=Math.Max(1,frame.Width-2*padding);
            float maxHeight=Math.Max(1,frame.Height-2*padding);
            float scale=Math.Min(1f,Math.Min(maxWidth/bitmapWidth,maxHeight/bitmapHeight));
            float width=bitmapWidth*scale, height=bitmapHeight*scale;
            return new RectangleF(frame.X+(frame.Width-width)/2f,frame.Y+(frame.Height-height)/2f,width,height);
        }

        /// <summary>True when an ordinary component row's proxy ID is in GH2 favorites.</summary>
        bool IsFavorite(Entry entry)
        {
            if(entry==null || entry.Group!=null || entry.Id==Guid.Empty)return false;
            var favorites=Gh2Preferences.Current.Favorites;
            return favorites!=null && favorites.Contains(entry.Id);
        }

        /// <summary>
        /// Draws a filled five-point star centred optically at (cx, cy) with the
        /// given outer radius. Shared by the rail symbol and the small favorite
        /// star beside favorited row names so both shapes match exactly.
        /// </summary>
        internal static void DrawStar(Graphics g,float cx,float cy,float outerRadius,Color color)
        {
            using(var b=new SolidBrush(color)){
                var pts=new PointF[10];
                float outer=outerRadius,inner=outer*0.45f;
                // Nudge down slightly so the star's visual mass centres in the box.
                float oy=cy+outer*0.072f;
                for(int k=0;k<10;k++){
                    double a=(-90+k*36)*Math.PI/180, r=k%2==0?outer:inner;
                    pts[k]=new PointF(cx+(float)(Math.Cos(a)*r),oy+(float)(Math.Sin(a)*r));
                }
                g.FillPolygon(b,pts);
            }
        }

        /// <summary>
        /// Paints the left Favorites/Groups rail symbols using the active
        /// design's selection/hover grammar and accent. The rail card surface
        /// itself was already drawn by Paint (docked with the list for Sticking,
        /// detached for Floating); no text captions appear on the rail.
        /// </summary>
        void PaintRail(Graphics g)
        {
            if(!showRail)return;
            int active=ActiveRail();
            if(!railFloating && !theme.SoftStyle){
                // Docked strip: thin inset divider where the rail meets the list.
                using(var pen=new Pen(theme.Rule,1f))
                    g.DrawLine(pen,listX-0.5f,8f,listX-0.5f,cardHeight-8f);
            }
            for(int i=0;i<2;i++){
                var tab=RailTabRect(i);
                bool sel=i==active, hov=i==hoverRail;
                Color ink;
                if(theme.SoftStyle){
                    if(sel){
                        // Soft capsules: solid or accent-tinted selection pill, matching rows.
                        if(theme.SelectionTop.ToArgb()==theme.SelectionBottom.ToArgb())
                            UiDraw.FillRound(g,tab,tab.Height/2f,theme.SelectionTop);
                        else
                            UiDraw.FillGradientRound(g,tab,tab.Height/2f,theme.SelectionTop,theme.SelectionBottom);
                        if(theme.SelectionBorder.A>8)UiDraw.DrawRound(g,tab,tab.Height/2f,theme.SelectionBorder,1f);
                        ink=theme.SelectionInk;
                    }else if(hov){
                        UiDraw.FillRound(g,tab,tab.Height/2f,theme.HoverFill);
                        ink=theme.HoverInk;
                    }else ink=theme.Muted;
                }else if(theme.Grasshopper){
                    if(sel)UiDraw.FillGradientRound(g,tab,2f,theme.SelectionTop,theme.SelectionBottom);
                    else if(hov)UiDraw.FillRound(g,tab,2f,theme.HoverFill);
                    ink=sel?theme.SelectionInk:(hov?theme.HoverInk:theme.Muted);
                }else{
                    // Minimal: accent bar beside the active symbol, faint hover square, no fill at rest.
                    if(sel){
                        Color barColor=theme.SelectionBar.A>0?theme.SelectionBar:theme.Accent;
                        using(var bar=new SolidBrush(barColor))
                            g.FillRectangle(bar,railX+1f,tab.Y+(tab.Height-16f)/2f,2.5f,16f);
                    }else if(hov)UiDraw.FillRound(g,tab,2f,theme.HoverFill);
                    ink=sel?theme.Ink:(hov?theme.HoverInk:theme.Muted);
                }
                DrawRailIcon(g,i,tab.X+tab.Width/2f,tab.Y+tab.Height/2f,tab.Height,ink);
            }
        }

        /// <summary>Draws the star (Favorites) or overlapping-squares (Groups) rail glyph, optically centered.</summary>
        static void DrawRailIcon(Graphics g,int item,float cx,float cy,float box,Color color)
        {
            using(var b=new SolidBrush(color)){
                if(item==0){
                    DrawStar(g,cx,cy,box*0.25f,color);
                }else{
                    // Two overlapping rounded squares form the Groups glyph, matching the Options preview.
                    float s=box*0.30f,off=s*0.133f,rad=s*0.22f;
                    UiDraw.FillRound(g,new RectangleF(cx-off,cy-s+off,s,s),rad,b);
                    UiDraw.FillRound(g,new RectangleF(cx-s+off,cy-off,s,s),rad,b);
                }
            }
        }

        /// <summary>Draws a neutral placeholder outline when a component has no icon bitmap.</summary>
        void DrawFallbackIcon(Graphics g,float x,float y,int size)
        {
            using(var pen=new Pen(theme.Muted,1f))
                g.DrawRectangle(pen,x+2,y+4,size-6,size-7);
            using(var pen=new Pen(theme.Muted,1f))
                g.DrawLine(pen,x+6,y+size/2f,x+size-6,y+size/2f);
        }

        /// <summary>Row index under a backdrop point, or -1 outside the list panel rows.</summary>
        int RowAt(PointF p)
        {
            float rowMinX=listX+(theme.Grasshopper?0:(theme.SoftStyle?ListLeft+1:ListLeft));
            if(p.X<rowMinX || p.X>=listX+listWidth-2)return -1;
            if(p.Y<listTop || p.Y>=listTop+listHeight)return -1;
            int index=scroll+(int)((p.Y-listTop)/rowHeight);
            return index>=0 && index<rows.Length?index:-1;
        }

        /// <summary>
        /// Left click places a row, a left rail click toggles Favorites/Groups,
        /// and Ctrl + right click toggles the favorite star on an ordinary row
        /// without closing the popup (matching GH1's favorite gesture).
        /// </summary>
        void ListDown(object sender,MouseEventArgs e)
        {
            if(closed)return;
            bool primary=(e.Buttons & MouseButtons.Primary)!=0;
            bool alternate=(e.Buttons & MouseButtons.Alternate)!=0;
            if(!primary && !alternate)return;
            if(alternate){
                if((e.Modifiers & Keys.Control)!=0){
                    int rowIndex=RowAt(e.Location);
                    if(rowIndex>=0){
                        // Consume the gesture so WPF does not treat it as an
                        // unhandled right-click after the favorite toggle.
                        e.Handled=true;
                        ToggleFavoriteAt(rowIndex);
                        return;
                    }
                }
                // Plain right-click is not consumed by the popup.
                query.Focus();
                return;
            }
            int rail=RailAt(e.Location);
            if(rail>=0){e.Handled=true;ClickRail(rail);return;}
            int index=RowAt(e.Location);
            if(index>=0){
                e.Handled=true;
                selected=index;
                // Shift + click on a saved group row opens its member list
                // (@alias with members) instead of placing the whole assembly.
                var row=rows[index];
                if(row!=null && row.Group!=null && (e.Modifiers & Keys.Shift)!=0){
                    OpenGroupMembers(row.Group);
                    return;
                }
                Accept();
                return;
            }
            query.Focus();
        }

        /// <summary>
        /// Opens the saved group's @alias view with the group row plus its
        /// member components; selection moves to the first member so a click or
        /// Enter places that component alone while the group row stays available.
        /// </summary>
        void OpenGroupMembers(Gh2Group group)
        {
            if(group==null)return;
            query.Text="@"+group.Alias+" ";
            // TextChanged runs RefreshRows synchronously; prefer the first
            // member row below the whole-group row.
            if(rows.Length>1){
                selected=1;
                scroll=0;hover=-1;
                QueuePreview();
                backdrop.Invalidate();
            }
            query.Focus();
        }

        /// <summary>
        /// Toggles the favorite star for one ordinary component row, saves the
        /// dedicated GH2 settings and keeps the row selected after refreshing
        /// the results (removed rows fall back to the nearest remaining row).
        /// </summary>
        internal void ToggleFavoriteAt(int index)
        {
            if(index<0 || index>=rows.Length)return;
            var entry=rows[index];
            if(entry==null || entry.Group!=null || entry.Id==Guid.Empty)return;
            var prefs=Gh2Preferences.Current;
            if(prefs.Favorites==null)prefs.Favorites=new List<Guid>();
            // RemoveAll makes the toggle idempotent even if an older settings
            // file or external edit left duplicate IDs for the same component.
            if(prefs.Favorites.RemoveAll(id=>id==entry.Id)==0)prefs.Favorites.Add(entry.Id);
            prefs.Save();
            // Remember the clicked component and the current scroll offset.
            // RefreshRows resets scroll to the top, so without restoring it the
            // toggled row would jump away from the pointer on the first click
            // and a second Ctrl+Right-click at the same spot would hit a
            // different row instead of removing the favorite (live 0.2.24 bug).
            Guid keepId=entry.Id;
            int oldScroll=scroll;
            RefreshRows();
            int found=-1;
            for(int i=0;i<rows.Length;i++)if(rows[i]!=null && rows[i].Group==null && rows[i].Id==keepId){found=i;break;}
            if(found>=0){
                // Ordinary search: same rows remain, keep the viewport steady so
                // the row stays under the pointer and selected.
                scroll=Math.Max(0,Math.Min(oldScroll,Math.Max(0,rows.Length-visibleRows)));
                selected=found;
                if(selected<scroll)scroll=selected;
                else if(selected>=scroll+visibleRows)scroll=selected-visibleRows+1;
            }else if(rows.Length>0){
                // Favorites-only view: the row disappeared from the list; keep
                // the nearest remaining row selected in the same viewport slot.
                scroll=Math.Max(0,Math.Min(oldScroll,Math.Max(0,rows.Length-visibleRows)));
                selected=Math.Max(0,Math.Min(rows.Length-1,index));
                if(selected<scroll)scroll=selected;
                else if(selected>=scroll+visibleRows)scroll=selected-visibleRows+1;
            }
            scroll=Math.Max(0,Math.Min(scroll,Math.Max(0,rows.Length-visibleRows)));
            hover=-1;
            QueuePreview();
            query.Focus();
            backdrop.Invalidate();
        }

        /// <summary>Highlights the rail tab or row under the pointer while it moves.</summary>
        void ListMove(object sender,MouseEventArgs e)
        {
            if(closed)return;
            int nextRail=RailAt(e.Location);
            int next=nextRail>=0?-1:RowAt(e.Location);
            if(nextRail==hoverRail && next==hover)return;
            hoverRail=nextRail;hover=next;
            if(next>=0)selected=next;
            QueuePreview();
            backdrop.Invalidate();
        }

        /// <summary>Leaving the list clears rail/row hover and hides the floating preview.</summary>
        void ListLeave(object sender,MouseEventArgs e)
        {
            if(closed || (hover==-1 && hoverRail==-1))return;
            hover=-1;hoverRail=-1;
            QueuePreview();
            backdrop.Invalidate();
        }

        /// <summary>Mouse wheel scrolls three rows at a time.</summary>
        void ListWheel(object sender,MouseEventArgs e)
        {
            if(closed || rows.Length<=visibleRows)return;
            float raw=e.Delta.Height!=0?e.Delta.Height:e.Delta.Width;
            if(raw==0)return;
            int delta=raw>0?-3:3;
            int max=Math.Max(0,rows.Length-visibleRows);
            scroll=Math.Max(0,Math.Min(max,scroll+delta));
            hover=-1;
            e.Handled=true;
            QueuePreview();
        }

        /// <summary>
        /// Keyboard handling while the search field has focus: Escape closes,
        /// Enter places, arrows and page keys move the selected row.
        /// </summary>
        void HandleKey(KeyEventArgs e)
        {
            if(closed)return;
            Opacity=1;
            switch(e.Key){
                case Keys.Escape:e.Handled=true;Close();break;
                case Keys.Enter:
                    e.Handled=true;
                    // Shift + Enter on a saved group row behaves like Shift +
                    // click: open its @alias member list instead of placing all.
                    if(e.Shift && selected>=0 && selected<rows.Length && rows[selected]!=null && rows[selected].Group!=null){
                        OpenGroupMembers(rows[selected].Group);
                        break;
                    }
                    Accept();break;
                case Keys.Up:e.Handled=true;MoveSelection(-1);break;
                case Keys.Down:e.Handled=true;MoveSelection(1);break;
                case Keys.PageUp:e.Handled=true;MoveSelection(-visibleRows);break;
                case Keys.PageDown:e.Handled=true;MoveSelection(visibleRows);break;
                case Keys.Home:e.Handled=true;MoveSelection(-rows.Length);break;
                case Keys.End:e.Handled=true;MoveSelection(rows.Length);break;
            }
        }

        /// <summary>Moves the selection and scrolls just enough to reveal it.</summary>
        void MoveSelection(int delta)
        {
            if(rows.Length==0)return;
            selected=Math.Max(0,Math.Min(rows.Length-1,(selected<0?0:selected)+delta));
            if(selected<scroll)scroll=selected;
            else if(selected>=scroll+visibleRows)scroll=selected-visibleRows+1;
            scroll=Math.Max(0,Math.Min(scroll,Math.Max(0,rows.Length-visibleRows)));
            hover=-1;
            QueuePreview();
        }

        /// <summary>
        /// Human-readable summary of the latest result order for the
        /// WireSensei -> Inspect last ranking diagnostic. Lists the scope,
        /// query, result count and first rows so users can see what search
        /// actually returned without opening a second window.
        /// </summary>
        internal string DescribeRanking()
        {
            var sb=new System.Text.StringBuilder();
            string scope=origin==null?"All components":(reverse?"Into ":"From ")+Placement.TypeName(origin);
            sb.Append("Scope: ").Append(scope).AppendLine();
            string text=query.Text??"";
            sb.Append("Query: ").Append(text.Length==0?"(empty)":text).Append(" · ").Append(rows.Length).Append(rows.Length==1?" result":" results").AppendLine();
            if(tips!=null && tips.Length>0){
                sb.Append("Socket suggestions: ").AppendLine();
                for(int i=0;i<Math.Min(5,tips.Length);i++)sb.Append("  ").Append(i+1).Append(". ").AppendLine(tips[i].Name);
            }
            if(rows.Length>0){
                sb.Append("Displayed order:").AppendLine();
                for(int i=0;i<Math.Min(10,rows.Length);i++){
                    var row=rows[i];
                    sb.Append("  ").Append(i+1).Append(". ").Append(row.Name);
                    if(!string.IsNullOrEmpty(row.Category))sb.Append("  ·  ").Append(row.Category);
                    if(row.Recipe!=null)sb.Append("  (quick create)");
                    sb.AppendLine();
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Commits the selected row, or records the typed text when the catalog
        /// is still loading so Enter can be honoured as soon as rows arrive.
        /// </summary>
        void Accept()
        {
            if(closed)return;
            if(!job.Done || catalog==null){
                if(!string.IsNullOrWhiteSpace(query.Text))pending=query.Text;
                return;
            }
            int index=selected;
            if(index<0 && rows.Length>0)index=0;
            if(index<0 || index>=rows.Length)return;
            var entry=rows[index];
            Close();
            try{commit?.Invoke(entry);}catch(Exception ex){WirePlugin.Report(ex.Message);}
        }
    }
}
