using UnityEngine;
namespace Sector17
{
    internal static partial class SketchUrbanArt
    {
        sealed partial class Shell
        {
            // A single near-only renderer, separate from the physical, streamed building shell.
            // No PRNG calls here: same lot, entrance, loot and collision layout as before.
            void ServiceFrontage(IndustrialArt art){
                if(!district || kind==UrbanBuildingKind.Rubble || w<6.2f)return;
                const int Galv=0,Enamel=1,Dark=2,Oxide=3,Light=4;
                var detail=new Batch();
                float z=zFront,k=(leftLoss?1:-1);
                var finish=new[]{art.Paint("#ADACA0",.33f,0,Stock.Steel),art.Paint(industrial?"#526D67":"#596E71",.35f,0,Stock.Enamel),
                    art.Paint("#303A3A",.38f,0,Stock.Steel),art.Paint("#986F4C",.67f,0,Stock.Steel),art.Paint("#C2B493",.41f,0,Stock.Enamel)};
                void BoxAt(float x,float y,float depth,float width,float height,float thick,int m,float roll=0){
                    detail.Box(V(x,y,depth),V(width,height,thick),Quaternion.Euler(0,0,roll),m);
                }
                void Strut(Vector3 a,Vector3 b,float width,float thickness,int m){
                    var v=b-a;detail.Box((a+b)*.5f,V(width,v.magnitude,thickness),Quaternion.FromToRotation(U,v),m);
                }
                void Drum(float x,float y,float zz,float radius,float thickness,int sides,int m){
                    var ring=new Vector3[sides];
                    for(int i=0;i<sides;i++){float angle=i*Mathf.PI*2/sides;ring[i]=V(x+radius*Mathf.Cos(angle),y+radius*Mathf.Sin(angle),zz);}
                    detail.Prism(ring,F*thickness,m);
                }
                int units=industrial?1:(w>=13.3f&&levels>1?2:1);
                for(int j=0;j<units;j++){
                    int slot=j==0?(leftLoss?bays-1:0):(leftLoss?0:bays-1);
                    float ux=BayX(slot)-Mathf.Sign(BayX(slot))*.18f,uy=floor+(industrial?Mathf.Min(3.55f,h-.46f):Mathf.Clamp(h-.10f,2.52f,3.11f))+(j>0&&levels>=3?h:0);
                    if(LostBay(j,slot))continue;
                    float ww=industrial?1.86f:1.04f,hh=industrial?.84f:.65f,zFace=z-.56f;
                    // Bolted condenser housing, proud edge flanges, stamped fan, guarded blades.
                    BoxAt(ux,uy,z-.33f,ww,hh,.41f,Galv);BoxAt(ux,uy+hh*.53f,z-.33f,ww+.075f,.055f,.47f,Light);
                    BoxAt(ux,uy-hh*.48f,z-.344f,ww+.055f,.052f,.46f,Dark);
                    for(int v=0;v<(industrial?2:1);v++){
                        float xx=ux+(industrial?(-.39f+.77f*v):-.105f),r=industrial?.277f:.239f;
                        Drum(xx,uy,zFace,r+.036f,.065f,14,Galv);Drum(xx,uy,zFace-.043f,r,.025f,14,Dark);
                        for(int blade=0;blade<5;blade++){float a=blade*Mathf.PI*.4f+.32f;
                            BoxAt(xx+Mathf.Cos(a)*r*.45f,uy+Mathf.Sin(a)*r*.45f,zFace-.064f,r*.84f,r*.23f,.025f,Galv,a*Mathf.Rad2Deg+26f);}
                        Drum(xx,uy,zFace-.073f,r*.21f,.028f,8,Dark);
                        for(int line=-1;line<=1;line++)BoxAt(xx,uy+line*r*.54f,zFace-.098f,2*r*(line==0?.97f:.8f),.018f,.018f,Galv);
                    }
                    if(!industrial)for(int n=0;n<5;n++)BoxAt(ux+.337f,uy+.165f-n*.079f,zFace-.008f,.175f,.032f,.037f,Dark);
                    foreach(float dx in new[]{-ww*.32f,ww*.32f}){
                        BoxAt(ux+dx,uy-hh*.57f,z-.32f,.068f,.072f,.49f,Oxide);
                        Strut(V(ux+dx,uy-hh*.56f-.23f,z-.16f),V(ux+dx,uy-hh*.58f,z-.53f),.043f,.05f,Dark);}
                    float qx=ux-k*.65f;
                    Strut(V(qx,uy-.05f,z-.235f),V(qx,Mathf.Max(.53f,uy-1.42f),z-.235f),.059f,.060f,Galv);
                    BoxAt((qx+ux)*.5f,uy-.05f,z-.235f,Mathf.Abs(ux-qx),.065f,.069f,Galv);
                }
                // Maintenance cabinet beside a solid door jamb. Shallow enough to keep the safe entry clear.
                float signSide=doorX>0?-1:1;
                float px=doorX+signSide*(doorW*.5f+.41f),py=1.48f;
                BoxAt(px,py,z-.27f,.49f,.65f,.20f,Enamel);
                BoxAt(px,py,z-.38f,.46f,.61f,.038f,Galv);
                BoxAt(px,py+.15f,z-.405f,.24f,.105f,.018f,Dark);
                BoxAt(px+.155f,py-.035f,z-.411f,.024f,.14f,.041f,Dark);
                for(int i=0;i<3;i++)BoxAt(px,py-.14f-i*.048f,z-.406f,.29f,.015f,.019f,Dark);
                BoxAt(px+.11f,.88f,z-.226f,.034f,.57f,.039f,Dark);
                if(industrial){
                    // Two narrow profiled infill panels outside the loading portal, not across the door.
                    foreach(int sg in new[]{-1,1}){
                        float mid=doorX+sg*(doorW*.5f+.29f);
                        BoxAt(mid,1.51f,z-.203f,.28f,2.63f,.070f,Enamel);
                        for(int n=-1;n<=1;n++)BoxAt(mid+n*.091f,1.51f,z-.26f,.033f,2.60f,.063f,Galv);
                        BoxAt(mid,2.84f,z-.23f,.36f,.084f,.15f,Dark);
                    }
                    // Gantry hood folded drip edge only above the existing clear opening.
                    BoxAt(doorX,3.225f,z-.46f,doorW+.61f,.095f,.54f,Enamel);
                    BoxAt(doorX,3.17f,z-.742f,doorW+.64f,.10f,.065f,Oxide);
                }
                var mesh=detail.Bake(out var slots);
                var anchor=IndustrialArt.Group(root,"Facade services | near LOD",V(0,0,0)).gameObject;
                var filter=anchor.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
                var renderer=anchor.AddComponent<MeshRenderer>();var mats=new Material[slots.Count];
                for(int i=0;i<slots.Count;i++)mats[i]=finish[slots[i]];renderer.sharedMaterials=mats;
                anchor.AddComponent<SketchUrbanMeshLifetime>().Mesh=mesh;
                var lod=anchor.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.073f,new Renderer[]{renderer})});
                lod.localReferencePoint=V(0,Mathf.Min(levels*h*.5f,4f),z-.35f);
                lod.size=Mathf.Clamp(w*.78f,5.5f,12f);
            }
        }
    }
}
