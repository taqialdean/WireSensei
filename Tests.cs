// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using WireSensei;

class Tests
{
    static int count;
    static void Check(bool ok) { if (!ok) throw new Exception("Test failed " + (count+1)); count++; }
    static void CheckSuggestions(){
        // Build a synthetic catalog from all shipped IDs without loading any plugin.
        string source=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","GH1","SocketRules.cs");
        if(!System.IO.File.Exists(source))throw new System.IO.FileNotFoundException("Missing GH1 rule fixture",source);
        {
            var file=System.IO.File.ReadAllText(source);
            var ids=System.Text.RegularExpressions.Regex.Matches(file,@"var (\w+)=new Guid\(""([\da-f-]+)""\)")
                .Cast<System.Text.RegularExpressions.Match>().ToDictionary(m=>m.Groups[1].Value,
                m=>new Entry{Id=new Guid(m.Groups[2].Value),Name=m.Groups[1].Value});
            var all=new SocketSuggestions(ids.Values.ToList(),Gh1SocketRules.Register);
            var cases=System.Text.RegularExpressions.Regex.Matches(file,@"Add\((\w+),(\d+),""(-?)(\w+)"",([\w,]+)\);");
            Check(cases.Count>=142);
            foreach(System.Text.RegularExpressions.Match m in cases){
                var match=all.Get(ids[m.Groups[1].Value].Id,int.Parse(m.Groups[2].Value),
                    Context.ByAlias(m.Groups[4].Value),m.Groups[3].Value=="-");
                Check(match.Distinct().Select(e=>e.Name).SequenceEqual(m.Groups[5].Value.Split(',')));
            }
            Console.WriteLine(cases.Count+" socket rules resolved from synthetic catalog");
        }
        Entry E(string guid,string name)=>new Entry{Id=new Guid(guid),Name=name,Nick=name};
        var divide=E("2162e72e-72fc-4bf8-9459-d4d82fa8aa14","Divide Curve");
        var poly=E("71b5b089-500a-4ea6-81c5-2f960441a0e8","Renamed");
        var amplitude=E("6ec39468-dae7-4ffa-a766-f2ab22a2c62e","Amplitude");
        var shatter=E("2ad2a4d4-3de1-42f6-a4b8-f71835f35710","Shatter");
        var construct=E("de62f1cd-5e5c-4372-b1bb-2494ed62d349","BB Construct CurveOnSurface");
        var closest=E("1e6b0dbb-29a6-4ede-938f-d1280d9e46fd","BB Closest Point CurveOnSurface");
        var duplicate=new Entry{Id=Guid.NewGuid(),Name="PolyLine",Nick="PL"};
        var list=new List<Entry>{duplicate,divide,amplitude,shatter,construct,closest,poly};
        var rules=new ResultCache(list,Gh1SocketRules.Register).Fork().Suggestions;
        Entry[] Get(Entry e,int i,string alias,bool reverse=false)=>rules.Get(e.Id,i,Context.ByAlias(alias),reverse);
        var points=Get(divide,0,"pt");
        Check(points.Single()==poly);
        Check(Get(divide,1,"vc").Single()==amplitude);
        Check(Get(divide,2,"nu").First()==shatter);
        Check(Get(divide,0,"pt",true)==null && Get(divide,1,"pt")==null);
        Check(Get(divide,0,"cr",true).Single()==poly);
        Check(Get(duplicate,0,"pt")==null);
        Check(Get(construct,0,"da").Single()==closest);
        Check(Get(closest,1,"da",true).Single()==construct);
        var prefs=new Preferences();
        prefs.ToggleFavorite(shatter);
        var order=SocketSuggestions.Ordered(list,points).ToList();
        Check(order.Take(2).SequenceEqual(new[]{poly,duplicate}));
        Check(order.Count==list.Count && order.Distinct().Count()==list.Count);
        Check(SocketSuggestions.Ordered(list,null).SequenceEqual(list));
        Check(new SocketSuggestions(new List<Entry>{divide,duplicate},Gh1SocketRules.Register).Get(divide.Id,0,Context.ByAlias("pt"),false)==null);
        var baseline=new ResultCache(list,Gh1SocketRules.Register);
        var pt=Context.ByAlias("pt");
        var trained=new RankingJob{Previous=baseline,Learned=new List<LearnedTip>{
            new LearnedTip{Owner=divide.Id,Port=0,Target=duplicate.Id,Files=3},
            new LearnedTip{Owner=divide.Id,Port=0,Target=closest.Id,Files=1},
            new LearnedTip{Owner=divide.Id,Port=0,Target=Guid.NewGuid(),Files=12},
            new LearnedTip{Owner=duplicate.Id,Port=1,Target=construct.Id,Files=4,Reverse=true}
        }};
        trained.Run();
        Check(trained.Result.Tips(divide.Id,0,pt,false).SequenceEqual(new[]{duplicate,poly}));
        Check(trained.Result.Tips(duplicate.Id,1,pt,true).Single()==construct);
        Check(trained.Result.Tips(duplicate.Id,1,pt,false)==null);
        Check(trained.Result.Tips(divide.Id,0,Context.ByAlias("vc"),false)==null);
        Check(trained.Result.Explain("Divide",divide.Id,0,pt,false).Contains("3 votes"));
        // Inspector headings use a real middle dot and no broken encoding.
        var explainText=trained.Result.Explain("Divide",divide.Id,0,pt,false);
        Check(explainText.Contains("\u00b7") && !explainText.Any(c=>c>=0x0400 && c<=0x04FF));
        trained.Learned[0].Files=20;
        trained.Run();
        Check(trained.Result.Tips(divide.Id,0,pt,false).First()==duplicate);
        trained.Learned[1].Files=150;
        trained.Run();
        Check(trained.Result.Tips(divide.Id,0,pt,false).SequenceEqual(new[]{closest,duplicate,poly}));
        Check(trained.Result.Tips(divide.Id,0,pt,false,false).Single()==poly);
        Check(trained.Result.Tips(duplicate.Id,1,pt,true,false)==null);
        Check(!trained.Result.Explain("Divide",divide.Id,0,pt,false,false).Contains("votes"));
        Check(trained.Result.Tips(divide.Id,0,pt,false,true).First()==closest);
        var cleared=new RankingJob{Previous=trained.Result,Learned=new List<LearnedTip>()};
        cleared.Run();
        Check(cleared.Result.Tips(divide.Id,0,pt,false).Single()==poly);
    }
    // Empty-query ranking: learned socket history first, then type-family
    // matching, then built-in host components, then unmatched third-party
    // components in trimmed-name order. Leading spaces must never promote
    // plugin rows and favorites are not part of this ordering.
    static void CheckSuggestionRanking(){
        var cull=new Entry{Id=Guid.NewGuid(),Name="Cull Pattern",Category="Sets",Section="List",BuiltIn=true};
        var addition=new Entry{Id=Guid.NewGuid(),Name="Addition",Category="Maths",Section="Operators",BuiltIn=true};
        var divideCurve=new Entry{Id=Guid.NewGuid(),Name="Divide Curve",Category="Curve",Section="Division",BuiltIn=true};
        var evaluateSurface=new Entry{Id=Guid.NewGuid(),Name="Evaluate Surface",Category="Surface",Section="Analysis",BuiltIn=true};
        var pluginList=new Entry{Id=Guid.NewGuid(),Name="List Magic",Category="ThirdParty",Section="List",BuiltIn=false};
        var pluginSurface=new Entry{Id=Guid.NewGuid(),Name="Surface Tool",Category="ThirdParty",Section="Surface",BuiltIn=false};
        var pluginLead=new Entry{Id=Guid.NewGuid(),Name="  Zeta View (Karamba3D)",Category="Karamba3D",BuiltIn=false};
        var pluginAlpha=new Entry{Id=Guid.NewGuid(),Name="Alpha Tool (Karamba3D)",Category="Karamba3D",BuiltIn=false};
        var catalog=new List<Entry>{pluginLead,addition,pluginAlpha,divideCurve,cull,evaluateSurface,pluginList,pluginSurface};
        var cache=new ResultCache(catalog,null);
        var da=cache.Get(Context.ByAlias("da"),false);
        Check(da.Count==catalog.Count);
        // Data context: list-type matches lead, then numbers, then built-ins,
        // then unmatched plugins; planted leading spaces do not jump ahead.
        Check(da.IndexOf(cull)<da.IndexOf(pluginList));
        Check(da.IndexOf(addition)<da.IndexOf(pluginLead));
        Check(da.IndexOf(pluginAlpha)<da.IndexOf(pluginLead));
        Check(da.IndexOf(divideCurve)<da.IndexOf(pluginLead));
        var sf=cache.Get(Context.ByAlias("sf"),false);
        Check(sf.IndexOf(evaluateSurface)<sf.IndexOf(pluginSurface));
        Check(sf.IndexOf(pluginSurface)<sf.IndexOf(divideCurve));
        Check(sf.IndexOf(divideCurve)<sf.IndexOf(pluginLead));
        // Learned targets for this owner/socket outrank curated presets and
        // type/built-in ordering, including a third-party target.
        cache.ApplyLearning(new List<LearnedTip>{new LearnedTip{Owner=divideCurve.Id,Port=0,Target=pluginLead.Id,Files=2,Reverse=false}});
        var tips=cache.Tips(divideCurve.Id,0,Context.ByAlias("cr"),false);
        Check(tips.Length==1 && tips[0]==pluginLead);
        Check(cache.Explain("Divide Curve",divideCurve.Id,0,Context.ByAlias("cr"),false).Contains("learned"));
    }
    static void CheckHistory(){
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".wslearn");
        var doc=Guid.NewGuid();var doc2=Guid.NewGuid();var a=Guid.NewGuid();var b=Guid.NewGuid();
        string f=LearningProfile.Vote(a,0,false,b), r=LearningProfile.Vote(b,2,true,a);
        var legacy=new List<LearnedTip>();
        LearningProfile Save(LearningProfile p,bool direct=true,bool reset=false)=>
            LearningStore.Update(p,direct,reset,legacy,path);
        LearningProfile FileVote(Guid id,long revision,params string[] votes){
            var profile=new LearningProfile();
            profile.Documents.Add(new FileVotes{Id=id,Revision=revision,Votes=votes.ToList()});
            return profile;
        }
        try{
            var first=FileVote(doc,10,f,r);
            Check(Save(first).Scores().All(x=>x.Files==1));
            Check(Save(first).Documents.Count==1);
            Check(Save(FileVote(doc2,11,f,r)).Scores().All(x=>x.Files==2));
            var exported=LearningProfile.Read(path);
            var updated=Save(FileVote(doc,12));
            Check(updated.Documents.Count==2 && updated.Scores().All(x=>x.Files==1));
            Check(Save(exported,false).Scores().All(x=>x.Files==1));
            var live=new LearningProfile();
            WireUse NewUse()=>new WireUse{Document=doc2,Output=Guid.NewGuid(),Input=Guid.NewGuid(),Forward=f,Backward=r};
            live.Uses.Add(NewUse());
            Check(Save(live).Scores().All(x=>x.Files==1));
            Check(Save(live).Uses.Count==1);
            live.Uses.Add(NewUse());
            var both=Save(live);
            Check(both.Uses.Count==2 && both.Scores().Count==2 && both.Scores().All(x=>x.Files==2));
            var copy=LearningProfile.Read(path);
            Check(Save(null,false,true).Scores().Count==0);
            Check(Save(copy,false).Uses.Count==2);
            Check(Save(copy,false).Scores().All(x=>x.Files==2));
            Check(Save(null,false,true).Documents.Count==0);
            legacy.Add(new LearnedTip{Owner=a,Port=0,Target=b,Files=7});
            Check(Save(null).Scores().Count==0);
            System.IO.File.Delete(path);
            Check(Save(first).Scores().First().Files==7);
            var invalid=FileVote(doc,13,"bad");
            try{Save(invalid);Check(false);}catch(System.IO.InvalidDataException){}
            Check(LearningProfile.Read(path).Scores().First().Files==7);
            Check(Save(live).Scores().First().Files==9);
            Check(Save(live).Scores().First().Files==9);
            Check(LearningProfile.Read(path).Scores().First().Files==9);
        }finally{System.IO.File.Delete(path);}
        Console.WriteLine("Incremental imports, edits, duplicate wires, restart, legacy scores, merge and reset passed");
    }
    static void CheckCompatibility(){
        var slider=QuickCreate.Parse("0.5<5<5.000");
        Check(slider.Kind=="Number Slider" && slider.Precision==3);
        Check(slider.Numbers.SequenceEqual(new[]{0.5m,5m,5m}));
        Check(QuickCreate.Parse("-3 < 0 < 2.50").Precision==2);
        Check(QuickCreate.Parse("0..5..10").Numbers[1]==5);
        Check(QuickCreate.Parse("1<10").Numbers.Length==2);
        Check(QuickCreate.Parse(".50").Precision==2);
        Check(QuickCreate.Parse("7").Numbers[0]==7);
        foreach(var q in new[]{"","5<","0<6<5","5<5","1<2<3<4","f(x)=","@gr","1+1","Mesh | Plane","/"})
            Check(QuickCreate.Parse(q)==null);
        var formula=QuickCreate.Parse("f(x)=x*x^2");
        Check(formula.Kind=="Expression" && formula.Variable=="x" && formula.Code=="x*x^2");
        Check(QuickCreate.Parse("F(t) = t + 1").Variable=="t");
        Check(QuickCreate.Parse("\"").Code=="");
        Check(QuickCreate.Parse("//").Code=="");
        Check(QuickCreate.Parse("//hello  ").Code=="hello  ");
        var panel99=QuickCreate.Parse("//99");
        Check(panel99.Kind=="Panel" && panel99.Code=="99");
        Check(panel99.CanSupplyNumber(true) && panel99.CanSupplyNumber(false));
        Check(QuickCreate.Parse("//-0.25").CanSupplyNumber(false));
        Check(!QuickCreate.Parse("//-0.25").CanSupplyNumber(true));
        Check(!QuickCreate.Parse("//2147483648").CanSupplyNumber(true));
        foreach(var q in new[]{"//","//hello","//99 mm","//1\n2","//NaN","99"})
            Check(!QuickCreate.Parse(q).CanSupplyNumber(false));
        // Three-field slider ranges are min..current..max and must ascend;
        // leading/trailing decimal zeros are not the cause of rejection.
        Check(QuickCreate.Parse("0.00..50..200.00")!=null);
        Check(QuickCreate.Parse("0.00..5..20")!=null);
        Check(QuickCreate.Parse("0.00..50..20.00")==null); // current 50 > max 20
        Check(QuickCreate.Parse("0.0..555..20")==null);    // current 555 > max 20
        Check(QuickCreate.Parse("\"@gr").Code=="@gr");
        var mesh=new Entry{Id=Guid.NewGuid(),Name="Mesh | Plane",Nick="MeshPlane"};
        var diff=new Entry{Id=Guid.NewGuid(),Name="Solid Difference",Nick="SDiff"};
        var other=new Entry{Id=Guid.NewGuid(),Name="Plane Surface",Nick="PlaneSrf"};
        var rows=new[]{other,diff,mesh};
        foreach(var q in new[]{"Mesh | Plane","mesh plane","MP","meshplane","plane mesh","mesh intersect","intersection"})
            Check(Search.Find(rows,q).First()==mesh);
        foreach(var q in new[]{"boolean","boolean diff","sDiff","solid diff","sd"})
            Check(Search.Find(rows,q).First()==diff);
        Check(Search.Merge(new List<Entry>{other,mesh},new[]{mesh,diff,mesh}).SequenceEqual(new[]{mesh,diff,other}));
        // Content-aware typed search: whole name words, significant-word
        // acronyms and description words are general rules (no fixture names in
        // product code). Whole words and acronyms outrank substring noise.
        var worldZ=new Entry{Name="World Z",Nick="",Category="Vector",Info="Create a vector in the world Z direction."};
        var zipf=new Entry{Name="Zipf Distribution",Nick="",Category="Maths",Info="Generate a discrete Zipf distribution."};
        var beta=new Entry{Name="Beta(z,w)",Nick="",Category="Maths",Info="Compute the real component of a beta function."};
        var splitZ=new Entry{Name="Split Box Z",Nick="",Category="Surface",Info="Split a box into smaller boxes along the z-direction."};
        // GH1's legacy name "Circle CNR" is carried as a verified GH2 alias
        // (NativeRules: cnr -> Circle From Normal); acronym "dbd" matches the
        // general significant-initials rule (Divide By Distance).
        var normalCircle=new Entry{Name="Circle From Normal",Nick="cnr",Terms=new[]{"cnr"},Category="Curve",Info="Create a circle out of a centre point, a normal direction and a radius."};
        var radiusCircle=new Entry{Name="Circle Radius",Nick="",Category="Curve",Info="Create a circle out of a plane and a radius."};
        var byDistance=new Entry{Name="Divide By Distance",Nick="",Category="Curve",Info="Place points on a curve at equal distances."};
        var byCount=new Entry{Name="Divide By Count",Nick="",Category="Curve",Info="Place a number of equally spaced points on a curve."};
        var content=new[]{zipf,beta,splitZ,worldZ,radiusCircle,normalCircle,byDistance,byCount};
        Check(Search.Find(content,"z").First()==worldZ);
        Check(Search.Find(content,"cnr").First()==normalCircle);
        Check(Search.Find(content,"dbd").First()==byDistance);
        Check(Search.Find(content,"dbc").First()==byCount);
        Check(Search.Find(content,"world z").First()==worldZ);
        Check(Search.Find(content,"equally spaced points").First()==byCount);
        // Native host hits enrich the shared results without reordering local
        // matches or duplicating entries already returned.
        var mergedNative=Search.AppendNative(new List<Entry>{normalCircle},new[]{radiusCircle,normalCircle,zipf});
        Check(mergedNative.SequenceEqual(new[]{normalCircle,radiusCircle,zipf}));
        var prefs=new Preferences();
        int calls=0;
        var numbered=new[]{new Entry{Name="Row 42"},new Entry{Name="Row 142"}};
        Check(Search.Find(numbered,"Row 42").Single()==numbered[0]);
        // Numeric tokens need a real word boundary in the multi-word fallback.
        Check(!Search.Find(numbered,"4 Row").Any());
        // Whole-token parsing keeps @gr/@fv separate from aliases like @group1.
        Check(QueryGrammar.FirstToken("@group1 x")=="@group1");
        Check(!QueryGrammar.IsToken("@group1","@gr") && QueryGrammar.IsToken("@gr\tloo","@gr"));
        Check(QueryGrammar.AfterToken("@gr  loo")=="loo");
        // Domain squared type name is restored (no broken encoding fallback).
        Check(Context.For("domain\u00b2").Alias=="dm" && Context.For("domain2").Alias=="dm");
        var swatch=new Entry{Name="Colour Swatch",Nick="Swatch",Category="Params"};
        var auto=new Entry{Name="AutoSwatch",Nick="Swatch",Category="MetaHopper"};
        Check(Search.StrongMatches(new List<Entry>{auto,swatch},"swatch").First()==swatch);
        Check(Search.StrongMatches(new List<Entry>{swatch,auto},"AutoSwatch").Single()==auto);
        Check(Search.StrongMatches(rows.ToList(),"boolean difference").Single()==diff);
        Check(Search.StrongMatches(rows.ToList(),"mesh plane").Single()==mesh);
        List<Entry> Query(string term)=>prefs.Query(rows.ToList(),term,false,(q,local)=>{
            calls++;
            return new List<Entry>{diff,diff};
        });
        Check(Query("  ").SequenceEqual(rows));
        Check(Query("@fv").Count==0 && Query("@gr").Count==0);
        foreach(var q in new[]{"0.5<5<5.000","f(x)=x*x^2","//","\""})
            Check(Query(q).Single().Recipe!=null);
        Check(calls==0);
        Check(Query("myAlias").Single()==diff && calls==1);
        Console.WriteLine("Slider ranges, expression, panels, token search and host result merging passed");
    }

    static void Main(string[] args)
    {
        if(args.Length==2 && args[0]=="--check-plugin"){
            // Metadata only. Never run plugin startup code during a build.
            var plugin=System.Reflection.Assembly.ReflectionOnlyLoadFrom(args[1]);
            var allowed=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
                "mscorlib","System","System.Core","System.Xml","System.Drawing",
                "System.Windows.Forms","RhinoCommon","Grasshopper","GH_IO","Eto"
            };
            foreach(var reference in plugin.GetReferencedAssemblies()){
                if(!allowed.Contains(reference.Name)){
                    Console.Error.WriteLine("Review this dependency for host conflicts before release: "+reference.FullName);
                    Environment.ExitCode=1;
                    return;
                }
            }
            Check(plugin.GetName().Name=="WireSensei");
            Console.WriteLine("WireSensei references only framework and host assemblies.");
            return;
        }
        if(args.Contains("--single-cpu")){
            var process=System.Diagnostics.Process.GetCurrentProcess();
            long mask=process.ProcessorAffinity.ToInt64();
            process.ProcessorAffinity=new IntPtr(mask & -mask);
            Console.WriteLine("Test process CPU affinity: "+process.ProcessorAffinity);
        }
        CheckSuggestions();
        CheckSuggestionRanking();
        CheckCompatibility();
        CheckHistory();
        var items = new[] {
            new Entry {Name="Offset Curve", Category="Curve", Nick="Off", Priority=2},
            new Entry {Name="Move", Category="Transform", Nick="Mov", Priority=1},
            new Entry {Name="Offset", Category="Other", Nick="X", Priority=0}
        };
        Check(Search.Priority(new[]{typeof(int),typeof(double)},typeof(double))==1);
        Check(Search.Priority(new[]{typeof(int)},typeof(int))==2);
        Check(Search.Priority(new Type[0],typeof(int))==0);
        Check(Search.Find(items,"").SequenceEqual(items));
        Check(Search.Find(items,"offset").First()==items[2]);
        Check(Search.Find(items," @CR off ").Single()==items[0]);
        Check(Search.Find(items,"@tr").Single()==items[1]);
        Check(!Search.Find(items,"xyz").Any());
        Check(Search.Find(items,"x").Single()==items[2]);
        Check(Search.Choose("Curve",new[]{"Shape ","Path "},true)==1);
        Check(Search.Choose("Curve",new[]{"Path","Shape"},true)==0);
        Check(Search.Choose("shape",new[]{"Shape ","Path "},true)==0);
        Check(Search.Choose("Curve",new[]{"A","B"},true)==-1);
        Check(Search.Choose("Curve",new[]{"Shape","Path"},false)==-1);
        Check(Search.Choose("Curve",new[]{"Path"},true)==0);
        Check(Search.Choose("Curve",new string[0],true)==-1);
        Check(Search.Choose("Curve",new[]{"Curve","Curve"},true)==-1);
        foreach(var item in items) item.Id=Guid.NewGuid();
        var scores=new System.Collections.Generic.Dictionary<Guid,int>{{items[0].Id,2},{items[1].Id,1}};
        Check(Search.Rank(items.Reverse().ToList(),scores).SequenceEqual(items));
        scores.Clear();
        Check(Search.Rank(items.ToList(),scores).All(x=>x.Priority==0));
        var prefs=new Preferences{Theme=6,Paper=123456};
        var group=new Collection{Name="My curves",Alias="mine"};
        group.Members.Add(items[0].Id);
        prefs.Groups.Add(group);
        Check(prefs.CanUse("foo") && !prefs.CanUse("mine") && prefs.CanUse("mine",group));
        Check(!prefs.CanUse("cr") && !prefs.CanUse("gr") && !prefs.CanUse("tr") && !prefs.CanUse("a b"));
        Check(prefs.Results(items.ToList(),"@GR cur").Single().Group==group);
        Check(prefs.Results(items.ToList(),"@mine off").Single()==items[0]);
        Check(prefs.Results(items.ToList(),"@mine move").Count==0);
        Check(prefs.Results(items.ToList(),"@gr abc").Count==0);
        Check(prefs.Results(items.ToList(),"@tr").Single()==items[1]);
        var kinds="Point Curve Interval Surface Colour Box Mesh Vector Generic Number StructurePath List String".Split(' ');
        var aliases="pt cr dm sf dp br me vc da nu dt li tx".Split(' ');
        for(int i=0;i<kinds.Length;i++) Check(Context.For("GH_"+kinds[i]).Alias==aliases[i]);
        var textEntry=new Entry{Id=Guid.NewGuid(),Name="Text Split",Category="Sets",Nick="Split"};
        var meshEntry=new Entry{Id=Guid.NewGuid(),Name="Deconstruct Mesh",Category="Mesh",Nick="DM"};
        var entries=items.Concat(new[]{textEntry,meshEntry}).ToList();
        var indexed=Context.Build(entries);
        var ordered=Search.Rank(entries,scores,indexed["tx"]);
        Check(ordered.First()==textEntry && ordered.Distinct().Count()==entries.Count && ordered.Count==entries.Count);
        Check(!indexed["-tx"].Contains(textEntry));
        Check(prefs.Results(entries,"@me").Single()==meshEntry);
        Check(prefs.Results(entries,"@tx spl").Single()==textEntry);
        var custom=new Collection{Name="My tools",Alias="me"};
        custom.Members.Add(textEntry.Id);
        prefs.Groups.Add(custom);
        Check(prefs.Results(entries,"@me").First().Group==custom);
        Check(prefs.Results(entries,"@me").Last()==textEntry);
        Check(prefs.Results(entries,"@:me").Single()==meshEntry);
        prefs.Groups.Remove(custom);
        var saved=new Preferences();
        Check(saved.Enabled && saved.Shortcut==4 && saved.Layout==1 && saved.Theme==0 && !saved.ContinuousLearning && saved.StatisticalRanking);
        var translucent=new Swatch{Paper=0x70ffffff,Ink=Color.Black.ToArgb(),Highlight=Color.Gray.ToArgb()}.Render();
        Check(translucent.Opacity==112 && translucent.Paper.ToArgb()==Color.White.ToArgb());
        saved.ToggleFavorite(textEntry);saved.Pins.Add(new Pin{Id=meshEntry.Id,Scope="From Mesh"});
        Check(saved.Results(entries,"@fv").Single()==textEntry);
        Check(saved.Results(entries,"@fv mesh").Count==0);
        Check(saved.Results(entries,"").SequenceEqual(entries));
        Check(!saved.IsFavorite(meshEntry.Id));
        var conflict=new Collection{Name="My fv",Alias="fv"};
        saved.Groups.Add(conflict);
        Check(saved.FavoritesToken=="@:fv" && saved.Results(entries,"@fv").First().Group==conflict);
        Check(saved.Results(entries,"@:fv").Single()==textEntry);
        saved.ToggleFavorite(textEntry);
        Check(!saved.IsFavorite(textEntry.Id));
        var first=new Entry{Name="Construct Point",Id=Guid.NewGuid(),Nick="Pt"};
        var starters=new ResultCache(entries.Concat(new[]{first}).ToList(),Gh1SocketRules.Register);
        Check(starters.Start.First()==first && starters.Fork().Start==starters.Start);
        var file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".xml");
        try {
            System.IO.File.WriteAllText(file,"<Preferences><Enabled>false</Enabled></Preferences>");
            var legacy=Preferences.Load(file);
            Check(!legacy.Enabled && legacy.SmartConnections);
            prefs.Save(file);
            saved.SmartConnections=false;
            saved.Learned.Add(new LearnedTip{Owner=textEntry.Id,Target=meshEntry.Id,Port=2,Reverse=true,Files=5});
            saved.Enabled=false;saved.Shortcut=2;saved.ToggleFavorite(textEntry);saved.ContinuousLearning=true;saved.StatisticalRanking=false;saved.Save(file);
            var presets=Preferences.WithDefaults(new Preferences());
            Check(presets.Groups.Count==8 && presets.Groups.All(g=>g.States.Count==g.Members.Count && g.Members.Count>0));
            presets.Groups.RemoveAt(0);
            Check(Preferences.WithDefaults(presets).Groups.Count==7);
            var roundtrip=Preferences.Load(file);
            Check(!roundtrip.SmartConnections);
            Check(roundtrip.IsFavorite(textEntry.Id) && roundtrip.ContinuousLearning && !roundtrip.StatisticalRanking);
            var stored=roundtrip.Learned.Single();
            Check(stored.Reverse && stored.Port==2 && stored.Owner==textEntry.Id && stored.Target==meshEntry.Id && stored.Files==5);
            Check(!roundtrip.Enabled && roundtrip.Shortcut==2 && !roundtrip.IsFavorite(meshEntry.Id));
            prefs.Save(file);
            var read=Preferences.Load(file);
            Check(read.Theme==6 && read.Paper==123456);
            Check(read.Results(items.ToList(),"@MINE").Last()==items[0]);
            group.Members.Add(items[0].Id);
            var anchor=new System.Drawing.PointF(10,20);
            Check(group.Layout(anchor,false)[1].Y==160);
            group.Positions.Add(new System.Drawing.PointF(100,50));
            group.Positions.Add(new System.Drawing.PointF(250,110));
            group.Wires.Add(new GroupWire{From=0,To=1,Input=2,Output=0});
            prefs.Save(file);
            var restored=Preferences.Load(file).Groups.Single();
            Check(restored.Members.Count==2 && restored.Members[0]==restored.Members[1]);
            Check(restored.Layout(anchor,false)[1]==new System.Drawing.PointF(160,80));
            Check(restored.Layout(anchor,true)[0]==new System.Drawing.PointF(-140,20));
            Check(restored.Wires.Single().Input==2 && restored.Wires.Single().To==1);
            System.IO.File.WriteAllText(file,"<incomplete");
            var recovered=Preferences.Load(file);
            Check(recovered.Theme==6 && recovered.Paper==123456);
            recovered.Theme=3;
            recovered.Save(file);
            Check(Preferences.Load(file).Theme==3 && Preferences.Load(file+".bak").Theme==6);
            Check(System.IO.File.ReadAllText(file+".damaged")=="<incomplete");
        } finally {System.IO.File.Delete(file);System.IO.File.Delete(file+".bak");System.IO.File.Delete(file+".damaged");}
        var sample=entries.Select(e=>new Entry{Id=e.Id,Name=e.Name,Nick=e.Nick}).ToList();
        var cache=new ResultCache(sample,Gh1SocketRules.Register);
        Check(cache.Count==26);
        var tx=Context.For("String");
        var me=Context.For("Mesh");
        var textOrder=cache.Get(tx,false);
        Check(textOrder.First().Name=="Text Split");
        Check(cache.Get(me,false).First().Name=="Deconstruct Mesh");
        var reverseTxSample=sample.Concat(new[]{new Entry{Id=Guid.NewGuid(),Name="Panel",Category="Params",Section="Input",BuiltIn=true}}).ToList();
        Check(new ResultCache(reverseTxSample,Gh1SocketRules.Register).Get(tx,true).First().Name=="Panel");
        var big=Enumerable.Range(0,20000).Select(i=>new Entry{Id=Guid.NewGuid(),Name="Tool "+i,Nick="T"}).ToList();
        var names=Context.Build(sample).Keys.SelectMany(k=>k.StartsWith("-")?Context.ByAlias(k.Substring(1)).Previous:Context.ByAlias(k).Next).Distinct().ToList();
        for(int i=0;i<names.Count;i++)big[i].Name=names[i];
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var startup=new ResultCache(big,Gh1SocketRules.Register);
        Console.WriteLine("20k entries, 26 base lists built in {0:F2} ms",timer.Elapsed.TotalMilliseconds);
        var contexts=aliases.Select(Context.ByAlias).ToArray();
        timer.Restart();
        for(int i=0;i<100000;i++){
            if(startup.Get(contexts[i%13],i%2==0).Count!=big.Count)throw new Exception("Cache miss");
        }
        Console.WriteLine("100k alternating lookups: {0:F2} ms total",timer.Elapsed.TotalMilliseconds);
        timer.Restart();
        for(int i=0;i<50;i++) {
            var ranked=Search.Rank(big,scores);
            if(ranked.Count!=big.Count) throw new Exception("Missing results");
        }
        Console.WriteLine("20k entries, ranking only: {0:F2} ms per pass",timer.Elapsed.TotalMilliseconds/50);
        var job=new RankingJob{RegisterRules=Gh1SocketRules.Register,Catalog=big.ToList()};
        timer.Restart();
        RankingWorker.Submit(job.Run);
        int polls=0;
        while(!job.Done && timer.ElapsedMilliseconds<5000){
            if(startup.Get(tx,false).Count!=big.Count)throw new Exception("Old snapshot unavailable");
            polls++;
            System.Threading.Thread.Sleep(1);
        }
        Check(job.Done && job.Error==null && job.Result.Count==26);
        Console.WriteLine("Background sort and build: {0:F1} ms, {1} foreground polls",timer.Elapsed.TotalMilliseconds,polls);
        var edit=new RankingJob{Previous=cache};
        var stale=new RankingJob{Previous=cache,Cancelled=true};
        RankingWorker.Submit(stale.Run);
        RankingWorker.Submit(edit.Run);
        Check(System.Threading.SpinWait.SpinUntil(()=>edit.Done,5000));
        Check(stale.Done && stale.Result==null);
        Check(edit.Error==null && edit.Result.Get(tx,false)==textOrder);
        Check(cache.Get(tx,false).All(e=>e.Priority==0));
        if(args.Contains("--single-cpu")){
            var process=System.Diagnostics.Process.GetCurrentProcess();
            var startCpu=process.TotalProcessorTime;
            var refresh=new RankingJob{Previous=startup};
            refresh.Learned=big.Take(4000).Select((e,i)=>new LearnedTip{
                Owner=big[i/10].Id,Port=0,Target=e.Id,Files=i%10+2}).ToList();
            timer.Restart();
            RankingWorker.Submit(refresh.Run);
            int reads=0;
            while(!refresh.Done && timer.ElapsedMilliseconds<5000){
                for(int i=0;i<1000;i++){
                    if(startup.Get(contexts[i%13],i%2==0).Count!=big.Count)throw new Exception("Unavailable cache");
                    reads++;
                }
                System.Threading.Thread.Sleep(1);
            }
            Check(refresh.Done && refresh.Error==null && refresh.Result!=null);
            Console.WriteLine("400 learned orders: {0:F1} ms elapsed, {1:F1} ms process CPU, {2} concurrent reads",timer.Elapsed.TotalMilliseconds,(process.TotalProcessorTime-startCpu).TotalMilliseconds,reads);
        }
        Console.WriteLine(count+" search checks passed");
    }
}
