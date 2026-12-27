// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Parameters;
using Grasshopper2.Types;
using Grasshopper2.Types.Conversion;
using Grasshopper2.Types.Fields;
using Rhino.Geometry;

namespace WireSensei.GH2
{
    /// <summary>
    /// Named strength of one compatibility result. The numeric score is kept
    /// for deterministic ordering and trace output; the tier explains why a
    /// match ranks where it does.
    /// </summary>
    internal enum CompatibilityTier
    {
        /// <summary>No safe automatic connection.</summary>
        None,
        /// <summary>Identical declared type.</summary>
        Exact,
        /// <summary>Source is assignable to the declared target type.</summary>
        Subtype,
        /// <summary>Target is a broad Curve/Surface broker family member.</summary>
        Broker,
        /// <summary>Safe numeric widening or toggle-to-number match.</summary>
        Numeric,
        /// <summary>GH2 Direct conversion into an abstract family such as Field.</summary>
        SemanticWrapper,
        /// <summary>Concrete data into a generic/untyped sink.</summary>
        Wildcard,
        /// <summary>Generic/untyped source into a generic/untyped sink (strongest wildcard direction).</summary>
        WildcardPair,
        /// <summary>Generic/untyped source into a typed socket (weakest; chosen only when unique or named).</summary>
        LooseSource,
        /// <summary>Last-resort Direct concrete interpretation (for example Point to Vector).</summary>
        DirectConversion,
        /// <summary>Last-resort Fair concrete interpretation.</summary>
        FairConversion
    }

    /// <summary>
    /// Result of comparing one source and one target contract. Score controls
    /// ranking; Tier, Merit and Reason make the decision explainable.
    /// </summary>
    internal sealed class Compatibility
    {
        /// <summary>Numeric score used by candidate ranking.</summary>
        internal int Score;
        /// <summary>Named ranking tier for diagnostics.</summary>
        internal CompatibilityTier Tier;
        /// <summary>GH2 conversion merit when a ConversionServer action was used.</summary>
        internal Merit? Merit;
        /// <summary>GH2 conversion explanation when a ConversionServer action was used.</summary>
        internal string Explanation;
        /// <summary>Short reason shown in decision traces and no-wire reports.</summary>
        internal string Reason;
    }

    /// <summary>
    /// One free candidate socket and its compatibility result for a decision.
    /// </summary>
    internal sealed class ConnectionCandidate
    {
        /// <summary>The candidate parameter on the object being placed.</summary>
        internal IParameter Port;
        /// <summary>Contract snapshot of the candidate socket itself.</summary>
        internal SocketContract Contract;
        /// <summary>Compatibility in data-flow order for this candidate.</summary>
        internal Compatibility Fit;
    }

    /// <summary>
    /// Complete result of choosing a socket for one placement. Chosen is null
    /// when no socket should be wired; Candidates keeps every free socket and
    /// its reason for test assertions and decision traces.
    /// </summary>
    internal sealed class ConnectionDecision
    {
        /// <summary>Selected socket, or null when the object should be placed without a wire.</summary>
        internal IParameter Chosen;
        /// <summary>Highest score among free candidates, or zero.</summary>
        internal int BestScore;
        /// <summary>All free candidate sockets with their compatibility results.</summary>
        internal List<ConnectionCandidate> Candidates;
        /// <summary>Short one-line summary suitable for Rhino command history.</summary>
        internal string Summary;

        /// <summary>
        /// Formats the complete decision for tests and optional diagnostics:
        /// origin contract, every free candidate with score and reason, and the
        /// final chosen or rejected result.
        /// </summary>
        internal string FormatTrace(IParameter origin, bool reverse)
        {
            var text=new StringBuilder();
            var originContract=origin==null?null:SocketContract.From(origin);
            text.Append("origin ").Append(origin==null?"(null)":origin.Nomen.Name)
                .Append(" [").Append(originContract==null?"(null)":originContract.Describe()).AppendLine("]");
            foreach(var candidate in Candidates??new List<ConnectionCandidate>())
            {
                text.Append("  ").Append(candidate.Port.Nomen.Name).Append(reverse?" <- ":" -> ");
                if(candidate.Fit.Score>0)
                    text.Append(candidate.Fit.Score).Append(' ').Append(candidate.Fit.Tier).Append(" | ");
                text.AppendLine(candidate.Fit.Reason);
            }
            text.Append("result: ").Append(Chosen==null?"no wire":Chosen.Nomen.Name)
                .Append(" | ").Append(Summary);
            return text.ToString();
        }
    }

    /// <summary>
    /// Native Grasshopper 2 compatibility policy. It separates three things:
    /// the live contract of each socket, how strongly the source fits the
    /// target, and the human-readable reason. Exact/family matches rank above
    /// safe numeric widening, semantic Field wrappers, generic sockets and
    /// finally weak concrete reinterpretations. Weak ties remain unconnected.
    /// </summary>
    internal static class ConnectionPolicy
    {
        /// <summary>Score for identical concrete source and target types.</summary>
        internal const int ExactScore=100;
        /// <summary>Score when the target type is an assignable base of the source.</summary>
        internal const int SubtypeScore=95;
        /// <summary>Score when a broad Curve/Surface parameter accepts the source.</summary>
        internal const int BrokerScore=90;
        /// <summary>Score for safe numeric widening or toggle-to-number matches.</summary>
        internal const int NumericScore=85;
        /// <summary>Score for a GH2 Direct conversion into an abstract family such as Field.</summary>
        internal const int SemanticWrapperScore=80;
        /// <summary>Score for a generic/untyped source into a generic/untyped sink (strongest wildcard direction).</summary>
        internal const int WildcardPairScore=76;
        /// <summary>Score for concrete data into a generic/untyped sink (the normal fallback).</summary>
        internal const int WildcardScore=70;
        /// <summary>Score for a generic/untyped source into a typed socket (weakest; only when unique or socket-name matched).</summary>
        internal const int LooseSourceScore=20;
        /// <summary>Score for a last-resort Direct concrete reinterpretation.</summary>
        internal const int DirectScore=50;
        /// <summary>Score for a last-resort Fair concrete reinterpretation.</summary>
        internal const int FairScore=30;

        /// <summary>
        /// Compares two live GH2 parameters in data-flow order. Returns a
        /// zero-score Compatibility when the source should not be auto-wired.
        /// </summary>
        internal static Compatibility Evaluate(IParameter source,IParameter target)
        {
            if(source==null || target==null)return None("missing socket");
            return Evaluate(SocketContract.From(source),SocketContract.From(target));
        }

        /// <summary>
        /// Numeric compatibility score for one parameter pair. Kept as a small
        /// helper for tests and diagnostics; production uses Evaluate so the
        /// tier and reason are available.
        /// </summary>
        internal static int Score(IParameter source,IParameter target)=>Evaluate(source,target).Score;

        /// <summary>
        /// Compares two already-read contracts. The order of checks is the
        /// policy: exact/subtype, broker family, numeric widening, then the
        /// Field/abstract semantic rules, then generic sockets and only finally
        /// concrete conversions.
        /// </summary>
        internal static Compatibility Evaluate(SocketContract source,SocketContract target)
        {
            if(source==null || target==null)return None("missing socket contract");
            var from=source.DeclaredType;
            var to=target.DeclaredType;

            // Step 1: untyped sockets are wildcards, but the direction matters.
            // A generic source into a generic sink is the clearest match (for
            // example Scale.Shape -> Weave.List 0 rather than the typed Pattern
            // socket, which only accepted it before because both tied at the
            // same wildcard score). Concrete data into a generic sink is the
            // usual fallback; a generic source into a typed socket is weakest
            // and only wins when it is the single candidate or the socket name
            // matches (see Choose step 4, which leaves weak ties unconnected).
            if(from==null && to==null)
                return Fit(WildcardPairScore,CompatibilityTier.WildcardPair,"generic/untyped source into generic/untyped sink");
            if(to==null)
                return Fit(WildcardScore,CompatibilityTier.Wildcard,"generic/untyped socket carries any data");
            if(from==null)
                return Fit(LooseSourceScore,CompatibilityTier.LooseSource,"generic/untyped source into typed "+to.Name+" (weak; unique or named only)");

            // Step 2: identical or assignable concrete types are strongest.
            if(from==to)return Fit(ExactScore,CompatibilityTier.Exact,"exact type "+from.Name);
            if(to.IsAssignableFrom(from))return Fit(SubtypeScore,CompatibilityTier.Subtype,from.Name+" is a "+to.Name);

            // Step 3: broad Curve/Surface parameters use their GH2 brokers.
            if(target.Family==SocketFamily.CurveBroker && CurveLike(from))
                return Fit(BrokerScore,CompatibilityTier.Broker,"Curve broker accepts "+from.Name);
            if(target.Family==SocketFamily.SurfaceBroker && SurfaceLike(from,target))
                return Fit(BrokerScore,CompatibilityTier.Broker,"Surface broker accepts "+from.Name+
                    (from==typeof(Mesh)?" (AcceptMeshes)":""));

            // Step 4: safe numeric widening and the established toggle-to-number
            // case stay below exact/family matches but above generic sockets.
            if(IsNumeric(from) && IsNumeric(to))
                return Fit(NumericScore,CompatibilityTier.Numeric,"numeric widening "+from.Name+" -> "+to.Name);
            if(from==typeof(bool) && (to==typeof(int) || to==typeof(double)))
                return Fit(NumericScore,CompatibilityTier.Numeric,"toggle to number "+from.Name+" -> "+to.Name);

            // Step 5: Field sockets need explicit semantic handling because
            // Vector3d -> Field and Vector3d -> Point3d are both Direct in GH2.
            // A vector becomes a constant vector field only on an unhinted Field;
            // plain numbers/booleans only feed a scalar-hinted Field. This keeps
            // an unhinted Field such as Line Span.Span from accepting a scalar
            // by accident while allowing Resize Vector.Vector to wire correctly.
            if(target.Family==SocketFamily.Field)return EvaluateFieldSource(source,target,from,to);

            // Step 6: other abstract family targets (for example Field-like
            // abstractions in future GH2 builds) receive the same wrapper
            // priority over concrete reinterpretations.
            if(target.Flavour==TypeFlavour.Abstract)
            {
                var wrapper=Conversion(from,to);
                if(wrapper!=null)
                {
                    if(wrapper.Merit==Merit.Direct)
                        return ConversionFit(SemanticWrapperScore,CompatibilityTier.SemanticWrapper,wrapper,"abstract family wrapper");
                    if(wrapper.Merit==Merit.Fair)
                        return ConversionFit(FairScore,CompatibilityTier.FairConversion,wrapper,"weak abstract family wrapper");
                    return None("GH2 "+wrapper.Merit+" conversion into abstract family is too weak");
                }
            }

            // Step 7: last-resort concrete conversions. Only Direct and Fair are
            // considered; Plausible/Strange/Weird/Zilch are rejected.
            return EvaluateConversion(from,to);
        }

        /// <summary>
        /// Applies the Field contract policy: vector to an unhinted Field is a
        /// constant vector field; scalar/boolean to a scalar-hinted Field is a
        /// constant scalar field; ambiguous combinations stay unconnected.
        /// </summary>
        static Compatibility EvaluateFieldSource(SocketContract source,SocketContract target,Type from,Type to)
        {
            if(from==typeof(Vector3d))
            {
                if(target.HasScalarFieldHint)
                    return None("vector cannot enter a scalar-hinted Field socket");
                var action=Conversion(from,to);
                if(action!=null && action.Merit==Merit.Direct)
                    return ConversionFit(SemanticWrapperScore,CompatibilityTier.SemanticWrapper,action,"constant vector field");
                return None(action==null?"no GH2 vector-to-Field conversion":"GH2 "+action.Merit+" vector-to-Field conversion is too weak");
            }
            if(IsScalarFieldSource(from))
            {
                if(!target.HasScalarFieldHint)
                    return None("plain scalar/boolean cannot enter an unhinted Field socket");
                var action=Conversion(from,to);
                if(action==null)return None("no GH2 scalar-to-Field conversion");
                if(action.Merit==Merit.Direct)
                    return ConversionFit(SemanticWrapperScore,CompatibilityTier.SemanticWrapper,action,"constant scalar field");
                if(action.Merit==Merit.Fair)
                    return ConversionFit(FairScore,CompatibilityTier.FairConversion,action,"weak scalar Field conversion");
                return None("GH2 "+action.Merit+" scalar-to-Field conversion is too weak");
            }
            return None("source type has no clear Field meaning");
        }

        /// <summary>
        /// Handles last-resort concrete conversions from GH2's public
        /// ConversionServer.FindConversion API. Plausible/Strange/Weird/Zilch
        /// merits are deliberately rejected for automatic wiring.
        /// </summary>
        static Compatibility EvaluateConversion(Type from,Type to)
        {
            var action=Conversion(from,to);
            if(action==null)return None("no GH2 conversion");
            if(action.Merit==Merit.Direct)
                return ConversionFit(DirectScore,CompatibilityTier.DirectConversion,action,"Direct reinterpretation");
            if(action.Merit==Merit.Fair)
                return ConversionFit(FairScore,CompatibilityTier.FairConversion,action,"Fair reinterpretation");
            return None("GH2 "+action.Merit+" conversion is too weak");
        }

        /// <summary>
        /// Queries GH2's public conversion lookup for a type pair. Failures are
        /// treated as no conversion so a host update cannot break placement.
        /// </summary>
        static ConversionAction Conversion(Type from,Type to)
        {
            try{return ConversionServer.FindConversion(from,to);}
            catch(Exception){return null;}
        }

        /// <summary>Builds a non-conversion compatibility result.</summary>
        static Compatibility Fit(int score,CompatibilityTier tier,string reason)
        {
            return new Compatibility{Score=score,Tier=tier,Reason=reason};
        }

        /// <summary>
        /// Builds a conversion-backed compatibility result and preserves GH2's
        /// merit and explanation for the decision trace.
        /// </summary>
        static Compatibility ConversionFit(int score,CompatibilityTier tier,ConversionAction action,string label)
        {
            var explanation=action.Explanation??"";
            return new Compatibility
            {
                Score=score,
                Tier=tier,
                Merit=action.Merit,
                Explanation=explanation,
                Reason=label+": GH2 "+action.Merit+(explanation.Length==0?"":" - "+explanation)
            };
        }

        /// <summary>Builds a zero-score compatibility with a readable rejection reason.</summary>
        static Compatibility None(string reason)
        {
            return new Compatibility{Score=0,Tier=CompatibilityTier.None,Reason=reason};
        }

        /// <summary>True when the type is a curve-like Rhino primitive accepted by CurveBroker.</summary>
        static bool CurveLike(Type type)
        {
            return typeof(Curve).IsAssignableFrom(type) || type==typeof(Line) || type==typeof(Polyline) ||
                type==typeof(Circle) || type==typeof(Arc) || type==typeof(Rectangle3d) ||
                type==typeof(Triangle3d) || type==typeof(Grasshopper2.Types.Shapes.Triangle);
        }

        /// <summary>
        /// True when the type is accepted by SurfaceBroker. Meshes are only
        /// accepted when the concrete SurfaceParameter has AcceptMeshes enabled.
        /// </summary>
        static bool SurfaceLike(Type type,SocketContract target)
        {
            if(typeof(Surface).IsAssignableFrom(type) || type==typeof(Brep) || type==typeof(SubD))return true;
            return type==typeof(Mesh) && target.SurfaceAcceptsMeshes;
        }

        /// <summary>
        /// True when an output contract can supply a quick-created Expression's
        /// numeric variable input: a concrete numeric/toggle type or an untyped
        /// generic output. Concrete non-numeric data (curves, geometry, text)
        /// must not wire into the wildcard GH2 Expression socket by fallback.
        /// </summary>
        internal static bool CanFeedExpression(IParameter source)
        {
            if(source==null)return false;
            var contract=SocketContract.From(source);
            if(contract.DeclaredType==null || contract.IsWildcard)return true;
            var type=contract.DeclaredType;
            return IsNumeric(type) || type==typeof(bool);
        }

        /// <summary>True for the built-in numeric types treated as safe widening candidates.</summary>
        static bool IsNumeric(Type type)
        {
            return type==typeof(byte) || type==typeof(sbyte) || type==typeof(short) || type==typeof(ushort) ||
                type==typeof(int) || type==typeof(uint) || type==typeof(long) || type==typeof(ulong) ||
                type==typeof(float) || type==typeof(double) || type==typeof(decimal);
        }

        /// <summary>
        /// True for values GH2 can wrap as a constant scalar field. BigInteger
        /// is included because GH2 registers a scalar Field conversion for it.
        /// </summary>
        static bool IsScalarFieldSource(Type type)
        {
            // Match BigInteger by full name so the plugin keeps its existing
            // compile-time reference set (no extra System.Numerics reference).
            return IsNumeric(type) || type==typeof(bool) ||
                string.Equals(type.FullName,"System.Numerics.BigInteger",StringComparison.Ordinal);
        }

        /// <summary>
        /// True when the dragged origin behaves like a curve source. Kept for
        /// the palette tie-breaker so curve inputs keep the old Shape/Path
        /// preference when choosing between two compatible free sockets.
        /// </summary>
        internal static bool CurveSource(IParameter port)
        {
            if(port==null)return false;
            var contract=SocketContract.From(port);
            return contract.Family==SocketFamily.CurveBroker ||
                (contract.DeclaredType!=null && CurveLike(contract.DeclaredType));
        }

        /// <summary>
        /// Chooses the single best free socket on the object being placed, or
        /// returns a decision with Chosen == null. Forward drags fill an empty
        /// inlet; reverse drags use an empty outlet to feed the dragged inlet.
        /// </summary>
        internal static ConnectionDecision Choose(IDocumentObject item,IParameter origin,bool reverse)
        {
            var evaluated=new List<ConnectionCandidate>();
            if(item==null || origin==null)
                return new ConnectionDecision{Candidates=evaluated,Summary="missing object or origin socket"};

            // Step 1: list the candidate ports in placement direction. A placed
            // parameter object exposes itself as the single candidate socket.
            var component=item as Component;
            var ports=component==null?new[]{item as IParameter}:
                (reverse?component.Parameters.Outputs:component.Parameters.Inputs).ToArray();

            // Step 2: score every free socket in data-flow order. Never rewire
            // an existing connection; placement must preserve user wires.
            var best=new List<ConnectionCandidate>();
            int bestScore=0;
            foreach(var candidate in ports)
            {
                if(candidate==null)continue;
                if((reverse?candidate.Outputs:candidate.Inputs).Count!=0)continue;
                var source=reverse?candidate:origin;
                var target=reverse?origin:candidate;
                var fit=Evaluate(source,target);
                var record=new ConnectionCandidate{Port=candidate,Contract=SocketContract.From(candidate),Fit=fit};
                evaluated.Add(record);
                if(fit.Score<=0)continue;
                if(fit.Score>bestScore){best.Clear();bestScore=fit.Score;}
                if(fit.Score==bestScore)best.Add(record);
            }

            // Step 3: no compatible free socket means place without a wire.
            if(best.Count==0)
                return new ConnectionDecision{Candidates=evaluated,BestScore=0,Summary=NoCompatibleSummary(evaluated)};
            if(best.Count==1)
            {
                var only=best[0];
                return new ConnectionDecision
                {
                    Chosen=only.Port,
                    BestScore=bestScore,
                    Candidates=evaluated,
                    Summary="chosen "+only.Port.Nomen.Name+" ("+only.Fit.Score+" "+only.Fit.Tier+": "+only.Fit.Reason+")"
                };
            }

            // Step 4: ties first try the source socket name, then the old
            // curve Shape/Path preference. Strong and generic-sink ties
            // (score >= WildcardScore) fall back to port order like GH1;
            // weak conversion and loose wildcard-source ties stay unconnected
            // so a guess is never wired silently.
            bool curveInput=!reverse && CurveSource(origin);
            int choice=Search.Choose(origin.Nomen.Name,best.Select(x=>x.Port.Nomen.Name).ToArray(),curveInput);
            if(choice>=0)
            {
                var picked=best[choice];
                return new ConnectionDecision
                {
                    Chosen=picked.Port,
                    BestScore=bestScore,
                    Candidates=evaluated,
                    Summary="tie broken by socket name: "+picked.Port.Nomen.Name+" ("+picked.Fit.Score+" "+picked.Fit.Tier+")"
                };
            }
            if(bestScore>=WildcardScore)
            {
                var picked=best[0];
                return new ConnectionDecision
                {
                    Chosen=picked.Port,
                    BestScore=bestScore,
                    Candidates=evaluated,
                    Summary="tie resolved by port order: "+picked.Port.Nomen.Name+" ("+picked.Fit.Score+" "+picked.Fit.Tier+")"
                };
            }
            var names=string.Join(" / ",best.Select(x=>x.Port.Nomen.Name+" ("+x.Fit.Tier+")").ToArray());
            return new ConnectionDecision
            {
                Chosen=null,
                BestScore=bestScore,
                Candidates=evaluated,
                Summary="ambiguous weak free sockets: "+names
            };
        }

        /// <summary>
        /// Returns a no-wire decision with a readable reason. Used when the
        /// user disables smart connections in GH2 options; placement still
        /// creates the chosen component without adding a wire.
        /// </summary>
        internal static ConnectionDecision NoWire(string summary)
        {
            return new ConnectionDecision{Candidates=new List<ConnectionCandidate>(),Summary=summary ?? "no wire"};
        }

        /// <summary>
        /// Builds a compact no-compatible summary. Keeps at most four sockets
        /// so Rhino command history stays readable on large components.
        /// </summary>
        static string NoCompatibleSummary(List<ConnectionCandidate> candidates)
        {
            if(candidates==null || candidates.Count==0)return "no free socket";
            var ordered=candidates.OrderByDescending(x=>x.Fit.Score).ToArray();
            var shown=ordered.Take(4).Select(x=>x.Port.Nomen.Name+": "+x.Fit.Reason).ToArray();
            return "no compatible free socket ("+string.Join("; ",shown)+(ordered.Length>4?"; ...":"")+")";
        }
    }
}
