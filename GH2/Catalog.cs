// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.IO;
using Grasshopper2.Framework;

namespace WireSensei.GH2
{
    // Call on the GH2 UI thread. Only plain metadata crosses into RankingWorker.
    // No document edits, object construction, or GH1 preferences.
    internal static class Catalog
    {
        internal static bool Visible(ObjectProxy proxy)=>
            proxy!=null && !proxy.Obsolete && proxy.Id!=Guid.Empty &&
            proxy.Nomen.Rank!=Grasshopper2.UI.Rank.Hidden &&
            (proxy.Plugin==null || !FleetingPlugins.IsFleeting(proxy.Plugin.Id));

        /// <summary>
        /// True for GH2's own component plugins loaded from the Grasshopper 2
        /// install folder, false for plugins installed from user packages.
        /// Null-plugin core proxies are treated as built-in.
        /// </summary>
        static bool BuiltIn(ObjectProxy proxy){
            try{
                if(proxy==null)return false;
                if(proxy.Plugin==null)return true;
                string location=proxy.Plugin.Location;
                if(string.IsNullOrEmpty(location))return false;
                string root=Path.GetDirectoryName(typeof(ObjectProxies).Assembly.Location);
                if(string.IsNullOrEmpty(root))return false;
                string folder=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                return Path.GetFullPath(location).StartsWith(folder,StringComparison.OrdinalIgnoreCase);
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return false;}
        }

        /// <summary>
        /// Captures plain catalog records on the GH2 UI thread. Existing fields
        /// stay unchanged; Category is Nomen.Chapter, Section is Nomen.Section
        /// for host context filters, and Terms/Terms[0] carry all verified GH2
        /// aliases and operator symbols for the shared search.
        /// </summary>
        internal static RankingJob Capture()
        {
            var entries=new List<Entry>();
            var seen=new HashSet<Guid>();
            foreach(var proxy in ObjectProxies.Proxies){
                if(!Visible(proxy))continue;
                var nomen=proxy.Nomen;
                var name=(nomen.Name??"").Trim();
                if(name.Length==0 || !seen.Add(proxy.Id))continue;
                string[] terms;
                NativeRules.Aliases.TryGetValue(proxy.Id,out terms);
                entries.Add(new Entry{
                    Id=proxy.Id,
                    Name=name,
                    Nick=terms!=null && terms.Length>0?terms[0]:"",
                    Terms=terms,
                    Category=(nomen.Chapter??"").Trim(),
                    Section=(nomen.Section??"").Trim(),
                    Info=nomen.Info??"",
                    BuiltIn=BuiltIn(proxy)
                });
            }
            // Pass only a plain snapshot of the separate GH2 learning scores
            // into the ranking worker; no GH2 document objects cross threads.
            return new RankingJob{
                Catalog=entries,
                RegisterRules=NativeRules.Register,
                Learned=Gh2Learning.Scores(Gh2Preferences.Current.StatisticalRanking)
            };
        }
    }
}
