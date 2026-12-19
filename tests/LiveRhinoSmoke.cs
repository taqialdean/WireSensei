// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and additional permission for Rhino 9 and Grasshopper 1.
using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.Kernel;
public static class LiveWS {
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
 static void Test(string path){
  Action<string> log=s=>File.AppendAllText(path,s+"\n");
  var canvas=Instances.ActiveCanvas;
  if(canvas==null || canvas.Document!=null)throw new Exception("Requires clean test session");
  var ws=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="WireSensei");
  log(ws.FullName);
  var pref=ws.GetType("WireSensei.Preferences").GetField("Current",flags).GetValue(null);
  Set(pref,"ContinuousLearning",false);
  Set(pref,"Enabled",true);
  var doc=new GH_Document();
  canvas.Document=doc;
  try{
   var l=ws.GetType("WireSensei.Startup").GetMethod("Active",flags).Invoke(null,null);
   Call(l,"Schedule");
   Wait(()=>Get(l,"cache")!=null);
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
    mouse(0x201,1,start);
    if(i%4<2)mouse(0x200,1,end);
    mouse(0x202,0,end);
    Application.DoEvents();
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
