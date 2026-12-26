using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Sector17
{
    internal sealed class FenceMovementBarrier : MonoBehaviour {}
    internal sealed partial class ZoneWorld
    {
        Material sketchWaterMaterial;
        bool ExcludeSketch(float x,float z,float margin)
        {
            var p=new Vector2(x,z); Sketch.Sample(p,out float w,out float r,out float t);
            return RailRoadsideReserved(p,margin) || ReclamationReserved(p,margin) || FreightReserved(p,margin) || StorageDepotReserved(p,margin) || RadtownReserved(p,margin) || FactionGroundReserved(x,z,margin) || LoadedWildernessReserved(p,margin) || FieldReserved(p,margin) || w > -margin || r > -margin || t > -(margin+1.4f) || SketchOccupied(p) || (TerrainVersion>=3 && SketchUrbanObstacle(p,margin)) || RoadWreckReserved(p,margin) || (MetroAvailable && MetroEntranceReserved(p,margin));
        }
        Color SketchTint(Vector2 p,Color soil)=>SketchTint(p,soil,out _);
        Color SketchTint(Vector2 p,Color soil,out float bare)
        {
            Sketch.Sample(p,out float w,out float r,out float t);
            bare=Mathf.InverseLerp(-2.2f,0,Mathf.Max(w,Mathf.Max(r,t+1)));
            float mountain=TerrainVersion<2?Sketch.Mountain(p):0;
            if(TerrainVersion<2)soil=Color.Lerp(soil,new Color(.42f,.42f,.39f),Mathf.Clamp01((mountain-.42f)*2));
            if(w> -2.5f) soil=Color.Lerp(soil,new Color(.36f,.34f,.23f),Mathf.Clamp01((w+2.5f)*.7f));
            if(r> -1f) soil=Color.Lerp(soil,new Color(.49f,.411f,.302f),Mathf.Clamp01(r+1));
            if(t> -1f) soil=Color.Lerp(soil,new Color(.31f,.29f,.275f),Mathf.Clamp01(t+1));
            return UrbanStyleVersion>=1?SketchUrbanTint(p,soil):soil;
        }
        internal float RailHead(Vector2 p)
        {
            if(railGrade!=null&&railGrade.TryAt(p,out _,out float installed,out _))return installed;
            return LegacyRailHead(p);
        }
        internal float RailHeadAtChainage(float arc,Vector2 p)=>railGrade!=null?railGrade.Head(arc):LegacyRailHead(p);
        float LegacyRailHead(Vector2 p)
        {
            float natural=Ground(p.x,p.y)+.24f;
            if(TerrainVersion>=3)return MaybeWideRail(p,natural);
            foreach(var c in Sketch.Crossings)
            {
                if(!c.rail)continue;
                var d=p-c.p;float along=Mathf.Abs(Vector2.Dot(d,c.dir)); float side=Mathf.Abs(d.x*c.dir.y-d.y*c.dir.x);
                if(side>7 || along>c.length*.5f+22)continue;
                float mix=Mathf.SmoothStep(0,1,(along-c.length*.5f)/22);
                return Mathf.Lerp(SketchRegion.WaterLevel+1.55f+.18f,natural,mix);
            }
            return natural;
        }
        void BuildSketchTerrain(Vector2Int cell,Vector3 origin,Transform holder,Mesh terrain,Chunk chunk)
        {
            chunk.Water=BuildWater(holder,terrain);
            chunk.Track=DrawRails(cell,origin,holder);
            if(TerrainVersion>=3){BuildWideBridges(cell,origin,holder);BuildRailViaductV11(cell,origin,holder);return;}
            foreach(var c in Sketch.Crossings){
                if(Coordinate(new Vector3(c.p.x,0,c.p.y))!=cell)continue;
                var deck=IndustrialArt.Group(holder,c.broken?"Разрушенный мост":c.rail?"Железнодорожный мост":"Мост",new Vector3(c.p.x-origin.x,SketchRegion.WaterLevel+1.55f,c.p.y-origin.z));
                deck.rotation=Quaternion.LookRotation(new Vector3(c.dir.x,0,c.dir.y),Vector3.up);
                float l=c.length,w=c.width;
                void Span(float min,float max)
                {
                    float mid=(min+max)/2;
                    art.Box(deck,"Настил моста",new Vector3(0,-.18f,mid),new Vector3(w,.36f,max-min),c.rail?art.Timber:art.Concrete,true);
                    for(int side=-1;side<=1;side+=2)
                    {
                        art.Box(deck,"Стальная балка",new Vector3(side*w*.39f,-.5f,mid),new Vector3(.20f,.52f,max-min),art.Beam);
                        float x=side*(w*.5f-.05f);
                        art.Box(deck,"Поручень",new Vector3(x,.88f,mid),new Vector3(.11f,.12f,max-min),art.Metal,true);
                        int n=Mathf.Max(1,Mathf.CeilToInt((max-min)/4));
                        for(int i=0;i<=n;i++)
                            art.Box(deck,"Стойка ограждения",new Vector3(x,.41f,Mathf.Lerp(min,max,(float)i/n)),new Vector3(.09f,.91f,.09f),art.Metal,true);
                        FenceBlocker(deck,new Vector3(x,.47f,mid),new Vector3(.09f,.94f,max-min));
                    }
                    if(!c.rail)for(float z=min+2.8f;z<max-1;z+=6)art.Box(deck,"Старая разметка",new Vector3(0,.012f,z),new Vector3(.10f,.018f,1.30f),art.Paint("#ADAA83"));
                }
                if(c.broken){Span(-l*.5f,-2.35f);Span(2.35f,l*.5f);
                    for(int i=0;i<5;i++){var rod=art.Box(deck,"Арматура обрыва",new Vector3((i-2)*.65f,-.21f,-1.85f),new Vector3(.13f,.15f,1.6f),art.Beam);rod.transform.localRotation=Quaternion.Euler(13+i*3,0,0);}
                }else Span(-l*.5f,l*.5f);
                for(int s=-1;s<=1;s+=2)art.Box(deck,"Опора",new Vector3(0,-2.4f,s*l*.31f),new Vector3(w*.82f,4.35f,1),art.Concrete);
                // Smooth sloping approaches connect deck edges to the real triangle surface in either direction.
                if(!c.rail)for(int side=-1;side<=1;side+=2)
                {
                    float edge=side*l*.5f,beyond=edge+side*16f;
                    Vector2 end=c.p+c.dir*beyond;
                    float endY=Ground(end.x,end.y)-.06f;
                    Vector3 a=new Vector3(0,0,edge),b=new Vector3(0,endY-(SketchRegion.WaterLevel+1.55f),beyond);
                    var ramp=art.Box(deck,"Съезд",.5f*(a+b)-Vector3.up*.12f,new Vector3(w,.26f,(b-a).magnitude+.12f),art.Concrete,true);
                    ramp.transform.localRotation=Quaternion.LookRotation((b-a)*side,Vector3.up);
                }
            }
        }

        internal static void FenceBlocker(Transform holder,Vector3 position,Vector3 size)
        {
            var barrier=IndustrialArt.Group(holder,"Ограждение · проход",position).gameObject;
            barrier.layer=8;
            barrier.AddComponent<BoxCollider>().size=size;
            barrier.AddComponent<FenceMovementBarrier>();
        }
        Mesh BuildWater(Transform parent,Mesh terrain)
        {
            if(terrain.bounds.min.y>=SketchRegion.WaterLevel)return null;
            var terra=terrain.vertices;var poly=new Vector3[5];var verts=new List<Vector3>();var inds=new List<int>();var colors=new List<Color>();
            // Clip each actual terrain triangle to a horizontal plane; avoids chunk seams, water on hills, and rectangular lakes.
            for(int i=0;i<terra.Length;i+=3){
                int n=0;for(int k=0;k<3;k++){
                    var a=terra[i+k];var b=terra[i+(k+1)%3];float da=SketchRegion.WaterLevel-a.y,db=SketchRegion.WaterLevel-b.y;
                    if(da>0)poly[n++]=a;
                    if((da>0)!=(db>0)){var q=Vector3.Lerp(a,b,da/(da-db));q.y=SketchRegion.WaterLevel;poly[n++]=q;}
                }
                if(n<3)continue;
                int start=verts.Count;
                for(int q=0;q<n;q++){
                    float depth=SketchRegion.WaterLevel-poly[q].y;
                    colors.Add(new Color(Mathf.Clamp01(depth/.9f),0,0,1));
                    verts.Add(new Vector3(poly[q].x,SketchRegion.WaterLevel+.008f,poly[q].z));
                }
                for(int q=1;q<n-1;q++){inds.Add(start);inds.Add(start+q);inds.Add(start+q+1);}
            }
            if(verts.Count==0)return null;
            var mesh=new Mesh{name="Речная поверхность"};mesh.SetVertices(verts);mesh.SetTriangles(inds,0);mesh.SetColors(colors);mesh.RecalculateNormals();
            var go=IndustrialArt.Group(parent,"Вода Зоны",Vector3.zero).gameObject;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var rend=go.AddComponent<MeshRenderer>();
            if(sketchWaterMaterial==null)
            {
                var sh=Resources.Load<Shader>("Sector17/SketchWater");
                sketchWaterMaterial=sh!=null?new Material(sh):new Material(art.Paint("#35777C",.12f,.1f));
                if(sh && sketchWaterMaterial.shader==sh)
                    sketchWaterMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            // The depth prepass supplies the ray origin and normal. Do not let the water sheet
            // occlude the scene or hit itself in the acceleration structure.
            rend.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            rend.sharedMaterial=sketchWaterMaterial;rend.shadowCastingMode=ShadowCastingMode.Off;return mesh;
        }
        Mesh DrawRails(Vector2Int cell,Vector3 origin,Transform parent)
        {
            var verts=new List<Vector3>();var colors=new List<Color>();var inds=new List<int>();
            Color iron=new Color(.58f,.55f,.49f),wood=new Color(.25f,.18f,.13f),ballast=new Color(.32f,.31f,.29f);
            void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color){
                int k=verts.Count;verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
                for(int j=0;j<4;j++)colors.Add(color);inds.Add(k);inds.Add(k+1);inds.Add(k+2);inds.Add(k);inds.Add(k+2);inds.Add(k+3);
            }
            Vector3 P(Vector2 at,float y)=>new Vector3(at.x-origin.x,y,at.y-origin.z);
            float reach=Sketch.TrackScale, gauge=TerrainVersion>=3?.73f*reach:.72f, rim=.068f*reach, woodLength=1.16f*reach, bed=1.65f*reach;
            void DrawLine(Vector2[] line,System.Func<Vector2,float> head,bool loop){
            float running=0;
            for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];var v=b-a; float len=v.magnitude;
                if(len<.001f)continue;
                if(Mathf.Max(a.x,b.x)<origin.x-3*reach||Mathf.Min(a.x,b.x)>origin.x+Size+3*reach||Mathf.Max(a.y,b.y)<origin.z-3*reach||Mathf.Min(a.y,b.y)>origin.z+Size+3*reach){running+=len;continue;}
                var prev=loop?(a-line[(i-2+line.Length-1)%(line.Length-1)]).normalized:
                    (i>1?(a-line[i-2]).normalized:v.normalized);
                var next=loop?(line[(i+1)%(line.Length-1)]-b).normalized:
                    (i+1<line.Length?(line[i+1]-b).normalized:v.normalized);
                var A=(prev+v.normalized).normalized;var B=(v.normalized+next).normalized;var sideStart=new Vector2(A.y,-A.x);var sideEnd=new Vector2(B.y,-B.x);
                int n=Mathf.Max(1,Mathf.CeilToInt(len/2.5f));float lasty=head(a);
                for(int j=0;j<n;j++){
                    float t=(float)j/n,u=(float)(j+1)/n;var p=Vector2.Lerp(a,b,t);var q=Vector2.Lerp(a,b,u);
                    var midpoint=.5f*(p+q);float y=head(q);
                    if(Coordinate(new Vector3(midpoint.x,0,midpoint.y))!=cell){lasty=y;continue;}
                    var s=Vector2.Lerp(sideStart,sideEnd,t).normalized;var e=Vector2.Lerp(sideStart,sideEnd,u).normalized;
                    Strip(P(p-s*bed,lasty-.19f),P(q-e*bed,y-.19f),P(q+e*bed,y-.19f),P(p+s*bed,lasty-.19f),ballast);
                    for(int d=-1;d<=1;d+=2){
                        float offset=d*gauge;
                        Strip(P(p+s*(offset-rim),lasty),P(q+e*(offset-rim),y),P(q+e*(offset+rim),y),P(p+s*(offset+rim),lasty),iron);
                        Strip(P(p+s*(offset-rim),lasty-.12f),P(q+e*(offset-rim),y-.12f),P(q+e*(offset-rim),y),P(p+s*(offset-rim),lasty),iron*.76f);
                        Strip(P(p+s*(offset+rim),lasty),P(q+e*(offset+rim),y),P(q+e*(offset+rim),y-.12f),P(p+s*(offset+rim),lasty-.12f),iron*.76f);
                    }
                    float begin=running+len*t,finish=running+len*u;
                    for(float at=Mathf.Ceil(begin/.90f)*.90f;at<finish-.001f;at+=.90f){
                        float f=(at-begin)/(finish-begin);var m=Vector2.Lerp(p,q,f);var cross=Vector2.Lerp(s,e,f).normalized;var tangent=v.normalized*.14f;
                        float level=Mathf.Lerp(lasty,y,f)-.115f;
                        Strip(P(m-cross*woodLength-tangent,level),P(m-cross*woodLength+tangent,level),P(m+cross*woodLength+tangent,level),P(m+cross*woodLength-tangent,level),wood);
                    }
                    lasty=y;
                }
                running+=len;
            }
            }
            DrawLine(Sketch.Boundary[0],RailHead,true);
            foreach(var route in RoadsideRailPaths)DrawLine(route.Line,route.Head,false);
            if(verts.Count==0)return null;
            var mesh=new Mesh{name="Рельсы и шпалы"};mesh.SetVertices(verts);mesh.SetTriangles(inds,0);mesh.SetColors(colors);mesh.RecalculateNormals();
            var go=IndustrialArt.Group(parent,"Железнодорожное полотно",Vector3.zero).gameObject;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=art.Soil;return mesh;
        }
    }
}
