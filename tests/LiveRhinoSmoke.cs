// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Grasshopper.Kernel.Data;
public static class LiveWS {
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool PostMessage(IntPtr hwnd,int message,IntPtr button,IntPtr flags);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool GetKeyboardState(byte[] state);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool SetKeyboardState(byte[] state);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out int color,out byte alpha,out int flags);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr button,IntPtr point);
 static BindingFlags flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Get(object o,string n)=>o.GetType().GetField(n,flags).GetValue(o);
 static void Set(object o,string n,object v)=>o.GetType().GetField(n,flags).SetValue(o,v);
 static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,flags).Invoke(o,args);
 static void Wait(Func<bool> ready){
  var sw=Stopwatch.StartNew();
  while(!ready() && sw.ElapsedMilliseconds<12000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  if(!ready())throw new Exception("Timeout");
 }
 public static void Run(string path){try{Test(path);}catch(Exception e){File.AppendAllText(path,e.ToString());}}
 // Launch only in a dedicated blank Rhino session. Return to the host message loop
 // between key presses. Do not send input to other applications.
 public static void NativeKeys(string path){
  var canvas=Instances.ActiveCanvas;
  if(canvas==null || canvas.Document!=null)throw new Exception("Clean test session required");
  var ws=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="WireSensei");
  var listener=ws.GetType("WireSensei.Startup").GetMethod("Active",flags).Invoke(null,null);
  var pref=ws.GetType("WireSensei.Preferences").GetField("Current",flags).GetValue(null);
  var timer=new Timer{Interval=150};
  int step=0,n=0;
  Action<string> log=s=>File.AppendAllText(path,s+"\n");
  var doc=new GH_Document();
  timer.Tick+=(sender,args)=>{
   try{
    if(++n>145)throw new Exception("Timeout at "+step);
    if(Get(listener,"cache")==null)return;
    var pop=(Control)Get(listener,"popup");
    if(step%4==0){
     if(step==4){canvas.Document=doc;doc.AddObject(new GH_NumberSlider(),false);}
     Set(pref,"Shortcut",4);
     canvas.FindForm().Activate();canvas.Focus();
    }else if(step%4==3){
     if(!pop.Visible)return;
     log("PASS native loop double Tab step "+step);
     Call(pop,"Dismiss");
    }else{
     log("Tab canvas focused "+canvas.Focused);
     PostMessage(canvas.Handle,0x100,(IntPtr)Keys.Tab,(IntPtr)1);
     PostMessage(canvas.Handle,0x101,(IntPtr)Keys.Tab,(IntPtr)(-1073741823));
    }
    if(++step<8)return;
    timer.Stop();
    // Test only the UI thread's modifier state, without sending system-wide keystrokes.
    Set(pref,"Shortcut",0);
    ws.GetType("WireSensei.Options").GetMethod("RegisterShortcut",flags).Invoke(null,null);
    canvas.Focus();
    var before=new byte[256];
    if(!GetKeyboardState(before))throw new Exception("No keyboard state");
    var keys=(byte[])before.Clone();
    keys[16]=keys[17]=keys[160]=keys[162]=128;
    try{
     if(!SetKeyboardState(keys))throw new Exception("No modifier state");
     PostMessage(canvas.Handle,0x100,(IntPtr)Keys.K,(IntPtr)1);
     PostMessage(canvas.Handle,0x101,(IntPtr)Keys.K,(IntPtr)(-1073741823));
     Application.DoEvents();
    }finally{SetKeyboardState(before);}
    Wait(()=>pop.Visible);
    log("PASS Ctrl Shift K");
    Call(pop,"Dismiss");
   }catch(Exception e){log("FAIL "+e);}
   timer.Stop();timer.Dispose();
   if(canvas.Document==doc)canvas.Document=null;
   doc.Dispose();log("FINISHED");
   if(canvas.Document==null && !Rhino.RhinoDoc.ActiveDoc.Modified)Rhino.RhinoApp.RunScript("_-Exit",false);
  };
  timer.Start();
 }
 static void TestReleaseFallback(object listener,Grasshopper.GUI.Canvas.GH_Canvas canvas,IGH_Param socket,Control popup){
  var grip=Point.Round(canvas.Viewport.ProjectPoint(socket.Attributes.OutputGrip));
  var end=new Point(canvas.Width*2/3,canvas.Height/2);
  void Release(bool observed){
   Call(listener,"Down",canvas,new MouseEventArgs(MouseButtons.Left,1,grip.X,grip.Y,0));
   if(Get(listener,"origin")!=socket || canvas.ActiveInteraction!=null)throw new Exception("Unexpected gesture state");
   // Simulate GH clearing the interaction and swallowing the managed MouseUp.
   Set(listener,"dragging",observed);
   var message=Message.Create(canvas.Handle,0x202,IntPtr.Zero,(IntPtr)((end.Y<<16)|end.X));
   if(((IMessageFilter)listener).PreFilterMessage(ref message))throw new Exception("Consumed native release");
  }
  Release(false);
  Application.DoEvents();
  if(popup.Visible)throw new Exception("Recovered a non-wire click");
  Release(true);
  Call(listener,"Down",canvas,new MouseEventArgs(MouseButtons.Left,1,end.X,end.Y,0));
  Application.DoEvents();
  if(popup.Visible)throw new Exception("Recovered a cancelled gesture");
  Release(true);
  Wait(()=>popup.Visible);
  Call(popup,"Dismiss");
  Application.DoEvents();
 }
 public static void WireCheck(string path){
  var canvas=Instances.ActiveCanvas;
  if(canvas==null || canvas.Document!=null)throw new Exception("Clean test session required");
  var ws=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="WireSensei");
  Action<string> log=s=>File.AppendAllText(path,s+"\n");
  log(ws.Location+" "+ws.ManifestModule.ModuleVersionId);
  var listener=ws.GetType("WireSensei.Startup").GetMethod("Active",flags).Invoke(null,null);
  var timing=ws.GetType("WireSensei.Options").GetField("LastTiming",flags);
  var pref=ws.GetType("WireSensei.Preferences").GetField("Current",flags).GetValue(null);
  var learning=Get(pref,"ContinuousLearning");
  Set(pref,"ContinuousLearning",false);
  var doc=new GH_Document();
  try{
   canvas.Document=doc;
   var c=(IGH_Component)Instances.ComponentServer.EmitObject(new Guid("e64c5fb1-845c-4ab1-8911-5f338516ba67"));
   c.CreateAttributes();c.Attributes.Pivot=new PointF(400,270);doc.AddObject(c,false);
   doc.NewSolution(false);canvas.FindForm().Activate();canvas.Focus();canvas.Refresh();
   // Let Rhino finish activating its main window before testing keyboard focus.
   // Then force a cold catalog separately, with the editor actually foreground.
   Wait(()=>Get(listener,"cache")!=null && canvas.Visible);
   var settle=Stopwatch.StartNew();
   while(settle.ElapsedMilliseconds<1800){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   canvas.FindForm().Activate();
   Wait(()=>canvas.Focus() && canvas.FindForm().ContainsFocus);
   Set(listener,"cache",null);
   void mouse(int msg,int button,Point pt)=>SendMessage(canvas.Handle,msg,(IntPtr)button,(IntPtr)((pt.Y<<16)|(pt.X&65535)));
   int misses=0;
   for(int i=0;i<87;i++){
    bool reverse=i>=60 || i%2!=0;
    var socket=reverse?c.Params.Input[i%3]:c.Params.Output[0];
    var start=Point.Round(canvas.Viewport.ProjectPoint(reverse?socket.Attributes.InputGrip:socket.Attributes.OutputGrip));
    var end=new Point(reverse?135:canvas.Width-110,i>=84?110+145*(i-84):130+i*3);
    if(!canvas.ClientRectangle.Contains(start)||!canvas.ClientRectangle.Contains(end))throw new Exception("Canvas too small "+canvas.ClientSize);
    canvas.Focus();
    mouse(0x201,1,start);
    if(i%4<2 || i>=60)mouse(0x200,1,end);
    if(i>=60){
     var hold=Stopwatch.StartNew();
     while(hold.ElapsedMilliseconds<95){Application.DoEvents();System.Threading.Thread.Sleep(3);}
    }
    var sw=Stopwatch.StartNew();
    mouse(0x202,0,end);
    var handler=sw.Elapsed.TotalMilliseconds;
    Control pop=null;
    do{Application.DoEvents();pop=(Control)Get(listener,"popup");}
    while(pop?.Visible!=true && sw.ElapsedMilliseconds<(i==0?5000:600));
    var elapsed=sw.Elapsed.TotalMilliseconds;
    if(pop?.Visible!=true){log("MISS "+i+" "+timing.GetValue(null));misses++;continue;}
    var box=pop.Controls.OfType<TextBox>().Single();
    log("trial "+i+" "+handler.ToString("F1")+" "+elapsed.ToString("F1")+" "+timing.GetValue(null));
    if(!box.Focused)throw new Exception("Lost focus "+i+" canvas="+canvas.Focused+" editor="+canvas.FindForm().ContainsFocus);
    if(i==0){
     log("System motion duration "+Get(pop,"fadeDuration"));
     box.Text="//99";
     Wait(()=>Get(listener,"cache")!=null && pop.Controls.OfType<ListBox>().Single().Items.Count==1);
     if(box.Text!="//99" || !box.Focused)throw new Exception("Lost startup query");
     log("Startup query retained");
    }
    if(i<84)Call(pop,"Dismiss");
    else{
     box.Text="//99";Call(pop,"QueuePick");Wait(()=>!pop.Visible);
     if(socket.SourceCount!=1 || !(socket.Sources[0] is GH_Panel p) || p.UserText!="99")
      throw new Exception("Failed "+socket.Name+" "+timing.GetValue(null));
     log("Connected "+socket.Name);
    }
    Application.DoEvents();
   }
   if(misses!=0 || c.Params.Output[0].VolatileDataCount!=99)throw new Exception("Misses "+misses+" count "+c.Params.Output[0].VolatileDataCount);
   TestReleaseFallback(listener,canvas,c.Params.Output[0],(Control)Get(listener,"popup"));
   var sink=new Param_Number();sink.CreateAttributes();sink.Attributes.Pivot=new PointF(650,270);
   doc.AddObject(sink,false);doc.NewSolution(false);canvas.Refresh();
   var src=Point.Round(canvas.Viewport.ProjectPoint(c.Params.Output[0].Attributes.OutputGrip));
   var dst=Point.Round(canvas.Viewport.ProjectPoint(sink.Attributes.InputGrip));
   mouse(0x201,1,src);mouse(0x200,1,dst);mouse(0x202,0,dst);Application.DoEvents();
   if(((Control)Get(listener,"popup")).Visible || !sink.Sources.Contains(c.Params.Output[0]))
    throw new Exception("Normal wire interrupted");
   log("Normal wire retained without popup");
   var motion=Get(pref,"PopupMotionMs");
   try{
    foreach(int ms in new[]{60,90,0}){
     Set(pref,"PopupMotionMs",ms);
     canvas.Focus();
     var end=new Point(canvas.Width-110,110);
     mouse(0x201,1,src);mouse(0x200,1,end);mouse(0x202,0,end);
     var palette=(Control)Get(listener,"popup");
     Wait(()=>palette.Visible);
     var field=palette.Controls.OfType<TextBox>().Single();
     var rect=palette.Bounds;
     var fade=(Timer)Get(palette,"fade");
     var sample=Stopwatch.StartNew();
     var alphas=new System.Collections.Generic.List<byte>();
     do{
      if(!field.Focused || palette.Bounds!=rect)throw new Exception("Popup moved or lost focus");
      if(GetLayeredWindowAttributes(palette.Handle,out var col,out var opacity,out var attrs)){
       if(alphas.Count==0 || alphas.Last()!=opacity)alphas.Add(opacity);
      }
      if(!fade.Enabled)break;
      Application.DoEvents();System.Threading.Thread.Sleep(2);
     }while(sample.ElapsedMilliseconds<600);
     log("Motion "+ms+" ms, sampled "+sample.ElapsedMilliseconds+" ms, opacity "+string.Join(",",alphas));
     if(fade.Enabled || (ms>0 && (alphas.Count<2 || alphas.Last()!=255 || !alphas.SequenceEqual(alphas.OrderBy(x=>x)))))throw new Exception("Motion failed");
     Call(palette,"Dismiss");
     canvas.Focus();
     mouse(0x201,1,src);mouse(0x200,1,end);mouse(0x202,0,end);
     Wait(()=>palette.Visible);
     canvas.Focus();
     var key=Message.Create(canvas.Handle,0x100,(IntPtr)Keys.C,(IntPtr)1);
     if(!((IMessageFilter)palette).PreFilterMessage(ref key))throw new Exception("Canvas recovery");
     Wait(()=>field.Text.Equals("c",StringComparison.OrdinalIgnoreCase));
     if(!field.Focused || fade.Enabled)throw new Exception("First key or animation cancellation");
     PostMessage(field.Handle,0x100,(IntPtr)Keys.Escape,(IntPtr)1);
     Wait(()=>!palette.Visible);
     log("First key retained, Escape dismissed "+ms);
    }
   }finally{Set(pref,"PopupMotionMs",motion);}
   log("PASS");
  }catch(Exception ex){log(ex.ToString());throw;}
  finally{canvas.Document=null;doc.Dispose();Set(pref,"ContinuousLearning",learning);}
 }
 static void Test(string path){
  Action<string> log=s=>File.AppendAllText(path,s+"\n");
  var canvas=Instances.ActiveCanvas;
  if(canvas==null || canvas.Document!=null)throw new Exception("Requires clean test session");
  var ws=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="WireSensei");
  log(ws.FullName);
  var pref=ws.GetType("WireSensei.Preferences").GetField("Current",flags).GetValue(null);
  Set(pref,"ContinuousLearning",false);
  Set(pref,"Enabled",true);
  var startListener=ws.GetType("WireSensei.Startup").GetMethod("Active",flags).Invoke(null,null);
  Call(startListener,"StartSearch");
  Wait(()=>((Control)Get(startListener,"popup"))?.Visible==true);
  var startPopup=(Control)Get(startListener,"popup");
  if(canvas.Document!=null)throw new Exception("Search created a document before selection");
  Call(startPopup,"Dismiss");
  log("PASS Search before first document");
  var originalShortcut=Get(pref,"Shortcut");
  Set(pref,"Shortcut",4);
  canvas.Focus();
  void DoubleTab(){
   for(int i=0;i<2;i++){
    PostMessage(canvas.Handle,0x100,(IntPtr)Keys.Tab,(IntPtr)1);
    PostMessage(canvas.Handle,0x101,(IntPtr)Keys.Tab,(IntPtr)(-1073741823));
   }
  }
  DoubleTab();
  Wait(()=>startPopup.Visible);
  startPopup.Controls.OfType<TextBox>().Single().Text="//6";
  Call(startPopup,"Pick",startPopup.Controls.OfType<ListBox>().Single().SelectedItem);
  Wait(()=>canvas.Document!=null && canvas.Document.ObjectCount==1);
  log("PASS double Tab and first placement");
  var styles=(System.Collections.IList)Get(pref,"Styles");
  var swatch=Activator.CreateInstance(ws.GetType("WireSensei.Swatch"));
  Set(swatch,"Name","Opacity check");Set(swatch,"Paper",0x70ffffff);
  Set(swatch,"Ink",Color.Black.ToArgb());Set(swatch,"Highlight",Color.Silver.ToArgb());
  var previous=Get(pref,"Theme");
  styles.Add(swatch);Set(pref,"Theme",7+styles.Count);
  canvas.Focus();DoubleTab();
  Wait(()=>startPopup.Visible);
  log("PASS queued double Tab after placement");
  byte alpha=0;
  Wait(()=>GetLayeredWindowAttributes(startPopup.Handle,out var rgb,out alpha,out var mask) && alpha==112);
  if(alpha!=112)
    throw new Exception("Popup opacity "+alpha);
  log("PASS popup alpha "+alpha);
  Call(startPopup,"Dismiss");
  Set(pref,"Theme",previous);styles.Remove(swatch);
  Set(pref,"Shortcut",originalShortcut);
  var firstDoc=canvas.Document;
  firstDoc.UndoServer.PerformUndo();
  canvas.Document=null;
  Instances.DocumentServer.RemoveDocument(firstDoc);
  var prefType=pref.GetType();
  var fresh=prefType.GetMethod("WithDefaults",flags).Invoke(null,new[]{Activator.CreateInstance(prefType)});
  var templates=(System.Collections.IList)Get(fresh,"Groups");
  if(templates.Count!=8)throw new Exception("Bundled preset count");
  var doc=new GH_Document();
  canvas.Document=doc;
  try{
   var l=ws.GetType("WireSensei.Startup").GetMethod("Active",flags).Invoke(null,null);
   Call(l,"Schedule");
   Wait(()=>Get(l,"cache")!=null);
#if WIRESENSEI_COMPATIBILITY
   // Requires Human and the standard English GH catalog in a blank Rhino session.
   foreach(var template in templates){
    int before=doc.ObjectCount;
    l.GetType().GetMethod("PlaceGroup",flags).Invoke(null,new object[]{doc,null,false,template,new PointF(80,100)});
    if(doc.ObjectCount-before!=((System.Collections.IList)Get(template,"Members")).Count)throw new Exception("Preset "+template);
    log("PASS bundled "+template);
   }
   canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
   var entries=Get(Get(l,"cache"),"Start");
   var native=Delegate.CreateDelegate(typeof(Func<,,>).MakeGenericType(typeof(string),entries.GetType(),entries.GetType()),l,l.GetType().GetMethod("HostSearch",flags));
   object[] Query(string q)=>((System.Collections.IEnumerable)Call(pref,"Query",entries,q,false,native)).Cast<object>().ToArray();
   foreach(string q in new[]{"sec","SDiff","Custom Preview","mesh plane","MP","boolean difference","intersection","Custom Preview Lineweights","Swatch","Expression","Rectangle","Loft","Simple Mesh","Boundary Surfaces","Surface","Mesh | Plane","XY Plane"}){
    log(q+" => "+string.Join(", ",Query(q).Take(5).Select(x=>Get(x,"Name")+" ["+Get(x,"Nick")+"/"+Get(x,"Category")+"]")));
   }
   IGH_DocumentObject place(string q,IGH_Param source=null,string match=null){
    var hits=Query(q);
    var row=match==null?hits.First():hits.First(x=>(string)Get(x,"Name")==match && (match!="Custom Preview"||(string)Get(x,"Category")=="Display") && (match!="Rectangle"||(string)Get(x,"Category")=="Curve"));
    int n=doc.ObjectCount;
    Call(l,"Place",doc,source,false,row,new PointF(90+180*(n%5),100+145*(n/5)));
    if(doc.ObjectCount!=n+1)throw new Exception("Placement count "+q);
    return doc.Objects.Last();
   }
   void test(string name,Action a){try{a();log("PASS "+name);}catch(Exception e){log("FAIL "+name+" "+e.GetBaseException().Message);}}
   void pair(string a,string b,int i,string exact=null){
    test(a+" -> "+b,()=>{
     canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
     Application.DoEvents();canvas.Focus();
     var obj=place(a,null,exact);
     var output=obj is IGH_Component c?c.Params.Output[0]:(IGH_Param)obj;
     doc.NewSolution(false);canvas.Refresh();Application.DoEvents();
     var pt=Point.Round(canvas.Viewport.ProjectPoint(output.Attributes.OutputGrip));
     Call(l,"Down",canvas,new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0));
     if(Get(l,"origin")!=output)throw new Exception("grip lookup "+pt);
     var drop=new Point(canvas.Width/2,canvas.Height/2);
     Call(l,"Up",canvas,new MouseEventArgs(MouseButtons.Left,1,drop.X,drop.Y,0));
     var ui=(Control)Get(l,"popup");
     log("Pair release "+ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null).ToString().Split('\n')[0]);
     Wait(()=>ui.Visible);
     var search=ui.Controls.OfType<TextBox>().Single();
     var list=ui.Controls.OfType<ListBox>().Single();
     search.Text=b;Application.DoEvents();
     var selected=list.Items[0];
     log("Popup first "+selected);
     if((string)Get(selected,"Name")!=b){Call(ui,"Dismiss");throw new Exception("wrong first row");}
     int count=doc.ObjectCount;
     Call(ui,"Pick",selected);Application.DoEvents();
     if(doc.ObjectCount!=count+1)throw new Exception("placement count");
     var dest=doc.Objects.Last();
     if(b=="Custom Preview" && dest.GetType().Name!="GH_CustomPreviewComponent")throw new Exception("not native");
     var input=dest is IGH_Component d?d.Params.Input[i]:(IGH_Param)dest;
     log(obj.Name+" "+output.Name+" "+output.Type+" -> "+dest.Name+" "+input.Name+" "+input.Type+" sources="+input.SourceCount+" "+dest.GetType());
     if(!input.Sources.Contains(output))throw new Exception("Wrong or missing source");
    });
   }
   var listener=l.GetType();
   Type resolved(IGH_Param p)=>(Type)listener.GetMethod("OutputType",flags).Invoke(null,new object[]{p});
   IGH_Param match(IGH_Param p,IGH_Param target)=>(IGH_Param)listener.GetMethod("Match",flags).Invoke(null,new object[]{target,p,false,false});
   Set(pref,"SmartConnections",false);
   test("generic data with Smart off",()=>{
    var generic=new Param_GenericObject();
    var path0=new GH_Path(0);
    var path1=new GH_Path(1);
    var meshTarget=new Param_Mesh();
    if(match(generic,meshTarget)!=null)throw new Exception("empty guessed");
    string[] kinds={"Mesh","Point","Curve","Surface","Brep","Vector","Plane","Number","Integer","Boolean","String","Colour","Interval","Box","Circle","Line","Arc","Rectangle","Guid","Transform"};
    foreach(var kind in kinds){
     var param=typeof(Param_Mesh).Assembly.GetType("Grasshopper.Kernel.Parameters.Param_"+kind);
     if(param==null){log("Unavailable parameter "+kind);continue;}
     var target=(IGH_Param)Activator.CreateInstance(param);
     var item=(IGH_Goo)Activator.CreateInstance(target.Type);
     generic.ClearData();
     generic.AddVolatileData(path0,0,item);
     generic.AddVolatileData(path1,0,item);
     if(match(generic,target)!=target)throw new Exception("Failed type "+kind+" "+resolved(generic));
     var firstBridge=new Param_GenericObject();
     var secondBridge=new Param_GenericObject();
     firstBridge.AddSource(target);
     secondBridge.AddSource(firstBridge);
     if(resolved(secondBridge)!=target.Type)throw new Exception("Unsolved source chain "+kind);
     secondBridge.RemoveAllSources();firstBridge.RemoveAllSources();
     log("Typed target "+kind);
    }
    generic.ClearData();
    generic.AddVolatileData(path0,0,new GH_ObjectWrapper(2.5));
    if(resolved(generic)!=typeof(GH_Number))throw new Exception("wrapped double");
    generic.ClearData();
    generic.AddVolatileData(path0,0,new GH_Mesh());
    generic.AddVolatileData(path1,0,new GH_Point());
    if(match(generic,meshTarget)!=null)throw new Exception("mixed guessed");
    log("Empty, wrapped and mixed data verified");
    var composite=new Param_GenericObject();
    composite.AddSource(new Param_Mesh());composite.AddSource(new Param_Point());
    if(match(composite,meshTarget)!=null)throw new Exception("mixed unsolved sources guessed");
    composite.RemoveAllSources();
    composite.AddSource(new Param_Mesh());
    var shared=new GH_Mesh();
    for(int k=0;k<32769;k++)composite.AddVolatileData(path0,k,shared);
    if(resolved(composite)!=typeof(GH_Mesh))throw new Exception("large tree lost typed source");
    log("Large tree and mixed upstream sources passed");
   });
   Set(pref,"SmartConnections",true);
   test("Smart option shown and cancel preserves preference",()=>{
    ws.GetType("WireSensei.Options").GetMethod("Settings",flags).Invoke(null,null);
    Application.DoEvents();
    var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="WireSensei   /   Options");
    var list=dialog.Controls.OfType<ListBox>().Single();
    var oldSize=list.Size;
    dialog.Size+=new Size(90,80);
    if(list.Width<=oldSize.Width || list.Height<=oldSize.Height)throw new Exception("Resize");
    log("PASS options resize");
    var option=dialog.Controls.OfType<CheckBox>().Single(x=>x.Text=="Smart connections");
    bool found=option.Visible && option.Checked && !dialog.Modal;
    var duplicate=dialog.Controls.OfType<Button>().Single(x=>x.Text=="Duplicate");
    var picker=dialog.Controls.OfType<ComboBox>().Single(x=>x.DrawMode==DrawMode.OwnerDrawFixed);
    if(picker.Items.Cast<string>().Any(x=>x=="Grasshopper" || x=="Grasshopper copy"))throw new Exception("Retired palette found");
    int paletteCount=picker.Items.Count;
    var selectedPalette=picker.SelectedIndex;
    dialog.Controls.OfType<Button>().Single(x=>x.Text=="Grasshopper").PerformClick();
    if(picker.SelectedIndex!=selectedPalette)throw new Exception("Layout changed colors");
    log("PASS Grasshopper layout retains selected palette");
    log("PASS palette list "+string.Join(", ",picker.Items.Cast<string>()));
    duplicate.PerformClick();
    Application.DoEvents();
    var palette=dialog.OwnedForms.Single(x=>x.Text=="Edit palette");
    var cube=palette.Controls.Cast<Control>().Single(x=>x.GetType().Name=="Cube");
    if((bool)Get(cube,"Rgb"))throw new Exception("HSV expected");
    using(var bitmap=new Bitmap(palette.Width,palette.Height))palette.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
    palette.Controls.OfType<Button>().Single(x=>x.Text=="RGB").PerformClick();
    if(!(bool)Get(cube,"Rgb"))throw new Exception("RGB expected");
    palette.Controls.OfType<Button>().Single(x=>x.Text=="Apply").PerformClick();
    if(picker.Items.Count!=paletteCount+1 || picker.SelectedIndex!=paletteCount)throw new Exception("New palette selection");
    option.Checked=false;
    dialog.Close();
    if(!found || !(bool)Get(pref,"SmartConnections"))throw new Exception("Options dialog");
   });
   IGH_DocumentObject drag(IGH_Param socket,string queryText,PointF endPoint,bool reverse=false){
    doc.NewSolution(false);canvas.Refresh();Application.DoEvents();canvas.Focus();
    var gripPoint=reverse?socket.Attributes.InputGrip:socket.Attributes.OutputGrip;
    var startPoint=Point.Round(canvas.Viewport.ProjectPoint(gripPoint));
    var end=Point.Round(canvas.Viewport.ProjectPoint(endPoint));
    var priorCenter=canvas.Viewport.UnprojectPoint(new Point(canvas.Width/2,canvas.Height/2));
    bool pan=!canvas.ClientRectangle.Contains(startPoint) || !canvas.ClientRectangle.Contains(end);
    if(pan){
     log("Center test drag "+startPoint+" -> "+end+" on "+canvas.ClientSize);
     canvas.Viewport.Focus(new PointF((gripPoint.X+endPoint.X)/2,(gripPoint.Y+endPoint.Y)/2));
     canvas.Refresh();Application.DoEvents();
     startPoint=Point.Round(canvas.Viewport.ProjectPoint(gripPoint));
     end=Point.Round(canvas.Viewport.ProjectPoint(endPoint));
     if(!canvas.ClientRectangle.Contains(startPoint) || !canvas.ClientRectangle.Contains(end))
      throw new Exception("Test drag exceeds visible canvas");
    }
    try{
    var ui=(Control)Get(l,"popup");
    var box1=ui.Controls.OfType<TextBox>().Single();
    var list1=ui.Controls.OfType<ListBox>().Single();
    Action<int,int,Point> send=(m,b,pt)=>SendMessage(canvas.Handle,m,(IntPtr)b,(IntPtr)((pt.Y<<16)|(pt.X&65535)));
    send(0x201,1,startPoint);send(0x200,1,end);send(0x202,0,end);
    Application.DoEvents();
    Wait(()=>ui.Visible);
    box1.Text=queryText;Application.DoEvents();
    log("Drag "+socket.Name+" ("+socket.Type.Name+") "+queryText+" first="+list1.Items[0]);
    int count=doc.ObjectCount;
    Call(ui,"QueuePick");Wait(()=>!ui.Visible);Application.DoEvents();
    log("Connection "+ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null).ToString().Split('\n').Last());
    if(doc.ObjectCount!=count+1)throw new Exception("object count");
    var result=doc.Objects.Last();
    if(result is IGH_Component c)foreach(var x in c.Params.Input)
      log("Port "+x.Name+" "+x.Type+" connected="+x.Sources.Contains(socket)+" values="+x.VolatileDataCount);
    return result;
    }finally{if(pan)canvas.Viewport.Focus(priorCenter);}
   }
   test("Smart safeguards",()=>{
    var data=new Param_GenericObject();
    var geo=new Param_Geometry();
    var mesh=new Param_Mesh();
    var num=new Param_Number();
    if(match(mesh,num)!=null)throw new Exception("incompatible concrete types");
    if(match(data,num)!=num || match(geo,num)!=num)throw new Exception("missing container fallback");
    if(listener.GetMethod("Match",flags).Invoke(null,new object[]{num,data,false,true})!=null)
      throw new Exception("fallback entered group path");
    data.AddVolatileData(new GH_Path(0),0,new GH_Mesh());
    data.AddVolatileData(new GH_Path(1),0,new GH_Point());
    if(match(data,mesh)!=mesh || resolved(data)==typeof(GH_Mesh))throw new Exception("mixed fallback");
    num.AddSource(new Param_Integer());
    if(match(data,num)!=null || listener.GetMethod("Match",flags).Invoke(null,new object[]{data,num,true,false})!=null)
       throw new Exception("occupied input");
    num.RemoveAllSources();
   });
   test("Smart popup",()=>{
    var geo=new Param_Geometry();
    var data=new Param_GenericObject();
    void addEmpty(IGH_Param p,float y){
      p.CreateAttributes();p.Attributes.Pivot=new PointF(300,y);doc.AddObject(p,false);
    }
    addEmpty(geo,100);addEmpty(data,275);
    void check(IGH_Param p,string queryText,int index,int x,int y){
      var c=(IGH_Component)drag(p,queryText,new PointF(x,y));
      if(!c.Params.Input[index].Sources.Contains(p)||c.Params.Input.Count(i=>i.Sources.Contains(p))!=1)
        throw new Exception("wrong input "+queryText);
    }
    check(geo,"Mesh Difference",0,680,100);
    check(geo,"Mesh | Curve",0,970,100);
    check(data,"Construct Domain",0,680,275);
    check(data,"List Item",0,970,275);
    var curveData=new Param_Geometry();
    curveData.PersistentData.Append(new GH_Curve(new Rhino.Geometry.LineCurve(
        Rhino.Geometry.Point3d.Origin,new Rhino.Geometry.Point3d(1,1,1))));
    addEmpty(curveData,770);
    check(curveData,"Mesh | Curve",1,680,770);
    var textData=new Param_GenericObject();
    textData.PersistentData.Append(new GH_Integer(3));
    addEmpty(textData,925);
    check(textData,"List Item",1,680,925);
    var reverseData=new Param_GenericObject();
    var reverseGeo=new Param_Geometry();
    addEmpty(reverseData,440);addEmpty(reverseGeo,600);
    var back=drag(reverseData,"Number Slider",new PointF(110,440),true);
    if(reverseData.SourceCount!=1 || !reverseData.Sources.Contains((IGH_Param)back))throw new Exception("reverse data");
    var generator=(IGH_Component)drag(reverseGeo,"Divide Curve",new PointF(110,600),true);
    if(reverseGeo.SourceCount!=1 || !reverseGeo.Sources.Contains(generator.Params.Output[0]))throw new Exception("reverse geometry");
   });
   canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
   test("native operator shortcuts",()=>{
    var tokens=new[]{"*","/",">","<","+","-"};
    var names=new[]{"Multiplication","Division","Larger Than","Smaller Than","Addition","Subtraction"};
    for(int k=0;k<tokens.Length;k++)if((string)Get(Query(tokens[k]).First(),"Name")!=names[k])throw new Exception(tokens[k]);
   });
   test("Series numeric panels",()=>{
    var series=(IGH_Component)Instances.ComponentServer.EmitObject(new Guid("e64c5fb1-845c-4ab1-8911-5f338516ba67"));
    series.CreateAttributes();series.Attributes.Pivot=new PointF(420,250);
    doc.AddObject(series,false);
    for(int i=0;i<3;i++){
     var input=series.Params.Input[i];
     var panel=(GH_Panel)drag(input,"//99",new PointF(120,120+130*i),true);
     if(panel.UserText!="99" || input.SourceCount!=1 || !input.Sources.Contains(panel))
      throw new Exception("Panel missing from Series "+input.Name);
    }
    if(series.Params.Output[0].VolatileDataCount!=99)throw new Exception("Expected 99 Series values");
   });
   test("compact panel",()=>{
    var panel=(GH_Panel)place("//6");panel.Attributes.PerformLayout();
    var nativePanel=new GH_Panel();nativePanel.CreateAttributes();nativePanel.SetInitCode("6");nativePanel.Attributes.PerformLayout();
    log("Panel dimensions "+panel.Attributes.Bounds.Size+" native "+nativePanel.Attributes.Bounds.Size);
    if(panel.UserText!="6" || panel.Attributes.Bounds.Size!=nativePanel.Attributes.Bounds.Size)throw new Exception("size mismatch");
   });
   test("Data Recorder learning and completed wire suppression",()=>{
    canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
    var slider=(IGH_Param)place("6");
    var recorder=(IGH_Param)drag(slider,"Data Recorder",new PointF(520,160));
    if(!recorder.Sources.Contains(slider)||recorder.VolatileDataCount==0)throw new Exception("recorder input");
    var data=(IGH_Param)place("Data",null,"Data");
    canvas.Refresh();Application.DoEvents();
    var grip=Point.Round(canvas.Viewport.ProjectPoint(recorder.Attributes.OutputGrip));
    Call(l,"Down",canvas,new MouseEventArgs(MouseButtons.Left,1,grip.X,grip.Y,0));
    if(Get(l,"origin")!=recorder)throw new Exception("recorder grip");
    try{
     Set(pref,"ContinuousLearning",true);
     data.AddSource(recorder);
     Call(l,"Up",canvas,new MouseEventArgs(MouseButtons.Left,1,800,400,0));
     Call(l,"Watch",doc,slider,recorder);
     var batch=Call(l,"CollectWires");
     var scores=(System.Collections.IList)Call(batch,"Scores");
     if(scores.Count!=4)throw new Exception("expected four directions, got "+scores.Count);
     log("Standalone wire scores "+scores.Count);
    }finally{Set(pref,"ContinuousLearning",false);Call(l,"ForgetPending");}
    Application.DoEvents();
    if(((Control)Get(l,"popup")).Visible)throw new Exception("popup after completion");
   });
   canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
   test("Geometry and Mirror with solved mesh",()=>{
    var mesh=new Rhino.Geometry.Mesh();
    mesh.Vertices.Add(1,0,0);mesh.Vertices.Add(2,0,0);mesh.Vertices.Add(1,1,0);
    mesh.Faces.AddFace(0,1,2);mesh.Normals.ComputeNormals();
    var g=new Param_Geometry();
    g.CreateAttributes();g.Attributes.Pivot=new PointF(80,100);
    var meshSource=new Param_Mesh();
    meshSource.CreateAttributes();meshSource.Attributes.Pivot=new PointF(80,270);
    meshSource.PersistentData.Append(new GH_Mesh(mesh));
    doc.AddObject(meshSource,false);
    g.AddSource(meshSource);
    doc.AddObject(g,false);doc.NewSolution(false);
    var mirror=(IGH_Component)place("Mirror",g,"Mirror");
    log("Mirror type "+mirror.GetType()+" source count "+mirror.Params.Input[0].SourceCount);
    log("MCX matches "+string.Join(", ",Query("MCX").Take(6).Select(x=>Get(x,"Name")+" ["+Get(x,"Nick")+"]")));
    log("Mesh choices "+string.Join(", ",Query("Mesh").Where(x=>((string)Get(x,"Name")).Contains("Mesh") && ((string)Get(x,"Category"))=="Intersect").Select(x=>Get(x,"Name")+" ["+Get(x,"Nick")+"]")));
    int step=0;
    foreach(var p in new IGH_Param[]{g,mirror.Params.Output[0]}){
     log("Solved output "+p.Name+" "+p.Type+" data "+p.VolatileDataCount+" resolved "+resolved(p));
     if(resolved(p)!=typeof(GH_Mesh))throw new Exception("mesh inference");
     var context=listener.GetMethod("SocketContext",flags).Invoke(null,new object[]{p,false});
     if((string)Get(context,"Alias")!="me")throw new Exception("mesh context");
     var mcx=(IGH_Component)drag(p,"MCX",new PointF(500,120+200*step));
     if(!mcx.Params.Input[0].Sources.Contains(p)||mcx.Params.Input[0].VolatileDataCount!=1)
       throw new Exception("MCX mesh data not delivered");
     var dest=(IGH_Component)drag(p,"Mesh | Plane",new PointF(800,120+200*step++));
     var port=dest.Params.Input[0];
     if(!port.Sources.Contains(p)||port.VolatileDataCount!=1)throw new Exception("mesh data not delivered");
     log("Mesh input received "+port.VolatileData.AllData(true).First().GetType());
    }
    int next=0;
    foreach(var q in new[]{"Mesh Difference","Mesh Intersection","Mesh Union","Mesh | Mesh"}){
     if(!Query(q).Any(x=>(string)Get(x,"Name")==q)){log("Missing "+q);continue;}
     var sourcePort=next%2==0?g:mirror.Params.Output[0];
     var destination=(IGH_Component)drag(sourcePort,q,new PointF(650+330*(next%2),550+180*(next/2)));
     next++;
     if(!destination.Params.Input[0].Sources.Contains(sourcePort) ||
        destination.Params.Input.Count(x=>x.Sources.Contains(sourcePort))!=1)
         throw new Exception("Expected exactly one first wire "+q);
     log("PASS typed tie or unique input "+q);
    }
    mirror.Params.Output[0].ClearData();mirror.Params.Input[0].ClearData();g.ClearData();
    if(resolved(g)!=typeof(GH_Mesh)||resolved(mirror.Params.Output[0])!=typeof(GH_Mesh))
        throw new Exception("cleared mesh chain");
    log("Cleared Geometry and Mirror chain passed");
   });
   canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
   pair("Rectangle","Boundary Surfaces",0);
   pair("Rectangle","Boundary Surfaces",0,"Rectangle");
   pair("Boundary Surfaces","Simple Mesh",0);
   pair("Mesh","Mesh | Plane",0,"Mesh");
   pair("XY Plane","Mesh | Plane",1);
   pair("Swatch","Custom Preview",1);
   pair("Colour Swatch","Custom Preview Lineweights",1);
   pair("Loft","Surface",0,"Loft");
   pair("Curve","Curve | Curve",0,"Curve");
   pair("Point","Distance",0,"Point");
   pair("Number","Construct Domain",0,"Number");
   pair("Vector","Dot Product",0,"Vector");
   pair("List Length","Division",0);
   pair("Larger Than","Stream Filter",0);
   pair("Number Slider","Merge",0);
   pair("Point","Merge",0,"Point");
   pair("Number Slider","Data Recorder",0);
   foreach(var term in new[]{"Simple Mesh","Custom Preview Lineweights","Solid Difference","Mesh | Plane","Boundary Surfaces"})
    test(term+" exact",()=>{if((string)Get(Query(term)[0],"Name")!=term)throw new Exception("order");});
   test("precision",()=>{var s=(GH_NumberSlider)place("0.5<5<5.000");if(s.Slider.Minimum!=.5m||s.Slider.Maximum!=5||s.CurrentValue!=5||s.Slider.DecimalPlaces!=3)throw new Exception("range");});
   foreach(var p in new[]{"\"","//","//hello","\"test"})test(p,()=>{var panel=(GH_Panel)place(p);if(panel.UserText!=p.Substring(p.StartsWith("/")?2:1))throw new Exception(panel.UserText);});
   test("expression",()=>{
    var s=(GH_NumberSlider)place("2");
    var expr=(IGH_Component)place("f(x)=x*x^2",s);
    var val=expr.Params.Output[0].VolatileData.AllData(true).FirstOrDefault();
    log("expression result "+val+" slider "+s.CurrentValue);
    if(val==null||val.ToString()!="8")throw new Exception("formula evaluation");});
   canvas.Document=null;doc.Dispose();doc=new GH_Document();canvas.Document=doc;
#endif
   Application.DoEvents();canvas.Focus();
   var pop=(Control)Get(l,"popup");
   var rows=pop.Controls.OfType<ListBox>().Single();
   var box=pop.Controls.OfType<TextBox>().Single();
   if(pop.Controls.OfType<Button>().Any(b=>b.Text=="Pin"||b.Text=="Unpin"))throw new Exception("Pin");
   log("Cache ready. "+canvas.ClientSize);
   Func<string,IGH_Component> add=id=>{
    var c=(IGH_Component)Instances.ComponentServer.EmitObject(new Guid(id));
    c.CreateAttributes();c.Attributes.Pivot=new PointF(80,100+doc.ObjectCount*80);
    doc.AddObject(c,false);return c;
   };
   var circle=add("807b86e3-be8d-4970-92b5-f8cdcb45b06b");
   var divide=add("2162e72e-72fc-4bf8-9459-d4d82fa8aa14");
   doc.NewSolution(false);canvas.Refresh();
   TestReleaseFallback(l,canvas,divide.Params.Output[0],pop);
   log("PASS missing MouseUp recovery and stale gesture cancellation");
   Action<IGH_Param,bool,string> open=(p,back,q)=>{
    var pt=Point.Round(canvas.Viewport.ProjectPoint(back?p.Attributes.InputGrip:p.Attributes.OutputGrip));
    Call(l,"Down",canvas,new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0));
    if(Get(l,"origin")!=p || (bool)Get(l,"backwards")!=back)throw new Exception("Grip lookup "+pt);
    var drop=new Point(canvas.Width*2/3,canvas.Height*(doc.ObjectCount==2?1:3)/4);
    for(int k=0;k<12;k++){
     var loc=(PointF)Call(l,"World",drop);
     if(doc.FindObject(loc,0)==null && doc.FindAttributeByGrip(loc,false,20)==null)break;
     log("Occupied drop skipped");
     drop.X-=100;
    }
    Call(l,"Up",canvas,new MouseEventArgs(MouseButtons.Left,1,drop.X,drop.Y,0));
    log("Open "+p.Name+" "+drop+" "+ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null).ToString().Split('\n')[0]);
    Wait(()=>pop.Visible && rows.Items.Count>0);
    log(((string)ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null)).Split('\n')[0]);
    var inspector=(Func<string>)ws.GetType("WireSensei.LearningMenu").GetField("Inspector",flags).GetValue(null);
    if(inspector==null || !inspector().Contains("1. "))throw new Exception("Inspector failed");
    log(inspector().Split('\n')[0]+" -> "+rows.Items[0]);
    if(q==null){Call(pop,"Dismiss");return;}
    box.Text=q;Application.DoEvents();
    if(rows.Items.Count==0 || (string)Get(rows.Items[0],"Name")!=q)throw new Exception("Search failed "+q);
    int before=doc.ObjectCount;
    Call(pop,"Pick",rows.Items[0]);Application.DoEvents();
    if(doc.ObjectCount!=before+1)throw new Exception("Placement count");
   };
   Action<IGH_Param,bool> undo=(p,back)=>{
    int n=doc.ObjectCount;
    doc.UndoServer.PerformUndo();
    if(doc.ObjectCount!=n-1 || (back?p.SourceCount:p.Recipients.Count)!=0)throw new Exception("Undo failed "+back);
    doc.UndoServer.PerformRedo();
    if(doc.ObjectCount!=n || (back?p.SourceCount:p.Recipients.Count)!=1)throw new Exception("Redo failed "+back);
    log("Undo/redo passed reverse="+back);
   };
   open(circle.Params.Output[0],false,"Boundary Surfaces");
   if(circle.Params.Output[0].Recipients.Count!=1)throw new Exception("Circle wire");
   undo(circle.Params.Output[0],false);
   for(int i=0;i<3;i++)open(divide.Params.Output[i],false,null);
   open(divide.Params.Input[0],true,"Circle");
   if(divide.Params.Input[0].SourceCount!=1)throw new Exception("Reverse wire");
   undo(divide.Params.Input[0],true);
   for(int i=0;i<24;i++){
    Set(pref,"StatisticalRanking",i%2==0);
    open(divide.Params.Output[i%3],false,null);
    var info=(Func<string>)ws.GetType("WireSensei.LearningMenu").GetField("Inspector",flags).GetValue(null);
    if(info().Contains("Statistical ranking off")!=(i%2!=0))throw new Exception("Ranking toggle");
   }
   Set(l,"origin",circle.Params.Output[0]);Set(l,"document",doc);Set(l,"dragging",true);
   Set(l,"backwards",false);Set(l,"start",new Point(0,0));
   Call(l,"Up",canvas,new MouseEventArgs(MouseButtons.Left,1,canvas.Width/2,canvas.Height/2,0));
   var second=new GH_Document();
   canvas.Document=second;Application.DoEvents();
   if(pop.Visible || second.ObjectCount!=0 || Get(l,"document")!=null)throw new Exception("Stale search");
   canvas.Document=doc;second.Dispose();
   log("Document switch passed");
   canvas.Refresh();Application.DoEvents();
   Action<int,int,Point> mouse=(m,b,pt)=>SendMessage(canvas.Handle,m,(IntPtr)b,(IntPtr)((pt.Y<<16)|(pt.X&65535)));
   for(int i=0;i<12;i++){
    bool back=i%2==1;
    var socket=back?circle.Params.Input[0]:divide.Params.Output[i%3];
    var start=Point.Round(canvas.Viewport.ProjectPoint(back?socket.Attributes.InputGrip:socket.Attributes.OutputGrip));
    if(!canvas.ClientRectangle.Contains(start)) throw new Exception("Test grip outside visible viewport "+start);
    var end=new Point(canvas.Width/2,canvas.Height/2+i*4);
    canvas.Focus();
    log("Mouse start "+start+" to "+end+" modifiers="+Control.ModifierKeys+" focused="+canvas.Focused);
    mouse(0x201,1,start);
    if(i%4<2)mouse(0x200,1,end);
    mouse(0x202,0,end);
    Application.DoEvents();
    log("After release "+ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null)+" visible="+pop.Visible);
    Wait(()=>pop.Visible && rows.Items.Count>0);
    if(!box.Focused)throw new Exception("Focus lost after native message");
    log("Mouse path "+i+" reverse="+back+" "+ws.GetType("WireSensei.Options").GetField("LastTiming",flags).GetValue(null).ToString().Split('\n')[0]);
    Call(pop,"Dismiss");Application.DoEvents();
   }
   log("PASS");
  }catch(Exception e){log(e.ToString());
  }finally{canvas.Document=null;doc.Dispose();}
 }
}
