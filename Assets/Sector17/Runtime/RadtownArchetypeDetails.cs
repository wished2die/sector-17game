using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One combined details renderer/collider per streamed building. Everything is expressed in
    // building-local metres. Frame/letter meshes are original geometry, not TextMesh overlays.
    internal static class RadtownArchetypeDetails
    {
        internal static void Append(RadtownBuildingResult result,RadtownBuildingSettings settings,
            Material[] materials,int nx,int nz,float x0,float z0,float cw,float cd,float storey,
            Func<int,int,int> levels, Rect protectedRoof)
        {
            if(result==null||!result.Root||materials==null||materials.Length<4||nx<1||nz<1)return;
            var kind=settings.Kind;
            bool admin=kind==RadtownBuildingKind.Administrative, factory=kind==RadtownBuildingKind.Industrial,
                 depot=kind==RadtownBuildingKind.Depot;
            if(!admin&&!factory&&!depot)return;
            var mesh=new Batch(); float margin=(Mathf.Min(settings.Depth,75f)+2*z0)*.5f;
            if(admin)Portico(mesh,result,nx,x0,z0,cw,storey,margin,levels);
            var roofs=new List<Rect>();var elevations=new List<int>();
            // Rectangles contain only contiguous cells of one actual roof elevation. Subtract
            // the stair headhouse + exit apron on the highest storey before choosing a location.
            for(int j=0;j<nz;j++)for(int i=0;i<nx;){
                int f=levels(i,j);if(f<=0){i++;continue;}int r=i+1;
                while(r<nx&&levels(r,j)==f)r++;
                int end=j+1;
                for(;end<nz;end++){bool match=true;for(int u=i;u<r;u++)if(levels(u,end)!=f){match=false;break;}if(!match)break;}
                Rect region=Rect.MinMaxRect(x0+i*cw,z0+j*cd,x0+r*cw,z0+end*cd);
                void Add(float x1,float z1,float x2,float z2){
                    if(x2-x1>.65f&&z2-z1>.60f){roofs.Add(Rect.MinMaxRect(x1,z1,x2,z2));elevations.Add(f);}}
                if(f==result.FloorCount&&region.Overlaps(protectedRoof)){
                    float a=Mathf.Clamp(protectedRoof.xMin,region.xMin,region.xMax),b=Mathf.Clamp(protectedRoof.xMax,region.xMin,region.xMax);
                    float c=Mathf.Clamp(protectedRoof.yMin,region.yMin,region.yMax),d=Mathf.Clamp(protectedRoof.yMax,region.yMin,region.yMax);
                    // Overlapping candidates are intentional: keep the largest continuous side wing.
                    Add(region.xMin,region.yMin,a,region.yMax);Add(b,region.yMin,region.xMax,region.yMax);
                    Add(region.xMin,region.yMin,region.xMax,c);Add(region.xMin,d,region.xMax,region.yMax);
                }else Add(region.xMin,region.yMin,region.xMax,region.yMax);
                i=r;
            }
            if(roofs.Count==0){mesh.Finish(result.Root,materials);return;}
            Rect canopy=new Rect();float roofY=-1000;
            if(factory||depot){
                int best=-1;float score=-1;
                for(int i=0;i<roofs.Count;i++){
                    var r=roofs[i];float w=r.width-2.65f,l=r.height-2.65f;
                    if(w<1.78f||l<2.10f)continue;
                    float weighted=Mathf.Min(w,11)*Mathf.Min(l,22)+elevations[i]*.05f;
                    if(weighted>score){best=i;score=weighted;}
                }
                if(best>=0){
                    var r=roofs[best];float w=Mathf.Min(11,r.width-2.65f),l=Mathf.Min(22,r.height-2.65f);
                    canopy=Rect.MinMaxRect(r.center.x-w*.5f,r.center.y-l*.5f,r.center.x+w*.5f,r.center.y+l*.5f);
                    roofY=elevations[best]*storey;
                    // Railway halls have a barrel vault; factories alternate steep gables and
                    // curved workshops between lots, while keeping the concrete roof access promenade.
                    HallRoof(mesh,canopy,roofY,depot||((uint)settings.Seed%3u==0));
                }
            }
            string primary=admin?"УПРАВЛЕНИЕ":factory?"ЦЕХ №4":"ДЕПО";
            // Front and back signs face outward: their letter order reads normally from each approach.
            // On tiny roof fragments a single short sign is preferable to crossing the stair route.
            void SignSide(string text,bool back)
            {
                int best=-1;float win=-999999;float zz=0;
                for(int i=0;i<roofs.Count;i++){
                    var r=roofs[i];if(r.width<2.8f||r.height<.68f)continue;
                    float z=back?r.yMax-.40f:r.yMin+.40f;
                    if(Mathf.Abs(elevations[i]*storey-roofY)<.01f&&z>=canopy.yMin-.12f&&z<=canopy.yMax+.12f&&canopy.width>.1f)continue;
                    float span=Mathf.Min(r.width,19.5f),score=span*5+(back?z:-z)*.35f+elevations[i]*.45f;
                    if(score>win){win=score;best=i;zz=z;}
                }
                if(best<0)return;var selected=roofs[best];
                RoofSign(mesh,text,selected.center.x,zz,elevations[best]*storey,
                    Mathf.Min(19.2f,selected.width-.4f),back);
            }
            SignSide(primary,false);if(admin)SignSide("ЛАБОРАТОРИЯ",true);
            mesh.Finish(result.Root,materials);
        }
        static void Portico(Batch b,RadtownBuildingResult result,int nx,float x0,float z0,float cw,
            float h,float setback,Func<int,int,int> levels)
        {
            float reach=Mathf.Clamp(setback-.15f,.23f,1.36f);
            float colZ=z0-reach*.61f,rad=Mathf.Clamp(reach*.17f,.095f,.235f);
            for(int i=0;i<nx;){
                if(levels(i,0)==0){i++;continue;}int end=i+1;while(end<nx&&levels(end,0)>0)end++;
                float left=x0+i*cw+.26f,right=x0+end*cw-.26f,span=right-left;
                if(span<2){i=end;continue;}
                // Original projecting concrete entablature with a separate weathered metal drip edge.
                b.Box(new Vector3((left+right)*.5f,h-.20f,z0-reach*.49f),new Vector3(span+.36f,.25f,reach),0,true);
                b.Box(new Vector3((left+right)*.5f,h-.055f,z0-reach*.49f),new Vector3(span+.38f,.055f,reach+.055f),1,false);
                int n=Mathf.Clamp(Mathf.RoundToInt(span/3.05f),1,12);
                for(int u=0;u<=n;u++){
                    float x=Mathf.Lerp(left,right,u/(float)n);bool clear=true;
                    foreach(var door in result.Entrances)if(door && Mathf.Abs(door.localPosition.z-colZ)<2f&&Mathf.Abs(door.localPosition.x-x)<1.17f+rad)clear=false;
                    if(!clear)continue;
                    float top=h-.34f;
                    var shaft=new Vector3(x,0,colZ);
                    b.Box(shaft+Vector3.up*.12f,new Vector3(rad*2.52f,.24f,rad*2.52f),0,true);
                    b.Column(x,colZ,.24f,top-.12f,rad,10);
                    b.Box(shaft+Vector3.up*(top-.065f),new Vector3(rad*2.58f,.13f,rad*2.58f),0,true);
                }
                i=end;
            }
        }
        static void HallRoof(Batch b,Rect rect,float y,bool arch)
        {
            // Profile is hollow above the existing slab. The collider uses the same long
            // roof planes and knee walls; the 1.325m clearance around the footprint remains free.
            float half=rect.width*.5f,cx=rect.center.x;
            float eave=y+.42f,rise=Mathf.Clamp(rect.width*(arch?.34f:.39f),.68f,3.8f);
            int steps=arch?12:2; var profile=new Vector2[steps+1];
            for(int k=0;k<=steps;k++){
                float u=k/(float)steps;float h=arch?Mathf.Sin(Mathf.PI*u):1-Mathf.Abs(2*u-1);
                profile[k]=new Vector2(cx+Mathf.Lerp(-half,half,u),eave+rise*h);
            }
            float zn=rect.yMin,zf=rect.yMax;float mid=rect.center.y;
            for(int k=0;k<steps;k++){
                var a=profile[k];var c=profile[k+1];
                Vector3 p0=new Vector3(a.x,a.y,zn),p1=new Vector3(a.x,a.y,zf),
                    p2=new Vector3(c.x,c.y,zf),p3=new Vector3(c.x,c.y,zn);
                b.Q(p0,p1,p2,p3,1,true);
                // Closed gables with a visible fine rain lip; no paper-thin open silhouette.
                b.Q(new Vector3(a.x,y,zn),p0,p3,new Vector3(c.x,y,zn),0,true);
                b.Q(new Vector3(c.x,y,zf),p2,p1,new Vector3(a.x,y,zf),0,true);
            }
            foreach(float xx in new[]{rect.xMin,rect.xMax})b.Box(new Vector3(xx,y+.215f,mid),new Vector3(.10f,.43f,rect.height),0,true);
            // Standing seams and raised truss ribs keep the distant profile readable.
            int ribs=Mathf.Clamp(Mathf.RoundToInt(rect.height/3.0f),2,8);
            for(int j=0;j<=ribs;j++){
                float z=Mathf.Lerp(zn,zf,j/(float)ribs);
                for(int k=0;k<steps;k++){
                    var a=profile[k];var c=profile[k+1];
                    b.Beam(new Vector3(a.x,a.y+.025f,z),new Vector3(c.x,c.y+.025f,z),.07f,1);}
            }
            var crest=profile[steps/2];
            b.Box(new Vector3(crest.x,crest.y+.05f,mid),new Vector3(.15f,.095f,rect.height+.08f),1,false);
        }
        // Original single-stroke industrial display alphabet. Coordinate pairs live on an
        // eight-unit cap height. Independent strokes are joined with mitres and extruded
        // 8cm, so the letters have sidewalls, silhouette, highlights and shadows at oblique angles.
        static readonly Dictionary<char,string> Letters=new Dictionary<char,string>{
            {'У',"083368/332100"},{'П',"00086860"},{'Р',"00084867654404"},
            {'А',"003860/1353"},{'В',"00084867664404/044463614000"},
            {'Л',"001025286860"},{'Е',"68080060/0454"},{'Н',"0008/6068/0464"},
            {'И',"08006860"},{'Б',"6808004061634404"},{'О',"100107185867615010"},
            {'Т',"0868/3830"},{'Я',"60682807052464/3400"},{'Ц',"08006068/60707-"},
            {'Х',"0860/0068"},{'№',"00084048/66677887867666/5484"},
            {'4',"482364/5850"},{'Д',"011036386860/0170717-/010-"},
        };
        static float Units(char c)=>c==' '? .43f:c=='№'?1.17f:.88f;
        static void RoofSign(Batch b,string text,float x,float z,float y,float maxWidth,bool back)
        {
            float units=0;foreach(char c in text)units+=Units(c);
            float cap=Mathf.Min(1.48f,maxWidth/(units+.34f)); if(cap<.27f)return;
            float w=(units+.25f)*cap;
            Vector3 right=back?Vector3.left:Vector3.right, normal=back?Vector3.forward:Vector3.back;
            Vector3 ctr=new Vector3(x,y+.67f,z);
            Vector3 origin=ctr-right*units*cap*.5f;
            // A rusted dark backing and pale concrete/enamel fronts keep the silhouettes
            // legible even with no bloom. The registration mark is a roof object, never a UI canvas.
            b.Box(ctr+Vector3.up*(cap*.50f)-normal*.11f,new Vector3(w,cap*1.17f,.09f),1,false);
            int legs=Mathf.Clamp(Mathf.CeilToInt(w/3.2f),2,7);
            for(int i=0;i<legs;i++){
                var foot=new Vector3(x+Mathf.Lerp(-w*.45f,w*.45f,i/(float)(legs-1)),y,z);
                b.Box(foot+Vector3.up*.39f,new Vector3(.085f,.78f,.085f),1,false);
                b.Beam(foot-normal*.23f,foot+Vector3.up*.63f,.056f,1);
            }
            float cursor=0;
            foreach(char glyph in text){
                if(Letters.TryGetValue(glyph,out var data)){
                    string[] paths=data.Split('/');
                    for(int j=0;j<paths.Length;j++){
                        string p=paths[j];int n=p.Length/2;if(n<2)continue;
                        var center=new Vector2[n];var left=new Vector3[n];var edge=new Vector3[n];
                        for(int i=0;i<n;i++)center[i]=new Vector2((p[i*2]-'0')/8f,(p[2*i+1]=='-'?-1:p[i*2+1]-'0')/8f)*cap;
                        for(int i=0;i<n;i++){
                            Vector2 a=(center[i]-center[Mathf.Max(0,i-1)]).normalized;
                            Vector2 c=(center[Mathf.Min(n-1,i+1)]-center[i]).normalized;
                            if(i==0)a=c;if(i==n-1)c=a;
                            Vector2 n0=new Vector2(-a.y,a.x),n1=new Vector2(-c.y,c.x);
                            Vector2 m=(n0+n1).normalized; if(m.sqrMagnitude<.01f)m=n1;
                            Vector2 off=m*(cap*.049f/Mathf.Max(.53f,Vector2.Dot(m,n1)));
                            var ct=origin+right*(cursor+center[i].x)+Vector3.up*center[i].y+normal*(.08f+j*.0015f);
                            left[i]=ct+right*off.x+Vector3.up*off.y;
                            edge[i]=ct-right*off.x-Vector3.up*off.y;
                        }
                        Vector3 dz=normal*Mathf.Min(.115f,cap*.145f);
                        for(int i=0;i<n-1;i++){
                            var a=left[i];var c=edge[i+1];var v=left[i+1];var q=edge[i];
                            b.Q(a,v,c,q,0,false);b.Q(q-dz,c-dz,v-dz,a-dz,1,false);
                            b.Q(a-dz,v-dz,v,a,0,false);b.Q(q,c,c-dz,q-dz,0,false);
                        }
                        b.Q(edge[0]-dz,left[0]-dz,left[0],edge[0],1,false);
                        b.Q(left[n-1]-dz,edge[n-1]-dz,edge[n-1],left[n-1],1,false);
                    }
                }
                cursor+=Units(glyph)*cap;
            }
        }
        sealed class Batch
        {
            readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>(),cp=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();readonly List<Vector4> tang=new List<Vector4>();
            readonly List<Color32> colors=new List<Color32>();readonly List<int> ci=new List<int>();
            readonly List<int>[] sub={new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            readonly Vector3[] box=new Vector3[8];
            static void Tris(List<int> t,int k){t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+3);}
            public void Q(Vector3 a,Vector3 c,Vector3 d,Vector3 e,int slot,bool solid)
            {
                var raw=Vector3.Cross(c-a,d-a);if(raw.sqrMagnitude<.00000000001f)return;
                int k=pos.Count;pos.Add(a);pos.Add(c);pos.Add(d);pos.Add(e);Tris(sub[slot],k);
                var n=raw.normalized; var t=(c-a).normalized;var v=Vector3.Cross(n,t);
                var tan=new Vector4(t.x,t.y,t.z,1);
                byte tone=(byte)(slot==0?247:219);byte grime=(byte)(slot==0?11:64);
                for(int i=k;i<k+4;i++){norm.Add(n);tang.Add(tan);uv.Add(new Vector2(Vector3.Dot(pos[i],t),Vector3.Dot(pos[i],v)));colors.Add(new Color32(tone,tone,tone,grime));}
                if(solid){int j=cp.Count;cp.Add(a);cp.Add(c);cp.Add(d);cp.Add(e);Tris(ci,j);}
            }
            public void Box(Vector3 p,Vector3 size,int slot,bool solid){OrientedBox(p,size,Quaternion.identity,slot,solid);}
            void OrientedBox(Vector3 p,Vector3 size,Quaternion q,int slot,bool hit){
                for(int i=0;i<8;i++)box[i]=p+q*new Vector3((i%2-.5f)*size.x,((i>>1)%2-.5f)*size.y,((i>>2)%2-.5f)*size.z);
                Q(box[0],box[2],box[3],box[1],slot,hit);Q(box[4],box[5],box[7],box[6],slot,hit);
                Q(box[0],box[4],box[6],box[2],slot,hit);Q(box[1],box[3],box[7],box[5],slot,hit);
                Q(box[0],box[1],box[5],box[4],slot,hit);Q(box[2],box[6],box[7],box[3],slot,hit);}
            public void Beam(Vector3 a,Vector3 c,float w,int slot){var d=c-a;if(d.sqrMagnitude>.000001f)OrientedBox((a+c)*.5f,new Vector3(w,w,d.magnitude),Quaternion.LookRotation(d),slot,false);}
            public void Column(float x,float z,float bottom,float top,float r,int sides)
            {
                for(int i=0;i<sides;i++){
                    float a=2*Mathf.PI*i/sides,c=2*Mathf.PI*(i+1)/sides;
                    Vector3 off0=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),off1=new Vector3(Mathf.Cos(c),0,Mathf.Sin(c));
                    Vector3 foot=new Vector3(x,bottom,z),crown=new Vector3(x,top,z);
                    Q(foot+off0*r,crown+off0*(r*.87f),crown+off1*(r*.87f),foot+off1*r,0,true);
                }
            }
            public void Finish(Transform root,Material[] mats)
            {
                if(pos.Count==0)return;
                var go=new GameObject("Architectural details | roof lettering, hall profile, portico");
                go.transform.SetParent(root,false);var owner=root.GetComponent<RadtownBuildingMeshLifetime>();
                var m=new Mesh{name="Radtown | architectural silhouette",indexFormat=pos.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};owner.Take(m);
                m.SetVertices(pos);m.SetNormals(norm);m.SetTangents(tang);m.SetUVs(0,uv);m.SetColors(colors);
                m.subMeshCount=4;for(int i=0;i<4;i++)m.SetTriangles(sub[i],i,false);m.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterials=mats;
                if(ci.Count>0){
                    var c=new Mesh{name="Radtown | canopy and roof collision",indexFormat=cp.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
                    owner.Take(c);c.SetVertices(cp);c.SetTriangles(ci,0);c.RecalculateBounds();go.AddComponent<MeshCollider>().sharedMesh=c;
                }
            }
        }
    }
}
