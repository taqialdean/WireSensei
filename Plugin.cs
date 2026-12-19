// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and additional permission for Rhino 9 and Grasshopper 1.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.GUI.Canvas;
using Grasshopper.GUI.Canvas.Interaction;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

[assembly: System.Reflection.AssemblyVersion("0.1.0.0")]
[assembly: System.Reflection.AssemblyCopyright("Copyright © Taqieddin")]
namespace WireSensei
{
    public sealed class Info : GH_AssemblyInfo
    {
        public override string Name => "WireSensei";
        public override string AuthorName => "Taqieddin";
        public override string AuthorContact => "https://github.com/taqialdean";
        public override Guid Id => new Guid("3455a502-eab7-479c-895d-29185ff28884");
        public override string Description => "Contextual wire search and local, optional learning for Grasshopper 1";
    }

    public sealed class Startup : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            Instances.CanvasCreated += Attach;
            if (Instances.ActiveCanvas != null) Attach(Instances.ActiveCanvas);
            return GH_LoadingInstruction.Proceed;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GH_Canvas, Listener>
            attached = new System.Runtime.CompilerServices.ConditionalWeakTable<GH_Canvas, Listener>();
        static void Attach(GH_Canvas c) => attached.GetValue(c, canvas => new Listener(canvas));
        internal static Listener Active(){
            var c=Instances.ActiveCanvas;
            return c!=null && attached.TryGetValue(c,out var listener)?listener:null;
        }
        internal static void OpenSearch(){
            var c=Instances.ActiveCanvas;
            if(c!=null && attached.TryGetValue(c,out var listener))listener.StartSearch();
        }
        internal static void Toggle(){
            var c=Instances.ActiveCanvas;
            if(c!=null && attached.TryGetValue(c,out var listener)) listener.ResetMode();
        }
    }

    internal sealed class Listener : IMessageFilter
    {
        readonly GH_Canvas canvas;
        IGH_Param origin;
        bool backwards, dragging, allowRecovery;
        GH_Document document;
        Point start;
        Palette popup;
        ResultCache cache;
        Action whenReady;
        readonly Timer refresh=new Timer();
        readonly Timer confirm=new Timer{Interval=2000};
        readonly List<Tuple<GH_Document,IGH_Param,IGH_Param>> pending=new List<Tuple<GH_Document,IGH_Param,IGH_Param>>();
        internal string ComponentName(Guid id){
            if(cache!=null && cache.Suggestions.Installed.TryGetValue(id,out var entry))return entry.Name;
            return id.ToString();
        }
        internal void ForgetPending(){confirm.Stop();pending.Clear();}
        void Watch(GH_Document doc,IGH_Param output,IGH_Param input){
            if(!Preferences.Current.ContinuousLearning || input==null || output==null)return;
            pending.Add(Tuple.Create(doc,output,input));
            confirm.Stop();confirm.Start();
        }
        void ConfirmWires(object sender,EventArgs args){
            confirm.Stop();
            if(!Preferences.Current.ContinuousLearning){ForgetPending();return;}
            var batch=new LearningProfile();
            foreach(var w in pending){
                try{
                    var doc=w.Item1;var output=w.Item2;var input=w.Item3;
                    if(!Preferences.Current.Enabled || !Preferences.Current.ContinuousLearning ||
                       output.OnPingDocument()!=doc || input.OnPingDocument()!=doc || !input.Sources.Contains(output) ||
                       !(output.Attributes?.Parent?.DocObject is IGH_Component a) ||
                       !(input.Attributes?.Parent?.DocObject is IGH_Component b))continue;
                    int from=a.Params.Output.IndexOf(output),to=b.Params.Input.IndexOf(input);
                    if(from<0 || to<0 || doc.DocumentID==Guid.Empty)continue;
                    batch.Uses.Add(new WireUse{Document=doc.DocumentID,Output=output.InstanceGuid,Input=input.InstanceGuid,
                        Forward=LearningProfile.Vote(a.ComponentGuid,from,false,b.ComponentGuid),
                        Backward=LearningProfile.Vote(b.ComponentGuid,to,true,a.ComponentGuid)});
                }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            }
            pending.Clear();
            if(batch.Uses.Count>0)LearningMenu.Commit(batch);
        }
        RankingJob collecting,working;
        IList<IGH_ObjectProxy> proxies;
        int cursor;
        bool rebuildCatalog=true,dirty=true;
        bool menuInstalled;
        int gesture;
        public Listener(GH_Canvas canvas)
        {
            this.canvas=canvas;
            refresh.Tick+=Warm;
            confirm.Tick+=ConfirmWires;
            Application.AddMessageFilter(this);
            canvas.MouseDown += Down;
            canvas.MouseMove += Move;
            canvas.MouseUp += Up;
            canvas.KeyDown += (s,e) => { if(e.KeyCode==Keys.Escape || e.KeyCode==Keys.Space) {origin=null; allowRecovery=false; gesture++;} };
            canvas.DocumentChanged += (s,e)=>{ gesture++; origin=null; document=null; allowRecovery=false; dragging=false;
                whenReady=null; LearningMenu.Inspector=null; popup?.Dismiss(); };
            canvas.VisibleChanged += (s,e)=>{ if(!canvas.Visible){gesture++;popup?.Dismiss();} };
            Instances.ComponentServer.GHAFileLoaded+=LibraryLoaded;
            Schedule();
            canvas.Disposed += (s,e) => {
                Application.RemoveMessageFilter(this);
                Instances.ComponentServer.GHAFileLoaded-=LibraryLoaded;
                refresh.Dispose();
                ForgetPending();confirm.Dispose();
                if(working!=null)working.Cancelled=true;
                popup?.Dispose();
            };
        }
        // Observe the canvas release before GH tears down its wire interaction.
        // Do not consume the message. A normal MouseUp clears the pending fallback.
        public bool PreFilterMessage(ref Message m)
        {
            if(m.Msg!=0x202 && m.Msg!=0x100)return false;
            if(!Preferences.Current.Enabled)return false;
            if(m.Msg==0x100){
                if(!canvas.Focused || m.HWnd!=canvas.Handle || canvas.ActiveInteraction?.IsActive==true ||
                    ((Keys)m.WParam.ToInt32()|Control.ModifierKeys)!=Options.Hotkey ||
                    Options.Conflict(Options.Hotkey))return false;
                if((m.LParam.ToInt64()&0x40000000)==0)StartSearch();
                return true;
            }
            if(m.Msg!=0x202 || !allowRecovery || !canvas.IsHandleCreated ||
                m.HWnd!=canvas.Handle || !(canvas.ActiveInteraction is GH_WireInteraction wire))return false;
            try{
                if(origin==null)Recover(wire);
                if(origin==null)return false;
                dragging=true;
                int id=gesture;
                int packed=unchecked((int)m.LParam.ToInt64());
                var location=new Point(unchecked((short)packed),unchecked((short)(packed>>16)));
                canvas.BeginInvoke((Action)(()=>{
                    if(!canvas.IsDisposed && id==gesture && allowRecovery && origin!=null)
                        Up(canvas,new MouseEventArgs(MouseButtons.Left,1,location.X,location.Y,0));
                }));
            }catch(Exception ex){Report(ex);}
            return false;
        }
        internal void ResetMode(){
            if(!Preferences.Current.Enabled)ForgetPending();
            gesture++;origin=null;allowRecovery=false;whenReady=null;popup?.Dismiss();
            if(Preferences.Current.Enabled)Schedule();
            else {refresh.Stop();if(working!=null)working.Cancelled=true;ClearBatch();rebuildCatalog=true;}
        }
        internal void StartSearch(){
            var doc=canvas.Document;
            if(doc==null || !Preferences.Current.Enabled || canvas.IsDisposed || canvas.ActiveInteraction?.IsActive==true)return;
            int current=++gesture;
            var drop=canvas.PointToClient(Cursor.Position);
            if(!canvas.ClientRectangle.Contains(drop))drop=new Point(canvas.Width/2,canvas.Height/2);
            Action open=null;
            open=()=>{
                if(canvas.IsDisposed || !canvas.Visible || doc!=canvas.Document || current!=gesture || !Preferences.Current.Enabled)return;
                if(cache==null){whenReady=open;if(!refresh.Enabled)Schedule();return;}
                try{
                    var pt=World(drop);
                    Action<Entry> pick=e=>Place(doc,null,false,e,pt);
                    if(popup==null || popup.IsDisposed)popup=new Palette(cache.Start,null,false,pick);
                    else {popup.Dismiss();popup.Prepare(cache.Start,null,false,pick);}
                    popup.Open(canvas,drop);
                }catch(Exception ex){Report(ex);}
            };
            canvas.BeginInvoke(open);
        }
        void LibraryLoaded(object sender,GH_GHALoadingEventArgs args)
        {
            if(canvas.IsDisposed) return;
            if(canvas.InvokeRequired){
                if(canvas.IsHandleCreated) canvas.BeginInvoke((Action)(()=>LibraryLoaded(sender,args)));
                return;
            }
            rebuildCatalog=true;
            Schedule();
        }
        internal void Schedule()
        {
            if(canvas.IsDisposed)return;
            dirty=true;
            if(working!=null && (working.Catalog==null || rebuildCatalog))working.Cancelled=true;
            if(collecting!=null && (collecting.Catalog==null || rebuildCatalog))ClearBatch();
            if(!refresh.Enabled || (working==null && collecting==null && cache!=null)){
                refresh.Stop();
                refresh.Interval=cache==null?15:180;
                refresh.Start();
            }
        }
        void ClearBatch(){
            collecting=null; proxies=null; cursor=0;
        }
        void Warm(object sender,EventArgs args)
        {
            if(canvas.IsDisposed)return;
            try {
                if(working!=null){
                    if(!working.Done)return;
                    var finished=working; working=null;
                    if(!finished.Cancelled){
                        if(finished.Error!=null)throw finished.Error;
                        cache=finished.Result;
                        var queued=whenReady;whenReady=null;
                        if(queued!=null)canvas.BeginInvoke(queued);
                    }
                    if(!dirty && !rebuildCatalog){refresh.Stop();return;}
                    refresh.Interval=cache==null?15:180;
                    return;
                }
                if(canvas.ActiveInteraction?.IsActive==true || (canvas.Document?.SolutionDepth??0)>0 ||
                    (popup!=null && popup.Visible)){refresh.Interval=80;return;}
                refresh.Interval=16;
                if(!menuInstalled)menuInstalled=Options.Install();
                if(!Preferences.Current.Enabled){refresh.Stop();return;}
                if(popup==null){
                    popup=new Palette(new List<Entry>(),"",false,null);
                    canvas.Controls.Add(popup);
                    var handle=popup.Handle;
                    foreach(Control control in popup.Controls)handle=control.Handle;
                    return;
                }
                var clock=System.Diagnostics.Stopwatch.StartNew();
                if(collecting==null){
                    collecting=new RankingJob{Learned=LearningMenu.Scores};
                    dirty=false;
                    if(rebuildCatalog || cache==null){
                        proxies=Instances.ComponentServer.ObjectProxies;
                        collecting.Catalog=new List<Entry>(proxies.Count);
                        rebuildCatalog=false;
                    }else collecting.Previous=cache;
                }
                int count=proxies?.Count??0;
                while(cursor<count){
                    int i=cursor++;
                    try{
                        if(proxies!=null){
                            var proxy=proxies[i];
                            if(!proxy.Obsolete && proxy.Exposure!=GH_Exposure.hidden){
                                var desc=proxy.Desc;
                                if(desc!=null)collecting.Catalog.Add(new Entry{Id=proxy.Guid,
                                    Name=desc.Name??"", Nick=desc.NickName??"",Category=desc.Category??""});
                            }
                        }
                    }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
                    if(clock.ElapsedTicks>=System.Diagnostics.Stopwatch.Frequency/500)return;
                }
                working=collecting;
                ClearBatch();
                RankingWorker.Submit(working.Run);
            } catch(Exception ex) {
                refresh.Stop(); ClearBatch(); working=null; rebuildCatalog=true;
                Report(ex);
            }
        }
        PointF World(Point p) => canvas.Viewport.UnprojectPoint(p);
        int Radius => Math.Max(3,(int)Math.Ceiling(9/canvas.Viewport.Zoom));
        static double Distance(PointF a,PointF b) => Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2);

        void Down(object sender, MouseEventArgs e)
        {
            gesture++;
            if(popup!=null && !popup.IsDisposed && popup.Visible) popup.Dismiss();
            if(!menuInstalled) {
                try {menuInstalled=Options.Install();} catch(Exception ex){Report(ex);}
            }
            origin=null;
            dragging=false;
            allowRecovery=false;
            document=canvas.Document;
            if(!Preferences.Current.Enabled || document==null || e.Button!=MouseButtons.Left ||
               (Control.ModifierKeys!=Keys.None && Control.ModifierKeys!=Keys.Shift)) return;
            allowRecovery=true;
            start=e.Location;
            var pt=World(start);
            var grip=document.FindAttributeByGrip(pt,false,Radius);
            if(!(grip?.DocObject is IGH_Param p)) {
                if(canvas.ActiveInteraction is GH_WireInteraction wire) Recover(wire);
                return;
            }
            backwards=grip.HasInputGrip && (!grip.HasOutputGrip ||
                Distance(pt,grip.InputGrip)<Distance(pt,grip.OutputGrip));
            origin=p;
            dragging=canvas.ActiveInteraction is GH_WireInteraction;
            Options.LastTiming="Socket detected. Waiting for release.";
        }
        static Context SocketContext(IGH_Param p)
        {
            var context=Context.For(p.Type?.Name);
            if(context.Alias=="da")context=Context.For(p.TypeName);
            if(context.Alias=="da" && p.Access==GH_ParamAccess.tree)return Context.ByAlias("dt");
            if(context.Alias=="da" && p.Access==GH_ParamAccess.list)return Context.ByAlias("li");
            return context;
        }
        void Recover(GH_WireInteraction wire)
        {
            if(document==null || document!=canvas.Document || Control.ModifierKeys!=Keys.None)return;
            // Retry from the actual interaction's start even when the mouse skips the grip.
            var nearest=document.FindAttributeByGrip(wire.CanvasPointDown,false,Radius+3);
            if(!(nearest?.DocObject is IGH_Param)){
                var hit=document.FindObject(wire.CanvasPointDown,Radius+3);
                if(hit is IGH_Component component){
                    nearest=component.Params.Input.Concat(component.Params.Output)
                        .Select(x=>x.Attributes).Where(a=>a!=null)
                        .Select(a=>new { Grip=a, D=Math.Min(
                            a.HasInputGrip?Distance(a.InputGrip,wire.CanvasPointDown):double.MaxValue,
                            a.HasOutputGrip?Distance(a.OutputGrip,wire.CanvasPointDown):double.MaxValue)})
                        .Where(x=>x.D<=(Radius+3)*(Radius+3)).OrderBy(x=>x.D)
                        .Select(x=>x.Grip).FirstOrDefault();
                }
            }
            if(!(nearest?.DocObject is IGH_Param param)){
                Options.LastTiming="Grasshopper started a wire but the source socket could not be identified.";
                return;
            }
            origin=param; start=wire.ControlPointDown;
            backwards=nearest.HasInputGrip && (!nearest.HasOutputGrip ||
                Distance(wire.CanvasPointDown,nearest.InputGrip)<Distance(wire.CanvasPointDown,nearest.OutputGrip));
            dragging=true;
        }
        void Move(object sender, MouseEventArgs e)
        {
            if(canvas.ActiveInteraction is GH_WireInteraction wire && e.Button==MouseButtons.Left){
                if(origin==null && allowRecovery) Recover(wire);
                else if(origin!=null) dragging=true;
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int GetMessageTime();
        void Up(object sender, MouseEventArgs e)
        {
            if(origin==null && allowRecovery && canvas.ActiveInteraction is GH_WireInteraction wire) Recover(wire);
            allowRecovery=false;
            if(origin==null) return;
            int dispatch=unchecked(Environment.TickCount-GetMessageTime());
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var p=origin;
            origin=null;
            var doc=document;
            bool reverse=backwards;
            Options.LastTiming="Skipped release (modifier, document change, outside canvas, or less than 2 pixels).";
            if(p==null || e.Button!=MouseButtons.Left || (Control.ModifierKeys!=Keys.None && Control.ModifierKeys!=Keys.Shift) ||
                doc!=canvas.Document || Distance(start,e.Location)<4 || !canvas.ClientRectangle.Contains(e.Location)) return;
            // An extremely fast drag can deliver down/up with no intervening move.
            if(!dragging && canvas.ActiveInteraction!=null && !(canvas.ActiveInteraction is GH_WireInteraction)){
                Options.LastTiming="Skipped a non-wire canvas interaction.";return;
            }
            var pt=World(e.Location);
            var target=doc.FindAttributeByGrip(pt,false,Radius);
            if(Control.ModifierKeys==Keys.Shift){
                if(target?.DocObject is IGH_Param shifted && shifted!=p){
                    Watch(doc,reverse?shifted:p,reverse?p:shifted);
                }
                return;
            }
            var under=doc.FindObject(pt,0);
            if((target!=null && target.DocObject!=p) || (under!=null && !(under is Grasshopper.Kernel.Special.GH_Group))){
                if(target?.DocObject is IGH_Param other && other!=p)
                    Watch(doc,reverse?other:p,reverse?p:other);
                Options.LastTiming="Release hit an existing object or socket.";return;
            }
            var drop=e.Location;
            int current=gesture;
            double hit=clock.Elapsed.TotalMilliseconds;
            int retries=0;
            Action show=null;
            show=() => {
                if(canvas.IsDisposed || !canvas.Visible || current!=gesture || canvas.Document!=doc || !Preferences.Current.Enabled) return;
                if(canvas.ActiveInteraction!=null && canvas.ActiveInteraction.IsActive){
                    if(canvas.ActiveInteraction is GH_WireInteraction && retries++<6){
                        var wait=new Timer{Interval=10};
                        wait.Tick+=(s,a)=>{wait.Stop();wait.Dispose();show();};
                        wait.Start();
                    } else Options.LastTiming="Grasshopper was still processing a canvas interaction after release.";
                    return;
                }
                try {
                    double startShow=clock.Elapsed.TotalMilliseconds;
                    var context=SocketContext(p);
                    Context extra=p.Access==GH_ParamAccess.tree?Context.ByAlias("dt"):
                        p.Access==GH_ParamAccess.list?Context.ByAlias("li"):null;
                    if(extra==null && !reverse && (context.Alias=="br" || context.Alias=="sf" || context.Alias=="me" || context.Alias=="pt"))
                        extra=Context.ByAlias("dp");
                    if(cache==null){whenReady=show;if(!refresh.Enabled)Schedule();return;}
                    var entries=cache.Get(context,reverse);
                    var tips=SocketTips(p,context,reverse);
                    Action<Entry> pick=entry=>Place(doc,p,reverse,entry,pt);
                    if(popup==null || popup.IsDisposed){
                        popup=new Palette(entries,p.TypeName,reverse,pick,tips);
                        popup.Shortcuts(context,extra==context?null:extra);
                    }
                    else {popup.Dismiss();popup.Prepare(entries,p.TypeName,reverse,pick,tips,context,extra);}
                    double ready=clock.Elapsed.TotalMilliseconds;
                    popup.Open(canvas,drop);
                    double painted=clock.Elapsed.TotalMilliseconds;
                    Options.LastTiming=string.Format("Mouse-up handler to paint request completed: {0:F1} ms\nHit testing: {1:F1} ms\nWaiting for canvas: {2:F1} ms\nPreparing results: {3:F1} ms\nOpening and painting: {4:F1} ms\n\nEstimated input delay before our handler: {5} ms (coarse)\nCatalog: {6} entries",
                        painted,hit,startShow-hit,ready-startShow,painted-ready,dispatch,entries.Count);
                } catch(Exception ex) { Report(ex); }
            };
            // Preserve deferred focus while Grasshopper still owns the gesture.
            if(canvas.Capture || canvas.ActiveInteraction!=null)canvas.BeginInvoke(show);
            else show();
        }
        Entry[] SocketTips(IGH_Param p,Context context,bool reverse)
        {
            LearningMenu.Inspector=null;
            // Third-party attributes may use custom owners. Keep ordinary search available.
            try{
                if(p.Attributes?.Parent?.DocObject is IGH_Component owner){
                    int index=(reverse?owner.Params.Input:owner.Params.Output).IndexOf(p);
                    if(index>=0){
                        var id=owner.ComponentGuid;
                        var name=owner.Name+" / "+p.Name;
                        var snapshot=cache;
                        bool personalized=Preferences.Current.StatisticalRanking;
                        LearningMenu.Inspector=()=>snapshot.Explain(name,id,index,context,reverse,personalized);
                        return snapshot.Tips(id,index,context,reverse,personalized);
                    }
                }
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            return null;
        }
        static IEnumerable<IGH_Param> Ports(IGH_DocumentObject obj,bool reverse)
        {
            if(obj is IGH_Component c) return reverse ? c.Params.Output : c.Params.Input;
            if(obj is IGH_Param p) return new[]{p};
            return Enumerable.Empty<IGH_Param>();
        }
        static bool CurvePrimitive(Type type) => type==typeof(GH_Circle) || type==typeof(GH_Arc)
            || type==typeof(GH_Line) || type==typeof(GH_Rectangle);

        // Always compare in data-flow order, even when dragging from an input.
        internal static int Fit(Type output,Type input)
        {
            if(output==null || input==null || output==typeof(IGH_Goo))return 0;
            if(output==input)return 3;
            if(output==typeof(GH_Integer) && input==typeof(GH_Number))return 2;
            if(input==typeof(IGH_Goo))return 1;
            if(input==typeof(GH_Curve) && CurvePrimitive(output))return 2;
            if(input==typeof(IGH_GeometricGoo) && typeof(IGH_GeometricGoo).IsAssignableFrom(output))return 1;
            return 0;
        }
        static IGH_Param Match(IGH_DocumentObject obj,IGH_Param source,bool reverse,bool freeOnly)
        {
            var ports=new List<IGH_Param>();
            int best=0;
            foreach(var candidate in Ports(obj,reverse)){
                if(freeOnly && (reverse?candidate.Recipients.Count!=0:candidate.SourceCount!=0))continue;
                int score=candidate.GetType()==source.GetType()?3:
                    reverse?Fit(candidate.Type,source.Type):Fit(source.Type,candidate.Type);
                if(score==1 && (reverse?source:candidate).Type==typeof(IGH_Goo) &&
                   !((reverse?source:candidate) is Grasshopper.Kernel.Parameters.Param_GenericObject))continue;
                // Preserve the existing fallback for groups with no saved boundary.
                if(score==0 || score<best || (freeOnly && score<3))continue;
                if(score>best){ports.Clear();best=score;}
                ports.Add(candidate);
            }
            int choice=Search.Choose(source.Name,ports.Select(x=>x.Name).ToArray(),
                !reverse && (source is Grasshopper.Kernel.Parameters.Param_Curve ||
                    source.Type==typeof(GH_Curve) || CurvePrimitive(source.Type)));
            return choice<0?null:ports[choice];
        }
        static void PlaceGroup(GH_Document doc,IGH_Param source,bool reverse,Collection group,PointF pt)
        {
            if(group.Members.Count==0)return;
            var layout=group.Layout(pt,reverse);
            var objects=new List<IGH_DocumentObject>();
            var added=new List<IGH_DocumentObject>();
            var links=new List<Tuple<IGH_Param,IGH_Param>>();
            try{
                // Resolve every member before modifying the definition.
                for(int i=0;i<group.Members.Count;i++){
                    var obj=Instances.ComponentServer.EmitObject(group.Members[i]);
                    if(obj==null)throw new InvalidOperationException("Missing component "+group.Members[i]+". Check its plugin.");
                    GroupTemplate.Restore(obj,group,i);
                    obj.Attributes.Pivot=layout[i];
                    objects.Add(obj);
                }
                int feed=source==null || (reverse && source.SourceCount>0) ? -1 : Options.ChooseFeed(group,objects,reverse);
                if(feed==-2 || doc!=Instances.ActiveCanvas?.Document || (source!=null && source.OnPingDocument()!=doc))return;
                links=GroupTemplate.Connections(group,objects,source,reverse,feed);
                foreach(var obj in objects){
                    if(!doc.AddObject(obj,false))throw new InvalidOperationException("Could not place "+obj.Name);
                    added.Add(obj);
                }
                foreach(var link in links)link.Item1.AddSource(link.Item2);
                if(source!=null && feed<0 && !reverse){
                    foreach(var obj in objects) Match(obj,source,false,true)?.AddSource(source);
                }else if(feed<0 && reverse && source.SourceCount==0){
                    var output=objects.AsEnumerable().Reverse().Select(obj=>Match(obj,source,true,true)).FirstOrDefault(x=>x!=null);
                    if(output!=null)source.AddSource(output);
                }
                foreach(var obj in objects)obj.ExpireSolution(false);
                if(reverse)source.ExpireSolution(false);
                doc.UndoUtil.RecordAddObjectEvent("WireSensei group "+group.Name,objects);
            }catch(Exception ex){
                if(added.Count>0)doc.RemoveObjects(added,false);
                MessageBox.Show("Could not place "+group.Name+". "+ex.Message,"WireSensei");
                return;
            }
            doc.NewSolution(false);
        }
        void Place(GH_Document doc, IGH_Param source,bool reverse,Entry entry,PointF pt)
        {
            try {
                if(canvas.Document!=doc || (source!=null && source.OnPingDocument()!=doc) || !Preferences.Current.Enabled) return;
                if(doc.SolutionDepth!=0){
                    MessageBox.Show("Grasshopper is still solving. Please try again when it finishes.","WireSensei");
                    return;
                }
                if(entry.Group!=null){
                    PlaceGroup(doc,source,reverse,entry.Group,pt);
                    canvas.Refresh();
                    return;
                }
                var obj=Instances.ComponentServer.EmitObject(entry.Id);
                if(obj==null){
                    MessageBox.Show(entry.Name+" is unavailable. Check that its library is installed.","WireSensei");
                    return;
                }
                obj.CreateAttributes();
                obj.Attributes.Pivot=pt;
                var port=source==null?null:Match(obj,source,reverse,false);
                // Only an explicit group result may add more than one object.
                if(!doc.AddObject(obj,false)) return;
                if(port!=null && (!reverse || source.SourceCount==0))
                {
                    var input=reverse?source:port;
                    input.AddSource(reverse?port:source);
                    Watch(doc,reverse?port:source,input);
                    input.ExpireSolution(false);
                }
                // Capture the complete placement including its incoming or outgoing wire.
                doc.UndoUtil.RecordAddObjectEvent("WireSensei placement",obj);
                doc.NewSolution(false);
                canvas.Refresh();
            } catch(Exception ex) { Report(ex); }
        }
        static void Report(Exception ex) => Rhino.RhinoApp.WriteLine("WireSensei: "+ex.Message);
    }
}
