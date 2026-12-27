// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Grasshopper2.UI;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Custom-painted interior of the Options window, always rendered in the
    /// Minimal design: white sheet, hairline dividers, letter-spaced wordmark
    /// and captions, a 2 px accent rule for the active item, rectangular
    /// switches and text buttons with an accent-underlined Save. The whole
    /// surface is one resizable Drawable so the window scales cleanly while
    /// keeping mouse and keyboard interaction (Tab / Shift+Tab, Space/Enter).
    /// </summary>
    internal sealed class OptionsView : Drawable
    {
        const float RailW=208f, FooterH=60f, PadX=36f, PadTop=26f, NavTop=94f, NavItemH=38f, RowH=78f;
        const float DesignTileH=112f, DesignTileGap=10f, LayoutCardH=54f, LayoutCardGap=8f, SwatchSize=26f;

        readonly OptionsDialog dialog;
        readonly OptionsDraft draft;
        readonly Action openStatistics;
        readonly Font brandFont=SystemFonts.Bold(12);
        readonly Font brandSubFont=SystemFonts.Bold(8);
        readonly Font navFont=SystemFonts.Default(10.5f);
        readonly Font navBoldFont=SystemFonts.Bold(10.5f);
        readonly Font h1Font=SystemFonts.Bold(20);
        readonly Font subFont=SystemFonts.Default(10);
        readonly Font sectionFont=SystemFonts.Bold(8.5f);
        readonly Font rowTitleFont=SystemFonts.Bold(11);
        readonly Font rowDescFont=SystemFonts.Default(9.5f);
        readonly Font captionFont=SystemFonts.Bold(8);
        readonly Font buttonFont=SystemFonts.Default(10);
        readonly Font buttonBoldFont=SystemFonts.Bold(10);
        readonly Font numFont=SystemFonts.Bold(22);
        readonly Font statLabelFont=SystemFonts.Bold(8);
        readonly Font tileNameFont=SystemFonts.Bold(9.5f);
        readonly Font tileDescFont=SystemFonts.Default(8.5f);
        readonly Font smallFont=SystemFonts.Default(8.5f);
        readonly Font smallBoldFont=SystemFonts.Bold(8.5f);
        static readonly Font queryFont=SystemFonts.Default(10);

        /// <summary>One clickable or focusable region of the custom-drawn view.</summary>
        sealed class Hit
        {
            internal string Id;
            internal RectangleF Rect;
            internal Action Activate;
        }
        readonly List<Hit> hits=new List<Hit>();
        readonly List<string> focusOrder=new List<string>();
        /// <summary>Active tab: 0 General, 1 Learning, 2 Appearance.</summary>
        internal int Tab;
        string hoverId, focusId;
        /// <summary>True while the shortcut row is capturing the next key chord.</summary>
        bool recordingShortcut;
        /// <summary>Instruction or validation text shown under the General rows while recording.</summary>
        string shortcutMessage="";
        /// <summary>Tick count of the first Tab during shortcut recording, for double-Tab capture.</summary>
        int firstRecordTab;
        /// <summary>Favorites &amp; Groups tab state: 0 Favorites, 1 Groups; selected row and scroll.</summary>
        int libraryTab,librarySelected=-1,libraryScroll;
        /// <summary>True when closing the dialog should be left to the recorder rather than Escape-closing.</summary>
        internal bool RecordingShortcut=>recordingShortcut;

        /// <summary>Builds the drawable for a dialog, draft model and optional statistics callback.</summary>
        internal OptionsView(OptionsDialog dialog,OptionsDraft draft,Action openStatistics)
        {
            this.dialog=dialog;
            this.draft=draft;
            this.openStatistics=openStatistics;
            TabStop=true;
            BackgroundColor=Color.FromArgb(255,255,255);
            Paint+=OnPaint;
            MouseMove+=(s,e)=>{
                var hit=FindHit(e.Location);
                string next=hit?.Id;
                if(next!=hoverId){hoverId=next;Cursor=hit!=null?Cursors.Pointer:Cursors.Default;Invalidate();}
            };
            MouseLeave+=(s,e)=>{if(hoverId!=null){hoverId=null;Cursor=Cursors.Default;Invalidate();}};
            MouseDown+=(s,e)=>{
                if((e.Buttons & MouseButtons.Primary)==0)return;
                Focus();
                RebuildHits();
                var hit=FindHit(e.Location);
                if(recordingShortcut && hit?.Id!="recordShortcut")CancelShortcutRecording();
                if(hit!=null){
                    focusId=hit.Id;
                    try{hit.Activate();}catch(Exception ex){Debug.WriteLine(ex);}
                    Invalidate();
                }
            };
            KeyDown+=(s,e)=>{
                // While recording, every key belongs to the shortcut capture:
                // Tab is the first press of Tab, Tab and Escape cancels capture
                // rather than closing the whole Options dialog.
                if(recordingShortcut){HandleShortcutRecording(e);return;}
                RebuildHits();
                if(e.Key==Keys.Escape){e.Handled=true;dialog.Close();return;}
                if(e.Key==Keys.Tab){
                    MoveFocus(e.Shift?-1:1);
                    e.Handled=true;
                    return;
                }
                if(e.Key==Keys.Enter||e.Key==Keys.Space){
                    if(focusId!=null){
                        foreach(var hit in hits)if(hit.Id==focusId){try{hit.Activate();}catch(Exception ex){Debug.WriteLine(ex);}break;}
                        e.Handled=true;
                        Invalidate();
                    }
                }
            };
        }

        /// <summary>Selects a tab and refreshes the hit regions and painting.</summary>
        internal void SelectTab(int tab)
        {
            recordingShortcut=false;
            shortcutMessage="";
            Tab=Math.Max(0,Math.Min(3,tab));
            hoverId=null;
            focusId=null;
            if(Tab==3)ClampLibrary();
            RebuildHits();
            Invalidate();
        }

        float ContentX=>RailW+PadX;
        float ContentW=>Math.Max(240,Width-RailW-2*PadX);
        float FirstRowY=>PadTop+86;
        /// <summary>Top of the Search shortcut row (third General row, after Enabled and Smart connections).</summary>
        float ShortcutRowY=>FirstRowY+2*RowH;
        /// <summary>Binding display/cycle field aligned to the right of the Search shortcut row.</summary>
        RectangleF ShortcutPillRect=>new RectangleF(ContentX+ContentW-248,ShortcutRowY+23,174,30);
        /// <summary>Record button beside the shortcut binding field.</summary>
        RectangleF ShortcutRecordRect=>new RectangleF(ContentX+ContentW-66,ShortcutRowY+23,66,30);
        /// <summary>Y position of the hint line below the three General rows.</summary>
        float ShortcutHintY=>FirstRowY+3*RowH+18;
        float DesignTileTop=>PadTop+86;
        float LeftW=>Math.Max(200,ContentW-240-28);
        float DesignTileW=>Math.Max(60,(LeftW-2*DesignTileGap)/3f);
        float DesignEnd=>DesignTileTop+DesignTileH+38f;
        /// <summary>Rail placement section between Design tiles and Preview layout.</summary>
        float RailSectionY=>DesignEnd+14f;
        float RailCardTop=>RailSectionY+14f;
        const float RailCardH=44f, RailCardGap=8f;
        /// <summary>Three equal cards for Detached / Docked / No rail under the Design tiles.</summary>
        float RailCardW=>Math.Max(84,(LeftW-2*RailCardGap)/3f);
        RectangleF RailChoiceRect(int i)=>new RectangleF(ContentX+i*(RailCardW+RailCardGap),RailCardTop,RailCardW,RailCardH);
        float LayoutSectionY=>RailCardTop+RailCardH+18f;
        float LayoutCardTop=>LayoutSectionY+14f;
        float LayoutCardW=>Math.Max(60,(LeftW-2*LayoutCardGap)/3f);
        float AccentSectionY=>LayoutCardTop+LayoutCardH+22f;
        float AccentCircleTop=>AccentSectionY+16f;
        /// <summary>Favorites &amp; Groups tab geometry.</summary>
        RectangleF LibraryTabRect(int i)=>new RectangleF(ContentX+i*138f,PadTop+84f,130f,30f);
        float LibraryListTop=>PadTop+126f;
        float LibraryActionsY=>Height-FooterH-56f;
        RectangleF LibraryListRect=>new RectangleF(ContentX,LibraryListTop,ContentW,Math.Max(60,LibraryActionsY-12f-LibraryListTop));
        RectangleF LibraryAddRect=>new RectangleF(ContentX-4f,LibraryActionsY-15f,180f,30f);
        RectangleF LibraryRemoveRect=>new RectangleF(ContentX+190f,LibraryActionsY-15f,110f,30f);
        int LibraryVisibleRows()=>Math.Max(1,(int)((LibraryListRect.Height-8)/36f));
        System.Collections.IList LibraryItems()=>libraryTab==0?(System.Collections.IList)draft.Favorites:(System.Collections.IList)draft.Groups;
        /// <summary>Clamps library selection/scroll after changes.</summary>
        void ClampLibrary()
        {
            int count=LibraryItems().Count;
            if(librarySelected>=count)librarySelected=count-1;
            if(librarySelected<0 && count>0)librarySelected=0;
            libraryScroll=Math.Max(0,Math.Min(libraryScroll,Math.Max(0,count-LibraryVisibleRows())));
        }
        /// <summary>Adds selected GH2 objects to draft Favorites.</summary>
        void AddFavoritesFromSelection()
        {
            try{
                var doc=Editor.Instance?.Canvas?.Document;
                var ids=Gh2Groups.SelectedFavoriteIds(doc);
                if(ids.Count==0){MessageBox.Show(dialog,"Select components on the GH2 canvas first.","WireSensei");return;}
                int added=0;
                foreach(var id in ids)if(!draft.Favorites.Contains(id)){draft.Favorites.Add(id);added++;}
                if(added>0)librarySelected=draft.Favorites.Count-1;
                ClampLibrary();Invalidate();
            }catch(Exception ex){Debug.WriteLine(ex);}
        }
        /// <summary>Captures the selected GH2 objects as a new saved group in the draft.</summary>
        void AddGroupFromSelection()
        {
            try{
                var doc=Editor.Instance?.Canvas?.Document;
                if(Gh2Groups.Selected(doc).Count==0){MessageBox.Show(dialog,"Select components on the GH2 canvas first.","WireSensei");return;}
                if((draft.Groups?.Count??0)>=Gh2Groups.MaxGroups){MessageBox.Show(dialog,"WireSensei already has the maximum number of saved groups.","WireSensei");return;}
                if(!Gh2Groups.PromptGroup(dialog,Gh2Preferences.Current,draft.Groups,"Assign group from selection",out var name,out var alias))return;
                var captured=Gh2Groups.CaptureGroup(doc,name,alias);
                if(captured==null){MessageBox.Show(dialog,"Could not capture the selected GH2 components as a group.","WireSensei");return;}
                draft.Groups.Add(captured);
                libraryTab=1;librarySelected=draft.Groups.Count-1;ClampLibrary();Invalidate();
            }catch(Exception ex){Debug.WriteLine(ex);}
        }
        /// <summary>Removes the selected favorite/group from the draft.</summary>
        void RemoveLibrarySelection()
        {
            var items=LibraryItems();
            if(librarySelected<0 || librarySelected>=items.Count)return;
            items.RemoveAt(librarySelected);
            ClampLibrary();
            if(items.Count==0)librarySelected=-1;
            Invalidate();
        }
        float SwatchStep=>Math.Min(64f,LeftW/UiStyle.AccentCount);
        float StatsTop=>FirstRowY+2*RowH+40f;
        float StatsNumY=>StatsTop+18f;
        float StatsLabelY=>StatsTop+46f;
        float StatsStatusY=>StatsTop+84f;

        RectangleF TileRect(int i)=>new RectangleF(ContentX+i*(DesignTileW+DesignTileGap),DesignTileTop,DesignTileW,DesignTileH);
        RectangleF LayoutCardRect(int i)=>new RectangleF(ContentX+i*(LayoutCardW+LayoutCardGap),LayoutCardTop,LayoutCardW,LayoutCardH);
        RectangleF SwatchHitRect(int i)=>new RectangleF(ContentX+i*SwatchStep-2,AccentCircleTop-10,SwatchStep,58);
        float SwatchCenterX(int i)=>ContentX+i*SwatchStep+SwatchStep/2f;
        float CustomCaptionY=>AccentCircleTop+SwatchSize+14f+18f;
        float CustomCircleTop=>AccentCircleTop+SwatchSize+14f+30f;
        int CustomCols=>Math.Max(1,(int)Math.Floor(LeftW/Math.Max(1f,SwatchStep)));
        int CustomRows=>draft.Palettes.Count==0?0:(draft.Palettes.Count+CustomCols-1)/CustomCols;
        float CustomButtonsY=>CustomCircleTop+(CustomRows>0?CustomRows*46f:28f)+14f;
        float CustomCenterX(int index)=>ContentX+(index%CustomCols)*SwatchStep+SwatchStep/2f;
        float CustomCircleY(int index)=>CustomCircleTop+(index/CustomCols)*46f;
        RectangleF CustomTileRect(int index){
            int col=index%CustomCols,row=index/CustomCols;
            return new RectangleF(ContentX+col*SwatchStep+2,CustomCircleTop+row*46f-8,SwatchStep-4,58);
        }
        RectangleF NewPaletteRect=>new RectangleF(ContentX-4,CustomButtonsY-15,70,30);
        RectangleF DupPaletteRect=>new RectangleF(ContentX+72,CustomButtonsY-15,92,30);
        RectangleF EditPaletteRect=>new RectangleF(ContentX+170,CustomButtonsY-15,60,30);
        RectangleF RemovePaletteRect=>new RectangleF(ContentX+236,CustomButtonsY-15,86,30);
        int SelectedCustomIndex=>draft.Accent>=UiStyle.AccentCount?draft.Accent-UiStyle.AccentCount:-1;

        /// <summary>
        /// Chrome theme for the Options window itself: always the white/grey
        /// Minimal sheet, with the selected palette's accent (native blue for
        /// Follow GH2, the chosen accent, or a custom palette's Highlight).
        /// </summary>
        PaletteTheme ChromeTheme()
        {
            var custom=CustomFor(draft.Accent);
            Color accent=custom!=null?Color.FromArgb(custom.Highlight):
                draft.Accent==UiStyle.AccentFollowGrasshopper?Color.FromArgb(28,126,214):Color.FromArgb(UiStyle.AccentColor(draft.Accent));
            var chrome=new CustomPalette{
                Name="Options chrome",
                Paper=unchecked((int)0xFFFFFFFF),
                Ink=unchecked((int)0xFF111418),
                Highlight=accent.ToArgb()
            };
            return new PaletteTheme(UiStyle.LayoutDetailed,UiStyle.DesignMinimal,draft.Accent,chrome);
        }

        /// <summary>Deletes the selected custom palette and returns to Follow GH2.</summary>
        void RemoveSelectedPalette()
        {
            int index=SelectedCustomIndex;
            if(index<0 || index>=draft.Palettes.Count)return;
            draft.Palettes.RemoveAt(index);
            draft.Accent=UiStyle.AccentFollowGrasshopper;
            Invalidate();
        }

        /// <summary>Returns the custom palette at an accent index, or null for built-in accents.</summary>
        CustomPalette CustomFor(int accentIndex)
        {
            int index=accentIndex-UiStyle.AccentCount;
            return index>=0 && index<draft.Palettes.Count?draft.Palettes[index]:null;
        }

        /// <summary>Opens the palette editor for a new palette (index &lt; 0) or an existing custom palette.</summary>
        void OpenPaletteEditor(int index)
        {
            bool isNew=index<0;
            CustomPalette source;
            if(isNew){
                var current=new PaletteTheme(draft.Layout,draft.Design,draft.Accent,CustomFor(draft.Accent));
                source=new CustomPalette{Name="Custom palette",Paper=current.Paper.ToArgb(),Ink=current.Ink.ToArgb(),Highlight=current.Accent.ToArgb()};
            }else{
                if(index>=draft.Palettes.Count)return;
                source=draft.Palettes[index];
            }
            var editor=new PaletteEditorDialog(source,isNew,updated=>{
                if(isNew){
                    draft.Palettes.Add(updated);
                    draft.Accent=UiStyle.AccentCount+draft.Palettes.Count-1;
                }else{
                    draft.Palettes[index]=updated;
                    draft.Accent=UiStyle.AccentCount+index;
                }
                Invalidate();
            },name=>{
                for(int j=0;j<draft.Palettes.Count;j++){
                    if(!isNew && j==index)continue;
                    if(string.Equals(draft.Palettes[j].Name,name,StringComparison.OrdinalIgnoreCase))return true;
                }
                return false;
            });
            editor.Owner=dialog;
            editor.Show();
        }

        /// <summary>Duplicates the current palette (built-in accent or custom) as a new custom palette and selects it.</summary>
        void DuplicatePalette()
        {
            var current=new PaletteTheme(draft.Layout,draft.Design,draft.Accent,CustomFor(draft.Accent));
            var custom=CustomFor(draft.Accent);
            string baseName=custom!=null?custom.Name:UiStyle.AccentNames[Math.Max(0,Math.Min(UiStyle.AccentCount-1,draft.Accent))];
            string name=baseName+" copy";
            int n=2;
            while(draft.Palettes.Exists(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))name=baseName+" copy "+(n++);
            draft.Palettes.Add(new CustomPalette{Name=name,Paper=current.Paper.ToArgb(),Ink=current.Ink.ToArgb(),Highlight=current.Accent.ToArgb()});
            draft.Accent=UiStyle.AccentCount+draft.Palettes.Count-1;
            Invalidate();
        }

        /// <summary>Rebuilds clickable regions for the current tab and window size.</summary>
        void RebuildHits()
        {
            hits.Clear();
            focusOrder.Clear();
            float w=Width, h=Height;
            if(w<50 || h<50)return;
            for(int i=0;i<4;i++){
                int index=i;
                AddHit("nav:"+i,new RectangleF(0,NavTop+i*NavItemH,RailW-1,NavItemH),()=>SelectTab(index));
            }
            if(Tab==0){
                // General has two switches (Enabled, Smart connections); the
                // Search shortcut row follows directly (Show previews removed).
                for(int i=0;i<2;i++){
                    int index=i;
                    AddHit("row:"+i,new RectangleF(ContentX,FirstRowY+i*RowH,ContentW,RowH),()=>ToggleGeneral(index));
                }
                AddHit("shortcutRow",new RectangleF(ContentX,ShortcutRowY,ContentW,RowH),CycleShortcut);
                AddHit("shortcutPill",ShortcutPillRect,CycleShortcut);
                AddHit("recordShortcut",ShortcutRecordRect,BeginRecordShortcut);
            }else if(Tab==1){
                for(int i=0;i<2;i++){
                    int index=i;
                    AddHit("row:"+i,new RectangleF(ContentX,FirstRowY+i*RowH,ContentW,RowH),()=>ToggleLearning(index));
                }
                if(openStatistics!=null)
                    AddHit("stats",new RectangleF(ContentX+ContentW-180,StatsStatusY-18,180,36),()=>openStatistics());
            }else if(Tab==2){
                for(int i=0;i<3;i++){
                    int index=i;
                    var r=TileRect(index);
                    AddHit("tile:"+i,new RectangleF(r.X,r.Y,r.Width,r.Height+38),()=>{draft.Design=index;Invalidate();});
                }
                for(int i=0;i<UiStyle.RailModeCount;i++){
                    int index=i;
                    AddHit("railmode:"+i,RailChoiceRect(i),()=>{draft.RailMode=index;Invalidate();});
                }
                for(int i=0;i<3;i++){
                    int index=i;
                    var r=LayoutCardRect(index);
                    // Preview visibility is owned by the layout itself: choosing
                    // "No sidebar" hides the preview; the other two layouts show it.
                    AddHit("layout:"+i,new RectangleF(r.X,r.Y,r.Width,r.Height+6),()=>{draft.Layout=index;Invalidate();});
                }
                for(int i=0;i<UiStyle.AccentCount;i++){
                    int index=i;
                    AddHit("accent:"+i,SwatchHitRect(index),()=>{draft.Accent=index;Invalidate();});
                }
                for(int i=0;i<draft.Palettes.Count;i++){
                    int index=i;
                    AddHit("custom:"+i,CustomTileRect(index),()=>{draft.Accent=UiStyle.AccentCount+index;Invalidate();});
                }
                AddHit("newPalette",NewPaletteRect,()=>OpenPaletteEditor(-1));
                AddHit("dupPalette",DupPaletteRect,DuplicatePalette);
                AddHit("editPalette",EditPaletteRect,()=>{int si=SelectedCustomIndex;if(si>=0 && si<draft.Palettes.Count)OpenPaletteEditor(si);});
                AddHit("removePalette",RemovePaletteRect,RemoveSelectedPalette);
            }else{
                for(int i=0;i<2;i++){
                    int index=i;
                    AddHit("libtab:"+i,LibraryTabRect(i),()=>{libraryTab=index;librarySelected=LibraryItems().Count>0?0:-1;libraryScroll=0;Invalidate();});
                }
                AddHit("libAdd",LibraryAddRect,()=>{if(libraryTab==0)AddFavoritesFromSelection();else AddGroupFromSelection();});
                AddHit("libRemove",LibraryRemoveRect,RemoveLibrarySelection);
                var items=LibraryItems();
                int rows=LibraryVisibleRows();
                var list=LibraryListRect;
                for(int slot=0;slot<rows;slot++){
                    int index=libraryScroll+slot;
                    if(index<0 || index>=items.Count)break;
                    int row=index;
                    AddHit("librow:"+row,new RectangleF(list.X,list.Y+4+slot*36,list.Width,36),()=>{librarySelected=row;Invalidate();});
                }
            }
            float fy=h-FooterH;
            AddHit("reset",new RectangleF(22,fy+14,130,32),()=>dialog.LoadDefaults());
            float right=w-24;
            const float saveW=48, applyW=58, cancelW=64, gap=10;
            AddHit("cancel",new RectangleF(right-saveW-gap-applyW-gap-cancelW,fy+14,cancelW,32),()=>dialog.Close());
            AddHit("apply",new RectangleF(right-saveW-gap-applyW,fy+14,applyW,32),()=>{dialog.Apply();Invalidate();});
            AddHit("save",new RectangleF(right-saveW,fy+14,saveW,32),()=>{dialog.Apply();dialog.Close();});
        }

        /// <summary>Registers one hit region in paint and focus order.</summary>
        void AddHit(string id,RectangleF rect,Action activate)
        {
            hits.Add(new Hit{Id=id,Rect=rect,Activate=activate});
            focusOrder.Add(id);
        }

        /// <summary>Topmost hit region containing a point, or null.</summary>
        Hit FindHit(PointF p)
        {
            for(int i=hits.Count-1;i>=0;i--){
                var r=hits[i].Rect;
                if(p.X>=r.X && p.X<=r.Right && p.Y>=r.Y && p.Y<=r.Bottom)return hits[i];
            }
            return null;
        }

        /// <summary>Moves keyboard focus to the next/previous interactive control.</summary>
        void MoveFocus(int delta)
        {
            if(focusOrder.Count==0)return;
            int current=focusId==null?-1:focusOrder.IndexOf(focusId);
            int next=current<0?(delta>0?0:focusOrder.Count-1):(current+delta+focusOrder.Count)%focusOrder.Count;
            focusId=focusOrder[next];
            Invalidate();
        }

        /// <summary>Flips one General-tab boolean in the draft (Enabled or Smart connections).</summary>
        void ToggleGeneral(int index)
        {
            if(index==0)draft.Enabled=!draft.Enabled;
            else if(index==1)draft.SmartConnections=!draft.SmartConnections;
            Invalidate();
        }

        /// <summary>Cycles the fixed search-shortcut choices (Tab Tab, three Ctrl presets, Off).</summary>
        void CycleShortcut()
        {
            CancelShortcutRecording();
            draft.Shortcut=Gh2Shortcut.Cycle(draft.Shortcut);
            if(draft.Shortcut!=Gh2Shortcut.Custom)draft.CustomShortcut="";
            Invalidate();
        }

        /// <summary>Starts capturing a custom search shortcut from the next key presses.</summary>
        void BeginRecordShortcut()
        {
            recordingShortcut=true;
            firstRecordTab=0;
            focusId="recordShortcut";
            shortcutMessage="Press Ctrl + a letter or digit, F1\u2013F24 (except F4), or Tab twice. Esc cancels.";
            Invalidate();
        }

        /// <summary>Cancels shortcut capture and restores the normal General-tab hint.</summary>
        void CancelShortcutRecording()
        {
            recordingShortcut=false;
            firstRecordTab=0;
            shortcutMessage="";
            Invalidate();
        }

        /// <summary>
        /// Captures one key chord for the search shortcut while recording.
        /// Double Tab needs a 450 ms window; Ctrl plus a letter/digit (optionally
        /// with Shift) and F1-F24 except F4 are accepted as custom shortcuts.
        /// </summary>
        void HandleShortcutRecording(KeyEventArgs e)
        {
            e.Handled=true;
            if(e.Key==Keys.Escape){CancelShortcutRecording();return;}
            Keys code=e.KeyData & Keys.KeyMask;
            string name=code.ToString();
            // Ignore the modifier keys themselves while the user holds Ctrl or Shift.
            if(name=="Control" || name=="LeftControl" || name=="RightControl" ||
               name=="Shift" || name=="LeftShift" || name=="RightShift" ||
               name=="Alt" || name=="LeftAlt" || name=="RightAlt" || name=="Menu")return;
            if(code==Keys.Tab){
                if(e.Control || e.Alt || e.Shift)return;
                int now=Environment.TickCount;
                if(firstRecordTab!=0 && unchecked((uint)(now-firstRecordTab))<=Gh2Shortcut.DoubleTabWindowMs){
                    draft.Shortcut=Gh2Shortcut.DoubleTab;
                    draft.CustomShortcut="";
                    recordingShortcut=false;
                    firstRecordTab=0;
                    shortcutMessage="";
                    focusId="shortcutPill";
                }else{
                    firstRecordTab=now;
                    shortcutMessage="Press Tab again within 450 ms to use Tab, Tab.";
                }
                Invalidate();
                return;
            }
            firstRecordTab=0;
            string custom=Gh2Shortcut.NormalizeCustom(code,e.Control,e.Shift,e.Alt);
            if(custom==null){
                shortcutMessage="Not available. Use Ctrl + a letter or digit, F1\u2013F24 (except F4), or Tab twice.";
                Invalidate();
                return;
            }
            draft.Shortcut=Gh2Shortcut.Custom;
            draft.CustomShortcut=custom;
            recordingShortcut=false;
            shortcutMessage="";
            focusId="shortcutPill";
            Invalidate();
        }

        /// <summary>Flips one Learning-tab boolean in the draft.</summary>
        void ToggleLearning(int index)
        {
            if(index==0)draft.StatisticalRanking=!draft.StatisticalRanking;
            else draft.ContinuousLearning=!draft.ContinuousLearning;
            Invalidate();
        }

        /// <summary>Paints the whole window interior.</summary>
        void OnPaint(object sender,PaintEventArgs e)
        {
            RebuildHits();
            var g=e.Graphics;
            g.AntiAlias=true;
            var th=ChromeTheme();
            float w=Width, h=Height;
            using(var white=new SolidBrush(th.Paper))g.FillRectangle(white,0,0,w,h);

            // Left rail: real logo mark + wordmark, tabs, version footer.
            using(var rulePen=new Pen(th.Rule,1f))g.DrawLine(rulePen,RailW,0,RailW,h-FooterH);
            var brandMark=Branding.Symbol;
            float brandX=26;
            if(brandMark!=null){
                g.DrawImage(brandMark,new RectangleF(22,27,32,32));
                brandX=62;
            }
            UiDraw.DrawSpaced(g,brandFont,th.Ink,"WIRESENSEI",brandX,42,2.0f);
            UiDraw.DrawSpaced(g,brandSubFont,th.Muted,"GRASSHOPPER 2",brandX,62,1.6f);
            string[] tabNames={"General","Learning","Appearance","Favorites & Groups"};
            for(int i=0;i<4;i++){
                float y=NavTop+i*NavItemH;
                bool active=i==Tab, hov=hoverId=="nav:"+i;
                if(active){
                    using(var bar=new SolidBrush(th.Accent))g.FillRectangle(bar,0,y+5,2.5f,NavItemH-10);
                }else if(hov){
                    using(var bg=new SolidBrush(Color.FromArgb(250,250,250)))g.FillRectangle(bg,0,y,RailW-1,NavItemH);
                }
                UiDraw.DrawText(g,active?navBoldFont:navFont,active?th.Ink:th.Muted,tabNames[i],26,y+NavItemH/2f);
                if(focusId=="nav:"+i)UiDraw.DrawRound(g,new RectangleF(8,y+3,RailW-17,NavItemH-6),2,th.Accent,1f);
            }
            float versionY=h-FooterH-18;
            UiDraw.DrawSpaced(g,captionFont,th.Muted,"Version "+UiStyle.VersionLabel(typeof(OptionsView).Assembly.GetName().Version),26,versionY,0.3f);

            if(Tab==0)PaintGeneral(g,th);
            else if(Tab==1)PaintLearning(g,th);
            else if(Tab==2)PaintAppearance(g,th);
            else PaintLibrary(g,th);

            // Footer bar: Reset defaults on the left, actions on the right.
            float fy=h-FooterH;
            using(var rulePen=new Pen(th.Rule,1f))g.DrawLine(rulePen,0,fy,w,fy);
            PaintFooter(g,th,w,fy);
        }

        /// <summary>Paints the heading pair shared by all tabs.</summary>
        void PaintHeading(Graphics g,PaletteTheme th,string title,string subtitle)
        {
            UiDraw.DrawText(g,h1Font,th.Ink,title,ContentX,PadTop+12);
            UiDraw.DrawText(g,subFont,th.Muted,subtitle,ContentX,PadTop+38);
        }

        /// <summary>Paints a letter-spaced section caption followed by a hairline rule.</summary>
        void PaintSectionLabel(Graphics g,PaletteTheme th,string label,float y,float x,float width)
        {
            UiDraw.DrawSpaced(g,sectionFont,th.Muted,label,x,y,1.6f);
            float tw=UiDraw.SpacedWidth(g,sectionFont,label,1.6f);
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,x+tw+12,y,x+width,y);
        }

        /// <summary>Paints the General tab (popup and wiring switches).</summary>
        void PaintGeneral(Graphics g,PaletteTheme th)
        {
            PaintHeading(g,th,"General","How the popup and automatic wiring behave.");
            PaintSectionLabel(g,th,"POPUP",PadTop+72,ContentX,ContentW);
            // General has no preview switch: the Preview layout owns preview
            // visibility (No sidebar hides it), so only two switches remain and
            // the Search shortcut row moves up to the third row.
            string[] titles={"Enabled","Smart connections"};
            string[] descs={
                "Open component search when you drag from a socket and release on empty canvas.",
                "Add the compatible wire automatically when a matching free socket exists."
            };
            bool[] values={draft.Enabled,draft.SmartConnections};
            for(int i=0;i<2;i++)PaintSettingRow(g,th,FirstRowY+i*RowH,titles[i],descs[i],values[i],"row:"+i);
            PaintShortcutRow(g,th,ShortcutRowY);
            string hint=recordingShortcut?shortcutMessage:
                "The shortcut only opens search; it never wires or places on its own. Click the field to cycle presets, or Record to press your own.";
            UiDraw.DrawText(g,smallFont,recordingShortcut?th.Accent:th.Muted,
                UiDraw.Fit(g,smallFont,hint,ContentW),ContentX,ShortcutHintY);
        }

        /// <summary>
        /// Paints the Search shortcut row: title and explanation on the left,
        /// a clickable binding field that cycles presets, and a Record button
        /// for custom keys. This is the only canvas shortcut; it opens search
        /// even when no wire exists.
        /// </summary>
        void PaintShortcutRow(Graphics g,PaletteTheme th,float y)
        {
            bool rowHover=hoverId=="shortcutRow" || hoverId=="shortcutPill" || hoverId=="recordShortcut";
            if(rowHover){
                using(var bg=new SolidBrush(Color.FromArgb(252,252,252)))g.FillRectangle(bg,ContentX,y,ContentW,RowH);
            }
            UiDraw.DrawText(g,rowTitleFont,th.Ink,"Search shortcut",ContentX,y+19);
            const string desc="Open component search from the canvas without dragging a wire, even on an empty canvas.";
            var lines=UiDraw.WrapLines(g,rowDescFont,desc,Math.Max(120,ContentW-294));
            float ly=y+42;
            int drawn=0;
            foreach(var line in lines){
                if(drawn++>=2)break;
                UiDraw.DrawText(g,rowDescFont,th.Muted,line,ContentX,ly);
                ly+=17;
            }
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,ContentX,y+RowH,ContentX+ContentW,y+RowH);

            // Binding field: shows the current shortcut and cycles fixed choices.
            var pill=ShortcutPillRect;
            bool pillHover=hoverId=="shortcutPill";
            Color pillFill=recordingShortcut?th.Highlight:pillHover?Color.FromArgb(250,250,250):Color.FromArgb(255,255,255);
            UiDraw.FillRound(g,pill,2f,pillFill);
            UiDraw.DrawRound(g,pill,2f,recordingShortcut||focusId=="shortcutPill"?th.Accent:th.Edge,recordingShortcut?1.5f:1f);
            string binding=recordingShortcut?"Press keys\u2026":Gh2Shortcut.Display(draft.Shortcut,draft.CustomShortcut);
            UiDraw.DrawTextCentered(g,smallBoldFont,recordingShortcut?th.Ink:th.Ink,
                UiDraw.Fit(g,smallBoldFont,binding,pill.Width-14),pill.X+pill.Width/2f,pill.Y+pill.Height/2f);

            // Record/Cancel action sits beside the binding field.
            var rec=ShortcutRecordRect;
            bool recHover=hoverId=="recordShortcut";
            if(recHover){
                UiDraw.FillRound(g,rec,2f,Color.FromArgb(250,250,250));
                UiDraw.DrawRound(g,rec,2f,th.Accent,1f);
            }else if(focusId=="recordShortcut"){
                UiDraw.DrawRound(g,rec,2f,th.Accent,1f);
            }
            string recText=recordingShortcut?"Cancel":"Record";
            float tw=buttonBoldFont.MeasureString(recText).Width;
            UiDraw.DrawTextCentered(g,buttonBoldFont,recordingShortcut?th.Accent:th.Ink,recText,rec.X+rec.Width/2f,rec.Y+rec.Height/2f);
            if(!recordingShortcut){
                using(var pen=new Pen(recHover?th.Accent:th.Rule,1.5f))
                    g.DrawLine(pen,rec.X+rec.Width/2f-tw/2f,rec.Y+rec.Height-3,rec.X+rec.Width/2f+tw/2f,rec.Y+rec.Height-3);
            }
        }

        /// <summary>Paints the Learning tab (switches + local profile summary).</summary>
        void PaintLearning(Graphics g,PaletteTheme th)
        {
            PaintHeading(g,th,"Learning","Local history makes suggestions better for the sockets you use most.");
            PaintSectionLabel(g,th,"LEARNING",PadTop+72,ContentX,ContentW);
            PaintSettingRow(g,th,FirstRowY,"Statistical learning","Use saved local history to rank suggestions for the same socket.",draft.StatisticalRanking,"row:0");
            PaintSettingRow(g,th,FirstRowY+RowH,"Continuous learning","Remember new wires that stay connected for two seconds.",draft.ContinuousLearning,"row:1");
            PaintSectionLabel(g,th,"YOUR LOCAL PROFILE",FirstRowY+2*RowH+16,ContentX,ContentW);
            var profile=Gh2Learning.Snapshot();
            var scores=profile.Scores();
            int eligible=0;
            foreach(var tip in scores)if(tip.Files>=2)eligible++;
            string[] numbers={profile.Documents.Count.ToString(),profile.Uses.Count.ToString(),eligible.ToString()};
            string[] labels={"DEFINITIONS","RECORDED WIRES","ELIGIBLE DIRECTIONS"};
            float colW=Math.Min(180,ContentW/3f);
            for(int i=0;i<3;i++){
                float cx=ContentX+i*colW;
                UiDraw.DrawText(g,numFont,th.Accent,numbers[i],cx,StatsNumY);
                UiDraw.DrawSpaced(g,statLabelFont,th.Muted,labels[i],cx,StatsLabelY,1.2f);
            }
            // Status line: dot + letter-spaced caption for each learning switch.
            float sx=ContentX;
            DrawStatus(g,th,ref sx,StatsStatusY,draft.ContinuousLearning,"RECORDING ON","RECORDING OFF");
            DrawStatus(g,th,ref sx,StatsStatusY,draft.StatisticalRanking,"RANKING ON","RANKING OFF");
            // View statistics action at the right of the status line.
            const string link="View statistics\u2026";
            float lw=buttonBoldFont.MeasureString(link).Width;
            float lx=ContentX+ContentW-lw;
            bool hov=hoverId=="stats";
            UiDraw.DrawText(g,buttonBoldFont,hov?th.Accent:th.Ink,link,lx,StatsStatusY);
            using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,lx,StatsStatusY+11,lx+lw,StatsStatusY+11);
            if(focusId=="stats")UiDraw.DrawRound(g,new RectangleF(lx-4,StatsStatusY-14,lw+8,30),2,th.Accent,1f);
        }

        /// <summary>Paints one status caption with a leading state dot and advances the cursor.</summary>
        void DrawStatus(Graphics g,PaletteTheme th,ref float x,float y,bool on,string onText,string offText)
        {
            using(var dot=new SolidBrush(on?th.Accent:th.Muted))
                g.FillEllipse(dot,x,y-4,7,7);
            string text=on?onText:offText;
            UiDraw.DrawSpaced(g,captionFont,on?th.Ink:th.Muted,text,x+14,y,1.2f);
            x+=14+UiDraw.SpacedWidth(g,captionFont,text,1.2f)+28;
        }

        /// <summary>Paints one designed setting row with title, wrapped description and rectangular switch.</summary>
        void PaintSettingRow(Graphics g,PaletteTheme th,float y,string title,string desc,bool on,string id)
        {
            bool hov=hoverId==id;
            if(hov){
                using(var bg=new SolidBrush(Color.FromArgb(252,252,252)))g.FillRectangle(bg,ContentX,y,ContentW,RowH);
            }
            UiDraw.DrawText(g,rowTitleFont,th.Ink,title,ContentX,y+19);
            PaintSwitch(g,ContentX+ContentW-40,y+14,on,th.Ink,th.Accent);
            var lines=UiDraw.WrapLines(g,rowDescFont,desc,ContentW-40-28);
            float ly=y+42;
            int drawn=0;
            foreach(var line in lines){
                if(drawn++>=2)break;
                UiDraw.DrawText(g,rowDescFont,th.Muted,line,ContentX,ly);
                ly+=17;
            }
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,ContentX,y+RowH,ContentX+ContentW,y+RowH);
            if(focusId==id)UiDraw.DrawRound(g,new RectangleF(ContentX-4,y+3,ContentW+8,RowH-6),2,th.Accent,1f);
        }

        /// <summary>Paints the Minimal rectangular switch (dark track + accent knob when on).</summary>
        static void PaintSwitch(Graphics g,float x,float y,bool on,Color ink,Color accent)
        {
            UiDraw.FillRound(g,new RectangleF(x,y,40,20),2f,on?ink:Color.FromArgb(217,221,225));
            if(on){
                UiDraw.FillRound(g,new RectangleF(x+22,y+2,16,16),1f,accent);
            }else{
                UiDraw.FillRound(g,new RectangleF(x+2,y+2,16,16),1f,Color.FromArgb(255,255,255));
                UiDraw.DrawRound(g,new RectangleF(x+2,y+2,16,16),1f,Color.FromArgb(190,196,202),1f);
            }
        }

        /// <summary>Paints the Appearance tab: design tiles, layout cards, accent swatches and live preview.</summary>
        void PaintAppearance(Graphics g,PaletteTheme th)
        {
            PaintHeading(g,th,"Appearance","Choose how the search popup looks and where the preview appears.");
            // Design tiles
            PaintSectionLabel(g,th,"DESIGN",PadTop+72,ContentX,LeftW);
            string[] designNames=UiStyle.DesignNames;
            // Keep the captions short; the Grasshopper tile only says "Compact"
            // because every design now uses a bottom search field.
            string[] designDescs={"Compact","Editorial \u00b7 hairlines","Tonal \u00b7 rounded"};
            for(int i=0;i<3;i++){
                var r=TileRect(i);
                bool sel=draft.Design==i, hov=hoverId=="tile:"+i;
                using(var bg=new SolidBrush(hov?Color.FromArgb(250,250,250):Color.FromArgb(255,255,255)))g.FillRectangle(bg,r);
                UiDraw.DrawRound(g,r,2f,sel?th.Accent:th.Edge,sel?1.5f:1f);
                DrawMiniDesign(g,new RectangleF(r.X+9,r.Y+9,r.Width-18,r.Height-18),i,draft.Accent,th);
                if(sel)DrawBadge(g,new PointF(r.Right-11,r.Y+11),7,th.Accent,Color.FromArgb(255,255,255));
                float cx=r.X+r.Width/2f;
                UiDraw.DrawTextCentered(g,tileNameFont,th.Ink,designNames[i],cx,DesignTileTop+DesignTileH+13);
                var desc=UiDraw.Fit(g,tileDescFont,designDescs[i],r.Width-2);
                UiDraw.DrawTextCentered(g,tileDescFont,th.Muted,desc,cx,DesignTileTop+DesignTileH+29);
                if(focusId=="tile:"+i)UiDraw.DrawRound(g,new RectangleF(r.X-3,r.Y-3,r.Width+6,r.Height+44),2,th.Accent,1f);
            }
            // Rail placement cards: Detached (separate top-left card) / Docked
            // (joined to the list) / No rail. The wording describes attachment
            // to the list, not size; stored keys keep the legacy names.
            PaintSectionLabel(g,th,"RAIL",RailSectionY,ContentX,LeftW);
            int railMode=draft.RailMode;
            string[] railNames=UiStyle.RailModeNames;
            string[] railDescs={"Separate top-left","Joined to the list","Hidden from list"};
            for(int i=0;i<UiStyle.RailModeCount;i++){
                var r=RailChoiceRect(i);
                bool sel=railMode==i, hov=hoverId=="railmode:"+i;
                UiDraw.FillRound(g,r,2f,hov?Color.FromArgb(250,250,250):Color.FromArgb(255,255,255));
                UiDraw.DrawRound(g,r,2f,sel?th.Accent:th.Edge,sel?1.5f:1f);
                DrawRailChoiceDiagram(g,th,r,i,sel);
                float tx=r.X+52f, avail=Math.Max(30,r.Right-tx-22f);
                UiDraw.DrawText(g,smallBoldFont,sel?th.Ink:th.Muted,UiDraw.Fit(g,smallBoldFont,railNames[i],avail),tx,r.Y+r.Height/2f-6f);
                UiDraw.DrawText(g,smallFont,th.Muted,UiDraw.Fit(g,smallFont,railDescs[i],avail),tx,r.Y+r.Height/2f+9f);
                if(sel)DrawBadge(g,new PointF(r.Right-13,r.Y+12),6,th.Accent,Color.FromArgb(255,255,255));
                if(focusId=="railmode:"+i)UiDraw.DrawRound(g,new RectangleF(r.X-3,r.Y-3,r.Width+6,r.Height+6),2,th.Accent,1f);
            }
            // Preview layout cards
            PaintSectionLabel(g,th,"PREVIEW LAYOUT",LayoutSectionY,ContentX,LeftW);
            for(int i=0;i<3;i++){
                var r=LayoutCardRect(i);
                bool sel=draft.Layout==i, hov=hoverId=="layout:"+i;
                using(var bg=new SolidBrush(hov?Color.FromArgb(250,250,250):Color.FromArgb(255,255,255)))g.FillRectangle(bg,r);
                UiDraw.DrawRound(g,r,2f,sel?th.Accent:th.Edge,sel?1.5f:1f);
                DrawLayoutDiagram(g,th,r,i,sel);
                var label=UiDraw.Fit(g,smallBoldFont,UiStyle.LayoutNames[i],r.Width-12);
                UiDraw.DrawTextCentered(g,smallBoldFont,sel?th.Ink:th.Muted,label,r.X+r.Width/2f,r.Y+LayoutCardH-11);
                if(focusId=="layout:"+i)UiDraw.DrawRound(g,new RectangleF(r.X-3,r.Y-3,r.Width+6,r.Height+6),2,th.Accent,1f);
            }
            // Palette swatches: 7 built-in accents plus user custom palettes.
            PaintSectionLabel(g,th,"PALETTE",AccentSectionY,ContentX,LeftW);
            for(int i=0;i<UiStyle.AccentCount;i++){
                float cx=SwatchCenterX(i);
                bool sel=draft.Accent==i, hov=hoverId=="accent:"+i;
                var circle=new RectangleF(cx-SwatchSize/2f,AccentCircleTop,SwatchSize,SwatchSize);
                if(i==UiStyle.AccentFollowGrasshopper){
                    // Follow GH2 swatch: light GH2 paper grey with a blue half-dial
                    // matching the edited Appearance design (no gold or teal wedge).
                    using(var paper=new SolidBrush(Color.FromArgb(222,226,230)))g.FillEllipse(paper,circle);
                    using(var blue=new SolidBrush(Color.FromArgb(UiStyle.AccentColor(UiStyle.AccentBlue))))g.FillPie(blue,circle,-30,180);
                }else{
                    using(var brush=new SolidBrush(Color.FromArgb(UiStyle.AccentColor(i))))g.FillEllipse(brush,circle);
                }
                using(var pen=new Pen(UiDraw.Alpha(th.Ink,70),1f))g.DrawEllipse(pen,circle);
                if(sel){
                    using(var pen=new Pen(th.Accent,2f))g.DrawEllipse(pen,new RectangleF(cx-17,AccentCircleTop-4,34,34));
                    DrawBadge(g,new PointF(cx+11,AccentCircleTop+22),6,th.Accent,Color.FromArgb(255,255,255));
                }else if(hov){
                    using(var pen=new Pen(th.Rule,2f))g.DrawEllipse(pen,new RectangleF(cx-17,AccentCircleTop-4,34,34));
                }
                var fitted=UiDraw.Fit(g,captionFont,UiStyle.AccentNames[i],SwatchStep-4);
                UiDraw.DrawTextCentered(g,captionFont,sel?th.Ink:th.Muted,fitted,cx,AccentCircleTop+SwatchSize+14);
                if(focusId=="accent:"+i)UiDraw.DrawRound(g,SwatchHitRect(i),2,th.Accent,1f);
            }
            // Custom palettes: saved swatches plus New / Duplicate / Edit actions.
            PaintSectionLabel(g,th,"CUSTOM PALETTES",CustomCaptionY,ContentX,LeftW);
            if(draft.Palettes.Count==0){
                UiDraw.DrawText(g,smallFont,th.Muted,"No custom palettes yet \u2014 use + New or Duplicate.",ContentX,CustomCircleTop+11);
            }else{
                for(int i=0;i<draft.Palettes.Count;i++){
                    var p=draft.Palettes[i];
                    float cx=CustomCenterX(i), top=CustomCircleY(i);
                    bool sel=draft.Accent==UiStyle.AccentCount+i, hov=hoverId=="custom:"+i;
                    var circle=new RectangleF(cx-SwatchSize/2f,top,SwatchSize,SwatchSize);
                    using(var b=new SolidBrush(Color.FromArgb(p.Paper)))g.FillEllipse(b,circle);
                    using(var b=new SolidBrush(Color.FromArgb(p.Highlight)))g.FillPie(b,circle,90,180);
                    using(var b=new SolidBrush(Color.FromArgb(p.Ink)))g.FillEllipse(b,cx-4,top+SwatchSize/2f-4,8,8);
                    using(var pen=new Pen(UiDraw.Mix(Color.FromArgb(p.Ink),Color.FromArgb(p.Paper),0.55),1f))g.DrawEllipse(pen,circle);
                    if(sel){
                        using(var pen=new Pen(th.Accent,2f))g.DrawEllipse(pen,new RectangleF(cx-17,top-4,34,34));
                        DrawBadge(g,new PointF(cx+11,top+22),6,th.Accent,Color.FromArgb(255,255,255));
                    }else if(hov){
                        using(var pen=new Pen(th.Rule,2f))g.DrawEllipse(pen,new RectangleF(cx-17,top-4,34,34));
                    }
                    var fitted=UiDraw.Fit(g,captionFont,p.Name??"",SwatchStep-4);
                    UiDraw.DrawTextCentered(g,captionFont,sel?th.Ink:th.Muted,fitted,cx,top+SwatchSize+14);
                    if(focusId=="custom:"+i)UiDraw.DrawRound(g,CustomTileRect(i),2,th.Accent,1f);
                }
            }
            bool customSelected=SelectedCustomIndex>=0 && SelectedCustomIndex<draft.Palettes.Count;
            float paletteButtonsY=CustomButtonsY;
            DrawPaletteAction(g,th,"+ New",NewPaletteRect,paletteButtonsY,th.Accent,true,"newPalette");
            DrawPaletteAction(g,th,"Duplicate",DupPaletteRect,paletteButtonsY,th.Ink,true,"dupPalette");
            DrawPaletteAction(g,th,"Edit",EditPaletteRect,paletteButtonsY,customSelected?th.Ink:th.Muted,customSelected,"editPalette");
            DrawPaletteAction(g,th,"Remove",RemovePaletteRect,paletteButtonsY,customSelected?th.Ink:th.Muted,customSelected,"removePalette");
            // Live preview panel
            PaintPreviewPanel(g,th);
        }

        /// <summary>Paints one small minimal text action in the palette section (+ New / Duplicate / Edit).</summary>
        void DrawPaletteAction(Graphics g,PaletteTheme th,string label,RectangleF rect,float centerY,Color color,bool enabled,string id)
        {
            if(hoverId==id && enabled)UiDraw.DrawRound(g,rect,2,Color.FromArgb(250,250,250),1f);
            UiDraw.DrawTextCentered(g,id=="newPalette"?buttonBoldFont:buttonFont,enabled?color:th.Muted,label,rect.X+rect.Width/2f,centerY);
            if(id=="newPalette" && enabled){
                float tw=buttonBoldFont.MeasureString(label).Width;
                using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,rect.X+rect.Width/2f-tw/2f,centerY+10,rect.X+rect.Width/2f+tw/2f,centerY+10);
            }
            if(focusId==id)UiDraw.DrawRound(g,rect,2,th.Accent,1f);
        }

        /// <summary>
        /// Paints the tiny schematic of one design inside its Appearance tile.
        /// All three designs show an empty search field at the bottom of the
        /// card (a blue underline for Minimal, a rounded outline for Grasshopper
        /// and Soft). Grasshopper uses grey strips with a blue selected row,
        /// Minimal a blue left bar, and Soft a solid light-blue capsule with a
        /// cool grey-blue hover pill; no fake thumbnails or query text appear.
        /// </summary>
        void DrawMiniDesign(Graphics g,RectangleF r,int design,int accentIndex,PaletteTheme outer)
        {
            var t=new PaletteTheme(UiStyle.LayoutDetailed,design,accentIndex,CustomFor(accentIndex));
            float radius=Math.Min(t.CardRadius,8f);
            UiDraw.FillRound(g,r,radius,t.Paper);
            UiDraw.DrawRound(g,r,radius,t.Edge,1f);
            float x=r.X+8, w=Math.Max(20,r.Width-16);
            if(!t.Grasshopper)using(var bar=new SolidBrush(t.TitleInk))UiDraw.FillRound(g,new RectangleF(x,r.Y+8,Math.Min(26,w*0.34f),3.5f),1.5f,bar);
            // Bottom search field: native Grasshopper shows a full-width flat
            // white search bar with no fillet/outline; Minimal draws its accent
            // underline and Soft keeps the small rounded outlined field.
            if(t.Grasshopper){
                var strip=new RectangleF(r.X+1,r.Bottom-15,Math.Max(10,r.Width-2),11);
                using(var b=new SolidBrush(t.SearchFill))g.FillRectangle(b,strip);
                using(var b=new SolidBrush(t.Magnifier))g.FillEllipse(b,strip.X+5,strip.Y+3.5f,3.5f,3.5f);
            }else if(t.SearchUnderline){
                using(var pen=new Pen(t.SearchBorder,2f))g.DrawLine(pen,x+0.5f,r.Bottom-4,x+w+0.5f,r.Bottom-4);
            }else{
                var search=new RectangleF(x,r.Bottom-15,w,11);
                // The tile schematic keeps the small 2 px search-box fillet shown
                // in the approved Appearance design even though Soft's real
                // bottom search field now uses a much larger near-capsule radius.
                UiDraw.FillRound(g,search,2f,t.SearchFill);
                UiDraw.DrawRound(g,search,2f,t.SearchBorder,0.5f);
            }
            float rowY=t.Grasshopper?r.Y+7:r.Y+34;
            for(int i=0;i<3;i++){
                var row=new RectangleF(x,rowY,w,9);
                if(i==0){
                    if(t.SelectedFilled){
                        // Soft's default capsule is a solid blue fill with no
                        // outline; accent/custom palettes may still use a gradient
                        // or border, so only paint those when they differ.
                        float rr=Math.Min(t.RowRadius,4.5f);
                        if(t.SelectionTop.ToArgb()==t.SelectionBottom.ToArgb())UiDraw.FillRound(g,row,rr,t.SelectionTop);
                        else UiDraw.FillGradientRound(g,row,rr,t.SelectionTop,t.SelectionBottom);
                        if(t.SoftStyle && t.SelectionBorder.A>8)UiDraw.DrawRound(g,row,rr,t.SelectionBorder,1f);
                    }else{
                        using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,row.X-2,row.Y+1,2.5f,7);
                    }
                }else if(i==1){
                    UiDraw.FillRound(g,row,Math.Min(t.RowRadius,4.5f),t.HoverFill);
                }
                float nameW=w*(i==0?0.50f:i==1?0.42f:0.46f);
                using(var b=new SolidBrush(i==0?t.SelectionInk:(i==1?t.HoverInk:t.Ink)))
                    UiDraw.FillRound(g,new RectangleF(x+4,row.Y+3,nameW,3),1.5f,b);
                using(var b=new SolidBrush(i==0?t.SelectionMuted:t.Muted))
                    UiDraw.FillRound(g,new RectangleF(x+w-16,row.Y+3,12,3),1.5f,b);
                rowY+=12.5f;
            }
        }

        /// <summary>Paints the mini diagram inside one preview-layout card.</summary>
        static void DrawLayoutDiagram(Graphics g,PaletteTheme th,RectangleF r,int index,bool selected)
        {
            float dx=r.X+8, dy=r.Y+7, dw=Math.Max(20,r.Width-16), dh=22;
            var line=selected?th.Ink:th.Muted;
            var fill=Color.FromArgb(241,243,245);
            if(index==2){
                UiDraw.FillRound(g,new RectangleF(dx+dw*.15f,dy,dw*.7f,dh),1f,fill);
                UiDraw.DrawRound(g,new RectangleF(dx+dw*.15f,dy,dw*.7f,dh),1f,line,1f);
            }else if(index==0){
                // Detailed layout: narrow list + separate floating preview card.
                float w1=dw*0.58f, w2=dw*0.33f;
                var a=new RectangleF(dx,dy,w1,dh);
                var b=new RectangleF(dx+dw-w2,dy,w2,dh);
                UiDraw.FillRound(g,a,1f,fill);UiDraw.DrawRound(g,a,1f,line,1f);
                UiDraw.FillRound(g,b,1f,fill);UiDraw.DrawRound(g,b,1f,line,1f);
            }else{
                // Sidebar layouts: one card split into list and preview pane.
                var all=new RectangleF(dx,dy,dw,dh);
                float split=index==1?0.64f:0.56f;
                var left=new RectangleF(dx,dy,dw*split-0.5f,dh);
                UiDraw.FillRound(g,left,1f,fill);
                UiDraw.DrawRound(g,all,1f,line,1f);
                using(var pen=new Pen(line,1f))g.DrawLine(pen,dx+dw*split,dy+1,dx+dw*split,dy+dh-1);
            }
        }

        /// <summary>
        /// Draws a tiny list card with the rail on its LEFT: a gap-separated card
        /// for Floating, a flush strip for Sticking, or no rail for No rail.
        /// </summary>
        static void DrawRailChoiceDiagram(Graphics g,PaletteTheme th,RectangleF r,int mode,bool selected)
        {
            var listMini=new RectangleF(r.X+20f,r.Y+10f,24f,24f);
            UiDraw.FillRound(g,listMini,2f,th.Paper);
            UiDraw.DrawRound(g,listMini,2f,th.Edge,1f);
            // Short tonal bars inside the list card keep the diagram unmistakably a list.
            using(var b=new SolidBrush(UiDraw.Mix(th.Paper,th.Ink,0.16f))){
                UiDraw.FillRound(g,new RectangleF(listMini.X+4f,listMini.Y+7f,12f,2f),1f,b);
                UiDraw.FillRound(g,new RectangleF(listMini.X+4f,listMini.Y+13f,9f,2f),1f,b);
            }
            if(mode==UiStyle.RailNone)return;
            Color railColor=selected?th.Accent:th.Muted;
            if(mode==UiStyle.RailFloating){
                // Detached: compact card at the top-left with a visible gap.
                var rail=new RectangleF(listMini.X-3f-6f,listMini.Y,6f,12f);
                UiDraw.FillRound(g,rail,2f,railColor);
            }else{
                // Attached: flush strip spanning the list card's full height.
                var rail=new RectangleF(listMini.X-6f,listMini.Y,6f,24f);
                using(var path=UiDraw.RoundRect(new RectangleF(rail.X,rail.Y,rail.Width+2f,rail.Height),2f)){
                    using(var fill=new SolidBrush(railColor))g.FillPath(fill,path);
                }
            }
        }

        /// <summary>Paints a small circular badge with a check mark.</summary>
        static void DrawBadge(Graphics g,PointF c,float radius,Color fill,Color check)
        {
            using(var b=new SolidBrush(fill))g.FillEllipse(b,c.X-radius,c.Y-radius,radius*2,radius*2);
            using(var pen=new Pen(check,2f)){
                g.DrawLine(pen,c.X-radius*0.45f,c.Y,c.X-radius*0.1f,c.Y+radius*0.35f);
                g.DrawLine(pen,c.X-radius*0.1f,c.Y+radius*0.35f,c.X+radius*0.5f,c.Y-radius*0.35f);
            }
        }

        /// <summary>Paints the live-preview panel with a minimised popup of the draft choices.</summary>
        void PaintPreviewPanel(Graphics g,PaletteTheme th)
        {
            float pw=240f;
            float px=ContentX+ContentW-pw;
            float panelTop=PadTop+70;
            float bottom=Height-FooterH-20;
            float ph=Math.Max(200,bottom-panelTop);
            var panel=new RectangleF(px,panelTop,pw,ph);
            UiDraw.FillRound(g,panel,2f,Color.FromArgb(255,255,255));
            UiDraw.DrawRound(g,panel,2f,th.Edge,1f);
            UiDraw.DrawSpaced(g,captionFont,th.Muted,"LIVE PREVIEW",px+14,panelTop+20,1.4f);
            const string sub="updates as you choose";
            float sw=smallFont.MeasureString(sub).Width;
            UiDraw.DrawText(g,smallFont,th.Muted,sub,panel.Right-14-sw,panelTop+20);
            var stage=new RectangleF(px+12,panelTop+34,pw-24,ph-46);
            UiDraw.FillRound(g,stage,2f,Color.FromArgb(247,247,245));
            g.SetClip(stage);
            DrawMiniPopup(g,stage);
            g.ResetClip();
        }

        /// <summary>
        /// Paints a scaled schematic of the popup with the draft design/layout/
        /// accent. Rows use neutral bars rather than fake component icons, and
        /// the preview frame is left empty rather than drawing fake previews.
        /// </summary>
        void DrawMiniPopup(Graphics g,RectangleF stage)
        {
            var mini=new PaletteTheme(draft.Layout,draft.Design,draft.Accent,CustomFor(draft.Accent));
            // No sidebar is the only layout without the preview card; no
            // separate ShowPreview state exists any more.
            bool sidebar=draft.Layout!=UiStyle.LayoutNoSidebar;
            bool compact=draft.Layout==UiStyle.LayoutPreviewOnly;
            float listW=mini.Grasshopper?254:UiStyle.ListWidth;
            float pvW=compact?UiStyle.CompactSidebarWidth:UiStyle.SidebarWidth;
            float gap=UiStyle.SidebarGap;
            float cardH=mini.Grasshopper?UiStyle.GhListHeight:UiStyle.CardHeight;
            float pvH=compact?UiStyle.CompactPreviewHeight:UiStyle.PreviewCardHeight;
            bool showRail=draft.ShowRail;
            int railMode=draft.RailMode;
            bool floating=railMode==UiStyle.RailFloating;
            float railW=MiniRailWidth(mini);
            // Rail always sits on the LEFT of the catalog. Docked is joined to
            // the list card (no gap, one shared silhouette); Detached is a
            // separate compact card at the top-left with the standard 8 px gap.
            float listX=!showRail?0f:(floating?railW+gap:railW);
            float blockW=showRail?listX+listW:listW;
            float totalW=sidebar?blockW+gap+pvW:blockW;
            float totalH=Math.Max(cardH,pvH+8);
            float scale=Math.Min((stage.Width-24)/totalW,(stage.Height-24)/totalH);
            float ox=stage.X+(stage.Width-totalW*scale)/2f, oy=stage.Y+(stage.Height-totalH*scale)/2f;
            g.SaveTransform();
            g.TranslateTransform(ox,oy);
            g.ScaleTransform(scale,scale);
            var listRect=new RectangleF(listX,0,listW,cardH);
            if(showRail && floating) DrawMiniCard(g,mini,MiniRailCardRect(mini,railW,cardH),true,mini.ListCardRadius);
            if(showRail && !floating) DrawMiniCard(g,mini,new RectangleF(0,0,blockW,cardH),false,mini.ListCardRadius);
            else DrawMiniCard(g,mini,listRect,false,mini.ListCardRadius);
            DrawMiniListContent(g,mini,listRect,mini.Grasshopper);
            if(showRail) DrawMiniRail(g,mini,railW,floating,listX,cardH);
            if(sidebar){
                var pvRect=new RectangleF(blockW+gap,0,pvW,pvH);
                DrawMiniCard(g,mini,pvRect,false,mini.CardRadius);
                DrawMiniPreviewContent(g,mini,pvRect,compact);
            }
            g.RestoreTransform();
        }

        /// <summary>Rail width used by the live preview, matching the real popup per design.</summary>
        static float MiniRailWidth(PaletteTheme t)=>t.Grasshopper?32f:t.SoftStyle?42f:34f;
        /// <summary>Compact detached top-left rail card bounds used only by the Detached preview.</summary>
        static RectangleF MiniRailCardRect(PaletteTheme t,float railW,float cardH)
        {
            float tab= t.Grasshopper?24f:t.SoftStyle?30f:28f;
            float h=8f*2+tab*2+4f;
            // Top-aligned with the list, matching the real Detached rail card.
            return new RectangleF(0,0,railW,h);
        }

        /// <summary>
        /// Draws the schematic rail symbols (star Favorites active, squares
        /// Groups idle) on the left of the preview list, using the selected
        /// design accent. Docked shares the list card; Detached sits in its
        /// own top-left card.
        /// </summary>
        static void DrawMiniRail(Graphics g,PaletteTheme t,float railW,bool floating,float listX,float cardH)
        {
            float tab=t.Grasshopper?24f:t.SoftStyle?30f:28f;
            const float pad=8f, gap=4f;
            float top=(floating?MiniRailCardRect(t,railW,cardH).Y:0f)+pad;
            if(!floating && !t.SoftStyle){
                // Thin inset divider where the docked strip meets the list.
                using(var pen=new Pen(t.Rule,1f))g.DrawLine(pen,listX-0.5f,8f,listX-0.5f,cardH-8f);
            }
            float bx=(railW-tab)/2f;
            for(int i=0;i<2;i++){
                var button=new RectangleF(bx,top+i*(tab+gap),tab,tab);
                bool sel=i==0; // Favorites active to show the accent/selection style
                Color ink;
                if(t.SoftStyle){
                    if(sel){
                        if(t.SelectionTop.ToArgb()==t.SelectionBottom.ToArgb())UiDraw.FillRound(g,button,tab/2f,t.SelectionTop);
                        else UiDraw.FillGradientRound(g,button,tab/2f,t.SelectionTop,t.SelectionBottom);
                        if(t.SelectionBorder.A>8)UiDraw.DrawRound(g,button,tab/2f,t.SelectionBorder,1f);
                        ink=t.SelectionInk;
                    }else ink=t.Muted;
                }else if(t.Grasshopper){
                    if(sel)UiDraw.FillGradientRound(g,button,2f,t.SelectionTop,t.SelectionBottom);
                    ink=sel?t.SelectionInk:t.Muted;
                }else{
                    if(sel){
                        using(var bar=new SolidBrush(t.SelectionBar.A>0?t.SelectionBar:t.Accent))
                            g.FillRectangle(bar,1f,button.Y+(tab-16f)/2f,2.5f,16f);
                    }
                    ink=sel?t.Ink:t.Muted;
                }
                DrawMiniRailGlyph(g,i,button.X+tab/2f,button.Y+tab/2f,tab,ink);
            }
        }

        /// <summary>Star (item 0) or overlapping squares (item 1) scaled to the icon box.</summary>
        static void DrawMiniRailGlyph(Graphics g,int item,float cx,float cy,float box,Color color)
        {
            if(item==0){
                using(var b=new SolidBrush(color)){
                    var pts=new PointF[10];
                    float outer=box*0.25f,inner=outer*0.45f;
                    // Star centroid sits slightly below the bounding-circle centre.
                    float oy=cy+box*0.018f;
                    for(int k=0;k<10;k++){
                        double a=(-90+k*36)*Math.PI/180,r=k%2==0?outer:inner;
                        pts[k]=new PointF(cx+(float)(Math.Cos(a)*r),oy+(float)(Math.Sin(a)*r));
                    }
                    g.FillPolygon(b,pts);
                }
            }else{
                // Two overlapping rounded squares forming the Groups glyph.
                using(var b=new SolidBrush(color)){
                    float s=box*0.30f,off=s*0.133f,rad=s*0.22f;
                    UiDraw.FillRound(g,new RectangleF(cx-off,cy-s+off,s,s),rad,b);
                    UiDraw.FillRound(g,new RectangleF(cx-s+off,cy-off,s,s),rad,b);
                }
            }
        }

        /// <summary>Paints a mini card surface using the supplied radius, the design's shadow and light border.</summary>
        static void DrawMiniCard(Graphics g,PaletteTheme t,RectangleF r,bool floating,float radius)
        {
            if(t.HasShadow)UiDraw.Shadow(g,r,radius,t.ShadowDepth*(floating?1.05f:1f),t.ShadowAlpha,t.ShadowColor);
            using(var path=UiDraw.RoundRect(r,radius)){
                using(var fill=new SolidBrush(t.Paper))g.FillPath(fill,path);
                using(var pen=new Pen(t.Edge,1f))g.DrawPath(pen,path);
            }
        }

        /// <summary>
        /// Paints the schematic list contents used by the live-preview popup
        /// (bars only, no fake thumbnails). Every design places the search field
        /// at the bottom: Grasshopper's native-style field, Minimal's underline
        /// or Soft's near-capsule outlined field. Minimal shows 9 tighter rows
        /// and Soft 8 rows starting lower; neither paints a status line.
        /// </summary>
        static void DrawMiniListContent(Graphics g,PaletteTheme t,RectangleF rect,bool nativeStyle)
        {
            float listW=rect.Width, listH=rect.Height;
            // Picture the list at its real x (right of the rail when visible)
            // so the preview geometry matches the popup exactly.
            float ox=rect.X;
            // Match the real 0.2.20 row layouts: Minimal 9 x 31 px rows from
            // y=43, Soft 8 x 32 px rows from y=60, Grasshopper 12 x 25 from y=0.
            float listTop=nativeStyle?0:(t.Minimal?43:60);
            int rowH=nativeStyle?UiStyle.GhRowHeight:(t.Minimal?31:UiStyle.RowHeight);
            int rows=nativeStyle?12:(t.Minimal?9:UiStyle.VisibleRows);
            if(!nativeStyle){
                // Header bars only (WireSensei title + scope); the search field
                // is painted at the bottom; no status line is drawn any more.
                using(var b=new SolidBrush(t.TitleInk))UiDraw.FillRound(g,new RectangleF(ox+12,15,58,7),2f,b);
                using(var b=new SolidBrush(UiDraw.Mix(t.Muted,t.Paper,0.35f)))UiDraw.FillRound(g,new RectangleF(ox+listW-12-42,16,42,5),2f,b);
            }
            float listHeight=rows*rowH;
            g.SetClip(new RectangleF(ox,listTop,listW,listHeight));
            if(nativeStyle){
                for(int j=0;j<rows;j++){
                    float y=listTop+j*rowH;
                    var row=new RectangleF(ox+4,y,listW-8,rowH-1);
                    if(j==0){
                        if(t.SelectedFilled)UiDraw.FillGradientRound(g,row,2f,t.SelectionTop,t.SelectionBottom);
                        else using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,row.X,y+4,3,rowH-9);
                    }else if(j==1){
                        UiDraw.FillRound(g,row,2f,t.HoverFill);
                    }else if((j&1)==1){
                        UiDraw.FillRound(g,row,2f,UiDraw.Mix(t.Paper,t.Ink,0.055));
                    }
                    using(var b=new SolidBrush(j==0?t.SelectionInk:j==1?t.HoverInk:t.Ink))
                        UiDraw.FillRound(g,new RectangleF(ox+12,y+rowH/2f-3f,86+(j%3)*14,5),2f,b);
                }
            }else{
                // Minimal has no hairline separators now; Soft never had them.
                // Soft rows are inset to x=7 (width 266) like the real popup.
                float rowX=ox+(t.SoftStyle?7f:6f);
                float rw=t.SoftStyle?listW-14f:(listW-6-(t.Minimal?10:8));
                float barX=ox+(t.SoftStyle?13f:12f);
                float catX=ox+(t.SoftStyle?listW-33f:listW-34f);
                for(int j=0;j<rows;j++){
                    float y=listTop+j*rowH;
                    var row=new RectangleF(rowX,y+1,rw,rowH-2);
                    if(j==0){
                        if(t.SelectedFilled){
                            // Solid default Soft capsule versus gradient accent/custom fills.
                            if(t.SelectionTop.ToArgb()==t.SelectionBottom.ToArgb())UiDraw.FillRound(g,row,t.RowRadius,t.SelectionTop);
                            else UiDraw.FillGradientRound(g,row,t.RowRadius,t.SelectionTop,t.SelectionBottom);
                            if(t.SoftStyle && t.SelectionBorder.A>8)UiDraw.DrawRound(g,row,t.RowRadius,t.SelectionBorder,1f);
                        }else{
                            using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,ox,y+(rowH-14)/2f,3f,14f);
                        }
                    }else if(j==1){
                        if(t.Minimal){
                            using(var f=new SolidBrush(t.HoverFill))g.FillRectangle(f,ox,y,listW,rowH);
                        }else{
                            UiDraw.FillRound(g,row,t.RowRadius,t.HoverFill);
                        }
                    }
                    using(var b=new SolidBrush(j==0?t.SelectionInk:j==1?t.HoverInk:t.Ink))
                        UiDraw.FillRound(g,new RectangleF(barX,y+rowH/2f-3f,86+(j%3)*14,6),2f,b);
                    using(var b=new SolidBrush(j==0?t.SelectionMuted:t.Muted))
                        UiDraw.FillRound(g,new RectangleF(catX,y+rowH/2f-2.5f,24,5),2f,b);
                }
            }
            g.ResetClip();
            if(nativeStyle){
                // Native GH2 bottom search bar: full-width flat white strip
                // (no outline/fillet), clipped to the card silhouette.
                var search=new RectangleF(ox,listH-26,listW,26);
                var cardClip=new RectangleF(ox,0,listW,listH);
                using(var clip=UiDraw.RoundRect(cardClip,t.ListCardRadius)){
                    g.SetClip(clip);
                    using(var fill=new SolidBrush(t.SearchFill))g.FillRectangle(fill,search);
                }
                g.ResetClip();
                float gy=search.Y+search.Height/2f;
                using(var pen=new Pen(t.Magnifier,1.7f)){
                    g.DrawEllipse(pen,search.X+8,gy-4.5f,8,8);
                    g.DrawLine(pen,search.X+15,gy+1.5f,search.X+18,gy+4.5f);
                }
                UiDraw.DrawText(g,queryFont,t.SearchInk,"divide",search.X+24,gy);
            }else{
                // No status line any more: the bottom search field sits under
                // the row block. Minimal is an underline; Soft is a white
                // near-capsule (radius 14) with the thin blue outline. The live
                // preview schematic keeps its illustrative "divide" query.
                var search=new RectangleF(ox+12,listH-12-34,listW-24,34);
                if(t.SearchUnderline){
                    using(var pen=new Pen(t.SearchBorder,t.SearchBorderWidth))g.DrawLine(pen,search.X,search.Bottom-1,search.Right,search.Bottom-1);
                }else{
                    UiDraw.FillRound(g,search,t.SearchRadius,t.SearchFill);
                    UiDraw.DrawRound(g,search,t.SearchRadius,t.SearchBorder,t.SearchBorderWidth);
                }
                float gx=ox+25, gy=search.Y+search.Height/2f;
                using(var pen=new Pen(t.Magnifier,1.7f)){
                    g.DrawEllipse(pen,gx-5f,gy-5.5f,9f,9f);
                    g.DrawLine(pen,gx+2.2f,gy+2.4f,gx+5.8f,gy+6f);
                }
                UiDraw.DrawText(g,queryFont,t.SearchInk,"divide",ox+40,gy);
            }
        }

        /// <summary>Paints the schematic preview card/pane contents: title bars, empty frame and description bars.</summary>
        static void DrawMiniPreviewContent(Graphics g,PaletteTheme t,RectangleF pane,bool compactPane)
        {
            if(compactPane){
                UiDraw.DrawRound(g,new RectangleF(pane.X+18,pane.Y+pane.Height/2-12,pane.Width-36,24),3,t.Muted,2);
                return;
            }
            float pad=10;
            float x=pane.X+pad, w=Math.Max(20,pane.Width-2*pad), top=pane.Y+pad;
            using(var b=new SolidBrush(t.TitleInk))UiDraw.FillRound(g,new RectangleF(x,top+6,Math.Min(86,w*0.55f),7),2f,b);
            using(var b=new SolidBrush(t.SubInk))UiDraw.FillRound(g,new RectangleF(x,top+21,Math.Min(52,w*0.36f),5),2f,b);
            float frameH=compactPane?88:112;
            var frame=new RectangleF(x,top+36,w,frameH);
            UiDraw.FillRound(g,frame,t.FrameRadius,t.FrameFill);
            UiDraw.DrawRound(g,frame,t.FrameRadius,t.FrameBorder,1f);
            // empty frame: no fake preview art; just two faint placeholder lines
            using(var b=new SolidBrush(UiDraw.Alpha(t.Muted,70))){
                UiDraw.FillRound(g,new RectangleF(frame.X+frame.Width/2f-22,frame.Y+frame.Height/2f-6,44,4),2f,b);
                UiDraw.FillRound(g,new RectangleF(frame.X+frame.Width/2f-15,frame.Y+frame.Height/2f+3,30,4),2f,b);
            }
            float dy=frame.Bottom+12;
            using(var b=new SolidBrush(UiDraw.Alpha(t.Muted,120))){
                UiDraw.FillRound(g,new RectangleF(x,dy,Math.Min(w*0.86f,w-4),5),2f,b);
                UiDraw.FillRound(g,new RectangleF(x,dy+10,Math.Min(w*0.70f,w-4),5),2f,b);
                if(!compactPane)UiDraw.FillRound(g,new RectangleF(x,dy+20,Math.Min(w*0.42f,w-4),5),2f,b);
            }
        }

        /// <summary>Paints the Favorites &amp; Groups tab: library sub-tabs, list and Add/Remove actions.</summary>
        void PaintLibrary(Graphics g,PaletteTheme th)
        {
            PaintHeading(g,th,"Favorites & Groups","Save favorite components and reusable groups from your canvas selection.");
            PaintSectionLabel(g,th,"LIBRARY",PadTop+72,ContentX,ContentW);
            string[] tabs={"Favorites","Groups"};
            for(int i=0;i<2;i++){
                var r=LibraryTabRect(i);bool sel=libraryTab==i,hov=hoverId=="libtab:"+i;
                if(hov)UiDraw.FillRound(g,new RectangleF(r.X+16,r.Y+1,r.Width-32,r.Height-2),2f,Color.FromArgb(250,250,250));
                string label=tabs[i]+" ("+(i==0?draft.Favorites.Count:draft.Groups.Count)+")";
                var font=sel?buttonBoldFont:buttonFont;
                float cx=r.X+r.Width/2f,cy=r.Y+r.Height/2f;
                float tw=font.MeasureString(label).Width;
                UiDraw.DrawTextCentered(g,font,sel?th.Ink:th.Muted,label,cx,cy-2);
                if(sel)using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,cx-tw/2f-3,cy+11,cx+tw/2f+3,cy+11);
                if(focusId=="libtab:"+i)UiDraw.DrawRound(g,new RectangleF(r.X-2,r.Y-1,r.Width+4,r.Height+4),2,th.Accent,1f);
            }
            var list=LibraryListRect;
            UiDraw.FillRound(g,list,3f,Color.FromArgb(255,255,255));
            UiDraw.DrawRound(g,list,3f,th.Edge,1f);
            var items=LibraryItems();
            int rows=LibraryVisibleRows();bool scroll=items.Count>rows;
            using(var clip=UiDraw.RoundRect(new RectangleF(list.X+1,list.Y+1,list.Width-2,list.Height-2),2.5f)){
                g.SetClip(clip);
                if(items.Count==0){
                    string empty=libraryTab==0
                        ?"No favorites yet — select components on the canvas, then click + Add from selection."
                        :"No groups yet — select components on the canvas, then click + Add from selection.";
                    var lines=UiDraw.WrapLines(g,smallFont,empty,Math.Min(list.Width-80,520));
                    float ly=list.Y+list.Height/2f-(lines.Count-1)*8f;
                    foreach(var line in lines){UiDraw.DrawTextCentered(g,smallFont,th.Muted,line,list.X+list.Width/2f,ly);ly+=16;}
                }else{
                    for(int slot=0;slot<rows;slot++){
                        int index=libraryScroll+slot;if(index>=items.Count)break;
                        float y=list.Y+4+slot*36;bool sel=index==librarySelected;
                        if(sel){
                            using(var bg=new SolidBrush(UiDraw.Mix(th.Paper,th.Accent,0.10f)))g.FillRectangle(bg,list.X+1,y,list.Width-2,34);
                            using(var bar=new SolidBrush(th.Accent))g.FillRectangle(bar,list.X+1,y,2.5f,34);
                        }
                        string name,detail;
                        if(libraryTab==0){var id=(Guid)items[index];name=Gh2Groups.FavoriteName(id);detail="";}
                        else{var group=(Gh2Group)items[index];name=group.Name;detail="@"+group.Alias;}
                        float right=list.Right-(scroll?14:10);
                        string fitted=UiDraw.Fit(g,sel?smallBoldFont:smallFont,name,Math.Max(60,right-list.X-20-(detail.Length>0?110:0)));
                        UiDraw.DrawText(g,sel?smallBoldFont:smallFont,th.Ink,fitted,list.X+14,y+17);
                        if(detail.Length>0){
                            string shown=UiDraw.Fit(g,smallFont,detail,110);
                            float dw=smallFont.MeasureString(shown).Width;
                            UiDraw.DrawText(g,smallFont,sel?th.Accent:th.Muted,shown,right-dw,y+17);
                        }
                        if(slot<rows-1 && index<items.Count-1)using(var rule=new Pen(th.Rule,1f))g.DrawLine(rule,list.X+12,y+35,list.Right-10,y+35);
                    }
                }
                g.ResetClip();
            }
            if(scroll && rows>0){
                float trackX=list.Right-7,trackTop=list.Y+8,trackH=Math.Max(20,list.Height-16);
                UiDraw.FillRound(g,new RectangleF(trackX,trackTop,3,trackH),1.5f,Color.FromArgb(237,240,242));
                float thumbH=Math.Max(20,trackH*rows/items.Count);
                float thumbY=trackTop+(trackH-thumbH)*(libraryScroll/(float)Math.Max(1,items.Count-rows));
                UiDraw.FillRound(g,new RectangleF(trackX,thumbY,3,thumbH),1.5f,th.Accent);
            }
            string addLabel="+ Add from selection";float addW=buttonBoldFont.MeasureString(addLabel).Width;
            bool addHover=hoverId=="libAdd";
            UiDraw.DrawText(g,buttonBoldFont,addHover?th.Accent:th.Ink,addLabel,ContentX,LibraryActionsY);
            using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,ContentX-2,LibraryActionsY+11,ContentX+addW+2,LibraryActionsY+11);
            if(focusId=="libAdd")UiDraw.DrawRound(g,new RectangleF(ContentX-6,LibraryActionsY-15,addW+12,30),2,th.Accent,1f);
            bool has=librarySelected>=0 && librarySelected<items.Count;
            float rx=ContentX+Math.Max(230,addW+40);
            string removeLabel=libraryTab==0?"Remove":"Delete group";
            UiDraw.DrawText(g,buttonFont,has?(hoverId=="libRemove"?th.Accent:th.Ink):th.Muted,removeLabel,rx,LibraryActionsY);
            if(focusId=="libRemove")UiDraw.DrawRound(g,new RectangleF(rx-6,LibraryActionsY-15,buttonFont.MeasureString(removeLabel).Width+12,30),2,th.Accent,1f);
            const string hint="Ctrl + Right-click a popup result toggles its favorite. Groups restore layout, settings and internal wires.";
            UiDraw.DrawText(g,smallFont,th.Muted,UiDraw.Fit(g,smallFont,hint,ContentW),ContentX,LibraryActionsY+26f);
        }

        /// <summary>Paints the footer actions in the Minimal style (text buttons, accent-underlined Save).</summary>
        void PaintFooter(Graphics g,PaletteTheme th,float w,float fy)
        {
            float y=fy+30;
            string[] ids={"reset","cancel","apply","save"};
            string[] labels={"Reset defaults","Cancel","Apply","Save"};
            bool[] focus=new bool[4];
            for(int i=0;i<4;i++){
                bool hov=hoverId==ids[i], foc=focusId==ids[i];
                Color color=ids[i]=="reset"?th.Muted:(ids[i]=="save"?th.Ink:th.Ink);
                if(ids[i]=="reset"){
                    UiDraw.DrawText(g,buttonFont,hov?th.Ink:th.Muted,labels[i],24,y);
                    if(foc)UiDraw.DrawRound(g,new RectangleF(20,y-14,labelWidth(g,labels[i])+8,28),2,th.Accent,1f);
                    continue;
                }
                float lw=buttonBoldFont.MeasureString(labels[i]).Width;
                float right=w-24;
                float x;
                if(ids[i]=="save")x=right-lw;
                else if(ids[i]=="apply")x=right-48-10-58+ (58-lw)/2f;
                else x=right-48-10-58-10-64+(64-lw)/2f;
                if(hov){
                    float bx=ids[i]=="save"?x-6:ids[i]=="apply"?right-48-10-58:x-8;
                    float bw=ids[i]=="save"?lw+12:ids[i]=="apply"?58:64;
                    using(var bg=new SolidBrush(Color.FromArgb(250,250,250)))UiDraw.FillRound(g,new RectangleF(bx,y-16,bw,32),2,bg);
                }
                UiDraw.DrawText(g,ids[i]=="save"?buttonBoldFont:buttonFont,color,labels[i],x,y);
                if(ids[i]=="save"){
                    using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,x-2,y+11,x+lw+2,y+11);
                }
                if(foc)UiDraw.DrawRound(g,new RectangleF(x-6,y-15,lw+12,30),2,th.Accent,1f);
            }
            if(focusId=="reset")UiDraw.DrawRound(g,new RectangleF(18,fy+15,132,30),2,th.Accent,1f);
        }

        /// <summary>Measures label width using the footer's regular button font.</summary>
        float labelWidth(Graphics g,string text)=>buttonFont.MeasureString(text).Width;
    }
}
