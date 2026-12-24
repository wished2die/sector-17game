using System;
using UnityEngine;

namespace Sector17
{
    // Geometry is drawn in local metres. The visible sculpture and a separate, simplified
    // blocking mesh are each submitted once, so a ruin costs one renderer, not one per brick.
    internal sealed class WildernessArt
    {
        readonly DetailMesh mesh=new DetailMesh(), shell=new DetailMesh();
        readonly System.Random rng;
        readonly Func<float,float,float> ground;
        readonly WildernessSite site;
        Bounds? audioRoom;bool timberFloor;
        WildernessRoofModules roof;
        System.Collections.Generic.List<WildernessRoofSpan> roofProof;
        WildernessMasonryModules masonry;
        System.Collections.Generic.List<WildernessMasonrySpan> masonryProof;
        readonly Color plaster=new Color(.59f,.565f,.485f),brick=new Color(.51f,.31f,.218f),stone=new Color(.46f,.448f,.399f),
            timber=new Color(.32f,.242f,.176f),charcoal=new Color(.126f,.123f,.113f),iron=new Color(.345f,.253f,.197f),
            zinc=new Color(.318f,.346f,.333f),moss=new Color(.314f,.339f,.198f),ash=new Color(.34f,.331f,.304f);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static string[] titles={"Остывшее кострище","Разрушенный дом","Заброшенная усадьба","Обвалившаяся остановка","Разорённая подстанция"};
        internal static string Title(WildernessKind k)=>titles[(int)k];
        WildernessArt(WildernessSite s,Func<float,float,float> floor){site=s;ground=floor;rng=new System.Random(unchecked((int)s.Style));}
        float N(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
        Color Fade(Color c,float rate=.09f){var n=N(1-rate,1+rate);return new Color(c.r*n,c.g*n,c.b*n,1);}
        void Box(Vector3 p,Vector3 size,Color c,bool solid=false,Quaternion? rot=null)
        {
            var q=rot??Quaternion.identity;mesh.Block(p,size,Fade(c),q);if(solid)shell.Block(p,size,Color.white,q);
        }
        void Beam(Vector3 a,Vector3 b,float w,float h,Color c,bool solid=false){
            var v=b-a;Box((a+b)*.5f,V(w,h,v.magnitude),c,solid,Quaternion.LookRotation(v.normalized,Mathf.Abs(v.normalized.y)>.995f?Vector3.right:Vector3.up));
        }
        void Log(Vector3 a,Vector3 b,float radius,Color c,bool solid=false){
            mesh.Stem(a,b,radius,radius*.81f,Fade(c),7);
            var axis=(b-a).normalized;
            mesh.Stem(a-axis*.015f,a,.002f,radius,c*.8f,7); mesh.Stem(b,b+axis*.018f,radius*.81f,.002f,c*.7f,7);
            if(solid)shell.Block((a+b)*.5f,V(radius*1.6f,radius*1.6f,(b-a).magnitude),Color.white,Quaternion.LookRotation(axis,Mathf.Abs(axis.y)>.995f?Vector3.right:Vector3.up));
        }
        Vector3 At(float x,float z,float lift=0)=>V(x,ground(x,z)+lift,z);
        // Uneven ash and rubble follow the local surface, rather than a floating horizontal decal.
        void GroundDisk(float x,float z,float rx,float rz,Color c,int n,float lift){
            var rim=new Vector3[n];for(int i=0;i<n;i++){float a=i*2*Mathf.PI/n,s=N(.82f,1.08f);rim[i]=At(x+Mathf.Sin(a)*rx*s,z+Mathf.Cos(a)*rz*s,lift);}
            var mid=At(x,z,lift+.018f);
            for(int i=0;i<n;i++)mesh.Tri(mid,rim[i],rim[(i+1)%n],Fade(c,.12f));
        }

        internal static void Build(WildernessRuinMarker marker,Material material,Func<float,float,float> floor,bool preserveOriginalRoof=false,bool preserveOriginalMasonry=false)
        {
            var a=new WildernessArt(marker.Site,floor);
            if(marker.Site.Kind==WildernessKind.Shelter){
                if(!preserveOriginalRoof)a.roof=WildernessRoofModules.TryCreate();
                if(SaveDisk.TestMode)a.roofProof=new System.Collections.Generic.List<WildernessRoofSpan>(9);
            }
            if(marker.Site.Kind==WildernessKind.Cottage||marker.Site.Kind==WildernessKind.Farmstead){
                if(!preserveOriginalMasonry)a.masonry=WildernessMasonryModules.TryCreate(marker.Site.Kind==WildernessKind.Farmstead);
                if(SaveDisk.TestMode)a.masonryProof=new System.Collections.Generic.List<WildernessMasonrySpan>(192);
            }
            switch(marker.Site.Kind){
                case WildernessKind.Firepit:a.Camp();break;
                case WildernessKind.Cottage:a.Cottage(false);break;
                case WildernessKind.Farmstead:a.Cottage(true);break;
                case WildernessKind.Shelter:a.Shelter();break;
                default:a.Substation();break;
            }
            marker.Visual=a.mesh.Finish(Title(marker.Site.Kind)+" · поверхности");
            marker.Collision=a.shell.Finish(Title(marker.Site.Kind)+" · преграды");
            marker.RoofProof=a.roofProof;
            marker.MasonryProof=a.masonryProof;
            if(a.roof!=null)marker.Visual=a.roof.Join(marker.Visual);
            else if(a.masonry!=null)marker.Visual=a.masonry.Join(marker.Visual);
            var go=marker.gameObject;go.layer=8;
            go.AddComponent<MeshFilter>().sharedMesh=marker.Visual;
            var renderer=go.AddComponent<MeshRenderer>();
            if(a.roof!=null)renderer.sharedMaterials=new[]{material,a.roof.Material};
            else if(a.masonry!=null)renderer.sharedMaterials=new[]{material,a.masonry.Main,a.masonry.Brick};
            else renderer.sharedMaterial=material;
            go.AddComponent<MeshCollider>().sharedMesh=marker.Collision;
            if(a.audioRoom.HasValue){BuildingInteriorAudio.Box(marker.transform,a.audioRoom.Value,a.timberFloor,false);go.AddComponent<SurfaceMaterialTag>().Material=a.timberFloor?RustSurface.Wood:RustSurface.Stone;}
        }

        void Camp(){
            GroundDisk(0,0,1.05f,.90f,charcoal,16,.028f);GroundDisk(-.08f,.03f,.71f,.64f,ash,14,.054f);
            float gap=N(.3f,1.5f);
            for(int i=0;i<13;i++){
                float a=i*.4833f+gap;if(i==8||i==9)continue;
                float r=N(.79f,.95f),x=Mathf.Sin(a)*r,z=Mathf.Cos(a)*r;
                Vector3 p=At(x,z);float h=N(.19f,.32f),w=N(.14f,.22f);
                mesh.Stem(p-Vector3.up*.04f,p+V(.03f,h*.65f,.015f),w,w*1.2f,Fade(stone),6);
                mesh.Stem(p+V(.03f,h*.65f,.015f),p+V(.065f,h,0),w*1.2f,w*.24f,Fade(ash),6);
                shell.Block(p+Vector3.up*(h*.40f),V(w*1.5f,h*.83f,w*1.45f),Color.white,Quaternion.Euler(0,a*57,0));
            }
            for(int i=0;i<6;i++){
                float a=N(-1.5f,1.5f),x=N(-.40f,.38f),z=N(-.33f,.34f);
                var dir=V(Mathf.Sin(a),0,Mathf.Cos(a))*N(.25f,.54f);
                float y=ground(x,z)+.13f+(i%3)*.06f;
                Log(V(x,y,z)-dir,V(x,y+.035f,z)+dir,N(.061f,.13f),charcoal);
                var stripe=(Vector3.right*.035f+Vector3.up*.09f);
                Log(V(x,y,z)-dir*.51f+stripe,V(x,y+.03f,z)+dir*.28f+stripe,.022f,ash);
            }
            var p1=At(-1.53f,-1.12f,.18f);var p2=At(-1.17f,1.19f,.17f);
            Log(p1,p2,.22f,timber,true);
            if((site.Style&1u)!=0){
                Log(At(.90f,.44f),At(1.48f,1.02f,.9f),.055f,charcoal);
                Log(At(1.53f,1.35f),At(1.48f,1.02f,.9f),.051f,timber);
                Log(At(1.65f,.47f),At(1.48f,1.02f,.9f),.044f,timber);
                var p=At(1.07f,-.58f,.13f);
                mesh.Stem(p,p+Vector3.up*.24f,.13f,.181f,Fade(zinc),9);
                mesh.Stem(p+Vector3.up*.242f,p+Vector3.up*.251f,.182f,.130f,iron,9);
            }else{
                Vector3 a=At(1.31f,-1.16f),b=At(2.32f,-.69f);Beam(a,b,.12f,.12f,iron);
                for(int i=0;i<5;i++){var p=Vector3.Lerp(a,b,i*.24f); Beam(p+V(0,.15f,0),p+V(-.24f,.18f,.61f),.043f,.056f,zinc);}
            }
        }

        void MasonryBox(Vector3 p,Vector3 size,Color c,bool solid,Quaternion rotation,bool brickPiece)
        {
            if(masonryProof!=null)masonryProof.Add(new WildernessMasonrySpan(p,size,rotation,brickPiece,solid,mesh.Count,
                masonry?.VertexCount(brickPiece)??-1));
            if(masonry==null){Box(p,size,c,solid,rotation);return;}
            // Consume exactly the former Box/Fade draw. All physical pieces remain
            // identical even when the visible wall uses its real authored panel donor.
            Fade(c);
            masonry.Add(p,size,rotation,brickPiece);
            if(solid)shell.Block(p,size,Color.white,rotation);
        }

        // A battered wall is a series of contiguous masonry prisms with an irregular upper edge.
        // On the main elevations reserve real empty spans for doors and windows.
        void Wall(Vector3 start,Vector3 end,float topA,float topB,float bottom,Color facing,float thickness=.36f){
            Vector3 axis=(end-start).normalized;float length=(end-start).magnitude;
            Vector3 side=new Vector3(axis.z,0,-axis.x);
            Quaternion rot=Quaternion.LookRotation(side,Vector3.up);
            int steps=Mathf.Max(1,Mathf.CeilToInt(length/.74f));
            for(int i=0;i<steps;i++){
                float t=(i+.5f)/steps,y=Mathf.Max(bottom+.09f,Mathf.Lerp(topA,topB,t)+N(-.14f,.14f));
                var p=Vector3.Lerp(start,end,t);float span=length/steps+.012f;
                MasonryBox(p+Vector3.up*((bottom+y)*.5f),V(span,y-bottom,thickness),facing,true,rot,false);
                if(y<=bottom+.25f)continue;
                var crown=p+Vector3.up*(y+.017f);
                for(int k=0;k<2;k++)MasonryBox(crown+axis*((k-.5f)*span*.46f),V(span*.44f,N(.09f,.22f),thickness*1.03f),brick,false,rot,true);
                if((i%3)==1 || y<bottom+.7f)continue;
                // Worn-away plaster exposes small staggered courses, on both visible faces.
                for(int v=0;v<2;v++)for(int k=0;k<2-v;k++){
                    var bp=p+axis*((k-.48f)*span*.42f+v*.11f)+Vector3.up*(bottom+.27f+.14f*v);
                    MasonryBox(bp,V(span*.37f,.105f,thickness+.021f),brick,false,rot,true);
                }
            }
        }
        void Cottage(bool farm){
            float w=farm?3.5f:N(2.55f,3.10f),l=farm?3.82f:N(2.68f,3.55f);
            float baseY=Mathf.Max(ground(w,l),Mathf.Max(ground(-w,l),Mathf.Max(ground(w,-l),ground(-w,-l))))+.07f;
            audioRoom=new Bounds(V(0,baseY+1.23f,0),V(w*2-.42f,2.46f,l*2-.42f));timberFloor=!farm;
            void AtWall(float ax,float az,float bx,float bz,float a,float b,float floor=0){
                Wall(V(ax,0,az),V(bx,0,bz),baseY+a,baseY+b,baseY+floor,farm?stone:plaster);
            }
            float footing=Mathf.Max(1f,baseY-Mathf.Min(ground(w,l),Mathf.Min(ground(-w,l),Mathf.Min(ground(w,-l),ground(-w,-l))))+.30f);
            Box(V(0,baseY-footing*.5f,0),V(w*2+.23f,footing+.04f,l*2+.23f),stone,true);
            // Old planks across the threshold bridge the slab to the real ground.
            // The broad physical ramp stays traversable even when this house is on a low hillside.
            var doorEdge=V(0,baseY+.052f,-l+.07f);var rampFoot=At(0,-l-2.27f,.046f);
            Beam(doorEdge,rampFoot,1.35f,.08f,timber,true);
            for(int j=0;j<7;j++){
                var tread=Vector3.Lerp(doorEdge,rampFoot,.10f+j*.14f);
                Box(tread+Vector3.up*.034f,V(1.38f,.051f,.16f),j%3==0?charcoal:timber);
            }
            int n=11;
            for(int i=0;i<n;i++)Box(V(-w+(i+.5f)*2*w/n,baseY+.038f,0),V(2*w/n-.026f,.034f,2*l-.29f),farm?stone:timber);
            AtWall(-w,-l,-.81f,-l,2.14f,1.76f);AtWall(.81f,-l,w,-l,.57f,1.11f);
            AtWall(-w,-l,-w,l,N(1.90f,2.80f),2.82f);
            AtWall(-w,l,-1.26f,l,2.62f,2.95f);AtWall(-1.26f,l,1.15f,l,.85f,.85f);
            AtWall(1.15f,l,w,l,2.54f,1.72f);AtWall(w,-l,w,-.4f,1.13f,.31f);
            AtWall(w,.26f,w,l,.19f,N(.62f,1.84f));
            Color wood=(site.Style&4)!=0?charcoal:timber;
            Beam(V(-1.25f,baseY+.94f,l),V(1.13f,baseY+.94f,l),.14f,.12f,wood);
            for(int j=0;j<2;j++){float x=j==0?-1.17f:1.04f;Box(V(x,baseY+1.80f,l),V(.09f,1.72f,.13f),wood);}
            Beam(V(-1.22f,baseY+2.67f,l),V(1.14f,baseY+2.64f,l),.14f,.115f,wood);
            float door=baseY+2.23f;
            Box(V(-.82f,baseY+1.10f,-l),V(.13f,2.2f,.19f),wood,true);
            Beam(V(-.87f,door,-l),V(.52f,door-.14f,-l+.03f),.21f,.16f,wood);
            // Slipped rafters and broken lath, never a complete roof over an open ruin.
            for(int i=0;i<4;i++){float z=l-.25f-i*.92f;float over=N(.62f,.93f);
                var start=V(-w-.10f,baseY+2.62f,z);var end=V(-w+over*w,baseY+3.61f,z+N(-.09f,.09f));
                Beam(start,end,.14f,.16f,wood,true);
                if(i==0||i==1)Beam(end,V(w-.20f,baseY+1.43f-i*.72f,z-.31f),.15f,.14f,wood,true);
            }
            for(int i=0;i<7;i++){
                var a=V(-w-.08f+i*.29f,baseY+2.69f+i*.09f,l+.13f);
                Beam(a,a+V(N(-.15f,.1f),-.02f,-N(.96f,2.7f)),.19f,.07f,i%3==0?charcoal:wood);
            }
            float chimneyHeight=baseY+N(3.40f,4.65f);var ch=V(-w+.73f,0,l-1.11f);
            Box(ch+Vector3.up*((baseY+chimneyHeight)*.5f),V(.79f,chimneyHeight-baseY,.71f),brick,true);
            for(float y=baseY+.32f;y<chimneyHeight;y+=.35f)Box(ch+Vector3.up*y,V(.806f,.032f,.726f),ash);
            Box(ch+Vector3.up*(chimneyHeight+.035f),V(.89f,.17f,.83f),stone);
            Box(ch+Vector3.up*(chimneyHeight+.131f),V(.53f,.027f,.44f),charcoal);
            for(int i=0;i<24;i++){
                float x=N(-w+.3f,w+.55f),z=N(-l+.30f,l-.28f); if(Mathf.Abs(x)<.90f&&z<-.38f)continue;
                var mid=V(x,baseY+N(.07f,.15f),z);bool board=i%4==0;
                Box(mid,board?V(N(.78f,1.65f),.09f,.15f):V(N(.22f,.53f),N(.12f,.25f),N(.16f,.34f)),board?wood:brick,false,Quaternion.Euler(N(-6,13),N(0,180),N(-8,8)));
            }
            if(farm){
                // Detached collapsed lean-to makes a distinct two-part silhouette.
                for(int i=0;i<4;i++){float x=5.1f+i%2*1.60f,z=-1.98f+(i/2)*3.76f;
                    var foot=At(x,z);Log(foot,foot+V(i<2?.13f:-.21f,i<2?.67f:1.87f,.11f),.102f,timber,true);}
                var a=At(4.95f,1.79f,1.90f);var b=At(6.88f,1.79f,1.9f);
                Beam(a,b,.15f,.16f,timber,true);
                for(int i=0;i<7;i++){var t=Vector3.Lerp(a,b,i/7f);Beam(t,At(t.x+.11f,-N(.21f,2.05f),.53f),.22f,.10f,i%3==0?zinc:wood);}
                for(int i=0;i<3;i++){float x=5.0f+i*1.0f;var foot=At(x,3.05f);Log(foot,foot+V(.12f,1.15f,.11f),.071f,timber);}
            }else{
                var f=At(-w-1.15f,-l+.35f);Log(f,f+V(-.14f,.85f,.06f),.09f,wood,true);
                var f2=At(-w-1.45f,-l+2.45f);Log(f2,f2+V(.08f,.74f,-.05f),.081f,wood,true);
                Beam(f+Vector3.up*.51f,f2+Vector3.up*.32f,.12f,.094f,wood);
            }
        }

        void ShelterRoofStrip(Vector3 a,Vector3 b,Color c)
        {
            var v=b-a;
            var center=(a+b)*.5f;var size=V(.35f,.078f,v.magnitude);
            var q=Quaternion.LookRotation(v.normalized,Mathf.Abs(v.normalized.y)>.995f?Vector3.right:Vector3.up);
            if(roofProof!=null)roofProof.Add(new WildernessRoofSpan(center,size,q,mesh.Count,roof?.VertexCount??-1));
            // Consume the same single Fade draw as the old Beam/Box even though the
            // photographed material does not use this old per-strip vertex tint.
            var tone=Fade(c);
            if(roof!=null)roof.Add(center,size,q);else mesh.Block(center,size,tone,q);
        }
        void Shelter(){
            float baseY=Mathf.Max(ground(-2,-.89f),ground(2,.89f))+.065f;
            Box(V(0,baseY-.41f,0),V(5.1f,.86f,2.29f),stone,true);
            for(int i=0;i<2;i++){
                float x=i==0?-2.02f:2.05f;var foot=V(x,baseY,.83f);
                Beam(foot,foot+V(i==0?.02f:.20f,i==0?2.36f:1.82f,0),.13f,.13f,iron,true);
            }
            Wall(V(-2.10f,0,.92f),V(1.84f,0,.92f),baseY+1.68f,baseY+.50f,baseY,stone,.21f);
            var a=V(-2.13f,baseY+2.39f,1);var b=V(2.39f,baseY+1.79f,1.03f);
            Beam(a,b,.17f,.14f,iron,true);
            for(int j=0;j<3;j++){var p=Vector3.Lerp(a,b,j*.4f);Beam(p,p+V(0,-.17f,-1.90f),.12f,.12f,iron);}
            for(int i=0;i<12;i++){
                var p=Vector3.Lerp(a,b,i/12f);
                if(i==4||i==5||i==10)continue;
                var end=p+V(0,N(-.54f,-.15f),-N(.95f,1.95f));ShelterRoofStrip(p,end,i%3==0?iron:zinc);
                Beam(p+V(.14f,.046f,0),end+V(.14f,.046f,0),.044f,.054f,zinc);
            }
            for(int j=0;j<2;j++){float x=j==0?-1.35f:.32f;Box(V(x,baseY+.28f,.22f),V(.15f,.54f,.56f),iron,true);}
            for(int i=0;i<3;i++)Box(V(-.50f,baseY+.60f,.05f+i*.16f),V(2.48f,.12f,.128f),timber,true);
            var post=At(2.84f,-.28f);var head=post+V(.18f,2.4f,-.08f);
            Log(post,head,.052f,iron,true);Box(head,V(.51f,.55f,.08f),zinc);
            Box(head+V(0,.03f,-.05f),V(.32f,.09f,.021f),plaster);
        }

        void Substation(){
            float b=Mathf.Max(ground(-2,-1),ground(2,1))+.12f;
            Box(V(0,b-.45f,0),V(4.45f,.90f,3.2f),stone,true);
            Box(V(-.29f,b+.66f,.15f),V(1.85f,1.32f,1.19f),zinc,true);
            for(int i=0;i<11;i++)Box(V(-1.10f+i*.161f,b+.70f,-.51f),V(.054f,.94f,.21f),iron);
            for(int j=0;j<3;j++){
                var p=V(-.94f+j*.52f,b+1.32f,.14f);
                Log(p,p+Vector3.up*.52f,.055f,iron);
                for(int k=0;k<3;k++)mesh.Stem(p+Vector3.up*(.08f+k*.11f),p+Vector3.up*(.13f+k*.11f),.125f,.083f,plaster,8);
            }
            for(int j=0;j<2;j++){float x=j==0?-2.56f:2.62f;var p=At(x,1.74f);
                Log(p,p+V(j*.55f,3.51f-j*.64f,.17f),.115f,timber,true);
                var arm=p+V(j*.53f,3.13f-j*.64f,.16f);Beam(arm+V(-.78f,0,0),arm+V(.76f,0,0),.12f,.12f,iron);
                var an=arm+V(-.48f,.14f,0);Log(an,an+V(0,.25f,0),.075f,plaster);
                var mid=Vector3.Lerp(an,V(.15f,b+.84f,-.31f),.53f)-Vector3.up*.71f;
                Log(an,mid,.022f,charcoal); Log(mid,V(.15f,b+.84f,-.31f),.020f,charcoal);
            }
            for(int i=0;i<8;i++){float x=-2.56f+i*.62f;
                var foot=At(x,-1.91f);float h=i<4?1.27f-i*.13f:.62f-.06f*(i-4);
                Beam(foot,foot+V(.035f,h,0),.064f,.061f,iron);
                if(i%3==0)Box(foot+Vector3.up*(h*.48f),V(.11f,h,.12f),iron,true);
                if(i<7)Beam(foot+V(0,h*.53f,0),At(x+.62f,-1.91f,h*.46f),.037f,.034f,iron);
            }
            var lid=At(2.53f,-.74f,.16f);Box(lid,V(.64f,.12f,1.14f),zinc,false,Quaternion.Euler(12,21,6));
            for(int i=0;i<7;i++){float x=N(-2.86f,2.75f),z=N(1.98f,3.01f);
                Box(At(x,z,.075f),V(N(.2f,.45f),.18f,N(.12f,.27f)),i%2==0?brick:stone,false,Quaternion.Euler(8,N(2,180),8));}
        }
    }
}