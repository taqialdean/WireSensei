// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Linq;

namespace WireSensei
{
    // Resolve only installed, visible component IDs on the existing catalog worker.
    // No constructors, document access, usage tracking or geometry evaluation.
    internal sealed class SocketSuggestions
    {
        internal readonly Dictionary<Guid,Entry> Installed=new Dictionary<Guid,Entry>();
        readonly Dictionary<Tuple<Guid,int,string>,Entry[]> rules =
            new Dictionary<Tuple<Guid,int,string>,Entry[]>();

        internal SocketSuggestions(List<Entry> catalog,Action<SocketSuggestions> register)
        {
            foreach(var entry in catalog)Installed[entry.Id]=entry;
            register?.Invoke(this);
        }

        internal void Add(Guid owner,int port,string key,params Guid[] targets)
        {
            if(!Installed.ContainsKey(owner))return;
            var tips=targets.Where(Installed.ContainsKey).Select(id=>Installed[id]).ToArray();
            if(tips.Length>0)rules.Add(Tuple.Create(owner,port,key),tips);
        }
        internal Entry[] Get(Guid owner,int index,Context type,bool reverse){
            return Lookup(Tuple.Create(owner,index,(reverse?"-":"")+type.Alias));
        }
        internal Entry[] Lookup(Tuple<Guid,int,string> key){
            rules.TryGetValue(key,out var tips);
            return tips;
        }

        internal IEnumerable<Tuple<Guid,int,string>> Keys=>rules.Keys;
        internal static IEnumerable<Entry> Ordered(List<Entry> items,Entry[] tips){
            if(tips==null)return items;
            return WithSuggestions(items,tips);
        }
        static IEnumerable<Entry> WithSuggestions(List<Entry> items,Entry[] tips){
            var shown=new HashSet<Guid>();
            foreach(var tip in tips)if(shown.Add(tip.Id))yield return tip;
            for(int i=0;i<items.Count;i++)
                if(!shown.Contains(items[i].Id))yield return items[i];
        }
    }
}
