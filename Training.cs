// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using GH_IO.Serialization;

namespace WireSensei
{
    // Archive chunks only. Never extract a GH_Document, construct a component or solve a file.
    internal sealed class Training
    {
        readonly HashSet<Guid> documents=new HashSet<Guid>();
        internal readonly LearningProfile Batch=new LearningProfile();
        internal int Skipped,Duplicates,Wires;
        internal int Files=>documents.Count;
        internal static Training Read(IEnumerable<string> files){
            var result=new Training();
            foreach(var file in files.OrderByDescending(File.GetLastWriteTimeUtc)){
                try{
                    var archive=new GH_Archive();
                    var ext=Path.GetExtension(file).ToLowerInvariant();
                    if(new FileInfo(file).Length>32L*1024*1024)throw new InvalidDataException();
                    if(ext==".ghx"){
                        var xml=File.ReadAllText(file);
                        using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{
                            DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=33554432
                        }))while(reader.Read()){}
                        if(!archive.Deserialize_Xml(xml))throw new InvalidDataException();
                    }else if(ext!=".gh" || !archive.ReadFromFile(file))throw new InvalidDataException();
                    result.Scan(archive.GetRootNode.FindChunk("Definition"));
                }catch(Exception ex) when(!(ex is OutOfMemoryException)){result.Skipped++;}
            }
            return result;
        }
        void Scan(GH_IReader definition){
            var id=definition.FindChunk("DocumentHeader").GetGuid("DocumentID");
            if(id==Guid.Empty)throw new InvalidDataException();
            if(documents.Contains(id)){Duplicates++;return;}
            var outputs=new Dictionary<Guid,Tuple<Guid,int>>();
            var inputs=new List<Tuple<Guid,int,Guid>>();
            foreach(GH_IReader obj in definition.FindChunk("DefinitionObjects").Chunks){
                if(obj.Name!="Object" || !obj.ItemExists("GUID"))continue;
                var owner=obj.GetGuid("GUID");
                var body=obj.FindChunk("Container");
                if(body==null || owner==Guid.Empty)continue;
                var ports=body.FindChunk("ParameterData")??body;
                if(ports==body && body.ItemExists("InstanceGuid") &&
                    !body.Chunks.Cast<GH_IReader>().Any(c=>c.Name=="param_output" || c.Name=="param_input" ||
                        c.Name=="OutputParam" || c.Name=="InputParam")){
                    outputs[body.GetGuid("InstanceGuid")]=Tuple.Create(owner,0);
                    foreach(var item in body.Items)
                        if(item.Name=="Source" && item.Index>=0)
                            inputs.Add(Tuple.Create(owner,0,body.GetGuid("Source",item.Index)));
                }
                foreach(GH_IReader port in ports.Chunks){
                    if(port.Index<0)continue;
                    if(port.Name=="param_output" || port.Name=="OutputParam"){
                        if(port.ItemExists("InstanceGuid"))outputs[port.GetGuid("InstanceGuid")]=Tuple.Create(owner,port.Index);
                    }else if(port.Name=="param_input" || port.Name=="InputParam"){
                        foreach(var item in port.Items)
                            if(item.Name=="Source" && item.Index>=0)
                                inputs.Add(Tuple.Create(owner,port.Index,port.GetGuid("Source",item.Index)));
                    }
                }
            }
            var votes=new HashSet<Tuple<Guid,int,bool,Guid>>();
            foreach(var input in inputs){
                if(!outputs.TryGetValue(input.Item3,out var source) || source.Item1==input.Item1)continue;
                votes.Add(Tuple.Create(source.Item1,source.Item2,false,input.Item1));
                votes.Add(Tuple.Create(input.Item1,input.Item2,true,source.Item1));
                Wires++;
            }
            documents.Add(id);
            Batch.Documents.Add(new FileVotes{Id=id,Revision=DateTime.UtcNow.Ticks,
                Votes=votes.Select(x=>LearningProfile.Vote(x.Item1,x.Item2,x.Item3,x.Item4)).ToList()});
        }
        internal List<LearnedTip> Summarize(){
            return Batch.Scores().Where(x=>x.Files>=2).ToList();
        }
    }
}
