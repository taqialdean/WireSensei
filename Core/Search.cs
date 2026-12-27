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
    /// <summary>
    /// Broad type families used to order empty-query suggestions by how well a
    /// component matches the dragged output/input type. Flags are derived once
    /// from host category/section/name metadata on the ranking worker.
    /// </summary>
    [Flags]
    internal enum EntryKind
    {
        None=0,
        Point=1<<0,
        Vector=1<<1,
        Curve=1<<2,
        Surface=1<<3,
        Brep=1<<4,
        Mesh=1<<5,
        Interval=1<<6,
        Transform=1<<7,
        Intersect=1<<8,
        Display=1<<9,
        Number=1<<10,
        Text=1<<11,
        List=1<<12,
        Tree=1<<13,
        Data=1<<14,
        Params=1<<15,
        Colour=1<<16
    }

    internal sealed partial class Entry
    {
        public Guid Id { get; set; }
        public string Name, Category, Nick;
        public QuickCreate Recipe;
        internal string Words,Compact,Initials;
        /// <summary>Whitespace-separated name tokens folded to lower case; keeps punctuation attached so "Beta(z,w)" has no bare "z" word.</summary>
        internal string NameWords;
        /// <summary>Initials of the significant name words (filler words such as From/Of skipped) for acronym queries like "dbd" (Divide By Distance).</summary>
        internal string SigInitials;
        /// <summary>Folded host description (Info) used as a lower-weight content-aware match source.</summary>
        internal string InfoWords;
        /// <summary>Host section name (for example GH2 Nomen.Section or GH1 SubCategory) used by context filters and type matching.</summary>
        internal string Section;
        /// <summary>Optional host description used by the palette metadata fallback preview.</summary>
        internal string Info;
        /// <summary>Additional host-verified aliases or symbols matched by the shared search.</summary>
        internal string[] Terms;
        /// <summary>Broad type families inferred from host metadata for suggestion ranking.</summary>
        internal EntryKind Kinds;
        /// <summary>True for the host's own Grasshopper assemblies, false for installed third-party plugins.</summary>
        internal bool BuiltIn;
        public int Priority;
        public override string ToString() => Name + "   /   " + Category;
    }

    internal sealed class QuickCreate
    {
        internal string Kind,Code,Variable;
        /// <summary>Panel flavor: "Value" for // prefixes (GH2 Value component) or "Text" for " prefixes (GH2 Text Input component).</summary>
        internal string PanelStyle;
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
            if(q.StartsWith("//",StringComparison.Ordinal))
                return new QuickCreate{Kind="Panel",PanelStyle="Value",Code=q.Substring(2)};
            if(q.StartsWith("\"",StringComparison.Ordinal))
                return new QuickCreate{Kind="Panel",PanelStyle="Text",Code=q.Substring(1)};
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
        // Curated next-step names stay first in every context. The extra names
        // below fill the visible popup rows with standard next components;
        // host catalogs simply skip names they do not install (for example
        // GH2's different naming). Type/built-in ranking fills any remaining
        // rows without turning the list into raw alphabetical plugin names.
        static readonly Context[] presets={
            new Context("Points","pt","Deconstruct Point|Distance|Closest Point|Polyline|Interpolate|Line|Point List|Dissect Point|Pull Point|Move|Vector 2Pt|Shift List|Merge|List Item|Flatten Tree","Construct Point|Divide Curve|Evaluate Curve|End Points|Area"),
            new Context("Curves","cr","Divide Curve|Evaluate Curve|Offset Curve|Length|Curve Length|End Points|Perp Frames|Shatter Curve|Trim Curve|Extend Curve|Join Curves|Area|Surface Closest Point|Curve Closest Point|Shatter","Interpolate|Polyline|Line|Circle|Join Curves"),
            new Context("Domains","dm","Deconstruct Domain|Divide Domain|Range|Remap Numbers|Isotrim|Construct Domain|Bounds|Curve Domain|Series","Construct Domain|Bounds|Curve Domain"),
            new Context("Surfaces","sf","Evaluate Surface|Divide Surface|Isotrim|Surface Frames|Surface Closest Point|Deconstruct Brep|Brep Edges|Brep Join|Area|Volume|Boundary Surfaces|Loft|Extrude|Cap Holes","Boundary Surfaces|Loft|Edge Surface|4Point Surface"),
            new Context("Display","dp","Custom Preview|Text Tag|Text Tag 3D|Gradient|Colour Swatch|Point List|Create Material|Preview","Colour Swatch|Create Material|Gradient"),
            new Context("Breps","br","Deconstruct Brep|Brep Edges|Brep Join|Mesh Brep|Volume|Area|Solid Union|Boundary Surfaces|Loft|Extrude|Box|Cap Holes|Deconstruct Mesh|Mesh Join","Boundary Surfaces|Extrude|Box|Brep Join|Cap Holes"),
            new Context("Meshes","me","Deconstruct Mesh|Mesh Edges|Mesh Join|Mesh Explode|Weld Mesh|Unify Mesh Normals|Construct Mesh|Mesh Brep|Mesh Surface|Triangulate","Construct Mesh|Mesh Brep|Mesh Surface|Mesh Join"),
            new Context("Vectors","vc","Amplitude|Unit Vector|Vector Length|Move|Dot Product|Cross Product|Reverse|Vector 2Pt|Unit X|Unit Y|Unit Z|Construct Vector|Deconstruct Vector|Line SDL|Plane Normal","Vector 2Pt|Unit X|Unit Y|Unit Z|Construct Vector"),
            new Context("Data","da","Panel|Stream Filter|Dispatch|Merge|Clean Tree|Data Dam|List Item|Tree Branch|Flatten Tree|Graft Tree|Value List|Number Slider|Concatenate|Text Split|Tree Statistics|Path Mapper|Cull Index|Entwine|Sort List|Shift List","Panel|Merge|Stream Filter|List Item"),
            new Context("Numbers","nu","Addition|Multiplication|Division|Round|Bounds|Remap Numbers|Construct Domain|Subtraction|Power|Absolute|Minimum|Maximum|Series|Range|Number Slider|Panel","Number Slider|Panel|Addition|Multiplication|Range"),
            new Context("Trees","dt","Tree Branch|Tree Statistics|Simplify Tree|Flatten Tree|Graft Tree|Path Mapper|Clean Tree|Merge|Entwine|Flip Matrix|Shift List|List Item","Entwine|Graft Tree|Merge|Flip Matrix"),
            new Context("Lists","li","List Item|List Length|Cull Index|Sort List|Reverse List|Partition List|Shift List|Cull Pattern|Shortest List|Split List|Sift Pattern|Dispatch|Merge|Series|Range|Repeat Data","Series|Range|Merge|Repeat Data"),
            new Context("Text","tx","Concatenate|Text Split|Replace Text|Text Length|Text Join|Match Text|Panel|Text Tag 3D|Format|Text Tag","Panel|Concatenate|Text Join|Format")
        };
        internal static Context ByAlias(string alias)=>Array.Find(presets,x=>x.Alias==alias);
        internal static Context For(string type){
            switch((type??"").Trim().ToLowerInvariant().Replace("gh_","")){
                case "point":case "point3d":return ByAlias("pt");
                case "curve":case "line":case "arc":case "circle":case "rectangle":case "polyline":return ByAlias("cr");
                case "interval":case "interval2d":case "domain":case "domain\u00b2":case "domain2":return ByAlias("dm");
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
            var names=catalog.ToLookup(e=>(e.Name??"").Trim(),StringComparer.OrdinalIgnoreCase);
            // If a curated name is provided by both a built-in component and a
            // third-party duplicate (for example two "Tree Statistics"
            // components), keep the built-in one in the curated prefix and let
            // the plugin duplicate rank in the normal fallback list.
            List<Entry> Match(string name){
                var matches=names[name].ToList();
                if(matches.Count<=1)return matches;
                var builtIn=matches.Where(e=>e.BuiltIn).ToList();
                return builtIn.Count>0?builtIn:matches;
            }
            var groups=new Dictionary<string,List<Entry>>();
            foreach(var p in presets){
                groups[p.Alias]=p.Next.SelectMany(Match).ToList();
                groups["-"+p.Alias]=p.Previous.SelectMany(Match).ToList();
            }
            return groups;
        }

        /// <summary>One type-family weight used by context suggestion scoring.</summary>
        struct KindWeight { internal EntryKind Mask; internal int Score; }
        static KindWeight[] Weights(params object[] pairs){
            var list=new KindWeight[pairs.Length/2];
            for(int i=0;i<list.Length;i++)list[i]=new KindWeight{Mask=(EntryKind)pairs[i*2],Score=(int)pairs[i*2+1]};
            return list;
        }
        static readonly KindWeight[] PtWeights=Weights(EntryKind.Point,100,EntryKind.Vector,85,EntryKind.Curve,75,EntryKind.Surface,65,EntryKind.Brep,60,EntryKind.Mesh,55,EntryKind.Intersect,45,EntryKind.Transform,45,EntryKind.Display,35,EntryKind.Params,20,EntryKind.Data,15,EntryKind.List,15,EntryKind.Tree,10,EntryKind.Number,10,EntryKind.Text,10,EntryKind.Interval,10);
        static readonly KindWeight[] CrWeights=Weights(EntryKind.Curve,100,EntryKind.Point,65,EntryKind.Surface,60,EntryKind.Brep,55,EntryKind.Transform,50,EntryKind.Intersect,50,EntryKind.Mesh,45,EntryKind.Vector,40,EntryKind.Display,35,EntryKind.Interval,20,EntryKind.Params,20,EntryKind.Data,15,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Number,10,EntryKind.Text,10);
        static readonly KindWeight[] DmWeights=Weights(EntryKind.Interval,100,EntryKind.Number,85,EntryKind.Vector,45,EntryKind.Curve,40,EntryKind.Surface,35,EntryKind.Brep,30,EntryKind.Mesh,30,EntryKind.Transform,30,EntryKind.Intersect,25,EntryKind.Params,25,EntryKind.Data,20,EntryKind.List,20,EntryKind.Tree,20,EntryKind.Text,10);
        static readonly KindWeight[] SfWeights=Weights(EntryKind.Surface,100,EntryKind.Brep,95,EntryKind.Curve,65,EntryKind.Mesh,55,EntryKind.Intersect,55,EntryKind.Transform,50,EntryKind.Display,40,EntryKind.Point,40,EntryKind.Vector,35,EntryKind.Params,25,EntryKind.Data,20,EntryKind.Number,15,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Text,10);
        static readonly KindWeight[] BrWeights=Weights(EntryKind.Surface,100,EntryKind.Brep,100,EntryKind.Curve,65,EntryKind.Intersect,60,EntryKind.Mesh,55,EntryKind.Transform,50,EntryKind.Display,40,EntryKind.Point,35,EntryKind.Vector,30,EntryKind.Params,25,EntryKind.Data,20,EntryKind.Number,15,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Text,10);
        static readonly KindWeight[] MeWeights=Weights(EntryKind.Mesh,100,EntryKind.Surface,55,EntryKind.Brep,55,EntryKind.Intersect,55,EntryKind.Curve,45,EntryKind.Transform,45,EntryKind.Display,40,EntryKind.Point,35,EntryKind.Vector,30,EntryKind.Params,20,EntryKind.Data,15,EntryKind.Number,15,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Text,10);
        static readonly KindWeight[] VcWeights=Weights(EntryKind.Vector,100,EntryKind.Point,75,EntryKind.Transform,60,EntryKind.Curve,55,EntryKind.Surface,45,EntryKind.Brep,40,EntryKind.Mesh,35,EntryKind.Intersect,35,EntryKind.Display,30,EntryKind.Number,25,EntryKind.Interval,20,EntryKind.Params,20,EntryKind.Data,15,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Text,10);
        static readonly KindWeight[] DpWeights=Weights(EntryKind.Display,100,EntryKind.Colour,100,EntryKind.Params,45,EntryKind.Data,35,EntryKind.Text,35,EntryKind.Vector,25,EntryKind.Surface,20,EntryKind.Curve,20,EntryKind.Mesh,20,EntryKind.Point,20,EntryKind.List,10,EntryKind.Tree,10,EntryKind.Number,10);
        static readonly KindWeight[] DaWeights=Weights(EntryKind.List,100,EntryKind.Tree,100,EntryKind.Data,95,EntryKind.Params,95,EntryKind.Text,90,EntryKind.Number,88);
        static readonly KindWeight[] NuWeights=Weights(EntryKind.Number,100,EntryKind.Interval,80,EntryKind.List,45,EntryKind.Data,40,EntryKind.Params,40,EntryKind.Vector,35,EntryKind.Curve,30,EntryKind.Text,30,EntryKind.Surface,25,EntryKind.Display,20,EntryKind.Transform,20,EntryKind.Point,15,EntryKind.Brep,20,EntryKind.Mesh,20,EntryKind.Tree,20);
        static readonly KindWeight[] LiWeights=Weights(EntryKind.List,100,EntryKind.Data,70,EntryKind.Params,60,EntryKind.Tree,55,EntryKind.Number,35,EntryKind.Text,30,EntryKind.Vector,20,EntryKind.Curve,20,EntryKind.Surface,20,EntryKind.Brep,20,EntryKind.Mesh,20,EntryKind.Display,15,EntryKind.Transform,15,EntryKind.Point,15);
        static readonly KindWeight[] DtWeights=Weights(EntryKind.Tree,100,EntryKind.Data,70,EntryKind.Params,55,EntryKind.List,45,EntryKind.Number,30,EntryKind.Text,25,EntryKind.Vector,15,EntryKind.Curve,15,EntryKind.Surface,15,EntryKind.Brep,15,EntryKind.Mesh,15,EntryKind.Display,10,EntryKind.Transform,10,EntryKind.Point,15);
        static readonly KindWeight[] TxWeights=Weights(EntryKind.Text,100,EntryKind.Data,55,EntryKind.Params,45,EntryKind.Display,35,EntryKind.List,30,EntryKind.Tree,20,EntryKind.Number,25,EntryKind.Vector,15,EntryKind.Curve,15,EntryKind.Surface,15,EntryKind.Mesh,15,EntryKind.Brep,15,EntryKind.Point,15,EntryKind.Transform,10);
        /// <summary>
        /// Returns a 0-100 relevance score for one catalog entry's type flags
        /// in the current socket context. Related geometry families stay above
        /// unrelated built-ins for geometry wires; data wires prefer list/tree,
        /// data/params, text and number operations in that order.
        /// </summary>
        internal static int MatchScore(string alias,EntryKind k){
            switch((alias??"").TrimStart('-').ToLowerInvariant()){
                case "pt":return Best(k,PtWeights);
                case "cr":return Best(k,CrWeights);
                case "dm":return Best(k,DmWeights);
                case "sf":return Best(k,SfWeights);
                case "br":return Best(k,BrWeights);
                case "me":return Best(k,MeWeights);
                case "vc":return Best(k,VcWeights);
                case "dp":return Best(k,DpWeights);
                case "da": {
                    bool geometry=(k&(EntryKind.Point|EntryKind.Vector|EntryKind.Curve|EntryKind.Surface|EntryKind.Brep|EntryKind.Mesh|EntryKind.Interval|EntryKind.Transform|EntryKind.Intersect|EntryKind.Display))!=0;
                    bool operations=(k&(EntryKind.Number|EntryKind.Text|EntryKind.List|EntryKind.Tree))!=0;
                    if(!operations && geometry)return 8;
                    return Best(k,DaWeights);
                }
                case "nu":return Best(k,NuWeights);
                case "li":return Best(k,LiWeights);
                case "dt":return Best(k,DtWeights);
                case "tx":return Best(k,TxWeights);
                default:return 0;
            }
        }
        /// <summary>Returns the highest score among the matching type-family weights.</summary>
        static int Best(EntryKind k,KindWeight[] weights){
            int best=0;
            for(int i=0;i<weights.Length;i++)if((k&weights[i].Mask)!=0 && weights[i].Score>best)best=weights[i].Score;
            return best;
        }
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
                Section=entry.Section,Info=entry.Info,Terms=entry.Terms,Kinds=entry.Kinds,BuiltIn=entry.BuiltIn,
                Recipe=entry.Recipe,Words=entry.Words,Compact=entry.Compact,Initials=entry.Initials,
                NameWords=entry.NameWords,SigInitials=entry.SigInitials,InfoWords=entry.InfoWords};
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
                   TermEquals(x.Terms,text,StringComparison.OrdinalIgnoreCase) ||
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
        /// <summary>True when any host-supplied terms contain an exact text match.</summary>
        static bool TermEquals(string[] terms,string text,StringComparison cmp){
            if(terms==null || string.IsNullOrWhiteSpace(text))return false;
            string q=text.Trim();
            foreach(var term in terms)
                if(!string.IsNullOrWhiteSpace(term) && string.Equals(term.Trim(),q,cmp))return true;
            return false;
        }
        /// <summary>True when any host-supplied term starts with the query text.</summary>
        static bool TermStartsWith(string[] terms,string text,StringComparison cmp){
            if(terms==null || string.IsNullOrWhiteSpace(text))return false;
            string q=text.Trim();
            foreach(var term in terms)
                if(!string.IsNullOrWhiteSpace(term) && term.Trim().StartsWith(q,cmp))return true;
            return false;
        }
        /// <summary>True when any host-supplied term contains the query text.</summary>
        static bool TermContains(string[] terms,string text,StringComparison cmp){
            if(terms==null || string.IsNullOrWhiteSpace(text))return false;
            string q=text.Trim();
            foreach(var term in terms)
                if(!string.IsNullOrWhiteSpace(term) && term.Trim().IndexOf(q,cmp)>=0)return true;
            return false;
        }
        /// <summary>
        /// Infers broad type families from host category, section and name
        /// metadata. The result is cached on the entry and used only for
        /// ordering empty-query suggestions, never for rejecting search hits.
        /// </summary>
        internal static EntryKind DetectKinds(Entry x){
            string words=" "+Fold(x.Category??"")+" "+Fold(x.Section??"")+" "+Fold(x.Name??"")+" ";
            bool Has(params string[] tokens){
                foreach(var token in tokens)if(words.Contains(" "+token+" "))return true;
                return false;
            }
            EntryKind k=EntryKind.None;
            if(Has("point","points"))k|=EntryKind.Point;
            if(Has("vector","vectors","amplitude","dot","cross","normal"))k|=EntryKind.Vector;
            if(Has("curve","curves","line","lines","polyline","polylines","arc","arcs","circle","circles","spline","splines","interpolate","interpolation"))k|=EntryKind.Curve;
            if(Has("surface","surfaces","loft","extrude","extrusion","subd","patch"))k|=EntryKind.Surface;
            if(Has("brep","breps","solid","solids","subd"))k|=EntryKind.Brep;
            if(Has("mesh","meshes"))k|=EntryKind.Mesh;
            if(Has("interval","intervals","domain","domains","bounds"))k|=EntryKind.Interval;
            if(Has("transform","transforms","move","rotate","rotation","scale","mirror","orient","array"))k|=EntryKind.Transform;
            if(Has("intersect","intersection","intersections","split","trim","union","difference"))k|=EntryKind.Intersect;
            if(Has("display","preview","colour","color","colors","colours","material","materials","shader","gradient","annotation","annotations"))k|=EntryKind.Display;
            if(Has("colour","color","colors","colours","gradient","swatch","material","shader"))k|=EntryKind.Colour;
            if(Has("number","numbers","math","maths","mathematics","range","series","operator","operators","arithmetic","statistic","statistics"))k|=EntryKind.Number;
            if(Has("text","texts","string","strings","concatenate","format"))k|=EntryKind.Text;
            if(Has("list","lists","cull","partition","shift","sort"))k|=EntryKind.List;
            if(Has("tree","trees","branch","branches","path","paths","flatten","graft","entwine","simplify"))k|=EntryKind.Tree;
            if(Has("data","panel","meta","value","values"))k|=EntryKind.Data;
            if(Has("params","param","parameter","parameters","input","slider","value","values","swatch"))k|=EntryKind.Params;
            // Host category/section names cover built-ins whose display name
            // does not repeat the type word (for example Curve/Division).
            string cat=Fold(x.Category??"");
            if(cat=="vector")k|=EntryKind.Vector;
            if(cat=="curve")k|=EntryKind.Curve;
            if(cat=="surface")k|=EntryKind.Surface;
            if(cat=="mesh")k|=EntryKind.Mesh;
            if(cat=="maths"||cat=="mathematics")k|=EntryKind.Number;
            if(cat=="sets"||cat=="data")k|=EntryKind.Data;
            if(cat=="params")k|=EntryKind.Params|EntryKind.Data;
            if(cat=="text")k|=EntryKind.Text;
            if(cat=="transform")k|=EntryKind.Transform;
            if(cat=="intersect")k|=EntryKind.Intersect;
            if(cat=="display"||cat=="annotations")k|=EntryKind.Display;
            return k;
        }
        /// <summary>
        /// Appends the remaining catalog after curated context suggestions,
        /// ordered by context type-family relevance, then built-in host
        /// components, then trimmed display name. Third-party components stay
        /// in the list and appear when they match a type better or when no
        /// built-in candidate remains.
        /// </summary>
        /// <summary>Catalog order: trimmed name, built-in before same-named plugin, category and ID.</summary>
        internal static int CompareCatalog(Entry a,Entry b){
            int c=StringComparer.OrdinalIgnoreCase.Compare((a.Name??"").Trim(),(b.Name??"").Trim());
            if(c!=0)return c;
            c=b.BuiltIn.CompareTo(a.BuiltIn);
            if(c!=0)return c;
            c=StringComparer.OrdinalIgnoreCase.Compare((a.Category??"").Trim(),(b.Category??"").Trim());
            if(c!=0)return c;
            return a.Id.CompareTo(b.Id);
        }
        internal static void SortCatalog(List<Entry> catalog)=>catalog.Sort(CompareCatalog);
        internal static List<Entry> RankSuggestions(List<Entry> catalog,List<Entry> curated,string contextAlias){
            var promoted=new HashSet<Entry>();
            var result=new List<Entry>(catalog.Count);
            if(curated!=null)foreach(var tip in curated)if(tip!=null && promoted.Add(tip))result.Add(tip);
            // Catalog is already ordered by trimmed name/built-in/category.
            // Bucket by integer type score and built-in flag so each context
            // build stays linear instead of sorting the whole catalog 27 times.
            var buckets=new List<Entry>[202];
            foreach(var entry in catalog){
                if(entry==null || promoted.Contains(entry))continue;
                int score=contextAlias==null?0:Context.MatchScore(contextAlias,entry.Kinds);
                if(score<0)score=0;else if(score>100)score=100;
                int key=score*2+(entry.BuiltIn?1:0);
                var bucket=buckets[key];
                if(bucket==null)buckets[key]=bucket=new List<Entry>();
                bucket.Add(entry);
            }
            for(int key=buckets.Length-1;key>=0;key--)
                if(buckets[key]!=null)result.AddRange(buckets[key]);
            return result;
        }
        /// <summary>Words ignored when building the significant-word acronym (Circle From Normal -> cnr).</summary>
        // "by" stays significant because people abbreviate Divide By Distance
        // as "dbd"; connecting words like From/Of/The are skipped (Circle From
        // Normal -> cnr).
        static readonly HashSet<string> FillerWords=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            "a","an","and","the","of","to","in","on","for","with","from","at","as","or","into","out","via","per"
        };
        /// <summary>Splits a name/description on whitespace only and lower-cases it, keeping punctuation inside a word.</summary>
        static string WhitespaceWords(string text){
            if(string.IsNullOrEmpty(text))return "";
            var parts=new List<string>();
            foreach(var raw in text.Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                string w=raw.TrimEnd('.',':',';',',').ToLowerInvariant();
                if(w.Length>0)parts.Add(w);
            }
            return string.Join(" ",parts);
        }
        /// <summary>Builds initials from the significant words of a name, skipping filler words such as From/By/Of.</summary>
        static string SignificantInitials(string name){
            var sb=new System.Text.StringBuilder();
            foreach(var raw in (name??"").Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                string w=raw.ToLowerInvariant();
                if(FillerWords.Contains(w))continue;
                char c=raw[0];
                if(char.IsLetterOrDigit(c))sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
        /// <summary>True when every query token appears as a whole whitespace-delimited word in the folded text.</summary>
        static bool WholeWordsContain(string foldedText,string[] tokens){
            if(string.IsNullOrEmpty(foldedText) || tokens==null || tokens.Length==0)return false;
            string padded=" "+foldedText+" ";
            foreach(var token in tokens)if(padded.IndexOf(" "+token+" ",StringComparison.Ordinal)<0)return false;
            return true;
        }
        static int WordCount(string text)=>(text??"").Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries).Length;
        internal static void Index(Entry x){
            if(x.Words!=null)return;
            string words=Fold(x.Name);
            x.Kinds=DetectKinds(x);
            x.Compact=words.Replace(" ","");
            x.Initials=string.Concat(words.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Select(w=>w[0]));
            // Content-aware keys used for typed queries: whole name words
            // ("World Z" for "z", never "Beta(z,w)") and significant-word
            // acronyms ("Circle From Normal" -> "cnr").
            x.NameWords=WhitespaceWords(x.Name);
            x.SigInitials=SignificantInitials(x.Name);
            x.InfoWords=WhitespaceWords(x.Info);
            string extra="";
            if((x.Name??"").Contains("|") || words.Contains("intersect"))extra+=" intersect intersection";
            if(words.Contains("union") || words.Contains("difference") || words.Contains("intersection") ||
               words=="and" || words=="or" || words=="xor" || words=="not")extra+=" boolean";
            x.Words=words+" "+Fold(x.Nick)+extra;
            // Host aliases and symbols are also indexed as words so multi-word
            // or multi-token queries can match them through the normal path.
            if(x.Terms!=null)foreach(var term in x.Terms)
                if(!string.IsNullOrWhiteSpace(term))x.Words+=" "+Fold(term);
        }
        /// <summary>
        /// Shared query entry point used by hosts that own context membership.
        /// Parses an optional @context token, lets the host filter the entry
        /// set for that context, then runs the normal text search on the rest.
        /// Unknown contexts resolve to no results rather than unfiltered data.
        /// </summary>
        internal static IEnumerable<Entry> Find(IEnumerable<Entry> entries,string query,Func<string,IEnumerable<Entry>> contextFilter)
        {
            if(entries==null)return Enumerable.Empty<Entry>();
            var syntax=QueryGrammar.Parse(query);
            var source=entries;
            if(syntax.Context!=null)
            {
                source=contextFilter==null?null:contextFilter(syntax.Context);
                if(source==null)return Enumerable.Empty<Entry>();
            }
            return Find(source,syntax.Text);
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
            // Weight tiers for typed text, highest first:
            // 10 exact Name/Nick/verified term, 9 compact exact, 8 whole name word(s)
            // or significant-word acronym (content-aware, general), 6 prefix,
            // 5 plain initials, 4 whole words in the host description (Info),
            // 3 substring, 2 all tokens somewhere. Equal weights fall back to
            // learned priority, then shorter names (fewer words), then name.
            int Score(Entry x){
                if(q.Length==0)return 1;
                if(string.Equals(x.Name,q,cmp)||string.Equals(x.Nick,q,cmp)||TermEquals(x.Terms,q,cmp))return 10;
                Index(x);
                if(compact.Length>=2 && x.Compact==compact)return 9;
                if(WholeWordsContain(x.NameWords,tokens))return 8;
                if(compact.Length>=2 && x.SigInitials==compact)return 8;
                if((x.Name??"").StartsWith(q,cmp)||TermStartsWith(x.Terms,q,cmp))return 6;
                if(compact.Length>=2 && x.Initials==compact)return 5;
                if(WholeWordsContain(x.InfoWords,tokens))return 4;
                if((x.Name??"").IndexOf(q,cmp)>=0 || (x.Nick??"").IndexOf(q,cmp)>=0 || TermContains(x.Terms,q,cmp))return 3;
                if(compact.Length<2)return 0;
                if(x.Compact.StartsWith(compact,StringComparison.Ordinal))return 3;
                foreach(string token in tokens)if(!x.Words.Contains(token))return 0;
                foreach(string token in numeric){
                    // Numeric tokens must end at a word boundary; "Row 4"
                    // must not match "Row 42" just because " 4" is a prefix.
                    string padded=" "+x.Words+" ";
                    int at=padded.IndexOf(" "+token,StringComparison.Ordinal);
                    while(at>=0 && at+token.Length+1<padded.Length && char.IsDigit(padded[at+token.Length+1]))
                        at=padded.IndexOf(" "+token,at+1,StringComparison.Ordinal);
                    if(at<0)return 0;
                }
                return 2;
            }
            return entries.Select(x=>(Item:x,Weight:Score(x))).Where(x=>x.Weight>0)
                .OrderByDescending(x=>x.Weight)
                .ThenByDescending(x=>x.Item.Priority)
                // Whole-word ties prefer the shorter name ("World Z" before
                // "Split Box Z"); prefix/substring matches keep the historical
                // alphabetical order ("Divide By Count" before "Divide Randomly").
                .ThenBy(x=>x.Weight==8?WordCount(x.Item.Name):0)
                .ThenBy(x=>x.Item.Name,StringComparer.OrdinalIgnoreCase).Select(x=>x.Item);
        }
        /// <summary>
        /// Appends host-native search hits that the shared matcher did not already
        /// return, preserving the host's own order. The host search acts as an
        /// enrichment/oracle for plain typed text; shared exact, whole-word,
        /// acronym and description matches keep their stronger ranking above it.
        /// </summary>
        internal static List<Entry> AppendNative(List<Entry> local,IEnumerable<Entry> native){
            var result=new List<Entry>(local??new List<Entry>());
            if(native==null)return result;
            var seenIds=new HashSet<Guid>();
            var seenEntries=new HashSet<Entry>();
            foreach(var e in result){
                if(e==null)continue;
                if(e.Id!=Guid.Empty)seenIds.Add(e.Id);else seenEntries.Add(e);
            }
            foreach(var e in native){
                if(e==null)continue;
                // Catalog entries dedupe by host ID; synthetic/test entries
                // without an ID dedupe by reference so the same object is not
                // appended twice.
                if(e.Id!=Guid.Empty){if(!seenIds.Add(e.Id))continue;}
                else if(!seenEntries.Add(e))continue;
                result.Add(e);
            }
            return result;
        }
    }
}



