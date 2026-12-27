// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper2.Components;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;

namespace WireSensei.GH2
{
    /// <summary>
    /// Verified Rhino 9.2 GH2 component IDs, zero-based socket rules, search
    /// aliases/symbols and host context filters. Every ID was checked against
    /// the live GH2 catalog; GH1 GUIDs are never reused here.
    /// </summary>
    internal static class NativeRules
    {
        static readonly Guid Divide=new Guid("00000000-f026-4bc0-9d46-37098f6b19fe");
        // GH2's Circle From Normal is the successor of GH1's "Circle CNR"
        // (centre, normal, radius); the legacy abbreviation is a verified alias.
        static readonly Guid CircleFromNormal=new Guid("00000000-1551-4a5f-bb5a-7c63251322bd");
        static readonly Guid Polyline=new Guid("00000000-6aaa-4a27-833e-f663e666b121");
        static readonly Guid Dissect=new Guid("00000000-56a6-4f0c-bee7-d268169d91d2");
        static readonly Guid Through=new Guid("00000000-8dbc-465b-9adb-196db360f8ff");
        static readonly Guid Control=new Guid("00000000-bf8e-455a-8d11-f53cc483bf52");
        static readonly Guid Resize=new Guid("00000000-ddc3-47ff-a618-05404e9d7971");
        static readonly Guid Flip=new Guid("00000000-1dff-45db-866d-8081830136cd");
        static readonly Guid Parts=new Guid("00000000-f2a4-416a-ac67-cd1348033314");
        static readonly Guid Split=new Guid("00000000-a967-4299-a1d5-dae969aea395");
        static readonly Guid ShatterCurve=new Guid("00000000-808a-4862-ae81-785a8b4c959e");
        static readonly Guid Evaluate=new Guid("00000000-e97e-4a5b-9a83-1e0a9d953b0d");
        static readonly Guid Point=new Guid("00000000-b15a-45b0-bcc2-10631a570cc6");
        static readonly Guid Ends=new Guid("00000000-d709-4236-83cd-7d5af8dafbf3");
        // GH2 operator components used by verified symbol aliases.
        static readonly Guid Addition=new Guid("00000000-a9e2-4ef6-a4d8-a8f87f93757f");
        static readonly Guid Subtraction=new Guid("00000000-4df7-44d6-b140-3ab347045980");
        static readonly Guid Multiplication=new Guid("00000000-e4fe-4f60-b2b5-28a52b3047ca");
        static readonly Guid Division=new Guid("00000000-5c63-43e7-8740-9f9a14ed2a45");
        static readonly Guid GreaterThan=new Guid("00000000-a7fe-4edf-b07f-c55602ce3c88");
        static readonly Guid LessThan=new Guid("00000000-741d-4a04-8f21-9f0eb4f41550");
        // Verified GH2 components used by the @pt context token.
        static readonly Guid Distance=new Guid("00000000-e9e2-4ab0-b3de-831b9afbe05a");
        static readonly Guid PullPoint=new Guid("00000000-801d-43e6-a3e4-2d3bcd04aebb");
        static readonly Guid Line2Points=new Guid("00000000-2dc1-4223-9ebd-f20a3d8d7256");
        static readonly Guid Area=new Guid("00000000-c01e-43e0-8408-5233a9ea9a0c");
        // Additional verified owners/targets for the widened socket-rule coverage.
        static readonly Guid LineParameter=new Guid("00000000-237b-43b1-8f6e-728f76a883a7");
        static readonly Guid NurbsSurface=new Guid("00000000-776d-452f-a3dd-d069639b0869");
        static readonly Guid LengthMeasure=new Guid("00000000-a938-44e4-94e4-c3a24910b005");
        static readonly Guid DivideInterval=new Guid("00000000-8c44-424b-baa6-104432354047");
        static readonly Guid NumericBounds=new Guid("00000000-c83f-4be9-86af-3c5e0bb47ca5");
        static readonly Guid RemapNumber=new Guid("00000000-3aa6-4658-b743-b3f44e18d6a8");
        static readonly Guid RangeApproximate=new Guid("00000000-c862-41f8-9d04-ecf52b77df3c");
        static readonly Guid Move=new Guid("00000000-66ce-4411-a8c7-d145bc30fd36");

        /// <summary>
        /// Verified GH2 component ID to search aliases/symbols. The first term
        /// also fills Entry.Nick for the palette's exact-tip shortcut; all terms
        /// are searched through Entry.Terms. Symbols are matched only to their
        /// verified GH2 operator components and are unique in this table.
        /// </summary>
        internal static readonly Dictionary<Guid,string[]> Aliases=new Dictionary<Guid,string[]>{
            {Divide,new[]{"Divide Curve"}},
            {Polyline,new[]{"Polyline"}},
            {Dissect,new[]{"Deconstruct Point"}},
            {Through,new[]{"Interpolate"}},
            {Control,new[]{"Nurbs Curve"}},
            {Resize,new[]{"Amplitude"}},
            {Flip,new[]{"Reverse Vector"}},
            {Parts,new[]{"Deconstruct Vector"}},
            // GH2 has a real Shatter Curve; the old 0.2.7 alias to Split Curve
            // was misleading because Split Curve splits at one locus only.
            {ShatterCurve,new[]{"Shatter"}},
            {CircleFromNormal,new[]{"cnr"}},
            {Point,new[]{"Construct Point"}},
            {Ends,new[]{"End Points"}},
            {new Guid("00000000-984c-4141-ab95-3491434e7569"),new[]{"Number Slider"}},
            // GH1-style operator symbols mapped only to active GH2 components.
            {Addition,new[]{"+"}},
            {Subtraction,new[]{"-"}},
            {Multiplication,new[]{"*","\u00D7"}},
            {Division,new[]{"/","\u00F7"}},
            {GreaterThan,new[]{">"}},
            {LessThan,new[]{"<"}}
        };

        /// <summary>Point-context components used for forward @pt swipes; verified GH2 IDs only.</summary>
        static readonly Guid[] PointNext={Dissect,Distance,PullPoint,Polyline,Through,Line2Points};
        /// <summary>Point-context components used when @pt is typed in a reverse drag.</summary>
        static readonly Guid[] PointPrevious={Point,Divide,Evaluate,Ends,Area};

        /// <summary>
        /// Registers socket-specific suggestions by zero-based port index and
        /// context alias. Every target ID is a verified visible GH2 component;
        /// the list keeps its deterministic priority order.
        /// </summary>
        internal static void Register(SocketSuggestions rules)
        {
            rules.Add(Divide,0,"pt",Polyline,Through,Control,Dissect);
            rules.Add(Divide,1,"vc",Resize,Flip,Parts);
            // Divide.Loci yields a twig of curve loci; Shatter Curve consumes
            // that twig and is the verified GH1-Shatter analogue. Split Curve
            // remains a secondary single-locus option.
            rules.Add(Divide,2,"da",ShatterCurve,Split,Evaluate);
            rules.Add(Divide,0,"-cr",Through,Control);
            rules.Add(Evaluate,0,"pt",Dissect,Polyline);
            rules.Add(Evaluate,1,"vc",Resize,Flip,Parts);
            rules.Add(Evaluate,1,"-da",Divide);
            rules.Add(Split,1,"-da",Divide);
            rules.Add(ShatterCurve,1,"-da",Divide);
            foreach(var owner in new[]{Polyline,Through,Control,Dissect})
                rules.Add(owner,0,"-pt",Divide,Point,Evaluate);
            foreach(var owner in new[]{Resize,Flip,Parts})
                rules.Add(owner,0,"-vc",Divide,Evaluate);
            // Widen verified socket coverage with common GH1 rule intents that
            // map onto real installed GH2 components. Port 0 is the primary
            // output of each owner; every target ID was verified in the live
            // GH2 catalog before being added here.
            rules.Add(LineParameter,0,"cr",Divide,Evaluate,LengthMeasure,Ends);
            rules.Add(Control,0,"cr",Divide,Evaluate,LengthMeasure);
            rules.Add(LengthMeasure,0,"nu",NumericBounds,RemapNumber,Point);
            rules.Add(DivideInterval,0,"dm",RemapNumber,NumericBounds,RangeApproximate);
            rules.Add(NumericBounds,0,"dm",RemapNumber,DivideInterval,RangeApproximate);
            rules.Add(Dissect,0,"pt",Point,Move,Polyline,Divide);
            rules.Add(Distance,0,"nu",NumericBounds,RemapNumber,Point);
            rules.Add(NurbsSurface,0,"sf",Divide,Evaluate);
        }

        /// <summary>
        /// Looks up socket tips for the live parameter's owning component. The
        /// proxy ID identifies the component class; port index and context pick
        /// the right verified target list.
        /// </summary>
        internal static Entry[] Tips(ResultCache cache,IParameter port,Context context,bool reverse)
        {
            var owner=port.ParentObject as Component;
            if(owner==null)return null;
            var proxy=ObjectProxies.FindByType(owner.GetType());
            if(proxy==null)return null;
            var p=owner.Parameters;
            int index=reverse?p.IndexOfInput(port):p.IndexOfOutput(port);
            return cache.Tips(proxy.Id,index,context,reverse);
        }

        /// <summary>
        /// Filters catalog entries for a leading @context token using verified
        /// GH2 chapter/section metadata (and verified IDs for @pt). A leading
        /// colon (@:cr, @:nu, …) requests the shared GH1 curated directional
        /// list instead of the chapter: entries are matched by component name
        /// or verified alias in the curated order, and only installed matches
        /// are returned. Unknown tokens resolve to no results.
        /// </summary>
        internal static IEnumerable<Entry> FilterContext(IEnumerable<Entry> entries,string alias,bool reverse,bool curated=false)
        {
            if(entries==null || string.IsNullOrWhiteSpace(alias))return null;
            alias=alias.Trim().TrimStart(':').ToLowerInvariant();
            if(curated)
            {
                var preset=Context.ByAlias(alias);
                if(preset!=null)return ByCuratedNames(entries,reverse?preset.Previous:preset.Next);
                return Enumerable.Empty<Entry>();
            }
            switch(alias)
            {
                case "cr":return ByChapter(entries,"Curve");
                case "tr":return ByChapter(entries,"Transform");
                case "sf":return ByChapter(entries,"Surface");
                // GH2 groups surfaces and Breps in the Surface chapter.
                case "br":return ByChapter(entries,"Surface");
                case "me":return ByChapter(entries,"Mesh");
                case "vc":return ByChapter(entries,"Vector");
                case "dp":return ByChapter(entries,"Display");
                case "nu":return ByChapter(entries,"Maths");
                case "tx":return ByChapter(entries,"Text");
                // Data and Params together cover GH1's Data context.
                case "da":return entries.Where(e=>string.Equals(e.Category,"Data",StringComparison.OrdinalIgnoreCase) ||
                                                   string.Equals(e.Category,"Params",StringComparison.OrdinalIgnoreCase));
                case "dt":return entries.Where(e=>string.Equals(e.Category,"Data",StringComparison.OrdinalIgnoreCase) &&
                                                   string.Equals(e.Section,"Tree",StringComparison.OrdinalIgnoreCase));
                // Lists cover Data list/order/filter/set branches; Tree stays in @dt.
                case "li":return entries.Where(e=>string.Equals(e.Category,"Data",StringComparison.OrdinalIgnoreCase) &&
                                                   !string.Equals(e.Section,"Tree",StringComparison.OrdinalIgnoreCase));
                // GH2 renamed domains to intervals; this is its verified chapter/section.
                case "dm":return entries.Where(e=>string.Equals(e.Category,"Vector",StringComparison.OrdinalIgnoreCase) &&
                                                   string.Equals(e.Section,"Interval",StringComparison.OrdinalIgnoreCase));
                case "pt":
                    var ids=new HashSet<Guid>(reverse?PointPrevious:PointNext);
                    return entries.Where(e=>ids.Contains(e.Id));
                default:return null;
            }
        }

        /// <summary>True when an entry's GH2 chapter equals the requested chapter.</summary>
        static IEnumerable<Entry> ByChapter(IEnumerable<Entry> entries,string chapter)
        {
            return entries.Where(e=>string.Equals(e.Category,chapter,StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Maps one GH1 curated component name onto the installed GH2 catalog:
        /// an entry matches when its GH2 name equals the curated name, or when
        /// the name is one of its verified aliases (for example the GH1 name
        /// “Deconstruct Point” is an alias of GH2 “Dissect Point”). Missing
        /// names are skipped so only installed matches appear, in curated order.
        /// </summary>
        static IEnumerable<Entry> ByCuratedNames(IEnumerable<Entry> entries,IEnumerable<string> names)
        {
            var list=entries as List<Entry>??entries.ToList();
            var seen=new HashSet<Guid>();
            foreach(var name in names)
            {
                if(string.IsNullOrWhiteSpace(name))continue;
                Entry found=null;
                foreach(var entry in list)
                {
                    if(entry==null || entry.Id==Guid.Empty || seen.Contains(entry.Id))continue;
                    if(string.Equals(entry.Name,name,StringComparison.OrdinalIgnoreCase) ||
                       (entry.Terms!=null && entry.Terms.Any(t=>string.Equals(t,name,StringComparison.OrdinalIgnoreCase))))
                    {
                        found=entry;
                        break;
                    }
                }
                if(found!=null)
                {
                    seen.Add(found.Id);
                    yield return found;
                }
            }
        }
    }
}
