// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Linq;
using GH_IO.Serialization;
using Grasshopper.Kernel;

namespace WireSensei
{
    internal static class GroupTemplate
    {
        internal static IEnumerable<IGH_Param> Ports(IGH_DocumentObject obj,bool output)
        {
            if(obj is IGH_Component c) return output ? c.Params.Output : c.Params.Input;
            if(obj is IGH_Param p) return new[]{p};
            return Enumerable.Empty<IGH_Param>();
        }

        internal static Collection Capture(List<IGH_DocumentObject> objects)
        {
            var group=new Collection();
            var outputs=new Dictionary<IGH_Param,Tuple<int,int>>();
            var inputs=new HashSet<IGH_Param>();
            var external=new Dictionary<IGH_Param,int>();
            for(int i=0;i<objects.Count;i++){
                var obj=objects[i];
                var archive=new GH_Archive();
                if(!archive.AppendObject(obj,"Member"))
                    throw new InvalidOperationException("Grasshopper could not save "+obj.Name);
                var bytes=archive.Serialize_Binary();
                if(bytes==null || bytes.Length==0) throw new InvalidOperationException("Empty archive for "+obj.Name);
                group.States.Add(new MemberState{Component=obj.ComponentGuid,Archive=bytes});
                group.Members.Add(obj.ComponentGuid);
                group.Positions.Add(obj.Attributes.Pivot);
                int port=0;
                foreach(var output in Ports(obj,true))outputs[output]=Tuple.Create(i,port++);
                foreach(var input in Ports(obj,false))inputs.Add(input);
            }
            for(int i=0;i<objects.Count;i++){
                int port=0;
                foreach(var input in Ports(objects[i],false)){
                    int order=0;
                    foreach(var source in input.Sources){
                        if(outputs.TryGetValue(source,out var from)){
                            group.Wires.Add(new GroupWire{From=from.Item1,Output=from.Item2,
                                To=i,Input=port,Order=order});
                        }else{
                            if(!external.ContainsKey(source))external.Add(source,external.Count);
                            group.Boundaries.Add(new GroupEndpoint{Member=i,Port=port,
                                Feed=external[source],Order=order});
                        }
                        order++;
                    }
                    port++;
                }
            }
            int exit=0;
            foreach(var pair in outputs)
                if(pair.Key.Recipients.Any(r=>!inputs.Contains(r)))
                    group.Boundaries.Add(new GroupEndpoint{Outgoing=true,Member=pair.Value.Item1,
                        Port=pair.Value.Item2,Feed=exit++});
            return group;
        }

        internal static void Restore(IGH_DocumentObject obj,Collection group,int index)
        {
            obj.CreateAttributes();
            if(group.States.Count==0)return; // pre-0.2.7 groups
            if(group.States.Count!=group.Members.Count)
                throw new InvalidOperationException("Incomplete group snapshot. Reassign the group.");
            var state=group.States[index];
            var archive=new GH_Archive();
            if(state.Component!=obj.ComponentGuid || state.Archive==null ||
                !archive.Deserialize_Binary(state.Archive) || !archive.ExtractObject(obj,"Member"))
                throw new InvalidOperationException("Cannot restore saved settings for "+obj.Name);
            // Read can recreate dynamic parameters and retains the original instance IDs.
            // Detach unresolved references before anything enters the destination document.
            obj.NewInstanceGuid();
            foreach(var port in Ports(obj,false).Concat(Ports(obj,true)).Distinct()){
                port.ClearProxySources();
                if(port.SourceCount!=0)port.RemoveAllSources();
                if(!ReferenceEquals(obj,port))port.NewInstanceGuid();
            }
            if(obj.Attributes==null)obj.CreateAttributes();
            obj.Attributes.Selected=false;
            obj.Attributes.ExpireLayout();
        }

        internal static IGH_Param Endpoint(IList<IGH_DocumentObject> objects,GroupEndpoint end)
            =>Ports(objects[end.Member],end.Outgoing).ElementAt(end.Port);

        internal static List<Tuple<IGH_Param,IGH_Param>> Connections(Collection group,
            IList<IGH_DocumentObject> objects,IGH_Param source,bool reverse,int feed)
        {
            var ordered=new List<Tuple<int,IGH_Param,IGH_Param>>();
            foreach(var w in group.Wires)
                ordered.Add(Tuple.Create(w.Order,Ports(objects[w.To],false).ElementAt(w.Input),
                    Ports(objects[w.From],true).ElementAt(w.Output)));
            foreach(var end in group.Boundaries.Where(e=>e.Outgoing==reverse && e.Feed==feed)){
                var port=Endpoint(objects,end);
                ordered.Add(reverse?Tuple.Create(0,source,port):Tuple.Create(end.Order,port,source));
            }
            return ordered.OrderBy(t=>t.Item1).Select(t=>Tuple.Create(t.Item2,t.Item3)).ToList();
        }
    }
}
