using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal bool MetroWalkable=>MetroAvailable;
        // Layout11 only: deeper civil works provide genuine terrain cover
        // while keeping the legacy street entrance plot, XZ and station axis.
        // All rail, shaft/hall, platform, bore and receiver optics consumers use
        // this same datum. Existing V0-V10 saves retain exactly 31.5m.
        internal float MetroDrop=>WorldLayoutVersion>=RailConsistGeometry.Layout?55.5f:31.5f;
        const float MetroEnd=18.75f,MetroSide=17.0f;
        internal Vector3 MetroRailCentre(int id){
            PlanMetroSurface();var s=metroSurface[id];
            return s.Center+s.Axis*MetroEnd+new Vector3(s.Right.x,0,s.Right.y)*MetroSide-Vector3.up*MetroDrop;
        }
        internal Vector3 MetroPlatformSpawn(int id){
            var s=metroSurface[id];return MetroRailCentre(id)-new Vector3(s.Right.x,0,s.Right.y)*3.35f+s.Axis*3.4f+Vector3.up*.29f;
        }
        // Receiver-only adaptation inside an actual deep platform slab/roof. Iterate already
        // planned stations; never build a rail graph, sample terrain or allocate in the frame path.
        internal float PlatformRailOptics(Vector3 eye)
        {
            if(!metroSurfaceReady)return 0f;
            foreach(var pair in metroSurface)
            {
                if(!activeMetroHalls.TryGetValue(pair.Key,out var hall)||!hall||!hall.gameObject.activeInHierarchy)continue;
                var s=pair.Value;float y=eye.y-s.Landing-DeepFloor;
                if(y<=.05f||y>=5.50f)continue;
                var q=new Vector2(eye.x-s.GroundPoint.x,eye.z-s.GroundPoint.y);
                if(q.sqrMagnitude>1720f)continue;
                float x=Vector2.Dot(q,s.Right),z=Vector2.Dot(q,s.Forward);
                float edge=Mathf.Min(Mathf.Min(x-5.67f,21.22f-x),Mathf.Min(z-4.63f,32.88f-z));
                if(edge<=0f)continue;
                return Mathf.SmoothStep(0f,1f,Mathf.Min(edge,Mathf.Min(y-.05f,5.50f-y))/.75f);
            }
            return 0f;
        }
        /// <summary>Receiver inside a real loaded deep platform or the V11 tube's physical cross section.</summary>
        internal float CoveredMetroRailOptics(Vector3 eye)
        {
            float weight=PlatformRailOptics(eye);
            if(weight>=1f||metro==null||!metro.V11GeometryValid||tunnelIndex==null)return weight;
            // Each V11 rail datum has surveyed terrain cover. Only loaded spans in
            // this camera's local cells qualify, not the overground XZ projection
            // or an unbuilt route. No route building, terrain sampling or allocation.
            var cell=TubeCell(eye);var nodes=metro.Nodes;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
            {
                var k=cell+new Vector2Int(i,j);
                if(!tunnelBlocks.TryGetValue(k,out var tube)||!tube||!tube.gameObject.activeInHierarchy||
                    !tunnelIndex.TryGetValue(k,out var spans))continue;
                foreach(int n in spans)
                {
                    Vector3 a=nodes[n-1],d=nodes[n]-a,q=eye-a;
                    float flat=d.x*d.x+d.z*d.z;if(flat<.001f)continue;
                    float t=(q.x*d.x+q.z*d.z)/flat;
                    if(t<0f||t>1f)continue;
                    float y=q.y-t*d.y;
                    if(y<=.05f||y>=4.40f)continue;
                    float halfWidth=y<=2.10f?3.40f:y<=3.48f?
                        Mathf.Lerp(3.40f,2.85f,(y-2.10f)/1.38f):y<=4.27f?
                        Mathf.Lerp(2.85f,1.52f,(y-3.48f)/.79f):Mathf.Lerp(1.52f,0f,(y-4.27f)/.19f);
                    float across=Mathf.Abs(q.x*d.z-q.z*d.x)/Mathf.Sqrt(flat);
                    float edge=Mathf.Min(halfWidth-across,Mathf.Min(y-.05f,4.40f-y));
                    if(edge<=0f)continue;
                    weight=Mathf.Max(weight,Mathf.SmoothStep(0f,1f,edge/.45f));
                    if(weight>=1f)return 1f;
                }
            }
            return weight;
        }
        // Every entrance opens through the very same mesh that the character walks on.
        // Clip the two ground triangles precisely, rather than disabling the ground collider or cutting whole cells.
        struct MetroCorner{
            internal Vector3 P; internal Color C; internal Vector2 Habitat;
            internal MetroCorner(Vector3 p,Color c,Vector2 habitat){P=p;C=c;Habitat=habitat;}
            internal static MetroCorner Blend(MetroCorner a,MetroCorner b,float f)=>new MetroCorner(Vector3.Lerp(a.P,b.P,f),Color.Lerp(a.C,b.C,f),Vector2.Lerp(a.Habitat,b.Habitat,f));
        }
        void CutMetroMouths(Mesh mesh,Vector3 origin){
            if(!MetroWalkable)return;
            PlanMetroSurface();
            foreach(var s in metroSurface.Values){
                Vector2 c=s.GroundPoint+s.Forward*4.4f,chunk=new Vector2(origin.x+Size*.5f,origin.z+Size*.5f);
                if(Mathf.Abs(c.x-chunk.x)>Size*.5f+16||Mathf.Abs(c.y-chunk.y)>Size*.5f+16)continue;
                var source=mesh.vertices;var tint=mesh.colors;int[] ix=mesh.triangles;
                var habitat=new List<Vector2>();mesh.GetUVs(1,habitat);
                bool hasHabitat=habitat.Count==source.Length;
                var clippedHabitat=hasHabitat?new List<Vector2>(source.Length+128):null;
                var v=new List<Vector3>(source.Length+128);var colors=new List<Color>(source.Length+128);var indices=new List<int>(ix.Length+128);
                var remain=new List<MetroCorner>(9);var inside=new List<MetroCorner>(9);var outside=new List<MetroCorner>(9);
                bool hit=false;
                float D(MetroCorner k,int plane){Vector2 q=new Vector2(k.P.x+origin.x,k.P.z+origin.z)-s.GroundPoint;
                    float x=Vector2.Dot(q,s.Right),z=Vector2.Dot(q,s.Forward);
                    return plane==0?x+5.25f:plane==1?5.25f-x:plane==2?z+4.4f:11.44f-z;}
                void Emit(List<MetroCorner> p){for(int j=1;j+1<p.Count;j++){
                    int k=v.Count;v.Add(p[0].P);v.Add(p[j].P);v.Add(p[j+1].P);colors.Add(p[0].C);colors.Add(p[j].C);colors.Add(p[j+1].C);
                    if(hasHabitat){clippedHabitat.Add(p[0].Habitat);clippedHabitat.Add(p[j].Habitat);clippedHabitat.Add(p[j+1].Habitat);}
                    indices.Add(k);indices.Add(k+1);indices.Add(k+2);}}
                for(int i=0;i<ix.Length;i+=3){
                    remain.Clear();for(int j=0;j<3;j++){int k=ix[i+j];remain.Add(new MetroCorner(source[k],tint[k],hasHabitat?habitat[k]:Vector2.zero));}
                    bool untouched=false;
                    for(int e=0;e<4;e++)if(D(remain[0],e)<0&&D(remain[1],e)<0&&D(remain[2],e)<0){untouched=true;break;}
                    if(untouched){Emit(remain);continue;}hit=true;
                    for(int e=0;e<4 && remain.Count>=3;e++){
                        inside.Clear();outside.Clear();var a=remain[remain.Count-1];float da=D(a,e);
                        foreach(var b in remain){float db=D(b,e);
                            if((da<0)!=(db<0)){var cut=MetroCorner.Blend(a,b,da/(da-db));inside.Add(cut);outside.Add(cut);}
                            if(db>=0)inside.Add(b);else outside.Add(b);a=b;da=db;}
                        Emit(outside);var swap=remain;remain=inside;inside=swap;
                    }
                }
                if(hit){mesh.Clear();mesh.SetVertices(v);mesh.SetColors(colors);if(hasHabitat)mesh.SetUVs(1,clippedHabitat);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();}
            }
        }

    }
}
