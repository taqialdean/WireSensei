// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WireSensei
{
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
