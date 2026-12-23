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

        internal SocketSuggestions(List<Entry> catalog)
        {
            var Amplitude=new Guid("6ec39468-dae7-4ffa-a766-f2ab22a2c62e");
            var Area=new Guid("86b28a7e-94d9-4791-8306-e13e10d5f8d5");
            var BBClosest=new Guid("1e6b0dbb-29a6-4ede-938f-d1280d9e46fd");
            var BBConstruct=new Guid("de62f1cd-5e5c-4372-b1bb-2494ed62d349");
            var BBDeconstruct=new Guid("27762e37-a208-4c07-ba02-da650f7052b1");
            var BBExtrude=new Guid("860bd3b6-41c7-4b72-8e6b-c9f1e602238e");
            var BoundarySurfaces=new Guid("d51e9b65-aa4e-4fd6-976c-cef35d421d05");
            var Bounds=new Guid("f44b92b0-3b5b-493a-86f4-fd7408c3daf3");
            var Circle=new Guid("807b86e3-be8d-4970-92b5-f8cdcb45b06b");
            var Circle3Pt=new Guid("47886835-e3ff-4516-a3ed-1b419f055464");
            var CircleCNR=new Guid("d114323a-e6ee-4164-946b-e4ca0ce15efa");
            var ConstructDomain=new Guid("d1a28e95-cf96-4936-bf34-8bf142d731bf");
            var CurveClosestPoint=new Guid("2dc44b22-b1dd-460a-a704-6462d6e91096");
            var Deconstruct=new Guid("9abae6b7-fa1d-448c-9209-4a8155345841");
            var DeconstructDomain=new Guid("825ea536-aebb-41e9-af32-8baeb2ecb590");
            var Distance=new Guid("93b8e93d-f932-402c-b435-84be04d87666");
            var DivideCurve=new Guid("2162e72e-72fc-4bf8-9459-d4d82fa8aa14");
            var EndPoints=new Guid("11bbd48b-bb0a-4f1b-8167-fa297590390d");
            var EvaluateCurve=new Guid("fc6979e4-7e91-4508-8e05-37c680779751");
            var Extrude=new Guid("962034e9-cc27-4394-afc4-5c16e3447cf9");
            var Interpolate=new Guid("2b2a4145-3dff-41d4-a8de-1ea9d29eef33");
            var JoinCurves=new Guid("8073a420-6bec-49e3-9b18-367f6fd76ac3");
            var Length=new Guid("c75b62fa-0a33-4da7-a5bd-03fd0068fd93");
            var Line=new Guid("4c4e56eb-2f04-43f9-95a3-cc46a14f495a");
            var LineSDL=new Guid("4c619bc9-39fd-4717-82a6-1e07ea237bbe");
            var ListItem=new Guid("59daf374-bc21-4a5e-8282-5504fb7ae9ae");
            var ListLength=new Guid("1817fd29-20ae-4503-b542-f0fb651e67d7");
            var Loft=new Guid("a7a41d0a-2188-4f7a-82cc-1a2c4e4ec850");
            var Move=new Guid("e9eb1dcf-92f6-4d4d-84ae-96222d60f56b");
            var OffsetCurve=new Guid("1a38d325-98de-455c-93f1-bca431bc1243");
            var PerpFrame=new Guid("69f3e5ee-4770-44b3-8851-ae10ae555398");
            var PerpFrames=new Guid("983c7600-980c-44da-bc53-c804067f667f");
            var Pipe=new Guid("adeadd58-4e28-46ed-853a-b590507d892e");
            var PlaneNormal=new Guid("cfb6b17f-ca82-4f5d-b604-d4f69f569de3");
            var PointList=new Guid("cc14daa5-911a-4fcc-8b3b-1149bf7f2eeb");
            var PolyLine=new Guid("71b5b089-500a-4ea6-81c5-2f960441a0e8");
            var Range=new Guid("9445ca40-cc73-4861-a455-146308676855");
            var RemapNumbers=new Guid("2fcc2743-8339-4cdf-a046-a1f17439191d");
            var Shatter=new Guid("2ad2a4d4-3de1-42f6-a4b8-f71835f35710");
            var UnitX=new Guid("79f9fbb3-8f1d-4d9a-88a9-f7961b1012cd");
            var UnitY=new Guid("d3d195ea-2d59-4ffa-90b1-8b7ff3369f69");
            var UnitZ=new Guid("9103c240-a6a9-4223-9b42-dbd19bf38e2b");
            var Vector2Pt=new Guid("934ede4a-924a-4973-bb05-0dc4b36fae75");
            var VectorLength=new Guid("675e31bf-1775-48d7-bb8d-76b77786dd53");
            var BRepEdges=new Guid("0148a65d-6f42-414a-9db7-9a9b2eb78437");
            var BoundingBox=new Guid("0bb3d234-9097-45db-9998-621639c87d3b");
            var BoxCorners=new Guid("a10e8cdf-7c7a-4aac-aa70-ddb7010ab231");
            var CenterBox=new Guid("28061aae-04fb-4cb5-ac45-16f3b66bc0a4");
            var ColourHSV=new Guid("5958a658-20c2-4a2b-86ba-4d1b81bf5348");
            var ColourRGB=new Guid("49d2e200-b34e-4e1c-82a3-07feb4cb9378");
            var Concatenate=new Guid("2013e425-8713-42e2-a661-b57e78840337");
            var ConstructPoint=new Guid("3581f42a-9592-4549-bd6b-1c0fc39d067b");
            var ConstructVector=new Guid("56b92eab-d121-43f7-94d3-6cd8f0ddead8");
            var CreateOGLMaterial=new Guid("76975309-75a6-446a-afed-f8653720a9f2");
            var CullIndex=new Guid("501aecbb-c191-4d13-83d6-7ee32445ac50");
            var DeconstructBox=new Guid("db7d83b1-2898-4ef9-9be5-4e94b4e2048d");
            var DeconstructBrep=new Guid("750520b2-c535-4763-90ed-099ab4784ca9");
            var DeconstructMesh=new Guid("ba2d8f57-0738-42b4-b5a5-fe4d853517eb");
            var DivideInterval=new Guid("75ef4190-91a2-42d9-a245-32a7162b0384");
            var DivideSurface=new Guid("5106bafc-d5d4-4983-83e7-7be3ed07f502");
            var Entwine=new Guid("c9785b8e-2f30-4f90-8ee3-cca710f82402");
            var EvaluateSurface=new Guid("353b206e-bde5-4f02-a913-b3b8a977d4b9");
            var InterpolateColours=new Guid("8b4da37d-1124-436a-9de2-952e4224a220");
            var IntervalBox=new Guid("79aa7f47-397c-4d3f-9761-aaf421bb7f5f");
            var IsoTrim=new Guid("6a9ccaab-1b03-484e-bbda-be9c81584a66");
            var Mesh=new Guid("e2c0f9db-a862-4bd9-810c-ef2610e7a56f");
            var MeshBRep=new Guid("60e7defa-8b21-4ee1-99aa-a9223d6134ff");
            var MeshBox=new Guid("2696bd14-3fb5-4750-827f-86df6c31d664");
            var MeshEdges=new Guid("2b9bf01d-5fe5-464c-b0b3-b469eb5f2efb");
            var MeshJoin=new Guid("4bc9dbbf-fec8-4348-a3af-e33e7edc8e7b");
            var MeshSurfaceUV=new Guid("58cf422f-19f7-42f7-9619-fc198c51c657");
            var MeshWeld=new Guid("9f6d85c9-1143-4538-bca7-69dcb11a74ef");
            var ReplaceText=new Guid("4df8df00-3635-45bd-95e6-f9206296c110");
            var ReverseList=new Guid("6ec97ea8-c559-47a2-8d0f-ce80c794d1f4");
            var Series=new Guid("e64c5fb1-845c-4ab1-8911-5f338516ba67");
            var ShiftList=new Guid("4fdfe351-6c07-47ce-9fb9-be027fb62186");
            var SortList=new Guid("6f93d366-919f-4dda-a35e-ba03dd62799b");
            var SurfaceClosestPoint=new Guid("4a9e9a8e-0943-4438-b360-129c30f2bb0f");
            var TextJoin=new Guid("1274d51a-81e6-4ccf-ad1f-0edf4c769cac");
            var TextLength=new Guid("dca05f6f-e3d9-42e3-b3bb-eb20363fb335");
            var TextSplit=new Guid("04887d01-504c-480e-b2a2-01ea19cc5922");
            var TreeBranch=new Guid("3a710c1e-1809-4e19-8c15-82adce31cd62");
            var TreeStatistics=new Guid("99bee19d-588c-41a0-b9b9-1d00fb03ea1a");
            var UnitVector=new Guid("d2da1306-259a-4994-85a4-672d8a4c7805");
            var VectorCrossProduct=new Guid("2a5cfb31-028a-4b34-b4e1-9b20ae15312e");
            var VectorDotProduct=new Guid("43b9ea8f-f772-40f2-9880-011a9c3cbbb0");
            var installed=Installed;
            foreach(var e in catalog)installed[e.Id]=e;
            void Add(Guid owner,int port,string key,params Guid[] targets){
                if(!installed.ContainsKey(owner))return;
                var tips=targets.Where(installed.ContainsKey).Select(id=>installed[id]).ToArray();
                if(tips.Length>0)rules.Add(Tuple.Create(owner,port,key),tips);
            }
            // Zero-based sockets. A leading minus means a drag from an input.
            Add(Circle,0,"cr",BoundarySurfaces,Extrude,DivideCurve,OffsetCurve);
            Add(CircleCNR,0,"cr",BoundarySurfaces,Extrude,DivideCurve);
            Add(Circle3Pt,0,"cr",BoundarySurfaces,Area,DivideCurve);
            Add(JoinCurves,0,"cr",BoundarySurfaces,OffsetCurve,Length,EndPoints);
            Add(OffsetCurve,0,"cr",Loft,BoundarySurfaces,JoinCurves,Length);
            Add(Interpolate,0,"cr",DivideCurve,PerpFrames,Length,OffsetCurve);
            Add(PolyLine,0,"cr",Length,JoinCurves,OffsetCurve,DivideCurve);
            Add(Line,0,"cr",DivideCurve,EndPoints,Length,Pipe);
            Add(Shatter,0,"cr",Length,ListItem,JoinCurves);
            Add(DivideCurve,0,"pt",PolyLine,Interpolate,PointList,ListItem);
            Add(DivideCurve,1,"vc",Amplitude,LineSDL,PlaneNormal,VectorLength);
            Add(DivideCurve,2,"nu",Shatter,EvaluateCurve,PerpFrame,Bounds);
            Add(EvaluateCurve,0,"pt",Deconstruct,PlaneNormal,LineSDL,Distance);
            Add(EvaluateCurve,1,"vc",LineSDL,Amplitude,PlaneNormal);
            Add(CurveClosestPoint,0,"pt",Distance,Line,Deconstruct);
            Add(CurveClosestPoint,1,"nu",EvaluateCurve,PerpFrame,Shatter);
            Add(CurveClosestPoint,2,"nu",Bounds,RemapNumbers);
            Add(EndPoints,0,"pt",LineSDL,PlaneNormal,Deconstruct);
            Add(EndPoints,1,"pt",Deconstruct,Distance,Line);
            Add(PerpFrames,1,"nu",Shatter,EvaluateCurve);
            Add(Length,0,"nu",RemapNumbers,Bounds,ConstructDomain);
            Add(Bounds,0,"dm",RemapNumbers,DeconstructDomain,Range);
            Add(Area,1,"pt",Deconstruct,PlaneNormal,PointList);
            Add(BBConstruct,0,"da",BBClosest,BBDeconstruct,BBExtrude);
            Add(BBDeconstruct,1,"cr",DivideCurve,Length,EvaluateCurve);
            Add(BBClosest,0,"pt",Distance,Deconstruct);
            Add(BBClosest,2,"nu",Bounds,RemapNumbers);
            Add(DivideCurve,0,"-cr",Interpolate,PolyLine,JoinCurves,Circle);
            Add(DivideCurve,1,"-nu",ListLength);
            Add(Interpolate,0,"-pt",DivideCurve,EndPoints,EvaluateCurve);
            Add(PolyLine,0,"-pt",DivideCurve,EndPoints,EvaluateCurve);
            Add(Shatter,0,"-cr",JoinCurves,Interpolate,PolyLine);
            Add(Shatter,1,"-nu",DivideCurve,CurveClosestPoint,Range);
            Add(EvaluateCurve,0,"-cr",Interpolate,Circle,JoinCurves);
            Add(EvaluateCurve,1,"-nu",CurveClosestPoint,DivideCurve,Range);
            Add(Loft,0,"-cr",OffsetCurve,Interpolate,JoinCurves);
            Add(BoundarySurfaces,0,"-cr",JoinCurves,Circle,OffsetCurve);
            Add(Extrude,1,"-vc",UnitZ,Amplitude,Vector2Pt,UnitX,UnitY);
            Add(Move,1,"-vc",Amplitude,UnitZ,Vector2Pt,UnitX,UnitY);
            Add(BBClosest,1,"-da",BBConstruct);
            Add(BBExtrude,0,"-da",BBConstruct);
            Add(BBDeconstruct,0,"-da",BBConstruct);
            Add(BBConstruct,1,"-cr",Interpolate,JoinCurves,PolyLine);
            Add(ConstructPoint,0,"pt",Move,Deconstruct,PolyLine,PointList);
            Add(Deconstruct,0,"nu",Bounds,RemapNumbers,SortList);
            Add(Deconstruct,1,"nu",Bounds,RemapNumbers,SortList);
            Add(Deconstruct,2,"nu",Bounds,RemapNumbers,UnitZ,SortList);
            Add(ConstructPoint,0,"-nu",Series,Range,RemapNumbers);
            Add(ConstructPoint,1,"-nu",Series,Range,RemapNumbers);
            Add(ConstructPoint,2,"-nu",RemapNumbers,Range,Series);
            Add(Deconstruct,0,"-pt",ConstructPoint,DivideCurve,DivideSurface);
            Add(Vector2Pt,0,"vc",Amplitude,UnitVector,Move,VectorLength);
            Add(Vector2Pt,1,"nu",Bounds,RemapNumbers);
            Add(ConstructVector,0,"vc",Move,Amplitude,UnitVector,LineSDL);
            Add(ConstructVector,1,"nu",Bounds,RemapNumbers);
            Add(Amplitude,0,"vc",Move,LineSDL,Extrude);
            Add(Amplitude,0,"-vc",Vector2Pt,UnitZ,UnitX,UnitY);
            Add(Amplitude,1,"-nu",RemapNumbers,Range,Series);
            Add(UnitVector,0,"vc",Amplitude,Move,LineSDL);
            Add(UnitVector,0,"-vc",Vector2Pt,ConstructVector);
            Add(VectorLength,0,"nu",Bounds,RemapNumbers);
            Add(VectorLength,0,"-vc",Vector2Pt,ConstructVector);
            Add(VectorCrossProduct,0,"vc",UnitVector,Amplitude,PlaneNormal);
            Add(VectorDotProduct,0,"nu",Bounds,RemapNumbers);
            Add(UnitZ,0,"vc",Amplitude,Move,Extrude);
            Add(UnitX,0,"vc",Move,Amplitude,LineSDL);
            Add(UnitY,0,"vc",Move,Amplitude,LineSDL);
            Add(ConstructDomain,0,"dm",Range,RemapNumbers,DivideInterval);
            Add(Range,0,"nu",RemapNumbers,Bounds,ConstructPoint);
            Add(Range,0,"-dm",ConstructDomain,Bounds);
            Add(Range,1,"-nu",ListLength);
            Add(Series,0,"nu",ConstructPoint,Bounds,RemapNumbers);
            Add(Series,2,"-nu",ListLength);
            Add(DivideInterval,0,"dm",DeconstructDomain,Range);
            Add(DivideInterval,0,"-dm",ConstructDomain,Bounds);
            Add(RemapNumbers,0,"nu",Amplitude,ConstructPoint,Bounds);
            Add(RemapNumbers,0,"-nu",Range,Series,Distance);
            Add(RemapNumbers,1,"-dm",Bounds,ConstructDomain);
            Add(RemapNumbers,2,"-dm",ConstructDomain,Bounds);
            Add(Bounds,0,"-nu",Range,Series,Distance);
            Add(Distance,0,"nu",Bounds,RemapNumbers,SortList);
            Add(Area,0,"nu",Bounds,SortList,RemapNumbers);
            Add(BoundarySurfaces,0,"sf",DivideSurface,EvaluateSurface,MeshSurfaceUV,Area);
            Add(IsoTrim,0,"sf",EvaluateSurface,DivideSurface,MeshSurfaceUV);
            Add(IsoTrim,0,"-sf",BoundarySurfaces,DeconstructBrep);
            Add(DivideSurface,0,"pt",PointList,Deconstruct,PolyLine,Interpolate);
            Add(DivideSurface,1,"vc",Amplitude,LineSDL,UnitVector);
            Add(DivideSurface,2,"pt",EvaluateSurface,Deconstruct);
            Add(DivideSurface,0,"-sf",BoundarySurfaces,IsoTrim,DeconstructBrep);
            Add(EvaluateSurface,0,"pt",Deconstruct,LineSDL,PlaneNormal);
            Add(EvaluateSurface,1,"vc",Amplitude,LineSDL,PlaneNormal);
            Add(EvaluateSurface,0,"-sf",BoundarySurfaces,IsoTrim,DeconstructBrep);
            Add(EvaluateSurface,1,"-pt",SurfaceClosestPoint,DivideSurface,ConstructPoint);
            Add(SurfaceClosestPoint,0,"pt",Distance,Deconstruct);
            Add(SurfaceClosestPoint,1,"pt",EvaluateSurface,Deconstruct);
            Add(SurfaceClosestPoint,2,"nu",Bounds,RemapNumbers);
            Add(Loft,0,"br",DeconstructBrep,BRepEdges,MeshBRep,Area);
            Add(DeconstructBrep,0,"sf",Area,EvaluateSurface,DivideSurface,MeshSurfaceUV);
            Add(DeconstructBrep,1,"cr",JoinCurves,Length,Pipe,DivideCurve);
            Add(DeconstructBrep,2,"pt",PointList,Deconstruct,Distance);
            Add(DeconstructBrep,0,"-br",Loft,Pipe);
            Add(BRepEdges,0,"cr",JoinCurves,Length,Pipe);
            Add(BRepEdges,1,"cr",Length,Pipe,JoinCurves);
            Add(BRepEdges,2,"cr",Length,JoinCurves);
            Add(BoundingBox,0,"br",BoxCorners,DeconstructBox,MeshBox);
            Add(BoundingBox,1,"br",DeconstructBox,BoxCorners,MeshBox);
            Add(CenterBox,0,"br",BoxCorners,MeshBox,DeconstructBox);
            Add(IntervalBox,0,"br",BoxCorners,DeconstructBox,MeshBox);
            Add(BoxCorners,0,"-br",BoundingBox,CenterBox,IntervalBox);
            Add(MeshBRep,0,"me",MeshWeld,DeconstructMesh,MeshEdges,MeshJoin);
            Add(MeshBRep,0,"-br",Loft,Pipe);
            Add(MeshSurfaceUV,0,"me",DeconstructMesh,MeshEdges,MeshJoin);
            Add(MeshSurfaceUV,0,"-sf",BoundarySurfaces,IsoTrim,DeconstructBrep);
            Add(MeshBox,0,"me",MeshEdges,DeconstructMesh,MeshWeld);
            Add(Mesh,0,"me",MeshWeld,MeshEdges,DeconstructMesh);
            Add(MeshJoin,0,"me",MeshWeld,MeshEdges,DeconstructMesh);
            Add(MeshWeld,0,"me",MeshEdges,DeconstructMesh);
            Add(MeshWeld,0,"-me",MeshJoin,MeshBRep,MeshSurfaceUV);
            Add(DeconstructMesh,0,"pt",PointList,Deconstruct,Mesh);
            Add(DeconstructMesh,0,"-me",MeshBRep,MeshSurfaceUV,MeshJoin);
            Add(MeshEdges,0,"cr",JoinCurves,Length,Pipe);
            Add(MeshEdges,1,"cr",Length,Pipe,JoinCurves);
            Add(MeshEdges,2,"cr",Length,JoinCurves);
            Add(TextSplit,0,"tx",TextJoin,ReplaceText,TextLength);
            Add(TextJoin,0,"tx",TextLength,ReplaceText,TextSplit);
            Add(ReplaceText,0,"tx",TextSplit,TextLength,TextJoin);
            Add(Concatenate,0,"tx",TextSplit,ReplaceText,TextLength);
            Add(TextLength,0,"-tx",TextSplit,TextJoin,Concatenate);
            Add(TextJoin,0,"-tx",TextSplit,ReplaceText);
            Add(ListLength,0,"nu",Series,Range,DivideCurve);
            Add(ReverseList,0,"li",ListItem,ShiftList,CullIndex);
            Add(SortList,0,"nu",Bounds,RemapNumbers);
            Add(SortList,1,"li",ListItem,ReverseList,CullIndex);
            Add(TreeStatistics,0,"dt",TreeBranch);
            Add(TreeStatistics,1,"nu",ListItem,Bounds);
            Add(Entwine,0,"dt",TreeStatistics,TreeBranch);
            Add(TreeBranch,0,"li",ListItem,ListLength,ReverseList);
            Add(TreeBranch,0,"-dt",Entwine);
            Add(TreeBranch,1,"-dt",TreeStatistics);
            Add(ColourRGB,0,"dp",InterpolateColours,CreateOGLMaterial);
            Add(ColourHSV,0,"dp",InterpolateColours,CreateOGLMaterial);
            Add(InterpolateColours,0,"dp",CreateOGLMaterial);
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
