// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Grasshopper2.Parameters.Standard;
using Grasshopper2.Types.Fields;
using Grasshopper2.UI;
using Rhino.Geometry;
using Eto.Forms;
using Eto.Drawing;

// Invoke in an isolated blank Rhino 9 scheme after GH2 has opened.
// Tests the actual RHP's palette and placement, bypassing mouse routing.
public static class WindowsGH2 {
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
 const BindingFlags CtorFlags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Get(object obj,string field)=>obj.GetType().GetField(field,Flags).GetValue(obj);
 /// <summary>Reads a non-public/public property value for the diagnostic driver.</summary>
 static object GetProp(object obj,string prop)=>obj.GetType().GetProperty(prop,Flags).GetValue(obj);
 /// <summary>Sets a private/internal field by name for the diagnostic driver.</summary>
 static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Flags).SetValue(obj,value);
 static void Wait(Func<bool> done){
  var sw=Stopwatch.StartNew();
  while(!done() && sw.ElapsedMilliseconds<45000){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(5);}
  if(!done())throw new TimeoutException();
 }
 static void Capture(Window form,string path){
  var native=form.ControlObject;
  var visual=(System.Windows.Media.Visual)native.GetType().GetProperty("Content").GetValue(native,null);
  var bounds=System.Windows.Media.VisualTreeHelper.GetDescendantBounds(visual);
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(bounds.Right),(int)Math.Ceiling(bounds.Bottom),96,96,System.Windows.Media.PixelFormats.Pbgra32);
  bitmap.Render(visual);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
  png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
  using(var stream=File.Create(path))png.Save(stream);
 }
 public static void Run(string file,string log){
  void Log(string s)=>File.AppendAllText(log,s+Environment.NewLine);
  try{
   Wait(()=>Editor.Instance?.Visible==true && !PluginServer.IsLoading);
   var editor=Editor.Instance;
   var original=editor.Canvas.Document;
   const string name="WireSensei-GH2";
   Assembly Loaded()=>AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a=>a.GetName().Name==name);
   var load=Stopwatch.StartNew();
   var preloaded=Loaded();
   if(preloaded==null){
    if(!PluginServer.ScopePlugin(file))throw new Exception("Cannot scope isolated preview");
    if(!PluginServer.LoadPlugin(file,out var error))throw new Exception(error.Reason,error.Exception);
   }else Log("Using preloaded plugin "+preloaded.Location);
   var asm=Loaded();
   Log(asm.FullName+" "+asm.Location);
   if(!string.Equals(Path.GetFullPath(file),Path.GetFullPath(asm.Location),StringComparison.OrdinalIgnoreCase) || asm.GetName().Version.ToString()!="0.3.0.0")throw new Exception("Unexpected build");
   // Isolate automated checks from the machine's real GH2 learning profile:
   // point the runtime store at a missing temp file so the catalog carries no
   // learned votes, then wait for the listener to rebuild its catalog job.
   var uiLearningType=asm.GetType("WireSensei.GH2.Gh2Learning",true);
   var isolateLearningPath=uiLearningType.GetMethod("UsePath",Flags);
   var emptyProfile=Path.Combine(Path.GetTempPath(),"ws-gh2-empty-"+Guid.NewGuid().ToString("N")+".wslearn");
   isolateLearningPath.Invoke(null,new object[]{emptyProfile});
   var learningVersionProp=uiLearningType.GetProperty("Version",Flags);
   var type=asm.GetType("WireSensei.GH2.WirePlugin",true);
   var active=type.GetField("active",Flags);
   Log("Waiting for UI timer");
   Wait(()=>type.GetField("watch",Flags).GetValue(null)!=null);
   Log("Waiting for listener, loading="+PluginServer.IsLoading+" visible="+editor.Visible);
   var attach=Stopwatch.StartNew();
   Wait(()=>active.GetValue(null)!=null);
   Log("Listener wait after timer creation (ms) "+attach.ElapsedMilliseconds);
   Log("Listener observed after load began (ms) "+load.ElapsedMilliseconds);
   int isolatedVersion=(int)learningVersionProp.GetValue(null);
   Wait(()=>{
    var current=active.GetValue(null);
    if(current==null)return false;
    var candidate=Get(current,"job");
    return candidate!=null && (int)Get(current,"learningVersion")==isolatedVersion && (bool)Get(candidate,"Done");
   });
   var listener=active.GetValue(null);
   var job=Get(listener,"job");
   if(Get(job,"Error") is Exception failure)throw failure;
   Log("Catalog "+((System.Collections.ICollection)Get(job,"Catalog")).Count+" of "+ObjectProxies.Count);
   // Stage 5/UI: one WireSensei menu with GH1-level entries must be attached.
   if(Get(listener,"menu")==null)throw new Exception("WireSensei menu was not attached");
   var prefsType=asm.GetType("WireSensei.GH2.Gh2Preferences",true);
   object prefsLookup()=>prefsType.GetProperty("Current",Flags).GetValue(null);
   int wireSenseiMenus=0;
   var topMenu=(System.Collections.IEnumerable)editor.Menu.GetType().GetProperty("Items",Flags).GetValue(editor.Menu);
   foreach(var menuItem in topMenu){
    string menuText=(string)menuItem.GetType().GetProperty("Text").GetValue(menuItem);
    if(menuText!="WireSensei")continue;
    wireSenseiMenus++;
    var children=(System.Collections.IEnumerable)menuItem.GetType().GetProperty("Items").GetValue(menuItem);
    var childTexts=new List<string>();
    foreach(var child in children)childTexts.Add((string)child.GetType().GetProperty("Text").GetValue(child));
    foreach(var required in new[]{"Enabled","Smart connections","Popup motion","Learning","Options...",
        "Assign group from selection...","Manage groups","Design","Rail","Preview layout",
        "Last popup timing...","About WireSensei..."})
     if(!childTexts.Contains(required))throw new Exception("WireSensei menu is missing "+required+" in ["+string.Join(", ",childTexts)+"]");
    if(!childTexts.Any(t=>t.StartsWith("Open search")))throw new Exception("WireSensei menu is missing Open search shortcut label");
    // Menu appearance order matches Options -> Appearance: Design, Rail, Preview layout.
    if(childTexts.IndexOf("Design")>=childTexts.IndexOf("Rail") || childTexts.IndexOf("Rail")>=childTexts.IndexOf("Preview layout") ||
       childTexts.IndexOf("Preview layout")>=childTexts.IndexOf("Options...") || childTexts.IndexOf("Options...")>=childTexts.IndexOf("Assign group from selection...") ||
       childTexts.IndexOf("Assign group from selection...")>=childTexts.IndexOf("Manage groups") || childTexts.IndexOf("Manage groups")>=childTexts.IndexOf("Last popup timing..."))
     throw new Exception("GH2 menu order must match GH1 (appearance before Options): "+string.Join(", ",childTexts));
    if(childTexts.Contains("Accent"))throw new Exception("WireSensei menu should use Rail instead of Accent");
    // Preview visibility is owned by Preview layout (No sidebar); the old
    // standalone Show previews menu item must be gone.
    if(childTexts.Contains("Show previews"))throw new Exception("WireSensei menu should no longer contain Show previews");
    string[] SubMenuTexts(string parentText){
     var list=new List<string>();
     foreach(var child in children){
      if((string)child.GetType().GetProperty("Text").GetValue(child)!=parentText)continue;
      var sub=(System.Collections.IEnumerable)child.GetType().GetProperty("Items").GetValue(child);
      foreach(var subChild in sub)list.Add((string)subChild.GetType().GetProperty("Text").GetValue(subChild));
     }
     return list.ToArray();
    }
    var learningChildren=SubMenuTexts("Learning");
    foreach(var required in new[]{"Statistical learning","Continuous learning","Inspect last ranking...","View statistics...","Export profile...","Import and merge profile...","Reset learning history..."})
     if(!learningChildren.Contains(required))throw new Exception("Learning submenu missing "+required);
    var motionChildren=SubMenuTexts("Popup motion");
    foreach(var required in new[]{"System (60 ms)","Instant","Subtle (60 ms)","Soft (90 ms)"})
     if(!motionChildren.Contains(required))throw new Exception("Popup motion submenu missing "+required);
    // Sync must reflect preferences for toggles and exclusive style choices.
    var menuObj=Get(listener,"menu");
    var prefsRef=prefsLookup();
    var layoutItems=(System.Collections.IEnumerable)Get(menuObj,"layoutItems");
    var designItems=(System.Collections.IEnumerable)Get(menuObj,"designItems");
    var railItems=(System.Collections.IEnumerable)Get(menuObj,"railItems");
    Set(prefsRef,"Layout",2);Set(prefsRef,"Design",1);Set(prefsRef,"ShowRail",true);Set(prefsRef,"RailFloating",false);Set(prefsRef,"Accent",4);
    if((bool)GetProp(prefsRef,"ShowPreview"))throw new Exception("No sidebar layout must hide the preview");
    Set(prefsRef,"Layout",0);
    if(!(bool)GetProp(prefsRef,"ShowPreview"))throw new Exception("Preview layout must show the preview");
    Set(prefsRef,"Layout",2);
    menuObj.GetType().GetMethod("Sync",Flags).Invoke(menuObj,null);
    bool IsChecked(object item)=>(bool)item.GetType().GetProperty("Checked",Flags).GetValue(item);
    int layoutChecks=0,designChecks=0,railChecks=0;
    foreach(var item in layoutItems){if(IsChecked(item)!=(layoutChecks==2))throw new Exception("Layout menu sync failed at "+layoutChecks);layoutChecks++;}
    foreach(var item in designItems){if(IsChecked(item)!=(designChecks==1))throw new Exception("Design menu sync failed at "+designChecks);designChecks++;}
    foreach(var item in railItems){if(IsChecked(item)!=(railChecks==1))throw new Exception("Rail menu sync failed at "+railChecks);railChecks++;}
    if(layoutChecks!=3 || designChecks!=3 || railChecks!=3)throw new Exception("Expected 3 layout, 3 design and 3 rail items");
    // Rail menu items follow UiStyle.RailModeNames: Detached, Docked, No rail.
    Set(prefsRef,"RailFloating",true);Set(prefsRef,"ShowRail",true);
    menuObj.GetType().GetMethod("Sync",Flags).Invoke(menuObj,null);
    railChecks=0;foreach(var item in railItems){if(IsChecked(item)!=(railChecks==0))throw new Exception("Detached rail check failed");railChecks++;}
    Set(prefsRef,"ShowRail",false);Set(prefsRef,"RailFloating",false);
    menuObj.GetType().GetMethod("Sync",Flags).Invoke(menuObj,null);
    railChecks=0;foreach(var item in railItems){if(IsChecked(item)!=(railChecks==2))throw new Exception("No rail check failed");railChecks++;}
    Set(prefsRef,"Layout",0);Set(prefsRef,"Design",0);Set(prefsRef,"Accent",0);Set(prefsRef,"ShowRail",true);Set(prefsRef,"RailFloating",true);
    Log("PASS GH2 menu attached with GH1-level entries and style choices");
   }
   if(wireSenseiMenus!=1)throw new Exception("Expected one WireSensei menu, got "+wireSenseiMenus);
   // Stage 5: GH2 preference persistence uses a dedicated .ghs path.
   var prefsCurrent=prefsLookup();
   if(prefsCurrent==null)throw new Exception("Gh2Preferences.Current unavailable");
   // Keep the session isolated: save the loaded values and force defaults
   // while the diagnostic driver exercises palette/placement paths.
   bool savedEnabled=(bool)Get(prefsCurrent,"Enabled");
   bool savedSmart=(bool)Get(prefsCurrent,"SmartConnections");
   bool savedStatistical=(bool)Get(prefsCurrent,"StatisticalRanking");
   bool savedContinuous=(bool)Get(prefsCurrent,"ContinuousLearning");
   int savedLayout=(int)Get(prefsCurrent,"Layout");
   int savedDesign=(int)Get(prefsCurrent,"Design");
   int savedAccent=(int)Get(prefsCurrent,"Accent");
   int savedShortcut=(int)Get(prefsCurrent,"Shortcut");
   string savedCustom=(string)Get(prefsCurrent,"CustomShortcut");
   Set(prefsCurrent,"Enabled",true);Set(prefsCurrent,"SmartConnections",true);
   Set(prefsCurrent,"StatisticalRanking",true);Set(prefsCurrent,"ContinuousLearning",false);
   Set(prefsCurrent,"Layout",0);Set(prefsCurrent,"Design",0);Set(prefsCurrent,"Accent",0);
   Set(prefsCurrent,"Shortcut",4);Set(prefsCurrent,"CustomShortcut","");
   bool savedShowRail=(bool)Get(prefsCurrent,"ShowRail");
   bool savedRailFloating=(bool)Get(prefsCurrent,"RailFloating");
   // Legacy width/preview assertions run with the optional rail hidden; a
   // separate check below exercises the rail-enabled geometry.
   Set(prefsCurrent,"ShowRail",false);Set(prefsCurrent,"RailFloating",false);
   var prefsTemp=Path.Combine(Path.GetTempPath(),"ws-gh2-"+Guid.NewGuid().ToString("N")+".ghs");
   try{
    var loadAt=prefsType.GetMethod("LoadAt",Flags);
    var savePrefs=prefsType.GetMethod("Save",Flags);
    var loaded=(object)loadAt.Invoke(null,new object[]{prefsTemp});
    if(!(bool)Get(loaded,"Enabled") || !(bool)Get(loaded,"SmartConnections") ||
       !(bool)Get(loaded,"StatisticalRanking") || (bool)Get(loaded,"ContinuousLearning") ||
       (int)Get(loaded,"Layout")!=0 || !(bool)GetProp(loaded,"ShowPreview") || (int)Get(loaded,"Design")!=0 || (int)Get(loaded,"Accent")!=0 ||
       (int)Get(loaded,"Shortcut")!=4 || (string)Get(loaded,"CustomShortcut")!="" ||
       (int)Get(loaded,"PopupMotionMs")!=-1 ||
       !(bool)Get(loaded,"ShowRail") || !(bool)Get(loaded,"RailFloating"))
     throw new Exception("Default GH2 preferences should be Enabled/Smart/Preview/Statistical on, Continuous off, Popup motion System, Grasshopper + Preview & description, Follow GH2 accent, Detached rail and Tab Tab shortcut");
    Set(loaded,"Enabled",false);Set(loaded,"SmartConnections",false);
    Set(loaded,"StatisticalRanking",false);Set(loaded,"ContinuousLearning",true);
    Set(loaded,"PopupMotionMs",60);
    Set(loaded,"Layout",2);Set(loaded,"Design",1);Set(loaded,"Accent",4);
    Set(loaded,"ShowRail",false);Set(loaded,"RailFloating",false);
    Set(loaded,"Shortcut",5);Set(loaded,"CustomShortcut","Ctrl+Shift+K");
    savePrefs.Invoke(loaded,null);
    if(!File.Exists(prefsTemp))throw new Exception("GH2 preferences file was not written");
    var reloaded=(object)loadAt.Invoke(null,new object[]{prefsTemp});
    if((bool)Get(reloaded,"Enabled") || (bool)Get(reloaded,"SmartConnections") || (bool)GetProp(reloaded,"ShowPreview") ||
       (bool)Get(reloaded,"StatisticalRanking") || !(bool)Get(reloaded,"ContinuousLearning") ||
       (int)Get(reloaded,"Layout")!=2 || (int)Get(reloaded,"Design")!=1 || (int)Get(reloaded,"Accent")!=4 ||
       (int)Get(reloaded,"PopupMotionMs")!=60 ||
       (bool)Get(reloaded,"ShowRail") || (bool)Get(reloaded,"RailFloating") ||
       (int)Get(reloaded,"Shortcut")!=5 || (string)Get(reloaded,"CustomShortcut")!="Ctrl+Shift+K")
     throw new Exception("GH2 preferences did not round-trip");
    Log("PASS GH2 preferences persistence isolated .ghs including layout/design/accent/search shortcut");
    var dialogPath=Path.Combine(Path.GetTempPath(),"ws-gh2-dialog-"+Guid.NewGuid().ToString("N")+".ghs");
    try{
     var dialogPrefs=(object)loadAt.Invoke(null,new object[]{dialogPath});
     var dialogType=asm.GetType("WireSensei.GH2.OptionsDialog",true);
     var dialog=(Window)Activator.CreateInstance(dialogType,Flags,null,new object[]{dialogPrefs},null);
     try{
      // The Options window is now a custom-painted Minimal-design view bound
      // to a draft model; check initial draft values, Apply, persisted file,
      // modeless capability and Reset defaults.
      var draft=Get(dialog,"Draft");
      if((bool)Get(draft,"Enabled")!=true || (bool)Get(draft,"SmartConnections")!=true ||
         (bool)Get(draft,"StatisticalRanking")!=true || (bool)Get(draft,"ContinuousLearning")!=false)
       throw new Exception("Options draft did not initialise from GH2 preferences");
      if(dialog is Dialog)throw new Exception("Options dialog must be modeless Form, not modal Dialog");
      if(dialog.Icon==null)throw new Exception("Options window is missing the WireSensei icon");
      if(!dialog.Resizable)throw new Exception("Options dialog must be resizable");
      if((int)Get(draft,"Layout")!=0 || (int)Get(draft,"Design")!=0 || (int)Get(draft,"Accent")!=0 ||
         (int)Get(draft,"Shortcut")!=4 || (string)Get(draft,"CustomShortcut")!="")
       throw new Exception("Options dialog appearance/search shortcut draft did not initialise");
      // The view always uses the Minimal design; select every tab and confirm
      // the draft exposes 3 layouts, 3 designs and 7 accents.
      for(int tab=0;tab<3;tab++)dialogType.GetMethod("ShowTab",Flags).Invoke(dialog,new object[]{tab});
      var uiStyleType=asm.GetType("WireSensei.UiStyle",true);
      if((int)uiStyleType.GetField("LayoutCount",Flags).GetRawConstantValue()!=3)throw new Exception("Layout count mismatch");
      if((int)uiStyleType.GetField("DesignCount",Flags).GetRawConstantValue()!=3)throw new Exception("Design count mismatch");
      if((int)uiStyleType.GetField("AccentCount",Flags).GetRawConstantValue()!=7)throw new Exception("Accent count mismatch");
      Set(draft,"Layout",1);Set(draft,"Design",2);Set(draft,"Accent",2);
      Set(draft,"Shortcut",5);Set(draft,"CustomShortcut","Ctrl+K");
      dialogType.GetMethod("Apply",Flags).Invoke(dialog,null);
      if((int)Get(dialogPrefs,"Layout")!=1 || (int)Get(dialogPrefs,"Design")!=2 || (int)Get(dialogPrefs,"Accent")!=2 ||
         !(bool)GetProp(dialogPrefs,"ShowPreview") || (int)Get(dialogPrefs,"Shortcut")!=5 ||
         (string)Get(dialogPrefs,"CustomShortcut")!="Ctrl+K")
       throw new Exception("Options dialog Apply did not update GH2 preferences");
      var savedDialog=(object)loadAt.Invoke(null,new object[]{dialogPath});
      if((int)Get(savedDialog,"Layout")!=1 || (int)Get(savedDialog,"Design")!=2 || (int)Get(savedDialog,"Accent")!=2 ||
         !(bool)GetProp(savedDialog,"ShowPreview") || (int)Get(savedDialog,"Shortcut")!=5 ||
         (string)Get(savedDialog,"CustomShortcut")!="Ctrl+K")
       throw new Exception("Options dialog Apply did not save the GH2 .ghs file");
      // No sidebar is the only layout that hides the preview; switching to it
      // in the draft updates prefs.ShowPreview without a separate Show previews
      // switch or prefs field, and switching back shows the preview again.
      Set(draft,"Layout",2);dialogType.GetMethod("Apply",Flags).Invoke(dialog,null);
      if((int)Get(dialogPrefs,"Layout")!=2 || (bool)GetProp(dialogPrefs,"ShowPreview"))
       throw new Exception("No sidebar layout must hide the preview");
      // Reset defaults changes the draft only; nothing is saved until Apply.
      dialogType.GetMethod("LoadDefaults",Flags).Invoke(dialog,null);
      if((int)Get(dialogPrefs,"Layout")!=2)throw new Exception("Reset defaults must not save before Apply");
      if((int)Get(draft,"Layout")!=0 || (int)Get(draft,"Design")!=0 ||
         (int)Get(draft,"Accent")!=0 || (int)Get(draft,"Shortcut")!=4 || (string)Get(draft,"CustomShortcut")!="")
       throw new Exception("Reset defaults did not restore controls");
      // Three-way rail placement lives in Appearance: 0 Detached (separate
      // top-left card), 1 Docked (joined default), 2 No rail (hidden, @fv/@gr work).
      var railModeProp=draft.GetType().GetProperty("RailMode",Flags);
      var storeTo=draft.GetType().GetMethod("StoreTo",Flags);
      if(railModeProp==null || storeTo==null)throw new Exception("Options draft is missing RailMode");
      if((int)railModeProp.GetValue(draft,null)!=0 || !(bool)Get(draft,"ShowRail") || !(bool)Get(draft,"RailFloating"))
        throw new Exception("Reset defaults should select Detached rail");
      railModeProp.SetValue(draft,0,null);storeTo.Invoke(draft,new object[]{dialogPrefs});
      if(!(bool)Get(dialogPrefs,"ShowRail") || !(bool)Get(dialogPrefs,"RailFloating"))
        throw new Exception("Detached rail choice did not store ShowRail+RailFloating");
      railModeProp.SetValue(draft,2,null);storeTo.Invoke(draft,new object[]{dialogPrefs});
      if((bool)Get(dialogPrefs,"ShowRail"))throw new Exception("No rail choice did not hide the rail");
      railModeProp.SetValue(draft,1,null);storeTo.Invoke(draft,new object[]{dialogPrefs});
      if(!(bool)Get(dialogPrefs,"ShowRail") || (bool)Get(dialogPrefs,"RailFloating"))
        throw new Exception("Docked rail choice did not store ShowRail only");
      Log("PASS GH2 modeless scalable Minimal options dialog reflects and saves styles and search shortcut");
     }finally{dialog.Close();}
    }finally{if(File.Exists(dialogPath))File.Delete(dialogPath);}
    // Search shortcut rules: fixed presets, custom Ctrl+letter/digit and
    // function keys (F4 excluded), and rejection of bare or invalid keys.
    var shortcutType=asm.GetType("WireSensei.GH2.Gh2Shortcut",true);
    var matchesShortcut=shortcutType.GetMethod("Matches",Flags);
    var normalizeShortcut=shortcutType.GetMethod("NormalizeToken",Flags);
    bool scMatch(int mode,string custom,string key,bool ctrl,bool shift,bool alt)=>(bool)matchesShortcut.Invoke(null,new object[]{mode,custom,key,ctrl,shift,alt});
    string scNorm(string token,bool ctrl,bool shift,bool alt)=>(string)normalizeShortcut.Invoke(null,new object[]{token,ctrl,shift,alt});
    if(!scMatch(0,"","K",true,true,false) || !scMatch(1,"","J",true,true,false) ||
       !scMatch(2,"","L",true,true,false) || scMatch(3,"","K",true,true,false) ||
       !scMatch(5,"Ctrl+K","K",true,false,false) || scMatch(5,"Ctrl+K","K",true,true,false) ||
       !scMatch(5,"F5","F5",false,false,false) || scMatch(5,"Ctrl+Shift+K","K",true,false,false))
     throw new Exception("GH2 shortcut matching failed");
    if(scNorm("F5",false,false,false)!="F5" || scNorm("F4",false,false,false)!=null ||
       scNorm("K",false,false,false)!=null || scNorm("D1",true,true,false)!="Ctrl+Shift+1" ||
       scNorm("C",true,false,false)!=null || scNorm("V",true,false,false)!=null ||
       scNorm("K",true,false,false)!="Ctrl+K" || scNorm("C",true,true,false)!="Ctrl+Shift+C")
     throw new Exception("GH2 custom shortcut normalisation failed");
    Log("PASS GH2 search shortcut presets, custom keys and invalid-key rejection");
    // Custom palettes: persisted in the GH2 .ghs, usable by every design,
    // copied into the Options draft and saved back on Apply.
    var palettePath=Path.Combine(Path.GetTempPath(),"ws-gh2-pal-"+Guid.NewGuid().ToString("N")+".ghs");
    try{
     var palettePrefs=(object)loadAt.Invoke(null,new object[]{palettePath});
     var palettes=(System.Collections.IList)Get(palettePrefs,"Palettes");
     var customType=asm.GetType("WireSensei.CustomPalette",true);
     var custom=Activator.CreateInstance(customType,CtorFlags,null,null,null);
     customType.GetField("Name",Flags).SetValue(custom,"Ocean");
     customType.GetField("Paper",Flags).SetValue(custom,unchecked((int)0x800B1E2D));
     customType.GetField("Ink",Flags).SetValue(custom,unchecked((int)0xC0E6F1F7));
     customType.GetField("Highlight",Flags).SetValue(custom,unchecked((int)0x9922B8CF));
     palettes.Add(custom);
     Set(palettePrefs,"Accent",7);
     savePrefs.Invoke(palettePrefs,null);
     var reloadedPalettePrefs=(object)loadAt.Invoke(null,new object[]{palettePath});
     var reloadedPalettes=(System.Collections.IList)Get(reloadedPalettePrefs,"Palettes");
     if(reloadedPalettes.Count!=1 || (int)Get(reloadedPalettePrefs,"Accent")!=7)
      throw new Exception("Custom palette/selection did not round-trip");
     var reloadedCustom=reloadedPalettes[0];
     if((string)Get(reloadedCustom,"Name")!="Ocean" || (int)Get(reloadedCustom,"Paper")!=unchecked((int)0x800B1E2D) ||
        (int)Get(reloadedCustom,"Ink")!=unchecked((int)0xC0E6F1F7) || (int)Get(reloadedCustom,"Highlight")!=unchecked((int)0x9922B8CF))
      throw new Exception("Custom palette colors did not round-trip");
     var themeType=asm.GetType("WireSensei.GH2.PaletteTheme",true);
     var customCtor=themeType.GetConstructors(Flags).Single(c=>c.GetParameters().Length==4);
     for(int design=0;design<3;design++){
      var t=customCtor.Invoke(new object[]{0,design,7,reloadedCustom});
      if(((Color)Get(t,"Paper")).ToArgb()!=unchecked((int)0x800B1E2D) || ((Color)Get(t,"Ink")).ToArgb()!=unchecked((int)0xC0E6F1F7) ||
         ((Color)Get(t,"Accent")).ToArgb()!=unchecked((int)0x9922B8CF))
       throw new Exception("Custom palette theme colors mismatch for design "+design);
      if((bool)Get(t,"HasShadow")!=(design!=1))throw new Exception("Custom palette should keep design shape tokens");
     }
     var paletteEditorType=asm.GetType("WireSensei.GH2.PaletteEditorDialog",true);
     var paletteEditor=(Form)Activator.CreateInstance(paletteEditorType,Flags,null,new object[]{reloadedCustom,false,null,null},null);
     try{
      paletteEditor.Show();
      var pickerView=Get(paletteEditor,"view");
      // Button-style RGB / HSV toggle (replaces the old dropdown): switching
      // mode rebuilds the native picker in that colour space and repaints.
      foreach(int mode in new[]{0,1}){
       paletteEditorType.GetMethod("SelectMode",Flags).Invoke(paletteEditor,new object[]{mode});
       if((int)Get(paletteEditor,"mode")!=mode)throw new Exception("Mode toggle did not update");
       var control=(Grasshopper2.UI.ColourPicker.ColourPickerControl)Get(paletteEditor,"picker");
       var picker=control.Picker;
       if(picker.Space!=(mode==0?Grasshopper2.Types.Colour.Space.Rgb:Grasshopper2.Types.Colour.Space.Hsv))
        throw new Exception("Wrong native picker model");
       var sample=Color.FromArgb(120,54+mode,190,115+mode);
       picker.GetType().GetMethod("AssignCurrentColour",Flags,null,new[]{typeof(Color)},null).Invoke(picker,new object[]{sample});
       if((int)Get(Get(paletteEditor,"target"),"Highlight")!=sample.ToArgb())throw new Exception("Live picker RGBA update failed");
       System.Windows.Forms.Application.DoEvents();
       Capture(paletteEditor,Path.Combine(Path.GetDirectoryName(log),mode==0?"Palette-RGB.png":"Palette-HSV.png"));
      }
      pickerView.GetType().GetMethod("SelectRole",Flags).Invoke(pickerView,new object[]{0});
      if((int)Get(Get(paletteEditor,"target"),"Paper")!=(int)Get(reloadedCustom,"Paper"))throw new Exception("Switching roles changed the background");
      Log("PASS native RGB and HSV picker live RGBA, role switching and palette persistence");
     }finally{paletteEditor.Close();}
     var customDialogType=asm.GetType("WireSensei.GH2.OptionsDialog",true);
     var customDialog=(Window)Activator.CreateInstance(customDialogType,Flags,null,new object[]{reloadedPalettePrefs},null);
     try{
      var draft=Get(customDialog,"Draft");
      var draftPalettes=(System.Collections.IList)Get(draft,"Palettes");
      if(draftPalettes.Count!=1 || (int)Get(draft,"Accent")!=7)throw new Exception("Options draft did not load custom palettes");
      var copy=customType.GetMethod("Clone",Flags).Invoke(draftPalettes[0],null);
      customType.GetField("Name",Flags).SetValue(copy,"Ocean copy");
      customType.GetField("Highlight",Flags).SetValue(copy,unchecked((int)0xFFFF6B6B));
      draftPalettes.Add(copy);
      Set(draft,"Accent",8);
      customDialogType.GetMethod("Apply",Flags).Invoke(customDialog,null);
      var afterSave=(object)loadAt.Invoke(null,new object[]{palettePath});
      var savedPals=(System.Collections.IList)Get(afterSave,"Palettes");
      if(savedPals.Count!=2 || (int)Get(afterSave,"Accent")!=8 || (string)Get(savedPals[1],"Name")!="Ocean copy" ||
         (int)Get(savedPals[1],"Highlight")!=unchecked((int)0xFFFF6B6B))
       throw new Exception("Options Apply did not persist custom palettes");
      Log("PASS GH2 custom palettes persist, duplicate and drive theme colors");
     }finally{customDialog.Close();}
    }finally{if(File.Exists(palettePath))File.Delete(palettePath);}
    // The menu's Options and View statistics actions must open modeless
    // windows: this test keeps running and closes them itself, and calling the
    // action twice reuses the same single window instance.
    var attachedMenu=Get(listener,"menu");
    var menuType=attachedMenu.GetType();
    menuType.GetMethod("OpenOptions",Flags).Invoke(attachedMenu,null);
    var optionsField=menuType.GetField("optionsDialog",Flags);
    Wait(()=>optionsField.GetValue(attachedMenu)!=null && ((Window)optionsField.GetValue(attachedMenu)).Visible);
    var shownOptions=(Window)optionsField.GetValue(attachedMenu);
    // Paint every tab while the window is open: General, Learning, Appearance,
    // Favorites & Groups. Verify rail controls moved out of General into
    // Appearance as three choices, and capture the live preview per rail mode.
    var shownOptionsType=shownOptions.GetType();
    var shownDraft=Get(shownOptions,"Draft");
    var shownView=Get(shownOptions,"view");
    var shownRailProp=shownDraft.GetType().GetProperty("RailMode",Flags);
    for(int tab=0;tab<4;tab++){
     shownOptionsType.GetMethod("ShowTab",Flags).Invoke(shownOptions,new object[]{tab});
     var tabWait=Stopwatch.StartNew();
     while(tabWait.ElapsedMilliseconds<140){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(10);}
     if(tab==0 || tab==2){
      var hitIds=new List<string>();
      foreach(var hit in (System.Collections.IEnumerable)Get(shownView,"hits"))hitIds.Add((string)Get(hit,"Id"));
      if(tab==0 && (hitIds.Contains("row:2") || hitIds.Contains("row:3")))throw new Exception("General tab still has an old Show previews or rail switch row");
      if(tab==0 && !hitIds.Contains("shortcutRow"))throw new Exception("General tab is missing the Search shortcut row");
      if(tab==2 && !(hitIds.Contains("railmode:0") && hitIds.Contains("railmode:1") && hitIds.Contains("railmode:2")))
        throw new Exception("Appearance rail cards must offer Floating/Sticking/No rail");
     }
     if(tab==0)Capture(shownOptions,Path.Combine(Path.GetDirectoryName(log),"Options-General.png"));
     if(tab==3)Capture(shownOptions,Path.Combine(Path.GetDirectoryName(log),"Options-FavoritesGroups.png"));
    }
    menuType.GetMethod("OpenOptions",Flags).Invoke(attachedMenu,null);
    if(!ReferenceEquals(shownOptions,optionsField.GetValue(attachedMenu)))
     throw new Exception("Options window must be a single modeless instance");
    Capture(shownOptions,Path.Combine(Path.GetDirectoryName(log),"Appearance.png"));
    // Extra visual checks for the live preview of the edited Minimal/Soft
    // designs (draft only; closing without Apply never saves these values).
    foreach(int[] state in new[]{new[]{1,0,0},new[]{2,0,0},new[]{1,1,0},new[]{2,1,0}}){
     Set(shownDraft,"Design",state[0]);Set(shownDraft,"Layout",state[1]);Set(shownDraft,"Accent",state[2]);
     shownOptionsType.GetMethod("ShowTab",Flags).Invoke(shownOptions,new object[]{2});
     System.Windows.Forms.Application.DoEvents();
     var stateWait=Stopwatch.StartNew();
     while(stateWait.ElapsedMilliseconds<140){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(10);}
     Capture(shownOptions,Path.Combine(Path.GetDirectoryName(log),"Appearance-D"+state[0]+"L"+state[1]+".png"));
    }
    // Live preview must show the rail on the LEFT for Floating and Sticking,
    // and omit it for No rail, using the selected design colours.
    Set(shownDraft,"Design",1);Set(shownDraft,"Layout",0);Set(shownDraft,"Accent",0);
    foreach(int railMode in new[]{1,0,2}){
     shownRailProp.SetValue(shownDraft,railMode,null);
     shownOptionsType.GetMethod("ShowTab",Flags).Invoke(shownOptions,new object[]{2});
     System.Windows.Forms.Application.DoEvents();
     var railWait=Stopwatch.StartNew();
     while(railWait.ElapsedMilliseconds<140){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(10);}
     string suffix=railMode==1?"Docked":railMode==0?"Detached":"NoRail";
     Capture(shownOptions,Path.Combine(Path.GetDirectoryName(log),"Appearance-"+suffix+".png"));
    }
    shownOptions.Close();
    Wait(()=>optionsField.GetValue(attachedMenu)==null);
    Log("PASS GH2 Options opens modelessly beside the canvas and reuses one instance");
    // Search shortcut through the live listener: two Tab presses open the
    // popup with no wire drag and no origin, and closing it changes nothing.
    try{
     Set(prefsCurrent,"Shortcut",4);
     Set(prefsCurrent,"CustomShortcut","");
     var tryShortcut=listener.GetType().GetMethod("TryShortcut",Flags);
     bool firstTab=(bool)tryShortcut.Invoke(listener,new object[]{"Tab",false,false,false,false});
     bool repeatedTab=(bool)tryShortcut.Invoke(listener,new object[]{"Tab",false,false,false,true});
     bool secondTab=(bool)tryShortcut.Invoke(listener,new object[]{"Tab",false,false,false,false});
     if(!firstTab || !repeatedTab || !secondTab)throw new Exception("Double Tab shortcut was not consumed");
     Wait(()=>Get(listener,"popup")!=null && ((Window)Get(listener,"popup")).Visible);
     var shortcutPopup=(Window)Get(listener,"popup");
     if(Get(shortcutPopup,"origin")!=null)throw new Exception("Shortcut popup must have no wire origin");
     var shortcutQuery=(TextBox)Get(shortcutPopup,"query");
     shortcutQuery.Text="Line Span";
     Wait(()=>((Array)Get(shortcutPopup,"rows")).Length>0);
     var shortcutTop=(string)Get(((Array)Get(shortcutPopup,"rows")).GetValue(0),"Name");
     if(shortcutTop!="Line Span")throw new Exception("Shortcut search top row "+shortcutTop);
     shortcutPopup.Close();
     Wait(()=>Get(listener,"popup")==null);
     // A recorded custom shortcut also opens the same no-wire popup.
     Set(prefsCurrent,"Shortcut",5);Set(prefsCurrent,"CustomShortcut","F5");
     if((bool)tryShortcut.Invoke(listener,new object[]{"F5",false,false,false,false})!=true)
      throw new Exception("Custom F5 shortcut was not consumed");
     Wait(()=>Get(listener,"popup")!=null && ((Window)Get(listener,"popup")).Visible);
     ((Window)Get(listener,"popup")).Close();
     Wait(()=>Get(listener,"popup")==null);
     Log("PASS GH2 double Tab and custom F5 open no-wire search popup");
    }finally{Set(prefsCurrent,"Shortcut",4);Set(prefsCurrent,"CustomShortcut","");}
    menuType.GetMethod("OpenStatistics",Flags).Invoke(attachedMenu,null);
    var statisticsField=menuType.GetField("statistics",Flags);
    Wait(()=>statisticsField.GetValue(attachedMenu)!=null && ((Window)statisticsField.GetValue(attachedMenu)).Visible);
    var shownStats=(Window)statisticsField.GetValue(attachedMenu);
    menuType.GetMethod("OpenStatistics",Flags).Invoke(attachedMenu,null);
    if(!ReferenceEquals(shownStats,statisticsField.GetValue(attachedMenu)))
     throw new Exception("Statistics window must be a single modeless instance");
    shownStats.Close();
    Wait(()=>statisticsField.GetValue(attachedMenu)==null);
    Log("PASS GH2 View statistics opens modelessly and reuses one instance");
   }finally{if(File.Exists(prefsTemp))File.Delete(prefsTemp);}
   // Stage 6: separate GH2 learning store and learned ranking, isolated path.
   var learningType=asm.GetType("WireSensei.GH2.Gh2Learning",true);
   var useLearningPath=learningType.GetMethod("UsePath",Flags);
   var updateLearning=learningType.GetMethod("Update",Flags);
   var getLearningScores=learningType.GetMethod("Scores",Flags);
   var learningTemp=Path.Combine(Path.GetTempPath(),"ws-gh2-"+Guid.NewGuid().ToString("N")+".wslearn");
   try{
    useLearningPath.Invoke(null,new object[]{learningTemp});
    var lpType=asm.GetType("WireSensei.LearningProfile",true);
    var wuType=asm.GetType("WireSensei.WireUse",true);
    var batch=Activator.CreateInstance(lpType,CtorFlags,null,null,null);
    var uses=(System.Collections.IList)Get(batch,"Uses");
    var voteMethod=lpType.GetMethod("Vote",Flags);
    var divideId=new Guid("00000000-f026-4bc0-9d46-37098f6b19fe");
    var dissectId=new Guid("00000000-56a6-4f0c-bee7-d268169d91d2");
    string forward=(string)voteMethod.Invoke(null,new object[]{divideId,0,false,dissectId});
    string backward=(string)voteMethod.Invoke(null,new object[]{dissectId,0,true,divideId});
    for(int i=0;i<10;i++){
     var use=Activator.CreateInstance(wuType,CtorFlags,null,null,null);
     wuType.GetField("Document").SetValue(use,Guid.NewGuid());
     wuType.GetField("Output").SetValue(use,Guid.NewGuid());
     wuType.GetField("Input").SetValue(use,Guid.NewGuid());
     wuType.GetField("Forward").SetValue(use,forward);
     wuType.GetField("Backward").SetValue(use,backward);
     uses.Add(use);
    }
    updateLearning.Invoke(null,new object[]{batch,false,learningTemp});
    if(!File.Exists(learningTemp))throw new Exception("GH2 learning .wslearn file was not written");
    var learned=(System.Collections.IEnumerable)getLearningScores.Invoke(null,new object[]{true});
    int learnedCount=0; bool foundDivided=false;
    foreach(var tip in learned){
     learnedCount++;
     if((Guid)Get(tip,"Owner")==divideId && (int)Get(tip,"Port")==0 && !(bool)Get(tip,"Reverse") &&
        (Guid)Get(tip,"Target")==dissectId && (int)Get(tip,"Files")==10)foundDivided=true;
    }
    if(learnedCount!=2 || !foundDivided)throw new Exception("GH2 learning scores mismatch count="+learnedCount);
    if(getLearningScores.Invoke(null,new object[]{false})!=null)throw new Exception("Statistical ranking off should return no scores");
    // Reload from disk and verify the isolated profile parses again.
    useLearningPath.Invoke(null,new object[]{learningTemp});
    var reloadedScores=(System.Collections.IEnumerable)getLearningScores.Invoke(null,new object[]{true});
    int reloadedCount=0; foreach(var unused in reloadedScores)reloadedCount++;
    if(reloadedCount!=2)throw new Exception("GH2 learning profile reload failed");
    // Profile export / reset / import-and-merge operate only on explicit temp paths.
    var exportPath=Path.Combine(Path.GetTempPath(),"ws-gh2-export-"+Guid.NewGuid().ToString("N")+".wslearn");
    try{
     learningType.GetMethod("ExportTo",Flags).Invoke(null,new object[]{exportPath});
     if(!File.Exists(exportPath))throw new Exception("Learning ExportTo did not write the profile");
     updateLearning.Invoke(null,new object[]{null,true,learningTemp});
     int afterReset=0;foreach(var unused in (System.Collections.IEnumerable)getLearningScores.Invoke(null,new object[]{true}))afterReset++;
     if(afterReset!=0)throw new Exception("Learning reset did not clear the GH2 profile, got "+afterReset);
     var merged=learningType.GetMethod("ImportAndMerge",Flags).Invoke(null,new object[]{exportPath});
     var mergedUses=(System.Collections.ICollection)Get(merged,"Uses");
     if(mergedUses.Count!=10)throw new Exception("Learning import-and-merge did not restore uses: "+mergedUses.Count);
     int afterMerge=0;foreach(var unused in (System.Collections.IEnumerable)getLearningScores.Invoke(null,new object[]{true}))afterMerge++;
     if(afterMerge!=2)throw new Exception("Learning import-and-merge did not restore scores: "+afterMerge);
     Log("PASS GH2 learning profile export, reset and import-and-merge in isolated files");
    }finally{if(File.Exists(exportPath))File.Delete(exportPath);}
    // Apply the learned scores to an independent RankingJob snapshot and
    // verify Divide By Count's Point output now suggests Dissect Point first.
    var catalogForLearning=Get(job,"Catalog");
    var entryType=asm.GetType("WireSensei.Entry",true);
    var listType=typeof(List<>).MakeGenericType(entryType);
    var copiedCatalog=Activator.CreateInstance(listType,new object[]{catalogForLearning});
    var jobType=asm.GetType("WireSensei.RankingJob",true);
    var testJob=Activator.CreateInstance(jobType,CtorFlags,null,null,null);
    Set(testJob,"Catalog",copiedCatalog);
    var registerField=jobType.GetField("RegisterRules",Flags);
    var rulesType=asm.GetType("WireSensei.GH2.NativeRules",true);
    Set(testJob,"RegisterRules",Delegate.CreateDelegate(registerField.FieldType,rulesType.GetMethod("Register",Flags)));
    Set(testJob,"Learned",learned);
    jobType.GetMethod("Run",Flags).Invoke(testJob,null);
    if(Get(testJob,"Error") is Exception learningError)throw learningError;
    var resultCache=Get(testJob,"Result");
    var contextType=asm.GetType("WireSensei.Context",true);
    var pointContext=contextType.GetMethod("ByAlias",Flags).Invoke(null,new object[]{"pt"});
    var learnedTips=(System.Collections.IEnumerable)resultCache.GetType().GetMethod("Tips",Flags).Invoke(resultCache,new object[]{divideId,0,pointContext,false,true});
    object firstTip=null; foreach(var tipEntry in learnedTips){firstTip=tipEntry;break;}
    if(firstTip==null || (string)Get(firstTip,"Name")!="Dissect Point")
     throw new Exception("GH2 learned ranking did not promote Dissect Point");
    Log("PASS GH2 separate learning profile .wslearn and learned ranking");
    // UI phase: the modeless statistics window reads the separate GH2
    // profile and lists the two learned directions.
    var statsType=asm.GetType("WireSensei.GH2.StatisticsForm",true);
    var stats=(Form)Activator.CreateInstance(statsType,CtorFlags,null,null,null);
    try{
     int statCount=(int)statsType.GetProperty("VisibleRowCount",Flags).GetValue(stats,null);
     if(stats.Icon==null)throw new Exception("Statistics window is missing the WireSensei icon");
     string statSummary=(string)statsType.GetProperty("SummaryText",Flags).GetValue(stats,null);
     var statRows=(System.Collections.IEnumerable)Get(Get(stats,"view"),"all");
     foreach(var row in statRows){
      string expectedPort=(Guid)Get(row,"SourceId")==divideId?"Input 1":"Output 1";
      if((string)Get(row,"TargetPort")!=expectedPort)throw new Exception("Incorrect target port on statistics row");
     }
     if(statCount!=2)throw new Exception("Statistics window expected 2 learned directions, got "+statCount);
     if(!statSummary.Contains("recorded wires") || !statSummary.Contains("statistical ranking on"))
      throw new Exception("Statistics summary missing learning state: "+statSummary);
     // Filtering by a component name narrows the visible rows.
     var statFilter=(TextBox)Get(stats,"filter");
     statFilter.Text="Dissect";
     statCount=(int)statsType.GetProperty("VisibleRowCount",Flags).GetValue(stats,null);
     if(statCount!=2)throw new Exception("Statistics filter should keep matching learned directions");
     statFilter.Text="does-not-exist";
     statCount=(int)statsType.GetProperty("VisibleRowCount",Flags).GetValue(stats,null);
     if(statCount!=0)throw new Exception("Statistics filter should remove non-matching directions");
     Log("PASS GH2 statistics window reads separate profile and filters");
    }finally{if(stats.Visible)stats.Close();else stats.Dispose();}
    // UI phase: About dialog is the branded custom-painted card, shown modally
    // in the test so its real layout and states are captured and asserted
    // (the previous test only constructed it and missed the clipped footer).
    var aboutType=asm.GetType("WireSensei.GH2.AboutDialog",true);
    var about=(Dialog)Activator.CreateInstance(aboutType,CtorFlags,null,null,null);
    try{
     if(about.Title!="About WireSensei")
      throw new Exception("About dialog metadata mismatch");
     // Branding: real symbol icon, inline symbol and full logo must be embedded in the RHP and applied.
     var brandingType=asm.GetType("WireSensei.GH2.Branding",true);
     var appIcon=brandingType.GetProperty("AppIcon",Flags).GetValue(null,null);
     var symbol=brandingType.GetProperty("Symbol",Flags).GetValue(null,null);
     var fullLogo=brandingType.GetProperty("FullLogo",Flags).GetValue(null,null);
     if(appIcon==null || symbol==null || fullLogo==null)throw new Exception("Embedded WireSensei branding assets did not load");
     var resourceNames=asm.GetManifestResourceNames();
     foreach(var requiredResource in new[]{"WireSensei.Branding.App.ico","WireSensei.Branding.Symbol.png","WireSensei.Branding.Full.png"})
      if(!resourceNames.Contains(requiredResource))throw new Exception("Embedded branding resource missing: "+requiredResource);
     var symbolSize=((Bitmap)symbol).Size; var fullSize=((Bitmap)fullLogo).Size;
     if(symbolSize.Width!=96 || symbolSize.Height!=96 || fullSize.Width!=720 || fullSize.Height!=480)
      throw new Exception("Branding image sizes mismatch "+symbolSize+" "+fullSize);
     if(about.Icon==null)throw new Exception("About dialog is missing the WireSensei icon");
     // Sampled artwork cream (253,247,240) so the logo bitmap blends without a seam.
     if(about.BackgroundColor.ToArgb()!=unchecked((int)0xFFFDF7F0))
      throw new Exception("About dialog background should match the sampled brand cream, got "+about.BackgroundColor);
     var aboutContent=(string)Get(about,"versionLine");
     var aboutLicense=(string)Get(about,"licenseLine");
     if(!aboutContent.Contains("0.3.0 beta") || aboutContent.Contains("0.3.0.0") || !aboutLicense.Contains("GNU GPL"))throw new Exception("About content missing version/license: "+aboutContent);
     var aboutLinks=(string[])Get(about,"linkTexts");
     if(aboutLinks.Length!=4)throw new Exception("About links missing");
     var aboutLinkRects=(RectangleF[])Get(about,"linkRects");
     var aboutLogo=(RectangleF)Get(about,"logoRect");
     var aboutVersion=(RectangleF)Get(about,"versionRect");
     var aboutAuthor=(RectangleF)Get(about,"authorRect");
     var aboutInspiration=(RectangleF)Get(about,"inspirationRect");
     var aboutLicenseRect=(RectangleF)Get(about,"licenseRect");
     var aboutNote=(RectangleF)Get(about,"noteRect");
     var aboutButton=(RectangleF)Get(about,"buttonRect");
     var aboutClient=new RectangleF(0,0,about.ClientSize.Width,about.ClientSize.Height);
     var aboutOrdered=new[]{aboutLogo,aboutVersion,aboutAuthor,aboutLinkRects[0],aboutLinkRects[1],aboutLinkRects[2],aboutLinkRects[3],aboutInspiration,aboutLicenseRect,aboutNote,aboutButton};
     foreach(var r in aboutOrdered){
      if(r.Width<=0 || r.Height<=0)throw new Exception("About rect empty: "+r);
      if(!aboutClient.Contains(r))throw new Exception("About rect outside client ("+aboutClient+"): "+r);
     }
     for(int i=1;i<aboutOrdered.Length;i++)
      if(aboutOrdered[i].Top<aboutOrdered[i-1].Bottom-0.01f)throw new Exception("About rect overlap/order between "+(i-1)+" and "+i);
     if(about.ClientSize.Width!=472 || about.ClientSize.Height<480 || about.ClientSize.Height>720)
      throw new Exception("About size unexpected "+about.ClientSize);
     // Keyboard focus walks links 0..3 then Close and wraps (no mouse needed).
     var cycleFocus=aboutType.GetMethod("CycleFocus",Flags);
     cycleFocus.Invoke(about,new object[]{false});
     if((int)Get(about,"focusLink")!=0)throw new Exception("First Tab should focus link 0");
     cycleFocus.Invoke(about,new object[]{false});
     if((int)Get(about,"focusLink")!=1)throw new Exception("Second Tab should focus link 1");
     cycleFocus.Invoke(about,new object[]{true});
     if((int)Get(about,"focusLink")!=0)throw new Exception("Shift+Tab should return to link 0");
     for(int i=0;i<4;i++)cycleFocus.Invoke(about,new object[]{false});
     if((bool)Get(about,"focusClose")!=true)throw new Exception("Tab past last link should focus Close");
     // Leave focus cleared so the first capture is the plain default state.
     Set(about,"focusLink",-1);Set(about,"focusClose",false);
     // Fresh captures while the dialog is shown modally: default then hover+focus.
     string aboutPath=Path.Combine(Path.GetDirectoryName(log),"GH2-About.png");
     string aboutStatesPath=Path.Combine(Path.GetDirectoryName(log),"GH2-About-States.png");
     var aboutErrors=new System.Text.StringBuilder();
     System.Threading.Tasks.Task.Run(async ()=>{
      try{
       await System.Threading.Tasks.Task.Delay(700);
       Eto.Forms.Application.Instance.AsyncInvoke(()=>{
        try{
         Capture(about,aboutPath);
         Set(about,"hoverLink",1);Set(about,"focusLink",1);Set(about,"hoverClose",true);Set(about,"focusClose",true);
         var view=(Control)Get(about,"view");view.Invalidate();
        }catch(Exception ex){aboutErrors.AppendLine("capture1 "+ex.Message);}
       });
       await System.Threading.Tasks.Task.Delay(450);
       Eto.Forms.Application.Instance.AsyncInvoke(()=>{
        try{Capture(about,aboutStatesPath);}catch(Exception ex){aboutErrors.AppendLine("capture2 "+ex.Message);}
        try{about.Close();}catch{}
       });
       await System.Threading.Tasks.Task.Delay(5000);
       Eto.Forms.Application.Instance.AsyncInvoke(()=>{try{if(about.Visible)about.Close();}catch{}});
      }catch(Exception ex){aboutErrors.AppendLine("task "+ex.Message);}
     });
     about.ShowModal();
     if(aboutErrors.Length>0)throw new Exception("About capture failed: "+aboutErrors);
     if(!File.Exists(aboutPath) || !File.Exists(aboutStatesPath))
      throw new Exception("About captures missing ("+aboutPath+", "+aboutStatesPath+")");
     Log("PASS GH2 four link rows, logo and Close button are hovered and visibly focused");
     Log("PASS GH2 branded About dialog shown modally: "+about.ClientSize+" logo="+aboutLogo+" button="+aboutButton);
    }finally{if(about.Visible)about.Close();else about.Dispose();}
   }finally{
    useLearningPath.Invoke(null,new object[]{null});
    if(File.Exists(learningTemp))File.Delete(learningTemp);
   }
   Log("Plugins "+string.Join(", ",ObjectProxies.Proxies.Select(p=>p.Plugin?.Name).Distinct()));
   var flex=ObjectProxies.Proxies.Where(p=>p.Plugin?.Location?.IndexOf("Flexibility",StringComparison.OrdinalIgnoreCase)>=0 && !p.Obsolete && p.Nomen.Rank!=Grasshopper2.UI.Rank.Hidden).ToArray();
   Log("Flexibility "+flex.Length+" "+string.Join(", ",flex.Take(20).Select(p=>p.Nomen.Name)));
   using(var canvas=new Grasshopper2.UI.Canvas.Canvas()){
   var previous=canvas.Document;
   var doc=Document.NewActiveDocument();
   try{
    canvas.Document=doc;
    if(canvas.Document!=doc || doc.Objects.Count!=0 || doc==original)throw new Exception("Need isolated document");
    Component Add(string id,int x){
     var c=(Component)ObjectProxies.FindById(new Guid(id)).Emit(null);
     if(!doc.Objects.Add(c,new PointF(x,260)))throw new Exception("Seed failed");
     return c;
    }
    var divide=Add("00000000-f026-4bc0-9d46-37098f6b19fe",240);
    var poly=Add("00000000-6aaa-4a27-833e-f663e666b121",670);
    string[] aliases={"polyline","amplitude","shatter","divide curve"};
    string[] expected={"Polyline From Points","Resize Vector","Shatter Curve","Divide By Count"};
    var palette=asm.GetType("WireSensei.GH2.Palette",true);
    var placement=asm.GetType("WireSensei.GH2.Placement",true).GetMethod("Add",Flags);
    for(int i=0;i<4;i++){
     bool rev=i==3;
     var port=rev?poly.Parameters.Inputs.First():divide.Parameters.Outputs.ElementAt(i);
     var pick=new Pick{Place=e=>placement.Invoke(null,new object[]{canvas,port,rev,new PointF(455,420),e})};
     var callback=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,pick,typeof(Pick).GetMethod("Select"));
     var view=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,port,rev,callback},null);
     try{
      palette.GetMethod("Open",Flags).Invoke(view,new object[]{editor,new PointF(350,320)});
      string Top(){var row=((Array)Get(view,"rows")).GetValue(0);return (string)Get(row,"Name");}
      if(Top()!=expected[i])throw new Exception("Unexpected suggestion "+Top());
      var query=(TextBox)Get(view,"query");
      var control=query.ControlObject as System.Windows.UIElement;
      if(control!=null){
       var input=new System.Windows.Input.TextComposition(System.Windows.Input.InputManager.Current,control,aliases[i].Substring(0,1));
       var ev=new System.Windows.Input.TextCompositionEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,input){RoutedEvent=System.Windows.Input.TextCompositionManager.TextInputEvent};
       var alpha=view.Opacity;
       control.RaiseEvent(ev);
       Log("WPF text event alpha="+alpha+" control="+control.GetType().Name+" text="+query.Text);
       if(alpha>=1 || query.Text!=aliases[i].Substring(0,1))throw new Exception("Early text event failed");
      }else throw new Exception("Expected WPF text control");
      query.Text=aliases[i];
      if(Top()!=expected[i])throw new Exception("Alias mismatch "+Top());
      palette.GetMethod("Accept",Flags).Invoke(view,null);
      void Check(bool placed){
       int n=placed?1:0;
       if(doc.Objects.Count!=2+n || doc.Objects.AllWires.Count()!=n || (rev?port.Inputs:port.Outputs).Count!=n)
        throw new Exception("Unexpected graph for "+aliases[i]+" objects="+doc.Objects.Count+" wires="+doc.Objects.AllWires.Count());
      }
      Check(true);doc.Undo.Undo();Check(false);doc.Undo.Redo();Check(true);doc.Undo.Undo();Check(false);
      Log("PASS "+port.Nomen.Name+" / "+expected[i]+" placement, undo, redo");
     }finally{if(view.Visible)view.Close();}
    }
    // Stage 3 checks: verified GH2 alias/symbol table, shared query grammar
    // and host context filters using the real captured catalog and palette.
    var catalogRaw=Get(job,"Catalog");
    var searchType=asm.GetType("WireSensei.Search",true);
    var findText=searchType.GetMethods(Flags).First(m=>m.Name=="Find" && m.GetParameters().Length==2 &&
      m.GetParameters()[1].ParameterType==typeof(string));
    string[] SearchNames(string query){
     var found=(System.Collections.IEnumerable)findText.Invoke(null,new object[]{catalogRaw,query});
     var names=new List<string>();
     if(found!=null)foreach(var item in found)names.Add((string)Get(item,"Name"));
     return names.ToArray();
    }
    Guid IdOf(object item)=>(Guid)item.GetType().GetProperty("Id").GetValue(item);
    string TopName(string query){var n=SearchNames(query);return n.Length==0?null:n[0];}
    var termTargets=new Dictionary<string,List<Guid>>(StringComparer.OrdinalIgnoreCase);
    var termEntries=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    int aliasEntryCount=0;
    foreach(var item in ((System.Collections.IEnumerable)catalogRaw).Cast<object>()){
     var terms=Get(item,"Terms") as string[];
     if(terms==null || terms.Length==0)continue;
     aliasEntryCount++;
     foreach(var term in terms){
      List<Guid> ids;
      if(!termTargets.TryGetValue(term,out ids))termTargets[term]=ids=new List<Guid>();
      ids.Add(IdOf(item));
      termEntries[term]=(string)Get(item,"Name");
     }
    }
    string[] symbols={"+","-","*","\u00D7","/","\u00F7",">","<"};
    string[] symbolNames={"Addition","Subtraction","Multiplication","Multiplication","Division","Division","Greater Than","Less Than"};
    for(int i=0;i<symbols.Length;i++){
     if(!termTargets.ContainsKey(symbols[i]) || termTargets[symbols[i]].Count!=1)
      throw new Exception("Symbol mapping not unique or missing: "+symbols[i]);
     if(termEntries[symbols[i]]!=symbolNames[i])
      throw new Exception("Symbol "+symbols[i]+" maps to "+termEntries[symbols[i]]);
     var top=TopName(symbols[i]);
     if(top!=symbolNames[i])throw new Exception("Symbol search "+symbols[i]+" top "+top);
    }
    if(termEntries["Shatter"]!="Shatter Curve")
     throw new Exception("Shatter must map to Shatter Curve, got "+termEntries["Shatter"]);
    var shatterNames=SearchNames("shatter");
    if(shatterNames.Length==0 || shatterNames[0]!="Shatter Curve")
     throw new Exception("Shatter search top "+(shatterNames.Length==0?"none":shatterNames[0]));
    if(TopName("amplitude")!="Resize Vector" || TopName("divide curve")!="Divide By Count")
     throw new Exception("Existing GH2 aliases broken");
    Log("PASS GH2 verified aliases/symbols entries="+aliasEntryCount+" terms="+termTargets.Count);
    var contextPick=new Pick{Place=e=>{}};
    var contextCallback=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,contextPick,typeof(Pick).GetMethod("Select"));
    var contextView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,contextCallback},null);
    try{
     palette.GetMethod("Open",Flags).Invoke(contextView,new object[]{editor,new PointF(350,320)});
     var contextQuery=(TextBox)Get(contextView,"query");
     Array ContextRows(string q){contextQuery.Text=q;return (Array)Get(contextView,"rows");}
     string ContextTop(string q){var arr=ContextRows(q);return arr.Length==0?null:(string)Get(arr.GetValue(0),"Name");}
     void CheckContext(string q,Func<object,bool> ok,string label){
      var arr=ContextRows(q);
      if(arr.Length==0)throw new Exception("Context query returned no rows: "+q);
      foreach(var row in arr)if(!ok(row))throw new Exception("Context query "+q+" failed "+label+": "+Get(row,"Name"));
     }
     if(ContextTop("@cr div")!="Divide By Count")throw new Exception("@cr div top "+ContextTop("@cr div"));
     if(ContextTop("@tr move")!="Move")throw new Exception("@tr move top "+ContextTop("@tr move"));
     if(ContextTop("@vc amplitude")!="Resize Vector")throw new Exception("@vc amplitude top "+ContextTop("@vc amplitude"));
     CheckContext("@cr",r=>string.Equals((string)Get(r,"Category"),"Curve",StringComparison.OrdinalIgnoreCase),"Curve chapter");
     CheckContext("@tr",r=>string.Equals((string)Get(r,"Category"),"Transform",StringComparison.OrdinalIgnoreCase),"Transform chapter");
     CheckContext("@vc",r=>string.Equals((string)Get(r,"Category"),"Vector",StringComparison.OrdinalIgnoreCase),"Vector chapter");
     CheckContext("@sf",r=>string.Equals((string)Get(r,"Category"),"Surface",StringComparison.OrdinalIgnoreCase),"Surface chapter");
     CheckContext("@br",r=>string.Equals((string)Get(r,"Category"),"Surface",StringComparison.OrdinalIgnoreCase),"Brep/surface chapter");
     CheckContext("@me",r=>string.Equals((string)Get(r,"Category"),"Mesh",StringComparison.OrdinalIgnoreCase),"Mesh chapter");
     CheckContext("@dp",r=>string.Equals((string)Get(r,"Category"),"Display",StringComparison.OrdinalIgnoreCase),"Display chapter");
     CheckContext("@nu",r=>string.Equals((string)Get(r,"Category"),"Maths",StringComparison.OrdinalIgnoreCase),"Maths chapter");
     CheckContext("@tx",r=>string.Equals((string)Get(r,"Category"),"Text",StringComparison.OrdinalIgnoreCase),"Text chapter");
     CheckContext("@da",r=>string.Equals((string)Get(r,"Category"),"Data",StringComparison.OrdinalIgnoreCase) || string.Equals((string)Get(r,"Category"),"Params",StringComparison.OrdinalIgnoreCase),"Data/Params chapters");
     CheckContext("@dt",r=>string.Equals((string)Get(r,"Category"),"Data",StringComparison.OrdinalIgnoreCase) && string.Equals((string)Get(r,"Section"),"Tree",StringComparison.OrdinalIgnoreCase),"Tree section");
     CheckContext("@li",r=>string.Equals((string)Get(r,"Category"),"Data",StringComparison.OrdinalIgnoreCase) && !string.Equals((string)Get(r,"Section"),"Tree",StringComparison.OrdinalIgnoreCase),"List data branch");
     CheckContext("@dm",r=>string.Equals((string)Get(r,"Category"),"Vector",StringComparison.OrdinalIgnoreCase) && string.Equals((string)Get(r,"Section"),"Interval",StringComparison.OrdinalIgnoreCase),"Interval section");
     var pointIds=new HashSet<Guid>(new[]{
      new Guid("00000000-56a6-4f0c-bee7-d268169d91d2"),new Guid("00000000-e9e2-4ab0-b3de-831b9afbe05a"),
      new Guid("00000000-801d-43e6-a3e4-2d3bcd04aebb"),new Guid("00000000-6aaa-4a27-833e-f663e666b121"),
      new Guid("00000000-8dbc-465b-9adb-196db360f8ff"),new Guid("00000000-2dc1-4223-9ebd-f20a3d8d7256")});
     CheckContext("@pt",r=>pointIds.Contains(IdOf(r)),"verified point IDs");
     // Curated @: lists use the shared GH1 directional names mapped onto
     // installed GH2 components/aliases, not the whole chapter.
     if(ContextRows("@:cr").Length==0 || ContextTop("@:cr div")!="Divide By Count")
      throw new Exception("@:cr curated list mismatch top="+ContextTop("@:cr div"));
     if(ContextRows("@:pt").Length==0 || ContextTop("@:pt")!="Dissect Point")
      throw new Exception("@:pt curated list mismatch top="+ContextTop("@:pt"));
     if(ContextRows("@:nu").Length==0 || ContextTop("@:nu")!="Addition")
      throw new Exception("@:nu curated list mismatch top="+ContextTop("@:nu"));
     if(ContextRows("@zz").Length!=0)throw new Exception("Unknown context should give no rows");
     Log("PASS palette shared query grammar and GH2 context tokens");
    }finally{if(contextView.Visible)contextView.Close();}
    // Content-aware typed search matrix through the real popup query box:
    // reported cases (z, cnr) plus the general rules behind them (whole name
    // words, significant-word acronyms, description words) and GH2 native
    // search enrichment. No fixture names are special-cased in product code.
    var searchPick=new Pick{Place=e=>{}};
    var searchCallback=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,searchPick,typeof(Pick).GetMethod("Select"));
    var searchView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,searchCallback},null);
    try{
     palette.GetMethod("Open",Flags).Invoke(searchView,new object[]{editor,new PointF(350,320)});
     var searchQuery=(TextBox)Get(searchView,"query");
     string[] SearchRows(string q,int n){
      searchQuery.Text=q;
      var arr=(Array)Get(searchView,"rows");
      var names=new List<string>();
      for(int i=0;i<Math.Min(n,arr.Length);i++)names.Add((string)Get(arr.GetValue(i),"Name"));
      return names.ToArray();
     }
     var zRows=SearchRows("z",12);
     if(zRows.Length==0 || zRows[0]!="World Z")throw new Exception("Query z top must be World Z, got "+(zRows.Length==0?"none":zRows[0]));
     if(!zRows.Contains("Split Box Z"))throw new Exception("Query z should include other whole-word Z components");
     var cnrRows=SearchRows("cnr",12);
     Log("SEARCH cnr rows=["+string.Join(", ",cnrRows)+"]");
     if(cnrRows.Length==0 || cnrRows[0]!="Circle From Normal")throw new Exception("Query cnr top must be Circle From Normal, got "+(cnrRows.Length==0?"none":cnrRows[0]));
     // GH2's own search returns Circle Radius first for "cnr"; native hits are
     // appended after the shared acronym hit as enrichment, in native order.
     if(!cnrRows.Contains("Circle Radius"))throw new Exception("Query cnr missing native-enriched Circle Radius row");
     if((SearchRows("world z",3).FirstOrDefault()??"")!="World Z")throw new Exception("world z top mismatch "+(SearchRows("world z",3).FirstOrDefault()??"none"));
     if((SearchRows("dbd",3).FirstOrDefault()??"")!="Divide By Distance")throw new Exception("dbd acronym top mismatch "+(SearchRows("dbd",3).FirstOrDefault()??"none"));
     if((SearchRows("amplitude",3).FirstOrDefault()??"")!="Resize Vector")throw new Exception("amplitude alias broken");
     if((SearchRows("divide curve",3).FirstOrDefault()??"")!="Divide By Count")throw new Exception("divide curve alias broken");
     if((SearchRows("@cr div",3).FirstOrDefault()??"")!="Divide By Count")throw new Exception("@cr div context broken");
     if((SearchRows("@tr move",3).FirstOrDefault()??"")!="Move")throw new Exception("@tr move context broken");
     if((SearchRows("+",3).FirstOrDefault()??"")!="Addition")throw new Exception("symbol + broken");
     Log("PASS content-aware search z=["+string.Join(", ",zRows.Take(4))+"] cnr=["+string.Join(", ",cnrRows.Take(4))+"]");
     // UI-thread cost: ordinary queries stay on the shared fast path; only
     // sparse queries call GH2 native search (then repeat hits are cached).
     var swCommon=Stopwatch.StartNew();
     for(int i=0;i<20;i++)SearchRows(i%2==0?"divide":"circle",12);
     swCommon.Stop();
     Log("TIMING palette refresh common queries average ms "+(swCommon.ElapsedMilliseconds/20.0).ToString("0.00"));
     var nativeCacheObj=Get(searchView,"nativeCache");
     nativeCacheObj.GetType().GetMethod("Clear").Invoke(nativeCacheObj,null);
     var swSparse=Stopwatch.StartNew();
     SearchRows("cnr",12);
     swSparse.Stop();
     var swSparseHit=Stopwatch.StartNew();
     for(int i=0;i<10;i++)SearchRows("cnr",12);
     swSparseHit.Stop();
     Log("TIMING sparse query first refresh ms "+swSparse.ElapsedMilliseconds+" cached refresh average ms "+(swSparseHit.ElapsedMilliseconds/10.0).ToString("0.00"));
     var hostSearchType=asm.GetType("WireSensei.GH2.HostSearch",true);
     var hostFind=hostSearchType.GetMethod("Find",Flags);
     var swHost=Stopwatch.StartNew();
     for(int i=0;i<5;i++)hostFind.Invoke(null,new object[]{"cnr",catalogRaw});
     swHost.Stop();
     Log("TIMING HostSearch.Find native call average ms "+(swHost.ElapsedMilliseconds/5.0).ToString("0.00"));
    }finally{if(searchView.Visible)searchView.Close();}
    // UI phase: the existing delayed-selected-row checks run in the Sidebar
    // layout; the default Grasshopper layout previews only on hover.
    Set(prefsCurrent,"Layout",0);
    // Stage 4 checks: fixed preview pane, delayed UI-thread render, bounded
    // cache hit, stale hover cancellation and cached-null metadata fallback.
    var previewPick=new Pick{Place=e=>{}};
    var previewCallback=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,previewPick,typeof(Pick).GetMethod("Select"));
    var previewView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,previewCallback},null);
    // Start from an empty shared cache so pending-delay expectations are deterministic.
    Get(previewView,"previews").GetType().GetMethod("Clear",Flags).Invoke(Get(previewView,"previews"),null);
    void SetField(object obj,string field,object value)=>obj.GetType().GetField(field,Flags).SetValue(obj,value);
    bool PumpUntil(Func<bool> done,int timeoutMs){
     var sw=Stopwatch.StartNew();
     while(!done() && sw.ElapsedMilliseconds<timeoutMs){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(10);}
     return done();
    }
    try{
     palette.GetMethod("Open",Flags).Invoke(previewView,new object[]{editor,new PointF(350,320)});
     var previewQuery=(TextBox)Get(previewView,"query");
     previewQuery.Text="divide";
     var previewRows=(Array)Get(previewView,"rows");
     if(previewRows.Length<2)throw new Exception("Preview test needs at least two rows, got "+previewRows.Length);
     // Opening/filtering schedules the selected row after the dwell delay.
     if(!(bool)Get(previewView,"previewPending"))throw new Exception("New preview should start in delayed pending state");
     if(!PumpUntil(()=>!(bool)Get(previewView,"previewPending") && Get(previewView,"previewImage")!=null,4000))
      throw new Exception("Delayed preview render timed out");
     var firstEntry=previewRows.GetValue(0);
     if(!ReferenceEquals(Get(previewView,"previewEntry"),firstEntry))throw new Exception("Preview pane target mismatch");
     var firstBitmap=(Bitmap)Get(previewView,"previewImage");
     if(firstBitmap==null || firstBitmap.Width<=0 || firstBitmap.Height<=0)throw new Exception("Preview bitmap is empty");
     if(string.IsNullOrWhiteSpace((string)Get(firstEntry,"Info")))throw new Exception("Catalog entry is missing preview metadata description");
     Log("PASS preview delayed render "+Get(firstEntry,"Name")+" "+firstBitmap.Width+"x"+firstBitmap.Height);
     // Hovering a new row before the dwell timer resolves must cancel the old
     // request and preview only the latest row.
     SetField(previewView,"hover",1);
     previewView.GetType().GetMethod("QueuePreview",Flags).Invoke(previewView,null);
     if(!(bool)Get(previewView,"previewPending"))throw new Exception("Uncached hover target should be pending");
     int latestIndex=previewRows.Length>2?2:1;
     if(previewRows.Length>2){
      SetField(previewView,"hover",2);
      previewView.GetType().GetMethod("QueuePreview",Flags).Invoke(previewView,null);
     }
     if(!PumpUntil(()=>!(bool)Get(previewView,"previewPending") && Get(previewView,"previewImage")!=null,4000))
      throw new Exception("Hover preview timed out");
     if(!ReferenceEquals(Get(previewView,"previewEntry"),previewRows.GetValue(latestIndex)))
      throw new Exception("Stale hover request replaced the current preview target");
     // Returning to the cached first row is immediate and reuses the bitmap.
     SetField(previewView,"hover",0);
     previewView.GetType().GetMethod("QueuePreview",Flags).Invoke(previewView,null);
     if((bool)Get(previewView,"previewPending"))throw new Exception("Cached preview should resolve immediately");
     if(!ReferenceEquals((Bitmap)Get(previewView,"previewImage"),firstBitmap))throw new Exception("Cached preview bitmap was not reused");
     // A cached null draw result must immediately use metadata fallback.
     var previewsObj=Get(previewView,"previews");
     previewsObj.GetType().GetMethod("Store",Flags).Invoke(previewsObj,new object[]{(Guid)IdOf(firstEntry),null});
     previewView.GetType().GetMethod("QueuePreview",Flags).Invoke(previewView,null);
     if((bool)Get(previewView,"previewPending") || Get(previewView,"previewImage")!=null)
      throw new Exception("Cached null preview should use metadata fallback immediately");
     System.Windows.Forms.Application.DoEvents();
     // Unknown context clears the preview pane completely.
     previewQuery.Text="@zz";
     if(Get(previewView,"previewEntry")!=null || Get(previewView,"previewImage")!=null)
      throw new Exception("Empty result should clear preview pane");
     Log("PASS preview cache hit, stale hover cancellation and metadata fallback");
    }finally{if(previewView.Visible)previewView.Close();}
    // PreviewCache keeps at most 64 bitmaps and disposes evicted entries.
    var cacheType=asm.GetType("WireSensei.GH2.PreviewCache",true);
    var cacheObj=Activator.CreateInstance(cacheType,CtorFlags,null,null,null);
    try{
     var cacheStore=cacheType.GetMethod("Store",Flags);
     var cacheTry=cacheType.GetMethod("TryGet",Flags);
     var capacity=(int)cacheType.GetField("Capacity",Flags).GetRawConstantValue();
     var ids=new List<Guid>();
     for(int i=0;i<=capacity;i++){
      var id=Guid.NewGuid();ids.Add(id);
      cacheStore.Invoke(cacheObj,new object[]{id,new Bitmap(4,4,PixelFormat.Format32bppRgba)});
     }
     var items=(System.Collections.ICollection)Get(cacheObj,"items");
     if(capacity!=64 || items.Count!=64)throw new Exception("Preview cache capacity mismatch count="+items.Count);
     var tryArgs=new object[]{ids[0],null};
     if((bool)cacheTry.Invoke(cacheObj,tryArgs))throw new Exception("Oldest preview should be evicted");
     var hitArgs=new object[]{ids[ids.Count-1],null};
     if(!(bool)cacheTry.Invoke(cacheObj,hitArgs) || hitArgs[1]==null)throw new Exception("Newest preview should remain cached");
     Log("PASS preview cache LRU capacity="+capacity);
    }finally{((IDisposable)cacheObj).Dispose();}
    cacheType.GetMethod("Clear",Flags).Invoke(Get(previewView,"previews"),null);
    // Exercise every design and preview layout against the running host.
    for(int design=0;design<3;design++){
     for(int layout=0;layout<3;layout++){
      Set(prefsCurrent,"Layout",layout);Set(prefsCurrent,"Design",design);
      var view=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,previewCallback},null);
      try{
       palette.GetMethod("Open",Flags).Invoke(view,new object[]{editor,new PointF(350,320)});
       ((TextBox)Get(view,"query")).Text="divide";
       int list=design==0?254:280;
       int width=list+(layout==2?0:8+(layout==0?224:176));
       if(view.ClientSize.Width!=width)throw new Exception("Popup width mismatch "+view.ClientSize.Width+" vs "+width);
       if((int)Get(view,"visibleRows")!=(design==0?12:design==1?9:8))throw new Exception("Incorrect visible row count");
       // 0.2.20 (edited Minimal/Soft popup SVGs): both designs removed the
       // status line. Minimal fits 9 x 31 px rows from y=43 with no hairlines;
       // Soft moves its 8 rows down to y=60 and x=7, gives the list card a
       // 16 px fillet and the search field a 14 px near-capsule radius.
       var viewTheme=Get(view,"theme");
       if(design==0){
        if((int)Get(view,"listTop")!=0 || (int)Get(view,"searchTop")!=300 || (int)Get(view,"searchLeft")!=0 || (int)Get(view,"searchHeight")!=26 || (int)Get(view,"queryTop")!=303 || (int)Get(view,"searchWidth")!=254)
         throw new Exception("Grasshopper native full-width bottom search geometry mismatch");
        if(((Color)Get(viewTheme,"Paper")).ToArgb()!=unchecked((int)0xFFDEE2E6) || ((Color)Get(viewTheme,"SelectionBottom")).ToArgb()!=unchecked((int)0xFF96C8FF) || ((Color)Get(viewTheme,"SearchFill")).ToArgb()!=unchecked((int)0xFFFFFFFF))
         throw new Exception("Grasshopper native tokens mismatch");
        if(Math.Abs((float)Get(viewTheme,"SearchBorderWidth"))>0.01f || ((Color)Get(viewTheme,"SearchBorder")).A!=0 || (bool)Get(viewTheme,"SearchUnderline"))
         throw new Exception("Grasshopper native search strip must have no outline, fillet or underline");
       }else if(design==1){
        if((int)Get(view,"listTop")!=43 || (int)Get(view,"rowHeight")!=31 || (int)Get(view,"visibleRows")!=9 || (int)Get(view,"listHeight")!=279 || (int)Get(view,"searchTop")!=326 || (int)Get(view,"searchLeft")!=12 || (int)Get(view,"searchHeight")!=34 || (int)Get(view,"queryTop")!=333)
         throw new Exception("Minimal 9-row / bottom-search geometry mismatch");
        if(((Color)Get(viewTheme,"Accent")).ToArgb()!=unchecked((int)0xFF2F6FED) || ((Color)Get(viewTheme,"SearchBorder")).ToArgb()!=unchecked((int)0xFF2F6FED) || ((Color)Get(viewTheme,"SelectionBar")).ToArgb()!=unchecked((int)0xFF2F6FED))
         throw new Exception("Minimal default blue tokens mismatch");
        if(!(bool)Get(viewTheme,"SearchUnderline") || (bool)Get(viewTheme,"ShowsSectionLabel") || Math.Abs((float)Get(viewTheme,"SearchBorderWidth")-2f)>0.01f || Math.Abs((float)Get(viewTheme,"ListCardRadius")-2f)>0.01f || Math.Abs((float)Get(viewTheme,"CardRadius")-2f)>0.01f)
         throw new Exception("Minimal bottom underline or caption tokens mismatch");
       }else{
        if((int)Get(view,"listTop")!=60 || (int)Get(view,"rowHeight")!=32 || (int)Get(view,"visibleRows")!=8 || (int)Get(view,"listHeight")!=256 || (int)Get(view,"searchTop")!=326 || (int)Get(view,"searchLeft")!=12 || (int)Get(view,"searchHeight")!=34 || (int)Get(view,"queryTop")!=333)
         throw new Exception("Soft 8-row / bottom-search geometry mismatch");
        if(((Color)Get(viewTheme,"SearchBorder")).ToArgb()!=unchecked((int)0xFF1C7ED6) || ((Color)Get(viewTheme,"SelectionBottom")).ToArgb()!=unchecked((int)0xFF98C9FF) || ((Color)Get(viewTheme,"SelectionTop")).ToArgb()!=unchecked((int)0xFF98C9FF))
         throw new Exception("Soft default blue tokens mismatch");
        if(((Color)Get(viewTheme,"HoverFill")).ToArgb()!=unchecked((int)0xFFD7DFE8) || ((Color)Get(viewTheme,"SelectionInk")).ToArgb()!=unchecked((int)0xFF111418) || ((Color)Get(viewTheme,"SelectionBorder")).A!=0)
         throw new Exception("Soft capsule colours mismatch");
        if(Math.Abs((float)Get(viewTheme,"ListCardRadius")-16f)>0.01f || Math.Abs((float)Get(viewTheme,"CardRadius")-4f)>0.01f || Math.Abs((float)Get(viewTheme,"RowRadius")-15f)>0.01f || Math.Abs((float)Get(viewTheme,"FrameRadius")-4f)>0.01f || Math.Abs((float)Get(viewTheme,"SearchRadius")-14f)>0.01f || Math.Abs((float)Get(viewTheme,"SearchBorderWidth")-0.5f)>0.01f)
         throw new Exception("Soft fillet/radius tokens mismatch");
       }
       if(layout==2){
        if(Get(view,"previewEntry")!=null || (bool)Get(view,"previewPending"))throw new Exception("Hidden sidebar requested a preview");
       }else{
        if(!PumpUntil(()=>Get(view,"previewImage")!=null,4000))throw new Exception("Missing rendered component");
        var rows=(Array)Get(view,"rows");
        if(!ReferenceEquals(Get(view,"previewEntry"),rows.GetValue((int)Get(view,"selected"))))throw new Exception("Preview and selected component disagree");
       }
       if(design==layout){
        PumpUntil(()=>false,160);
        Capture(view,Path.Combine(Path.GetDirectoryName(log),"Popup-"+design+"-"+layout+".png"));
       }
       Log("PASS popup design "+design+" / layout "+layout+" width "+width);
      }finally{if(view.Visible)view.Close();else view.Dispose();}
     }
    }
    Set(prefsCurrent,"Layout",0);Set(prefsCurrent,"Design",0);
    // 0.2.25 Notes checks: previews keep their intrinsic pixel size (never
    // enlarged/blurred) and only shrink uniformly when too large for the frame.
    var previewTarget=palette.GetMethod("PreviewTarget",Flags);
    var previewFrame=new RectangleF(10,20,204,118);
    var smallTarget=(RectangleF)previewTarget.Invoke(null,new object[]{previewFrame,40f,30f});
    if(Math.Abs(smallTarget.Width-40f)>0.01f || Math.Abs(smallTarget.Height-30f)>0.01f ||
       Math.Abs(smallTarget.X+20f-(previewFrame.X+previewFrame.Width/2f))>0.01f ||
       Math.Abs(smallTarget.Y+15f-(previewFrame.Y+previewFrame.Height/2f))>0.01f)
      throw new Exception("Small preview should stay native-sized and centred, got "+smallTarget);
    var wideTarget=(RectangleF)previewTarget.Invoke(null,new object[]{previewFrame,362f,190f});
    if(wideTarget.Width>196.01f || wideTarget.Height>110.01f || Math.Abs(wideTarget.Width/wideTarget.Height-362f/190f)>0.01f)
      throw new Exception("Large preview should shrink uniformly to fit the frame, got "+wideTarget);
    Log("PASS preview scaling keeps small bitmaps native and shrinks large bitmaps to fit");
    // Search placeholder and native TextBox must sit inside the list search
    // field even when the left rail is visible (0.2.24 omitted listX).
    foreach(int design in new[]{0,1,2}){
      Set(prefsCurrent,"ShowRail",true);Set(prefsCurrent,"RailFloating",false);
      Set(prefsCurrent,"Design",design);Set(prefsCurrent,"Layout",0);
      var phPick=new Pick{Place=e=>{}};
      var phCb=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,phPick,typeof(Pick).GetMethod("Select"));
      var phView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,phCb},null);
      try{
        palette.GetMethod("Open",Flags).Invoke(phView,new object[]{editor,new PointF(350,320)});
        var qbox=(TextBox)Get(phView,"query");
        if(!string.IsNullOrEmpty(qbox.PlaceholderText))throw new Exception("Native watermark placeholder must be disabled");
        int phListX=(int)Get(phView,"listX"), phQueryLeft=(int)Get(phView,"queryLeft");
        if((int)GetProp(phView,"QueryLeftInWindow")!=phListX+phQueryLeft)
          throw new Exception("Search TextBox does not include the left rail offset");
        if(Math.Abs((float)GetProp(phView,"PlaceholderLeft")-(phListX+phQueryLeft+2f))>0.01f)
          throw new Exception("Painted placeholder left edge mismatch");
        var nativeBox=qbox.ControlObject;
        var vca=nativeBox.GetType().GetProperty("VerticalContentAlignment").GetValue(nativeBox,null).ToString();
        if(vca!="Center")throw new Exception("Native search text is not vertically centred: "+vca);
        PumpUntil(()=>false,160);
        Capture(phView,Path.Combine(Path.GetDirectoryName(log),"Popup-Placeholder-D"+design+".png"));
        qbox.Text="divide";
        PumpUntil(()=>false,160);
        Capture(phView,Path.Combine(Path.GetDirectoryName(log),"Popup-RailTyped-D"+design+".png"));
        Log("PASS GH2 search placeholder and caret geometry design="+design+" left="+(phListX+phQueryLeft));
      }finally{if(phView.Visible)phView.Close();else phView.Dispose();}
    }
    // Capture previews of differently sized native components for visual review
    // of the intrinsic scaling (wide Gradient vs small Dissect Mesh/Point).
    Set(prefsCurrent,"ShowRail",false);Set(prefsCurrent,"Design",1);Set(prefsCurrent,"Layout",0);
    int previewShot=0;
    foreach(string pquery in new[]{"gradient","dissect mesh","point"}){
      var pvPick=new Pick{Place=e=>{}};
      var pvCb=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,pvPick,typeof(Pick).GetMethod("Select"));
      var pvView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,pvCb},null);
      try{
        palette.GetMethod("Open",Flags).Invoke(pvView,new object[]{editor,new PointF(350,320)});
        ((TextBox)Get(pvView,"query")).Text=pquery;
        if(!PumpUntil(()=>Get(pvView,"previewImage")!=null,4000))throw new Exception("Preview capture failed for "+pquery);
        var pimg=(Bitmap)Get(pvView,"previewImage");
        var pe=Get(pvView,"previewEntry");
        PumpUntil(()=>false,160);
        Capture(pvView,Path.Combine(Path.GetDirectoryName(log),"Popup-Preview-"+(previewShot++)+".png"));
        Log("PASS preview capture "+pquery+" -> "+Get(pe,"Name")+" bitmap="+pimg.Width+"x"+pimg.Height);
      }finally{if(pvView.Visible)pvView.Close();else pvView.Dispose();}
    }
    Set(prefsCurrent,"ShowRail",true);Set(prefsCurrent,"Design",0);Set(prefsCurrent,"Layout",0);
    // 0.2.24 left rail geometry and captures: Sticking is a docked left strip
    // sharing the list card (no gap); Floating is a detached left card with the
    // standard 8 px gap; No rail keeps the list-only width. The catalog list
    // keeps its original width in every mode, and previews/cards shift right.
    foreach(int design in new[]{0,1,2}){
     int list=design==0?254:280;
     int railW=design==0?32:design==2?42:34;
     int cardH=design==0?326:372;
     foreach(int mode in new[]{1,0,2}){
      Set(prefsCurrent,"ShowRail",mode!=2);Set(prefsCurrent,"RailFloating",mode==0);
      Set(prefsCurrent,"Design",design);Set(prefsCurrent,"Layout",0);
      var railPick=new Pick{Place=e=>{}};
      var railCb=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,railPick,typeof(Pick).GetMethod("Select"));
      var railView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,railCb},null);
      try{
       palette.GetMethod("Open",Flags).Invoke(railView,new object[]{editor,new PointF(350,320)});
       ((TextBox)Get(railView,"query")).Text="divide";
       int listBlock=mode==1?railW+list:mode==0?railW+8+list:list;
       int expectedWidth=listBlock+8+224;
       if(railView.ClientSize.Width!=expectedWidth || railView.ClientSize.Height!=cardH)
         throw new Exception("Rail popup size mismatch design="+design+" mode="+mode+" got="+railView.ClientSize+" expected="+expectedWidth+"x"+cardH);
       int listX=(int)Get(railView,"listX");
       int expectedListX=mode==1?railW:mode==0?railW+8:0;
       if(listX!=expectedListX)throw new Exception("Rail must sit left of the list; listX="+listX+" expected="+expectedListX);
       if(mode!=2){
        var railRect=(RectangleF)palette.GetMethod("RailCardRect",Flags).Invoke(railView,null);
        if(Math.Abs(railRect.X)>0.01f)throw new Exception("Rail left edge must be 0, got "+railRect.X);
        if(mode==1 && (Math.Abs(railRect.Y)>0.01f || Math.Abs(railRect.Height-cardH)>0.01f))
          throw new Exception("Docked rail must be joined full-height, got "+railRect);
        if(mode==0 && (Math.Abs(railRect.Y)>0.01f || !(railRect.Height<cardH)))
          throw new Exception("Detached rail must be a separate card aligned to the top-left, got "+railRect);
        // Detached and Docked both place the first rail tab at the same top offset.
        var firstTab=(RectangleF)palette.GetMethod("RailTabRect",Flags).Invoke(railView,new object[]{0});
        if(Math.Abs(firstTab.Y-8f)>0.01f)throw new Exception("Rail tabs must start 8 px below the top, got "+firstTab);
        // Clicking rail symbols toggles the Favorites/Groups view and a second
        // click returns to all results (GH2 keeps the query empty and filters by railMode).
        palette.GetMethod("ClickRail",Flags).Invoke(railView,new object[]{0});
        if((int)Get(railView,"railMode")!=1)throw new Exception("Rail click did not activate Favorites (railMode="+Get(railView,"railMode")+")");
        palette.GetMethod("ClickRail",Flags).Invoke(railView,new object[]{0});
        if((int)Get(railView,"railMode")!=0)throw new Exception("Second rail click did not clear Favorites");
       }
       if(mode!=2){
        var railWait=Stopwatch.StartNew();
        while(railWait.ElapsedMilliseconds<160){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(10);}
        string suffix=mode==1?"Docked":"Detached";
        Capture(railView,Path.Combine(Path.GetDirectoryName(log),"Popup-Rail-D"+design+"-"+suffix+".png"));
       }
       Log("PASS GH2 popup left rail design="+design+" mode="+mode+" width="+expectedWidth);
      }finally{if(railView.Visible)railView.Close();else railView.Dispose();}
     }
    }
    // Restore the hidden-rail state used by the remaining legacy checks.
    Set(prefsCurrent,"ShowRail",false);Set(prefsCurrent,"RailFloating",false);
    Set(prefsCurrent,"Layout",0);Set(prefsCurrent,"Design",0);
    // Prefer Flexibility when available. Only instantiate geometry components
    // from known libraries and use the real port matcher before placement.
    var choose=placement.DeclaringType.GetMethod("Choose",Flags);
    bool thirdParty=false;
    foreach(var proxy in flex.Concat(ObjectProxies.Proxies.Where(p=>p.Plugin?.Name=="LunchBox G2"))){
     if(proxy.Obsolete || proxy.Nomen.Rank==Grasshopper2.UI.Rank.Hidden ||
        !typeof(Component).IsAssignableFrom(proxy.Type))continue;
     var candidate=proxy.Emit(null) as Component;
     if(candidate==null)continue;
     var port=divide.Parameters.Outputs.Concat(poly.Parameters.Outputs).FirstOrDefault(p=>
      choose.Invoke(null,new object[]{candidate,p,false})!=null);
     if(port==null)continue;
     var entry=((System.Collections.IEnumerable)Get(job,"Catalog")).Cast<object>().FirstOrDefault(e=>
       (Guid)e.GetType().GetProperty("Id").GetValue(e)==proxy.Id);
     if(entry==null)continue;
     var target=(Grasshopper2.Parameters.IParameter)choose.Invoke(null,new object[]{candidate,port,false});
     Log("Third-party target "+target.Nomen.Name+" types "+port.TypeAssistantWeak?.Type+" -> "+target.TypeAssistantWeak?.Type);
     placement.Invoke(null,new object[]{canvas,port,false,new PointF(455,420),entry});
     void CheckThird(int n){
      if(doc.Objects.Count!=2+n || doc.Objects.AllWires.Count()!=n || port.Outputs.Count!=n)
       throw new Exception("Third-party graph mismatch "+proxy.Nomen.Name);
     }
     CheckThird(1);doc.Undo.Undo();CheckThird(0);doc.Undo.Redo();CheckThird(1);doc.Undo.Undo();CheckThird(0);
     Log("PASS "+proxy.Plugin.Name+" "+proxy.Nomen.Name+" from "+port.Nomen.Name+" placement, undo, redo");
     thirdParty=true;break;
    }
    if(!thirdParty)Log("SKIP no matching Flexibility or LunchBox G2 target");

    // Smart connection checks on live GH2 objects. SocketContract reads the
    // native parameter contract and ConnectionPolicy applies the tiered rules
    // through the same decision used by Placement.Add and the popup.
    var contractType=asm.GetType("WireSensei.GH2.SocketContract",true);
    var fromContract=contractType.GetMethod("From",Flags);
    var policyType=asm.GetType("WireSensei.GH2.ConnectionPolicy",true);
    var evaluate=policyType.GetMethod("Evaluate",Flags,null,new[]{typeof(IParameter),typeof(IParameter)},null);
    var decideMethod=policyType.GetMethod("Choose",Flags);
    Func<IParameter,object> Contract=p=>fromContract.Invoke(null,new object[]{p});
    Func<IParameter,Type> Resolve=p=>(Type)Get(Contract(p),"DeclaredType");
    Func<IParameter,IParameter,object> Fit=(s,t)=>evaluate.Invoke(null,new object[]{s,t});
    Func<IParameter,IParameter,int> Score=(s,t)=>(int)Get(Fit(s,t),"Score");
    Func<IParameter,IParameter,string> Tier=(s,t)=>Get(Fit(s,t),"Tier").ToString();
    Func<IDocumentObject,IParameter,bool,object> Decide=(item,origin,rev)=>decideMethod.Invoke(null,new object[]{item,origin,rev});
    Func<object,IParameter> Chosen=d=>(IParameter)Get(d,"Chosen");
    var clean=(Component)ObjectProxies.FindById(new Guid("00000000-0309-4c2c-814a-0ca512701d35")).Emit(null);
    var resize=(Component)ObjectProxies.FindById(new Guid("00000000-ddc3-47ff-a618-05404e9d7971")).Emit(null);
    var split=(Component)ObjectProxies.FindById(new Guid("00000000-a967-4299-a1d5-dae969aea395")).Emit(null);
    var move=(Component)ObjectProxies.FindById(new Guid("00000000-66ce-4411-a8c7-d145bc30fd36")).Emit(null);
    var lineSpan=(Component)ObjectProxies.FindById(new Guid("00000000-b354-406a-aad4-295a098de6d4")).Emit(null);
    var divideDistance=(Component)ObjectProxies.FindById(new Guid("00000000-6ca1-4252-938f-1fffc8e37132")).Emit(null);
    var vectorParameterProxy=ObjectProxies.FindById(new Guid("00000000-c5ea-463a-858d-80bb00893bae"));
    var vectorParameter=vectorParameterProxy?.Emit(null) as IParameter;
    var vectorXyz=(Component)ObjectProxies.FindById(new Guid("00000000-2a71-4e16-b773-cd8282ff692d")).Emit(null);
    var evaluateCurve=(Component)ObjectProxies.FindById(new Guid("00000000-e97e-4a5b-9a83-1e0a9d953b0d")).Emit(null);
    var flipVector=(Component)ObjectProxies.FindById(new Guid("00000000-1dff-45db-866d-8081830136cd")).Emit(null);
    var vectorNoise=(Component)ObjectProxies.FindById(new Guid("00000000-e0b3-4fae-96ae-d0383d3113c3")).Emit(null);
    var dissectVector=(Component)ObjectProxies.FindById(new Guid("00000000-f2a4-416a-ac67-cd1348033314")).Emit(null);
    var vectorRelation=(Component)ObjectProxies.FindById(new Guid("00000000-fe2a-4d40-9629-a533ceb70d71")).Emit(null);
    var circleRadius=(Component)ObjectProxies.FindById(new Guid("00000000-391b-41f7-bae4-b1bf31c66a9e")).Emit(null);
    var weave=(Component)ObjectProxies.FindById(new Guid("00000000-1d5c-45f3-aeef-96c2e52c4526")).Emit(null);
    var scale3d=(Component)ObjectProxies.FindById(new Guid("00000000-1dc4-420e-97e9-92781ac1e277")).Emit(null);
    if(clean==null || resize==null || split==null || move==null || lineSpan==null || divideDistance==null ||
       vectorParameter==null || vectorXyz==null || evaluateCurve==null || flipVector==null || vectorNoise==null ||
       dissectVector==null || vectorRelation==null || circleRadius==null || weave==null || scale3d==null)throw new Exception("Missing smart test components");
    void SameType(string label,IParameter port,Type expected){
     var actual=Resolve(port);
     if(actual!=expected)throw new Exception(label+" resolved to "+(actual==null?"null":actual.FullName)+" expected "+(expected==null?"null":expected.FullName));
    }
    SameType("Divide.Count",divide.Parameters.Inputs.ElementAt(1),typeof(int));
    SameType("Resize.Size",resize.Parameters.Inputs.ElementAt(1),typeof(double));
    SameType("Divide.Points",divide.Parameters.Outputs.ElementAt(0),typeof(Point3d));
    SameType("Split.Curve",split.Parameters.Inputs.ElementAt(0),typeof(Curve));
    SameType("Polyline.Output",poly.Parameters.Outputs.ElementAt(0),typeof(Polyline));
    SameType("Move.Shape",move.Parameters.Inputs.ElementAt(0),null);
    SameType("LineSpan.Start",lineSpan.Parameters.Inputs.ElementAt(0),typeof(Point3d));
    SameType("LineSpan.Span",lineSpan.Parameters.Inputs.ElementAt(1),typeof(Field));
    SameType("VectorParameter",vectorParameter,typeof(Vector3d));
    SameType("VectorNoise.Output",vectorNoise.Parameters.Outputs.ElementAt(0),typeof(Field));
    var spanContract=Contract(lineSpan.Parameters.Inputs.ElementAt(1));
    var radiusContract=Contract(circleRadius.Parameters.Inputs.ElementAt(1));
    if((bool)Get(spanContract,"HasScalarFieldHint"))throw new Exception("Line Span.Span should be an unhinted Field socket");
    if(!(bool)Get(radiusContract,"HasScalarFieldHint"))throw new Exception("Circle Radius.Radius should be a scalar-hinted Field socket");
    Log("PASS native contract resolution including Field sockets");
    var circleProxy=ObjectProxies.Proxies.FirstOrDefault(p=>!p.Obsolete &&
     p.Nomen.Rank!=Grasshopper2.UI.Rank.Hidden && p.Type==typeof(CircleParameter));
    if(circleProxy!=null){
     var circle=circleProxy.Emit(null) as IParameter;
     if(circle==null)throw new Exception("Circle parameter unavailable");
     SameType("Circle",circle,typeof(Circle));
     int broker=Score(circle,split.Parameters.Inputs.ElementAt(0));
     if(broker!=90)throw new Exception("Circle to Curve score "+broker);
     Log("PASS smart circle->curve broker score "+broker);
    }else Log("SKIP CircleParameter proxy not found");
    var cleanInt=clean.Parameters.Outputs.ElementAt(1);
    var resizeSize=resize.Parameters.Inputs.ElementAt(1);
    var dividePoints=divide.Parameters.Outputs.ElementAt(0);
    var moveShape=move.Parameters.Inputs.ElementAt(0);
    var moveMotion=move.Parameters.Inputs.ElementAt(1);
    var polyOut=poly.Parameters.Outputs.ElementAt(0);
    var resizeOut=resize.Parameters.Outputs.ElementAt(0);
    var lineStart=lineSpan.Parameters.Inputs.ElementAt(0);
    var lineSpanIn=lineSpan.Parameters.Inputs.ElementAt(1);
    var radiusIn=circleRadius.Parameters.Inputs.ElementAt(1);
    var vectorNoiseOut=vectorNoise.Parameters.Outputs.ElementAt(0);
    var vectorXyzOut=vectorXyz.Parameters.Outputs.ElementAt(0);
    var evaluateTangent=evaluateCurve.Parameters.Outputs.ElementAt(1);
    var flipOut=flipVector.Parameters.Outputs.ElementAt(0);
    var dissectX=dissectVector.Parameters.Outputs.ElementAt(0);
    var relationParallel=vectorRelation.Parameters.Outputs.ElementAt(0);
    int integerScore=Score(cleanInt,resizeSize);
    if(integerScore!=85)throw new Exception("Integer to number score "+integerScore);
    int shapeScore=Score(dividePoints,moveShape);
    int motionScore=Score(dividePoints,moveMotion);
    if(shapeScore!=70 || motionScore!=50)throw new Exception("Generic vs conversion scores "+shapeScore+"/"+motionScore);
    // Reported Line Span cases: Divide By Distance.Points exact-matches Start;
    // Resize Vector.Vector prefers the Field wrapper on Span over the Point
    // reinterpretation on Start. Scalar/boolean inputs are rejected unless the
    // Field socket carries a scalar hint.
    if(Score(dividePoints,lineStart)!=100)throw new Exception("Divide.Points -> LineSpan.Start score "+Score(dividePoints,lineStart));
    if(Score(resizeOut,lineStart)!=50 || Tier(resizeOut,lineStart)!="DirectConversion")
     throw new Exception("Resize.Vector -> LineSpan.Start score/tier "+Score(resizeOut,lineStart)+"/"+Tier(resizeOut,lineStart));
    if(Score(resizeOut,lineSpanIn)!=80 || Tier(resizeOut,lineSpanIn)!="SemanticWrapper")
     throw new Exception("Resize.Vector -> LineSpan.Span score/tier "+Score(resizeOut,lineSpanIn)+"/"+Tier(resizeOut,lineSpanIn));
    if(Score(dividePoints,lineSpanIn)!=0)throw new Exception("Point should not enter Field Span");
    if(Score(vectorNoiseOut,lineSpanIn)!=100)throw new Exception("Exact Field -> Span score "+Score(vectorNoiseOut,lineSpanIn));
    if(Score(dissectX,lineSpanIn)!=0)throw new Exception("Unhinted Field should reject plain number");
    if(Score(relationParallel,lineSpanIn)!=0)throw new Exception("Unhinted Field should reject boolean");
    if(Score(dissectX,radiusIn)!=80 || Tier(dissectX,radiusIn)!="SemanticWrapper")
     throw new Exception("Number -> hinted Field score/tier "+Score(dissectX,radiusIn)+"/"+Tier(dissectX,radiusIn));
    if(Score(resizeOut,radiusIn)!=0)throw new Exception("Vector should not enter scalar-hinted Field");
    if(Score(relationParallel,radiusIn)!=30 || Tier(relationParallel,radiusIn)!="FairConversion")
     throw new Exception("Boolean -> hinted Field score/tier "+Score(relationParallel,radiusIn)+"/"+Tier(relationParallel,radiusIn));
    Log("PASS native Field policy scores and tiers");
    Func<Component,IParameter,bool,IParameter> Pick=(target,source,rev)=>choose.Invoke(null,new object[]{target,source,rev}) as IParameter;
    var numberPick=Pick(resize,cleanInt,false);
    if(numberPick?.Nomen.Name!="Size")throw new Exception("Integer->Number picked "+(numberPick?.Nomen.Name??"null"));
    var curvePick=Pick(split,polyOut,false);
    if(curvePick?.Nomen.Name!="Curve")throw new Exception("Polyline->Curve picked "+(curvePick?.Nomen.Name??"null"));
    var shapePick=Pick(move,dividePoints,false);
    if(shapePick?.Nomen.Name!="Shape")throw new Exception("Point->Move picked "+(shapePick?.Nomen.Name??"null"));
    if(Pick(resize,polyOut,false)!=null)throw new Exception("Weak Fair tie should stay unconnected");
    if(Pick(split,resizeOut,false)!=null)throw new Exception("Incompatible socket should stay unconnected");
    if(Pick(lineSpan,dividePoints,false)?.Nomen.Name!="Start")throw new Exception("Divide.Points -> Line Span should pick Start");
    if(Pick(lineSpan,resizeOut,false)?.Nomen.Name!="Span")throw new Exception("Resize.Vector -> Line Span should pick Span");
    if(Pick(lineSpan,vectorParameter,false)?.Nomen.Name!="Span")throw new Exception("Vector parameter -> Line Span should pick Span");
    foreach(var vectorSource in new[]{resizeOut,vectorXyzOut,evaluateTangent,flipOut})
     if(Pick(lineSpan,vectorSource,false)?.Nomen.Name!="Span")throw new Exception("Vector source did not pick Span: "+vectorSource.Nomen.Name);
    if(Pick(lineSpan,vectorNoiseOut,false)?.Nomen.Name!="Span")throw new Exception("Exact Field source did not pick Span");
    if(Pick(lineSpan,dissectX,false)!=null)throw new Exception("Plain number should not wire to unhinted Field Span");
    if(Pick(lineSpan,relationParallel,false)!=null)throw new Exception("Boolean should not wire to unhinted Field Span");
    if(Pick(circleRadius,dissectX,false)?.Nomen.Name!="Radius")throw new Exception("Plain number -> hinted Field should pick Radius");
    // Directional wildcard policy (reported: Scale points -> Weave wired
    // Pattern). Scale 3D's Shape output is a generic/untyped socket; its best
    // match is Weave's generic List 0 sink, not the typed Pattern socket.
    var scaleShapeOut=scale3d.Parameters.Outputs.ElementAt(0);
    var weavePattern=weave.Parameters.Inputs.ElementAt(0);
    var weaveList0=weave.Parameters.Inputs.ElementAt(2);
    SameType("Scale3D.Shape",scaleShapeOut,null);
    SameType("Weave.Pattern",weavePattern,typeof(int));
    SameType("Weave.List0",weaveList0,null);
    if(Score(scaleShapeOut,weaveList0)!=76 || Tier(scaleShapeOut,weaveList0)!="WildcardPair")
     throw new Exception("Scale.Shape -> Weave.List0 score/tier "+Score(scaleShapeOut,weaveList0)+"/"+Tier(scaleShapeOut,weaveList0));
    if(Score(scaleShapeOut,weavePattern)!=20 || Tier(scaleShapeOut,weavePattern)!="LooseSource")
     throw new Exception("Scale.Shape -> Weave.Pattern score/tier "+Score(scaleShapeOut,weavePattern)+"/"+Tier(scaleShapeOut,weavePattern));
    if(Score(dividePoints,weaveList0)!=70 || Tier(dividePoints,weaveList0)!="Wildcard")
     throw new Exception("Concrete point -> Weave.List0 fallback changed "+Score(dividePoints,weaveList0)+"/"+Tier(dividePoints,weaveList0));
    if(Pick(weave,scaleShapeOut,false)?.Nomen.Name!="List 0")
     throw new Exception("Scale.Shape -> Weave picked "+(Pick(weave,scaleShapeOut,false)?.Nomen.Name??"null"));
    if(Pick(weave,cleanInt,false)?.Nomen.Name!="Pattern")
     throw new Exception("Integer -> Weave should still pick typed Pattern, got "+(Pick(weave,cleanInt,false)?.Nomen.Name??"null"));
    Log("PASS directional wildcard policy: Scale.Shape -> Weave.List 0 (score 76; typed Pattern 20)");
    var resizeDecision=Decide(lineSpan,resizeOut,false);
    if(Chosen(resizeDecision)?.Nomen.Name!="Span")throw new Exception("Decision did not choose Span");
    var trace=(string)resizeDecision.GetType().GetMethod("FormatTrace",Flags).Invoke(resizeDecision,new object[]{resizeOut,false});
    if(trace.IndexOf("SemanticWrapper")<0 || trace.IndexOf("DirectConversion")<0 || trace.IndexOf("Span")<0)
     throw new Exception("Decision trace missing tiers or socket:\n"+trace);
    Log("PASS smart native resolution, Field policy and decision trace");
    Log("TRACE Resize.Vector -> Line Span:\n"+trace);
    // Full-catalog regression: every visible port must resolve to a contract,
    // every Vector3d output must choose Line Span.Span, and every built-in
    // numeric/boolean output must stay unconnected on Line Span.
    bool IsTestScalar(Type t){
     return t==typeof(bool) || t==typeof(byte) || t==typeof(sbyte) || t==typeof(short) || t==typeof(ushort) ||
      t==typeof(int) || t==typeof(uint) || t==typeof(long) || t==typeof(ulong) || t==typeof(float) ||
      t==typeof(double) || t==typeof(decimal);
    }
    int catalogPorts=0, vectorChoices=0, scalarRejects=0, catalogComponents=0;
    foreach(var proxy in ObjectProxies.Proxies){
     if(proxy==null || proxy.Obsolete || proxy.Id==Guid.Empty || proxy.Nomen.Rank==Grasshopper2.UI.Rank.Hidden)continue;
     Component item;
     try{item=proxy.Emit(null) as Component;}catch{continue;}
     if(item==null)continue;
     catalogComponents++;
     foreach(var port in item.Parameters.Inputs.Concat(item.Parameters.Outputs)){
      catalogPorts++;
      if(Contract(port)==null)throw new Exception("Null contract for "+proxy.Nomen.Name+"."+port.Nomen.Name);
     }
     foreach(var output in item.Parameters.Outputs){
      var declared=(Type)Get(Contract(output),"DeclaredType");
      if(declared==typeof(Vector3d)){
       vectorChoices++;
       var pick=Pick(lineSpan,output,false);
       if(pick?.Nomen.Name!="Span")throw new Exception("Catalog vector output did not choose Span: "+proxy.Nomen.Name+"."+output.Nomen.Name);
      }else if(IsTestScalar(declared)){
       scalarRejects++;
       if(Pick(lineSpan,output,false)!=null)throw new Exception("Catalog scalar output wired to unhinted Field: "+proxy.Nomen.Name+"."+output.Nomen.Name);
      }
     }
    }
    if(catalogComponents<1400 || catalogPorts<6000 || vectorChoices<40 || scalarRejects<300)
     throw new Exception("Catalog sweep unexpectedly small: components="+catalogComponents+" ports="+catalogPorts+" vectors="+vectorChoices+" scalars="+scalarRejects);
    Log("PASS catalog contract sweep components="+catalogComponents+" ports="+catalogPorts+" vectorToSpan="+vectorChoices+" scalarRejected="+scalarRejects);
    // Widened verified socket rules: each owner's port-0 suggestion order is
    // checked through the same ResultCache.Tips path the popup uses.
    {
     var ruleCache=Get(job,"Result");
     var ruleContextType=asm.GetType("WireSensei.Context",true);
     var ruleTips=ruleCache.GetType().GetMethod("Tips",Flags);
     string TopTip(Guid owner,string typeName){
      var context=ruleContextType.GetMethod("For",Flags).Invoke(null,new object[]{typeName});
      var tips=(Array)ruleTips.Invoke(ruleCache,new object[]{owner,0,context,false,true});
      return tips.Length==0?null:(string)Get(tips.GetValue(0),"Name");
     }
     var lineOwner=new Guid("00000000-237b-43b1-8f6e-728f76a883a7");
     if(!string.Equals(TopTip(lineOwner,"Curve"),"Divide By Count",StringComparison.Ordinal))
      throw new Exception("Line parameter socket rule mismatch: "+TopTip(lineOwner,"Curve"));
     var lengthOwner=new Guid("00000000-a938-44e4-94e4-c3a24910b005");
     if(!string.Equals(TopTip(lengthOwner,"Number"),"Numeric Bounds",StringComparison.Ordinal))
      throw new Exception("Length socket rule mismatch: "+TopTip(lengthOwner,"Number"));
     var intervalOwner=new Guid("00000000-8c44-424b-baa6-104432354047");
     if(!string.Equals(TopTip(intervalOwner,"Interval"),"Remap Number",StringComparison.Ordinal))
      throw new Exception("Divide Interval socket rule mismatch");
     var dissectOwner=new Guid("00000000-56a6-4f0c-bee7-d268169d91d2");
     if(!string.Equals(TopTip(dissectOwner,"Point"),"Point XYZ",StringComparison.Ordinal))
      throw new Exception("Dissect Point socket rule mismatch: "+TopTip(dissectOwner,"Point"));
     Log("PASS GH2 widened verified socket rules (Line parameter, Length, Divide Interval, Dissect Point)");
    }
    var catalog=((System.Collections.IEnumerable)Get(job,"Catalog")).Cast<object>().ToList();
    object EntryFor(Guid id){
     var found=catalog.FirstOrDefault(e=>(Guid)e.GetType().GetProperty("Id").GetValue(e)==id);
     if(found==null)throw new Exception("Catalog entry missing "+id);
     return found;
    }
    // Integer output -> Number input: actual placement wires Size, not Vector.
    if(!doc.Objects.Add(clean,new PointF(80,180)))throw new Exception("Could not add integer source");
    int beforeNumber=doc.Objects.Count;
    placement.Invoke(null,new object[]{canvas,cleanInt,false,new PointF(455,220),
     EntryFor(new Guid("00000000-ddc3-47ff-a618-05404e9d7971"))});
    if(doc.Objects.Count!=beforeNumber+1 || doc.Objects.AllWires.Count()!=1 || cleanInt.Outputs.Count!=1)
     throw new Exception("Integer->Number placement failed");
    var placedNumber=doc.Objects.ActiveObjects.OfType<Component>().FirstOrDefault(c=>c!=divide && c!=poly && c!=clean);
    if(placedNumber==null || placedNumber.Parameters.Inputs.ElementAt(1).Inputs.Count!=1)
     throw new Exception("Integer->Number wired wrong input");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeNumber || doc.Objects.AllWires.Count()!=0)throw new Exception("Integer->Number undo failed");
    doc.Undo.Redo();
    if(doc.Objects.Count!=beforeNumber+1 || doc.Objects.AllWires.Count()!=1)throw new Exception("Integer->Number redo failed");
    doc.Undo.Undo();
    doc.Objects.Remove(clean);
    Log("PASS smart integer->number placement, undo, redo");
    // Curve primitive output -> broad CurveParameter input.
    placement.Invoke(null,new object[]{canvas,polyOut,false,new PointF(455,300),
     EntryFor(new Guid("00000000-a967-4299-a1d5-dae969aea395"))});
    if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=1 || polyOut.Outputs.Count!=1)
     throw new Exception("Polyline->Curve placement failed");
    doc.Undo.Undo();
    if(doc.Objects.Count!=2 || doc.Objects.AllWires.Count()!=0)throw new Exception("Polyline->Curve undo failed");
    doc.Undo.Redo();
    if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=1)throw new Exception("Polyline->Curve redo failed");
    doc.Undo.Undo();
    Log("PASS smart polyline->curve placement, undo, redo");
    // Point output -> generic Shape preferred over direct Vector conversion.
    placement.Invoke(null,new object[]{canvas,dividePoints,false,new PointF(455,380),
     EntryFor(new Guid("00000000-66ce-4411-a8c7-d145bc30fd36"))});
    if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=1 || dividePoints.Outputs.Count!=1)
     throw new Exception("Point->Move placement failed");
    var placedMove=doc.Objects.ActiveObjects.OfType<Component>().FirstOrDefault(c=>c!=divide && c!=poly);
    if(placedMove==null || placedMove.Parameters.Inputs.ElementAt(0).Inputs.Count!=1 || placedMove.Parameters.Inputs.ElementAt(1).Inputs.Count!=0)
     throw new Exception("Point->Move wired wrong input");
    doc.Undo.Undo();
    if(doc.Objects.Count!=2 || doc.Objects.AllWires.Count()!=0)throw new Exception("Point->Move undo failed");
    doc.Undo.Redo();
    if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=1)throw new Exception("Point->Move redo failed");
    doc.Undo.Undo();
    Log("PASS smart point->generic shape placement, undo, redo");
    // Ambiguous weak conversions or incompatible types place without a wire.
    placement.Invoke(null,new object[]{canvas,polyOut,false,new PointF(455,460),
     EntryFor(new Guid("00000000-ddc3-47ff-a618-05404e9d7971"))});
    if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=0 || polyOut.Outputs.Count!=0)
     throw new Exception("Unconnected placement should not add a wire");
    doc.Undo.Undo();
    if(doc.Objects.Count!=2)throw new Exception("Unconnected placement undo failed");
    Log("PASS smart unconnected placement, undo");
    // Reported fix: Resize Vector.Vector -> Line Span must wire Span, not
    // Start, and undo/redo the object plus its single wire together.
    if(!doc.Objects.Add(resize,new PointF(80,540)))throw new Exception("Could not add Resize Vector placement seed");
    int beforeLineSpan=doc.Objects.Count;
    placement.Invoke(null,new object[]{canvas,resizeOut,false,new PointF(455,540),
     EntryFor(new Guid("00000000-b354-406a-aad4-295a098de6d4"))});
    if(doc.Objects.Count!=beforeLineSpan+1 || doc.Objects.AllWires.Count()!=1 || resizeOut.Outputs.Count!=1)
     throw new Exception("Resize.Vector -> Line Span placement failed");
    var placedLineSpan=doc.Objects.ActiveObjects.OfType<Component>().FirstOrDefault(c=>c!=divide && c!=poly && c!=resize);
    if(placedLineSpan==null || placedLineSpan.Parameters.Inputs.ElementAt(0).Inputs.Count!=0 ||
       placedLineSpan.Parameters.Inputs.ElementAt(1).Inputs.Count!=1)
     throw new Exception("Resize.Vector -> Line Span wired the wrong input");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeLineSpan || doc.Objects.AllWires.Count()!=0)
     throw new Exception("Resize.Vector -> Line Span undo failed");
    doc.Undo.Redo();
    if(doc.Objects.Count!=beforeLineSpan+1 || doc.Objects.AllWires.Count()!=1 || resizeOut.Outputs.Count!=1)
     throw new Exception("Resize.Vector -> Line Span redo failed");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeLineSpan || doc.Objects.AllWires.Count()!=0)
     throw new Exception("Resize.Vector -> Line Span final undo failed");
    doc.Objects.Remove(resize);
    if(doc.Objects.Count!=2)throw new Exception("Resize Vector seed cleanup failed");
    Log("PASS smart Resize.Vector -> Line Span.Span placement, undo, redo");
    // Reported: dragging Scale's generic Shape output (points) to Weave must
    // wire List 0, not Pattern. Real placement, undo, redo, final undo.
    if(!doc.Objects.Add(scale3d,new PointF(80,600)))throw new Exception("Could not add Scale 3D placement seed");
    int beforeWeave=doc.Objects.Count;
    placement.Invoke(null,new object[]{canvas,scaleShapeOut,false,new PointF(455,600),
     EntryFor(new Guid("00000000-1d5c-45f3-aeef-96c2e52c4526"))});
    if(doc.Objects.Count!=beforeWeave+1 || doc.Objects.AllWires.Count()!=1 || scaleShapeOut.Outputs.Count!=1)
     throw new Exception("Scale.Shape -> Weave placement failed");
    var placedWeave=doc.Objects.ActiveObjects.OfType<Component>().FirstOrDefault(c=>c!=divide && c!=poly && c!=scale3d);
    if(placedWeave==null || placedWeave.Parameters.Inputs.ElementAt(0).Inputs.Count!=0 ||
       placedWeave.Parameters.Inputs.ElementAt(2).Inputs.Count!=1)
     throw new Exception("Scale.Shape -> Weave wired the wrong input");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeWeave || doc.Objects.AllWires.Count()!=0)throw new Exception("Scale.Shape -> Weave undo failed");
    doc.Undo.Redo();
    if(doc.Objects.Count!=beforeWeave+1 || doc.Objects.AllWires.Count()!=1 || scaleShapeOut.Outputs.Count!=1)
     throw new Exception("Scale.Shape -> Weave redo failed");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeWeave || doc.Objects.AllWires.Count()!=0)throw new Exception("Scale.Shape -> Weave final undo failed");
    doc.Objects.Remove(scale3d);
    if(doc.Objects.Count!=2)throw new Exception("Scale 3D seed cleanup failed");
    Log("PASS smart Scale.Shape -> Weave.List 0 placement, undo, redo");
    // Approved conservative policy: a plain number must place Line Span
    // without wiring its unhinted Field Span socket.
    if(!doc.Objects.Add(dissectVector,new PointF(80,620)))throw new Exception("Could not add Dissect Vector placement seed");
    int beforeNumberLineSpan=doc.Objects.Count;
    placement.Invoke(null,new object[]{canvas,dissectX,false,new PointF(455,620),
     EntryFor(new Guid("00000000-b354-406a-aad4-295a098de6d4"))});
    if(doc.Objects.Count!=beforeNumberLineSpan+1 || doc.Objects.AllWires.Count()!=0 || dissectX.Outputs.Count!=0)
     throw new Exception("Number -> Line Span should place without a wire");
    doc.Undo.Undo();
    if(doc.Objects.Count!=beforeNumberLineSpan)throw new Exception("Number -> Line Span undo failed");
    doc.Objects.Remove(dissectVector);
    if(doc.Objects.Count!=2)throw new Exception("Dissect Vector seed cleanup failed");
    Log("PASS smart number -> Line Span unhinted Field stays unconnected");
    // Stage 5: disabling smart connections places the component without a wire.
    Set(prefsCurrent,"SmartConnections",false);
    try{
     placement.Invoke(null,new object[]{canvas,dividePoints,false,new PointF(455,700),
      EntryFor(new Guid("00000000-b354-406a-aad4-295a098de6d4"))});
     if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=0 || dividePoints.Outputs.Count!=0)
      throw new Exception("Smart connections off should place without a wire");
     doc.Undo.Undo();
     if(doc.Objects.Count!=2)throw new Exception("Smart connections off placement undo failed");
     Log("PASS GH2 smart-connections preference off places component without wire");
    }finally{Set(prefsCurrent,"SmartConnections",true);}
    // Stage 6 end-to-end: a WireSensei placement whose wire stays connected
    // for two seconds is written to the isolated GH2 `.wslearn` profile.
    var learnE2ePath=Path.Combine(Path.GetTempPath(),"ws-gh2-e2e-"+Guid.NewGuid().ToString("N")+".wslearn");
    Set(prefsCurrent,"ContinuousLearning",true);
    useLearningPath.Invoke(null,new object[]{learnE2ePath});
    try{
     placement.Invoke(null,new object[]{canvas,dividePoints,false,new PointF(455,780),
      EntryFor(new Guid("00000000-b354-406a-aad4-295a098de6d4"))});
     if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=1)
      throw new Exception("Continuous learning placement did not add one wire");
     if(!PumpUntil(()=>File.Exists(learnE2ePath),4000))
      throw new Exception("Continuous learning timer did not write the GH2 profile");
     var e2eScores=(System.Collections.IEnumerable)getLearningScores.Invoke(null,new object[]{true});
     int e2eCount=0; foreach(var unused in e2eScores)e2eCount++;
     if(e2eCount<2)throw new Exception("Expected forward/backward learning votes, got "+e2eCount);
     doc.Undo.Undo();
     if(doc.Objects.Count!=2 || doc.Objects.AllWires.Count()!=0)
      throw new Exception("Continuous learning placement undo failed");
     Log("PASS GH2 continuous learning records 2s-connected wire and undoes cleanly");
    }finally{
     Set(prefsCurrent,"ContinuousLearning",false);
     useLearningPath.Invoke(null,new object[]{null});
     if(File.Exists(learnE2ePath))File.Delete(learnE2ePath);
    }
    // Shortcut search: a null origin (no dragged wire) opens the same palette
    // from the starter catalog; choosing a result places it with no wire at all.
    var shortcutPick=new Pick{Place=e=>placement.Invoke(null,new object[]{canvas,null,false,new PointF(455,900),e})};
    var shortcutCallback=Delegate.CreateDelegate(palette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,shortcutPick,typeof(Pick).GetMethod("Select"));
    var shortcutView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,null,false,shortcutCallback},null);
    try{
     palette.GetMethod("Open",Flags).Invoke(shortcutView,new object[]{editor,new PointF(350,320)});
     if(Get(shortcutView,"origin")!=null)throw new Exception("Shortcut palette must have no origin socket");
     var shortcutBox=(TextBox)Get(shortcutView,"query");
     shortcutBox.Text="Line Span";
     if(((Array)Get(shortcutView,"rows")).Length==0 ||
        (string)Get(((Array)Get(shortcutView,"rows")).GetValue(0),"Name")!="Line Span")
      throw new Exception("Shortcut palette search failed");
     palette.GetMethod("Accept",Flags).Invoke(shortcutView,null);
     if(doc.Objects.Count!=3 || doc.Objects.AllWires.Count()!=0 || dividePoints.Outputs.Count!=0)
      throw new Exception("Shortcut placement should add one object and no wire");
     doc.Undo.Undo();
     if(doc.Objects.Count!=2 || doc.Objects.AllWires.Count()!=0)
      throw new Exception("Shortcut placement undo failed");
     Log("PASS GH2 shortcut palette places without a wire and undoes cleanly");
    }finally{if(shortcutView.Visible)shortcutView.Close();else shortcutView.Dispose();}
    // 0.2.24 GH2 groups: native clipboard capture plus member offsets and exact
    // external boundary wires; persistence; forward/reverse placement; one-step
    // undo/redo; repeated fresh IDs; legacy groups without boundary data.
    var groupsType=asm.GetType("WireSensei.GH2.Gh2Groups",true);
    var groupType=asm.GetType("WireSensei.GH2.Gh2Group",true);
    var boundaryType=asm.GetType("WireSensei.GH2.Gh2GroupBoundary",true);
    var entryType=asm.GetType("WireSensei.Entry",true);
    var captureGroup=groupsType.GetMethod("CaptureGroup",Flags);
    if(groupType==null || boundaryType==null || entryType==null || captureGroup==null)
      throw new Exception("GH2 group backend types missing");
    Component GroupComp(Document d,string id,float x,float y){
      var c=(Component)ObjectProxies.FindById(new Guid(id)).Emit(null);
      if(!d.Objects.Add(c,new PointF(x,y)))throw new Exception("Group test seed add failed");
      return c;
    }
    void GroupWire(IParameter source,IParameter target,Document d){
      var acts=new Grasshopper2.Undo.ActionList();
      if(!Connections.Connect(source,target,acts))throw new Exception("Group test seed wire failed");
      d.Undo.Do(new Grasshopper2.Undo.VerbNoun("Create","group seed"),acts);
    }
    using(var gcanvasA=new Grasshopper2.UI.Canvas.Canvas()){
      var docA=Document.NewActiveDocument();gcanvasA.Document=docA;
      try{
        var divideA=GroupComp(docA,"00000000-f026-4bc0-9d46-37098f6b19fe",80,260);
        var cleanA=GroupComp(docA,"00000000-0309-4c2c-814a-0ca512701d35",300,260);
        var resizeA=GroupComp(docA,"00000000-ddc3-47ff-a618-05404e9d7971",520,260);
        var moveA=GroupComp(docA,"00000000-66ce-4411-a8c7-d145bc30fd36",760,260);
        var grpDivideOut=divideA.Parameters.Outputs.ElementAt(0);
        var grpCleanIn=cleanA.Parameters.Inputs.ElementAt(0);
        var grpCleanOut=cleanA.Parameters.Outputs.ElementAt(1);
        var grpResizeIn=resizeA.Parameters.Inputs.ElementAt(1);
        var grpResizeOut=resizeA.Parameters.Outputs.ElementAt(0);
        var grpMoveIn=moveA.Parameters.Inputs.ElementAt(0);
        GroupWire(grpDivideOut,grpCleanIn,docA);
        GroupWire(grpCleanOut,grpResizeIn,docA);
        GroupWire(grpResizeOut,grpMoveIn,docA);
        if(docA.Objects.AllWires.Count()!=3)throw new Exception("Group seed wires mismatch");
        cleanA.Selection=ObjectSelection.Selected;resizeA.Selection=ObjectSelection.Selected;
        if(docA.Objects.SelectedObjects.Count()!=2)throw new Exception("Group capture selection failed");
        var g=(object)captureGroup.Invoke(null,new object[]{docA,"Test Group","tg"});
        if(g==null)throw new Exception("CaptureGroup returned null");
        var gMembers=(Guid[])Get(g,"Members");var gNames=(string[])Get(g,"MemberNames");
        var offX=(float[])Get(g,"OffsetX");var offY=(float[])Get(g,"OffsetY");
        var bounds=(System.Collections.IList)Get(g,"Boundaries");
        if(gMembers.Length!=2 || gNames.Length!=2 || offX.Length!=2 || offY.Length!=2)
          throw new Exception("Group metadata lengths mismatch");
        if(!(bool)Get(g,"HasBoundaryData"))throw new Exception("New group should record boundaries");
        if(Math.Abs(offX[0])>0.01f || Math.Abs(offX[1]-220f)>0.01f || Math.Abs(offY[0])>0.01f || Math.Abs(offY[1])>0.01f)
          throw new Exception("Group member offsets mismatch "+offX[0]+","+offX[1]+" / "+offY[0]+","+offY[1]);
        int inCount=0,outCount=0;
        foreach(var b in bounds){
          bool outgoing=(bool)Get(b,"Outgoing");int member=(int)Get(b,"Member");int port=(int)Get(b,"Port");int feed=(int)Get(b,"Feed");
          if(outgoing){outCount++;if(member!=1||port!=0||feed!=0)throw new Exception("Group outgoing boundary wrong");}
          else{inCount++;if(member!=0||port!=0||feed!=0)throw new Exception("Group incoming boundary wrong");}
        }
        if(bounds.Count!=2 || inCount!=1 || outCount!=1)throw new Exception("Group boundary count mismatch "+bounds.Count);
        Log("PASS GH2 group capture records clipboard bytes, offsets and exact incoming/outgoing boundary wires");
        // Persist/reload metadata in a dedicated temp .ghs; then test the
        // Ctrl+right-click favorite seam against isolated temp preferences so
        // the Save inside ToggleFavoriteAt never touches the user's real file.
        var originalCurrentField=prefsType.GetField("current",Flags);
        var originalCurrent=originalCurrentField.GetValue(null);
        var groupPrefsPath=Path.Combine(Path.GetTempPath(),"ws-gh2-groups-"+Guid.NewGuid().ToString("N")+".ghs");
        try{
          var loadAtMethod=prefsType.GetMethod("LoadAt",Flags);
          var savePrefsMethod=prefsType.GetMethod("Save",Flags);
          var tempPrefs=(object)loadAtMethod.Invoke(null,new object[]{groupPrefsPath});
          var groupList=(System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(groupType));
          groupList.Add(g);
          Set(tempPrefs,"Groups",groupList);
          savePrefsMethod.Invoke(tempPrefs,null);
          var reloadedPrefs=(object)loadAtMethod.Invoke(null,new object[]{groupPrefsPath});
          var reloadedGroups=(System.Collections.IList)Get(reloadedPrefs,"Groups");
          if(reloadedGroups.Count!=1)throw new Exception("Group .ghs round-trip lost group");
          var rg=reloadedGroups[0];
          var rBounds=(System.Collections.IList)Get(rg,"Boundaries");
          if(!(bool)Get(rg,"HasBoundaryData") || rBounds.Count!=2 || ((float[])Get(rg,"OffsetX")).Length!=2 || Math.Abs(((float[])Get(rg,"OffsetX"))[1]-220f)>0.01f)
            throw new Exception("Group metadata did not survive .ghs persistence");
          originalCurrentField.SetValue(null,tempPrefs);
          Form favView=null;
          try{
            favView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,shortcutCallback},null);
            var favQuery=(TextBox)Get(favView,"query");
            favQuery.Text="divide";
            var favRows=(Array)Get(favView,"rows");
            if(favRows.Length==0)throw new Exception("Favorite toggle test found no rows");
            Guid favId=(Guid)favRows.GetValue(0).GetType().GetProperty("Id").GetValue(favRows.GetValue(0));
            // Drive the real MouseDown handler with Ctrl + Alternate at the
            // centre of row 0 so the event seam (not only ToggleFavoriteAt) is
            // covered: add, remove and add again must all persist.
            var listDown=palette.GetMethod("ListDown",Flags);
            var favHit=new PointF((int)Get(favView,"listX")+40,(int)Get(favView,"listTop")+(int)Get(favView,"rowHeight")/2f);
            Action favClick=()=>{
              var me=new MouseEventArgs(MouseButtons.Alternate,Keys.Control,favHit,null,0f);
              listDown.Invoke(favView,new object[]{Get(favView,"backdrop"),me});
            };
            favClick();
            var favList=(System.Collections.IList)Get(tempPrefs,"Favorites");
            if(favList.Count!=1 || (Guid)favList[0]!=favId)throw new Exception("Ctrl+right-click favorite was not added");
            var rereadFav=(object)loadAtMethod.Invoke(null,new object[]{groupPrefsPath});
            var rereadFavList=(System.Collections.IList)Get(rereadFav,"Favorites");
            if(rereadFavList.Count!=1 || (Guid)rereadFavList[0]!=favId)throw new Exception("Favorite was not saved to GH2 .ghs");
            favClick();
            if(((System.Collections.IList)Get(tempPrefs,"Favorites")).Count!=0)throw new Exception("Second favorite toggle did not remove star");
            var rereadRemoved=(object)loadAtMethod.Invoke(null,new object[]{groupPrefsPath});
            if(((System.Collections.IList)Get(rereadRemoved,"Favorites")).Count!=0)throw new Exception("Removed favorite was not saved to GH2 .ghs");
            Log("PASS GH2 Ctrl+Right-click favorite toggles and persists in isolated preferences");
            // Re-add for three row-star captures (one per design); the star is
            // drawn beside the favorited component name using design tokens.
            favClick();
            if(((System.Collections.IList)Get(tempPrefs,"Favorites")).Count!=1)throw new Exception("Favorite re-add failed before row-star capture");
            foreach(int starDesign in new[]{0,1,2}){
              Set(tempPrefs,"Design",starDesign);Set(tempPrefs,"Layout",0);
              Set(tempPrefs,"ShowRail",false);Set(tempPrefs,"RailFloating",false);
              var starView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,shortcutCallback},null);
              try{
                palette.GetMethod("Open",Flags).Invoke(starView,new object[]{editor,new PointF(350,320)});
                ((TextBox)Get(starView,"query")).Text="divide";
                PumpUntil(()=>false,160);
                Capture(starView,Path.Combine(Path.GetDirectoryName(log),"Popup-Favorite-D"+starDesign+".png"));
              }finally{if(starView.Visible)starView.Close();else starView.Dispose();}
            }
            favClick();
            if(((System.Collections.IList)Get(tempPrefs,"Favorites")).Count!=0)throw new Exception("Favorite click remove failed after row-star captures");
            Log("PASS GH2 favorited row star rendered in all designs");
            // Scrolled-list regression (live 0.2.24 bug): toggling a favorite
            // far down the list must keep the same row under the pointer and
            // keep the scroll offset, so a second click removes the same star.
            Set(tempPrefs,"Design",0);Set(tempPrefs,"Layout",0);
            Set(tempPrefs,"ShowRail",false);Set(tempPrefs,"RailFloating",false);
            var scrollView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,shortcutCallback},null);
            try{
              palette.GetMethod("Open",Flags).Invoke(scrollView,new object[]{editor,new PointF(350,320)});
              ((TextBox)Get(scrollView,"query")).Text="a";
              var scrollRows=(Array)Get(scrollView,"rows");
              if(scrollRows.Length<=24)throw new Exception("Scrolled favorite test needs more than 24 rows, got "+scrollRows.Length);
              Set(scrollView,"scroll",15);Set(scrollView,"selected",19);Set(scrollView,"hover",-1);
              int sListX=(int)Get(scrollView,"listX"), sListTop=(int)Get(scrollView,"listTop"), sRowH=(int)Get(scrollView,"rowHeight");
              var sHit=new PointF(sListX+40,sListTop+4*sRowH+sRowH/2f);
              Guid sId=(Guid)scrollRows.GetValue(19).GetType().GetProperty("Id").GetValue(scrollRows.GetValue(19));
              Action sClick=()=>{
                var me=new MouseEventArgs(MouseButtons.Alternate,Keys.Control,sHit,null,0f);
                listDown.Invoke(scrollView,new object[]{Get(scrollView,"backdrop"),me});
              };
              sClick();
              var sFavs=(System.Collections.IList)Get(tempPrefs,"Favorites");
              if(sFavs.Count!=1 || (Guid)sFavs[0]!=sId)throw new Exception("Scrolled favorite click did not favorite row 19");
              if((int)Get(scrollView,"scroll")!=15 || (int)Get(scrollView,"selected")!=19)
                throw new Exception("Favorite toggle moved the scrolled list: scroll="+Get(scrollView,"scroll")+" selected="+Get(scrollView,"selected"));
              var sRowAt=palette.GetMethod("RowAt",Flags);
              if((int)sRowAt.Invoke(scrollView,new object[]{sHit})!=19)
                throw new Exception("Row under the pointer changed after favoring");
              sClick();
              if(((System.Collections.IList)Get(tempPrefs,"Favorites")).Count!=0)
                throw new Exception("Second click on scrolled favorite row did not remove it");
              if((int)Get(scrollView,"scroll")!=15 || (int)Get(scrollView,"selected")!=19)
                throw new Exception("Second favorite toggle moved the scrolled list");
              Log("PASS GH2 scrolled favorite toggle keeps viewport and same row under pointer");
            }finally{if(scrollView.Visible)scrollView.Close();else scrollView.Dispose();}
            // Shift-click / @alias browsing: group row first, then member rows,
            // with selection moved to the first member so single placement is default.
            palette.GetMethod("OpenGroupMembers",Flags).Invoke(favView,new object[]{g});
            var aliasRows=(Array)Get(favView,"rows");
            if(aliasRows.Length<2)throw new Exception("Group member browse did not list members: rows="+aliasRows.Length);
            if(!ReferenceEquals(Get(aliasRows.GetValue(0),"Group"),g))
              throw new Exception("Group alias view first row should be the whole group");
            if((int)Get(favView,"selected")!=1)throw new Exception("Member browse should select the first member row");
            if(((string)((TextBox)Get(favView,"query")).Text)!="@tg ")throw new Exception("Member browse query was not @alias");
            Log("PASS GH2 Shift-click/@alias member browse keeps group row first and selects a single member row");
            // Whole-token alias parsing: default "group1" and "fv" aliases must
            // not be swallowed by @gr/@fv prefix checks; @:fv still opens favorites.
            var aliasField=groupType.GetField("Alias",Flags);
            Form aliasView=null;
            try{
              aliasField.SetValue(g,"group1");
              aliasView=(Form)Activator.CreateInstance(palette,Flags,null,new object[]{job,divide.Parameters.Outputs.ElementAt(0),false,shortcutCallback},null);
              var aq=(TextBox)Get(aliasView,"query");
              aq.Text="@group1";
              var ar=(Array)Get(aliasView,"rows");
              if(ar.Length<2 || !ReferenceEquals(Get(ar.GetValue(0),"Group"),g))
                throw new Exception("Whole-token @group1 alias query failed rows="+ar.Length);
              aq.Text="@group1 Slice";
              ar=(Array)Get(aliasView,"rows");
              if(ar.Length<1 || !ReferenceEquals(Get(ar.GetValue(0),"Group"),g))
                throw new Exception("@group1 filtered query lost group row");
              aliasField.SetValue(g,"fv");
              aq.Text="@fv";
              ar=(Array)Get(aliasView,"rows");
              if(ar.Length<1 || !ReferenceEquals(Get(ar.GetValue(0),"Group"),g))
                throw new Exception("@fv should resolve exact group alias fv before favorites");
              aq.Text="@:fv";
              ar=(Array)Get(aliasView,"rows");
              foreach(var r in ar)if(Get(r,"Group")!=null)throw new Exception("@:fv escaped group alias and listed a group");
            }finally{
              aliasField.SetValue(g,"tg");
              if(aliasView!=null){if(aliasView.Visible)aliasView.Close();else aliasView.Dispose();}
            }
          }finally{if(favView!=null){if(favView.Visible)favView.Close();else favView.Dispose();}}
        }finally{
          originalCurrentField.SetValue(null,originalCurrent);
          if(File.Exists(groupPrefsPath))File.Delete(groupPrefsPath);
        }
        var entry=Activator.CreateInstance(entryType,Flags,null,new object[0],null);
        entryType.GetField("Group",Flags).SetValue(entry,g);
        using(var gcanvasB=new Grasshopper2.UI.Canvas.Canvas()){
          var docB=Document.NewActiveDocument();gcanvasB.Document=docB;
          try{
            var polyB=GroupComp(docB,"00000000-6aaa-4a27-833e-f663e666b121",80,260);
            var originB=polyB.Parameters.Outputs.ElementAt(0);
            var drop=new PointF(360,420);
            placement.Invoke(null,new object[]{gcanvasB,originB,false,drop,entry});
            if(docB.Objects.Count!=3 || docB.Objects.AllWires.Count()!=2)
              throw new Exception("Forward group placement graph wrong objects="+docB.Objects.Count+" wires="+docB.Objects.AllWires.Count());
            var placed=docB.Objects.ActiveObjects.Where(o=>o!=polyB).OrderBy(o=>o.Attributes.Pivot.X).ToList();
            if(placed.Count!=2)throw new Exception("Forward group placement object count wrong");
            var cleanB=placed[0];var resizeB=placed[1];
            if(Math.Abs(cleanB.Attributes.Pivot.X-drop.X)>0.01f || Math.Abs(cleanB.Attributes.Pivot.Y-drop.Y)>0.01f ||
               Math.Abs(resizeB.Attributes.Pivot.X-(drop.X+220f))>0.01f || Math.Abs(resizeB.Attributes.Pivot.Y-drop.Y)>0.01f)
              throw new Exception("Group pivots were not translated to drop point: "+cleanB.Attributes.Pivot+" / "+resizeB.Attributes.Pivot);
            if(cleanB.InstanceId==cleanA.InstanceId || resizeB.InstanceId==resizeA.InstanceId)
              throw new Exception("Group paste reused original instance IDs");
            var wires=docB.Objects.AllWires.ToList();
            var compB=(Component)cleanB;var resizeCompB=(Component)resizeB;
            var inB=compB.Parameters.Inputs.ElementAt(0);
            var internalOut=compB.Parameters.Outputs.ElementAt(1);
            var internalIn=resizeCompB.Parameters.Inputs.ElementAt(1);
            var outB=resizeCompB.Parameters.Outputs.ElementAt(0);
            bool originLinked=wires.Any(w=>w.Source==originB.InstanceId && w.Target==inB.InstanceId);
            bool internalLinked=wires.Any(w=>w.Source==internalOut.InstanceId && w.Target==internalIn.InstanceId);
            if(!originLinked || !internalLinked)throw new Exception("Forward group wires missing origin="+originLinked+" internal="+internalLinked);
            docB.Undo.Undo();
            if(docB.Objects.Count!=1 || docB.Objects.AllWires.Count()!=0)
              throw new Exception("Group undo failed count="+docB.Objects.Count+" wires="+docB.Objects.AllWires.Count());
            docB.Undo.Redo();
            if(docB.Objects.Count!=3 || docB.Objects.AllWires.Count()!=2)throw new Exception("Group redo failed");
            var redoPlaced=docB.Objects.ActiveObjects.Where(o=>o!=polyB).OrderBy(o=>o.Attributes.Pivot.X).ToList();
            if(Math.Abs(redoPlaced[0].Attributes.Pivot.X-drop.X)>0.01f || Math.Abs(redoPlaced[0].Attributes.Pivot.Y-drop.Y)>0.01f)
              throw new Exception("Group redo did not restore translated pivots: "+redoPlaced[0].Attributes.Pivot);
            var drop2=new PointF(640,600);
            placement.Invoke(null,new object[]{gcanvasB,originB,false,drop2,entry});
            if(docB.Objects.Count!=5 || docB.Objects.AllWires.Count()!=4)throw new Exception("Second group placement graph wrong");
            var ids=docB.Objects.ActiveObjects.Select(o=>o.InstanceId).ToList();
            if(ids.Distinct().Count()!=ids.Count || ids.Contains(cleanA.InstanceId) || ids.Contains(resizeA.InstanceId))
              throw new Exception("Repeated group placement produced duplicate or stale IDs");
            Log("PASS GH2 forward group placement reconnects boundary, restores internal wire, moves to drop, undo/redo and repeat with fresh IDs");
            using(var gcanvasC=new Grasshopper2.UI.Canvas.Canvas()){
              var docC=Document.NewActiveDocument();gcanvasC.Document=docC;
              try{
                var moveC=GroupComp(docC,"00000000-66ce-4411-a8c7-d145bc30fd36",700,300);
                var targetIn=moveC.Parameters.Inputs.ElementAt(0);
                placement.Invoke(null,new object[]{gcanvasC,targetIn,true,new PointF(240,200),entry});
                if(docC.Objects.Count!=3 || docC.Objects.AllWires.Count()!=2)
                  throw new Exception("Reverse group placement graph wrong objects="+docC.Objects.Count+" wires="+docC.Objects.AllWires.Count());
                var placedC=docC.Objects.ActiveObjects.Where(o=>o!=moveC).OrderBy(o=>o.Attributes.Pivot.X).ToList();
                var resizeC=(Component)placedC[1];
                var outC=resizeC.Parameters.Outputs.ElementAt(0);
                if(!docC.Objects.AllWires.Any(w=>w.Source==outC.InstanceId && w.Target==targetIn.InstanceId))
                  throw new Exception("Reverse group placement did not connect outgoing boundary to target input");
                docC.Undo.Undo();
                if(docC.Objects.Count!=1 || docC.Objects.AllWires.Count()!=0)throw new Exception("Reverse group undo failed");
                Log("PASS GH2 reverse group placement connects saved outgoing boundary and undoes cleanly");
              }finally{docC.Close();}
            }
            var legacy=groupType.GetMethod("Clone",Flags).Invoke(g,null);
            Set(legacy,"HasBoundaryData",false);
            ((System.Collections.IList)Get(legacy,"Boundaries")).Clear();
            var legacyEntry=Activator.CreateInstance(entryType,Flags,null,new object[0],null);
            entryType.GetField("Group",Flags).SetValue(legacyEntry,legacy);
            using(var gcanvasD=new Grasshopper2.UI.Canvas.Canvas()){
              var docD=Document.NewActiveDocument();gcanvasD.Document=docD;
              try{
                var polyD=GroupComp(docD,"00000000-6aaa-4a27-833e-f663e666b121",80,260);
                var originD=polyD.Parameters.Outputs.ElementAt(0);
                placement.Invoke(null,new object[]{gcanvasD,originD,false,new PointF(360,420),legacyEntry});
                if(docD.Objects.Count!=3 || docD.Objects.AllWires.Count()!=1)
                  throw new Exception("Legacy group placement should restore internal wire only; wires="+docD.Objects.AllWires.Count());
                if(originD.Outputs.Count!=0)throw new Exception("Legacy group should not guess a boundary connection");
                Log("PASS GH2 legacy group without boundary metadata places with internal wires only and no guessed wire");
              }finally{docD.Close();}
            }
            // A failed group placement after paste (corrupt metadata) rolls back
            // every pasted object/wire, leaving the document unchanged.
            var corrupt=groupType.GetMethod("Clone",Flags).Invoke(g,null);
            ((float[])Get(corrupt,"OffsetX"))[0]=9999f;
            var corruptEntry=Activator.CreateInstance(entryType,Flags,null,new object[0],null);
            entryType.GetField("Group",Flags).SetValue(corruptEntry,corrupt);
            using(var gcanvasE=new Grasshopper2.UI.Canvas.Canvas()){
              var docE=Document.NewActiveDocument();gcanvasE.Document=docE;
              try{
                var polyE=GroupComp(docE,"00000000-6aaa-4a27-833e-f663e666b121",80,260);
                var originE=polyE.Parameters.Outputs.ElementAt(0);
                bool failed=false;
                try{placement.Invoke(null,new object[]{gcanvasE,originE,false,new PointF(360,420),corruptEntry});}
                catch(TargetInvocationException tie){if(tie.InnerException==null)throw;failed=true;}
                if(!failed)throw new Exception("Corrupt group layout metadata should fail placement");
                if(docE.Objects.Count!=1 || docE.Objects.AllWires.Count()!=0)
                  throw new Exception("Failed group placement did not roll back: objects="+docE.Objects.Count+" wires="+docE.Objects.AllWires.Count());
                Log("PASS GH2 failed group placement rolls back all pasted objects and wires");
              }finally{docE.Close();}
            }
          }finally{docB.Close();}
        }
      }finally{docA.Close();}
    }
   }finally{if(previous!=null)canvas.Document=previous;doc.Close();}
   }
   if(editor.Canvas.Document!=original)throw new Exception("Editor changed");
   // Quick creation (0.2.26): shared grammar creates native GH2 Number Slider,
   // Data Panel and Expression objects, wires reverse/forward numeric drags,
   // and undo/redo behaves as one placement. Runs in an isolated document.
   using(var qc=new Grasshopper2.UI.Canvas.Canvas()){
    var qd=Document.NewActiveDocument();qc.Document=qd;
    try{
     var placement=asm.GetType("WireSensei.GH2.Placement",true).GetMethod("Add",Flags);
     var qt=asm.GetType("WireSensei.QuickCreate",true);
     var qparse=qt.GetMethod("Parse",Flags);
     var qrowMethod=qt.GetMethod("Row",Flags);
     Func<string,object> QRow=s=>{var r=qparse.Invoke(null,new object[]{s});return r==null?null:qrowMethod.Invoke(r,null);};
     Func<object,PointF,object> PlaceQuick=(entry,at)=>{
      var before=qd.Objects.ActiveObjects.ToList();
      placement.Invoke(null,new object[]{qc,null,false,at,entry});
      return qd.Objects.ActiveObjects.Except(before).Single();
     };
     Action<object,decimal,decimal,decimal,int> CheckUi=(obj,value,lower,upper,decimals)=>{
      var n=GetProp(obj,"InternalNumber");var nt=n.GetType();
      if(Convert.ToInt32(GetProp(n,"Decimals"))!=decimals ||
         Convert.ToDecimal(GetProp(n,"Value"))!=value ||
         Convert.ToDecimal(GetProp(n,"Lower"))!=lower ||
         Convert.ToDecimal(GetProp(n,"Upper"))!=upper)
       throw new Exception("Slider UiNumber mismatch: "+n);
     };
     int baseCount=qd.Objects.Count;
     var sl=PlaceQuick(QRow("5<10<20"),new PointF(80,80));
     CheckUi(sl,10m,5m,20m,0);
     if(qd.Objects.Count!=baseCount+1)throw new Exception("Quick slider not added");
     qd.Undo.Undo();
     if(qd.Objects.Count!=baseCount)throw new Exception("Quick slider undo failed");
     qd.Undo.Redo();
     if(qd.Objects.Count!=baseCount+1)throw new Exception("Quick slider redo failed");
     qd.Undo.Undo();
     CheckUi(PlaceQuick(QRow("5..10..20"),new PointF(80,80)),10m,5m,20m,0);qd.Undo.Undo();
     CheckUi(PlaceQuick(QRow("1<10"),new PointF(80,80)),1m,1m,10m,0);qd.Undo.Undo();
     CheckUi(PlaceQuick(QRow("-3 < 0 < 2.50"),new PointF(80,80)),0m,-3m,2.5m,2);qd.Undo.Undo();
     CheckUi(PlaceQuick(QRow("0.5<5<5.000"),new PointF(80,80)),5m,0.5m,5m,3);qd.Undo.Undo();
     CheckUi(PlaceQuick(QRow("0<0<10"),new PointF(80,80)),0m,0m,10m,0);qd.Undo.Undo();
     var single=PlaceQuick(QRow("7"),new PointF(80,80));
     if(Convert.ToDecimal(GetProp(GetProp(single,"InternalNumber"),"Value"))!=7m)throw new Exception("Single quick slider 7 value mismatch");
     qd.Undo.Undo();
     var decimalSingle=PlaceQuick(QRow(".50"),new PointF(80,80));
     var dn=GetProp(decimalSingle,"InternalNumber");
     if(Convert.ToDecimal(GetProp(dn,"Value"))!=0.5m || Convert.ToInt32(GetProp(dn,"Decimals"))!=2)throw new Exception(".50 quick slider mismatch");
     qd.Undo.Undo();
     foreach(var invalid in new[]{"5<","5<5","0<6<5","1<2<3<4"})
      if(QRow(invalid)!=null)throw new Exception("Invalid slider range accepted: "+invalid);
     Log("PASS GH2 quick creation Number Slider values/ranges/precision and invalids");

     var p1=PlaceQuick(QRow("//hello world"),new PointF(80,160));
     if(p1.GetType().Name!="ValueObject" || (string)GetProp(p1,"Text")!="hello world" ||
        (string)GetProp(p1,"Value")!="hello world")throw new Exception("Value //hello world mismatch");
     qd.Undo.Undo();
     var p2=PlaceQuick(QRow("\"5c"),new PointF(80,160));
     if(p2.GetType().Name!="TextInputObject" || (string)GetProp(p2,"Contents")!="5c")
      throw new Exception("Quote-prefixed Text Input mismatch: "+GetProp(p2,"Contents"));
     qd.Undo.Undo();
     var p3=PlaceQuick(QRow("//99"),new PointF(80,160));
     if(p3.GetType().Name!="ValueObject" || (string)GetProp(p3,"Text")!="99" ||
        GetProp(p3,"Value") is not int || (int)GetProp(p3,"Value")!=99)throw new Exception("Numeric integer Value mismatch");
     qd.Undo.Undo();
     var p3b=PlaceQuick(QRow("//-0.25"),new PointF(80,160));
     if(p3b.GetType().Name!="ValueObject" || GetProp(p3b,"Value") is not double || Math.Abs((double)GetProp(p3b,"Value")+0.25)>0.0001)
      throw new Exception("Numeric decimal Value mismatch");
     qd.Undo.Undo();
     var p4=PlaceQuick(QRow("//"),new PointF(80,160));
     if(p4.GetType().Name!="ValueObject" || (string)GetProp(p4,"Text")!="" || GetProp(p4,"Value")==null ||
        (string)GetProp(p4,"Value")!="")
      throw new Exception("Empty // Value mismatch type="+p4.GetType().Name+" value="+GetProp(p4,"Value"));
     qd.Undo.Undo();
     Log("PASS GH2 quick creation uses native Text Input (quote) and Value (//) components");

     Func<object,int> ExprInputs=obj=>Convert.ToInt32(GetProp(GetProp(obj,"Parameters"),"InputCount"));
     var e1=PlaceQuick(QRow("f(x)=x*2"),new PointF(80,240));
     if((string)GetProp(e1,"Code")!="x*2"||ExprInputs(e1)!=1)throw new Exception("Expression f(x)=x*2 config mismatch code="+GetProp(e1,"Code")+" inputs="+ExprInputs(e1));
     qd.Undo.Undo();
     var e2=PlaceQuick(QRow("F(t) = t + 1"),new PointF(80,240));
     if((string)GetProp(e2,"Code")!="x + 1"||ExprInputs(e2)!=1)throw new Exception("Expression uppercase/spacing mismatch code="+GetProp(e2,"Code"));
     qd.Undo.Undo();
     var e3=PlaceQuick(QRow("f(width_1)=width_1/2"),new PointF(80,240));
     if((string)GetProp(e3,"Code")!="x/2"||ExprInputs(e3)!=1)throw new Exception("Expression variable-name mapping mismatch code="+GetProp(e3,"Code"));
     qd.Undo.Undo();
     var e4=PlaceQuick(QRow("f(x)=x^2+y"),new PointF(80,240));
     if((string)GetProp(e4,"Code")!="x^2+y"||ExprInputs(e4)!=2)throw new Exception("Expression multi-variable mismatch code="+GetProp(e4,"Code")+" inputs="+ExprInputs(e4));
     qd.Undo.Undo();
     if(QRow("f(x)=")!=null)throw new Exception("Empty expression RHS accepted");
     Log("PASS GH2 quick creation Expressions configure native code, variables and input count");

     var addProxy=ObjectProxies.Proxies.FirstOrDefault(p=>p!=null && !p.Obsolete && p.Nomen.Name=="Addition"&&p.Type!=null);
     if(addProxy==null)throw new Exception("GH2 Addition component not found for quick wiring test");
     var addComp=(Component)addProxy.Emit(null);
     if(!qd.Objects.Add(addComp,new PointF(500,140)))throw new Exception("Could not add Addition seed");
     var input0=addComp.Parameters.Inputs.ElementAt(0);
     int beforeCount=qd.Objects.Count,beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,input0,true,new PointF(180,120),QRow("5<10<20")});
     if(qd.Objects.Count!=beforeCount+1||qd.Objects.AllWires.Count()!=beforeWires+1)
      throw new Exception("Reverse slider quick create did not connect input");
     var placedSlider=qd.Objects.ActiveObjects.First(o=>o!=addComp && o is Grasshopper2.Parameters.IParameter && o.GetType().Name=="NumberSliderObject");
     if(!qd.Objects.AllWires.Any(w=>w.Source==placedSlider.InstanceId&&w.Target==input0.InstanceId))
      throw new Exception("Reverse slider wire endpoints wrong");
     qd.Undo.Undo();
     if(qd.Objects.Count!=beforeCount||qd.Objects.AllWires.Count()!=beforeWires)throw new Exception("Reverse slider undo failed");
     placement.Invoke(null,new object[]{qc,input0,true,new PointF(180,120),QRow("//99")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Numeric Panel did not connect to numeric input");
     qd.Undo.Undo();
     placement.Invoke(null,new object[]{qc,input0,true,new PointF(180,120),QRow("//hello")});
     if(qd.Objects.Count!=beforeCount+1||qd.Objects.AllWires.Count()!=beforeWires)throw new Exception("Text Panel should place without a numeric wire");
     qd.Undo.Undo();
     var concatProxy=ObjectProxies.FindById(new Guid("00000000-3057-44aa-8a8c-f5e5217df38c"));
     if(concatProxy==null)throw new Exception("GH2 Concatenate component not found for text quick-create test");
     var concatComp=(Component)concatProxy.Emit(null);
     if(!qd.Objects.Add(concatComp,new PointF(500,220)))throw new Exception("Could not add Concatenate seed");
     var textInput=concatComp.Parameters.Inputs.ElementAt(0);
     placement.Invoke(null,new object[]{qc,textInput,true,new PointF(180,220),QRow("\"hello")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Reverse Text Input quick create did not connect to text input");
     qd.Undo.Undo();
     placement.Invoke(null,new object[]{qc,input0,true,new PointF(180,260),QRow("\"hello")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Reverse Text Input quick create did not connect to generic input");
     qd.Undo.Undo();
     var sourceSlider=PlaceQuick(QRow("2"),new PointF(60,300));
     beforeCount=qd.Objects.Count;beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,(IParameter)sourceSlider,false,new PointF(240,300),QRow("f(x)=x*2")});
     if(qd.Objects.Count!=beforeCount+1||qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Forward Expression quick create did not connect input");
     qd.Undo.Undo();
     var polyProxy=ObjectProxies.FindById(new Guid("00000000-6aaa-4a27-833e-f663e666b121"));
     if(polyProxy==null)throw new Exception("GH2 curve seed component not found for Expression test");
     var polySeed=(Component)polyProxy.Emit(null);
     if(!qd.Objects.Add(polySeed,new PointF(500,360)))throw new Exception("Could not add curve seed");
     var curveOut=polySeed.Parameters.Outputs.ElementAt(0);
     beforeCount=qd.Objects.Count;beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,curveOut,false,new PointF(240,360),QRow("f(x)=x^2")});
     if(qd.Objects.Count!=beforeCount+1)throw new Exception("Expression from curve source was not placed");
     if(qd.Objects.AllWires.Count()!=beforeWires)throw new Exception("Curve output must not wire into quick Expression");
     qd.Undo.Undo();
     // Reverse quick slider into a quick-created Expression input (twin of GH1).
     var exprTarget=PlaceQuick(QRow("f(x)=x*2"),new PointF(700,420));
     var exprInput=((Component)exprTarget).Parameters.Inputs.ElementAt(0);
     beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,exprInput,true,new PointF(560,420),QRow("5<10<20")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Reverse slider quick create did not connect to Expression input");
     qd.Undo.Undo();
     // Expression output is numeric: placing a single-Curve-input component
     // from it must not wire (GH1 twin behavior).
     var exprSrc=PlaceQuick(QRow("f(x)=x+3"),new PointF(700,500));
     var exprOut=((Component)exprSrc).Parameters.Outputs.ElementAt(0);
     var et=asm.GetType("WireSensei.Entry",true);
     var curveEntry=Activator.CreateInstance(et,Flags,null,new object[0],null);
     et.GetProperty("Id",Flags).SetValue(curveEntry,new Guid("00000000-92d2-46f3-b9e1-b8f23594dd2e"),null);
     et.GetField("Name",Flags).SetValue(curveEntry,"Curve Domain");
     beforeCount=qd.Objects.Count;beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,exprOut,false,new PointF(320,500),curveEntry});
     if(qd.Objects.Count!=beforeCount+1)throw new Exception("Curve Domain placement from Expression failed");
     if(qd.Objects.AllWires.Count()!=beforeWires)throw new Exception("Expression output must not wire into a curve input");
     qd.Undo.Undo();
     // A non-numeric Value (//ge) must not connect forward into Expression;
     // a numeric Value (//99) still must.
     var textValue=PlaceQuick(QRow("//ge"),new PointF(700,580));
     beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,(IParameter)textValue,false,new PointF(400,580),QRow("f(x)=x+5")});
     if(qd.Objects.AllWires.Count()!=beforeWires)throw new Exception("Text Value //ge must not wire into Expression");
     qd.Undo.Undo();
     var numValue=PlaceQuick(QRow("//99"),new PointF(700,620));
     beforeWires=qd.Objects.AllWires.Count();
     placement.Invoke(null,new object[]{qc,(IParameter)numValue,false,new PointF(400,620),QRow("f(x)=x+5")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Numeric Value //99 must wire into Expression");
     qd.Undo.Undo();
     placement.Invoke(null,new object[]{qc,input0,true,new PointF(240,300),QRow("f(x)=x*2")});
     if(qd.Objects.AllWires.Count()!=beforeWires+1)throw new Exception("Reverse Expression quick create did not connect input");
     qd.Undo.Undo();qd.Undo.Undo();qd.Undo.Undo();
     Log("PASS GH2 quick creation reverse slider/panel and forward/reverse expression wiring with undo");
    }finally{qd.Close();}
   }
   // Quick-create rows appear in the GH2 popup before normal matches and
   // DescribeRanking feeds Inspect last ranking.
   {
    var qPalette=asm.GetType("WireSensei.GH2.Palette",true);
    var qpick=new Pick{Place=e=>{}};
    var qcb=Delegate.CreateDelegate(qPalette.GetConstructors(Flags).Single(c=>!c.IsStatic).GetParameters()[3].ParameterType,qpick,typeof(Pick).GetMethod("Select"));
    var qview=(Form)Activator.CreateInstance(qPalette,Flags,null,new object[]{job,null,false,qcb},null);
    try{
     var qbox=(TextBox)Get(qview,"query");
     qbox.Text="5<10<20";
     var qrows=(Array)Get(qview,"rows");
     if(qrows.Length==0 || Get(qrows.GetValue(0),"Recipe")==null || (string)Get(qrows.GetValue(0),"Name")!="Number Slider")
      throw new Exception("Quick slider row missing from popup");
     qbox.Text="\"5c";
     qrows=(Array)Get(qview,"rows");
     if(qrows.Length==0 || Get(qrows.GetValue(0),"Recipe")==null || (string)Get(qrows.GetValue(0),"Name")!="Text Input" ||
        (string)Get(qrows.GetValue(0),"Category")!="5c")throw new Exception("Text Input quick row missing from popup");
     qbox.Text="//";
     qrows=(Array)Get(qview,"rows");
     if(qrows.Length==0 || Get(qrows.GetValue(0),"Recipe")==null || (string)Get(qrows.GetValue(0),"Name")!="Value" ||
        (string)Get(qrows.GetValue(0),"Category")!="Create")throw new Exception("Bare // Value quick row missing from popup");
     qbox.Text="//5";
     qrows=(Array)Get(qview,"rows");
     if(qrows.Length==0 || Get(qrows.GetValue(0),"Recipe")==null || (string)Get(qrows.GetValue(0),"Name")!="Value" ||
        (string)Get(qrows.GetValue(0),"Category")!="5")throw new Exception("Value quick row missing from popup");
     qbox.Text="f(x)=x+5";
     qrows=(Array)Get(qview,"rows");
     if(qrows.Length==0 || Get(qrows.GetValue(0),"Recipe")==null || (string)Get(qrows.GetValue(0),"Name")!="Expression")
      throw new Exception("Expression quick row missing from popup");
     qbox.Text="5<";
     qrows=(Array)Get(qview,"rows");
     foreach(var r in qrows)if(Get(r,"Recipe")!=null)throw new Exception("Invalid slider range should not create a quick row");
     qbox.Text="5<10<20";
     string ranking=(string)qPalette.GetMethod("DescribeRanking",Flags).Invoke(qview,null);
     if(!ranking.Contains("Scope:") || !ranking.Contains("Number Slider") || !ranking.Contains("quick create"))
      throw new Exception("DescribeRanking missing quick row: "+ranking);
     Log("PASS GH2 quick-create rows and DescribeRanking feed popup and Inspect last ranking");
    }finally{qview.Dispose();}
   }
    // Quick row ordering: query text "7" returns quick slider first, plus any ordinary matches.
    // (The following assertions also cover Last popup timing/ranking diagnostics.)
    // Last timing/ranking are populated when the shortcut search opens above.
    var pluginType=asm.GetType("WireSensei.GH2.WirePlugin",true);
    string lastTiming=(string)pluginType.GetField("LastTiming",Flags).GetValue(null);
    string lastRanking=(string)pluginType.GetField("LastRanking",Flags).GetValue(null);
    if(string.IsNullOrEmpty(lastTiming) || !lastTiming.Contains("Shortcut search opened"))
     throw new Exception("Last popup timing diagnostic was not populated: "+lastTiming);
    if(string.IsNullOrEmpty(lastRanking) || !lastRanking.Contains("Scope:"))
     throw new Exception("Last ranking diagnostic was not populated: "+lastRanking);
    Log("PASS GH2 Last popup timing and Last ranking diagnostics populate from search");
    // First popup state; restore in-memory preferences.
   // Restore in-memory option values; the diagnostic driver never saves them.
   Set(prefsCurrent,"Enabled",savedEnabled);Set(prefsCurrent,"SmartConnections",savedSmart);
   Set(prefsCurrent,"StatisticalRanking",savedStatistical);Set(prefsCurrent,"ContinuousLearning",savedContinuous);
   Set(prefsCurrent,"Layout",savedLayout);Set(prefsCurrent,"Design",savedDesign);Set(prefsCurrent,"Accent",savedAccent);
   Set(prefsCurrent,"Shortcut",savedShortcut);Set(prefsCurrent,"CustomShortcut",savedCustom);
   Set(prefsCurrent,"ShowRail",savedShowRail);Set(prefsCurrent,"RailFloating",savedRailFloating);
   Log("PASS Windows GH2");
  }catch(Exception ex){
   Log(ex.ToString());
   foreach(var line in Rhino.RhinoApp.CommandHistoryWindowText.Split('\n'))
    if(line.Contains("WireSensei GH2:"))Log(line);
  }
 }
 sealed class Pick{public Action<object> Place;public void Select(object entry)=>Place(entry);}
}

