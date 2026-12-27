// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.Kernel;

namespace WireSensei
{
    /// <summary>
    /// Custom-painted GH1 Options interior matching the GH2 Minimal Options
    /// window: white sheet, 208 px rail with the real logo and General /
    /// Learning / Appearance tabs, letter-spaced captions, rectangular
    /// switches, text footer actions and the Appearance live preview. GH1
    /// has no preview pane, so the preview-layout cards are omitted and the
    /// live preview shows the list-only popup.
    /// </summary>
    internal sealed class OptionsView : Control
    {
        const float RailW=208f, FooterH=60f, PadX=36f, PadTop=26f, NavTop=94f, NavItemH=38f, RowH=78f;
        const float DesignTileH=112f, DesignTileGap=10f, SwatchSize=26f;

        readonly OptionsDialog dialog;
        readonly OptionsDraft draft;
        readonly Font brandFont=new Font("Segoe UI",12f,FontStyle.Bold);
        readonly Font brandSubFont=new Font("Segoe UI",8f,FontStyle.Bold);
        readonly Font navFont=new Font("Segoe UI",10.5f,FontStyle.Regular);
        readonly Font navBoldFont=new Font("Segoe UI",10.5f,FontStyle.Bold);
        readonly Font h1Font=new Font("Segoe UI",20f,FontStyle.Bold);
        readonly Font subFont=new Font("Segoe UI",10f,FontStyle.Regular);
        readonly Font sectionFont=new Font("Segoe UI",8.5f,FontStyle.Bold);
        readonly Font rowTitleFont=new Font("Segoe UI",11f,FontStyle.Bold);
        readonly Font rowDescFont=new Font("Segoe UI",9.5f,FontStyle.Regular);
        readonly Font captionFont=new Font("Segoe UI",8f,FontStyle.Bold);
        readonly Font buttonFont=new Font("Segoe UI",10f,FontStyle.Regular);
        readonly Font buttonBoldFont=new Font("Segoe UI",10f,FontStyle.Bold);
        readonly Font numFont=new Font("Segoe UI",22f,FontStyle.Bold);
        readonly Font statLabelFont=new Font("Segoe UI",8f,FontStyle.Bold);
        readonly Font tileNameFont=new Font("Segoe UI",9.5f,FontStyle.Bold);
        readonly Font tileDescFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Font smallFont=new Font("Segoe UI",8.5f,FontStyle.Regular);
        readonly Font smallBoldFont=new Font("Segoe UI",8.5f,FontStyle.Bold);
        readonly Font queryFont=new Font("Segoe UI",10f,FontStyle.Regular);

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
        string error="";
        bool recordingShortcut;
        string shortcutMessage="";
        int firstRecordTab;
        int learningDefinitions,learningUses,learningEligible;
        bool learningLoaded;
        /// <summary>Favorites &amp; Groups tab state: 0 Favorites, 1 Groups; selected row and scroll offset.</summary>
        int libraryTab,librarySelected=-1,libraryScroll;
        bool disposed;

        /// <summary>True while the shortcut row is capturing the next key chord.</summary>
        internal bool RecordingShortcut=>recordingShortcut;

        /// <summary>Builds the drawable interior for the dialog and its draft model.</summary>
        internal OptionsView(OptionsDialog dialog,OptionsDraft draft)
        {
            this.dialog=dialog;
            this.draft=draft;
            TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            BackColor=Color.White;
            MouseMove+=(s,e)=>{
                var hit=FindHit(e.Location);
                string next=hit?.Id;
                if(next!=hoverId){hoverId=next;Cursor=hit!=null?Cursors.Hand:Cursors.Default;Invalidate();}
            };
            MouseLeave+=(s,e)=>{if(hoverId!=null){hoverId=null;Cursor=Cursors.Default;Invalidate();}};
            MouseDown+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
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
        }

        /// <summary>Releases fonts with the view.</summary>
        protected override void Dispose(bool disposing)
        {
            if(disposing && !disposed){
                disposed=true;
                brandFont.Dispose();brandSubFont.Dispose();navFont.Dispose();navBoldFont.Dispose();h1Font.Dispose();subFont.Dispose();
                sectionFont.Dispose();rowTitleFont.Dispose();rowDescFont.Dispose();captionFont.Dispose();buttonFont.Dispose();
                buttonBoldFont.Dispose();numFont.Dispose();statLabelFont.Dispose();tileNameFont.Dispose();tileDescFont.Dispose();
                smallFont.Dispose();smallBoldFont.Dispose();queryFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Shows an inline validation error and repaints.</summary>
        internal void SetError(string message){error=message??"";Invalidate();}
        /// <summary>Clears the inline validation error.</summary>
        internal void ClearError(){if(!string.IsNullOrEmpty(error)){error="";Invalidate();}}

        /// <summary>Number of rows that fit in the Favorites &amp; Groups list card.</summary>
        int LibraryVisibleRows()
        {
            float listTop=FirstRowY+40, actionsY=Height-FooterH-56, listBottom=actionsY-12;
            return Math.Max(1,(int)((listBottom-listTop-8)/36f));
        }

        /// <summary>Current Favorites or Groups rows for the library tab.</summary>
        System.Collections.IList LibraryItems()=>libraryTab==0?(System.Collections.IList)draft.Favorites:(System.Collections.IList)draft.Groups;

        /// <summary>Clamps library selection/scroll after switching sub-tabs or removing a row.</summary>
        void ClampLibrary()
        {
            int count=LibraryItems().Count;
            if(librarySelected>=count)librarySelected=count-1;
            if(librarySelected<0 && count>0)librarySelected=0;
            int max=Math.Max(0,count-LibraryVisibleRows());
            if(libraryScroll>max)libraryScroll=max;
            if(libraryScroll<0)libraryScroll=0;
        }

        /// <summary>Switches the library sub-tab and resets selection/scroll.</summary>
        void SelectLibraryTab(int tab)
        {
            libraryTab=Math.Max(0,Math.Min(1,tab));
            librarySelected=LibraryItems().Count>0?0:-1;
            libraryScroll=0;
            ClearError();
            Invalidate();
        }

        /// <summary>Adds the currently selected canvas components/parameters to draft Favorites.</summary>
        void AddFavoritesFromSelection()
        {
            var selected=Instances.ActiveCanvas?.Document?.SelectedObjects().Where(o=>o is IGH_Component || o is IGH_Param).ToList();
            if(selected==null || selected.Count==0){
                MessageBox.Show(dialog,"Select components or parameters on the Grasshopper canvas first.","WireSensei");
                return;
            }
            int added=0;
            foreach(var obj in selected){
                if(draft.Favorites.Any(p=>p.Id==obj.ComponentGuid))continue;
                draft.Favorites.Add(new Pin{Id=obj.ComponentGuid,Name=obj.Name,Scope="*"});
                added++;
            }
            if(added>0)librarySelected=draft.Favorites.Count-1;
            ClampLibrary();
            ClearError();
            Invalidate();
        }

        /// <summary>Opens the group naming dialog for the current canvas selection and stages it in the draft.</summary>
        void AddGroupFromSelection()
        {
            int before=draft.Groups.Count;
            Options.Edit(null,true,draft.Groups,dialog);
            if(draft.Groups.Count>before){
                librarySelected=draft.Groups.Count-1;
                ClampLibrary();
                ClearError();
                Invalidate();
            }
        }

        /// <summary>Removes the selected favorite/group from the draft only (saved on Apply/Save).</summary>
        void RemoveLibrarySelection()
        {
            var items=LibraryItems();
            if(librarySelected<0 || librarySelected>=items.Count)return;
            items.RemoveAt(librarySelected);
            ClampLibrary();
            if(items.Count==0)librarySelected=-1;
            ClearError();
            Invalidate();
        }

        /// <summary>Selects a tab, refreshes its hit regions and loads learning counters lazily.</summary>
        internal void SelectTab(int tab)
        {
            recordingShortcut=false;
            shortcutMessage="";
            Tab=Math.Max(0,Math.Min(3,tab));
            hoverId=null;focusId=null;
            if(Tab==1)RefreshLearningStats();
            if(Tab==3){ClampLibrary();ClearError();}
            RebuildHits();
            Invalidate();
        }

        /// <summary>Reads GH1 learning profile counters for the Learning tab summary tiles.</summary>
        void RefreshLearningStats()
        {
            try{
                var profile=LearningMenu.ProfileSnapshot();
                var scores=profile.Scores();
                learningDefinitions=profile.Documents.Count;
                learningUses=profile.Uses.Count;
                learningEligible=scores.Count(t=>t.Files>=2);
            }catch(Exception ex){
                Debug.WriteLine(ex);
                learningDefinitions=learningUses=learningEligible=0;
            }
            learningLoaded=true;
        }

        float ContentX=>RailW+PadX;
        float ContentW=>Math.Max(240,Width-RailW-2*PadX);
        float FirstRowY=>PadTop+86;
        /// <summary>Top of the third General row (Search shortcut; GH1 has no preview switches).</summary>
        float ShortcutRowY=>FirstRowY+2*RowH;
        /// <summary>Binding display/cycle field aligned to the right of the Search shortcut row.</summary>
        RectangleF ShortcutPillRect=>new RectangleF(ContentX+ContentW-248,ShortcutRowY+23,174,30);
        /// <summary>Record button beside the shortcut binding field.</summary>
        RectangleF ShortcutRecordRect=>new RectangleF(ContentX+ContentW-66,ShortcutRowY+23,66,30);
        /// <summary>Y position of the hint line below the General rows (Search shortcut is the last row).</summary>
        float ShortcutHintY=>FirstRowY+3*RowH+18;
        /// <summary>Top of the RAIL placement section in Appearance (below design tiles/captions).</summary>
        float RailSectionY=>DesignEnd+10f;
        float RailCardTop=>RailSectionY+14f;
        const float RailCardH=44f, RailCardGap=8f;
        /// <summary>Three equal cards for Detached / Docked / No rail under the Design tiles.</summary>
        float RailCardW=>Math.Max(84,(LeftW-2*RailCardGap)/3f);
        RectangleF RailChoiceRect(int i)=>new RectangleF(ContentX+i*(RailCardW+RailCardGap),RailCardTop,RailCardW,RailCardH);
        /// <summary>Library tab headers for Favorites / Groups.</summary>
        RectangleF LibraryTabRect(int i)=>new RectangleF(ContentX+i*138f,PadTop+84f,130f,30f);
        float LibraryListTop=>PadTop+126f;
        float LibraryActionsY=>Height-FooterH-56f;
        RectangleF LibraryListRect=>new RectangleF(ContentX,LibraryListTop,ContentW,Math.Max(60,LibraryActionsY-12f-LibraryListTop));
        RectangleF LibraryAddRect=>new RectangleF(ContentX-4f,LibraryActionsY-15f,170f,30f);
        RectangleF LibraryRemoveRect=>new RectangleF(ContentX+160f,LibraryActionsY-15f,90f,30f);
        float StatsTop=>FirstRowY+2*RowH+40f;
        float StatsNumY=>StatsTop+18f;
        float StatsLabelY=>StatsTop+46f;
        float StatsStatusY=>StatsTop+84f;
        float DesignTileTop=>PadTop+86;
        float LeftW=>Math.Max(200,ContentW-240-28);
        float DesignTileW=>Math.Max(60,(LeftW-2*DesignTileGap)/3f);
        float DesignEnd=>DesignTileTop+DesignTileH+38f;
        /// <summary>Palette/Palette section sits below the RAIL placement cards so captions never overlap.</summary>
        float AccentSectionY=>RailCardTop+RailCardH+20f;
        float AccentCircleTop=>AccentSectionY+16f;
        float SwatchStep=>Math.Min(64f,LeftW/UiStyle.AccentCount);
        float CustomCaptionY=>AccentCircleTop+SwatchSize+14f+18f;
        float CustomCircleTop=>AccentCircleTop+SwatchSize+14f+30f;
        int CustomCols=>Math.Max(1,(int)Math.Floor(LeftW/Math.Max(1f,SwatchStep)));
        int CustomRows=>draft.Styles.Count==0?0:(draft.Styles.Count+CustomCols-1)/CustomCols;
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

        RectangleF TileRect(int i)=>new RectangleF(ContentX+i*(DesignTileW+DesignTileGap),DesignTileTop,DesignTileW,DesignTileH);
        RectangleF SwatchHitRect(int i)=>new RectangleF(ContentX+i*SwatchStep-2,AccentCircleTop-10,SwatchStep,58);
        float SwatchCenterX(int i)=>ContentX+i*SwatchStep+SwatchStep/2f;

        /// <summary>
        /// Chrome theme for the GH1 Options window: always the white/grey
        /// Minimal sheet, with the selected accent (blue for Follow GH2,
        /// the chosen accent color or a custom palette's rendered Highlight).
        /// </summary>
        PopupTheme ChromeTheme()
        {
            var custom=CustomFor(draft.Accent);
            if(custom!=null){
                var rendered=custom.Render();
                var chrome=new Swatch{Name="Options chrome",Paper=Color.White.ToArgb(),Ink=Color.FromArgb(17,20,24).ToArgb(),Highlight=rendered.Highlight.ToArgb()};
                return new PopupTheme(UiStyle.DesignMinimal,UiStyle.AccentCount,chrome);
            }
            return new PopupTheme(UiStyle.DesignMinimal,Math.Max(0,Math.Min(UiStyle.AccentCount-1,draft.Accent)),null);
        }

        /// <summary>Returns the draft custom Swatch at an accent index, or null for built-ins.</summary>
        Swatch CustomFor(int accentIndex)
        {
            int index=accentIndex-UiStyle.AccentCount;
            return index>=0 && index<draft.Styles.Count?draft.Styles[index]:null;
        }

        /// <summary>Deletes the selected custom palette and returns to GH1's default Teal accent.</summary>
        void RemoveSelectedPalette()
        {
            int index=SelectedCustomIndex;
            if(index<0 || index>=draft.Styles.Count)return;
            draft.Styles.RemoveAt(index);
            draft.Accent=UiStyle.AccentTeal;
            Invalidate();
        }

        /// <summary>Opens the redesigned GH1 palette editor for a new (-1) or existing custom palette.</summary>
        void OpenPaletteEditor(int index)
        {
            bool isNew=index<0;
            Swatch source;
            if(isNew){
                var current=new PopupTheme(draft.Design,draft.Accent,CustomFor(draft.Accent));
                source=new Swatch{Name="Custom palette",Paper=current.Paper.ToArgb(),Ink=current.Ink.ToArgb(),Highlight=current.SelectionBottom.ToArgb()};
            }else{
                if(index>=draft.Styles.Count)return;
                source=OptionsDraft.Clone(draft.Styles[index]);
            }
            var editor=new PaletteEditorDialog(source,isNew,updated=>{
                if(isNew){
                    draft.Styles.Add(updated);
                    draft.Accent=UiStyle.AccentCount+draft.Styles.Count-1;
                }else{
                    draft.Styles[index]=updated;
                    draft.Accent=UiStyle.AccentCount+index;
                }
                ClearError();
                Invalidate();
            },name=>{
                for(int j=0;j<draft.Styles.Count;j++){
                    if(!isNew && j==index)continue;
                    if(string.Equals(draft.Styles[j].Name,name,StringComparison.OrdinalIgnoreCase))return true;
                }
                return false;
            });
            editor.Show(dialog);
        }

        /// <summary>Duplicates the current accent/custom palette as a new custom Swatch and selects it.</summary>
        void DuplicatePalette()
        {
            var current=new PopupTheme(draft.Design,draft.Accent,CustomFor(draft.Accent));
            var custom=CustomFor(draft.Accent);
            string baseName=custom!=null?custom.Name:UiStyle.AccentNames[Math.Max(0,Math.Min(UiStyle.AccentCount-1,draft.Accent))];
            string name=baseName+" copy";
            int n=2;
            while(draft.Styles.Exists(p=>p!=null && string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))name=baseName+" copy "+(n++);
            draft.Styles.Add(new Swatch{Name=name,Paper=current.Paper.ToArgb(),Ink=current.Ink.ToArgb(),Highlight=current.SelectionBottom.ToArgb()});
            draft.Accent=UiStyle.AccentCount+draft.Styles.Count-1;
            ClearError();
            Invalidate();
        }

        /// <summary>Rebuilds clickable regions for the current tab and window size.</summary>
        void RebuildHits()
        {
            hits.Clear();
            focusOrder.Clear();
            float w=Width,h=Height;
            if(w<50 || h<50)return;
            for(int i=0;i<4;i++){
                int index=i;
                AddHit("nav:"+i,new RectangleF(0,NavTop+i*NavItemH,RailW-1,NavItemH),()=>SelectTab(index));
            }
            if(Tab==0){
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
                AddHit("stats",new RectangleF(ContentX+ContentW-180,StatsStatusY-18,180,36),LearningMenu.ShowStatistics);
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
                for(int i=0;i<UiStyle.AccentCount;i++){
                    int index=i;
                    AddHit("accent:"+i,SwatchHitRect(index),()=>{draft.Accent=index;Invalidate();});
                }
                for(int i=0;i<draft.Styles.Count;i++){
                    int index=i;
                    AddHit("custom:"+i,CustomTileRect(index),()=>{draft.Accent=UiStyle.AccentCount+index;Invalidate();});
                }
                AddHit("newPalette",NewPaletteRect,()=>OpenPaletteEditor(-1));
                AddHit("dupPalette",DupPaletteRect,DuplicatePalette);
                AddHit("editPalette",EditPaletteRect,()=>{int si=SelectedCustomIndex;if(si>=0 && si<draft.Styles.Count)OpenPaletteEditor(si);});
                AddHit("removePalette",RemovePaletteRect,RemoveSelectedPalette);
            }else{
                for(int i=0;i<2;i++){
                    int index=i;
                    AddHit("libtab:"+i,LibraryTabRect(i),()=>SelectLibraryTab(index));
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
            AddHit("apply",new RectangleF(right-saveW-gap-applyW,fy+14,applyW,32),()=>dialog.Apply());
            AddHit("save",new RectangleF(right-saveW,fy+14,saveW,32),()=>{if(dialog.Apply())dialog.Close();});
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

        /// <summary>Handles Tab/Enter/Escape through the dialog-key path so they reach this custom view.</summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if(recordingShortcut || keyData==Keys.Tab || keyData==(Keys.Tab|Keys.Shift) ||
               keyData==Keys.Enter || keyData==Keys.Escape){
                HandleKey(new KeyEventArgs(keyData));
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        /// <summary>Routes ordinary key presses through the shared keyboard handler.</summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            HandleKey(e);
            if(!e.Handled)base.OnKeyDown(e);
        }

        /// <summary>Processes navigation, activation and shortcut recording keys for the view.</summary>
        void HandleKey(KeyEventArgs e)
        {
            if(recordingShortcut){HandleShortcutRecording(e);return;}
            if(e.KeyCode==Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;dialog.Close();return;}
            if(e.KeyData==Keys.Tab || e.KeyData==(Keys.Tab|Keys.Shift)){
                MoveFocus((e.Modifiers&Keys.Shift)!=0?-1:1);
                e.Handled=true;e.SuppressKeyPress=true;return;
            }
            if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){
                if(focusId!=null){
                    foreach(var hit in hits)if(hit.Id==focusId){try{hit.Activate();}catch(Exception ex){Debug.WriteLine(ex);}break;}
                    e.Handled=true;e.SuppressKeyPress=true;
                    Invalidate();
                }
            }
        }

        /// <summary>Flips one General-tab boolean in the draft.</summary>
        void ToggleGeneral(int index)
        {
            if(index==0)draft.Enabled=!draft.Enabled;
            else draft.SmartConnections=!draft.SmartConnections;
            ClearError();
            Invalidate();
        }

        /// <summary>Scrolls the Favorites/Groups list with the mouse wheel while that tab is active.</summary>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if(Tab==3){
                int count=LibraryItems().Count,rows=LibraryVisibleRows();
                if(count>rows){
                    int delta=e.Delta>0?-3:3;
                    libraryScroll=Math.Max(0,Math.Min(count-rows,libraryScroll+delta));
                    RebuildHits();Invalidate();
                    if(e is HandledMouseEventArgs handled)handled.Handled=true;
                }
                return;
            }
            base.OnMouseWheel(e);
        }

        /// <summary>Flips one Learning-tab boolean in the draft.</summary>
        void ToggleLearning(int index)
        {
            if(index==0)draft.StatisticalRanking=!draft.StatisticalRanking;
            else draft.ContinuousLearning=!draft.ContinuousLearning;
            Invalidate();
        }

        /// <summary>Cycles the fixed shortcut choices (Tab Tab, three Ctrl presets, Off).</summary>
        void CycleShortcut()
        {
            CancelShortcutRecording();
            draft.Shortcut=Options.CycleShortcut(draft.Shortcut);
            if(draft.Shortcut!=5)draft.CustomKey=0;
            ClearError();
            Invalidate();
        }

        /// <summary>Starts capturing a custom GH1 search shortcut from the next key presses.</summary>
        void BeginRecordShortcut()
        {
            recordingShortcut=true;
            firstRecordTab=0;
            focusId="recordShortcut";
            shortcutMessage="Press Ctrl + a letter or digit, F1–F24 (except F4), or Tab twice. Esc cancels.";
            ClearError();
            Invalidate();
        }

        /// <summary>Cancels shortcut capture and restores the normal General hint.</summary>
        void CancelShortcutRecording()
        {
            recordingShortcut=false;
            firstRecordTab=0;
            shortcutMessage="";
            Invalidate();
        }

        /// <summary>
        /// Captures one key chord for the GH1 search shortcut while recording.
        /// Double Tab uses a 450 ms window; Ctrl plus a letter/digit (optionally
        /// with Shift) and F1–F24 except F4 follow GH1's established key rules.
        /// </summary>
        void HandleShortcutRecording(KeyEventArgs e)
        {
            e.Handled=true;e.SuppressKeyPress=true;
            if(e.KeyCode==Keys.Escape){CancelShortcutRecording();return;}
            var keyCode=e.KeyCode;
            if(keyCode==Keys.ControlKey || keyCode==Keys.ShiftKey || keyCode==Keys.Menu ||
               keyCode==Keys.LControlKey || keyCode==Keys.RControlKey || keyCode==Keys.LShiftKey ||
               keyCode==Keys.RShiftKey || keyCode==Keys.LMenu || keyCode==Keys.RMenu)return;
            if(keyCode==Keys.Tab){
                if((e.Modifiers&(Keys.Control|Keys.Alt|Keys.Shift))!=0)return;
                int now=Environment.TickCount;
                if(firstRecordTab!=0 && unchecked((uint)(now-firstRecordTab))<=450){
                    draft.Shortcut=4;
                    draft.CustomKey=0;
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
            if(Options.Allowed(e.KeyData)){
                draft.Shortcut=5;
                draft.CustomKey=(int)e.KeyData;
                recordingShortcut=false;
                shortcutMessage="";
                focusId="shortcutPill";
            }else{
                shortcutMessage="Not available. Use Ctrl + a letter or digit, F1–F24 (except F4), or Tab twice.";
            }
            Invalidate();
        }

        /// <summary>Paints the complete Options interior.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            RebuildHits();
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            var th=ChromeTheme();
            float w=Width,h=Height;
            g.Clear(th.Paper);

            // Left rail: real logo symbol beside the wordmark, tabs, version footer.
            using(var rulePen=new Pen(th.Rule,1f))g.DrawLine(rulePen,RailW,0,RailW,h-FooterH);
            float brandX=26;
            if(Branding.Symbol!=null){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(Branding.Symbol,new RectangleF(22,27,32,32));
                brandX=62;
            }
            Gh1Draw.Spaced(g,brandFont,th.Ink,"WIRESENSEI",brandX,42,2.0f);
            Gh1Draw.Spaced(g,brandSubFont,th.Muted,"GRASSHOPPER 1",brandX,62,1.6f);
            string[] tabNames={"General","Learning","Appearance","Favorites & Groups"};
            for(int i=0;i<4;i++){
                float y=NavTop+i*NavItemH;
                bool active=i==Tab, hov=hoverId=="nav:"+i;
                if(active)Gh1Draw.FillRound(g,new RectangleF(0,y+5,2.5f,NavItemH-10),0,th.Accent);
                else if(hov)Gh1Draw.FillRound(g,new RectangleF(0,y,RailW-1,NavItemH),0,Color.FromArgb(250,250,250));
                Gh1Draw.Text(g,active?navBoldFont:navFont,active?th.Ink:th.Muted,tabNames[i],26,y+NavItemH/2f);
                if(focusId=="nav:"+i)Gh1Draw.DrawRound(g,new RectangleF(8,y+3,RailW-17,NavItemH-6),2,th.Accent,1f);
            }
            float versionY=h-FooterH-18;
            Gh1Draw.Spaced(g,captionFont,th.Muted,"Version "+UiStyle.VersionLabel(typeof(Options).Assembly.GetName().Version),26,versionY,0.3f);

            if(Tab==0)PaintGeneral(g,th);
            else if(Tab==1)PaintLearning(g,th);
            else if(Tab==2)PaintAppearance(g,th);
            else PaintLibrary(g,th);

            // Footer bar: Reset defaults left, actions right.
            float fy=h-FooterH;
            using(var rulePen=new Pen(th.Rule,1f))g.DrawLine(rulePen,0,fy,w,fy);
            PaintFooter(g,th,w,fy);
        }

        /// <summary>Paints the heading pair shared by all tabs.</summary>
        void PaintHeading(Graphics g,PopupTheme th,string title,string subtitle)
        {
            Gh1Draw.Text(g,h1Font,th.Ink,title,ContentX,PadTop+12);
            Gh1Draw.Text(g,subFont,th.Muted,subtitle,ContentX,PadTop+38);
        }

        /// <summary>Paints a letter-spaced section caption followed by a hairline rule.</summary>
        void PaintSectionLabel(Graphics g,PopupTheme th,string label,float y,float x,float width)
        {
            Gh1Draw.Spaced(g,sectionFont,th.Muted,label,x,y,1.6f);
            float tw=Gh1Draw.SpacedWidth(g,sectionFont,label,1.6f);
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,x+tw+12,y,x+width,y);
        }

        /// <summary>Paints the General tab: Enabled, Smart connections and the Search shortcut row.</summary>
        void PaintGeneral(Graphics g,PopupTheme th)
        {
            PaintHeading(g,th,"General","How the popup and automatic wiring behave.");
            PaintSectionLabel(g,th,"POPUP",PadTop+72,ContentX,ContentW);
            string[] titles={"Enabled","Smart connections"};
            string[] descs={
                "Open component search when you drag from a socket and release on empty canvas.",
                "Add compatible wires automatically; off places new components without automatic wiring."
            };
            bool[] values={draft.Enabled,draft.SmartConnections};
            for(int i=0;i<2;i++)PaintSettingRow(g,th,FirstRowY+i*RowH,titles[i],descs[i],values[i],"row:"+i);
            PaintShortcutRow(g,th,ShortcutRowY);
            string hint=error.Length>0?error:(recordingShortcut?shortcutMessage:
                "The shortcut only opens search; it never wires or places on its own. Click the field to cycle presets, or Record to press your own.");
            Color hintColor=error.Length>0?Color.FromArgb(180,35,24):recordingShortcut?th.Accent:th.Muted;
            Gh1Draw.Text(g,smallFont,hintColor,Gh1Draw.Fit(g,smallFont,hint,ContentW),ContentX,ShortcutHintY);
        }

        /// <summary>Paints one setting row with title, wrapped description, switch and hairline rule.</summary>
        void PaintSettingRow(Graphics g,PopupTheme th,float y,string title,string desc,bool on,string id)
        {
            bool hov=hoverId==id;
            if(hov)Gh1Draw.FillRound(g,new RectangleF(ContentX,y,ContentW,RowH),0,Color.FromArgb(252,252,252));
            Gh1Draw.Text(g,rowTitleFont,th.Ink,title,ContentX,y+19);
            PaintSwitch(g,ContentX+ContentW-40,y+14,on,th.Ink,th.Accent);
            var lines=Gh1Draw.Wrap(g,rowDescFont,desc,ContentW-40-28);
            float ly=y+42;int drawn=0;
            foreach(var line in lines){
                if(drawn++>=2)break;
                Gh1Draw.Text(g,rowDescFont,th.Muted,line,ContentX,ly);
                ly+=17;
            }
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,ContentX,y+RowH,ContentX+ContentW,y+RowH);
            if(focusId==id)Gh1Draw.DrawRound(g,new RectangleF(ContentX-4,y+3,ContentW+8,RowH-6),2,th.Accent,1f);
        }

        /// <summary>Paints the Minimal rectangular switch (dark track with accent knob when on).</summary>
        static void PaintSwitch(Graphics g,float x,float y,bool on,Color ink,Color accent)
        {
            Gh1Draw.FillRound(g,new RectangleF(x,y,40,20),2f,on?ink:Color.FromArgb(217,221,225));
            if(on)Gh1Draw.FillRound(g,new RectangleF(x+22,y+2,16,16),1f,accent);
            else{
                Gh1Draw.FillRound(g,new RectangleF(x+2,y+2,16,16),1f,Color.White);
                Gh1Draw.DrawRound(g,new RectangleF(x+2,y+2,16,16),1f,Color.FromArgb(190,196,202),1f);
            }
        }

        /// <summary>
        /// Paints the Search shortcut row: title and explanation on the left,
        /// a clickable binding field that cycles presets, and a Record button
        /// for custom keys.
        /// </summary>
        void PaintShortcutRow(Graphics g,PopupTheme th,float y)
        {
            bool rowHover=hoverId=="shortcutRow" || hoverId=="shortcutPill" || hoverId=="recordShortcut";
            if(rowHover)Gh1Draw.FillRound(g,new RectangleF(ContentX,y,ContentW,RowH),0,Color.FromArgb(252,252,252));
            Gh1Draw.Text(g,rowTitleFont,th.Ink,"Search shortcut",ContentX,y+19);
            const string desc="Open component search from the canvas without dragging a wire, even on an empty canvas.";
            var lines=Gh1Draw.Wrap(g,rowDescFont,desc,Math.Max(120,ContentW-294));
            float ly=y+42;int drawn=0;
            foreach(var line in lines){
                if(drawn++>=2)break;
                Gh1Draw.Text(g,rowDescFont,th.Muted,line,ContentX,ly);
                ly+=17;
            }
            using(var pen=new Pen(th.Rule,1f))g.DrawLine(pen,ContentX,y+RowH,ContentX+ContentW,y+RowH);

            var pill=ShortcutPillRect;
            bool pillHover=hoverId=="shortcutPill";
            Color pillFill=recordingShortcut?th.Highlight:pillHover?Color.FromArgb(250,250,250):Color.White;
            Gh1Draw.FillRound(g,pill,2f,pillFill);
            Gh1Draw.DrawRound(g,pill,2f,recordingShortcut||focusId=="shortcutPill"?th.Accent:th.Edge,recordingShortcut?1.5f:1f);
            string binding=recordingShortcut?"Press keys…":Options.ShortcutDisplay(draft.Shortcut,draft.CustomKey);
            Gh1Draw.TextCentered(g,smallBoldFont,th.Ink,Gh1Draw.Fit(g,smallBoldFont,binding,pill.Width-14),pill.X+pill.Width/2f,pill.Y+pill.Height/2f);

            var rec=ShortcutRecordRect;
            bool recHover=hoverId=="recordShortcut";
            if(recHover){
                Gh1Draw.FillRound(g,rec,2f,Color.FromArgb(250,250,250));
                Gh1Draw.DrawRound(g,rec,2f,th.Accent,1f);
            }else if(focusId=="recordShortcut")Gh1Draw.DrawRound(g,rec,2f,th.Accent,1f);
            string recText=recordingShortcut?"Cancel":"Record";
            float tw=Gh1Draw.Measure(g,buttonBoldFont,recText);
            Gh1Draw.TextCentered(g,buttonBoldFont,recordingShortcut?th.Accent:th.Ink,recText,rec.X+rec.Width/2f,rec.Y+rec.Height/2f);
            if(!recordingShortcut){
                using(var pen=new Pen(recHover?th.Accent:th.Rule,1.5f))
                    g.DrawLine(pen,rec.X+rec.Width/2f-tw/2f,rec.Y+rec.Height-3,rec.X+rec.Width/2f+tw/2f,rec.Y+rec.Height-3);
            }
        }

        /// <summary>Paints the Learning tab (switches, local GH1 profile counters and status chips).</summary>
        void PaintLearning(Graphics g,PopupTheme th)
        {
            PaintHeading(g,th,"Learning","Local history makes suggestions better for the sockets you use most.");
            PaintSectionLabel(g,th,"LEARNING",PadTop+72,ContentX,ContentW);
            PaintSettingRow(g,th,FirstRowY,"Statistical learning","Use saved local history to rank suggestions for the same socket.",draft.StatisticalRanking,"row:0");
            PaintSettingRow(g,th,FirstRowY+RowH,"Continuous learning","Remember new wires that stay connected for two seconds.",draft.ContinuousLearning,"row:1");
            PaintSectionLabel(g,th,"YOUR LOCAL PROFILE",FirstRowY+2*RowH+16,ContentX,ContentW);
            if(!learningLoaded)RefreshLearningStats();
            string[] numbers={learningDefinitions.ToString(),learningUses.ToString(),learningEligible.ToString()};
            string[] labels={"DEFINITIONS","RECORDED WIRES","ELIGIBLE DIRECTIONS"};
            float colW=Math.Min(180,ContentW/3f);
            for(int i=0;i<3;i++){
                float cx=ContentX+i*colW;
                Gh1Draw.Text(g,numFont,th.Accent,numbers[i],cx,StatsNumY);
                Gh1Draw.Spaced(g,statLabelFont,th.Muted,labels[i],cx,StatsLabelY,1.2f);
            }
            float sx=ContentX;
            DrawStatus(g,th,ref sx,StatsStatusY,draft.ContinuousLearning,"RECORDING ON","RECORDING OFF");
            DrawStatus(g,th,ref sx,StatsStatusY,draft.StatisticalRanking,"RANKING ON","RANKING OFF");
            const string link="View statistics…";
            float lw=Gh1Draw.Measure(g,buttonBoldFont,link);
            float lx=ContentX+ContentW-lw;
            bool hov=hoverId=="stats";
            Gh1Draw.Text(g,buttonBoldFont,hov?th.Accent:th.Ink,link,lx,StatsStatusY);
            using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,lx,StatsStatusY+11,lx+lw,StatsStatusY+11);
            if(focusId=="stats")Gh1Draw.DrawRound(g,new RectangleF(lx-4,StatsStatusY-14,lw+8,30),2,th.Accent,1f);
        }

        /// <summary>Paints one status caption with a leading state dot and advances the cursor.</summary>
        void DrawStatus(Graphics g,PopupTheme th,ref float x,float y,bool on,string onText,string offText)
        {
            using(var dot=new SolidBrush(on?th.Accent:th.Muted))g.FillEllipse(dot,x,y-4,7,7);
            string text=on?onText:offText;
            Gh1Draw.Spaced(g,captionFont,on?th.Ink:th.Muted,text,x+14,y,1.2f);
            x+=14+Gh1Draw.SpacedWidth(g,captionFont,text,1.2f)+28;
        }

        /// <summary>Paints the Appearance tab: design tiles, accent swatches, custom palettes and live preview.</summary>
        void PaintAppearance(Graphics g,PopupTheme th)
        {
            PaintHeading(g,th,"Appearance","Choose how the search popup looks and which accent it uses.");
            PaintSectionLabel(g,th,"DESIGN",PadTop+72,ContentX,LeftW);
            string[] designNames=UiStyle.DesignNames;
            string[] designDescs={"Compact","Editorial · hairlines","Tonal · rounded"};
            for(int i=0;i<3;i++){
                var r=TileRect(i);
                bool sel=draft.Design==i, hov=hoverId=="tile:"+i;
                Gh1Draw.FillRound(g,r,0,hov?Color.FromArgb(250,250,250):Color.White);
                Gh1Draw.DrawRound(g,r,2f,sel?th.Accent:th.Edge,sel?1.5f:1f);
                DrawMiniDesign(g,new RectangleF(r.X+9,r.Y+9,r.Width-18,r.Height-18),i,draft.Accent);
                if(sel)DrawBadge(g,new PointF(r.Right-11,r.Y+11),7,th.Accent,Color.White);
                float cx=r.X+r.Width/2f;
                Gh1Draw.TextCentered(g,tileNameFont,th.Ink,designNames[i],cx,DesignTileTop+DesignTileH+13);
                var desc=Gh1Draw.Fit(g,tileDescFont,designDescs[i],r.Width-2);
                Gh1Draw.TextCentered(g,tileDescFont,th.Muted,desc,cx,DesignTileTop+DesignTileH+29);
                if(focusId=="tile:"+i)Gh1Draw.DrawRound(g,new RectangleF(r.X-3,r.Y-3,r.Width+6,r.Height+44),2,th.Accent,1f);
            }

            // Rail placement cards (Detached / Docked / No rail) between Design and Palette.
            PaintSectionLabel(g,th,"RAIL",RailSectionY,ContentX,LeftW);
            int railMode=draft.RailMode;
            string[] railNames=UiStyle.RailModeNames;
            string[] railDescs={"Separate top-left","Joined to the list","Hidden from list"};
            for(int i=0;i<UiStyle.RailModeCount;i++){
                var r=RailChoiceRect(i);
                bool sel=railMode==i, hov=hoverId=="railmode:"+i;
                Gh1Draw.FillRound(g,r,2f,hov?Color.FromArgb(250,250,250):Color.White);
                Gh1Draw.DrawRound(g,r,2f,sel?th.Accent:th.Edge,sel?1.5f:1f);
                DrawRailChoiceDiagram(g,th,r,i,sel);
                float tx=r.X+52f, avail=Math.Max(30,r.Right-tx-22f);
                Gh1Draw.Text(g,smallBoldFont,sel?th.Ink:th.Muted,Gh1Draw.Fit(g,smallBoldFont,railNames[i],avail),tx,r.Y+r.Height/2f-6f);
                Gh1Draw.Text(g,smallFont,th.Muted,Gh1Draw.Fit(g,smallFont,railDescs[i],avail),tx,r.Y+r.Height/2f+9f);
                if(sel)DrawBadge(g,new PointF(r.Right-13,r.Y+12),6,th.Accent,Color.White);
                if(focusId=="railmode:"+i)Gh1Draw.DrawRound(g,new RectangleF(r.X-3,r.Y-3,r.Width+6,r.Height+6),2,th.Accent,1f);
            }

            // Palette swatches: 7 built-in accents followed by user custom Swatches.
            PaintSectionLabel(g,th,"PALETTE",AccentSectionY,ContentX,LeftW);
            for(int i=0;i<UiStyle.AccentCount;i++){
                float cx=SwatchCenterX(i);
                bool sel=draft.Accent==i, hov=hoverId=="accent:"+i;
                var circle=new RectangleF(cx-SwatchSize/2f,AccentCircleTop,SwatchSize,SwatchSize);
                if(i==UiStyle.AccentFollowGrasshopper){
                    using(var paper=new SolidBrush(Color.FromArgb(222,226,230)))g.FillEllipse(paper,circle);
                    using(var blue=new SolidBrush(Color.FromArgb(UiStyle.AccentColor(UiStyle.AccentBlue))))g.FillPie(blue,circle.X,circle.Y,circle.Width,circle.Height,-30,180);
                }else using(var brush=new SolidBrush(Color.FromArgb(UiStyle.AccentColor(i))))g.FillEllipse(brush,circle);
                using(var pen=new Pen(Gh1Draw.Alpha(th.Ink,70),1f))g.DrawEllipse(pen,circle);
                if(sel){
                    using(var pen=new Pen(th.Accent,2f))g.DrawEllipse(pen,new RectangleF(cx-17,AccentCircleTop-4,34,34));
                    DrawBadge(g,new PointF(cx+11,AccentCircleTop+22),6,th.Accent,Color.White);
                }else if(hov){
                    using(var pen=new Pen(th.Rule,2f))g.DrawEllipse(pen,new RectangleF(cx-17,AccentCircleTop-4,34,34));
                }
                var fitted=Gh1Draw.Fit(g,captionFont,UiStyle.AccentNames[i],SwatchStep-4);
                Gh1Draw.TextCentered(g,captionFont,sel?th.Ink:th.Muted,fitted,cx,AccentCircleTop+SwatchSize+14);
                if(focusId=="accent:"+i)Gh1Draw.DrawRound(g,SwatchHitRect(i),2,th.Accent,1f);
            }
            PaintSectionLabel(g,th,"CUSTOM PALETTES",CustomCaptionY,ContentX,LeftW);
            if(draft.Styles.Count==0){
                Gh1Draw.Text(g,smallFont,th.Muted,"No custom palettes yet — use + New or Duplicate.",ContentX,CustomCircleTop+11);
            }else{
                for(int i=0;i<draft.Styles.Count;i++){
                    var p=draft.Styles[i];
                    float cx=CustomCenterX(i), top=CustomCircleY(i);
                    bool sel=draft.Accent==UiStyle.AccentCount+i, hov=hoverId=="custom:"+i;
                    var circle=new RectangleF(cx-SwatchSize/2f,top,SwatchSize,SwatchSize);
                    var rendered=p.Render();
                    using(var b=new SolidBrush(rendered.Paper))g.FillEllipse(b,circle);
                    using(var b=new SolidBrush(rendered.Highlight))g.FillPie(b,circle.X,circle.Y,circle.Width,circle.Height,90,180);
                    using(var b=new SolidBrush(rendered.Ink))g.FillEllipse(b,cx-4,top+SwatchSize/2f-4,8,8);
                    using(var pen=new Pen(Gh1Draw.Mix(rendered.Ink,rendered.Paper,0.55),1f))g.DrawEllipse(pen,circle);
                    if(sel){
                        using(var pen=new Pen(th.Accent,2f))g.DrawEllipse(pen,new RectangleF(cx-17,top-4,34,34));
                        DrawBadge(g,new PointF(cx+11,top+22),6,th.Accent,Color.White);
                    }else if(hov){
                        using(var pen=new Pen(th.Rule,2f))g.DrawEllipse(pen,new RectangleF(cx-17,top-4,34,34));
                    }
                    var fitted=Gh1Draw.Fit(g,captionFont,p.Name??"",SwatchStep-4);
                    Gh1Draw.TextCentered(g,captionFont,sel?th.Ink:th.Muted,fitted,cx,top+SwatchSize+14);
                    if(focusId=="custom:"+i)Gh1Draw.DrawRound(g,CustomTileRect(i),2,th.Accent,1f);
                }
            }
            bool customSelected=SelectedCustomIndex>=0 && SelectedCustomIndex<draft.Styles.Count;
            DrawPaletteAction(g,th,"+ New",NewPaletteRect,CustomButtonsY,th.Accent,true,"newPalette");
            DrawPaletteAction(g,th,"Duplicate",DupPaletteRect,CustomButtonsY,th.Ink,true,"dupPalette");
            DrawPaletteAction(g,th,"Edit",EditPaletteRect,CustomButtonsY,customSelected?th.Ink:th.Muted,customSelected,"editPalette");
            DrawPaletteAction(g,th,"Remove",RemovePaletteRect,CustomButtonsY,customSelected?th.Ink:th.Muted,customSelected,"removePalette");
            PaintPreviewPanel(g,th);
        }

        /// <summary>Paints one small minimal text action in the palette section (+ New / Duplicate / Edit / Remove).</summary>
        void DrawPaletteAction(Graphics g,PopupTheme th,string label,RectangleF rect,float centerY,Color color,bool enabled,string id)
        {
            if(hoverId==id && enabled)Gh1Draw.DrawRound(g,rect,2,Color.FromArgb(250,250,250),1f);
            Gh1Draw.TextCentered(g,id=="newPalette"?buttonBoldFont:buttonFont,enabled?color:th.Muted,label,rect.X+rect.Width/2f,centerY);
            if(id=="newPalette" && enabled){
                float tw=Gh1Draw.Measure(g,buttonBoldFont,label);
                using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,rect.X+rect.Width/2f-tw/2f,centerY+10,rect.X+rect.Width/2f+tw/2f,centerY+10);
            }
            if(focusId==id)Gh1Draw.DrawRound(g,rect,2,th.Accent,1f);
        }

        /// <summary>Paints the tiny schematic of one design inside its Appearance tile (no fake thumbnails).</summary>
        void DrawMiniDesign(Graphics g,RectangleF r,int design,int accentIndex)
        {
            var t=new PopupTheme(design,accentIndex,CustomFor(accentIndex));
            float radius=Math.Min(t.ListCardRadius,8f);
            Gh1Draw.FillRound(g,r,radius,t.Paper);
            Gh1Draw.DrawRound(g,r,radius,t.Edge,1f);
            float x=r.X+8,w=Math.Max(20,r.Width-16);
            if(!t.Grasshopper)Gh1Draw.FillRound(g,new RectangleF(x,r.Y+8,Math.Min(26,w*0.34f),3.5f),1.5f,t.Ink);
            if(t.Grasshopper){
                // Native GH2 bottom strip: full-width flat white bar, no fillet/outline.
                var strip=new RectangleF(r.X+1,r.Bottom-15,Math.Max(10,r.Width-2),11);
                using(var b=new SolidBrush(t.SearchFill))g.FillRectangle(b,strip);
                using(var b=new SolidBrush(t.Magnifier))g.FillEllipse(b,strip.X+5,strip.Y+3.5f,3.5f,3.5f);
            }else if(t.SearchUnderline){
                using(var pen=new Pen(t.SearchBorder,2f))g.DrawLine(pen,x+0.5f,r.Bottom-4,x+w+0.5f,r.Bottom-4);
            }else{
                var search=new RectangleF(x,r.Bottom-15,w,11);
                Gh1Draw.FillRound(g,search,2f,t.SearchFill);
                Gh1Draw.DrawRound(g,search,2f,t.SearchBorder,0.5f);
            }
            float rowY=t.Grasshopper?r.Y+7:r.Y+34;
            for(int i=0;i<3;i++){
                var row=new RectangleF(x,rowY,w,9);
                if(i==0){
                    if(t.SelectedFilled){
                        float rr=Math.Min(t.RowRadius,4.5f);
                        Gh1Draw.FillGradientRound(g,row,rr,t.SelectionTop,t.SelectionBottom);
                        if(t.SoftStyle && t.SelectionBorder.A>8)Gh1Draw.DrawRound(g,row,rr,t.SelectionBorder,1f);
                    }else using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,row.X-2,row.Y+1,2.5f,7);
                }else if(i==1){
                    Gh1Draw.FillRound(g,row,Math.Min(t.RowRadius,4.5f),t.HoverFill);
                }
                float nameW=w*(i==0?0.50f:i==1?0.42f:0.46f);
                Gh1Draw.FillRound(g,new RectangleF(x+4,row.Y+3,nameW,3),1.5f,i==0?t.SelectionInk:i==1?t.HoverInk:t.Ink);
                Gh1Draw.FillRound(g,new RectangleF(x+w-16,row.Y+3,12,3),1.5f,i==0?t.SelectionMuted:t.Muted);
                rowY+=12.5f;
            }
        }

        /// <summary>
        /// Draws a tiny list card with the rail on its LEFT: a gap-separated card
        /// at the top-left for Detached, a flush strip for Docked, or no rail for No rail.
        /// </summary>
        static void DrawRailChoiceDiagram(Graphics g,PopupTheme th,RectangleF r,int mode,bool selected)
        {
            var listMini=new RectangleF(r.X+20f,r.Y+10f,24f,24f);
            Gh1Draw.FillRound(g,listMini,2f,th.Paper);
            Gh1Draw.DrawRound(g,listMini,2f,th.Edge,1f);
            // Short tonal bars inside the list card keep the diagram unmistakably a list.
            Color bar=Gh1Draw.Mix(th.Paper,th.Ink,0.16);
            Gh1Draw.FillRound(g,new RectangleF(listMini.X+4f,listMini.Y+7f,12f,2f),1f,bar);
            Gh1Draw.FillRound(g,new RectangleF(listMini.X+4f,listMini.Y+13f,9f,2f),1f,bar);
            if(mode==UiStyle.RailNone)return;
            Color railColor=selected?th.Accent:th.Muted;
            if(mode==UiStyle.RailFloating){
                // Detached: compact card at the top-left with a visible gap.
                var rail=new RectangleF(listMini.X-3f-6f,listMini.Y,6f,12f);
                Gh1Draw.FillRound(g,rail,2f,railColor);
            }else{
                // Attached: flush strip spanning the list card's full height.
                var rail=new RectangleF(listMini.X-6f,listMini.Y,8f,24f);
                Gh1Draw.FillRound(g,rail,2f,railColor);
            }
        }

        /// <summary>Paints a small circular badge with a check mark on the selected tile/swatch.</summary>
        static void DrawBadge(Graphics g,PointF c,float radius,Color fill,Color check)
        {
            using(var b=new SolidBrush(fill))g.FillEllipse(b,c.X-radius,c.Y-radius,radius*2,radius*2);
            using(var pen=new Pen(check,2f)){
                g.DrawLine(pen,c.X-radius*0.45f,c.Y,c.X-radius*0.1f,c.Y+radius*0.35f);
                g.DrawLine(pen,c.X-radius*0.1f,c.Y+radius*0.35f,c.X+radius*0.5f,c.Y-radius*0.35f);
            }
        }

        /// <summary>
        /// Paints the Favorites &amp; Groups tab: Favorites/Groups sub-tabs,
        /// a scrollable designed list of saved favorites or reusable groups,
        /// and + Add from selection / Remove actions applied to the draft.
        /// </summary>
        void PaintLibrary(Graphics g,PopupTheme th)
        {
            PaintHeading(g,th,"Favorites & Groups","Save favorite components and reusable groups from your canvas selection.");
            PaintSectionLabel(g,th,"LIBRARY",PadTop+72,ContentX,ContentW);
            string[] tabs={"Favorites","Groups"};
            for(int i=0;i<2;i++){
                var r=LibraryTabRect(i);bool sel=libraryTab==i,hov=hoverId=="libtab:"+i;
                if(hov)Gh1Draw.FillRound(g,new RectangleF(r.X+16,r.Y+1,r.Width-32,r.Height-2),2f,Color.FromArgb(250,250,250));
                string label=tabs[i]+" ("+(i==0?draft.Favorites.Count:draft.Groups.Count)+")";
                var font=sel?buttonBoldFont:buttonFont;
                Color ink=sel?th.Ink:th.Muted;
                float cx=r.X+r.Width/2f,cy=r.Y+r.Height/2f;
                float tw=Gh1Draw.Measure(g,font,label);
                Gh1Draw.TextCentered(g,font,ink,label,cx,cy-2);
                if(sel)using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,cx-tw/2f-3,cy+11,cx+tw/2f+3,cy+11);
                if(focusId=="libtab:"+i)Gh1Draw.DrawRound(g,new RectangleF(r.X-2,r.Y-1,r.Width+4,r.Height+4),2,th.Accent,1f);
            }
            var list=LibraryListRect;
            Gh1Draw.FillRound(g,list,3f,Color.White);
            Gh1Draw.DrawRound(g,list,3f,th.Edge,1f);
            var items=LibraryItems();
            int rows=LibraryVisibleRows();
            bool scroll=items.Count>rows;
            var inner=new RectangleF(list.X+1,list.Y+1,list.Width-2,list.Height-2);
            using(var clip=Gh1Draw.RoundRect(inner,2.5f)){
                g.SetClip(clip);
                if(items.Count==0){
                    string empty=libraryTab==0
                        ?"No favorites yet — select components on the canvas, then click + Add from selection."
                        :"No groups yet — select components on the canvas, then click + Add from selection.";
                    var lines=Gh1Draw.Wrap(g,smallFont,empty,Math.Min(inner.Width-80,520));
                    float ly=inner.Y+inner.Height/2f-(lines.Count-1)*8f;
                    foreach(var line in lines){Gh1Draw.TextCentered(g,smallFont,th.Muted,line,inner.X+inner.Width/2f,ly);ly+=16;}
                }else{
                    for(int slot=0;slot<rows;slot++){
                        int index=libraryScroll+slot;
                        if(index>=items.Count)break;
                        float y=inner.Y+4+slot*36;
                        bool sel=index==librarySelected;
                        if(sel){
                            using(var bg=new SolidBrush(Gh1Draw.Mix(th.Paper,th.Accent,0.10)))g.FillRectangle(bg,inner.X,y,inner.Width,34);
                            using(var bar=new SolidBrush(th.Accent))g.FillRectangle(bar,inner.X,y,2.5f,34);
                        }
                        string name;string detail;
                        if(libraryTab==0){
                            var pin=(Pin)items[index];name=pin.Name??"Component";detail="";
                            DrawSmallStar(g,inner.X+20,y+17,5.5f,sel?th.Accent:th.Muted);
                        }else{
                            var group=(Collection)items[index];name=group.Name??"Group";detail="@"+(group.Alias??"");
                            DrawSmallGroups(g,inner.X+20,y+17,sel?th.Accent:th.Muted);
                        }
                        float right=inner.Right-(scroll?14:10);
                        string fittedName=Gh1Draw.Fit(g,sel?smallBoldFont:smallFont,name,Math.Max(60,right-inner.X-44-(detail.Length>0?110:0)));
                        Gh1Draw.Text(g,sel?smallBoldFont:smallFont,th.Ink,fittedName,inner.X+36,y+17);
                        if(detail.Length>0)Gh1Draw.TextRight(g,smallFont,sel?th.Accent:th.Muted,Gh1Draw.Fit(g,smallFont,detail,110),right,y+17);
                        using(var rule=new Pen(th.Rule,1f))if(slot<rows-1 && index<items.Count-1)g.DrawLine(rule,inner.X+12,y+35,inner.Right-10,y+35);
                    }
                }
                g.ResetClip();
            }
            if(scroll && rows>0){
                float trackX=list.Right-7,trackTop=list.Y+8,trackH=Math.Max(20,list.Height-16);
                Gh1Draw.FillRound(g,new RectangleF(trackX,trackTop,3,trackH),1.5f,Color.FromArgb(237,240,242));
                float thumbH=Math.Max(20,trackH*rows/items.Count);
                float thumbY=trackTop+(trackH-thumbH)*(libraryScroll/(float)Math.Max(1,items.Count-rows));
                Gh1Draw.FillRound(g,new RectangleF(trackX,thumbY,3,thumbH),1.5f,th.Accent);
            }
            // Actions below the list, styled like the footer text buttons.
            bool addHover=hoverId=="libAdd";
            string addLabel="+ Add from selection";
            float addW=Gh1Draw.Measure(g,buttonBoldFont,addLabel);
            Gh1Draw.Text(g,buttonBoldFont,addHover?th.Accent:th.Ink,addLabel,ContentX,LibraryActionsY);
            using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,ContentX-2,LibraryActionsY+11,ContentX+addW+2,LibraryActionsY+11);
            if(focusId=="libAdd")Gh1Draw.DrawRound(g,new RectangleF(ContentX-6,LibraryActionsY-15,addW+12,30),2,th.Accent,1f);
            bool hasSelection=librarySelected>=0 && librarySelected<items.Count;
            bool removeHover=hoverId=="libRemove";
            string removeLabel=libraryTab==0?"Remove":"Delete group";
            float rx=ContentX+Math.Max(220,addW+40);
            Gh1Draw.Text(g,buttonFont,hasSelection?(removeHover?th.Accent:th.Ink):th.Muted,removeLabel,rx,LibraryActionsY);
            if(focusId=="libRemove")Gh1Draw.DrawRound(g,new RectangleF(rx-6,LibraryActionsY-15,Gh1Draw.Measure(g,buttonFont,removeLabel)+12,30),2,th.Accent,1f);
            const string hint="Ctrl + Right-click a popup result toggles its favorite. Groups restore layout, settings and internal wires.";
            Gh1Draw.Text(g,smallFont,th.Muted,Gh1Draw.Fit(g,smallFont,hint,ContentW),ContentX,LibraryActionsY+26f);
        }

        /// <summary>Tiny star glyph for Favorites rows.</summary>
        static void DrawSmallStar(Graphics g,float cx,float cy,float radius,Color color)
        {
            using(var path=new GraphicsPath()){
                for(int k=0;k<10;k++){
                    double a=(-90+k*36)*Math.PI/180,r=(k%2==0?radius:radius*0.45);
                    float x=cx+(float)(Math.Cos(a)*r),y=cy+(float)(Math.Sin(a)*r);
                    if(k==0)path.AddLine(x,y,x,y);else path.AddLine(x,y,x,y);
                }
                path.CloseFigure();using(var b=new SolidBrush(color))g.FillPath(b,path);
            }
        }

        /// <summary>Tiny overlapping-squares glyph for Groups rows.</summary>
        static void DrawSmallGroups(Graphics g,float cx,float cy,Color color)
        {
            using(var b=new SolidBrush(color)){
                using(var p1=Gh1Draw.RoundRect(new RectangleF(cx-1,cy-6,6.5f,6.5f),1.3f))g.FillPath(b,p1);
                using(var p2=Gh1Draw.RoundRect(new RectangleF(cx-5.5f,cy-0.5f,6.5f,6.5f),1.3f))g.FillPath(b,p2);
            }
        }

        /// <summary>Paints the right-hand LIVE PREVIEW panel showing the GH1 list-only popup schematic.</summary>
        void PaintPreviewPanel(Graphics g,PopupTheme th)
        {
            const float pw=240f;
            float px=ContentX+ContentW-pw;
            float panelTop=PadTop+70;
            float bottom=Height-FooterH-20;
            float ph=Math.Max(200,bottom-panelTop);
            var panel=new RectangleF(px,panelTop,pw,ph);
            Gh1Draw.FillRound(g,panel,2f,Color.White);
            Gh1Draw.DrawRound(g,panel,2f,th.Edge,1f);
            Gh1Draw.Spaced(g,captionFont,th.Muted,"LIVE PREVIEW",px+14,panelTop+20,1.4f);
            const string sub="updates as you choose";
            float sw=Gh1Draw.Measure(g,smallFont,sub);
            Gh1Draw.Text(g,smallFont,th.Muted,sub,panel.Right-14-sw,panelTop+20);
            var stage=new RectangleF(px+12,panelTop+34,pw-24,ph-46);
            Gh1Draw.FillRound(g,stage,2f,Color.FromArgb(247,247,245));
            g.SetClip(stage);
            DrawMiniPopup(g,stage);
            g.ResetClip();
        }

        /// <summary>
        /// Paints a scaled list-only schematic of the GH1 popup for the draft
        /// design/accent: the rail always sits on the LEFT (joined to the
        /// list for Docked, a detached top-left card for Detached, hidden for
        /// No rail) with symbol-only Favorites/Groups tabs.
        /// </summary>
        void DrawMiniPopup(Graphics g,RectangleF stage)
        {
            var mini=new PopupTheme(draft.Design,draft.Accent,CustomFor(draft.Accent));
            float listW=mini.Grasshopper?254:UiStyle.ListWidth;
            float cardH=mini.Grasshopper?UiStyle.GhListHeight:UiStyle.CardHeight;
            bool showRail=draft.ShowRail;
            bool floating=showRail && draft.RailMode==UiStyle.RailFloating;
            float railW=MiniRailWidth(mini);
            float listX=!showRail?0f:(floating?railW+UiStyle.SidebarGap:railW);
            float blockW=showRail?listX+listW:listW;
            float totalW=blockW;
            float scale=Math.Min((stage.Width-24)/totalW,(stage.Height-24)/cardH);
            float ox=stage.X+(stage.Width-totalW*scale)/2f, oy=stage.Y+(stage.Height-cardH*scale)/2f;
            var popupState=g.Save();
            g.TranslateTransform(ox,oy);
            g.ScaleTransform(scale,scale);
            var listRect=new RectangleF(listX,0,listW,cardH);
            if(floating)DrawMiniCard(g,mini,MiniRailCardRect(mini,railW,cardH),mini.ListCardRadius);
            // Docked shares one continuous card silhouette with the list.
            if(showRail && !floating)DrawMiniCard(g,mini,new RectangleF(0,0,blockW,cardH),mini.ListCardRadius);
            else DrawMiniCard(g,mini,listRect,mini.ListCardRadius);
            DrawMiniListContent(g,mini,listRect,mini.Grasshopper,queryFont);
            if(showRail)DrawMiniRail(g,mini,railW,floating,listX,cardH);
            g.Restore(popupState);
        }

        /// <summary>Rail width used by the GH1 live preview, matching the real left rail per design.</summary>
        static float MiniRailWidth(PopupTheme t)=>t.Grasshopper?32f:t.SoftStyle?42f:34f;
        /// <summary>Compact detached top-left rail card bounds used only by the Detached preview.</summary>
        static RectangleF MiniRailCardRect(PopupTheme t,float railW,float cardH)
        {
            float tab=t.Grasshopper?24f:t.SoftStyle?30f:28f;
            float h=8f*2+tab*2+4f;
            // Top-aligned with the list, matching the real Detached rail card.
            return new RectangleF(0,0,railW,h);
        }

        /// <summary>
        /// Draws the schematic rail symbols (Favorites star active, Groups
        /// squares idle) in the draft design accent; no text captions.
        /// </summary>
        static void DrawMiniRail(Graphics g,PopupTheme t,float railW,bool floating,float listX,float cardH)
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
                bool sel=i==0;
                Color ink;
                if(t.SoftStyle){
                    if(sel){
                        if(t.SelectionTop.ToArgb()==t.SelectionBottom.ToArgb())
                            Gh1Draw.FillRound(g,button,tab/2f,t.SelectionTop);
                        else{
                            using(var path=Gh1Draw.RoundRect(button,tab/2f))
                            using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(button,t.SelectionTop,t.SelectionBottom,90f))
                                g.FillPath(brush,path);
                        }
                        if(t.SelectionBorder.A>8)Gh1Draw.DrawRound(g,button,tab/2f,t.SelectionBorder,1f);
                        ink=t.SelectionInk;
                    }else ink=t.Muted;
                }else if(t.Grasshopper){
                    if(sel){
                        using(var path=Gh1Draw.RoundRect(button,2f))
                        using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(button,t.SelectionTop,t.SelectionBottom,90f))
                            g.FillPath(brush,path);
                    }
                    ink=sel?t.SelectionInk:t.Muted;
                }else{
                    if(sel){
                        Color barColor=t.SelectionBar.A>0?t.SelectionBar:t.Accent;
                        using(var bar=new SolidBrush(barColor))
                            g.FillRectangle(bar,1f,button.Y+(tab-16f)/2f,2.5f,16f);
                    }
                    ink=sel?t.Ink:t.Muted;
                }
                DrawMiniRailGlyph(g,i,button.X+tab/2f,button.Y+tab/2f,tab,ink);
            }
        }

        /// <summary>Star (item 0) or overlapping squares (item 1) scaled to the preview icon box.</summary>
        static void DrawMiniRailGlyph(Graphics g,int item,float cx,float cy,float box,Color color)
        {
            if(item==0){
                using(var path=new GraphicsPath()){
                    float outer=box*0.25f,inner=outer*0.45f;
                    // Star visual mass sits slightly below its bounding circle centre.
                    float oy=cy+box*0.018f;
                    for(int k=0;k<10;k++){
                        double a=(-90+k*36)*Math.PI/180,r=k%2==0?outer:inner;
                        float x=cx+(float)(Math.Cos(a)*r),y=oy+(float)(Math.Sin(a)*r);
                        path.AddLine(x,y,x,y);
                    }
                    path.CloseFigure();
                    using(var b=new SolidBrush(color))g.FillPath(b,path);
                }
            }else{
                float s=box*0.30f,off=s*0.133f,rad=s*0.22f;
                Gh1Draw.FillRound(g,new RectangleF(cx-off,cy-s+off,s,s),rad,color);
                Gh1Draw.FillRound(g,new RectangleF(cx-s+off,cy-off,s,s),rad,color);
            }
        }

        /// <summary>Paints a mini card with the design's shadow, paper fill and light border.</summary>
        static void DrawMiniCard(Graphics g,PopupTheme t,RectangleF r,float radius)
        {
            if(t.HasShadow)Gh1Draw.Shadow(g,r,radius,t.ShadowDepth,t.ShadowAlpha,t.ShadowColor);
            using(var path=Gh1Draw.RoundRect(r,radius)){
                using(var fill=new SolidBrush(t.Paper))g.FillPath(fill,path);
                using(var pen=new Pen(t.Edge,1f))g.DrawPath(pen,path);
            }
        }

        /// <summary>
        /// Paints the schematic list contents: bars only (no fake icons or
        /// previews), matching the real Grasshopper 12×25, Minimal 9×31 and
        /// Soft 8×32 row geometry with each design's bottom search field.
        /// </summary>
        static void DrawMiniListContent(Graphics g,PopupTheme t,RectangleF rect,bool nativeStyle,Font queryFont)
        {
            float listW=rect.Width, listH=rect.Height;
            // Draw at the list's real x inside the block so the left rail sits
            // beside an unchanged list card in both the popup and its preview.
            float ox=rect.X;
            float listTop=nativeStyle?0:(t.Minimal?43:60);
            int rowH=nativeStyle?UiStyle.GhRowHeight:(t.Minimal?31:UiStyle.RowHeight);
            int rows=nativeStyle?12:(t.Minimal?9:UiStyle.VisibleRows);
            if(!nativeStyle){
                Gh1Draw.FillRound(g,new RectangleF(ox+12,15,58,7),2f,t.Ink);
                Gh1Draw.FillRound(g,new RectangleF(ox+listW-12-42,16,42,5),2f,Gh1Draw.Mix(t.Muted,t.Paper,0.35f));
            }
            float listHeight=rows*rowH;
            g.SetClip(new RectangleF(ox,listTop,listW,listHeight));
            if(nativeStyle){
                for(int j=0;j<rows;j++){
                    float y=listTop+j*rowH;
                    var row=new RectangleF(ox+4,y,listW-8,rowH-1);
                    if(j==0){
                        if(t.SelectedFilled)Gh1Draw.FillGradientRound(g,row,2f,t.SelectionTop,t.SelectionBottom);
                        else using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,row.X,y+4,3,rowH-9);
                    }else if(j==1)Gh1Draw.FillRound(g,row,2f,t.HoverFill);
                    else if((j&1)==1)Gh1Draw.FillRound(g,row,2f,Gh1Draw.Mix(t.Paper,t.Ink,0.055));
                    Gh1Draw.FillRound(g,new RectangleF(ox+12,y+rowH/2f-3f,86+(j%3)*14,5),2f,j==0?t.SelectionInk:j==1?t.HoverInk:t.Ink);
                }
            }else{
                float rowX=ox+(t.SoftStyle?7f:6f);
                float rw=t.SoftStyle?listW-14f:(listW-6-(t.Minimal?10:8));
                float barX=ox+(t.SoftStyle?13f:12f);
                float catX=ox+(t.SoftStyle?listW-33f:listW-34f);
                for(int j=0;j<rows;j++){
                    float y=listTop+j*rowH;
                    var row=new RectangleF(rowX,y+1,rw,rowH-2);
                    if(j==0){
                        if(t.SelectedFilled){
                            Gh1Draw.FillGradientRound(g,row,t.RowRadius,t.SelectionTop,t.SelectionBottom);
                            if(t.SoftStyle && t.SelectionBorder.A>8)Gh1Draw.DrawRound(g,row,t.RowRadius,t.SelectionBorder,1f);
                        }else using(var bar=new SolidBrush(t.SelectionBar))g.FillRectangle(bar,ox,y+(rowH-14)/2f,3f,14f);
                    }else if(j==1){
                        if(t.Minimal)using(var f=new SolidBrush(t.HoverFill))g.FillRectangle(f,ox,y,listW,rowH);
                        else Gh1Draw.FillRound(g,row,t.RowRadius,t.HoverFill);
                    }
                    Gh1Draw.FillRound(g,new RectangleF(barX,y+rowH/2f-3f,86+(j%3)*14,6),2f,j==0?t.SelectionInk:j==1?t.HoverInk:t.Ink);
                    Gh1Draw.FillRound(g,new RectangleF(catX,y+rowH/2f-2.5f,24,5),2f,j==0?t.SelectionMuted:t.Muted);
                }
            }
            g.ResetClip();
            if(nativeStyle){
                // Native GH2 bottom search strip: full-width flat white, no outline/fillet.
                var search=new RectangleF(ox,listH-26,listW,26);
                using(var fill=new SolidBrush(t.SearchFill))g.FillRectangle(fill,search);
                float gy=search.Y+search.Height/2f;
                Gh1Draw.Magnifier(g,t.Magnifier,ox+12,gy,4f,1.7f);
                Gh1Draw.Text(g,queryFont,t.SearchInk,"divide",ox+24,gy);
            }else{
                var search=new RectangleF(ox+12,listH-12-34,listW-24,34);
                if(t.SearchUnderline){
                    using(var pen=new Pen(t.SearchBorder,t.SearchBorderWidth))g.DrawLine(pen,search.X,search.Bottom-1,search.Right,search.Bottom-1);
                }else{
                    Gh1Draw.FillRound(g,search,t.SearchRadius,t.SearchFill);
                    Gh1Draw.DrawRound(g,search,t.SearchRadius,t.SearchBorder,t.SearchBorderWidth);
                }
                float gy=search.Y+search.Height/2f;
                Gh1Draw.Magnifier(g,t.Magnifier,ox+25,gy,5f,1.7f);
                Gh1Draw.Text(g,queryFont,t.SearchInk,"divide",ox+40,gy);
            }
        }

        /// <summary>Paints the footer actions in the Minimal style (text buttons, accent-underlined Save).</summary>
        void PaintFooter(Graphics g,PopupTheme th,float w,float fy)
        {
            float y=fy+30;
            string[] ids={"reset","cancel","apply","save"};
            string[] labels={"Reset defaults","Cancel","Apply","Save"};
            for(int i=0;i<4;i++){
                bool hov=hoverId==ids[i], foc=focusId==ids[i];
                Color color=ids[i]=="reset"?(hov?th.Ink:th.Muted):th.Ink;
                if(ids[i]=="reset"){
                    Gh1Draw.Text(g,buttonFont,color,labels[i],24,y);
                    if(foc)Gh1Draw.DrawRound(g,new RectangleF(20,y-14,Gh1Draw.Measure(g,buttonFont,labels[i])+8,28),2,th.Accent,1f);
                    continue;
                }
                float lw=Gh1Draw.Measure(g,buttonBoldFont,labels[i]);
                float right=w-24,x;
                if(ids[i]=="save")x=right-lw;
                else if(ids[i]=="apply")x=right-48-10-58+(58-lw)/2f;
                else x=right-48-10-58-10-64+(64-lw)/2f;
                if(hov){
                    float bx=ids[i]=="save"?x-6:ids[i]=="apply"?right-48-10-58:x-8;
                    float bw=ids[i]=="save"?lw+12:ids[i]=="apply"?58:64;
                    Gh1Draw.FillRound(g,new RectangleF(bx,y-16,bw,32),2f,Color.FromArgb(250,250,250));
                }
                Gh1Draw.Text(g,ids[i]=="save"?buttonBoldFont:buttonFont,color,labels[i],x,y);
                if(ids[i]=="save")using(var pen=new Pen(th.Accent,2f))g.DrawLine(pen,x-2,y+11,x+lw+2,y+11);
                if(foc)Gh1Draw.DrawRound(g,new RectangleF(x-6,y-15,lw+12,30),2,th.Accent,1f);
            }
        }
    }
}
