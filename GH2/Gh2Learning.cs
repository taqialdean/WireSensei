// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Grasshopper2.Components;
using Grasshopper2.Doc;
using Grasshopper2.Framework;
using Grasshopper2.Parameters;
using Eto.Forms;

namespace WireSensei.GH2
{
    /// <summary>
    /// GH2-only statistical learning. Direct wires that stay connected for two
    /// seconds are recorded as anonymous component/socket identifiers in the
    /// shared LearningProfile format, stored in a dedicated GH2 `.wslearn`
    /// file. GH1 learning files are never read or written. Recorded scores are
    /// passed to RankingJob only when GH2's StatisticalRanking option is on.
    /// </summary>
    internal static class Gh2Learning
    {
        /// <summary>GH2-only learning profile filename inside the GH2 settings folder.</summary>
        internal const string FileName="WireSensei-GH2.wslearn";
        /// <summary>Optional diagnostic/test path override; production leaves this null.</summary>
        internal static string PathOverride;
        /// <summary>Separate mutex name so GH2 and GH1 stores never contend or share state.</summary>
        const string MutexName=@"Local\WireSenseiLearningGH2V1";

        /// <summary>One provisional wire waiting for the two-second connection check.</summary>
        sealed class PendingWire
        {
            internal Document Document;
            internal IParameter Source;
            internal IParameter Target;
        }

        static readonly object gate=new object();
        static readonly List<PendingWire> pending=new List<PendingWire>();
        static UITimer confirmTimer;
        static LearningProfile profile;
        static List<LearnedTip> scores=new List<LearnedTip>();
        static bool loaded;
        static volatile int version;

        /// <summary>Increments whenever scores change so the listener rebuilds its catalog job.</summary>
        internal static int Version=>version;

        /// <summary>Default GH2 settings-folder path for the separate learning profile.</summary>
        internal static string DefaultPath
        {
            get
            {
                var root=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(Path.Combine(root,"Grasshopper2"),"Settings"),FileName);
            }
        }

        /// <summary>Active profile path, or the diagnostic/test override.</summary>
        internal static string ActivePath=>string.IsNullOrEmpty(PathOverride)?DefaultPath:PathOverride;
        /// <summary>Exposed active path so export/import can refuse overwriting the live profile.</summary>
        internal static string ActiveFilePath=>ActivePath;

        /// <summary>
        /// Overrides the profile path for isolated harness tests. Passing null
        /// returns to the default GH2 settings path. Clears cached scores.
        /// </summary>
        internal static void UsePath(string path)
        {
            lock(gate)
            {
                PathOverride=string.IsNullOrEmpty(path)?null:path;
                loaded=false;
                profile=null;
                scores=new List<LearnedTip>();
                version++;
            }
        }

        /// <summary>
        /// Returns a snapshot of learned tips for RankingJob when statistical
        /// ranking is enabled, or null when disabled. Loads the GH2 profile
        /// lazily on first use.
        /// </summary>
        internal static List<LearnedTip> Scores(bool statisticalRanking)
        {
            if(!statisticalRanking)return null;
            lock(gate)
            {
                EnsureLoaded();
                return new List<LearnedTip>(scores);
            }
        }

        /// <summary>
        /// Returns the loaded GH2 profile for read-only display in the
        /// statistics window. Loads lazily; callers must not mutate it.
        /// </summary>
        internal static LearningProfile Snapshot()
        {
            lock(gate)
            {
                EnsureLoaded();
                return profile??new LearningProfile();
            }
        }

        /// <summary>Loads the profile and derives vote scores once per path/version.</summary>
        static void EnsureLoaded()
        {
            if(loaded)return;
            loaded=true;
            try
            {
                var path=ActivePath;
                profile=File.Exists(path)?LearningProfile.Read(path):new LearningProfile();
                scores=profile.Scores();
            }
            catch(Exception ex)
            {
                Debug.WriteLine(ex);
                profile=new LearningProfile();
                scores=new List<LearnedTip>();
            }
        }

        /// <summary>
        /// Merges a batch of observed wire uses into the GH2 profile, optionally
        /// resets it, and atomically writes the `.wslearn` file. New scores are
        /// published to the listener by incrementing Version.
        /// </summary>
        internal static LearningProfile Update(LearningProfile delta,bool reset=false,string path=null)
        {
            var target=string.IsNullOrEmpty(path)?ActivePath:path;
            using(var mutex=new Mutex(false,MutexName))
            {
                try{if(!mutex.WaitOne(15000))throw new IOException("GH2 learning profile is busy.");}
                catch(AbandonedMutexException){/* Previous Rhino process died; the file is still read safely. */}
                try
                {
                    var existing=reset?new LearningProfile():File.Exists(target)?LearningProfile.Read(target):new LearningProfile();
                    if(delta!=null)existing.Merge(delta);
                    if(reset || delta!=null)existing.Write(target);
                    if(string.Equals(Path.GetFullPath(target),Path.GetFullPath(ActivePath),StringComparison.OrdinalIgnoreCase))
                    {
                        lock(gate)
                        {
                            profile=existing;
                            scores=existing.Scores();
                            loaded=true;
                            version++;
                        }
                    }
                    return existing;
                }
                finally{mutex.ReleaseMutex();}
            }
        }

        /// <summary>
        /// Writes a copy of the GH2 learning profile to an explicit export path.
        /// The live profile path itself must not be used as an export target.
        /// </summary>
        internal static void ExportTo(string path)
        {
            lock(gate){
                EnsureLoaded();
                (profile??new LearningProfile()).Write(path);
            }
        }

        /// <summary>
        /// Reads a WireSensei `.wslearn` profile and merges its records into
        /// the live GH2 profile (newer document revisions win, wire uses and
        /// legacy scores combine). Used by Learning → Import and merge profile.
        /// </summary>
        internal static LearningProfile ImportAndMerge(string path)
        {
            var incoming=LearningProfile.Read(path);
            var target=ActivePath;
            using(var mutex=new Mutex(false,MutexName))
            {
                try{if(!mutex.WaitOne(15000))throw new IOException("GH2 learning profile is busy.");}
                catch(AbandonedMutexException){/* previous process ended; continue with the file */}
                try{
                    var existing=File.Exists(target)?LearningProfile.Read(target):new LearningProfile();
                    existing.Merge(incoming);
                    existing.Write(target);
                    lock(gate){
                        profile=existing;
                        scores=existing.Scores();
                        loaded=true;
                        version++;
                    }
                    return existing;
                }
                finally{mutex.ReleaseMutex();}
            }
        }

        /// <summary>
        /// Schedules a newly observed source-to-target wire for the two-second
        /// confirmation timer. Called only when the wire is created; the timer
        /// restarts on each event, matching GH1's continuous learning rhythm.
        /// </summary>
        internal static void Watch(Document doc,IParameter source,IParameter target)
        {
            try
            {
                if(!Gh2Preferences.Current.ContinuousLearning || doc==null || source==null || target==null)return;
                EnsureTimer();
                pending.Add(new PendingWire{Document=doc,Source=source,Target=target});
                confirmTimer.Stop();
                confirmTimer.Start();
            }
            catch(Exception ex){Debug.WriteLine(ex);}
        }

        /// <summary>Creates the UI-thread confirmation timer on first recorded wire.</summary>
        static void EnsureTimer()
        {
            if(confirmTimer!=null)return;
            confirmTimer=new UITimer{Interval=2.0};
            confirmTimer.Elapsed+=(s,e)=>{
                confirmTimer.Stop();
                ConfirmWires();
            };
        }

        /// <summary>Stops the confirmation timer and drops unconfirmed observations.</summary>
        internal static void ForgetPending()
        {
            confirmTimer?.Stop();
            pending.Clear();
        }

        /// <summary>
        /// Confirms that each pending wire is still connected in the same live
        /// document, maps endpoints to proxy IDs/ports, and merges one anonymous
        /// LearningProfile batch for all confirmed uses.
        /// </summary>
        static void ConfirmWires()
        {
            if(pending.Count==0)return;
            var wires=pending.ToList();
            pending.Clear();
            if(!Gh2Preferences.Current.ContinuousLearning || !Gh2Preferences.Current.Enabled)return;
            var batch=new LearningProfile();
            foreach(var wire in wires)
            {
                try
                {
                    var doc=wire.Document;
                    if(doc==null || doc.Identity==Guid.Empty)continue;
                    if(doc.Objects.FindParameter(wire.Source.InstanceId)!=wire.Source ||
                       doc.Objects.FindParameter(wire.Target.InstanceId)!=wire.Target)continue;
                    // The learned fact is a still-existing input-to-output wire.
                    if(!wire.Target.Inputs.ToArray().Contains(wire.Source.InstanceId))continue;
                    Guid ownerId,targetId;
                    int from,to;
                    if(!Owner(wire.Source,false,out ownerId,out from) ||
                       !Owner(wire.Target,true,out targetId,out to))continue;
                    batch.Uses.Add(new WireUse{
                        Document=doc.Identity,
                        Output=wire.Source.InstanceId,
                        Input=wire.Target.InstanceId,
                        Forward=LearningProfile.Vote(ownerId,from,false,targetId),
                        Backward=LearningProfile.Vote(targetId,to,true,ownerId)
                    });
                }
                catch(Exception ex){Debug.WriteLine(ex);}
            }
            if(batch.Uses.Count>0)
            {
                try{Update(batch);}
                catch(Exception ex){Debug.WriteLine(ex);}
            }
        }

        /// <summary>
        /// Maps a live GH2 parameter to the stable catalog proxy ID and socket
        /// index used by ranking rules. Component sockets use their owning
        /// component proxy and real port index; standalone parameters use their
        /// parameter proxy at index zero.
        /// </summary>
        static bool Owner(IParameter port,bool input,out Guid ownerId,out int index)
        {
            ownerId=Guid.Empty;
            index=-1;
            if(port==null)return false;
            var component=port.ParentObject as Component;
            if(component!=null)
            {
                index=input?component.Parameters.IndexOfInput(port):component.Parameters.IndexOfOutput(port);
                var proxy=ObjectProxies.FindByType(component.GetType());
                if(proxy!=null)ownerId=proxy.Id;
            }
            else
            {
                index=0;
                var proxy=ObjectProxies.FindByType(port.GetType());
                if(proxy!=null)ownerId=proxy.Id;
            }
            return ownerId!=Guid.Empty && index>=0;
        }
    }
}
