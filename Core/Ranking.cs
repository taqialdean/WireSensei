// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Linq;

namespace WireSensei
{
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
        internal Action<SocketSuggestions> RegisterRules=null;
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
                    // Sort by trimmed display name and keep built-in host
                    // components ahead of same-named third-party duplicates.
                    // Leading spaces in plugin names must never jump the queue.
                    Search.SortCatalog(Catalog);
                    Result=new ResultCache(Catalog,RegisterRules);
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
        internal void ApplyLearning(List<LearnedTip> profile){
            rankings.Clear();
            if(profile==null || profile.Count==0)return;
            var known=Suggestions.Keys.ToLookup(x=>Tuple.Create(x.Item1,x.Item2,x.Item3.StartsWith("-")));
            foreach(var group in profile.Where(t=>t!=null && t.Files>0 && Suggestions.Installed.ContainsKey(t.Owner)
                    && Suggestions.Installed.ContainsKey(t.Target))
                .GroupBy(t=>Tuple.Create(t.Owner,t.Port,t.Reverse))){
                var counts=group.GroupBy(t=>t.Target).ToDictionary(g=>g.Key,g=>g.Max(t=>t.Files));
                var total=counts.Values.Sum(x=>(double)x);
                // Learned choices with at least two observations lead this
                // component/socket's suggestions; unlearned curated preset
                // suggestions follow in their fixed order. Single observations
                // stay out until they repeat, so one accidental wire cannot
                // permanently displace the curated order.
                var trained=counts.Where(x=>x.Value>=2).OrderByDescending(x=>x.Value)
                    .ThenBy(x=>x.Key).Take(4).Select(x=>Suggestions.Installed[x.Key]).ToArray();
                var k=group.Key;
                var fallback=Tuple.Create(k.Item1,k.Item2,k.Item3?"-*":"*");
                foreach(var key in known[k].DefaultIfEmpty(fallback)){
                    var preset=Suggestions.Lookup(key)??Array.Empty<Entry>();
                    var ordered=trained.Concat(preset.Where(entry=>!trained.Contains(entry))).ToArray();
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
                var basis=n>=2?"learned":pos>=0?"preset #"+(pos+1):tips.Contains(entry)?"learned":"type / catalog";
                return (i+1)+". "+entry.Name+"  \u00b7  "+basis+(n>0?"  \u00b7  "+n+" votes ("+(n/rank.Total).ToString("P0")+")":"");
            });
            return name+"  \u00b7  "+(reverse?"Input ":"Output ")+(index+1)+"  \u00b7  "+context.Label+(personalized?"":"  \u00b7  Statistical ranking off")+"\n\n"+string.Join("\n",rows);
        }
        ResultCache(ResultCache source){
            Suggestions=source.Suggestions;defaults=source.defaults;Start=source.Start;
        }
        internal ResultCache Fork()=>new ResultCache(this);
        internal ResultCache(List<Entry> catalog,Action<SocketSuggestions> registerRules)
        {
            foreach(var entry in catalog)Search.Index(entry);
            Suggestions=new SocketSuggestions(catalog,registerRules);
            // Keep caller list order intact (socket rules read it by reference),
            // but build suggestion lists from a trimmed-name/built-in sorted copy.
            var orderedCatalog=new List<Entry>(catalog);
            Search.SortCatalog(orderedCatalog);
            var names=catalog.ToLookup(e=>(e.Name??"").Trim(),StringComparer.OrdinalIgnoreCase);
            var starterTips=new[]{"Construct Point","Point","Curve","Mesh","Surface","Brep","Number Slider","Panel","Value List","Vector","Line","Circle"}.SelectMany(n=>names[n]).ToList();
            Start=Search.RankSuggestions(orderedCatalog,starterTips,null);
            var starters=Context.Build(catalog);
            foreach(var pair in starters){
                bool reverse=pair.Key.StartsWith("-",StringComparison.Ordinal);
                string alias=reverse?pair.Key.Substring(1):pair.Key;
                defaults[pair.Key]=Search.RankSuggestions(orderedCatalog,pair.Value,alias);
            }
        }
        internal List<Entry> Get(Context context,bool reverse)=>defaults[Key(context,reverse)];
    }
}

