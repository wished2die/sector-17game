using UnityEngine;

namespace Sector17
{
    internal sealed class CampusWing : MonoBehaviour
    {
        internal int Kind;
        internal float Width,Depth,Door;
    }
    internal static partial class FactionVisuals
    {
        static readonly string[,] campusNames={
            {"Диагностический корпус","Склад экспедиции","Жилой блок","Водоподготовка","Гараж снабжения","Медсанчасть"},
            {"Ангар обследования","Ремонтное депо","Жилой корпус","Энергостанция","Склад оборудования","Узел связи"},
            {"Литейный цех","Сборочный ангар","Общежитие смены","Котельная","Дворовая мастерская","Диспетчерская"},
            {"Большой архив","Книгохранилище","Гостевой дом","Теплица","Переплётная мастерская","Дом читателей"}
        };
        static Material CampusMat(IndustrialArt a,FactionId f){
            var mat=a.Paint("#FFFFFC",.48f,0,f==FactionId.SerpentsHand?Stock.Timber:f==FactionId.Foundation?Stock.Masonry:Stock.Steel);
            if(mat.HasProperty("_TintByVertex"))mat.SetFloat("_TintByVertex",1);return mat;
        }
        static void BuildCampus(IndustrialArt art,Transform root,FactionId f,FactionBaseRig rig){
            var marker=root.GetComponentInParent<RtTrackingRoot>(true);
            var world=marker!=null?marker.World:null;if(world==null)return;
            int id=world.CampusIndex(root.position);if(id<0)return;
            var plots=world.CampusAt(id);if(plots==null)return;
            var holder=IndustrialArt.Group(root,"Кампус · "+FactionWar.Name(f),Vector3.zero);
            var mat=CampusMat(art,f);
            if(world.HasOutpost(id))BuildOutpostEstate(art,holder,f,mat);
            foreach(var p in plots){
                var pos=new Vector3(p.Center.x,p.Floor+.015f,p.Center.y);
                var part=IndustrialArt.Group(holder,campusNames[(int)f,p.Kind],holder.InverseTransformPoint(pos));
                part.localRotation=Quaternion.Euler(0,p.Yaw,0);
                var w=part.gameObject.AddComponent<CampusWing>();
                w.Kind=p.Kind;w.Width=p.Large?2*p.Half.x:ZoneWorld.CampusWidth(p.Kind);w.Depth=p.Large?2*p.Half.y:ZoneWorld.CampusDepth(p.Kind);
                w.Door=p.Kind==0||p.Kind==1?5.4f:3.2f;
                int key=(p.Large?1000:500)+(int)f*8+p.Kind;
                if(!cache.TryGetValue(key,out var mesh)){
                    var design=new WorkshopMesh();CampusShell(design,f,p.Kind,w.Width,w.Depth,w.Door,p.Large);
                    cache[key]=mesh=design.b.Finish(campusNames[(int)f,p.Kind]);shapeCollisions[key]=design.boxes.ToArray();
                }
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
                foreach(var s in shapeCollisions[key]){
                    var col=IndustrialArt.Group(part,"Объём",s.c);col.localRotation=s.q;col.gameObject.layer=8;
                    col.gameObject.AddComponent<BoxCollider>().size=s.d;
                }
            }
            var b=new Baker(false);
            Vector3 RoadPoint(Vector2 x,float lift)=>holder.InverseTransformPoint(new Vector3(x.x,world.Height(x.x,x.y)+lift,x.y));
            foreach(var lane in world.CampusLanesAt(id)){
                var diff=lane.B-lane.A;if(diff.sqrMagnitude<.02f)continue;
                var side=new Vector2(-diff.y,diff.x).normalized;float r=lane.Width*.5f;
                int segments=Mathf.Max(1,Mathf.CeilToInt(diff.magnitude/2f));
                for(int s=0;s<segments;s++){
                    var a=Vector2.Lerp(lane.A,lane.B,s/(float)segments);var e=Vector2.Lerp(lane.A,lane.B,(s+1)/(float)segments);
                    // Each edge follows the actual terrain. Paving is visual only, the terrain carries the player.
                    void Strip(float l,float h,float lift,uint dye){b.Quad(RoadPoint(a+side*l,lift),RoadPoint(a+side*h,lift),RoadPoint(e+side*h,lift),RoadPoint(e+side*l,lift),dye);}
                    Strip(-r,r,.085f,s%9==0?0x515354u:0x57595Au);
                    Strip(-r-.4f,-r,.095f,0x73736Du);Strip(r,r+.4f,.095f,0x73736Du);
                    if(s%6<2)Strip(r-.36f,r-.27f,.10f,0xA8A38Cu);
                }
            }
            var pavement=IndustrialArt.Group(holder,"Хозяйственные проезды и тротуары",Vector3.zero);
            var streetMesh=b.Finish("Sector 17 • campus service streets");
            rig.StreetMesh=streetMesh;pavement.gameObject.AddComponent<MeshFilter>().sharedMesh=streetMesh;
            pavement.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }

        static void CampusShell(WorkshopMesh c,FactionId f,int k,float w,float d,float gate,bool large){
            int i=(int)f;uint wa=Wall[i],fr=Frame[i],ro=Roof[i],tr=Trim[i];
            uint pane=f==FactionId.Foundation?0x627C78u:f==FactionId.Goc?0x637687u:f==FactionId.Chaos?0x6E6859u:0x767D62u;
            float h=(large?HallHeight(k):new[]{10.8f,8.35f,8.9f,6.1f,5.25f,6.65f}[k])+(i==3?.6f:0);
            float x=w*.5f,z=d*.5f,dh=k==0||k==1?4.65f:3.15f,t=.33f;
            // Keep the ground floor traversable: discrete jambs and lintel, not a blocking cube.
            c.Slab(0,-.16f,0,w+.8f,.42f,d+.8f,0x77766Bu,true);
            c.Slab(0,h*.5f,-z,w,h,t,wa,true);
            c.Slab(-x,h*.5f,0,t,h,d,wa,true);c.Slab(x,h*.5f,0,t,h,d,wa,true);
            float flank=(w-gate)*.5f;
            foreach(int s in new[]{-1,1}){
                c.Slab(s*(gate*.5f+flank*.5f),h*.5f,z,flank,h,t,wa,true);
                c.Slab(s*(gate*.5f+.18f),dh*.5f,z+.22f,.32f,dh,.53f,tr,true);
            }
            c.Slab(0,(h+dh)*.5f,z,gate,h-dh,t,wa,true);
            // Ordinary-height door, deep canopy, fascia and threshold make the scale visible.
            c.Slab(0,dh+.27f,z+1.12f,gate+1.85f,.31f,2.7f,fr,true);
            c.Slab(0,dh+.46f,z+2.42f,gate+1.82f,.16f,.12f,tr);
            for(int n=-1;n<=1;n+=2){
                c.Slab(n*(gate*.5f+.67f),1.29f,z+1.82f,.23f,2.58f,.23f,fr,true);
                c.Slab(n*(gate*.5f+.67f),1.98f,z+1.98f,.23f,.22f,.08f,0xD6B782);
            }
            c.Slab(0,.048f,z+1.36f,gate+.65f,.13f,2.43f,0x89887B);
            c.Slab(0,dh+.9f,z+.27f,gate*.82f,.54f,.09f,fr);
            for(int b=0;b<=k;b++)c.Slab(-gate*.31f+b*.31f,dh+.90f,z+.331f,.17f,.20f,.032f,tr);
            int bays=large?Mathf.RoundToInt(w/5.8f):(k<3?6:5),levels=large?Mathf.FloorToInt(h/3f):(h>=8?3:2);
            for(int n=0;n<bays;n++){
                float xx=-x+(n+.5f)*w/bays;
                for(int l=0;l<levels;l++){
                    float y=1.65f+l*2.85f;if(y+.8f>h-.3f)continue;
                    float ww=w/bays-1.0f;
                    if(Mathf.Abs(xx)<gate*.5f+ww*.46f && y<dh+1.65f)continue;
                    foreach(int s in new[]{-1,1}){
                        float zz=s*(z+.206f);
                        c.Slab(xx,y,zz,ww+.2f,1.52f,.14f,fr);
                        c.Slab(xx,y,zz+s*.085f,ww,1.30f,.063f,large&&(k==2||k==5)&&(n*3+l*7+i)%5<2?0xBDA879u:pane);
                        c.Slab(xx,y,zz+s*.135f,.105f,1.34f,.047f,fr);
                        c.Slab(xx,y-.75f,zz+s*.11f,ww+.34f,.12f,.29f,0x8B8C81);
                    }
                }
                if(n>0)foreach(int s in new[]{-1,1})c.Slab(-x+n*w/bays,h*.5f,s*(z+.22f),.31f,h+.12f,.40f,fr);
            }
            for(int side=-1;side<=1;side+=2)for(int n=0;n<4;n++){
                float zz=-z+(n+.5f)*d/4;
                c.Slab(side*(x+.205f),h*.63f,zz,.18f,1.53f,d/4-.87f,fr);
                c.Slab(side*(x+.307f),h*.63f,zz,.055f,1.28f,d/4-1.15f,pane);
                c.Slab(side*(x+.348f),h*.63f,zz,.03f,1.31f,.10f,fr);
            }
            // Furniture hugs the sides; workrooms, accommodation and stores all have a clear aisle.
            foreach(int s in new[]{-1,1})for(int n=0;n<3;n++){
                float bx=s*(x-2.45f),bz=-z+3.1f+n*(d-6)/3;
                c.Slab(bx,.57f,bz,2.5f,1.04f,1.4f,fr,true);
                c.Slab(bx,1.13f,bz,2.65f,.11f,1.52f,k==2?pane:wa);
                if(k==1||i==3){c.Slab(bx,2.45f,bz,2.65f,.13f,1.5f,fr);for(int m=-1;m<=1;m+=2)c.Slab(bx+m*1.14f,1.75f,bz,.12f,1.42f,.13f,fr);}
            }
            // The plant hall and workshop have their own external air intake and motor service
            // panels. Original cached mesh, no new renderer, collider, node, or door obstacle.
            if(k==0||k==1){
                int side=(i%2==0?1:-1);float xx=side*(x+.47f);
                float y=h*.42f,zz=-d*.19f,bw=Mathf.Min(4.5f,d*.22f),bh=Mathf.Min(1.75f,h*.23f);
                c.Slab(xx,y,zz,.57f,bh+.21f,bw+.24f,fr);
                c.Slab(xx+side*.31f,y,zz,.09f,bh,bw,0x495252u);
                for(int j=0;j<7;j++)c.Slab(xx+side*.405f,y-bh*.42f+j*(bh*.84f/6f),zz,.13f,.073f,bw-.17f,0x91968Au);
                c.Slab(xx+side*.24f,y+bh*.55f,zz,.81f,.13f,bw+.39f,ro);
                foreach(int sg in new[]{-1,1}){
                    c.Slab(xx+side*.28f,y-bh*.55f,zz+sg*bw*.36f,.84f,.14f,.18f,fr);
                    c.b.Beam(V(xx-side*.24f,y-bh*.5f-.55f,zz+sg*bw*.36f),V(xx+side*.57f,y-bh*.56f,zz+sg*bw*.36f),.09f,tr);}
                float pipeZ=zz+bw*.51f+.45f;
                c.b.Disc(V(xx+side*.06f,h*.49f,pipeZ),Vector3.up,.145f,h*.91f,fr,10);
                for(int j=0;j<4;j++)c.b.Disc(V(xx+side*.06f,h*(.12f+.21f*j),pipeZ),Vector3.up,.18f,.095f,tr,10);
                // Folded standing seams on a single, blank knee-wall panel beside the entrance.
                float panelX=gate*.5f+(w-gate)*.21f,panelW=Mathf.Min(3.1f,(w-gate)*.21f);
                c.Slab(panelX,.62f,z+.22f,panelW,1.13f,.13f,fr);
                for(int q=0;q<10;q++)c.Slab(panelX+(q-4.5f)*panelW/10,.62f,z+.306f,.048f,1.06f,.092f,tr);
            }

            if(large)OutpostInterior(c,f,k,w,d);
            // Silhouettes, not just paint swaps: institution, hangar, factory and timber archive.
            if(i==0){
                c.Slab(0,h+.17f,0,w+1.1f,.34f,d+1.1f,ro,true);
                foreach(int s in new[]{-1,1}){
                    c.Slab(0,h+.65f,s*z,w+.75f,.94f,.30f,wa);
                    c.Slab(s*x,h+.65f,0,.32f,.94f,d+.65f,wa);
                    c.Slab(s*w*.28f,h+1.30f,-d*.17f,w*.21f,2.25f,4.2f,fr);
                    for(int v=0;v<6;v++)c.Slab(s*w*.28f+(v-2.5f)*.65f,h+2.47f,-d*.17f,.20f,.09f,4.0f,0x93A095);
                }
            }else if(i==1){
                const int ribs=6;float rise=k<2?3.6f:1.75f;
                for(int n=0;n<ribs;n++){
                    float a=n/(float)ribs,b=(n+1)/(float)ribs;
                    var va=V(0,h+Mathf.Sin(a*Mathf.PI)*rise,(a-.5f)*(d+1.2f));
                    var vb=V(0,h+Mathf.Sin(b*Mathf.PI)*rise,(b-.5f)*(d+1.2f));
                    c.Slope(va,vb,w+1.1f,.24f,ro,true);
                    for(int m=-2;m<=2;m++)c.Slope(va+V(m*w*.22f,.15f,0),vb+V(m*w*.22f,.15f,0),.18f,.18f,0x8899A0);
                }
            }else if(i==2){
                c.Slope(V(0,h+.05f,z+.5f),V(0,h+1.75f,-z-.5f),w+1.35f,.25f,ro,true);
                for(int n=0;n<12;n++){float xx=(n-5.5f)*w/12;c.Slope(V(xx,h+.20f,z+.5f),V(xx,h+1.90f,-z-.5f),.12f,.105f,n%4==0?0x8D7458u:fr);}
                for(int n=0;n<3;n++){float xx=-x+3.2f+n*2.7f;c.b.Disc(V(xx,h+3.1f,-z+2),Vector3.up,.64f,5.7f,0x554F48,12);c.b.Disc(V(xx,h+5.88f,-z+2),Vector3.up,.80f,.37f,tr,12);}
            }else{
                float rise=k<2?4.3f:2.55f;
                c.Slope(V(0,h,z+.76f),V(0,h+rise,0),w+1.4f,.27f,ro,true);
                c.Slope(V(0,h+rise,0),V(0,h,-z-.76f),w+1.4f,.27f,ro,true);
                for(int n=-3;n<=3;n++){float xx=n*w/7;c.b.Beam(V(xx,h+.18f,z+.79f),V(xx,h+rise+.18f,0),.24f,tr);c.b.Beam(V(xx,h+rise+.18f,0),V(xx,h+.18f,-z-.79f),.24f,tr);}
                for(int s=-1;s<=1;s+=2)for(int n=0;n<4;n++){float zz=-z+n*d/4;c.b.Beam(V(s*(x+.37f),.3f,zz),V(s*(x+.37f),h-.27f,zz+d/4),.23f,fr);}
            }
            if(k==0||k==3){
                // Rooftop water tank / chimney / cupola gives the district a distinct skyline.
                float tx=-x+3.4f,tz=-z+3.3f;
                if(i==0){c.Slab(tx,h+3.4f,tz,4.8f,6.3f,4.5f,wa);c.Slab(tx,h+6.65f,tz,5.32f,.35f,4.96f,ro);
                    c.Slab(tx,h+5.54f,tz+2.30f,3.8f,.97f,.15f,pane);}
                else if(i==1){c.b.Disc(V(tx,h+3.95f,tz),Vector3.up,1.92f,4.8f,fr);c.b.Disc(V(tx,h+6.44f,tz),Vector3.up,2.12f,.36f,tr);}
                else if(i==2){c.b.Disc(V(tx,h+4.4f,tz),Vector3.up,.96f,8.7f,wa);for(int n=0;n<3;n++)c.b.Disc(V(tx,h+5+n*1.43f,tz),Vector3.up,1.02f,.30f,tr);}
                else{c.Slab(tx,h+3.35f,tz,3.15f,5.7f,3.15f,fr);c.Slope(V(tx,h+6.25f,tz-2),V(tx,h+7.82f,tz),4.3f,.23f,ro);c.Slope(V(tx,h+7.82f,tz),V(tx,h+6.25f,tz+2),4.3f,.23f,ro);}
            }
        }
    }
}
