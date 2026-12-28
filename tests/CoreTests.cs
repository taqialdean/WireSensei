// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Linq;
using WireSensei;

// This file must compile with Core alone, without either Grasshopper SDK.
static class CoreTests
{
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        checks++;
    }

    static void Main(){
        var owner=new Entry{Id=Guid.NewGuid(),Name="Source"};
        var a=new Entry{Id=Guid.NewGuid(),Name="First target",Nick="AA"};
        var b=new Entry{Id=Guid.NewGuid(),Name="Other target",Category="Third party"};
        var catalog=new List<Entry>{b,owner,a};
        var pt=Context.ByAlias("pt");
        var first=new RankingJob{
            Catalog=catalog.ToList(),
            RegisterRules=rules=>{
                rules.Add(owner.Id,0,"pt",a.Id,Guid.NewGuid());
                rules.Add(owner.Id,0,"-pt",b.Id);
            }
        };
        first.Run();
        if(first.Error!=null)throw first.Error;
        var left=first.Result;
        var right=new ResultCache(catalog,r=>r.Add(owner.Id,0,"pt",b.Id));
        var empty=new ResultCache(catalog,null);
        Check(left.Tips(owner.Id,0,pt,false).Single()==a,"Installed targets");
        Check(left.Tips(owner.Id,0,pt,true).Single()==b,"Reverse direction");
        Check(left.Tips(owner.Id,1,pt,false)==null,"Socket isolation");
        Check(right.Tips(owner.Id,0,pt,false).Single()==b,"Independent host rules");
        Check(empty.Tips(owner.Id,0,pt,false)==null,"No implicit host IDs");
        Check(Search.Find(empty.Start,"AA").Single()==a,"Alias");
        Check(Search.Find(empty.Get(pt,false),"other target").Single()==b,"Unrestricted search");
        // Host-supplied terms allow multiple aliases and operator symbols per entry.
        var multiplied=new Entry{Id=Guid.NewGuid(),Name="Multiply",Terms=new[]{"*","\u00D7"}};
        var termCatalog=new List<Entry>{multiplied};
        Check(Search.Find(termCatalog,"*").Single()==multiplied,"Symbol alias");
        Check(Search.Find(termCatalog,"\u00D7").Single()==multiplied,"Unicode symbol alias");
        // Shared query grammar strips a leading @context token and keeps the rest.
        var syntax=QueryGrammar.Parse("@cr divide by count");
        Check(syntax.Context=="cr" && syntax.Text=="divide by count","Query context parse");
        var contextOnly=QueryGrammar.Parse("@pt");
        Check(contextOnly.Context=="pt" && contextOnly.Text=="","Context-only query");
        var filtered=Search.Find(termCatalog,"@cr mul",alias=>alias=="cr"?termCatalog:Enumerable.Empty<Entry>()).ToList();
        Check(filtered.Count==1 && filtered[0]==multiplied,"Shared context filter");
        Check(!Search.Find(termCatalog,"@zz mul",alias=>null).Any(),"Unknown context empty");
        Check(QuickCreate.Parse("//99").CanSupplyNumber(true),"Panel recipe");
        Check(QuickCreate.Parse("0.5<5<5.000").Precision==3,"Slider precision");
        var learned=empty.Fork();
        learned.ApplyLearning(new List<LearnedTip>{new LearnedTip{Owner=owner.Id,Port=0,Target=b.Id,Files=10}});
        Check(learned.Tips(owner.Id,0,pt,false).First()==b,"Profile ranking");
        Check(empty.Tips(owner.Id,0,pt,false)==null,"Snapshot isolation");
        Check(learned.Tips(owner.Id,0,pt,false,false)==null,"Disabled learning");
        Check(PopupMotion.OpeningAlpha(255,0)==191 && PopupMotion.OpeningAlpha(112,1)==112,"Opacity");
        // Host-neutral interface style tokens shared by menus, options and palettes.
        Check(UiStyle.ClampLayout(9)==2 && UiStyle.ClampLayout(-1)==0,"Layout clamp");
        Check(UiStyle.ClampDesign(9)==2 && UiStyle.ClampAccent(99)==6,"Design and accent clamp");
        Check(UiStyle.LayoutNames.Length==3 && UiStyle.DesignNames.Length==3 && UiStyle.AccentNames.Length==7,"Style choice counts");
        Check(UiStyle.FollowsGrasshopper(0) && UiStyle.AccentColor(0)==unchecked((int)0xFFF59F00),"Follow GH2 accent default");
        Check(UiStyle.AccentColor(UiStyle.AccentBlue)==unchecked((int)0xFF2F6FED),"Accent color lookup");
        Check(UiStyle.LayoutNames[0]=="Preview & description" && UiStyle.LayoutNames[2]=="No sidebar","Layout names");
        Check(UiStyle.ListWidth==280 && UiStyle.NativePreviewWidth==224 && UiStyle.CompactSidebarWidth==176 && UiStyle.SidebarWidth==224,"Preview layout widths");
        Check(UiStyle.GhListHeight==326 && UiStyle.PreviewCardHeight==236 && UiStyle.CompactPreviewHeight==100 && UiStyle.CardHeight==372,"Compact native Grasshopper list and preview heights");
        Check(UiStyle.Blend(unchecked((int)0xFF000000),unchecked((int)0xFFFFFFFF),0.5)==unchecked((int)0xFF808080),"Accent blend midpoint");
        Check(UiStyle.Blend(unchecked((int)0xFF112233),unchecked((int)0xFF445566),0)==unchecked((int)0xFF112233),"Accent blend zero");
        Check(UiStyle.VersionLabel(new Version(0,3,0,0))=="0.3.0","Combined 0.3.0 version label");
        Check(UiStyle.VersionLabel(new Version(0,3,0,1))=="0.3.0.1","Revision version label kept");
        Console.WriteLine(checks+" shared core checks passed without host references");
    }
}
