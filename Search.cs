// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WireSensei
{
    internal sealed class Entry
    {
        public Guid Id { get; set; }
        public string Name, Category, Nick;
        public QuickCreate Recipe;
        internal string Words,Compact,Initials;
        public int Priority; public Collection Group;
        public override string ToString() => Name + "   /   " + Category;
    }

    internal sealed class QuickCreate
    {
        internal string Kind,Code,Variable;
        internal decimal[] Numbers;
        internal int Precision;
        static readonly Regex expression=new Regex(@"^f\s*\(\s*([a-zA-Z][a-zA-Z0-9_]*)\s*\)\s*=\s*(.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex number=new Regex(@"^[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)$",RegexOptions.CultureInvariant);
        internal bool CanSupplyNumber(bool integer){
            if(Kind!="Panel")return false;
            var value=Code.Trim();
            if(integer)return int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out _);
            return number.IsMatch(value) && double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)
                && !double.IsInfinity(n);
        }
        internal static QuickCreate Parse(string text){
            var q=text.TrimStart();
            if(q.StartsWith("//",StringComparison.Ordinal) || q.StartsWith("\"",StringComparison.Ordinal))
                return new QuickCreate{Kind="Panel",Code=q.Substring(q[0]=='/'?2:1)};
            q=q.TrimEnd();
            if(q.Length==0 || q.Length>2048)return null;
            if(q[0]=='f'||q[0]=='F'){
                var match=expression.Match(q);
                if(match.Success)return new QuickCreate{Kind="Expression",Code=match.Groups[2].Value,Variable=match.Groups[1].Value};
            }
            if(!char.IsDigit(q[0]) && "+-.".IndexOf(q[0])<0)return null;
            string[] parts=q.Split(new[]{q.Contains("<")?"<":".."},StringSplitOptions.None);
            if(parts.Length>3)return null;
            var values=new decimal[parts.Length];
            int digits=0;
            for(int i=0;i<parts.Length;i++){
                var n=parts[i].Trim();
                if(!number.IsMatch(n)||!decimal.TryParse(n,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,out values[i]))return null;
                if(i>0 && values[i]<values[i-1])return null;
                int dot=n.IndexOf('.');
                if(dot>=0)digits=Math.Max(digits,n.Length-dot-1);
            }
            if(digits>16 || (values.Length>1 && values[0]==values.Last()))return null;
            return new QuickCreate{Kind="Number Slider",Code=q,Numbers=values,Precision=digits};
        }
        internal Entry Row()=>new Entry{Name=Kind,Nick="",Category=Code.Length==0?"Create":Code,Recipe=this};
    }

    internal sealed class Context
    {
        internal readonly string Label,Alias;
        internal readonly string[] Next,Previous;
        Context(string label,string alias,string next,string previous){
            Label=label;Alias=alias;Next=next.Split('|');Previous=previous.Split('|');
        }
        static readonly Context[] presets={
            new Context("Points","pt","Deconstruct Point|Distance|Closest Point|Polyline|Interpolate|Line|Point List","Construct Point|Divide Curve|Evaluate Curve|End Points|Area"),
            new Context("Curves","cr","Divide Curve|Evaluate Curve|Offset Curve|Length|Curve Length|End Points|Perp Frames","Interpolate|Polyline|Line|Circle|Join Curves"),
            new Context("Domains","dm","Deconstruct Domain|Divide Domain|Range|Remap Numbers|Isotrim","Construct Domain|Bounds|Curve Domain"),
            new Context("Surfaces","sf","Evaluate Surface|Divide Surface|Isotrim|Surface Frames|Surface Closest Point","Boundary Surfaces|Loft|Edge Surface|4Point Surface"),
            new Context("Display","dp","Custom Preview|Text Tag|Text Tag 3D|Gradient|Colour Swatch|Point List","Colour Swatch|Create Material|Gradient"),
            new Context("Breps","br","Deconstruct Brep|Brep Edges|Brep Join|Mesh Brep|Volume|Area|Solid Union","Boundary Surfaces|Extrude|Box|Brep Join|Cap Holes"),
            new Context("Meshes","me","Deconstruct Mesh|Mesh Edges|Mesh Join|Mesh Explode|Weld Mesh|Unify Mesh Normals","Construct Mesh|Mesh Brep|Mesh Surface|Mesh Join"),
            new Context("Vectors","vc","Amplitude|Unit Vector|Vector Length|Move|Dot Product|Cross Product|Reverse","Vector 2Pt|Unit X|Unit Y|Unit Z|Construct Vector"),
            new Context("Data","da","Panel|Stream Filter|Dispatch|Merge|Clean Tree|Data Dam","Panel|Merge|Stream Filter|List Item"),
            new Context("Numbers","nu","Addition|Multiplication|Division|Round|Bounds|Remap Numbers|Construct Domain","Number Slider|Panel|Addition|Multiplication|Range"),
            new Context("Trees","dt","Tree Branch|Tree Statistics|Simplify Tree|Flatten Tree|Graft Tree|Path Mapper|Clean Tree","Entwine|Graft Tree|Merge|Flip Matrix"),
            new Context("Lists","li","List Item|List Length|Cull Index|Sort List|Reverse List|Partition List|Shift List","Series|Range|Merge|Repeat Data"),
            new Context("Text","tx","Concatenate|Text Split|Replace Text|Text Length|Text Join|Match Text|Panel|Text Tag 3D","Panel|Concatenate|Text Join|Format")
        };
        internal static Context ByAlias(string alias)=>Array.Find(presets,x=>x.Alias==alias);
        internal static Context For(string type){
            switch((type??"").Trim().ToLowerInvariant().Replace("gh_","")){
                case "point":case "point3d":return ByAlias("pt");
                case "curve":case "line":case "arc":case "circle":case "rectangle":case "polyline":return ByAlias("cr");
                case "interval":case "interval2d":case "domain":case "domain²":case "domain2":return ByAlias("dm");
                case "surface":case "nurbssurface":return ByAlias("sf");
                case "color":case "colour":case "material":case "shader":case "display":case "preview":return ByAlias("dp");
                case "brep":case "box":case "extrusion":case "solid":case "sphere":return ByAlias("br");
                case "mesh":return ByAlias("me");
                case "vector":case "vector3d":return ByAlias("vc");
                case "number":case "double":case "int32":case "integer":return ByAlias("nu");
                case "tree":case "data tree":case "path":case "structurepath":return ByAlias("dt");
                case "list":return ByAlias("li");
                case "string":case "text":return ByAlias("tx");
                default:return ByAlias("da");
            }
        }
        internal static Dictionary<string,List<Entry>> Build(IEnumerable<Entry> catalog){
            var names=catalog.ToLookup(e=>e.Name.Trim(),StringComparer.OrdinalIgnoreCase);
            var groups=new Dictionary<string,List<Entry>>();
            foreach(var p in presets){
                groups[p.Alias]=p.Next.SelectMany(name=>names[name]).ToList();
                groups["-"+p.Alias]=p.Previous.SelectMany(name=>names[name]).ToList();
            }
            return groups;
        }
    }

    // One background lane for all canvases. No polling or persistent thread when idle.
    internal static class RankingWorker
    {
        static readonly Queue<Action> jobs=new Queue<Action>();
        static bool running;
        internal static void Submit(Action work)
        {
            lock(jobs){
                jobs.Enqueue(work);
                if(running){System.Threading.Monitor.Pulse(jobs);return;}
                running=true;
                new System.Threading.Thread(Run){
                    IsBackground=true,Name="WireSensei ranking",
                    Priority=System.Threading.ThreadPriority.BelowNormal
                }.Start();
            }
        }
        static void Run()
        {
            while(true){
                Action work;
                lock(jobs){
                    if(jobs.Count==0)System.Threading.Monitor.Wait(jobs,5000);
                    if(jobs.Count==0){running=false;return;}
                    work=jobs.Dequeue();
                }
                try{work();}catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
            }
        }
    }

    internal sealed class RankingJob
    {
        internal List<LearnedTip> Learned=null;
        internal List<Entry> Catalog=null;
        internal ResultCache Previous=null,Result;
        internal Exception Error;
        internal volatile bool Done;
        internal volatile bool Cancelled=false;
        internal void Run(){
            try{
                if(Cancelled)return;
                if(Catalog!=null){
                    Catalog.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name));
                    Result=new ResultCache(Catalog);
                }else Result=Previous.Fork();
                if(!Cancelled)Result.ApplyLearning(Learned);
            }catch(Exception ex){Error=ex;}
            finally{Done=true;}
        }
    }

    internal sealed class ResultCache
    {
        readonly Dictionary<string,List<Entry>> defaults=new Dictionary<string,List<Entry>>();
        static string Key(Context context,bool reverse)=>(reverse?"-":"")+context.Alias;
        internal int Count=>defaults.Count;
        internal readonly List<Entry> Start;
        internal readonly SocketSuggestions Suggestions;
        sealed class Ranking {
            public Entry[] Entries;
            public Dictionary<Guid,int> Counts;
            public double Total;
        }
        readonly Dictionary<Tuple<Guid,int,string>,Ranking> rankings=new Dictionary<Tuple<Guid,int,string>,Ranking>();
        // Fixed recommendations start with a small lead. Rare observations have
        // less influence than repeated choices on the same socket and direction.
        static double Bonus(int count,double total)=>total==0?0:8.0*count/(count+5.0)*Math.Sqrt(count/total);
        internal void ApplyLearning(List<LearnedTip> profile){
            rankings.Clear();
            if(profile==null || profile.Count==0)return;
            var known=Suggestions.Keys.ToLookup(x=>Tuple.Create(x.Item1,x.Item2,x.Item3.StartsWith("-")));
            foreach(var group in profile.Where(t=>t!=null && t.Files>0 && Suggestions.Installed.ContainsKey(t.Owner)
                    && Suggestions.Installed.ContainsKey(t.Target))
                .GroupBy(t=>Tuple.Create(t.Owner,t.Port,t.Reverse))){
                var counts=group.GroupBy(t=>t.Target).ToDictionary(g=>g.Key,g=>g.Max(t=>t.Files));
                var total=counts.Values.Sum(x=>(double)x);
                var trained=counts.Where(x=>x.Value>=2).OrderByDescending(x=>x.Value)
                    .ThenBy(x=>x.Key).Take(4).Select(x=>Suggestions.Installed[x.Key]).ToArray();
                var k=group.Key;
                var fallback=Tuple.Create(k.Item1,k.Item2,k.Item3?"-*":"*");
                foreach(var key in known[k].DefaultIfEmpty(fallback)){
                    var preset=Suggestions.Lookup(key)??Array.Empty<Entry>();
                    double Score(Entry entry){
                        int i=Array.IndexOf(preset,entry);
                        counts.TryGetValue(entry.Id,out int n);
                        return (i<0?0:Math.Max(1,4-i))+(n>=2?Bonus(n,total):0);
                    }
                    var ordered=preset.Concat(trained).Distinct().OrderByDescending(Score).ToArray();
                    rankings[key]=new Ranking{Entries=ordered,Counts=counts,Total=total};
                }
            }
        }
        Ranking Find(Guid owner,int index,Context context,bool reverse){
            if(rankings.Count==0)return null;
            if(rankings.TryGetValue(Tuple.Create(owner,index,Key(context,reverse)),out var rank))return rank;
            rankings.TryGetValue(Tuple.Create(owner,index,reverse?"-*":"*"),out rank);
            return rank;
        }
        internal Entry[] Tips(Guid owner,int index,Context context,bool reverse,bool personalized=true){
            return (personalized?Find(owner,index,context,reverse):null)?.Entries??Suggestions.Get(owner,index,context,reverse);
        }
        internal string Explain(string name,Guid owner,int index,Context context,bool reverse,bool personalized=true){
            var rank=personalized?Find(owner,index,context,reverse):null;
            var preset=Suggestions.Get(owner,index,context,reverse)??Array.Empty<Entry>();
            var tips=rank?.Entries??preset;
            var rows=SocketSuggestions.Ordered(Get(context,reverse),tips).Take(8).Select((entry,i)=>{
                int pos=Array.IndexOf(preset,entry),n=0;
                if(rank!=null)rank.Counts.TryGetValue(entry.Id,out n);
                var basis=pos>=0?"preset #"+(pos+1):tips.Contains(entry)?"learned":"type / catalog";
                return (i+1)+". "+entry.Name+"  ·  "+basis+(n>0?"  ·  "+n+" votes ("+(n/rank.Total).ToString("P0")+")":"");
            });
            return name+"  ·  "+(reverse?"Input ":"Output ")+(index+1)+"  ·  "+context.Label+(personalized?"":"  ·  Statistical ranking off")+"\n\n"+string.Join("\n",rows);
        }
        ResultCache(ResultCache source){
            Suggestions=source.Suggestions;defaults=source.defaults;Start=source.Start;
        }
        internal ResultCache Fork()=>new ResultCache(this);
        internal ResultCache(List<Entry> catalog)
        {
            foreach(var entry in catalog)Search.Index(entry);
            Suggestions=new SocketSuggestions(catalog);
            var empty=new Dictionary<Guid,int>();
            var names=catalog.ToLookup(e=>e.Name,StringComparer.OrdinalIgnoreCase);
            Start=Search.Rank(catalog,empty,new[]{"Construct Point","Point","Curve","Mesh","Surface","Brep","Number Slider","Panel","Value List","Vector","Line","Circle"}.SelectMany(n=>names[n]).ToList());
            var starters=Context.Build(catalog);
            foreach(var pair in starters)
                defaults[pair.Key]=pair.Value.Count==0?catalog:Search.Rank(catalog,empty,pair.Value);
        }
        internal List<Entry> Get(Context context,bool reverse)=>defaults[Key(context,reverse)];
    }

    internal static class Search
    {
        // Names only break ties among already compatible ports.
        public static int Choose(string source, string[] candidates, bool curveInput)
        {
            if (candidates.Length == 1) return 0;
            var names = candidates.Select(n => (n ?? "").Trim()).ToArray();
            int Unique(string label) {
                if (string.IsNullOrWhiteSpace(label)) return -1;
                int found = -1;
                for (int i=0; i<names.Length; i++)
                    if (names[i].Equals(label.Trim(),StringComparison.OrdinalIgnoreCase)) {
                        if(found>=0) return -1;
                        found=i;
                    }
                return found;
            }
            int exact = Unique(source);
            if (exact >= 0) return exact;
            if (curveInput && names.Length==2 && Unique("Shape")>=0) return Unique("Path");
            return -1;
        }

        // Input is alphabetized once when the registry changes.
        public static List<Entry> Rank(List<Entry> catalog, Dictionary<Guid,int> scores,List<Entry> tips=null)
        {
            var first=new List<Entry>(catalog.Count);
            var promoted=tips==null?null:new HashSet<Entry>(tips);
            if(tips!=null)foreach(var tip in tips)first.Add(Scored(tip,scores));
            var other=new List<Entry>();
            var rest=new List<Entry>();
            foreach(var e in catalog) {
                if(promoted!=null && promoted.Contains(e)) continue;
                var item=Scored(e,scores);
                (item.Priority==2 ? first : item.Priority==1 ? other : rest).Add(item);
            }
            first.AddRange(other);
            first.AddRange(rest);
            return first;
        }
        static Entry Scored(Entry entry,Dictionary<Guid,int> scores)
        {
            scores.TryGetValue(entry.Id,out int priority);
            if(priority==entry.Priority)return entry;
            return new Entry{Id=entry.Id,Name=entry.Name,Nick=entry.Nick,Category=entry.Category,Priority=priority,
                Words=entry.Words,Compact=entry.Compact,Initials=entry.Initials};
        }
        // Both directions use the same test on the opposite side.
        public static int Priority(IEnumerable<Type> ports, Type source)
        {
            int index = 0;
            foreach (var port in ports)
                if (port == source) return index == 0 ? 2 : 1;
                else index++;
            return 0;
        }

        // Explicit aliases are added by the host before these strong local matches.
        static bool StandardTab(Entry x){
            switch(x.Category){
                case "Params":case "Maths":case "Sets":case "Vector":case "Curve":
                case "Surface":case "Mesh":case "Intersect":case "Transform":case "Display":
                    return true;
                default:return false;
            }
        }
        internal static IEnumerable<Entry> StrongMatches(List<Entry> local,string text){
            return StrongCandidates(local,text)
                .OrderByDescending(x=>string.Equals(x.Name,text,StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(StandardTab);
        }
        static IEnumerable<Entry> StrongCandidates(List<Entry> local,string text){
            var folded=Fold(text);
            if(folded.Length==0)yield break;
            string solid=folded.StartsWith("boolean ",StringComparison.Ordinal)
                ?"solid "+folded.Substring(8):null;
            foreach(var x in local){
                if(string.Equals(x.Name,text,StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(x.Nick,text,StringComparison.OrdinalIgnoreCase) ||
                   (solid!=null && string.Equals(x.Name,solid,StringComparison.OrdinalIgnoreCase)) ||
                   (x.Name!=null && x.Name.Contains("|") && Fold(x.Name)==folded))
                    yield return x;
            }
        }
        internal static List<Entry> Merge(List<Entry> local,IEnumerable<Entry> native){
            var seen=new HashSet<Guid>();
            return native.Concat(local).Where(x=>x!=null && (x.Id==Guid.Empty || seen.Add(x.Id))).ToList();
        }
        static string Fold(string s){
            return string.Join(" ",(s??"").ToLowerInvariant().Split(
                new[]{' ','\t','|','/','-','_','(',')',',','.'},StringSplitOptions.RemoveEmptyEntries));
        }
        internal static void Index(Entry x){
            if(x.Words!=null)return;
            string words=Fold(x.Name);
            x.Compact=words.Replace(" ","");
            x.Initials=string.Concat(words.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Select(w=>w[0]));
            string extra="";
            if((x.Name??"").Contains("|") || words.Contains("intersect"))extra+=" intersect intersection";
            if(words.Contains("union") || words.Contains("difference") || words.Contains("intersection") ||
               words=="and" || words=="or" || words=="xor" || words=="not")extra+=" boolean";
            x.Words=words+" "+Fold(x.Nick)+extra;
        }
        public static IEnumerable<Entry> Find(IEnumerable<Entry> entries, string query)
        {
            string q = query.Trim();
            if(q.Length==0) return entries;
            var cmp = StringComparison.OrdinalIgnoreCase;
            string alias = q.Split(' ')[0];
            string category = alias.Equals("@cr", cmp) ? "Curve" :
                              alias.Equals("@tr", cmp) ? "Transform" : null;
            if (category != null)
            {
                entries = entries.Where(x => category.Equals(x.Category, cmp));
                q = q.Substring(alias.Length).Trim();
            }
            var folded=Fold(q);
            var compact=folded.Replace(" ","");
            var tokens=folded.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            var numeric=tokens.Where(t=>t.All(char.IsDigit)).ToArray();
            int Score(Entry x){
                if(q.Length==0)return 1;
                if(string.Equals(x.Name,q,cmp)||string.Equals(x.Nick,q,cmp))return 8;
                if((x.Name??"").StartsWith(q,cmp))return 6;
                if((x.Name??"").IndexOf(q,cmp)>=0 || (x.Nick??"").IndexOf(q,cmp)>=0)return 4;
                if(compact.Length<2)return 0;
                Index(x);
                if(x.Compact==compact)return 7;
                if(x.Initials==compact)return 5;
                if(x.Compact.StartsWith(compact,StringComparison.Ordinal))return 3;
                foreach(string token in tokens)if(!x.Words.Contains(token))return 0;
                foreach(string token in numeric)
                    if(!(" "+x.Words).Contains(" "+token))return 0;
                return 2;
            }
            return entries.Select(x=>(Item:x,Weight:Score(x))).Where(x=>x.Weight>0)
                .OrderByDescending(x=>x.Weight)
                .ThenByDescending(x=>x.Item.Priority)
                .ThenBy(x=>x.Item.Name,StringComparer.OrdinalIgnoreCase).Select(x=>x.Item);
        }
    }
}
