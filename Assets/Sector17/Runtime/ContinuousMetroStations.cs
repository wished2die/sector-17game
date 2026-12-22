using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal bool MetroWalkable=>MetroAvailable;
        const float MetroDrop=31.5f,MetroEnd=18.75f,MetroSide=17.0f;
        internal Vector3 MetroRailCentre(int id){
            PlanMetroSurface();var s=metroSurface[id];
            return s.Center+s.Axis*MetroEnd+new Vector3(s.Right.x,0,s.Right.y)*MetroSide-Vector3.up*MetroDrop;
        }
        internal Vector3 MetroPlatformSpawn(int id){
            var s=metroSurface[id];return MetroRailCentre(id)-new Vector3(s.Right.x,0,s.Right.y)*3.35f+s.Axis*3.4f+Vector3.up*.29f;
        }
        // Every entrance opens through the very same mesh that the character walks on.
        // Clip the two ground triangles precisely, rather than disabling the ground collider or cutting whole cells.
        struct MetroCorner{
            internal Vector3 P; internal Color C;
            internal MetroCorner(Vector3 p,Color c){P=p;C=c;}
            internal static MetroCorner Blend(MetroCorner a,MetroCorner b,float f)=>new MetroCorner(Vector3.Lerp(a.P,b.P,f),Color.Lerp(a.C,b.C,f));
        }
        void CutMetroMouths(Mesh mesh,Vector3 origin){
            if(!MetroWalkable)return;
            PlanMetroSurface();
            foreach(var s in metroSurface.Values){
                Vector2 c=s.GroundPoint+s.Forward*4.4f,chunk=new Vector2(origin.x+Size*.5f,origin.z+Size*.5f);
                if(Mathf.Abs(c.x-chunk.x)>Size*.5f+16||Mathf.Abs(c.y-chunk.y)>Size*.5f+16)continue;
                var source=mesh.vertices;var tint=mesh.colors;int[] ix=mesh.triangles;
                var v=new List<Vector3>(source.Length+128);var colors=new List<Color>(source.Length+128);var indices=new List<int>(ix.Length+128);
                var remain=new List<MetroCorner>(9);var inside=new List<MetroCorner>(9);var outside=new List<MetroCorner>(9);
                bool hit=false;
                float D(MetroCorner k,int plane){Vector2 q=new Vector2(k.P.x+origin.x,k.P.z+origin.z)-s.GroundPoint;
                    float x=Vector2.Dot(q,s.Right),z=Vector2.Dot(q,s.Forward);
                    return plane==0?x+5.25f:plane==1?5.25f-x:plane==2?z+4.4f:11.44f-z;}
                void Emit(List<MetroCorner> p){for(int j=1;j+1<p.Count;j++){
                    int k=v.Count;v.Add(p[0].P);v.Add(p[j].P);v.Add(p[j+1].P);colors.Add(p[0].C);colors.Add(p[j].C);colors.Add(p[j+1].C);
                    indices.Add(k);indices.Add(k+1);indices.Add(k+2);}}
                for(int i=0;i<ix.Length;i+=3){
                    remain.Clear();for(int j=0;j<3;j++){int k=ix[i+j];remain.Add(new MetroCorner(source[k],tint[k]));}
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
                if(hit){mesh.Clear();mesh.SetVertices(v);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();}
            }
        }

    }
}
