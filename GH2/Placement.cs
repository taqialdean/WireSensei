// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Linq;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Grasshopper2.UI.Canvas;
using Grasshopper2.Undo;
using Grasshopper2.Undo.Actions;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Adds a selected catalog object and, when one compatible free socket is
    /// clear, wires it to the socket that started the drag.
    /// </summary>
    internal static class Placement
    {
        /// <summary>
        /// Readable socket type for the popup scope line. Uses the native
        /// contract's declared type, or its cleaned parameter class name for
        /// generic and untyped sockets.
        /// </summary>
        internal static string TypeName(IParameter port)
        {
            return port==null?"Data":SocketContract.From(port).DisplayName;
        }

        /// <summary>
        /// Returns the socket that the native connection policy would wire, or
        /// null when the object should be placed without a wire. Placement.Add
        /// uses the full decision directly so it can report the reason.
        /// </summary>
        static IParameter Choose(IDocumentObject item,IParameter origin,bool reverse)
        {
            return ConnectionPolicy.Choose(item,origin,reverse).Chosen;
        }

        internal static void Add(Canvas canvas,IParameter origin,bool reverse,PointF at,Entry entry)
        {
            // Saved groups restore their native clipboard bytes (settings and
            // internal wires), translate to the drop point and reconnect the
            // recorded external boundary wires in one undo record.
            // Quick-created objects (Number Slider, Panel, Expression) are built
            // from the shared QuickCreate recipe instead of a catalog proxy.
            if(entry!=null && entry.Recipe!=null){
                if(canvas.Document==null)throw new InvalidOperationException("No active GH2 document.");
                QuickPlacement.Add(canvas,origin,reverse,at,entry);
                return;
            }
            if(entry!=null && entry.Group!=null){
                if(canvas.Document==null)throw new InvalidOperationException("No active GH2 document.");
                if(!Gh2Groups.PlaceGroup(canvas,origin,reverse,at,entry.Group,out string report))return;
                canvas.Invalidate();
                if(!string.IsNullOrEmpty(report))WirePlugin.Report(report);
                return;
            }
            var doc=canvas.Document;
            var proxy=ObjectProxies.FindById(entry.Id);
            var item=Catalog.Visible(proxy)?proxy.Emit(null):null;
            if(item==null)throw new InvalidOperationException("Component unavailable.");
            // Respect the GH2 smart-connections option: when disabled the
            // component is still placed, but no automatic wire is chosen.
            // A shortcut search has no origin socket, so it always places alone.
            var decision=origin==null
                ? ConnectionPolicy.NoWire("placed from the search shortcut")
                : Gh2Preferences.Current.SmartConnections
                    ? ConnectionPolicy.Choose(item,origin,reverse)
                    : ConnectionPolicy.NoWire("smart connections are off");
            var other=decision.Chosen;
            var source=reverse?other:origin;
            var target=reverse?origin:other;
            var actions=new ActionList();
            if(!doc.Objects.Add(item,at))throw new InvalidOperationException("GH2 declined placement.");
            bool linked=false;
            try{
                actions.Add(new CreateObjectAction(item));
                if(other!=null && target.Inputs.Count==0 && (canvas.AllowedActions.MakeWireFilter?.Invoke((source,target))??true))
                    linked=Connections.Connect(source,target,actions);
                doc.Undo.Do(new VerbNoun("Create",entry.Name),actions);
                // Confirmed automatic placements follow the same optional
                // two-second continuous-learning path as native wire drags.
                if(linked)Gh2Learning.Watch(doc,source,target);
            }catch{
                if(linked)Connections.Disconnect(source,target,new ActionList());
                doc.Objects.Remove(item);
                throw;
            }
            if(!linked){
                var reason=decision.Chosen!=null
                    ? "Host did not allow the wire to "+decision.Chosen.Nomen.Name+"."
                    : decision.Summary;
                WirePlugin.Report(entry.Name+" placed without a wire. "+reason);
            }
            WirePlugin.LastTiming+="\n"+entry.Name+(linked?" connected to "+target.Nomen.Name:" placed without a wire"+
                (decision.Chosen==null&&!string.IsNullOrEmpty(decision.Summary)?" ("+decision.Summary+")":""));
            item.Expire();
            if(linked)target.Expire();
            canvas.Invalidate();
        }
    }
}
