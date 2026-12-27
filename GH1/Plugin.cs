// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Grasshopper;
using Grasshopper.GUI.Canvas;
using Grasshopper.GUI.Canvas.Interaction;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

[assembly: System.Reflection.AssemblyVersion("0.3.0.0")]
[assembly: System.Reflection.AssemblyCopyright("Copyright \u00a9 Taqieddin")]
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
        // Proxy icons belong to the library. Cache small owned copies on the UI thread.
        readonly Dictionary<Guid,IGH_ObjectProxy> iconSources=new Dictionary<Guid,IGH_ObjectProxy>();
        readonly Dictionary<Guid,Bitmap> icons=new Dictionary<Guid,Bitmap>();
        readonly Queue<Guid> iconOrder=new Queue<Guid>();
        readonly HashSet<Guid> queuedIcons=new HashSet<Guid>();
        readonly Timer iconTimer=new Timer{Interval=16};
        Bitmap IconFor(Guid id){
            if(icons.TryGetValue(id,out var image))return image;
            if(iconSources.ContainsKey(id) && queuedIcons.Add(id))iconTimer.Start();
            return null;
        }
        void ClearIcons(){
            iconTimer.Stop();queuedIcons.Clear();iconSources.Clear();iconOrder.Clear();
            foreach(var icon in icons.Values)icon?.Dispose();
            icons.Clear();
        }
        void LoadIcons(object sender,EventArgs args){
            iconTimer.Stop();
            if(popup==null || popup.IsDisposed || !popup.Visible){queuedIcons.Clear();return;}
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(queuedIcons.Count!=0){
                var id=queuedIcons.First();queuedIcons.Remove(id);
                Bitmap copy=null;
                try{
                    if(iconSources.TryGetValue(id,out var proxy)){
                        var image=proxy.Icon;
                        if(image!=null)copy=new Bitmap(image,32,32);
                    }
                }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
                if(icons.Count>=512){
                    var oldest=iconOrder.Dequeue();
                    icons[oldest]?.Dispose();icons.Remove(oldest);
                }
                icons[id]=copy;iconOrder.Enqueue(id);
                if(clock.ElapsedMilliseconds>=2)break;
            }
            popup.RefreshIcons();
            if(queuedIcons.Count>0)iconTimer.Start();
        }
        readonly GH_Canvas canvas;
        IGH_Param origin;
        HashSet<Guid> previousPeers;
        static IEnumerable<IGH_Param> Peers(IGH_Param socket,bool reverse)
            =>reverse?socket.Sources:socket.Recipients;
        void CapturePeers(){
            previousPeers=new HashSet<Guid>(Peers(origin,backwards).Select(x=>x.InstanceGuid));
        }
        bool backwards, dragging, allowRecovery;
        GH_Document document;
        Point start;
        Palette popup;
        ResultCache cache;
        Action whenReady;
        readonly Timer refresh=new Timer();
        readonly Timer preview=new Timer{Interval=35};
        int previewGesture=-1;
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
        // Standalone parameters own one input/output slot. Component sockets
        // belong to the parent component and must keep their actual index.
        static IGH_DocumentObject Owner(IGH_Param p,bool input,out int index){
            if(p.Attributes?.Parent?.DocObject is IGH_Component c){
                index=(input?c.Params.Input:c.Params.Output).IndexOf(p);
                return c;
            }
            index=p.Attributes?.Parent==null?0:-1;
            return p;
        }
        void ConfirmWires(object sender,EventArgs args){
            confirm.Stop();
            if(!Preferences.Current.ContinuousLearning){ForgetPending();return;}
            var batch=CollectWires();
            if(batch.Uses.Count>0)LearningMenu.Commit(batch);
        }
        LearningProfile CollectWires(){
            var batch=new LearningProfile();
            foreach(var w in pending){
                try{
                    var doc=w.Item1;var output=w.Item2;var input=w.Item3;
                    if(!Preferences.Current.Enabled || !Preferences.Current.ContinuousLearning ||
                       output.OnPingDocument()!=doc || input.OnPingDocument()!=doc || !input.Sources.Contains(output))continue;
                    var a=Owner(output,false,out int from);
                    var b=Owner(input,true,out int to);
                    if(from<0 || to<0 || doc.DocumentID==Guid.Empty || a.ComponentGuid==Guid.Empty || b.ComponentGuid==Guid.Empty)continue;
                    batch.Uses.Add(new WireUse{Document=doc.DocumentID,Output=output.InstanceGuid,Input=input.InstanceGuid,
                        Forward=LearningProfile.Vote(a.ComponentGuid,from,false,b.ComponentGuid),
                        Backward=LearningProfile.Vote(b.ComponentGuid,to,true,a.ComponentGuid)});
                }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            }
            pending.Clear();
            return batch;
        }
        RankingJob collecting,working;
        IList<IGH_ObjectProxy> proxies;
        int cursor;
        bool rebuildCatalog=true,dirty=true;
        bool menuInstalled;
        int gesture;
        // Some host loops deliver WM_LBUTTONUP directly, bypassing message
        // filters. Let GH finish the native message before inspecting the
        // connection, without queuing the search behind another canvas paint.
        sealed class ReleaseWindow : NativeWindow {
            readonly Listener owner;
            internal bool InRelease;
            internal bool ManagedRelease;
            internal ReleaseWindow(Listener listener){owner=listener;}
            protected override void WndProc(ref Message m){
                if(m.Msg!=0x202 || InRelease || !owner.allowRecovery){
                    base.WndProc(ref m);return;
                }
                int id=owner.gesture;
                var location=ReleasePoint(m);
                try{
                    if(owner.canvas.ActiveInteraction is GH_WireInteraction wire){
                        if(owner.origin==null)owner.Recover(wire);
                        owner.dragging=true;
                    }
                }catch(Exception ex){Report(ex);}
                ManagedRelease=false;
                InRelease=true;
                try{base.WndProc(ref m);}
                finally{InRelease=false;}
                if(owner.canvas.IsDisposed || id!=owner.gesture || !owner.allowRecovery)return;
                if(!ManagedRelease && !owner.dragging){owner.allowRecovery=false;owner.origin=null;return;}
                try{owner.Up(owner.canvas,new MouseEventArgs(MouseButtons.Left,1,location.X,location.Y,0));}
                catch(Exception ex){Report(ex);}
            }
        }
        static Point ReleasePoint(Message m){
            int packed=unchecked((int)m.LParam.ToInt64());
            return new Point(unchecked((short)packed),unchecked((short)(packed>>16)));
        }
        readonly ReleaseWindow release;
        public Listener(GH_Canvas canvas)
        {
            this.canvas=canvas;
            release=new ReleaseWindow(this);
            canvas.HandleCreated+=(s,e)=>release.AssignHandle(canvas.Handle);
            canvas.HandleDestroyed+=(s,e)=>release.ReleaseHandle();
            if(canvas.IsHandleCreated)release.AssignHandle(canvas.Handle);
            iconTimer.Tick+=LoadIcons;
            refresh.Tick+=Warm;
            preview.Tick+=PrepareDrag;
            confirm.Tick+=ConfirmWires;
            Application.AddMessageFilter(this);
            // Some Rhino message loops dispatch directly to the control.
            canvas.PreviewKeyDown+=(s,e)=>{
                if(e.KeyData==Keys.Tab && Preferences.Current.Enabled && Options.Hotkey==Keys.Tab &&
                    !Options.Conflict(Keys.Tab))e.IsInputKey=true;
            };
            canvas.KeyDown+=(s,e)=>{
                if(e.Handled || !canvas.Focused || !Preferences.Current.Enabled)return;
                if(Shortcut(e.KeyData,held==e.KeyCode)){
                    held=e.KeyCode;
                    e.SuppressKeyPress=true;
                }
            };
            canvas.KeyUp+=(s,e)=>held=Keys.None;
            canvas.LostFocus+=(s,e)=>{held=Keys.None;lastTab=0;};
            canvas.MouseDown += Down;
            canvas.MouseMove += Move;
            canvas.MouseUp += Up;
            canvas.KeyDown += (s,e) => { if(e.KeyCode==Keys.Escape || e.KeyCode==Keys.Space) {origin=null; allowRecovery=false; whenReady=null; gesture++;} };
            canvas.DocumentChanged += (s,e)=>{ gesture++; origin=null; document=null; allowRecovery=false; dragging=false;
                whenReady=null; LearningMenu.Inspector=null; popup?.Dismiss();
                if(Preferences.Current.Enabled && cache==null && !refresh.Enabled)Schedule(); };
            canvas.VisibleChanged += (s,e)=>{ if(!canvas.Visible){gesture++;whenReady=null;popup?.Dismiss();} };
            Instances.ComponentServer.GHAFileLoaded+=LibraryLoaded;
            Schedule();
            canvas.Disposed += (s,e) => {
                Application.RemoveMessageFilter(this);
                Instances.ComponentServer.GHAFileLoaded-=LibraryLoaded;
                refresh.Dispose();
                preview.Dispose();
                ClearIcons();iconTimer.Dispose();
                ForgetPending();confirm.Dispose();
                if(working!=null)working.Cancelled=true;
                popup?.Dispose();
            };
        }
        // Observe the canvas release before GH tears down its wire interaction.
        // Do not consume the message. A normal MouseUp clears the pending fallback.
        int lastTab;
        Keys held;
        bool Shortcut(Keys key,bool repeat){
            if(key!=Keys.Tab)lastTab=0;
            if(key!=Options.Hotkey || popup?.Visible==true || canvas.ActiveInteraction?.IsActive==true ||
                Options.Conflict(key))return false;
            if(repeat)return true;
            if(key==Keys.Tab){
                int now=Environment.TickCount;
                if(lastTab==0 || unchecked((uint)(now-lastTab))>450){lastTab=now;return true;}
                lastTab=0;
            }
            StartSearch();
            return true;
        }
        public bool PreFilterMessage(ref Message m)
        {
            if(m.Msg!=0x202 && m.Msg!=0x100)return false;
            if(!Preferences.Current.Enabled)return false;
            if(m.Msg==0x100){
                var key=(Keys)m.WParam.ToInt32()|Control.ModifierKeys;
                if(!canvas.Visible || !canvas.IsHandleCreated)return false;
                if(m.HWnd!=canvas.Handle){
                    var target=Control.FromChildHandle(m.HWnd);
                    var editor=canvas.FindForm();
                    if(editor==null || !editor.ContainsFocus || target==null || target.FindForm()!=editor ||
                        (target!=editor && target!=canvas && !(target is Panel)))return false;
                }
                return Shortcut(key,(m.LParam.ToInt64()&0x40000000)!=0);
            }
            if(!allowRecovery || !canvas.IsHandleCreated || m.HWnd!=canvas.Handle)return false;
            try{
                // GH may already have cleared the interaction. Only recover a
                // missing MouseUp if we actually observed a wire this gesture.
                if(canvas.ActiveInteraction is GH_WireInteraction wire){
                    if(origin==null)Recover(wire);
                }else if(!dragging || canvas.ActiveInteraction!=null)return false;
                if(origin==null)return false;
                dragging=true;
                int id=gesture;
                var location=ReleasePoint(m);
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
            if(!Preferences.Current.Enabled || canvas.IsDisposed || canvas.ActiveInteraction?.IsActive==true)return;
            int current=++gesture;
            var drop=canvas.PointToClient(Cursor.Position);
            if(!canvas.ClientRectangle.Contains(drop))drop=new Point(canvas.Width/2,canvas.Height/2);
            Action open=null;
            open=()=>{
                if(canvas.IsDisposed || !canvas.Visible || doc!=canvas.Document || current!=gesture || !Preferences.Current.Enabled)return;
                if(cache==null){AwaitCatalog(open);return;}
                try{
                    var pt=World(drop);
                    Action<Entry> pick=e=>{
                        if(canvas.IsDisposed || canvas.Document!=doc || !Preferences.Current.Enabled)return;
                        if(doc==null){
                            try{
                                Instances.DocumentEditor.ScriptAccess_NewDocument();
                                doc=canvas.Document;
                                if(doc==null)return;
                                pt=World(drop);
                            }catch(Exception ex){Report(ex);return;}
                        }
                        Place(doc,null,false,e,pt);
                    };
                    if(popup==null || popup.IsDisposed)popup=Hook(new Palette(cache.Start,null,false,pick){GetIcon=IconFor,NativeSearch=HostSearch});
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
        /// <summary>Attaches the popup's hide callback so deferred catalog work resumes after dismissal.</summary>
        Palette Hook(Palette p){ if(p!=null)p.OnHidden=ResumePopup; return p; }
        /// <summary>Restarts the refresh timer when catalog work was deferred while the popup was visible.</summary>
        void ResumePopup(){
            try{
                if(canvas==null || canvas.IsDisposed || !Preferences.Current.Enabled || refresh.Enabled)return;
                if(!(cache==null || rebuildCatalog || dirty || whenReady!=null))return;
                refresh.Interval=cache==null?15:180;
                refresh.Start();
            }catch(ObjectDisposedException){}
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
        void AwaitCatalog(Action resume){
            whenReady=resume;
            Options.LastTiming="Waiting for the component catalog.";
            if(!refresh.Enabled)Schedule();
            // Start the first slice now rather than waiting for another UI tick.
            Warm(null,EventArgs.Empty);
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
                        bool first=cache==null;
                        cache=finished.Result;
                        var queued=whenReady;whenReady=null;
                        if(queued!=null)canvas.BeginInvoke(queued);
                        else if(first && popup!=null && !popup.IsDisposed && !popup.Visible)
                            popup.Prepare(cache.Start,null,false,null);
                    }
                    if(!dirty && !rebuildCatalog){refresh.Stop();return;}
                    refresh.Interval=cache==null?15:180;
                    return;
                }
                if(canvas.ActiveInteraction?.IsActive==true || (whenReady==null && (canvas.Document?.SolutionDepth??0)>0) ||
                    (whenReady==null && popup!=null && popup.Visible && !popup.Loading)){
                    // While the popup owns input and no catalog callback is
                    // waiting, stop polling instead of spinning at 16/80 ms;
                    // Palette.OnHidden resumes pending work when it closes.
                    if(whenReady==null && popup!=null && popup.Visible && !popup.Loading &&
                        canvas.ActiveInteraction?.IsActive!=true){refresh.Stop();return;}
                    refresh.Interval=cache==null?16:80;return;
                }
                refresh.Interval=16;
                if(!menuInstalled)menuInstalled=Options.Install();
                if(!Preferences.Current.Enabled){refresh.Stop();return;}
                if(popup==null){
                    popup=Hook(new Palette(new List<Entry>(),"",false,null){GetIcon=IconFor,NativeSearch=HostSearch});
                    canvas.Controls.Add(popup);
                    var handle=popup.Handle;
                    foreach(Control control in popup.Controls)handle=control.Handle;
                    // Begin indexing in this same idle tick.
                }
                var clock=System.Diagnostics.Stopwatch.StartNew();
                if(collecting==null){
                    collecting=new RankingJob{RegisterRules=Gh1SocketRules.Register,Learned=LearningMenu.Scores};
                    dirty=false;
                    if(rebuildCatalog || cache==null){
                        proxies=Instances.ComponentServer.ObjectProxies;
                        ClearIcons();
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
                                if(desc==null)continue;
                                iconSources[proxy.Guid]=proxy;
                                // Trim host names so plugin display prefixes with
                                // leading spaces cannot jump ahead of built-ins in
                                // alphabetical sorting or indent popup rows.
                                string name=(desc.Name??"").Trim();
                                if(name.Length==0)continue;
                                collecting.Catalog.Add(new Entry{Id=proxy.Guid,
                                    Name=name, Nick=(desc.NickName??"").Trim(),
                                    Category=(desc.Category??"").Trim(),
                                    Section=(desc.SubCategory??"").Trim(),
                                    BuiltIn=BuiltInProxy(proxy)});
                            }
                        }
                    }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
                    if(clock.ElapsedTicks>=System.Diagnostics.Stopwatch.Frequency/(whenReady==null?500:250))return;
                }
                working=collecting;
                ClearBatch();
                var job=working;
                RankingWorker.Submit(()=>{
                    job.Run();
                    // Wake the UI as soon as results exist. Keep the timer as
                    // a fallback if the canvas handle is being recreated.
                    try{
                        canvas.BeginInvoke((Action)(()=>{
                            if(working==job && refresh.Enabled)Warm(null,EventArgs.Empty);
                        }));
                    }catch(InvalidOperationException){ }
                });
            } catch(Exception ex) {
                refresh.Stop(); ClearBatch(); working=null; rebuildCatalog=true;
                whenReady=null;
                if(popup?.Loading==true)popup.Dismiss();
                Report(ex);
            }
        }
        PointF World(Point p) => canvas.Viewport.UnprojectPoint(p);
        // Built-in GH1 component assemblies live under the same install folder
        // as Grasshopper.dll (including its Components subfolder). Everything
        // loaded from user Libraries or Rhino packages is third-party.
        static bool BuiltInProxy(IGH_ObjectProxy proxy){
            try{
                var type=proxy?.Type;
                string location=type?.Assembly?.Location;
                if(string.IsNullOrEmpty(location))return false;
                string root=Path.GetDirectoryName(typeof(GH_Component).Assembly.Location);
                if(string.IsNullOrEmpty(root))return false;
                string folder=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                return Path.GetFullPath(location).StartsWith(folder,StringComparison.OrdinalIgnoreCase);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return false;}
        }
        int Radius => Math.Max(3,(int)Math.Ceiling(9/canvas.Viewport.Zoom));
        static double Distance(PointF a,PointF b) => Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2);

        void Down(object sender, MouseEventArgs e)
        {
            preview.Stop();
            gesture++;
            whenReady=null;
            if(popup!=null && !popup.IsDisposed && popup.Visible) popup.Dismiss();
            if(!menuInstalled) {
                try {menuInstalled=Options.Install();} catch(Exception ex){Report(ex);}
            }
            origin=null;
            previousPeers=null;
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
            CapturePeers();
            dragging=canvas.ActiveInteraction is GH_WireInteraction;
            Options.LastTiming="Socket detected. Waiting for release.";
        }
        // Inspect solved output data only. Never solve, cast user objects, or retain geometry.
        static Type ValueTypeOf(object value){
            for(int i=0;i<4 && value is GH_ObjectWrapper wrapper;i++)value=wrapper.Value;
            if(value is GH_ObjectWrapper)return null;
            if(value is IGH_Goo)return value.GetType();
            if(value is Rhino.Geometry.Mesh)return typeof(GH_Mesh);
            if(value is Rhino.Geometry.Curve)return typeof(GH_Curve);
            if(value is Rhino.Geometry.Surface)return typeof(GH_Surface);
            if(value is Rhino.Geometry.Brep)return typeof(GH_Brep);
            if(value is Rhino.Geometry.Point3d)return typeof(GH_Point);
            if(value is Rhino.Geometry.Vector3d)return typeof(GH_Vector);
            if(value is Rhino.Geometry.Plane)return typeof(GH_Plane);
            if(value is Rhino.Geometry.Circle)return typeof(GH_Circle);
            if(value is Rhino.Geometry.Line)return typeof(GH_Line);
            if(value is Rhino.Geometry.Arc)return typeof(GH_Arc);
            if(value is Rhino.Geometry.Box)return typeof(GH_Box);
            if(value is Rhino.Geometry.Rectangle3d)return typeof(GH_Rectangle);
            if(value is Rhino.Geometry.Interval)return typeof(GH_Interval);
            if(value is double || value is float)return typeof(GH_Number);
            if(value is int)return typeof(GH_Integer);
            if(value is bool)return typeof(GH_Boolean);
            if(value is string)return typeof(GH_String);
            if(value is Color)return typeof(GH_Colour);
            if(value is Guid)return typeof(GH_Guid);
            return null;
        }
        static bool Broad(Type t)=>t==null || t==typeof(IGH_Goo) || t==typeof(IGH_GeometricGoo)
            || t==typeof(GH_ObjectWrapper) || t.IsInterface || t.IsAbstract;
        static Type OutputType(IGH_Param p){
            int budget=64;
            return ResolveType(p,ref budget,0);
        }
        static Type ResolveType(IGH_Param p,ref int budget,int depth){
            var declared=p.Type;
            if(!Broad(declared) || depth>=16 || --budget<0)return declared;
            try{
                var tree=p.VolatileData;
                // Solved data wins. Never infer a whole tree from a partial sample.
                // A mixed tree must not fall through to a single upstream type.
                Type common=null;
                if(tree!=null && !tree.IsEmpty && tree.PathCount<=32768 && tree.DataCount<=32768){
                    foreach(var item in tree.AllData(true)){
                        if(item==null)continue;
                        var type=ValueTypeOf(item);
                        if(type==null || (common!=null && common!=type))return declared;
                        common=type;
                    }
                    if(common!=null)return common;
                }
                // Empty caches (including a paused solver) and oversized trees:
                // trace wires through floating parameters and equivalent generic
                // input/output pairs. Never use an unrelated control input.
                if(p.SourceCount>0){
                    foreach(var upstream in p.Sources){
                        var t=ResolveType(upstream,ref budget,depth+1);
                        if(Broad(t) || (common!=null && common!=t))return declared;
                        if(declared==typeof(IGH_GeometricGoo) && !declared.IsAssignableFrom(t))return declared;
                        common=t;
                    }
                    if(common!=null)return common;
                }
                if(p.Attributes?.Parent?.DocObject is IGH_Component owner &&
                    owner.Params.Output.Contains(p) && !string.IsNullOrWhiteSpace(p.Name)){
                    var peers=owner.Params.Input.Where(x=>x.Type==declared &&
                        string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                    if(peers.Length==1 && peers[0].SourceCount>0){
                        var t=ResolveType(peers[0],ref budget,depth+1);
                        if(!Broad(t))return t;
                    }
                }
                return Role(p.Name,p.TypeName,declared);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return declared;}
        }
        static Context SocketContext(IGH_Param p,bool reverse)
        {
            var context=Context.For((reverse?p.Type:OutputType(p))?.Name);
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
            CapturePeers();
            dragging=true;
        }
        void Move(object sender, MouseEventArgs e)
        {
            if(canvas.ActiveInteraction is GH_WireInteraction wire && e.Button==MouseButtons.Left){
                if(origin==null && allowRecovery) Recover(wire);
                else if(origin!=null) dragging=true;
                if(origin!=null && cache!=null && previewGesture!=gesture){
                    previewGesture=gesture;
                    preview.Start();
                }
            }
        }
        // A low-priority timer only runs when the message queue has room.
        // Never inspect solved trees or install a placement callback mid-drag.
        void PrepareDrag(object sender,EventArgs e){
            preview.Stop();
            if(previewGesture!=gesture || !allowRecovery || origin==null || cache==null ||
                popup==null || popup.IsDisposed || popup.Visible || document!=canvas.Document ||
                !(canvas.ActiveInteraction is GH_WireInteraction) || Control.ModifierKeys!=Keys.None)return;
            try{
                if(!backwards && Broad(origin.Type))return;
                var context=SocketContext(origin,backwards);
                var tips=SocketTips(origin,context,backwards,false);
                popup.PrimeRows(cache.Get(context,backwards),tips);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int GetMessageTime();
        void Up(object sender, MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left)return;
            if(release.InRelease){release.ManagedRelease=true;return;}
            if(origin==null && allowRecovery && canvas.ActiveInteraction is GH_WireInteraction wire) Recover(wire);
            allowRecovery=false;
            if(origin==null) return;
            int dispatch=unchecked(Environment.TickCount-GetMessageTime());
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var p=origin;
            origin=null;
            var doc=document;
            bool reverse=backwards;
            var before=previousPeers;
            previousPeers=null;
            Options.LastTiming="Skipped release (modifier, document change, outside canvas, or less than 2 pixels).";
            if((Control.ModifierKeys!=Keys.None && Control.ModifierKeys!=Keys.Shift) ||
                doc!=canvas.Document || Distance(start,e.Location)<4 || !canvas.ClientRectangle.Contains(e.Location)) return;
            // An extremely fast drag can deliver down/up with no intervening move.
            if(!dragging && canvas.ActiveInteraction!=null && !(canvas.ActiveInteraction is GH_WireInteraction)){
                Options.LastTiming="Skipped a non-wire canvas interaction.";return;
            }
            var pt=World(e.Location);
            // GH can snap a wire beyond our grip hit radius. Check the actual
            // connection as well, including after GH finishes processing MouseUp.
            bool Connected(){
                if(before==null)return false;
                var added=Peers(p,reverse).FirstOrDefault(x=>!before.Contains(x.InstanceGuid));
                if(added==null)return false;
                Watch(doc,reverse?added:p,reverse?p:added);
                Options.LastTiming="Grasshopper completed a wire.";
                return true;
            }
            if(Connected())return;
            var target=doc.FindAttributeByGrip(pt,false,Radius);
            if(Control.ModifierKeys==Keys.Shift){
                if(target?.DocObject is IGH_Param shifted && shifted!=p){
                    Watch(doc,reverse?shifted:p,reverse?p:shifted);
                }
                return;
            }
            var under=target!=null && target.DocObject!=p?null:doc.FindObject(pt,0);
            if((target!=null && target.DocObject!=p) || (under!=null && !(under is Grasshopper.Kernel.Special.GH_Group))){
                if(target?.DocObject is IGH_Param other && other!=p)
                    Watch(doc,reverse?other:p,reverse?p:other);
                Options.LastTiming="Release hit an existing object or socket.";return;
            }
            var drop=e.Location;
            int current=gesture;
            double hit=clock.Elapsed.TotalMilliseconds;
            var waitClock=new System.Diagnostics.Stopwatch();
            bool loading=false;
            Action show=null;
            show=() => {
                if(canvas.IsDisposed || !canvas.Visible || current!=gesture || canvas.Document!=doc || !Preferences.Current.Enabled) return;
                if(canvas.ActiveInteraction!=null && canvas.ActiveInteraction.IsActive){
                    if(canvas.ActiveInteraction is GH_WireInteraction && waitClock.ElapsedMilliseconds<500){
                        waitClock.Start();
                        Options.LastTiming="Waiting for Grasshopper to finish the wire.";
                        var wait=new Timer{Interval=15};
                        wait.Tick+=(s,a)=>{wait.Stop();wait.Dispose();show();};
                        wait.Start();
                    } else Options.LastTiming="Grasshopper was still processing a canvas interaction after release.";
                    return;
                }
                try {
                    if(loading && (!popup.Visible || !popup.Loading))return;
                    if(Connected()){if(loading)popup.Dismiss();return;}
                    if(cache==null){
                        // Give keystrokes a destination before the catalog is ready.
                        var empty=new List<Entry>();
                        if(popup==null || popup.IsDisposed)
                            popup=Hook(new Palette(empty,p.TypeName,reverse,null){GetIcon=IconFor,NativeSearch=HostSearch});
                        else {popup.Dismiss();popup.Prepare(empty,p.TypeName,reverse,null);}
                        popup.BeginLoading();
                        loading=true;
                        popup.Open(canvas,drop);
                        AwaitCatalog(show);
                        return;
                    }
                    double startShow=clock.Elapsed.TotalMilliseconds;
                    var context=SocketContext(p,reverse);
                    Context extra=p.Access==GH_ParamAccess.tree?Context.ByAlias("dt"):
                        p.Access==GH_ParamAccess.list?Context.ByAlias("li"):null;
                    if(extra==null && !reverse && (context.Alias=="br" || context.Alias=="sf" || context.Alias=="me" || context.Alias=="pt"))
                        extra=Context.ByAlias("dp");
                    var entries=cache.Get(context,reverse);
                    var tips=SocketTips(p,context,reverse);
                    Action<Entry> pick=entry=>Place(doc,p,reverse,entry,pt);
                    if(popup==null || popup.IsDisposed)
                        popup=Hook(new Palette(entries,p.TypeName,reverse,pick,tips){GetIcon=IconFor,NativeSearch=HostSearch});
                    else {if(!loading)popup.Dismiss();popup.Prepare(entries,p.TypeName,reverse,pick,tips,context,extra);}
                    double ready=clock.Elapsed.TotalMilliseconds;
                    if(!loading)popup.Open(canvas,drop);
                    double painted=clock.Elapsed.TotalMilliseconds;
                    Options.LastTiming=string.Format("Mouse-up handler to paint request completed: {0:F1} ms\nHit testing: {1:F1} ms\nWaiting for canvas: {2:F1} ms\nPreparing results: {3:F1} ms\nOpening and painting: {4:F1} ms\n\nEstimated input delay before our handler: {5} ms (coarse)\nCatalog: {6} entries",
                        painted,hit,startShow-hit,ready-startShow,painted-ready,dispatch,entries.Count);
                } catch(Exception ex) { Report(ex); }
            };
            // A managed release may still be inside a host interaction.
            if(canvas.Capture || canvas.ActiveInteraction?.IsActive==true)canvas.BeginInvoke(show);
            else show();
        }
        Entry[] SocketTips(IGH_Param p,Context context,bool reverse,bool inspect=true)
        {
            if(inspect)LearningMenu.Inspector=null;
            // Third-party attributes may use custom owners. Keep ordinary search available.
            try{
                var owner=Owner(p,reverse,out int index);
                if(owner!=null){
                    if(index>=0){
                        var id=owner.ComponentGuid;
                        var name=owner.Name+" / "+p.Name;
                        var snapshot=cache;
                        bool personalized=Preferences.Current.StatisticalRanking;
                        if(inspect)LearningMenu.Inspector=()=>snapshot.Explain(name,id,index,context,reverse,personalized);
                        return snapshot.Tips(id,index,context,reverse,personalized);
                    }
                }
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            return null;
        }
        // Use the host's own search weights only for typed queries. Empty searches
        // and WireSensei's @ filters never call into the component server.
        List<Entry> HostSearch(string text,List<Entry> local)
        {
            var hits=new List<Entry>();
            if(cache==null || text.Length==0 || text.Length>256)return hits;
            var server=Instances.ComponentServer;
            void Add(Guid id){
                if(cache.Suggestions.Installed.TryGetValue(id,out var item))hits.Add(item);
            }
            try{
                var ids=server.AliasTargets(text);
                if(ids!=null)foreach(var id in ids)Add(id);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            // These operators have descriptive nicknames (e.g. A/B), so a
            // bare symbol can lose to unrelated substring matches.
            switch(text){
                case "*":case "\u00d7":Add(new Guid("ce46b74e-00c9-43c4-805a-193b69ea4a11"));break;
                case "/":case "\u00f7":Add(new Guid("9c85271f-89fa-4e9f-9f4a-d75802120ccc"));break;
                case ">":Add(new Guid("30d58600-1aab-42db-80a3-f1ea6c4269a0"));break;
                case "<":Add(new Guid("ae840986-cade-4e5a-96b0-570f007d4fc0"));break;
                case "+":Add(new Guid("a0d62394-a118-422d-abb3-6af115c75b25"));break;
                case "-":Add(new Guid("9c007a04-d0d9-48e4-9da3-9ba142bc4d46"));break;
            }
            hits.AddRange(Search.StrongMatches(local,text));
            try{
                IGH_ObjectProxy[] objects=null;
                double[] weights=null;
                var tokens=text.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                int n=server.FindObjects(tokens,64,ref objects,ref weights);
                if(objects!=null)for(int i=0;i<Math.Min(n,objects.Length);i++)
                    if(objects[i]!=null)Add(objects[i].Guid);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            return hits;
        }
        static IEnumerable<IGH_Param> Ports(IGH_DocumentObject obj,bool reverse)
        {
            if(obj is IGH_Component c) return reverse ? c.Params.Output : c.Params.Input;
            if(obj is IGH_Param p) return new[]{p};
            return Enumerable.Empty<IGH_Param>();
        }
        static bool CurvePrimitive(Type type) => type==typeof(GH_Circle) || type==typeof(GH_Arc)
            || type==typeof(GH_Line) || type==typeof(GH_Rectangle);

        // Host-accepted cast converters discovered from GH_Convert's public
        // ToGH<Goo>(object, GH_Conversion, out GH_<Goo>) helpers, keyed by the
        // target goo type a parameter declares (for example GH_Point).
        static readonly Dictionary<Type,System.Reflection.MethodInfo> CastConverters=BuildCastConverters();
        /// <summary>Sample goo instances per source type, used only to ask GH_Convert whether a cast exists.</summary>
        static readonly Dictionary<Type,IGH_Goo> CastSamples=new Dictionary<Type,IGH_Goo>();
        static Dictionary<Type,System.Reflection.MethodInfo> BuildCastConverters()
        {
            var map=new Dictionary<Type,System.Reflection.MethodInfo>();
            foreach(var method in typeof(GH_Convert).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)){
                if(!method.Name.StartsWith("ToGH",StringComparison.Ordinal))continue;
                var args=method.GetParameters();
                if(args.Length!=3 || args[0].ParameterType!=typeof(object) || args[1].ParameterType!=typeof(GH_Conversion) ||
                   !args[2].ParameterType.IsByRef || method.ReturnType!=typeof(bool))continue;
                var gooType=args[2].ParameterType.GetElementType();
                if(gooType!=null && typeof(IGH_Goo).IsAssignableFrom(gooType) && !map.ContainsKey(gooType))map[gooType]=method;
            }
            return map;
        }
        static IGH_Goo CastSample(Type output)
        {
            IGH_Goo sample;
            if(CastSamples.TryGetValue(output,out sample))return sample;
            try{
                // Parameterless GH goo instances (GH_Number, GH_Plane, …) carry no
                // meaningful data; GH_Convert only inspects their type.
                if(!output.IsAbstract && typeof(IGH_Goo).IsAssignableFrom(output))
                    sample=(IGH_Goo)Activator.CreateInstance(output);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
            CastSamples[output]=sample;
            return sample;
        }
        /// <summary>
        /// True when Grasshopper's own conversion layer accepts the output goo as
        /// the input goo through a Secondary cast (for example GH_Plane ->
        /// GH_Point for Circle CNR's C input, or GH_Number -> GH_Interval for a
        /// Domain input). This is the host's decision, not a hand-written list of
        /// type pairs; callers treat it as the weakest positive fit.
        /// </summary>
        static bool HostCast(Type output,Type input)
        {
            if(output==null || input==null || !typeof(IGH_Goo).IsAssignableFrom(output) || !typeof(IGH_Goo).IsAssignableFrom(input))return false;
            System.Reflection.MethodInfo converter;
            if(!CastConverters.TryGetValue(input,out converter))return false;
            var sample=CastSample(output);
            if(sample==null)return false;
            try{
                var args=new object[]{sample,GH_Conversion.Secondary,null};
                return (bool)converter.Invoke(null,args);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return false;}
        }
        /// <summary>
        /// True when a host input type is a loosely typed variant expression
        /// socket (GH1 Expression/Script variables expose GH_VariantType
        /// instead of GH_Number, so quick numeric controls must treat it as a
        /// numeric-compatible input rather than falling back to text/geometry).
        /// </summary>
        internal static bool IsVariantSocketType(Type type)
            =>type!=null && (type.Name=="VariantType" || type.Name=="GH_VariantType" ||
                type.Name=="ScriptVariantType" || type.Name=="GH_ScriptVariantType" ||
                type.FullName=="Grasshopper.Kernel.Expressions.GH_VariantType" ||
                type.FullName=="Grasshopper.Kernel.Expressions.GH_ScriptVariantType");
        /// <summary>
        /// True when a dragged input socket accepts a quick-created numeric
        /// control (slider, numeric Panel or Expression): exact numeric types,
        /// generic data sockets or host variant expression inputs.
        /// </summary>
        internal static bool AcceptsNumericQuick(IGH_Param input)
        {
            if(input==null)return false;
            if(IsVariantSocketType(input.Type))return true;
            var to=Role(input.Name,input.TypeName,input.Type);
            return to==typeof(GH_Number) || to==typeof(GH_Integer) ||
                to==typeof(IGH_Goo) || to==typeof(GH_ObjectWrapper);
        }
        /// <summary>
        /// True when a GH1 Panel currently holds a single numeric value (for
        /// example a quick //99 Panel). GH1 Panels always expose GH_String as
        /// their declared type, so forward Expression wiring checks the text
        /// through the shared QuickCreate numeric rule; text Panels stay
        /// rejected.
        /// </summary>
        internal static bool PanelSuppliesNumber(Grasshopper.Kernel.Special.GH_Panel panel)
        {
            if(panel==null)return false;
            string text=(panel.UserText??"").Trim();
            if(text.Length==0)return false;
            var recipe=QuickCreate.Parse("//"+text);
            return recipe!=null && recipe.CanSupplyNumber(false);
        }
        /// <summary>
        /// True when a source output type can feed a quick-created numeric
        /// Expression in GH1. GH1's Expression input is a VariantType socket,
        /// so the ordinary Fit table sees no match for concrete numbers; this
        /// twin of GH2's ConnectionPolicy.CanFeedExpression accepts numeric /
        /// toggle types and untyped generic outputs, and rejects concrete
        /// geometry/text sources.
        /// </summary>
        internal static bool CanFeedExpression(Type output)
        {
            if(output==null)return false;
            if(IsVariantSocketType(output))return true;
            if(output==typeof(IGH_Goo) || output==typeof(GH_ObjectWrapper))return true;
            return output==typeof(GH_Number) || output==typeof(GH_Integer) || output==typeof(GH_Boolean);
        }
        /// <summary>
        /// True when a target input socket can receive a quick-created
        /// Expression's numeric result. VariantType outputs need this explicit
        /// twin rule instead of the ordinary Fit pair (text and geometry inputs
        /// are rejected).
        /// </summary>
        internal static bool CanAcceptExpression(IGH_Param input)
        {
            if(input==null)return false;
            if(IsVariantSocketType(input.Type))return true;
            var to=Role(input.Name,input.TypeName,input.Type);
            if(to==typeof(GH_String))return false;
            if(DataContainer(to))return true;
            if(to==typeof(GH_Number) || to==typeof(GH_Integer) || to==typeof(GH_Boolean))return true;
            return Fit(typeof(GH_Number),to)>0;
        }
        /// <summary>
        /// Data-flow type fit used by smart connections: exact match 3, known
        /// strong families (numeric Integer/Number pairs, Boolean, curves,
        /// surfaces) 2, generic or host-accepted weak casts 1, incompatible 0.
        /// Numeric narrowing Number->Integer is in the strong numeric family so
        /// a numeric output prefers an Integer socket over a Domain/Interval
        /// cast that Grasshopper only accepts as a generic conversion.
        /// </summary>
        // Always compare in data-flow order, even when dragging from an input.
        internal static int Fit(Type output,Type input)
        {
            if(output==null || input==null || output==typeof(IGH_Goo))return 0;
            if(output==input)return 3;
            // Numeric family: Integer->Number widening and Number->Integer
            // narrowing share the strong tier; GH_Convert accepts the
            // narrowing cast, so preferring the numeric socket (for example
            // Count over Domain on Divide Domain) is the host-safe general rule.
            if(output==typeof(GH_Integer) && input==typeof(GH_Number))return 2;
            if(output==typeof(GH_Number) && input==typeof(GH_Integer))return 2;
            if(output==typeof(GH_Boolean) && input==typeof(GH_Integer))return 2;
            if(output==typeof(GH_Surface) && input==typeof(GH_Brep))return 2;
            // GH can cast a single-face Brep. A multi-face Brep may still need deconstruction.
            if(output==typeof(GH_Brep) && input==typeof(GH_Surface))return 2;
            if(output==typeof(GH_Colour) && input==typeof(GH_Material))return 2;
            if(input==typeof(IGH_Goo))return 1;
            if(input==typeof(GH_Curve) && CurvePrimitive(output))return 2;
            if(input==typeof(IGH_GeometricGoo) && typeof(IGH_GeometricGoo).IsAssignableFrom(output))return 1;
            // Host-accepted casts score as the weakest positive fit so they are
            // chosen only when unique or socket-name matched, and never beat
            // exact, widening or family matches.
            if(HostCast(output,input))return 1;
            return 0;
        }
        // For a loose port, use only a recognized type or full socket name.
        internal static Type Role(string name,string typeName,Type fallback){
            if(fallback!=typeof(IGH_Goo) && fallback!=typeof(IGH_GeometricGoo))return fallback;
            foreach(var text in new[]{typeName,name}){
                switch((text??"").Trim().ToLowerInvariant()){
                    case "mesh":case "meshes":return typeof(GH_Mesh);
                    case "plane":case "planes":return typeof(GH_Plane);
                    case "rectangle":return typeof(GH_Rectangle);
                    case "curve":case "curves":return typeof(GH_Curve);
                    case "surface":case "surfaces":return typeof(GH_Surface);
                    case "brep":case "breps":return typeof(GH_Brep);
                    case "color":case "colour":return typeof(GH_Colour);
                    case "material":case "shader":return typeof(GH_Material);
                }
            }
            return fallback;
        }
        static int PortScore(Type from,IGH_Param input){
            var to=Role(input.Name,input.TypeName,input.Type);
            int score=to!=typeof(IGH_Goo) && to!=typeof(IGH_GeometricGoo) && to.IsAssignableFrom(from)
                ?3:Fit(from,to);
            // Custom data sinks can implement IGH_Goo without deriving from
            // Param_GenericObject. Their declared contract still accepts data.
            if(DataContainer(input.Type) && score==0)return 1;
            return score;
        }
        static IGH_Param Match(IGH_DocumentObject obj,IGH_Param source,bool reverse,bool freeOnly)
            =>MatchPorts(obj,source,reverse,freeOnly,reverse?null:OutputType(source),out _);
        static bool DataContainer(Type t)=>t==typeof(IGH_Goo) || t==typeof(GH_ObjectWrapper);
        static bool GeometryType(Type t)=>typeof(IGH_GeometricGoo).IsAssignableFrom(t);
        // Only relax matching for the user's explicit single-component choice.
        // Keep this separate from ranking, learning and the saved-group path.
        static int SmartScore(Type declared,Type other,Type output,IGH_Param input,int fit){
            bool geometry=declared==typeof(IGH_GeometricGoo);
            bool data=DataContainer(declared);
            if(fit>=2 && !Broad(output))return fit*10;
            if(geometry && GeometryType(other))return 9;
            if(fit>0)return 8;
            if(geometry && DataContainer(other))return 7;
            if(data || geometry)return 1;
            // A typed input dragged backwards may be supplied by a newly
            // created, still-empty container. Never relax two concrete types.
            if(DataContainer(output) && Broad(output))return 2;
            if(output==typeof(IGH_GeometricGoo) && GeometryType(input.Type))return 3;
            return 0;
        }
        static IGH_Param MatchPorts(IGH_DocumentObject obj,IGH_Param source,bool reverse,bool freeOnly,Type from,out bool fallback)
        {
            fallback=false;
            if(reverse && source.SourceCount!=0)return null;
            if(obj is IGH_Param && obj.Attributes!=null &&
                !(reverse?obj.Attributes.HasOutputGrip:obj.Attributes.HasInputGrip))return null;
            bool smart=!freeOnly && Preferences.Current.SmartConnections;
            var ports=new List<IGH_Param>();
            int best=0;
            foreach(var candidate in Ports(obj,reverse)){
                if(!reverse && candidate.SourceCount!=0)continue;
                if(freeOnly && reverse && candidate.Recipients.Count!=0)continue;
                var output=reverse?OutputType(candidate):from;
                var input=reverse?source:candidate;
                int fit=PortScore(output,input);
                int score=smart?SmartScore(source.Type,reverse?output:input.Type,output,input,fit):fit;
                // Preserve the existing fallback for groups with no saved boundary.
                if(score==0 || score<best || (freeOnly && score<3))continue;
                if(score>best){ports.Clear();best=score;}
                ports.Add(candidate);
            }
            int choice=Search.Choose(source.Name,ports.Select(x=>x.Name).ToArray(),
                !reverse && (source is Grasshopper.Kernel.Parameters.Param_Curve ||
                    from==typeof(GH_Curve) || CurvePrimitive(from)));
            // A single best candidate at the weakest positive tier (host-accepted
            // cast, for example Circle CNR C dragged to XY Plane, or the generic
            // fallback) is the obvious choice. Ties at this tier still require a
            // socket-name match so a guess is never wired silently.
            if(choice<0 && !freeOnly && ports.Count==1 && best>=8)choice=0;
            // A typed tie on a new component (A/B, Start/End, etc.) is
            // resolved by port order. Never guess a saved group's boundary.
            if(choice<0 && !freeOnly && ports.Count>0 &&
                ((!reverse && (best>=(smart?20:2) || ports.All(x=>DataContainer(x.Type)))) ||
                 (smart && (DataContainer(source.Type)||source.Type==typeof(IGH_GeometricGoo)))))choice=0;
            fallback=choice>=0 && smart && best<10;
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
        static IGH_DocumentObject CreateQuick(QuickCreate recipe){
            if(recipe.Kind=="Panel")
                return new Grasshopper.Kernel.Special.GH_Panel();
            if(recipe.Kind=="Number Slider"){
                var slider=new Grasshopper.Kernel.Special.GH_NumberSlider();
                var n=recipe.Numbers;
                if(n.Length==1)slider.SetInitCode(recipe.Code);
                else {
                    var control=slider.Slider;
                    control.Type=recipe.Precision==0?Grasshopper.GUI.Base.GH_SliderAccuracy.Integer:
                        Grasshopper.GUI.Base.GH_SliderAccuracy.Float;
                    control.DecimalPlaces=recipe.Precision;
                    var min=n[0];var max=n[n.Length-1];
                    if(min>=control.Maximum)control.Maximum=max;
                    control.Minimum=min;control.Maximum=max;
                    slider.SetSliderValue(n.Length==3?n[1]:min);
                }
                return slider;
            }
            if(recipe.Kind!="Expression")return null;
            var server=Instances.ComponentServer;
            var proxy=server.ObjectProxies.FirstOrDefault(x=>!x.Obsolete &&
                x.Desc?.Name=="Expression" && x.Type?.FullName=="MathComponents.ExpressionComponents.Component_Expression");
            if(proxy==null)return null;
            var expr=server.EmitObject(proxy.Guid) as IGH_Component;
            if(expr==null || expr.Params.Input.Count==0)return null;
            // Configure only the native expression component on intentional placement.
            while(expr.Params.Input.Count>1)
                if(!expr.Params.UnregisterInputParameter(expr.Params.Input.Last()))return null;
            expr.Params.Input[0].NickName=recipe.Variable;
            expr.Params.OnParametersChanged();
            var property=expr.GetType().GetProperty("Expression");
            if(property==null || !property.CanWrite || property.PropertyType!=typeof(string))return null;
            property.SetValue(expr,recipe.Code);
            return expr;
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
                // Creating or adding a component can expire upstream solution data.
                var from=source==null || reverse?null:OutputType(source);
                var obj=entry.Recipe==null?Instances.ComponentServer.EmitObject(entry.Id):CreateQuick(entry.Recipe);
                if(obj==null){
                    MessageBox.Show(entry.Name+" is unavailable. Check that its library is installed.","WireSensei");
                    return;
                }
                obj.CreateAttributes();
                if(entry.Recipe?.Kind=="Panel" && obj is Grasshopper.Kernel.Special.GH_Panel quickPanel)
                    quickPanel.SetInitCode(entry.Recipe.Code);
                obj.Attributes.Pivot=pt;
                var slider=obj as Grasshopper.Kernel.Special.GH_NumberSlider;
                bool integerInput=reverse && source!=null && (source.Type==typeof(GH_Integer) ||
                    source is Grasshopper.Kernel.Parameters.Param_Integer);
                bool numericInput=reverse && AcceptsNumericQuick(source);
                bool textInput=reverse && source!=null && (source.Type==typeof(GH_String) ||
                    source is Grasshopper.Kernel.Parameters.Param_String ||
                    Role(source.Name,source.TypeName,source.Type)==typeof(GH_String));
                bool genericInput=reverse && source!=null && (source.Type==typeof(IGH_Goo) ||
                    source.Type==typeof(GH_ObjectWrapper));
                bool textRecipe=entry.Recipe?.Kind=="Panel" && entry.Recipe.PanelStyle=="Text";
                bool numericSlider=numericInput && slider!=null;
                if(numericSlider){
                    if(integerInput){
                        // An integer socket must get an integral slider even
                        // when the typed recipe had decimal endpoints/precision.
                        var control=slider.Slider;
                        control.Type=Grasshopper.GUI.Base.GH_SliderAccuracy.Integer;
                        control.DecimalPlaces=0;
                        var nums=entry.Recipe?.Numbers;
                        if(nums!=null && nums.Length>0){
                            decimal lo,hi,cur;
                            if(nums.Length==1){cur=Math.Round(nums[0]);lo=cur-10m;hi=cur+10m;}
                            else{
                                lo=Math.Round(nums[0]);hi=Math.Round(nums[nums.Length-1]);
                                cur=nums.Length==3?Math.Round(nums[1]):lo;
                                if(hi<=lo)hi=lo+1m;
                                if(cur<lo)cur=lo;if(cur>hi)cur=hi;
                            }
                            control.Maximum=hi;control.Minimum=lo;slider.SetSliderValue(cur);
                        }
                    }
                    // Keep the output on the drop side so a short drag cannot hide the wire.
                    obj.Attributes.PerformLayout();
                    var grip=obj.Attributes.OutputGrip;
                    var pivot=obj.Attributes.Pivot;
                    obj.Attributes.Pivot=new PointF(pivot.X+pt.X-grip.X,pivot.Y+pt.Y-grip.Y);
                    obj.Attributes.ExpireLayout();
                }
                // Some components rebuild their parameters in AddedToDocument.
                // Match against the ports that actually ended up on the canvas.
                if(!doc.AddObject(obj,false)) return;
                IGH_Param port=null;
                bool fallback=false;
                bool occupied=reverse && source!=null && source.SourceCount!=0;
                // Smart connections off behaves like GH2: ordinary component
                // placement picks no automatic socket, while an explicit reverse
                // quick control (slider/panel/expression) still connects to the
                // socket the user dragged from. Saved groups keep their own
                // recorded boundary wiring in PlaceGroup.
                bool smart=Preferences.Current.SmartConnections;
                bool smartBlocked=false;
                try {
                    if(source!=null && !occupied){
                        if(numericSlider)port=slider;
                        else if(obj is Grasshopper.Kernel.Special.GH_Panel panel &&
                            (!reverse || (entry.Recipe!=null &&
                                ((entry.Recipe.CanSupplyNumber(integerInput) && (numericInput || genericInput)) ||
                                 (textRecipe && (textInput || genericInput))))))port=panel;
                        else if(entry.Recipe?.Kind=="Expression"){
                            if(!reverse){
                                // Forward Expression placement follows Smart
                                // connections; its VariantType input accepts
                                // numeric/toggle/generic outputs only.
                                if(smart){
                                    bool numericSource=CanFeedExpression(from) ||
                                        (source is Grasshopper.Kernel.Special.GH_Panel feedPanel && PanelSuppliesNumber(feedPanel));
                                    if(numericSource && obj is IGH_Component fexpr &&
                                        fexpr.Params.Input.Count>0 && fexpr.Params.Input[0].SourceCount==0)
                                        port=fexpr.Params.Input[0];
                                }else smartBlocked=true;
                            }else{
                                // Reverse-created Expression is an explicit quick
                                // control, so it may connect to a numeric or
                                // generic target input even when Smart is off.
                                if(CanAcceptExpression(source) && obj is IGH_Component rexpr && rexpr.Params.Output.Count>0)
                                    port=rexpr.Params.Output[0];
                            }
                        }
                        else if(smart)port=MatchPorts(obj,source,reverse,false,from,out fallback);
                        else smartBlocked=true;
                        if(port!=null){
                            var input=reverse?source:port;
                            var output=reverse?port:source;
                            input.AddSource(output);
                            Watch(doc,output,input);
                            input.ExpireSolution(false);
                        }
                    }
                }catch(Exception ex){Report(ex);}
                // Capture the complete placement including its incoming or outgoing wire.
                doc.UndoUtil.RecordAddObjectEvent("WireSensei placement",obj);
                doc.NewSolution(false);
                if(source!=null){
                    string result=occupied?"existing source preserved":
                        port==null?(smartBlocked?"smart connections off":"no unique compatible socket"):
                        (reverse?source:port).Sources.Contains(reverse?port:source)?"connected":"connection not retained";
                    string target=obj.Name+(port==null?"":" / "+port.Name+" ("+port.TypeName+")");
                    string start=source.Name+" ("+source.TypeName+")";
                    Options.LastTiming+="\n"+(reverse?target+" \u2192 "+start:start+" \u2192 "+target)+": "+result;
                    if(fallback)Options.LastTiming+=" (Smart connections fallback)";
                    if(!reverse)Options.LastTiming+="\nSource type: "+source.Type.Name+" \u2192 "+from?.Name+
                        " \u00b7 items after solve: "+source.VolatileDataCount;
                    if(port==null && !occupied && !smartBlocked)Options.LastTiming+="\nAvailable sockets: "+
                        string.Join(", ",Ports(obj,reverse).Select(x=>x.Name+" ("+x.Type.Name+")"));
                }
                canvas.Refresh();
            } catch(Exception ex) { Report(ex); }
        }
        static void Report(Exception ex) => Rhino.RhinoApp.WriteLine("WireSensei: "+ex.Message);
    }
}

