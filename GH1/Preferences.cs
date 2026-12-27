// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Serialization;

namespace WireSensei
{
    // Only the GH1 assembly carries GH1 serialized group data on search rows.
    internal sealed partial class Entry
    {
        public Collection Group;
    }

    public sealed class GroupWire
    {
        public int From,Output,To,Input,Order;
    }
    public sealed class GroupEndpoint
    {
        public bool Outgoing;
        public int Member,Port,Feed,Order;
    }
    public sealed class MemberState
    {
        public Guid Component;
        public byte[] Archive;
    }
    public sealed class Collection
    {
        public string Name, Alias;
        public List<Guid> Members=new List<Guid>();
        public List<PointF> Positions=new List<PointF>();
        public List<GroupWire> Wires=new List<GroupWire>();
        public List<GroupEndpoint> Boundaries=new List<GroupEndpoint>();
        public List<MemberState> States=new List<MemberState>();
        internal PointF[] Layout(PointF anchor,bool reverse)
        {
            var points=Positions!=null && Positions.Count==Members.Count ? Positions.ToArray() :
                Enumerable.Range(0,Members.Count).Select(i=>new PointF(0,i*140)).ToArray();
            if(points.Length==0)return points;
            float edge=reverse?points.Max(p=>p.X):points.Min(p=>p.X);
            float top=points.Min(p=>p.Y);
            return points.Select(p=>new PointF(anchor.X+(p.X-edge),anchor.Y+(p.Y-top))).ToArray();
        }
        public override string ToString()=> Name+"   @"+Alias;
    }
    public sealed class Pin
    {
        public Guid Id;
        public string Name, Scope;
        public override string ToString()=> (Scope=="*"?"★ Favorites":Scope)+"    /    "+Name;
    }
    public sealed class Swatch
    {
        public string Name;
        public int Paper,Ink,Highlight;
        public override string ToString()=>Name;
        internal static int Blend(int value,Color bg){
            var c=Color.FromArgb(value);
            int Mix(int a,int b)=>(a*c.A+b*(255-c.A)+127)/255;
            return Color.FromArgb(Mix(c.R,bg.R),Mix(c.G,bg.G),Mix(c.B,bg.B)).ToArgb();
        }
        internal Theme Render(){
            int paper=Paper | unchecked((int)0xff000000);
            var bg=Color.FromArgb(paper);
            return new Theme(Name,paper,Blend(Ink,bg),Blend(Highlight,bg),Color.FromArgb(Paper).A);
        }
    }
    public sealed class Preferences
    {
        public bool Enabled=true;
        public bool SmartConnections=true;
        // -1 follows Windows animation preferences. Explicit choices are per user.
        public int PopupMotionMs=-1;
        public bool StatisticalRanking=true;
        public bool ContinuousLearning=false;
        public List<LearnedTip> Learned=new List<LearnedTip>();
        public int Shortcut=4,CustomKey,Layout=1;
        /// <summary>GH2-style popup design: 0 Grasshopper, 1 Minimal, 2 Soft (GH1 default: Grasshopper).</summary>
        public int Design=UiStyle.DesignGrasshopper;
        /// <summary>GH2-style accent index: 0 Follow GH2, 1-6 built-ins, 7+ a custom Swatch in Styles (GH1 default: Follow GH2).</summary>
        public int Accent=UiStyle.AccentFollowGrasshopper;
        /// <summary>Whether the slim Favorites / Groups rail card is shown beside the popup list (default on).</summary>
        public bool ShowRail=true;
        /// <summary>True for the compact Detached rail card (default); false for the full-height Docked card.</summary>
        public bool RailFloating=true;

        /// <summary>
        /// Three-way rail placement over the legacy ShowRail/RailFloating
        /// booleans, used by the GH1 WireSensei menu and Options draft.
        /// </summary>
        internal int RailMode
        {
            get=>!ShowRail?UiStyle.RailNone:(RailFloating?UiStyle.RailFloating:UiStyle.RailSticking);
            set
            {
                RailFloating=value==UiStyle.RailFloating;
                ShowRail=value!=UiStyle.RailNone;
            }
        }
        public List<Swatch> Styles=new List<Swatch>();
        public List<Pin> Pins=new List<Pin>();
        internal string FavoritesToken=>Groups!=null && Groups.Any(x=>x.Alias=="fv")?"@:fv":"@fv";

        /// <summary>Clamps the popup design to a valid GH2-style design index.</summary>
        internal int EffectiveDesign=>UiStyle.ClampDesign(Design);

        /// <summary>
        /// Resolves the selected accent. Older GH1 files selected a custom Swatch
        /// through Theme = 8 + index; that choice is preserved as accent 7 + index.
        /// Otherwise GH1 starts on Teal, while GH2 keeps Follow GH2 as its default.
        /// </summary>
        internal int EffectiveAccent{
            get{
                if(Accent>=0){
                    if(Accent<UiStyle.AccentCount)return Accent;
                    int custom=Accent-UiStyle.AccentCount;
                    return custom>=0 && Styles!=null && custom<Styles.Count?Accent:UiStyle.AccentTeal;
                }
                int legacy=Theme-8;
                return legacy>=0 && Styles!=null && legacy<Styles.Count?UiStyle.AccentCount+legacy:UiStyle.AccentTeal;
            }
        }

        /// <summary>Stores resolved design and accent indices before saving or editing a copy.</summary>
        internal void NormalizeAppearance(){
            if(Styles==null)Styles=new List<Swatch>();
            Design=EffectiveDesign;
            Accent=EffectiveAccent;
        }
        // Keep the 0.6 XML format. Old contextual records are inert for rollback.
        internal bool IsFavorite(Guid id)=>Pins.Any(x=>x.Id==id && x.Scope=="*");
        internal void ToggleFavorite(Entry entry){
            if(Pins.RemoveAll(x=>x.Id==entry.Id && x.Scope=="*")==0)
                Pins.Add(new Pin{Id=entry.Id,Name=entry.Name,Scope="*"});
        }
        public int Theme;
        public int Paper=0xffffff, Ink=0x30343a, Highlight=0xe6e9ef;
        public List<Collection> Groups=new List<Collection>();
        internal static readonly string FileName=Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"WireSensei","options.xml");
        internal Preferences Copy()=>(Preferences)MemberwiseClone();
        public bool PresetsAdded;
        internal static Preferences Current=WithDefaults(Load(FileName));
        internal static Preferences WithDefaults(Preferences p){
            p.NormalizeAppearance();
            if(p.PresetsAdded)return p;
            using(var stream=typeof(Preferences).Assembly.GetManifestResourceStream("WireSensei.Presets")){
                if(stream==null)return p;
                var templates=(List<Collection>)new XmlSerializer(typeof(List<Collection>)).Deserialize(stream);
                foreach(var group in templates)
                    if(p.CanUse(group.Alias) && !p.Groups.Any(g=>string.Equals(g.Name,group.Name,StringComparison.OrdinalIgnoreCase)))
                        p.Groups.Add(group);
                p.PresetsAdded=true;
            }
            return p;
        }
        internal bool CanUse(string alias,Collection editing=null) =>
            Regex.IsMatch(alias??"", @"\A[a-z0-9_-]{1,24}\z") &&
            !new[]{"cr","tr","gr"}.Contains(alias) &&
            !Groups.Any(g=>g!=editing && g.Alias==alias);
        internal static Preferences Load(string path)
        {
            return ReadOptions(path) ?? ReadOptions(path+".bak") ?? new Preferences();
        }
        static Preferences ReadOptions(string path)
        {
            if(!File.Exists(path)) return null;
            try {
                using(var reader=XmlReader.Create(path,new XmlReaderSettings{
                    DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=33554432}))
                {
                    var p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(reader);
                    // xml serializer can leave collection members null when the
                    // file contains xsi:nil; normalise them before use so a
                    // damaged file falls back cleanly instead of throwing.
                    if(p.Styles==null)p.Styles=new List<Swatch>();
                    if(p.Pins==null)p.Pins=new List<Pin>();
                    if(p.Groups==null)p.Groups=new List<Collection>();
                    if(p.Learned==null)p.Learned=new List<LearnedTip>();
                    p.Styles.RemoveAll(x=>x==null || string.IsNullOrWhiteSpace(x.Name));
                    if(p.Layout<0 || p.Layout>2)p.Layout=1;
                    // Retire ID 7 without shifting saved user palettes (IDs 8 and up).
                    if(p.Theme<0 || p.Theme==7 || p.Theme>7+p.Styles.Count) p.Theme=0;
                    if(p.Shortcut<0 || p.Shortcut>5)p.Shortcut=4;
                    p.NormalizeAppearance();
                    p.Pins.RemoveAll(x=>x==null || x.Id==Guid.Empty || string.IsNullOrEmpty(x.Scope));
                    p.Groups.RemoveAll(g=>g==null || string.IsNullOrWhiteSpace(g.Name) ||
                        g.Members==null || !p.CanUse(g.Alias,g));
                    return p;
                }
            } catch(Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); return null; }
        }
        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var stream=File.Create(temp)) new XmlSerializer(typeof(Preferences)).Serialize(stream,this);
                if(new FileInfo(temp).Length>33554432)
                    throw new IOException("Saved groups exceed 32 MiB. Reduce the selection or remove large embedded data.");
                if(File.Exists(path)){
                    // Never rotate an unreadable file over the last good settings.
                    string backup=ReadOptions(path)==null ? path+".damaged" : path+".bak";
                    File.Replace(temp,path,backup);
                } else File.Move(temp,path);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        internal List<Entry> Query(List<Entry> entries,string input,bool reverse,Func<string,List<Entry>,List<Entry>> native)
        {
            var term=input.Trim();
            if(term.Length==0 || term.StartsWith("@"))return Results(entries,input,reverse);
            var recipe=QuickCreate.Parse(input);
            if(recipe!=null){
                // Keep the quick-create row first but leave ordinary matches
                // underneath, matching GH2's palette instead of replacing them.
                var rows=new List<Entry>{recipe.Row()};
                rows.AddRange(Results(entries,input,reverse));
                return rows;
            }
            var local=Results(entries,input,reverse);
            return native==null?local:Search.Merge(local,native(term,local));
        }
        internal List<Entry> Results(List<Entry> entries,string input,bool reverse=false)
        {
            var q=input.Trim();
            if(q.Length==0) return entries;
            // Whole-token parsing (spaces or tabs) keeps @alias/@gr/@fv from
            // swallowing aliases that merely start with the same letters.
            var token=QueryGrammar.FirstToken(q).ToLowerInvariant();
            var rest=QueryGrammar.AfterToken(q);
            var groups=Groups??new List<Collection>();
            if(token=="@gr"){
                return groups.Where(g=>g.ToString().IndexOf(rest,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderBy(g=>g.Name).Select(g=>new Entry{Name=g.Name,Category="@"+g.Alias,
                        Nick=g.Alias,Group=g}).ToList();
            }
            if(token.StartsWith("@")){
                var group=groups.FirstOrDefault(g=>"@"+g.Alias==token);
                if(group!=null){
                    var ids=new HashSet<Guid>(group.Members);
                    var results=Search.Find(entries.Where(e=>ids.Contains(e.Id)),rest).ToList();
                    if(rest.Length==0) results.Insert(0,new Entry{Name=group.Name,Category=token,Nick=group.Alias,Group=group});
                    return results;
                }
                if(token=="@fv" || token=="@:fv"){
                    var stars=new HashSet<Guid>((Pins??new List<Pin>()).Where(x=>x.Scope=="*").Select(x=>x.Id));
                    return Search.Find(entries.Where(e=>stars.Contains(e.Id)),rest).ToList();
                }
                var preset=Context.ByAlias(token.Substring(1).TrimStart(':'));
                if(preset!=null && token!="@cr"){
                    // Preserve the curated directional order from Context.Next/
                    // Previous instead of inheriting the current catalog order.
                    // Prefer a built-in component when a plugin duplicates a
                    // curated name (for example two "Tree Statistics" entries).
                    var names=reverse?preset.Previous:preset.Next;
                    var byName=entries.Where(e=>e!=null).ToLookup(e=>(e.Name??"").Trim(),StringComparer.OrdinalIgnoreCase);
                    var curated=new List<Entry>();var seen=new HashSet<Entry>();
                    foreach(var name in names){
                        var matches=byName[name].ToList();
                        if(matches.Count>1 && matches.Any(e=>e.BuiltIn))matches=matches.Where(e=>e.BuiltIn).ToList();
                        foreach(var entry in matches)if(seen.Add(entry))curated.Add(entry);
                    }
                    return Search.Find(curated,rest).ToList();
                }
            }
            return Search.Find(entries,q).ToList();
        }
    }

    internal sealed class Theme
    {
        internal readonly string Name;
        internal readonly Color Paper,Ink,Highlight,Soft;
        internal static Color RGB(int n)=>Color.FromArgb(255,(n>>16)&255,(n>>8)&255,n&255);
        internal readonly byte Opacity;
        internal Theme(string name,int paper,int ink,int highlight,byte opacity=255)
        {
            Opacity=opacity;
            Name=name; Paper=RGB(paper); Ink=RGB(ink); Highlight=RGB(highlight);
            Soft=Color.FromArgb((Paper.R*2+Highlight.R)/3,(Paper.G*2+Highlight.G)/3,(Paper.B*2+Highlight.B)/3);
        }
        internal static readonly Theme[] Presets={
            new Theme("Porcelain",0xffffff,0x30343a,0xe3e6eb),
            new Theme("Sand",0xfffaf1,0x493729,0xf0dec3),
            new Theme("Mist",0xf6faff,0x233d60,0xd3e5ff),
            new Theme("Lilac",0xfcf9ff,0x443355,0xe8dcfa),
            new Theme("Rose",0xfffafa,0x552c38,0xf9dce4),
            new Theme("Midnight",0x22252e,0xf1f3fc,0x454d66)
        };
        internal static Theme Active {
            get {
                var p=Preferences.Current;
                if(p.Theme>=8 && p.Theme<8+p.Styles.Count)return p.Styles[p.Theme-8].Render();
                return p.Theme==6?new Theme("Custom",p.Paper,p.Ink,p.Highlight):
                    Presets[p.Theme>=0 && p.Theme<Presets.Length?p.Theme:0];
            }
        }
    }
}
