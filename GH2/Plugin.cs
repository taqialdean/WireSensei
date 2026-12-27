// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Grasshopper2.Framework;
using Grasshopper2.Doc;
using Grasshopper2.UI;
using Grasshopper2.UI.Canvas;
using Grasshopper2.UI.Flex;
using Grasshopper2.Parameters;
using Eto.Forms;
using Eto.Drawing;

[assembly: Guid("f352d48e-1bb5-4922-9c55-3d63e1fc92a2")]
[assembly: AssemblyTitle("WireSensei GH2")]
[assembly: AssemblyCompany("Taqieddin")]
[assembly: AssemblyDescription("WireSensei wire search for Grasshopper 2 • preview")]
[assembly: AssemblyVersion("0.3.0.0")]

namespace WireSensei.GH2
{
    /// <summary>
    /// Grasshopper 2 plugin entry point. It waits for the GH2 editor to exist
    /// and attaches one <see cref="Listener"/> to the active editor canvas.
    /// </summary>
    public sealed class WirePlugin : Plugin
    {
        /// <summary>Timer used to attach after startup and to notice editor switches.</summary>
        static UITimer watch;
        /// <summary>Listener currently attached to the visible GH2 canvas, if any.</summary>
        static Listener active;

        /// <summary>
        /// Called by GH2 when the plugin loads. Attachment starts on the next
        /// dispatcher turn so the editor exists, with the timer as a fallback.
        /// </summary>
        public override void OnLoaded()
        {
            Application.Instance.AsyncInvoke(() => {
                if(watch!=null)return;
                watch=new UITimer{Interval=.35};
                watch.Elapsed+=(s,e)=>Refresh();
                watch.Start();
                // Attach now if GH2 is ready. A busy editor can delay the first timer tick.
                Refresh();
            });
        }

        /// <summary>
        /// Keeps the listener attached to the active editor canvas and refreshes
        /// the catalog when libraries are added or removed. A transient failure
        /// never stops the watch timer; identical errors are reported once.
        /// </summary>
        static string lastRefreshError;
        static void Refresh()
        {
            try{
                if(PluginServer.IsLoading)return;
                var editor=Editor.Instance;
                var canvas=editor!=null && editor.Visible ? editor.Canvas : null;
                if(active?.Canvas==canvas && (active==null || !active.Disposed)){
                    active?.RefreshCatalog();
                    lastRefreshError=null;
                    return;
                }
                active?.Dispose();
                active=null;
                if(canvas!=null)active=new Listener(editor,canvas);
                lastRefreshError=null;
            }catch(Exception ex){
                if(lastRefreshError!=ex.Message){
                    lastRefreshError=ex.Message;
                    Report("Attachment failed: "+ex);
                }
            }
        }

        /// <summary>Writes a diagnostic line to the Rhino command history.</summary>
        internal static void Report(string message)=>Rhino.RhinoApp.WriteLine("WireSensei GH2: "+message);

        /// <summary>Summary of the most recent popup opening and placement for the Last popup timing menu.</summary>
        internal static string LastTiming;
        /// <summary>Summary of the most recent suggestion order for the Inspect last ranking menu.</summary>
        internal static string LastRanking;
    }

    /// <summary>
    /// Observes the WPF preview events of the GH2 canvas. GH2 handles socket
    /// presses and releases natively before Eto raises its mouse events, so
    /// only the tunnelling preview events reliably see the whole drag.
    /// </summary>
    internal sealed class Listener : IDisposable
    {
        /// <summary>Canvas whose gestures this listener follows.</summary>
        internal readonly Canvas Canvas;
        readonly Editor editor;
        RankingJob job;
        int proxyCount;
        /// <summary>GH2 learning version used to build the current job.</summary>
        int learningVersion=-1;
        /// <summary>Statistical-ranking preference used to build the current job.</summary>
        bool statisticalRanking;
        volatile bool dirty;

        /// <summary>Marks the catalog dirty when GH2 libraries change.</summary>
        void Changed(object sender,PluginEventArgs args)=>dirty=true;

        /// <summary>
        /// Rebuilds the GH2 catalog on the shared ranking worker when the
        /// library list changed. Called on the GH2 UI thread.
        /// </summary>
        internal void RefreshCatalog()
        {
            bool statistical=Gh2Preferences.Current.StatisticalRanking;
            int version=Gh2Learning.Version;
            if(!dirty && job!=null && proxyCount==ObjectProxies.Count &&
               learningVersion==version && statisticalRanking==statistical)return;
            dirty=false;
            proxyCount=ObjectProxies.Count;
            learningVersion=version;
            statisticalRanking=statistical;
            var next=Catalog.Capture();
            job=next;
            RankingWorker.Submit(next.Run);
        }

        /// <summary>Native WPF element that receives the canvas mouse and key input.</summary>
        readonly object host;
        readonly PreviewHook downHook, releaseHook, keyHook;
        Palette popup;
        Drag pending;
        /// <summary>Gesture counter. Cancel and every new press invalidate older releases.</summary>
        int serial;
        /// <summary>Tick count of the first Tab press for the double-Tab search shortcut.</summary>
        int lastShortcutTab;
        /// <summary>WireSensei menu attached to this listener's editor.</summary>
        PluginMenu menu;
        bool disposed;

        /// <summary>True after <see cref="Dispose"/> removed every hook.</summary>
        internal bool Disposed=>disposed;

        /// <summary>
        /// State captured on mouse-down for one possible wire drag. A release
        /// is accepted only while this gesture is still current and the
        /// document, origin parameter and its wire peers are unchanged.
        /// </summary>
        sealed class Drag
        {
            internal IParameter Origin;
            internal bool Reverse;
            internal Document Document;
            internal PointF Start;
            internal Guid[] Peers;
            internal int Count;
            /// <summary>Elapsed time from socket press to the popup opening, for Last popup timing.</summary>
            internal System.Diagnostics.Stopwatch Clock;
            /// <summary>Instance IDs of the origin's current wires in drag direction.</summary>
            internal Guid[] Snapshot()=> (Reverse?Origin.Inputs:Origin.Outputs).ToArray();
        }

        /// <summary>Attaches to one GH2 editor and its active canvas.</summary>
        internal Listener(Editor editor,Canvas c)
        {
            this.editor=editor;
            Canvas=c;
            RefreshCatalog();

            // GH2 consumes mouse-down for wire interactions before Eto raises
            // Canvas.MouseDown, and consumes mouse-up before Eto raises
            // Canvas.MouseUp. Observing the WPF preview events (with
            // handledEventsToo enabled) sees the press before GH2 changes
            // state and the release before GH2 finishes the wire.
            host=c.ControlObject;
            downHook=PreviewHook.Attach(host,"PreviewMouseDown",Down);
            releaseHook=PreviewHook.Attach(host,"PreviewMouseUp",Release);
            keyHook=PreviewHook.Attach(host,"PreviewKeyDown",Key);
            if(downHook==null || releaseHook==null || keyHook==null){
                WirePlugin.Report("This preview requires a WPF canvas.");
                return;
            }
            c.LostFocus+=Cancel;
            c.DocumentChanged+=DocumentChanged;
            editor.Closed+=Closed;
            PluginServer.PluginLoaded+=Changed;
            PluginServer.PluginRemoved+=Changed;
            // Attach the GH2-only WireSensei menu while this editor is active.
            menu=PluginMenu.Attach(editor,OpenShortcutSearch);
            WirePlugin.Report("Ready • "+job.Catalog.Count+" catalog entries");
        }

        /// <summary>Disposes the listener when the GH2 editor closes.</summary>
        void Closed(object s,EventArgs e)=>Dispose();

        /// <summary>Closing or switching documents cancels any pending gesture.</summary>
        void DocumentChanged(object s,EventArgs e)
        {
            Cancel(s,e);
            popup?.Close();
        }

        /// <summary>Clears the pending drag, cancels any half-finished Tab chord and advances the gesture counter.</summary>
        void Cancel(object s,EventArgs e){serial++;pending=null;lastShortcutTab=0;}

        /// <summary>
        /// Handles WPF canvas key previews: Escape cancels a drag in progress,
        /// and the configured search shortcut (Tab, Tab by default) opens the
        /// popup without needing a wire drag. Matching keys are consumed so
        /// Grasshopper does not also act on them.
        /// </summary>
        void Key(object sender,EventArgs e)
        {
            try{
                var type=e.GetType();
                string key=type.GetProperty("Key")?.GetValue(e)?.ToString()??"";
                if(key=="Escape" && pending!=null){Cancel(null,null);return;}
                bool repeat=type.GetProperty("IsRepeat")?.GetValue(e) is bool r && r;
                int mods=0;
                var device=type.GetProperty("KeyboardDevice")?.GetValue(e);
                var modValue=device?.GetType().GetProperty("Modifiers")?.GetValue(device);
                if(modValue!=null)mods=Convert.ToInt32(modValue);
                // WPF ModifierKeys: Alt=1, Control=2, Shift=4, Windows=8.
                bool ctrl=(mods&2)!=0, shift=(mods&4)!=0, alt=(mods&1)!=0;
                if(TryShortcut(key,ctrl,shift,alt,repeat))
                    type.GetProperty("Handled")?.SetValue(e,true);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
        }

        /// <summary>
        /// Applies the configured search shortcut to one key preview. Returns
        /// true when the key belongs to the shortcut and should be swallowed.
        /// Double Tab measures the gap between two unmodified presses; fixed
        /// and custom combinations match a single key press. Returns false for
        /// every key while the popup, a drag or another canvas interaction owns
        /// the keyboard, so normal wiring and typing are never interrupted.
        /// </summary>
        internal bool TryShortcut(string key,bool ctrl,bool shift,bool alt,bool repeat)
        {
            var prefs=Gh2Preferences.Current;
            if(disposed || !prefs.Enabled || popup!=null || pending!=null ||
               IsWire(Canvas.FocusObject))return false;
            int mode=Gh2Shortcut.Clamp(prefs.Shortcut);
            if(mode==Gh2Shortcut.DoubleTab){
                bool plainTab=key=="Tab" && !ctrl && !shift && !alt;
                if(!plainTab){lastShortcutTab=0;return false;}
                if(repeat)return true;
                int now=Environment.TickCount;
                if(lastShortcutTab!=0 && unchecked((uint)(now-lastShortcutTab))<=Gh2Shortcut.DoubleTabWindowMs){
                    lastShortcutTab=0;
                    OpenShortcutSearch();
                    return true;
                }
                lastShortcutTab=now;
                return true;
            }
            lastShortcutTab=0;
            if(repeat)return false;
            if(!Gh2Shortcut.Matches(mode,prefs.CustomShortcut,key,ctrl,shift,alt))return false;
            OpenShortcutSearch();
            return true;
        }

        /// <summary>
        /// Opens component search from the shortcut with no wire origin. The
        /// popup anchors at the pointer when it is over the canvas, otherwise
        /// at the canvas center. Selecting a result places it without a wire;
        /// if no document exists yet, a new active document is created first.
        /// </summary>
        internal void OpenShortcutSearch()
        {
            try{
                if(disposed || popup!=null || !Gh2Preferences.Current.Enabled)return;
                if(!Canvas.Visible || Canvas.Width<1 || Canvas.Height<1)return;
                if(IsWire(Canvas.FocusObject))return;
                PointF screen=Mouse.Position;
                PointF control=Canvas.PointFromScreen(screen);
                if(!Inside(control)){
                    control=new PointF(Canvas.Width/2f,Canvas.Height/2f);
                    screen=Canvas.PointToScreen(control);
                }
                var opened=Canvas.Document;
                Action<Entry> commit=entry=>CommitShortcut(entry,opened,control);
                popup?.Close();
                var started=System.Diagnostics.Stopwatch.StartNew();
                var view=new Palette(job,null,false,commit);
                popup=view;
                view.Closed+=(s,e)=>{if(popup==view)popup=null;};
                view.Open(editor,screen);
                WirePlugin.LastTiming="Shortcut search opened in "+started.ElapsedMilliseconds+" ms; catalog "+job.Catalog.Count+" entries."
                    +(string.IsNullOrEmpty(Gh2Preferences.Current.CustomShortcut)?"":
                        " Shortcut "+Gh2Shortcut.Display(Gh2Preferences.Current.Shortcut,Gh2Preferences.Current.CustomShortcut)+".");
                WirePlugin.LastRanking=view.DescribeRanking();
            }catch(Exception ex){WirePlugin.Report("Shortcut search failed: "+ex.Message);}
        }

        /// <summary>
        /// Places the result chosen from the shortcut popup. A missing document
        /// is created through GH2's native new-active-document call; if the
        /// user switched documents while the popup was open, placement is
        /// cancelled instead of modifying the wrong file.
        /// </summary>
        void CommitShortcut(Entry entry,Document opened,PointF anchor)
        {
            try{
                if(disposed || !Gh2Preferences.Current.Enabled)return;
                var doc=Canvas.Document;
                if(doc==null){
                    doc=Document.NewActiveDocument();
                    if(doc==null)return;
                    if(Canvas.Document!=doc)Canvas.Document=doc;
                    doc=Canvas.Document;
                    if(doc==null)return;
                }else if(opened!=null && doc!=opened)return;
                var at=Content(anchor);
                Placement.Add(Canvas,null,false,at,entry);
            }catch(Exception ex){WirePlugin.Report("Shortcut placement failed: "+ex.Message);}
        }

        /// <summary>
        /// True while the user enabled WireSensei and the canvas may create
        /// wires and components.
        /// </summary>
        bool Enabled()=> Gh2Preferences.Current.Enabled && !disposed && Canvas.Document!=null &&
            Canvas.AllowedActions.AllowMakeObject && Canvas.AllowedActions.AllowMakeWire;

        /// <summary>Converts control-space coordinates to GH2 content coordinates.</summary>
        PointF Content(PointF p)=>Canvas.Map(p,CoordinateSystem.Control,CoordinateSystem.Content);

        /// <summary>Resolves the object or socket under a control-space point.</summary>
        SelectionResult PickAt(PointF p)=>Canvas.ResolvePick(Content(p),true,true,true,true,true);

        /// <summary>Reads the WPF mouse-button name from a preview event argument.</summary>
        static string ChangedButton(object e)=>e.GetType().GetProperty("ChangedButton")?.GetValue(e)?.ToString();

        /// <summary>Reads a WPF mouse preview event position in control coordinates.</summary>
        static PointF PositionOf(object e,object relativeTo)
        {
            var position=e.GetType().GetMethod("GetPosition").Invoke(e,new[]{relativeTo});
            return new PointF(Convert.ToSingle(position.GetType().GetProperty("X").GetValue(position)),
                              Convert.ToSingle(position.GetType().GetProperty("Y").GetValue(position)));
        }

        /// <summary>True when a point lies inside the canvas control.</summary>
        bool Inside(PointF p)=>p.X>=0 && p.Y>=0 && p.X<Canvas.Width && p.Y<Canvas.Height;

        /// <summary>
        /// True when a GH2 focus object belongs to a wire drag. GH2 pushes a
        /// WireInteraction or RewireInteraction while the user drags.
        /// </summary>
        static bool IsWire(object focus)
        {
            if(focus==null)return false;
            var name=focus.GetType().Name;
            return name=="WireInteraction" || name=="RewireInteraction";
        }

        /// <summary>
        /// Observes the press on an outlet or empty inlet. The origin is the
        /// same parameter GH2 will use for its own wire interaction.
        /// </summary>
        void Down(object sender,EventArgs e)
        {
            Cancel(null,null);
            try{
                if(disposed || !Enabled() || ChangedButton(e)!="Left" || Keyboard.Modifiers!=Keys.None)return;
                var p=PositionOf(e,host);
                if(!Inside(p))return;
                var pick=PickAt(p);
                bool reverse=pick.Kind==Pick.Inlet;
                if(!reverse && pick.Kind!=Pick.Outlet)return;
                var doc=Canvas.Document;
                var origin=doc.Objects.FindParameter(reverse?pick.InletUnderPick:pick.OutletUnderPick);
                if(origin==null || (reverse && origin.Inputs.Count!=0))return;
                // Snapshot the complete connection list so the release can tell
                // whether GH2 added or removed a wire during the drag.
                var drag=new Drag{Origin=origin,Document=doc,Start=p,Reverse=reverse,Count=doc.Objects.Count,
                    Clock=System.Diagnostics.Stopwatch.StartNew()};
                drag.Peers=drag.Snapshot();
                pending=drag;
            }catch(Exception ex){WirePlugin.Report(ex.Message);}
        }

        /// <summary>
        /// Observes the release before GH2 handles it. Right here GH2 still
        /// holds the WireInteraction on the focus stack, which proves that the
        /// press started a real wire drag. The document check is deferred until
        /// after GH2 has processed the release.
        /// </summary>
        void Release(object sender,EventArgs e)
        {
            var drag=pending;
            pending=null;
            if(drag==null || disposed)return;
            try{
                if(ChangedButton(e)!="Left" || Keyboard.Modifiers!=Keys.None)return;
                if(!IsWire(Canvas.FocusObject))return;
                var p=PositionOf(e,host);
                if(!Inside(p))return;
                float dx=p.X-drag.Start.X,dy=p.Y-drag.Start.Y;
                // Ignore clicks and tiny jitters; only a real drag opens search.
                if(dx*dx+dy*dy<36)return;
                int ticket=serial;
                var at=Content(p);
                // Let GH2 finish wiring and clear its interaction before the
                // popup checks the document and opens.
                Application.Instance.AsyncInvoke(()=>Finish(drag,ticket,at,p));
            }catch(Exception ex){WirePlugin.Report(ex.Message);}
        }

        /// <summary>
        /// Schedules genuinely new direct socket-to-socket wires created by
        /// GH2 itself for continuous learning. Called after GH2 handled the
        /// release and before the popup checks return early for native wiring.
        /// </summary>
        void RecordDirectWire(Drag drag)
        {
            try
            {
                if(drag==null || !Gh2Preferences.Current.ContinuousLearning || Canvas.Document!=drag.Document)return;
                var added=drag.Snapshot().Except(drag.Peers).ToArray();
                if(added.Length!=1)return;
                var peer=drag.Document.Objects.FindParameter(added[0]);
                if(peer==null)return;
                if(drag.Reverse)Gh2Learning.Watch(drag.Document,peer,drag.Origin);
                else Gh2Learning.Watch(drag.Document,drag.Origin,peer);
            }
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
        }

        /// <summary>
        /// Opens the search popup after GH2 handled the release, unless GH2
        /// connected a wire or the drop landed on an object, socket or wire.
        /// Direct wires are handed to continuous learning first.
        /// </summary>
        void Finish(Drag drag,int ticket,PointF at,PointF p)
        {
            try{
                if(disposed || ticket!=serial)return;
                RecordDirectWire(drag);
                if(!Enabled() || Canvas.Document!=drag.Document ||
                   IsWire(Canvas.FocusObject) ||
                   drag.Document.Objects.Count!=drag.Count ||
                   drag.Document.Objects.FindParameter(drag.Origin.InstanceId)!=drag.Origin ||
                   !drag.Peers.SequenceEqual(drag.Snapshot()) ||
                   PickAt(p).Kind!=Pick.None)return;
                popup?.Close();
                var view=new Palette(job,drag.Origin,drag.Reverse,entry=>{
                    // A placement is valid only while the same document, origin
                    // and wire list are still current.
                    if(disposed || !Enabled() || Canvas.Document!=drag.Document ||
                       drag.Document.Objects.FindParameter(drag.Origin.InstanceId)!=drag.Origin ||
                       !drag.Peers.SequenceEqual(drag.Snapshot()))return;
                    Placement.Add(Canvas,drag.Origin,drag.Reverse,at,entry);
                });
                popup=view;
                view.Closed+=(s,e)=>{if(popup==view)popup=null;};
                var openedAt=System.Diagnostics.Stopwatch.StartNew();
                view.Open(editor,Canvas.PointToScreen(p));
                WirePlugin.LastTiming="Popup opened after drag in "+(drag.Clock?.ElapsedMilliseconds??0)+" ms"
                    +" (+"+openedAt.ElapsedMilliseconds+" ms UI); catalog "+job.Catalog.Count+" entries; "
                    +(drag.Reverse?"into ":"from ")+(drag.Origin?.Nomen.Name??"socket")+".";
                WirePlugin.LastRanking=view.DescribeRanking();
            }catch(Exception ex){WirePlugin.Report(ex.Message);}
        }

        /// <summary>Removes every event hook and closes an open popup.</summary>
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            job.Cancelled=true;
            Cancel(null,null);
            popup?.Close();
            menu?.Dispose();
            menu=null;
            downHook?.Dispose();
            releaseHook?.Dispose();
            keyHook?.Dispose();
            if(!canvasHooked)return;
            Canvas.LostFocus-=Cancel;
            Canvas.DocumentChanged-=DocumentChanged;
            editor.Closed-=Closed;
            PluginServer.PluginLoaded-=Changed;
            PluginServer.PluginRemoved-=Changed;
        }

        /// <summary>
        /// True when the constructor reached the point where canvas events
        /// were subscribed. Preview hooks can fail on a non-WPF host.
        /// </summary>
        bool canvasHooked=>downHook!=null && releaseHook!=null && keyHook!=null;
    }

    /// <summary>
    /// Hooks one WPF preview event on the canvas host. When the host is a WPF
    /// UIElement it uses AddHandler(..., handledEventsToo: true) so preview
    /// handlers run even if another element already marked the event handled.
    /// Falls back to the ordinary CLR event when no routed event is found.
    /// </summary>
    internal sealed class PreviewHook : IDisposable
    {
        readonly object target;
        readonly EventInfo info;
        readonly Delegate handler;
        readonly object routedEvent;
        readonly MethodInfo removeRouted;
        bool disposed;

        /// <summary>Stores one attached preview subscription.</summary>
        PreviewHook(object target,EventInfo info,Delegate handler,object routedEvent,MethodInfo removeRouted)
        {
            this.target=target;this.info=info;this.handler=handler;
            this.routedEvent=routedEvent;this.removeRouted=removeRouted;
        }

        /// <summary>
        /// Subscribes <paramref name="callback"/> to a named WPF preview event.
        /// Returns null when the host has no such event.
        /// </summary>
        internal static PreviewHook Attach(object target,string eventName,EventHandler callback)
        {
            try{
                if(target==null)return null;
                var info=target.GetType().GetEvent(eventName);
                if(info==null)return null;
                // Bind by MethodInfo so a handler taking EventArgs can serve a
                // derived WPF event argument class such as MouseButtonEventArgs.
                var handler=Delegate.CreateDelegate(info.EventHandlerType,callback.Target,callback.Method);
                var add=default(MethodInfo);
                var remove=default(MethodInfo);
                var routed=FindRoutedEvent(target.GetType(),eventName+"Event");
                if(routed!=null){
                    foreach(var method in target.GetType().GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)){
                        var parameters=method.GetParameters();
                        if(method.Name=="AddHandler" && parameters.Length==3 &&
                           parameters[0].ParameterType.FullName=="System.Windows.RoutedEvent" &&
                           parameters[1].ParameterType==typeof(Delegate) && parameters[2].ParameterType==typeof(bool))
                            add=method;
                        else if(method.Name=="RemoveHandler" && parameters.Length==2 &&
                           parameters[0].ParameterType.FullName=="System.Windows.RoutedEvent" &&
                           parameters[1].ParameterType==typeof(Delegate))
                            remove=method;
                    }
                }
                if(add!=null && remove!=null){
                    try{
                        add.Invoke(target,new object[]{routed,handler,true});
                        return new PreviewHook(target,info,handler,routed,remove);
                    }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
                }
                // Non-WPF hosts and unusual controls still expose the CLR event.
                info.AddEventHandler(target,handler);
                return new PreviewHook(target,info,handler,null,null);
            }catch(Exception ex){
                WirePlugin.Report("Could not hook "+eventName+": "+ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Finds a WPF routed-event static field such as
        /// <c>PreviewMouseDownEvent</c> on the host type or a base type.
        /// </summary>
        static object FindRoutedEvent(Type type,string fieldName)
        {
            for(var current=type;current!=null;current=current.BaseType){
                var field=current.GetField(fieldName,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(field!=null)return field.GetValue(null);
            }
            return null;
        }

        /// <summary>Unsubscribes the preview handler exactly once.</summary>
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            try{
                if(removeRouted!=null)removeRouted.Invoke(target,new object[]{routedEvent,handler});
                else info.RemoveEventHandler(target,handler);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        }
    }
}
