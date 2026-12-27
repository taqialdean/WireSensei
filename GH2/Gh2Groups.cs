// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Grasshopper2.UI.Canvas;
using Grasshopper2.Undo;
using Eto.Forms;
using Eto.Drawing;

namespace WireSensei
{
    /// <summary>GH2-only popup entry carrying a saved reusable group.</summary>
    internal sealed partial class Entry
    {
        /// <summary>Saved GH2 group when this row represents a group rather than a component.</summary>
        internal WireSensei.GH2.Gh2Group Group;
    }
}

namespace WireSensei.GH2
{
    /// <summary>
    /// One wire crossing the saved group boundary: the member/socket it belongs
    /// to, whether it leaves (outgoing) or enters (incoming) the group, the
    /// external feed it came from, and its order among wires on that socket.
    /// Multiple endpoints with the same Feed recreate fan-out from one source
    /// (or several sources feeding one input in stored order).
    /// </summary>
    internal sealed class Gh2GroupBoundary
    {
        /// <summary>True for a group output feeding an outside socket; false for an outside source feeding a member input.</summary>
        internal bool Outgoing;
        /// <summary>Zero-based member index in saved member order.</summary>
        internal int Member;
        /// <summary>Zero-based socket index on that member's input or output side.</summary>
        internal int Port;
        /// <summary>Feed identifier shared by every endpoint connected to the same external socket.</summary>
        internal int Feed;
        /// <summary>Wire order among the external sources feeding / recipients reading this socket.</summary>
        internal int Order;
        /// <summary>Human-readable socket name captured for feed choice prompts.</summary>
        internal string Socket="";

        /// <summary>Deep copy used by the Options draft and persistence.</summary>
        internal Gh2GroupBoundary Clone()=>new Gh2GroupBoundary{Outgoing=Outgoing,Member=Member,Port=Port,Feed=Feed,Order=Order,Socket=Socket??""};
    }

    /// <summary>
    /// One saved GH2 group: its display name, search alias, the native GH2
    /// clipboard bytes of the captured selection (settings and internal wires
    /// included), per-member catalog IDs/names/relative offsets for matching
    /// the pasted objects, and the recorded external boundary wires so a group
    /// placed from a dragged socket reconnects at the saved member/socket.
    /// </summary>
    internal sealed class Gh2Group
    {
        internal string Name;
        internal string Alias;
        internal byte[] Data;
        /// <summary>Per-member catalog proxy IDs (duplicates allowed; Guid.Empty when no proxy ID exists).</summary>
        internal Guid[] Members=Array.Empty<Guid>();
        /// <summary>Per-member display names aligned with <see cref="Members"/>.</summary>
        internal string[] MemberNames=Array.Empty<string>();
        /// <summary>Member pivot offsets from the saved group's top-left (same order as Members).</summary>
        internal float[] OffsetX=Array.Empty<float>();
        internal float[] OffsetY=Array.Empty<float>();
        /// <summary>External boundary wires recorded at assignment time.</summary>
        internal List<Gh2GroupBoundary> Boundaries=new List<Gh2GroupBoundary>();
        /// <summary>False for 0.2.23 groups saved before boundary capture existed; true once boundaries (even none) are recorded.</summary>
        internal bool HasBoundaryData;

        /// <summary>Deep copy used by the Options draft so Cancel discards edits.</summary>
        internal Gh2Group Clone()=>new Gh2Group{Name=Name,Alias=Alias,
            Data=Data==null?null:(byte[])Data.Clone(),
            Members=Members==null?Array.Empty<Guid>():(Guid[])Members.Clone(),
            MemberNames=MemberNames==null?Array.Empty<string>():(string[])MemberNames.Clone(),
            OffsetX=OffsetX==null?Array.Empty<float>():(float[])OffsetX.Clone(),
            OffsetY=OffsetY==null?Array.Empty<float>():(float[])OffsetY.Clone(),
            Boundaries=Boundaries==null?new List<Gh2GroupBoundary>():Boundaries.Where(b=>b!=null).Select(b=>b.Clone()).ToList(),
            HasBoundaryData=HasBoundaryData};
    }

    /// <summary>
    /// GH2 storage/capture/paste helpers for Favorites and Groups. Favorites
    /// are catalog proxy IDs. Groups use GH2's own DocumentIO local clipboard
    /// copy/paste so selected components keep their settings/options and
    /// internal wires; boundary metadata records exactly where external wires
    /// crossed the selection so placement reconnects the chosen source or
    /// output without guessing. All automated storage is scoped to GH2's .ghs.
    /// </summary>
    internal static class Gh2Groups
    {
        /// <summary>Maximum bytes kept for one serialized group (aligned with GH1's 32 MiB guard).</summary>
        internal const int MaxGroupBytes=32*1024*1024;
        /// <summary>Maximum number of saved groups.</summary>
        internal const int MaxGroups=64;
        /// <summary>Maximum recorded boundary endpoints per group.</summary>
        internal const int MaxBoundaries=256;

        /// <summary>Encodes favorite component IDs as comma-separated compact Guids.</summary>
        internal static string EncodeFavorites(IEnumerable<Guid> ids)
            =>ids==null?"":string.Join(",",ids.Where(id=>id!=Guid.Empty).Distinct().Select(id=>id.ToString("N")));

        /// <summary>Decodes favorite component IDs, skipping malformed entries.</summary>
        internal static List<Guid> DecodeFavorites(string text)
        {
            var list=new List<Guid>();
            if(string.IsNullOrWhiteSpace(text))return list;
            foreach(var part in text.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)){
                if(Guid.TryParse(part,out var id) && id!=Guid.Empty && !list.Contains(id))list.Add(id);
                if(list.Count>=256)break;
            }
            return list;
        }

        /// <summary>Serializes member offsets as Base64 invariant "x,y" entries.</summary>
        static string EncodeOffsets(Gh2Group g)
        {
            if(g==null || g.OffsetX==null || g.OffsetY==null || g.OffsetX.Length==0 || g.OffsetX.Length!=g.OffsetY.Length)return "";
            var parts=new List<string>(g.OffsetX.Length);
            for(int i=0;i<g.OffsetX.Length;i++)
                parts.Add(g.OffsetX[i].ToString("R",CultureInfo.InvariantCulture)+","+g.OffsetY[i].ToString("R",CultureInfo.InvariantCulture));
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join(";",parts)));
        }

        /// <summary>Reads member offsets from a Base64 field, ignoring malformed entries.</summary>
        static void DecodeOffsets(string field,Gh2Group g)
        {
            if(string.IsNullOrWhiteSpace(field))return;
            try{
                var parts=Encoding.UTF8.GetString(Convert.FromBase64String(field)).Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length==0 || parts.Length>256)return;
                var xs=new float[parts.Length];var ys=new float[parts.Length];
                for(int i=0;i<parts.Length;i++){
                    var xy=parts[i].Split(',');
                    if(xy.Length!=2 ||
                       !float.TryParse(xy[0],NumberStyles.Float,CultureInfo.InvariantCulture,out xs[i]) ||
                       !float.TryParse(xy[1],NumberStyles.Float,CultureInfo.InvariantCulture,out ys[i]))return;
                }
                g.OffsetX=xs;g.OffsetY=ys;
            }catch(Exception ex){Debug.WriteLine(ex.Message);}
        }

        /// <summary>Serializes boundary endpoints as Base64 lines (direction,member,port,feed,order,Base64 socket).</summary>
        static string EncodeBoundaries(Gh2Group g)
        {
            if(g==null || g.Boundaries==null)return "";
            var lines=new List<string>();
            foreach(var b in g.Boundaries){
                if(b==null || lines.Count>=MaxBoundaries)continue;
                var socket=Convert.ToBase64String(Encoding.UTF8.GetBytes(b.Socket??""));
                lines.Add((b.Outgoing?"o":"i")+","+b.Member+","+b.Port+","+b.Feed+","+b.Order+","+socket);
            }
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join(";",lines)));
        }

        /// <summary>Reads saved boundary endpoints from a Base64 field, skipping malformed lines.</summary>
        static List<Gh2GroupBoundary> DecodeBoundaries(string field)
        {
            var list=new List<Gh2GroupBoundary>();
            if(string.IsNullOrWhiteSpace(field))return list;
            try{
                foreach(var line in Encoding.UTF8.GetString(Convert.FromBase64String(field)).Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
                    var f=line.Split(',');
                    if(f.Length<6)continue;
                    if(f[0]!="o" && f[0]!="i")continue;
                    if(!int.TryParse(f[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int member) ||
                       !int.TryParse(f[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out int port) ||
                       !int.TryParse(f[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out int feed) ||
                       !int.TryParse(f[4],NumberStyles.Integer,CultureInfo.InvariantCulture,out int order))continue;
                    if(member<0 || port<0 || feed<0 || order<0)continue;
                    string socket="";
                    try{socket=Encoding.UTF8.GetString(Convert.FromBase64String(f[5]));}catch{}
                    list.Add(new Gh2GroupBoundary{Outgoing=f[0]=="o",Member=member,Port=port,Feed=feed,Order=order,Socket=socket});
                    if(list.Count>=MaxBoundaries)break;
                }
            }catch(Exception ex){Debug.WriteLine(ex.Message);}
            return list;
        }

        /// <summary>
        /// Serializes groups as semicolon-separated dot fields with Base64 binary
        /// data and optional metadata fields (offsets and boundaries) added in
        /// 0.2.24 while keeping the first five fields compatible with 0.2.23.
        /// </summary>
        internal static string EncodeGroups(IEnumerable<Gh2Group> groups)
        {
            if(groups==null)return "";
            var sb=new StringBuilder();
            int count=0;
            foreach(var g in groups){
                if(g==null || string.IsNullOrWhiteSpace(g.Name) || string.IsNullOrWhiteSpace(g.Alias) ||
                   g.Data==null || g.Data.Length==0 || g.Data.Length>MaxGroupBytes)continue;
                if(sb.Length>0)sb.Append(';');
                sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(g.Name.Trim())));
                sb.Append('.').Append(g.Alias);
                sb.Append('.').Append(Convert.ToBase64String(g.Data));
                sb.Append('.').Append(string.Join(",",(g.Members??Array.Empty<Guid>()).Select(id=>id.ToString("N"))));
                sb.Append('.').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("|",g.MemberNames??Array.Empty<string>()))));
                // Always append the two metadata fields so empty-boundary groups
                // are still distinguishable from old groups that lacked them.
                sb.Append('.').Append(EncodeOffsets(g));
                sb.Append('.').Append(EncodeBoundaries(g));
                if(++count>=MaxGroups)break;
            }
            return sb.ToString();
        }

        /// <summary>Decodes saved groups, skipping malformed or oversized entries while preserving old 0.2.23 groups.</summary>
        internal static List<Gh2Group> DecodeGroups(string text)
        {
            var list=new List<Gh2Group>();
            if(string.IsNullOrWhiteSpace(text))return list;
            foreach(var entry in text.Split(';')){
                try{
                    var f=entry.Split('.');
                    if(f.Length<3)continue;
                    string name=Encoding.UTF8.GetString(Convert.FromBase64String(f[0])).Trim();
                    string alias=f[1].Trim().ToLowerInvariant();
                    byte[] data=Convert.FromBase64String(f[2]);
                    if(name.Length==0 || alias.Length==0 || data.Length==0 || data.Length>MaxGroupBytes)continue;
                    var members=new List<Guid>();var names=new List<string>();
                    if(f.Length>3 && f[3].Length>0)foreach(var p in f[3].Split(','))if(Guid.TryParse(p,out var id))members.Add(id);
                    if(f.Length>4 && f[4].Length>0)names.AddRange(Encoding.UTF8.GetString(Convert.FromBase64String(f[4])).Split('|'));
                    var group=new Gh2Group{Name=name,Alias=alias,Data=data,Members=members.ToArray(),MemberNames=names.ToArray()};
                    if(f.Length>5)DecodeOffsets(f[5],group);
                    if(f.Length>6){
                        group.HasBoundaryData=true;
                        group.Boundaries=DecodeBoundaries(f[6]);
                    }
                    list.Add(group);
                    if(list.Count>=MaxGroups)break;
                }catch(Exception ex){Debug.WriteLine(ex.Message);}
            }
            return list;
        }

        /// <summary>True when an alias is unused and valid (letters/digits/_/-, 1-24 chars, not cr/tr/gr).</summary>
        internal static bool CanUse(Gh2Preferences prefs,string alias,Gh2Group editing=null)
        {
            alias=(alias??"").Trim().ToLowerInvariant();
            if(alias.Length==0 || alias.Length>24)return false;
            foreach(char c in alias)if(!((c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='_'||c=='-'))return false;
            if(alias=="cr" || alias=="tr" || alias=="gr")return false;
            return prefs==null || !prefs.Groups.Any(g=>g!=editing && string.Equals(g.Alias,alias,StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Finds a group by its alias (with or without the leading @).</summary>
        internal static Gh2Group FindAlias(Gh2Preferences prefs,string alias)
        {
            alias=(alias??"").Trim().TrimStart('@').ToLowerInvariant();
            return prefs==null?null:prefs.Groups.FirstOrDefault(g=>string.Equals(g.Alias,alias,StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Returns the canvas selection as non-empty live document objects.</summary>
        internal static List<IDocumentObject> Selected(Document doc)
        {
            if(doc==null)return new List<IDocumentObject>();
            try{return doc.Objects.SelectedObjects.Where(o=>o!=null).ToList();}
            catch(Exception ex){Debug.WriteLine(ex.Message);return new List<IDocumentObject>();}
        }

        /// <summary>Builds a local-clipboard DocumentIO for one document.</summary>
        static DocumentIO IO(Document doc)=>new DocumentIO(doc,false,false,false,false);

        /// <summary>Reads or writes GH2 local clipboard bytes through non-public DocumentIO methods, safely returning no data if the host member is unavailable.</summary>
        static byte[] ReadClipboard(DocumentIO io)
        {
            var method=typeof(DocumentIO).GetMethod("GetClipboard",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
            return method==null?null:(byte[])method.Invoke(io,new object[]{ClipboardKind.Local});
        }
        /// <summary>Sets GH2 local clipboard bytes for the next native paste, returning false when the host member is unavailable.</summary>
        static bool WriteClipboard(DocumentIO io,byte[] data)
        {
            var method=typeof(DocumentIO).GetMethod("SetClipboard",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
            return method!=null && (bool)method.Invoke(io,new object[]{ClipboardKind.Local,data});
        }

        /// <summary>Input sockets of a member component, or the standalone parameter itself.</summary>
        static List<IParameter> InputPorts(IDocumentObject obj)
        {
            if(obj==null)return new List<IParameter>();
            if(obj is IParameter p)return new List<IParameter>{p};
            if(obj is Component c)return c.Parameters.Inputs.Cast<IParameter>().ToList();
            return new List<IParameter>();
        }

        /// <summary>Output sockets of a member component, or the standalone parameter itself.</summary>
        static List<IParameter> OutputPorts(IDocumentObject obj)
        {
            if(obj==null)return new List<IParameter>();
            if(obj is IParameter p)return new List<IParameter>{p};
            if(obj is Component c)return c.Parameters.Outputs.Cast<IParameter>().ToList();
            return new List<IParameter>();
        }

        /// <summary>Catalog proxy ID for one member object, or Guid.Empty when the object has no proxy.</summary>
        static Guid MemberProxyId(IDocumentObject obj)
        {
            try{
                var proxy=obj==null?null:ObjectProxies.FindByType(obj.GetType());
                return proxy!=null?proxy.Id:Guid.Empty;
            }catch{return Guid.Empty;}
        }

        /// <summary>Display name used for group member lists and feed prompts.</summary>
        static string MemberDisplayName(IDocumentObject obj)
        {
            if(obj==null)return "Component";
            try{
                var name=obj.Nomen?.Name;
                if(!string.IsNullOrWhiteSpace(name))return name;
                if(!string.IsNullOrWhiteSpace(obj.UserName))return obj.UserName;
            }catch{}
            return obj.GetType().Name;
        }

        /// <summary>
        /// Captures the current GH2 selection together with its native clipboard
        /// bytes, member offsets, proxy IDs/names and external boundary wires.
        /// Returns null when nothing is selected or copy fails; throws only for
        /// unexpected host failures while reading the selection.
        /// </summary>
        internal static Gh2Group CaptureGroup(Document doc,string name,string alias)
        {
            if(doc==null)return null;
            var selected=Selected(doc)
                .OrderBy(o=>o.Attributes.Pivot.X).ThenBy(o=>o.Attributes.Pivot.Y)
                .ThenBy(o=>o.InstanceId).ToList();
            if(selected.Count==0)return null;
            var io=IO(doc);
            if(!io.Copy(ClipboardKind.Local))return null;
            var data=ReadClipboard(io);
            if(data==null || data.Length==0 || data.Length>MaxGroupBytes)return null;

            int count=selected.Count;
            float minX=selected.Min(o=>o.Attributes.Pivot.X);
            float minY=selected.Min(o=>o.Attributes.Pivot.Y);
            var members=new Guid[count];
            var names=new string[count];
            var offsetsX=new float[count];
            var offsetsY=new float[count];
            var inputs=new List<IParameter>[count];
            var outputs=new List<IParameter>[count];
            var selectedPorts=new HashSet<Guid>();
            for(int i=0;i<count;i++){
                var obj=selected[i];
                members[i]=MemberProxyId(obj);
                // Pipe is the member-name separator in the persistence format.
                names[i]=(MemberDisplayName(obj)??"Component").Replace('|','/');
                offsetsX[i]=obj.Attributes.Pivot.X-minX;
                offsetsY[i]=obj.Attributes.Pivot.Y-minY;
                inputs[i]=InputPorts(obj);
                outputs[i]=OutputPorts(obj);
                foreach(var p in inputs[i])if(p!=null && p.InstanceId!=Guid.Empty)selectedPorts.Add(p.InstanceId);
                foreach(var p in outputs[i])if(p!=null && p.InstanceId!=Guid.Empty)selectedPorts.Add(p.InstanceId);
            }
            // Record incoming boundary wires: a selected input fed by a source
            // outside the selection. Sources feeding the same input keep order;
            // identical external sources share a feed ID so fan-out is restored.
            var boundaries=new List<Gh2GroupBoundary>();
            var incomingFeeds=new Dictionary<Guid,int>();
            var outgoingFeeds=new Dictionary<Guid,int>();
            int nextIncoming=0,nextOutgoing=0;
            for(int i=0;i<count && boundaries.Count<MaxBoundaries;i++){
                for(int port=0;port<inputs[i].Count && boundaries.Count<MaxBoundaries;port++){
                    var p=inputs[i][port];
                    if(p==null)continue;
                    Guid[] sources;
                    try{sources=p.Inputs.ToArray();}catch{continue;}
                    for(int order=0;order<sources.Length && boundaries.Count<MaxBoundaries;order++){
                        var sourceId=sources[order];
                        if(sourceId==Guid.Empty || selectedPorts.Contains(sourceId))continue;
                        if(!incomingFeeds.TryGetValue(sourceId,out int feed)){
                            feed=nextIncoming++;
                            incomingFeeds[sourceId]=feed;
                        }
                        boundaries.Add(new Gh2GroupBoundary{Outgoing=false,Member=i,Port=port,Feed=feed,Order=order,Socket=p.Nomen?.Name??""});
                    }
                }
            }
            for(int i=0;i<count && boundaries.Count<MaxBoundaries;i++){
                for(int port=0;port<outputs[i].Count && boundaries.Count<MaxBoundaries;port++){
                    var p=outputs[i][port];
                    if(p==null)continue;
                    Guid[] targets;
                    try{targets=p.Outputs.ToArray();}catch{continue;}
                    for(int order=0;order<targets.Length && boundaries.Count<MaxBoundaries;order++){
                        var targetId=targets[order];
                        if(targetId==Guid.Empty || selectedPorts.Contains(targetId))continue;
                        if(!outgoingFeeds.TryGetValue(targetId,out int feed)){
                            feed=nextOutgoing++;
                            outgoingFeeds[targetId]=feed;
                        }
                        boundaries.Add(new Gh2GroupBoundary{Outgoing=true,Member=i,Port=port,Feed=feed,Order=order,Socket=p.Nomen?.Name??""});
                    }
                }
            }
            return new Gh2Group{
                Name=(name??"").Trim(),Alias=(alias??"").Trim().ToLowerInvariant(),Data=data,
                Members=members,MemberNames=names,OffsetX=offsetsX,OffsetY=offsetsY,
                Boundaries=boundaries,HasBoundaryData=true
            };
        }

        /// <summary>
        /// Legacy capture helper kept for diagnostics/tests; returns the raw
        /// clipboard bytes and distinct catalog IDs/names of the selection.
        /// </summary>
        internal static byte[] CaptureSelection(Document doc,out Guid[] members,out string[] memberNames)
        {
            members=Array.Empty<Guid>();memberNames=Array.Empty<string>();
            var selected=Selected(doc);
            if(selected.Count==0)return null;
            var ids=new List<Guid>();var names=new List<string>();
            foreach(var obj in selected){
                var proxy=ObjectProxies.FindByType(obj.GetType());
                if(proxy!=null){
                    if(proxy.Id!=Guid.Empty && !ids.Contains(proxy.Id)){ids.Add(proxy.Id);names.Add(proxy.Nomen?.Name??proxy.Type?.Name??"Component");}
                }else if(!string.IsNullOrWhiteSpace(obj.Nomen?.Name)){
                    names.Add(obj.Nomen.Name);
                }
            }
            try{
                var io=IO(doc);
                if(!io.Copy(ClipboardKind.Local))return null;
                var data=ReadClipboard(io);
                if(data==null || data.Length==0 || data.Length>MaxGroupBytes)return null;
                members=ids.ToArray();memberNames=names.ToArray();
                return data;
            }catch(Exception ex){Debug.WriteLine(ex);return null;}
        }

        /// <summary>
        /// Matches freshly pasted objects to saved member order using relative
        /// pivot offsets and catalog proxy IDs. Throws when the selection does
        /// not contain the expected number of objects or a member cannot be
        /// identified, so callers can roll back cleanly.
        /// </summary>
        static IDocumentObject[] MatchMembers(Gh2Group group,List<IDocumentObject> pasted)
        {
            if(pasted==null || pasted.Count==0)throw new InvalidOperationException("The saved group produced no objects.");
            int expected=group.MemberNames!=null && group.MemberNames.Length>0?group.MemberNames.Length:group.Members.Length;
            bool haveOffsets=group.OffsetX!=null && group.OffsetY!=null &&
                group.OffsetX.Length==pasted.Count && group.OffsetY.Length==pasted.Count;
            if(!haveOffsets){
                // Old group saved before offsets existed: use stable top-left order.
                return pasted.OrderBy(o=>o.Attributes.Pivot.X).ThenBy(o=>o.Attributes.Pivot.Y).ThenBy(o=>o.InstanceId).ToArray();
            }
            if(expected>0 && expected!=pasted.Count)
                throw new InvalidOperationException("Saved group expected "+expected+" components but GH2 pasted "+pasted.Count+". Check that all required plugins are installed.");
            int count=pasted.Count;
            float minX=pasted.Min(o=>o.Attributes.Pivot.X);
            float minY=pasted.Min(o=>o.Attributes.Pivot.Y);
            var used=new bool[count];
            var matched=new IDocumentObject[count];
            for(int i=0;i<count;i++){
                float wantX=group.OffsetX[i],wantY=group.OffsetY[i];
                Guid wantId=i<group.Members.Length?group.Members[i]:Guid.Empty;
                int best=-1;double bestDistance=double.MaxValue;
                for(int j=0;j<count;j++){
                    if(used[j])continue;
                    float dx=(pasted[j].Attributes.Pivot.X-minX)-wantX;
                    float dy=(pasted[j].Attributes.Pivot.Y-minY)-wantY;
                    double distance=dx*dx+dy*dy;
                    bool idMatches=wantId==Guid.Empty || MemberProxyId(pasted[j])==wantId;
                    // Prefer the nearest object at the saved offset; break ties by proxy ID.
                    double score=distance+(idMatches?0:1000);
                    if(score<bestDistance){bestDistance=score;best=j;}
                }
                if(best<0 || bestDistance>4.0)
                    throw new InvalidOperationException("Could not match pasted member "+(i+1)+" ("+(i<group.MemberNames.Length?group.MemberNames[i]:"component")+") to the saved layout.");
                used[best]=true;matched[i]=pasted[best];
            }
            return matched;
        }

        /// <summary>
        /// Asks the user which recorded group boundary feed to connect when a
        /// group has more than one input (forward drag) or output (reverse drag).
        /// Returns the chosen feed ID, or -2 when the user cancels placement.
        /// </summary>
        static int PromptFeed(Gh2Group group,IGrouping<int,Gh2GroupBoundary>[] feeds,bool reverse)
        {
            var dlg=new Eto.Forms.Dialog<bool>{Title=reverse?"Choose the group output":"Choose the group input",Resizable=false,ShowInTaskbar=false};
            var list=new Eto.Forms.ListBox{Width=380,Height=150};
            foreach(var feed in feeds.OrderBy(f=>f.Key)){
                var labels=feed.OrderBy(e=>e.Order).ThenBy(e=>e.Member).ThenBy(e=>e.Port).Select(e=>{
                    string member=e.Member>=0 && e.Member<group.MemberNames.Length?group.MemberNames[e.Member]:"Member "+(e.Member+1);
                    string socket=string.IsNullOrWhiteSpace(e.Socket)?"Socket "+(e.Port+1):e.Socket;
                    return (e.Member+1)+". "+member+" / "+socket+" ["+(e.Port+1)+"]";
                });
                list.Items.Add(string.Join(" + ",labels));
            }
            list.SelectedIndex=0;
            var ok=new Eto.Forms.Button{Text="Connect"};
            var cancel=new Eto.Forms.Button{Text="Cancel"};
            ok.Click+=(s,e)=>dlg.Close(true);cancel.Click+=(s,e)=>dlg.Close(false);
            var layout=new Eto.Forms.DynamicLayout{Padding=16,Spacing=new Eto.Drawing.Size(8,8)};
            layout.AddRow(new Eto.Forms.Label{Text=reverse?"Connect one saved group output to the target socket:":"Connect the dragged source to one saved group input:"});
            layout.AddRow(list);
            layout.AddRow(null,Eto.Forms.TableLayout.Horizontal(8,ok,cancel));
            dlg.Content=layout;dlg.DefaultButton=ok;dlg.AbortButton=cancel;
            bool accepted=dlg.ShowModal();
            return accepted && list.SelectedIndex>=0?feeds.OrderBy(f=>f.Key).ElementAt(list.SelectedIndex).Key:-2;
        }

        /// <summary>
        /// Places one saved group at <paramref name="at"/> on the left-top pivot:
        /// validates members before changing the document, resolves any feed
        /// choice, pastes native clipboard bytes, translates the group, restores
        /// selected boundary wires in the recorded order, and records paste +
        /// boundary connections as one undo step. Any failure rolls back every
        /// newly pasted object/wire. Returns false only when placement was
        /// cancelled before modifying the document.
        /// </summary>
        internal static bool PlaceGroup(Canvas canvas,IParameter origin,bool reverse,PointF at,Gh2Group group,out string report)
        {
            report="";
            if(canvas==null || canvas.Document==null)throw new InvalidOperationException("No active GH2 document.");
            if(group==null || group.Data==null || group.Data.Length==0)
                throw new InvalidOperationException("Saved group data is missing.");
            var doc=canvas.Document;
            // Resolve missing plugins before touching the definition.
            for(int i=0;i<group.Members.Length;i++){
                var id=group.Members[i];
                if(id==Guid.Empty)continue;
                ObjectProxy proxy=null;
                try{proxy=ObjectProxies.FindById(id);}catch{}
                if(proxy==null){
                    string name=i<group.MemberNames.Length && !string.IsNullOrWhiteSpace(group.MemberNames[i])?group.MemberNames[i]:id.ToString();
                    throw new InvalidOperationException("Missing component "+name+". Check that its plugin is installed.");
                }
            }
            // Decide which boundary feed is used before pasting. For a reverse
            // drag into an input that already has wires, leave those wires alone
            // (feed -1), matching GH1's group placement safeguard.
            int feed=-1;
            if(origin!=null && group.HasBoundaryData && !(reverse && origin.Inputs.Count!=0)){
                var feeds=group.Boundaries.Where(b=>b!=null && b.Outgoing==reverse).GroupBy(b=>b.Feed).OrderBy(g=>g.Key).ToArray();
                if(feeds.Length==1)feed=feeds[0].Key;
                else if(feeds.Length>1){
                    feed=PromptFeed(group,feeds,reverse);
                    if(feed==-2)return false;
                }
            }
            if(canvas.Document!=doc)return false;
            // Paste the saved native clipboard bytes, which restores each
            // member's settings/options and internal wires.
            var io=IO(doc);
            if(!WriteClipboard(io,group.Data))
                throw new InvalidOperationException("GH2 could not load saved group data.");
            var actions=new ActionList();
            var behaviour=PasteBehaviour.Offset|PasteBehaviour.SelectNewObjects|PasteBehaviour.DeselectOldObjects;
            var beforeIds=new HashSet<Guid>();
            foreach(var obj in doc.Objects.ActiveObjects)if(obj!=null)beforeIds.Add(obj.InstanceId);
            var links=new List<Tuple<IParameter,IParameter>>();
            List<IDocumentObject> pasted=null;
            try{
                if(!doc.Methods.PasteFromClipboard(ClipboardKind.Local,behaviour,actions))
                    throw new InvalidOperationException("GH2 declined to paste the saved group.");
                pasted=Selected(doc).ToList();
                if(pasted.Count==0)throw new InvalidOperationException("The saved group produced no objects.");
                var members=MatchMembers(group,pasted);
                // Translate every pasted object so the group's top-left pivot
                // lands on the drop point; relative layout is preserved.
                float minX=pasted.Min(o=>o.Attributes.Pivot.X);
                float minY=pasted.Min(o=>o.Attributes.Pivot.Y);
                float dx=at.X-minX,dy=at.Y-minY;
                if(dx!=0 || dy!=0){
                    foreach(var obj in pasted){
                        var p=obj.Attributes.Pivot;
                        obj.Attributes.Pivot=new PointF(p.X+dx,p.Y+dy);
                        try{obj.Expire();}catch(Exception ex){Debug.WriteLine(ex.Message);}
                    }
                }
                int wired=0,declined=0;
                if(origin!=null && feed>=0){
                    var endpoints=group.Boundaries.Where(b=>b!=null && b.Outgoing==reverse && b.Feed==feed)
                        .OrderBy(b=>b.Order).ThenBy(b=>b.Member).ThenBy(b=>b.Port).ToList();
                    foreach(var e in endpoints){
                        if(e.Member<0 || e.Member>=members.Length)continue;
                        var ports=reverse?OutputPorts(members[e.Member]):InputPorts(members[e.Member]);
                        if(e.Port<0 || e.Port>=ports.Count){declined++;continue;}
                        IParameter source,target;
                        if(reverse){source=ports[e.Port];target=origin;}
                        else{source=origin;target=ports[e.Port];}
                        if(source==null || target==null){declined++;continue;}
                        if(!(canvas.AllowedActions.MakeWireFilter?.Invoke((source,target))??true)){declined++;continue;}
                        if(Connections.Connect(source,target,actions)){
                            links.Add(Tuple.Create(source,target));
                            wired++;
                        }else declined++;
                    }
                }
                // Register paste + boundary connections as one undo record.
                doc.Undo.Do(new VerbNoun("Create","group "+group.Name),actions);
                try{doc.Methods.DeselectAll();}catch(Exception ex){Debug.WriteLine(ex.Message);}
                string summary="";
                if(origin!=null && wired>0)summary=" Connected "+wired+" boundary "+(wired==1?"wire":"wires")+".";
                else if(origin!=null && group.HasBoundaryData && feed<0)summary=" Placed without a wire (no matching "+(reverse?"output":"input")+" boundary for this drag).";
                else if(origin!=null && !group.HasBoundaryData)summary=" Placed without a wire (group was saved before boundary mapping; reassign it to record connection points).";
                else if(origin!=null && feed>=0)summary=" Placed without a wire (the host declined the saved boundary connection).";
                report="Placed group "+group.Name+" ("+pasted.Count+" objects)."+summary;
                return true;
            }catch{
                // Atomic rollback: remove any wires/objects created after paste,
                // whether the failure happened before or after registration.
                foreach(var link in links){
                    try{Connections.Disconnect(link.Item1,link.Item2,new ActionList());}catch(Exception ex){Debug.WriteLine(ex.Message);}
                }
                try{
                    foreach(var obj in doc.Objects.ActiveObjects.ToList())
                        if(obj!=null && !beforeIds.Contains(obj.InstanceId))doc.Objects.Remove(obj);
                }catch(Exception ex){Debug.WriteLine(ex.Message);}
                throw;
            }
        }

        /// <summary>
        /// Legacy paste helper kept for diagnostics/tests: pastes saved bytes
        /// through GH2's native local clipboard, places the top-left pivot at
        /// <paramref name="at"/>, and deselects. New placement goes through
        /// <see cref="PlaceGroup"/> so boundaries and undo are included.
        /// </summary>
        internal static List<IDocumentObject> PasteAt(Document doc,Gh2Group group,PointF at)
        {
            if(doc==null || group==null || group.Data==null || group.Data.Length==0)
                throw new InvalidOperationException("Saved group data is missing.");
            var io=IO(doc);
            if(!WriteClipboard(io,group.Data))
                throw new InvalidOperationException("GH2 could not load saved group data.");
            var actions=new ActionList();
            var behaviour=PasteBehaviour.Offset|PasteBehaviour.SelectNewObjects|PasteBehaviour.DeselectOldObjects;
            if(!doc.Methods.PasteFromClipboard(ClipboardKind.Local,behaviour,actions))
                throw new InvalidOperationException("GH2 declined to paste the saved group.");
            var pasted=doc.Objects.SelectedObjects.Where(o=>o!=null).ToList();
            if(pasted.Count==0)throw new InvalidOperationException("The saved group produced no objects.");
            float minX=float.MaxValue,minY=float.MaxValue;
            foreach(var o in pasted){
                var p=o.Attributes.Pivot;
                if(p.X<minX)minX=p.X;
                if(p.Y<minY)minY=p.Y;
            }
            float dx=at.X-minX,dy=at.Y-minY;
            foreach(var o in pasted){
                var p=o.Attributes.Pivot;
                o.Attributes.Pivot=new PointF(p.X+dx,p.Y+dy);
                try{o.Expire();}catch(Exception ex){Debug.WriteLine(ex.Message);}
            }
            doc.Undo.Do(new VerbNoun("Create","group "+group.Name),actions);
            try{doc.Methods.DeselectAll();}catch(Exception ex){Debug.WriteLine(ex.Message);}
            return pasted;
        }

        /// <summary>Builds popup rows for @gr or the rail's Groups view.</summary>
        internal static List<Entry> GroupRows(Gh2Preferences prefs,string filter)
        {
            var list=new List<Entry>();
            if(prefs==null || prefs.Groups==null)return list;
            string term=(filter??"").Trim();
            foreach(var g in prefs.Groups){
                if(g==null)continue;
                if(term.Length>0 && g.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 &&
                   g.Alias.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                list.Add(Row(g));
            }
            return list;
        }

        /// <summary>Creates one palette row for a saved group.</summary>
        internal static Entry Row(Gh2Group g)=>new Entry{Name=g.Name,Nick=g.Alias,Category="@"+g.Alias,
            Group=g,Info="Saved group · "+(g.Members==null?0:g.Members.Length)+" components"};

        /// <summary>
        /// Prompts for a group name and unique alias using a compact Eto dialog.
        /// Returns false on Cancel; validates alias rules before closing.
        /// </summary>
        internal static bool PromptGroup(Eto.Forms.Window owner,Gh2Preferences prefs,List<Gh2Group> existing,string title,out string name,out string alias)
        {
            name="";alias="";
            string suggestion="group";
            for(int n=1;;n++){
                suggestion="group"+n;
                if(!(existing??prefs.Groups??new List<Gh2Group>()).Any(g=>g!=null && string.Equals(g.Alias,suggestion,StringComparison.OrdinalIgnoreCase)))break;
            }
            var dlg=new Eto.Forms.Dialog<bool>{Title=title,Resizable=false,ShowInTaskbar=false};
            var nameBox=new Eto.Forms.TextBox{Text="New group",Width=250};
            var aliasBox=new Eto.Forms.TextBox{Text=suggestion,Width=250};
            var ok=new Eto.Forms.Button{Text="Save"};
            var cancel=new Eto.Forms.Button{Text="Cancel"};
            ok.Click+=(s,e)=>dlg.Close(true);cancel.Click+=(s,e)=>dlg.Close(false);
            var layout=new Eto.Forms.DynamicLayout{Padding=16,Spacing=new Eto.Drawing.Size(8,8)};
            layout.AddRow("Name",nameBox);
            layout.AddRow("Alias  @",aliasBox);
            layout.AddRow(null,Eto.Forms.TableLayout.Horizontal(8,ok,cancel));
            dlg.Content=layout;
            dlg.DefaultButton=ok;dlg.AbortButton=cancel;
            while(dlg.ShowModal(owner)){
                string n=(nameBox.Text??"").Trim();string a=(aliasBox.Text??"").Trim().TrimStart('@').ToLowerInvariant();
                if(n.Length==0){Eto.Forms.MessageBox.Show(dlg,"Enter a group name.","WireSensei");continue;}
                // Check against saved and draft groups while excluding one being edited by alias reuse.
                bool taken=prefs.Groups.Any(g=>g!=null && !existing.Contains(g) && string.Equals(g.Alias,a,StringComparison.OrdinalIgnoreCase)) ||
                    (existing??new List<Gh2Group>()).Any(g=>g!=null && string.Equals(g.Alias,a,StringComparison.OrdinalIgnoreCase));
                if(!CanUse(prefs,a) || taken){Eto.Forms.MessageBox.Show(dlg,"Enter a unique alias of 1-24 lowercase letters, digits, underscores or hyphens. The aliases cr, tr and gr are reserved.","WireSensei");continue;}
                name=n;alias=a;return true;
            }
            return false;
        }

        /// <summary>
        /// Prompts to rename a saved group or change its alias, validating that
        /// the alias is unique while excluding the group being edited.
        /// </summary>
        internal static bool PromptEditGroup(Eto.Forms.Window owner,Gh2Preferences prefs,Gh2Group editing,out string name,out string alias)
        {
            name=editing?.Name??"";alias=editing?.Alias??"";
            var dlg=new Eto.Forms.Dialog<bool>{Title="Edit group",Resizable=false,ShowInTaskbar=false};
            var nameBox=new Eto.Forms.TextBox{Text=name,Width=250};
            var aliasBox=new Eto.Forms.TextBox{Text=alias,Width=250};
            var ok=new Eto.Forms.Button{Text="Save"};
            var cancel=new Eto.Forms.Button{Text="Cancel"};
            ok.Click+=(s,e)=>dlg.Close(true);cancel.Click+=(s,e)=>dlg.Close(false);
            var layout=new Eto.Forms.DynamicLayout{Padding=16,Spacing=new Eto.Drawing.Size(8,8)};
            layout.AddRow("Name",nameBox);
            layout.AddRow("Alias  @",aliasBox);
            layout.AddRow(null,Eto.Forms.TableLayout.Horizontal(8,ok,cancel));
            dlg.Content=layout;
            dlg.DefaultButton=ok;dlg.AbortButton=cancel;
            while(dlg.ShowModal(owner)){
                string n=(nameBox.Text??"").Trim();
                string a=(aliasBox.Text??"").Trim().TrimStart('@').ToLowerInvariant();
                if(n.Length==0){Eto.Forms.MessageBox.Show(dlg,"Enter a group name.","WireSensei");continue;}
                bool taken=(prefs.Groups??new List<Gh2Group>()).Any(g=>g!=null && g!=editing &&
                    string.Equals(g.Alias,a,StringComparison.OrdinalIgnoreCase));
                if(!CanUse(prefs,a,editing) || taken){
                    Eto.Forms.MessageBox.Show(dlg,"Enter a unique alias of 1-24 lowercase letters, digits, underscores or hyphens. The aliases cr, tr and gr are reserved.","WireSensei");
                    continue;
                }
                name=n;alias=a;return true;
            }
            return false;
        }

        /// <summary>Returns favorite catalog entries in the supplied ranked list.</summary>
        internal static List<Entry> FavoriteEntries(Gh2Preferences prefs,IEnumerable<Entry> catalog)
        {
            if(prefs==null || prefs.Favorites==null || prefs.Favorites.Count==0)return new List<Entry>();
            var set=new HashSet<Guid>(prefs.Favorites);
            return catalog.Where(e=>set.Contains(e.Id)).ToList();
        }

        /// <summary>Returns the current canvas selection mapped to favorite component IDs.</summary>
        internal static List<Guid> SelectedFavoriteIds(Document doc)
        {
            var ids=new List<Guid>();
            foreach(var obj in Selected(doc)){
                var proxy=ObjectProxies.FindByType(obj.GetType());
                if(proxy!=null && proxy.Id!=Guid.Empty && !ids.Contains(proxy.Id))ids.Add(proxy.Id);
            }
            return ids;
        }

        /// <summary>Display name for a favorite ID, falling back to the raw Guid.</summary>
        internal static string FavoriteName(Guid id)
        {
            try{return ObjectProxies.FindById(id)?.Nomen?.Name??id.ToString();}
            catch{return id.ToString();}
        }
    }
}
