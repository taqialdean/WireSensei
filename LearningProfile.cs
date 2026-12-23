// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Serialization;

namespace WireSensei
{
    public sealed class FileVotes
    {
        [XmlAttribute] public Guid Id;
        [XmlAttribute] public long Revision;
        [XmlElement("Vote")] public List<string> Votes=new List<string>();
    }
    public sealed class WireUse
    {
        [XmlAttribute] public Guid Document,Output,Input;
        [XmlAttribute] public string Forward,Backward;
        internal Tuple<Guid,Guid,Guid> Key=>Tuple.Create(Document,Output,Input);
    }

    // Only IDs, socket positions, revision times and counts. No project names or contents.
    public sealed class LearningProfile
    {
        public int Version=1;
        public List<FileVotes> Documents=new List<FileVotes>();
        public List<WireUse> Uses=new List<WireUse>();
        public List<LearnedTip> Legacy=new List<LearnedTip>();
        internal static string Vote(Guid owner,int port,bool reverse,Guid target)=>
            owner.ToString("N")+":"+port+":"+(reverse?"I":"O")+":"+target.ToString("N");
        static LearnedTip Parse(string s){
            var v=(s??"").Split(':');
            if(v.Length!=4 || !Guid.TryParseExact(v[0],"N",out var a) || a==Guid.Empty ||
                !int.TryParse(v[1],out var i) || i<0 || (v[2]!="I" && v[2]!="O") ||
                !Guid.TryParseExact(v[3],"N",out var b) || b==Guid.Empty)
                throw new InvalidDataException("Invalid socket in the learning profile.");
            return new LearnedTip{Owner=a,Port=i,Reverse=v[2]=="I",Target=b};
        }
        internal void Merge(LearningProfile incoming,bool direct=false){
            var byId=Documents.ToDictionary(x=>x.Id);
            foreach(var d in incoming.Documents){
                if(!byId.TryGetValue(d.Id,out var prior) || direct || d.Revision>prior.Revision)
                    byId[d.Id]=d;
            }
            Documents=byId.Values.ToList();
            var known=new HashSet<Tuple<Guid,Guid,Guid>>(Uses.Select(x=>x.Key));
            foreach(var w in incoming.Uses)if(known.Add(w.Key))Uses.Add(w);
            Legacy=Legacy.Concat(incoming.Legacy).GroupBy(t=>Vote(t.Owner,t.Port,t.Reverse,t.Target))
                .Select(g=>g.OrderByDescending(t=>t.Files).First()).ToList();
        }
        internal List<LearnedTip> Scores(){
            var totals=new Dictionary<string,int>();
            var live=new HashSet<Tuple<Guid,string>>();
            void Count(string s){totals.TryGetValue(s,out var n);totals[s]=n+1;}
            foreach(var w in Uses){
                live.Add(Tuple.Create(w.Document,w.Forward));
                live.Add(Tuple.Create(w.Document,w.Backward));
            }
            foreach(var d in Documents)foreach(var v in d.Votes)
                if(!live.Contains(Tuple.Create(d.Id,v)))Count(v);
            // Legacy imports may overlap re-imported definitions, but predate live recording.
            foreach(var t in Legacy){
                string key=Vote(t.Owner,t.Port,t.Reverse,t.Target);
                totals.TryGetValue(key,out var n);totals[key]=Math.Max(t.Files,n);
            }
            foreach(var w in Uses){Count(w.Forward);Count(w.Backward);}
            return totals.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal)
                .Select(x=>{var t=Parse(x.Key);t.Files=x.Value;return t;}).ToList();
        }
        void Validate(){
            if(Version!=1)throw new InvalidDataException("Unsupported profile version.");
            var ids=new HashSet<Guid>();
            foreach(var d in Documents){
                if(d==null || d.Id==Guid.Empty || !ids.Add(d.Id) || d.Revision<0 || d.Revision>DateTime.MaxValue.Ticks)
                    throw new InvalidDataException("Invalid document record.");
                d.Votes=d.Votes.Distinct().ToList();
                foreach(var v in d.Votes)Parse(v);
            }
            var wires=new HashSet<Tuple<Guid,Guid,Guid>>();
            foreach(var w in Uses){
                if(w==null || w.Document==Guid.Empty || w.Output==Guid.Empty || w.Input==Guid.Empty || !wires.Add(w.Key))
                    throw new InvalidDataException("Invalid wire record.");
                var a=Parse(w.Forward);var b=Parse(w.Backward);
                if(a.Reverse || !b.Reverse || a.Owner!=b.Target || b.Owner!=a.Target)
                    throw new InvalidDataException("Mismatched wire directions.");
            }
            foreach(var t in Legacy)if(t==null || t.Owner==Guid.Empty || t.Target==Guid.Empty || t.Port<0 || t.Files<1)
                throw new InvalidDataException("Invalid legacy score.");
        }
        const int Limit=32*1024*1024;
        static readonly XmlSerializer serializer=new XmlSerializer(typeof(LearningProfile));
        internal static LearningProfile Read(string path){
            if(new FileInfo(path).Length>Limit)throw new InvalidDataException("Profile exceeds 32 MiB.");
            using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,
                    XmlResolver=null,MaxCharactersInDocument=Limit})){
                var profile=(LearningProfile)serializer.Deserialize(reader);
                profile.Validate();
                return profile;
            }
        }
        internal void Write(string path){
            Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=File.Open(temp,FileMode.CreateNew,FileAccess.Write))serializer.Serialize(stream,this);
                if(new FileInfo(temp).Length>Limit)throw new InvalidDataException("Profile exceeds 32 MiB.");
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }

    internal static class LearningStore
    {
        internal static readonly string PathName=Path.Combine(Path.GetDirectoryName(Preferences.FileName),"learning.xml");
        // Serialize read/modify/write across Rhino processes. Called off the canvas thread.
        internal static LearningProfile Update(LearningProfile delta,bool direct,bool reset,List<LearnedTip> legacy,string path=null){
            path=path??PathName;
            using(var mutex=new Mutex(false,@"Local\WireSenseiLearningV1")){
                try{if(!mutex.WaitOne(15000))throw new IOException("Profile busy. Try again.");}
                catch(AbandonedMutexException){}
                try{
                    var p=reset?new LearningProfile():File.Exists(path)?LearningProfile.Read(path):
                        new LearningProfile{Legacy=legacy};
                    if(delta!=null)p.Merge(delta,direct);
                    if(reset || delta!=null)p.Write(path);
                    return p;
                }finally{mutex.ReleaseMutex();}
            }
        }
    }
}
