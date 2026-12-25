using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // An entire 27-flight physical staircase rather than stretching the
        // original 15 slabs. Both counts are 3 modulo 4, so the bottom landing,
        // concourse and doorway keep the original horizontal orientation.
        internal int DeepFlights=>WorldLayoutVersion>=RailConsistGeometry.Layout?27:15;
        const float DeepCorner=1.10f;
        float DeepFloor=>.22f-MetroDrop;
        Vector3 DeepStairCorner(float upper,int i)
        {
            int k=i%4;
            return new Vector3(k==0||k==1?-4f:4f,Mathf.Lerp(upper,DeepFloor,i/(float)DeepFlights),k==0||k==3?2f:10f);
        }
        void DeepRun(float upper,int i,out Vector3 a,out Vector3 b)
        {
            a=DeepStairCorner(upper,i);b=DeepStairCorner(upper,i+1);
            Vector3 flat=b-a;flat.y=0;flat.Normalize();
            a+=flat*DeepCorner;b-=flat*DeepCorner;
        }
        static Vector3 DeepLocalToWorld(MetroSurface s,Vector3 p)=>
            s.Center+new Vector3(s.Right.x,0,s.Right.y)*p.x+Vector3.up*p.y+s.Axis*p.z;
        internal Vector3 MetroStairLanding(int id,bool upper)
        {
            PlanMetroSurface();var s=metroSurface[id];return DeepLocalToWorld(s,DeepStairCorner(s.StreetY-s.Landing,upper?0:DeepFlights)+Vector3.up*.07f);
        }
        internal Vector3 MetroLiftLanding(int id,bool upper)
        {
            PlanMetroSurface();var s=metroSurface[id];return DeepLocalToWorld(s,new Vector3(0,(upper?s.StreetY-s.Landing:DeepFloor)+.07f,2.4f));
        }
        internal Vector3[] MetroStairRoute(int id)
        {
            PlanMetroSurface();var s=metroSurface[id];float t=s.StreetY-s.Landing;var pts=new List<Vector3>(Mathf.Max(60,12+3*DeepFlights));
            void W(Vector3 p)=>pts.Add(DeepLocalToWorld(s,p+Vector3.up*.07f));
            pts.Add(s.Street);W(new Vector3(0,t,-3));W(new Vector3(-4,t,-1.7f));W(DeepStairCorner(t,0));
            for(int i=0;i<DeepFlights;i++){DeepRun(t,i,out var a,out var b);W(a);W(b);W(DeepStairCorner(t,i+1));}
            W(new Vector3(9.5f,DeepFloor,2));W(new Vector3(10.3f,DeepFloor,6.65f));W(new Vector3(12f,DeepFloor,14));pts.Add(MetroPlatformSpawn(id));
            return pts.ToArray();
        }

        // Repeated tread nosings, sleepers and balusters are baked per material, not hundreds of GameObjects per station.
        sealed class DeepBoxes
        {
            readonly Transform root;readonly Mesh cube;readonly Dictionary<Material,List<CombineInstance>> batches=new Dictionary<Material,List<CombineInstance>>();
            internal DeepBoxes(Transform parent)
            {
                root=parent;var temp=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube=temp.GetComponent<MeshFilter>().sharedMesh;temp.SetActive(false);UnityEngine.Object.Destroy(temp);
            }
            internal void Add(Vector3 p,Quaternion q,Vector3 size,Material mat)
            {
                if(!batches.TryGetValue(mat,out var batch)){batch=new List<CombineInstance>();batches.Add(mat,batch);}
                batch.Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(p,q,size)});
            }
            internal void Finish()
            {
                foreach(var pair in batches){
                    var child=IndustrialArt.Group(root,"Отделка — "+pair.Key.name,Vector3.zero).gameObject;
                    var m=new Mesh{name="Детали станции"};m.indexFormat=IndexFormat.UInt32;m.CombineMeshes(pair.Value.ToArray(),true,true);m.RecalculateBounds();
                    child.AddComponent<MeshFilter>().sharedMesh=m;child.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
                    child.AddComponent<MetroCollisionMesh>().Shape=m;
                }
            }
        }

        internal Transform MetroPlatformSlab(int id)=>
            activeMetroHalls.TryGetValue(id,out var hall)&&hall ? hall.Find("Платформа") : null;

        Transform BuildContinuousEntrance(Transform holder,Vector3 origin,MetroSurface s)
        {
            string label=MetroStopName(s.Id);
            Transform h=IndustrialArt.Group(holder,"МЕТРО • "+label,s.Center-origin);h.localRotation=Quaternion.Euler(0,s.Yaw,0);
            float top=s.StreetY-s.Landing,bot=DeepFloor;
            var trim=new DeepBoxes(h);
            var limestone=art.Paint("#929486",.73f,0,Stock.Masonry);
            var floor=art.Paint("#656E68",.68f,0,Stock.Masonry);
            var stone=art.Paint("#5E6461",.81f,0,Stock.Masonry);
            var enamel=art.Paint("#355B55",.57f);
            var yellow=art.Paint("#CAAA64",.64f,.08f);
            var iron=art.Paint("#4A524F",.69f);
            void Solid(string n,float x,float y,float z,float w,float ht,float d,Material m)=>art.Box(h,n,new Vector3(x,y,z),new Vector3(w,ht,d),m,true);
            void Rect(string n,float x1,float x2,float z1,float z2,float y,Material m,float depth=.26f)=>
                Solid(n,(x1+x2)*.5f,y-depth*.5f,(z1+z2)*.5f,x2-x1,depth,z2-z1,m);
            void Wall(string n,float x1,float x2,float z1,float z2,float low,float high,Material m)=>
                Solid(n,(x1+x2)*.5f,(low+high)*.5f,(z1+z2)*.5f,x2-x1,high-low,z2-z1,m);
            void V(float x,float y,float z,float w,float ht,float d,Material m)=>trim.Add(new Vector3(x,y,z),Quaternion.identity,new Vector3(w,ht,d),m);
            void Beam(Vector3 a,Vector3 b,float w,float th,Material m)=>trim.Add((a+b)*.5f,Quaternion.LookRotation(b-a,Vector3.up),new Vector3(w,th,(b-a).magnitude+.005f),m);
            void FlightSlab(string n,Vector3 a,Vector3 b,float w,float ht,Material m){
                var rot=Quaternion.LookRotation(b-a,Vector3.up);
                var o=art.Box(h,n,(a+b)*.5f-(rot*Vector3.up)*(ht*.5f),new Vector3(w,ht,(b-a).magnitude+.06f),m,true);
                o.transform.localRotation=rot;
            }

            // Match the retaining walls to the bottom slab beside the lift grille.
            // Ending them at the concourse left daylight between the walls and the pit.
            float pitTop=bot-.86f, wallFoot=pitTop-.10f;
            // Surface pavilion: real cut in terrain, a sheltered street entrance and a clearly visible lift landing.
            Rect("Вестибюль • уровень улицы",-5.35f,5.35f,-5.45f,3.04f,top,floor);
            Rect("Мостик к лифту",-2.82f,2.82f,2.92f,4.43f,top,floor);
            Wall("Ограждение котлована • запад",-5.51f,-5.22f,-4.95f,11.50f,wallFoot,top+3.47f,stone);
            Wall("Ограждение котлована • восток",5.23f,5.52f,-4.95f,11.50f,bot+3.81f,top+3.47f,stone);
            Wall("Нижняя стенка у маршей",5.23f,5.52f,3.8f,11.50f,wallFoot,bot+3.88f,stone);
            Wall("Задняя стенка шахты",-5.4f,5.4f,11.35f,11.65f,wallFoot,top+3.47f,stone);
            Wall("Торец подпорной стены",-5.4f,5.4f,-4.98f,-4.67f,bot-.26f,top-.24f,stone);
            Wall("Боковая створка входа",-5.25f,-2.31f,-4.98f,-4.66f,top,top+3.4f,enamel);
            Wall("Боковая створка входа",2.31f,5.25f,-4.98f,-4.66f,top,top+3.4f,enamel);
            Solid("Козырёк станции",0,top+3.6f,2.96f,11.35f,.34f,17.4f,iron);
            Solid("Фриз • МЕТРО",0,top+3.06f,-5.04f,10.82f,.75f,.36f,enamel);
            IndustrialArt.Sign(h,"М     МЕТРО",new Vector3(0,top+3.07f,-5.26f),.181f,new Color(.89f,.96f,.80f));
            IndustrialArt.Sign(h,label.ToUpperInvariant(),new Vector3(0,top+2.55f,-5.18f),.087f,Color.white);
            // Along the terrace edge leave the west stair and the lift entrance undisturbed.
            Wall("Ограждение галереи",2.82f,5.22f,2.96f,3.065f,top,top+1.00f,iron);
            for(int side=-1;side<=1;side+=2)
                Wall("Барьер у мостика",side*2.83f-.048f,side*2.83f+.048f,3.0f,4.38f,top,top+.95f,iron);

            // 15 distinct flights and full turn landings. Treads are cosmetic above an uninterrupted controller slope.
            for(int i=0;i<=DeepFlights;i++){
                var c=DeepStairCorner(top,i);
                Rect("Межмаршевая площадка "+i,c.x-1.14f,c.x+1.14f,c.z-1.14f,c.z+1.14f,c.y,limestone,.22f);
                if(i==DeepFlights)break;
                DeepRun(top,i,out var a,out var b);
                Vector3 v=b-a,flat=new Vector3(v.x,0,v.z).normalized,side=Vector3.Cross(Vector3.up,flat);
                var orient=Quaternion.LookRotation(flat,Vector3.up);
                FlightSlab("Лестничный марш "+(i+1),a,b,2.18f,.18f,stone);
                const int steps=13;
                float run=Vector3.Distance(new Vector3(a.x,0,a.z),new Vector3(b.x,0,b.z))/steps,drop=(a.y-b.y)/steps;
                for(int j=0;j<steps;j++){
                    var mid=Vector3.Lerp(a,b,(j+.5f)/steps);
                    trim.Add(mid-Vector3.up*.013f,orient,new Vector3(2.15f,drop+.028f,run+.009f),floor);
                    trim.Add(mid+flat*(run*.5f-.031f)+Vector3.up*(drop*.5f+.009f),orient,new Vector3(2.13f,.018f,.053f),j==0||j==steps-1?yellow:limestone);
                }
                for(int k=-1;k<=1;k+=2){
                    Vector3 edge=side*(k*1.065f);
                    Beam(a+edge+Vector3.up*.97f,b+edge+Vector3.up*.97f,.078f,.081f,yellow);
                    Beam(a+edge+Vector3.up*.48f,b+edge+Vector3.up*.48f,.05f,.06f,iron);
                    for(int j=0;j<=4;j++){var p=Vector3.Lerp(a,b,j*.25f)+edge;V(p.x,p.y+.49f,p.z,.062f,.98f,.062f,iron);}
                    // Upright side protections, not an invisible rail spanning a landing corner.
                    var rail=art.Box(h,"Перила марша",(a+b)*.5f+edge+Vector3.up*.49f,new Vector3(.075f,.87f,v.magnitude),iron,true);
                    rail.transform.localRotation=Quaternion.LookRotation(v,Vector3.up);
                    rail.GetComponent<Renderer>().enabled=false;
                }
                if(i%3==1){
                    var p=c+Vector3.up*2.5f;V(p.x,p.y,p.z,.81f,.068f,.18f,art.White);
                    var light=art.Lamp(h,p-Vector3.up*.12f,new Color(.76f,.83f,.72f),8.0f,1.55f);light.shadows=LightShadows.None;
                }
            }
            // The concourse is lateral to the lift, below the same terrain; it opens onto a full platform.
            Rect("Нижний кассовый зал",-5.38f,14.4f,-4.77f,3.83f,bot,floor);
            Rect("Лифтовая площадка",-2.82f,2.82f,3.7f,4.43f,bot,floor);
            Rect("Переход к платформе",5.30f,14.42f,3.70f,7.40f,bot,floor);
            Rect("Плита под шахтой",-5.32f,5.32f,2.9f,11.44f,pitTop,stone,.42f);
            Rect("Свод кассового зала",-5.37f,5.29f,-4.92f,.65f,bot+4.05f,stone,.23f);
            Rect("Свод перехода",5.30f,14.45f,-4.86f,4.81f,bot+4.05f,stone,.23f);
            Wall("Путевая стенка вестибюля",14.29f,14.55f,-4.93f,4.68f,bot-.16f,bot+4.1f,limestone);
            Wall("Торец перехода",5.31f,14.48f,-4.97f,-4.7f,bot-.16f,bot+4.1f,limestone);

            Rect("Платформа",5.70f,15.48f,4.68f,32.83f,bot,floor,.40f);
            Rect("Путевой бетон",13.54f,21.04f,4.67f,32.84f,-MetroDrop,art.Concrete,.42f);
            Rect("Перекрытие станции",5.67f,21.22f,4.63f,32.88f,bot+5.52f,stone,.27f);
            Wall("Путевая стена",20.95f,21.24f,4.73f,32.83f,bot-.45f,bot+5.49f,limestone);
            Wall("Пилонная стена",5.64f,5.92f,7.32f,32.84f,bot-.20f,bot+5.49f,limestone);
            Wall("Южная стенка",5.69f,8.05f,4.52f,4.78f,bot-.20f,bot+5.49f,stone);
            Wall("Фриз над переходом",8.03f,13.62f,4.52f,4.78f,bot+3.68f,bot+5.49f,stone);
            Wall("Северный торец",5.68f,13.56f,32.7f,32.97f,bot-.2f,bot+5.49f,stone);
            for(int j=0;j<2;j++){
                float z=j==0?4.65f:32.80f;
                Wall("Обрамление тоннеля справа",20.46f,21.25f,z-.12f,z+.12f,bot-.4f,bot+5.5f,stone);
                Wall("Лоб портала",13.54f,20.53f,z-.12f,z+.12f,bot+4.29f,bot+5.52f,stone);
            }
            V(15.15f,bot+.024f,18.75f,.39f,.045f,27.92f,yellow);
            for(int st=-1;st<=1;st+=2)V(MetroSide+st*.83f,-MetroDrop+.104f,MetroEnd,.13f,.13f,28.10f,art.Metal);
            for(int j=0;j<32;j++)V(MetroSide,-MetroDrop+.037f,MetroEnd-13.6f+j*.87f,2.56f,.071f,.26f,art.Timber);
            var stationBase=new Vector3(MetroSide,-MetroDrop,MetroEnd);
            Vector3 at=stationBase+new Vector3(-4.54f,.89f,6.45f);
            Solid("Терминал расписания",at.x,at.y,at.z,1.07f,1.29f,.42f,iron);
            V(at.x,at.y+.55f,at.z-.23f,.86f,.24f,.045f,art.Green);
            game.Attach(h,stationBase+new Vector3(-4.54f,1.38f,6.0f),"Схема метро и выбор станции",ActionKind.MetroSchedule,SketchMetro.Prefix+s.Id,variant:s.Id);
            at=stationBase+new Vector3(-2.02f,.86f,3.65f);
            Solid("Стойка посадки",at.x,at.y,at.z,.34f,1.25f,.31f,iron);
            V(at.x,at.y+.45f,at.z-.18f,.25f,.20f,.044f,art.Amber);
            game.Attach(h,stationBase+new Vector3(-2.02f,1.32f,3.25f),"Посадка в поезд",ActionKind.MetroBoard,SketchMetro.Prefix+s.Id,variant:s.Id);
            trim.Finish();
            DressDeepMetroHall(h,s.Id,label,top,bot);
            InstallDeepMetroLift(h,s.Id,new Vector3(0,top,6.0f),bot);
            return h;
        }
    }
}
