// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using WireSensei;

public static class GroupSmoke
{
    static int checks;
    static void Check(bool success,string label){
        if(!success)throw new Exception(label);
        checks++;
    }
    static IGH_DocumentObject Make(Type t){
        var o=(IGH_DocumentObject)Activator.CreateInstance(t);
        o.CreateAttributes();
        return o;
    }
    public static string Run(Type loftType){
        checks=0;
        var loft=(IGH_Component)Make(loftType);
        var list=(GH_ValueList)Make(typeof(GH_ValueList));
        list.ListItems.Clear();
        list.ListItems.Add(new GH_ValueListItem("Normal","0"));
        list.ListItems.Add(new GH_ValueListItem("Other","1"));
        list.SelectItem(0);
        var source=(IGH_Param)Make(typeof(Param_Curve));
        var inside=(IGH_Param)Make(typeof(Param_Curve));
        var external=(IGH_Param)Make(typeof(Param_Curve));
        var sink=(IGH_Param)Make(typeof(Param_Brep));
        var second=(IGH_Param)Make(typeof(Param_Number));
        var slider=(GH_NumberSlider)Make(typeof(GH_NumberSlider));
        slider.Slider.Minimum=-10;
        slider.Slider.Maximum=50;
        slider.Slider.Value=17;
        loft.Params.Input[0].AddSource(source);
        loft.Params.Input[0].AddSource(inside);
        loft.Params.Input[0].AddSource(external);
        sink.AddSource(loft.Params.Output[0]);
        second.AddSource(list);
        inside.AddSource(source);
        var selection=new List<IGH_DocumentObject>{loft,list,inside,second,slider};
        var group=GroupTemplate.Capture(selection);
        Check(group.States.Count==5,"State count");
        Check(group.Boundaries.Count==4,"Crossing wires");
        Check(group.Wires.Count==2,"Internal wires");
        Check(loft.Params.Input[0].SourceCount==3,"Capture changed original");
        list.SelectItem(1);
        list.ListItems[0].Name="Changed";
        slider.Slider.Value=5;
        var alternate=GroupTemplate.Capture(new List<IGH_DocumentObject>{list});
        list.SelectItem(0);
        var savedList=new GH_ValueList();
        GroupTemplate.Restore(savedList,alternate,0);
        Check(savedList.FirstSelectedItem.Name=="Other","Non-default list selection");
        var alternateSource=(IGH_Param)Make(typeof(Param_GenericObject));
        loft.Params.Input[1].AddSource(alternateSource);
        var optionsGroup=GroupTemplate.Capture(new List<IGH_DocumentObject>{loft});
        var optionPort=optionsGroup.Boundaries.Single(e=>!e.Outgoing && e.Port==1);
        var loftCopy=(IGH_Component)Activator.CreateInstance(loftType);
        GroupTemplate.Restore(loftCopy,optionsGroup,0);
        var alternateLinks=GroupTemplate.Connections(optionsGroup,new List<IGH_DocumentObject>{loftCopy},source,false,optionPort.Feed);
        Check(alternateLinks.Single().Item1==loftCopy.Params.Input[1],"Saved second socket wins over compatible first socket");
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{
            var prefs=new Preferences();
            group.Name="Snapshot";group.Alias="snap";
            prefs.Groups.Add(group);
            prefs.Save(file);
            group=Preferences.Load(file).Groups.Single();
        }finally{if(File.Exists(file))File.Delete(file);}
        var ids=new HashSet<Guid>();
        foreach(var o in selection)foreach(var x in All(o))ids.Add(x.InstanceGuid);
        foreach(var type in new[]{typeof(Param_Circle),typeof(Param_Surface)}){
            var copies=new List<IGH_DocumentObject>();
            foreach(var o in selection){
                var copy=(IGH_DocumentObject)Activator.CreateInstance(o.GetType());
                GroupTemplate.Restore(copy,group,copies.Count);
                foreach(var x in All(copy))Check(ids.Add(x.InstanceGuid),"Reused instance ID");
                foreach(var p in GroupTemplate.Ports(copy,false))Check(!p.HasProxySources && p.SourceCount==0,"Stale source");
                copies.Add(copy);
            }
            var restored=(GH_ValueList)copies[1];
            Check(restored.ListItems.Count==2,"List item count");
            Check(restored.FirstSelectedItem.Name=="Normal" && restored.FirstSelectedItem.Expression=="0","Normal = 0");
            Check(restored.ListItems[1].Name=="Other" && restored.ListItems[1].Expression=="1","Other = 1");
            Check(((GH_NumberSlider)copies[4]).Slider.Value==17,"Slider value");
            Check(((GH_NumberSlider)copies[4]).Slider.Minimum==-10 && ((GH_NumberSlider)copies[4]).Slider.Maximum==50,"Slider bounds");
            var replacement=(IGH_Param)Make(type);
            var target=(IGH_Component)copies[0];
            var links=GroupTemplate.Connections(group,copies,replacement,false,0);
            foreach(var link in links)link.Item1.AddSource(link.Item2);
            Check(target.Params.Input[0].Sources.SequenceEqual(new[]{replacement,(IGH_Param)copies[2]}),"Loft Curves order");
            Check(target.Params.Input[1].SourceCount==0,"Loft Options untouched");
            Check(((IGH_Param)copies[2]).Sources.Single()==replacement,"Fan-out");
            Check(((IGH_Param)copies[3]).Sources.Single()==restored,"Value List wire");
            var exit=GroupTemplate.Connections(group,copies,sink,true,0);
            Check(exit.Any(x=>x.Item1==sink && x.Item2==target.Params.Output[0]),"Reverse output");
            var alt=GroupTemplate.Connections(group,copies,replacement,false,1);
            Check(alt.Last().Item1==target.Params.Input[0] && alt.Last().Item2==replacement,"Alternate saved feed");
        }
        return checks+" native Grasshopper group checks passed";
    }
    static IEnumerable<IGH_DocumentObject> All(IGH_DocumentObject o){
        yield return o;
        if(o is IGH_Component c)foreach(var p in c.Params.Input.Concat(c.Params.Output))yield return p;
    }
}
