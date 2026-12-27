// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using Grasshopper2.Framework;

namespace WireSensei.GH2
{
    /// <summary>
    /// Bridges Grasshopper 2's own content-aware proxy search (name, description,
    /// initials and rank) into shared catalog entries for plain typed queries.
    /// The shared scorer stays the primary matcher (aliases, whole words,
    /// acronyms, description words); native hits enrich whatever it missed.
    /// </summary>
    internal static class HostSearch
    {
        /// <summary>Upper bound of native proxy hits mapped per query.</summary>
        internal const int MaxHits=64;

        /// <summary>
        /// Runs SanitiseSearchQuery/Search on the UI thread and maps the ordered
        /// results onto the current catalog entries. Returns an empty list for
        /// blank text, text over 256 characters or host failures; never throws
        /// into the palette refresh path.
        /// </summary>
        internal static List<Entry> Find(string text,IList<Entry> catalog)
        {
            var found=new List<Entry>();
            if(string.IsNullOrWhiteSpace(text) || text.Length>256 || catalog==null)return found;
            string[] fragments;
            bool includeHidden,includeObsolete;
            try{fragments=ObjectProxies.SanitiseSearchQuery(text,out includeHidden,out includeObsolete);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return found;}
            if(fragments==null || fragments.Length==0)return found;
            // Grasshopper2.Maths is a host class here (not a namespace), so the
            // nested result collector is named fully instead of with a using.
            var hits=new Grasshopper2.Maths.MaximumSearchMultiple<object>(MaxHits);
            try{ObjectProxies.Search(fragments,includeHidden,includeObsolete,hits);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return found;}
            // Build the id lookup only when the host actually returned a proxy.
            Dictionary<Guid,Entry> byId=null;
            foreach(var value in hits.Values){
                var proxy=value as ObjectProxy;
                if(proxy==null)continue;
                if(byId==null){
                    byId=new Dictionary<Guid,Entry>();
                    foreach(var entry in catalog)
                        if(entry!=null && entry.Id!=Guid.Empty && !byId.ContainsKey(entry.Id))byId[entry.Id]=entry;
                }
                Entry match;
                if(byId.TryGetValue(proxy.Id,out match))found.Add(match);
            }
            return found;
        }
    }
}
