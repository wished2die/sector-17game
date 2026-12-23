using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        readonly struct MetroSurface
        {
            internal readonly int Id;
            internal readonly Vector2 GroundPoint,Forward,Right;
            internal readonly Vector2Int Cell;
            internal readonly float Landing,StreetY,Yaw;
            internal Vector3 Axis=>new Vector3(Forward.x,0,Forward.y);
            internal Vector3 Center=>new Vector3(GroundPoint.x,Landing,GroundPoint.y);
            internal Vector3 Entry=>Center-Axis*.75f+Vector3.up*.12f;
            internal Vector3 Street=>Center-Axis*5.25f+Vector3.up*(StreetY-Landing+.10f);
            internal MetroSurface(int stop,Vector2 p,Vector2 forward,float landing,float street)
            {
                Id=stop;GroundPoint=p;Forward=forward;Right=new Vector2(forward.y,-forward.x);
                Cell=SketchUrbanPlan.Cell(p);Landing=landing;StreetY=street;
                Yaw=Mathf.Repeat(Mathf.Atan2(forward.x,forward.y)*Mathf.Rad2Deg,360);
            }
        }

        static readonly float[] MetroPlotRadii={23f,30f,38f,47f,59f,74f,90f,108f,134f,163f,200f,245f,300f,375f,450f};
        static readonly Vector2[] MetroPlotSamples={
            new Vector2(0,0),new Vector2(-2.8f,-2.7f),new Vector2(2.8f,-2.7f),
            new Vector2(-2.8f,2.4f),new Vector2(2.8f,2.4f),new Vector2(0,2.5f),
            new Vector2(0,-5.7f),new Vector2(-1.6f,-5.4f),new Vector2(1.6f,-5.4f),
            new Vector2(-2.2f,6.6f),new Vector2(2.2f,6.6f),new Vector2(-2.2f,12.4f),new Vector2(2.2f,12.4f),new Vector2(0,16.9f),new Vector2(-5.4f,-4.4f),new Vector2(5.4f,-4.4f),new Vector2(-5.4f,10.8f),new Vector2(5.4f,10.8f)
        };
        readonly Dictionary<int,MetroSurface> metroSurface=new Dictionary<int,MetroSurface>();
        readonly Dictionary<Vector2Int,List<MetroSurface>> metroByChunk=new Dictionary<Vector2Int,List<MetroSurface>>();
        bool metroSurfaceReady;

        internal bool TryMetroEntry(int stopIndex,out Vector3 position)
        {
            PlanMetroSurface();
            if(metroSurface.TryGetValue(stopIndex,out var station)){position=MetroWalkable?station.Street:station.Entry;return true;}
            position=default;return false;
        }
        internal bool HasMetroEntry(int stopIndex)=>TryMetroEntry(stopIndex,out _);
        internal Vector3 MetroEntry(int stopIndex)=>TryMetroEntry(stopIndex,out var p)?p:default;
        internal Vector3 MetroStreetApproach(int stopIndex)
        {
            PlanMetroSurface();
            return metroSurface.TryGetValue(stopIndex,out var station)?station.Street:default;
        }
        internal Vector3 MetroEntryForward(int stopIndex)
        {
            PlanMetroSurface();
            return metroSurface.TryGetValue(stopIndex,out var station)?-station.Axis:Vector3.forward;
        }
        internal float MetroExitYaw(int stopIndex)
        {
            PlanMetroSurface();
            return metroSurface.TryGetValue(stopIndex,out var station)?Mathf.Repeat(station.Yaw+180,360):0;
        }

        bool MetroEntranceReserved(Vector2 p,float margin=0)
        {
            PlanMetroSurface();
            foreach(var station in metroSurface.Values){
                var delta=p-station.GroundPoint;
                if(delta.sqrMagnitude>(25+margin)*(25+margin))continue;
                float z=Vector2.Dot(delta,station.Forward);
                if(z>-6.7f-margin && z<(MetroWalkable?12.4f:3.4f)+margin && Mathf.Abs(Vector2.Dot(delta,station.Right))<(MetroWalkable?5.85f:3.35f)+margin)return true;
            }
            return false;
        }

        void PlanMetroSurface()
        {
            if(metroSurfaceReady)return;
            metroSurfaceReady=true;
            if(!MetroAvailable)return;
            foreach(int id in SketchMetro.Placement(WorldLayoutVersion)){
                bool extra=id==SketchMetro.DepotStop || id==SketchMetro.RidgeStop;
                Vector2 center;Vector2Int cell;
                if(extra){center=Sketch.PrototypeAnchor(id==SketchMetro.DepotStop?1:4);cell=SketchUrbanPlan.Cell(center);}
                else {cell=Sites.Points[id].Cell;center=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);}
                uint draw=WorldLayout.Hash(seed,cell.x,cell.y,94251+id);
                bool chose=false;
                foreach(float radius in MetroPlotRadii){
                    if(WorldLayoutVersion>=4 && (extra || id==SketchMetro.LabStop) && radius<52f)continue;
                    float best=float.PositiveInfinity;
                    MetroSurface chosen=default;
                    for(int i=0;i<24;i++){
                        float radians=(i+(draw%24))*Mathf.PI/12;
                        Vector2 p=center+new Vector2(Mathf.Sin(radians),Mathf.Cos(radians))*radius;
                        // The entrance faces the settlement, not away toward the woods.
                        var f=(p-center).normalized;
                        if(!MetroPlotFits(p,f,out var y,out var roadY,out float score))continue;
                        if(score>=best)continue;
                        best=score;chosen=new MetroSurface(id,p,f,y,roadY);
                    }
                    if(float.IsPositiveInfinity(best))continue;
                    metroSurface.Add(id,chosen);
                    if(!metroByChunk.TryGetValue(chosen.Cell,out var list)){list=new List<MetroSurface>();metroByChunk.Add(chosen.Cell,list);}
                    list.Add(chosen);chose=true;break;
                }

                if(!chose && WorldBounds.Enabled(WorldLayoutVersion)){
                    // A boundary is not permission to remove a stop. Survey a wider district
                    // for a dry station plot, with adequate space for the actual rail approaches.
                    for(int ring=480;ring<=2400 && !chose;ring+=120){
                        float best=float.PositiveInfinity;MetroSurface chosen=default;
                        for(int i=0;i<48;i++){
                            float a=(i+(draw%48))*Mathf.PI/24;
                            Vector2 p=center+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*ring;
                            var forward=(p-center).normalized;
                            if(!MetroPlotFits(p,forward,out float y,out float street,out float score) || score>=best)continue;
                            best=score;chosen=new MetroSurface(id,p,forward,y,street);
                        }
                        if(float.IsPositiveInfinity(best))continue;
                        metroSurface.Add(id,chosen);
                        if(!metroByChunk.TryGetValue(chosen.Cell,out var list)){list=new List<MetroSurface>();metroByChunk.Add(chosen.Cell,list);}
                        list.Add(chosen);chose=true;
                    }
                    if(!chose)throw new System.InvalidOperationException("V5: no accessible metro station for site "+id);
                }

                if(!chose)Debug.LogWarning("Metro: no safe exterior for station "+MetroStopName(id));
            }
        }

        bool MetroPlotFits(Vector2 p,Vector2 axis,out float landing,out float street,out float score)
        {
            landing=street=score=0;
            // The longest approach control point is under 180 m from the ground plot.
            if(WorldBounds.Enabled(WorldLayoutVersion) && !WorldBounds.Contains(p,240))return false;
            if(MetroEntranceReserved(p,7))return false;
            var right=new Vector2(axis.y,-axis.x);
            float maxFloor=float.NegativeInfinity,minFloor=float.PositiveInfinity;
            foreach(var sample in MetroPlotSamples){
                Vector2 v=p+right*sample.x+axis*sample.y;
                Sketch.Sample(v,out float water,out float road,out float rail);
                if(water>-4.5f || rail>-4f || road>-1.2f || SketchOccupied(v) || (UrbanPlan?.Footprint(v,1.4f)??false))return false;
                if(UrbanPlan!=null){UrbanPlan.Paving(v,out float asphalt,out _);if(asphalt>-.7f)return false;}
                float h=Ground(v.x,v.y);
                if(h<SketchRegion.WaterLevel+.64f)return false;
                if(sample.y>-5&&sample.y<4){maxFloor=Mathf.Max(maxFloor,h);minFloor=Mathf.Min(minFloor,h);}
            }
            Vector2 pavement=p-axis*5.25f;
            street=Ground(pavement.x,pavement.y);
            landing=maxFloor+.18f;
            if(maxFloor-minFloor>1.55f || landing-street>1.38f || street-landing>.82f)return false;
            // Keep the lift or stairs next to an open road/forecourt, but not on an asphalt lane.
            Sketch.Sample(pavement,out _,out float lane,out _);
            score=Mathf.Abs(landing-street)*.67f+(maxFloor-minFloor)*.57f+(lane>-14f?0:.26f);
            return true;
        }

        void BuildMetroEntrances(Transform holder,Vector2Int cell,Vector3 origin)
        {
            PlanMetroSurface();
            if(!metroByChunk.TryGetValue(cell,out var stations))return;
            foreach(var stop in stations){
                if(MetroWalkable)continue; // Streamed by RefreshMetroTube for walkers and passing trains.
                var node=IndustrialArt.Group(holder,"Метро · "+MetroStopName(stop.Id),stop.Center-origin);
                node.localRotation=Quaternion.Euler(0,stop.Yaw,0);
                var tile=art.Paint("#56625B");
                var steel=art.Paint("#586A66");
                const float end=-5.25f,lip=-2.48f;
                float bottom=stop.StreetY-stop.Landing-.025f;
                var baseA=new Vector3(0,bottom,end-.12f);
                var baseB=new Vector3(0,0,lip+.14f);
                var slope=baseB-baseA;
                var ramp=art.Box(node,"Непрерывный спуск",.5f*(baseA+baseB)-Vector3.up*.075f,new Vector3(3.13f,.15f,slope.magnitude),art.Concrete,true);
                ramp.transform.localRotation=Quaternion.LookRotation(slope,Vector3.up);
                for(int s=-1;s<=1;s+=2){
                    for(int i=1;i<=5;i++){
                        Vector3 p=Vector3.Lerp(baseA,baseB,i/6f);
                        art.Box(node,"Край ступени",p+new Vector3(s*1.25f,.044f,.06f),new Vector3(.49f,.095f,.30f),art.Concrete);
                    }
                    var foot=Vector3.Lerp(baseA,baseB,.07f)+new Vector3(s*1.51f,.63f,0);
                    var head=baseB+new Vector3(s*1.51f,.66f,0);
                    art.Pipe(node,foot,head,.089f,steel);
                    art.Pipe(node,foot,foot-Vector3.up*.61f,.07f,steel);
                    art.Pipe(node,head,head-Vector3.up*.63f,.07f,steel);
                }

                art.Box(node,"Фундамент входа",new Vector3(0,-.54f,0),new Vector3(5.71f,1.08f,5.1f),art.Concrete,true);
                art.Box(node,"Мозаичный пол",new Vector3(0,.015f,0),new Vector3(5.60f,.030f,5.0f),tile);
                art.Box(node,"Тыльная стена",new Vector3(0,1.44f,2.36f),new Vector3(5.52f,2.89f,.24f),art.Concrete,true);
                for(int s=-1;s<=1;s+=2){
                    art.Box(node,"Плиточный цоколь",new Vector3(s*2.7f,.63f,0),new Vector3(.24f,1.26f,4.90f),tile,true);
                    art.Box(node,"Полоса остекления",new Vector3(s*2.70f,1.81f,0),new Vector3(.10f,1.09f,4.80f),steel,true);
                    art.Box(node,"Угловая стойка",new Vector3(s*2.48f,1.38f,-2.34f),new Vector3(.48f,2.76f,.30f),art.Concrete,true);
                    for(int i=-2;i<=2;i++)
                        art.Box(node,"Рама",new Vector3(s*2.66f,1.82f,i*.84f),new Vector3(.15f,1.17f,.11f),art.Beam);
                }
                art.Box(node,"Крыша",new Vector3(0,2.93f,-.062f),new Vector3(5.92f,.26f,5.55f),art.Beam,true);
                art.Box(node,"Портал • фриз",new Vector3(0,2.56f,-2.55f),new Vector3(5.48f,.42f,.29f),art.Paint("#344F48"));
                IndustrialArt.Sign(node,"МЕТРО",new Vector3(0,2.58f,-2.73f),.174f,new Color(.87f,.95f,.84f));
                IndustrialArt.Sign(node,MetroStopName(stop.Id).ToUpperInvariant(),new Vector3(0,2.13f,-2.57f),.066f,new Color(.86f,.91f,.80f));
                art.Portal(node,new Vector3(0,.06f,1.75f),art.Green);
                var shutter=art.Box(node,"Дверь в метро",new Vector3(0,1.15f,1.86f),new Vector3(1.67f,2.24f,.20f),art.Metal,true);
                game.Attach(node,new Vector3(0,1.25f,1.58f),"Спуститься на станцию",ActionKind.MetroEntrance,SketchMetro.Prefix+stop.Id,"","",stop.Id,shutter.GetComponent<Collider>());
                art.Box(node,"Габаритный знак",new Vector3(-2.08f,2.15f,-2.62f),new Vector3(.43f,.43f,.12f),art.Amber);
                IndustrialArt.Sign(node,"М",new Vector3(-2.08f,2.14f,-2.70f),.206f,Color.black);
                art.Lamp(node,new Vector3(0,2.61f,-.95f),new Color(.72f,.91f,.81f),6.8f,1.65f);
            }
        }
    }

    internal static class MetroStationArt
    {
        internal static void BuildStation(IndustrialArt art,Transform parent,string label)
        {
            Material walls=art.Paint("#777D70",.64f), band=art.Paint("#42655F",.55f), floor=art.Paint("#545B53",.77f,0,Stock.Masonry);
            Material pale=art.Paint("#B0AF92",.56f), beam=art.Paint("#363D3B",.73f);
            void Box(string name,Vector3 pos,Vector3 size,Material mat,bool solid=false)=>art.Box(parent,name,pos,size,mat,solid);
            Box("Платформа • бетон",new Vector3(0,-.18f,0),new Vector3(9.24f,.36f,18.16f),floor,true);
            Box("Станционный свод",new Vector3(0,3.54f,0),new Vector3(9.65f,.26f,18.2f),art.Concrete,true);
            Box("Стена зала",new Vector3(-4.61f,1.71f,0),new Vector3(.24f,3.46f,18.05f),walls,true);
            Box("Заглушка перехода",new Vector3(0,1.71f,8.96f),new Vector3(9.18f,3.46f,.24f),walls,true);
            Box("Правый простенок",new Vector3(4.62f,1.69f,-4.38f),new Vector3(.24f,3.43f,9.3f),walls,true);
            Box("Перемычка над путём",new Vector3(4.64f,3.04f,4.59f),new Vector3(.33f,.71f,9.1f),beam);
            Box("Дальний торец пути",new Vector3(6.58f,1.37f,9.6f),new Vector3(4.5f,4.8f,.3f),walls,true);
            Box("Стена тоннеля",new Vector3(8.67f,1.06f,5.17f),new Vector3(.36f,4.19f,9.06f),beam,true);
            Box("Свод тоннеля",new Vector3(6.44f,3.32f,5.18f),new Vector3(4.57f,.34f,9.01f),beam,true);
            Box("Балласт",new Vector3(6.55f,-1.03f,5.03f),new Vector3(4.26f,.26f,9.13f),art.Beam,true);
            for(int i=0;i<18;i++)
                Box("Шпала",new Vector3(6.3f,-.871f,.90f+i*.49f),new Vector3(1.91f,.16f,.18f),art.Timber);
            for(int i=-1;i<=1;i+=2)
                Box("Рабочий рельс",new Vector3(6.3f+i*.63f,-.746f,5.03f),new Vector3(.093f,.122f,8.95f),art.Metal);
            Box("Тактильная кромка",new Vector3(4.29f,.015f,4.65f),new Vector3(.53f,.026f,8.6f),art.Amber);
            for(int i=0;i<19;i++)
                Box("Рельеф тактильной полосы",new Vector3(4.29f,.032f,.53f+i*.45f),new Vector3(.38f,.019f,.062f),beam);
            // Platform gate stays closed outside the scripted boarding interaction.
            foreach(float z in new[]{1.88f,7.23f}){
                Box("Поручень платформы",new Vector3(4.48f,.91f,z),new Vector3(.09f,.14f,2.72f),art.Metal,true);
                Box("Защитный цоколь",new Vector3(4.51f,.39f,z),new Vector3(.16f,.78f,2.73f),band,true);
            }
            var barrier=IndustrialArt.Group(parent,"Коллизия решётки платформы",new Vector3(4.56f,.56f,4.56f));
            barrier.gameObject.layer=8;
            barrier.gameObject.AddComponent<BoxCollider>().size=new Vector3(.09f,1.12f,2.68f);
            for(int i=0;i<13;i++)
                Box("Балясина у вагона",new Vector3(4.56f,.54f,3.30f+i*.21f),new Vector3(.064f,1.08f,.055f),art.Metal);
            Box("Горизонтальный поручень",new Vector3(4.54f,1.13f,4.56f),new Vector3(.10f,.075f,2.75f),art.Metal);

            for(int i=-4;i<=4;i++){
                float z=i*1.91f;
                Box("Полоса эмали",new Vector3(-4.48f,.97f,z),new Vector3(.042f,.67f,1.86f),band);
                Box("Вставка керамической плитки",new Vector3(-4.47f,1.38f,z),new Vector3(.048f,.102f,1.83f),pale);
                for(int s=-1;s<=1;s+=2)
                    Box("Продольный шов",new Vector3(s*1.60f,.003f,z),new Vector3(.065f,.012f,1.84f),beam);
            }
            foreach(float z in new[]{-6.4f,-2.20f,2.0f,6.20f}){
                Box("Поперечина свода",new Vector3(0,3.28f,z),new Vector3(9.12f,.25f,.34f),beam);
                Box("Потолочный рассеиватель",new Vector3(0,3.105f,z),new Vector3(3.06f,.096f,.185f),art.White);
                art.Lamp(parent,new Vector3(0,2.94f,z),new Color(.72f,.85f,.81f),6.4f,1.35f);
            }
            foreach(float z in new[]{-.48f,5.82f}){
                Box("Скамья",new Vector3(-3.78f,.48f,z),new Vector3(.65f,.12f,2.05f),art.Timber,true);
                for(int s=-1;s<=1;s+=2)
                    Box("Опора скамьи",new Vector3(-3.78f,.22f,z+s*.82f),new Vector3(.43f,.44f,.14f),beam);
                Box("Спинка",new Vector3(-4.05f,.83f,z),new Vector3(.12f,.38f,2.05f),art.Timber);
            }
            Box("Указатель линии",new Vector3(0,2.69f,8.78f),new Vector3(6.75f,.61f,.16f),band);
            IndustrialArt.Sign(parent,label.ToUpperInvariant(),new Vector3(0,2.71f,8.67f),.12f,new Color(.88f,.95f,.87f));
            IndustrialArt.Sign(parent,"ЗОНА   /   ПОДЗЕМНАЯ ЛИНИЯ",new Vector3(0,2.16f,8.80f),.075f,new Color(.87f,.87f,.71f));

            // Three anchors are shared with the production travel controller; panels sit behind their ray targets.
            Box("Пульт маршрутов",new Vector3(2.25f,.69f,1.98f),new Vector3(1.19f,1.38f,.51f),band,true);
            Box("Экран маршрутов",new Vector3(2.25f,1.29f,1.714f),new Vector3(.94f,.31f,.04f),art.Green);
            IndustrialArt.Sign(parent,"СТАНЦИИ",new Vector3(2.25f,1.31f,1.68f),.057f,new Color(.12f,.25f,.20f));
            Box("Стойка посадки",new Vector3(3.63f,.67f,5.09f),new Vector3(.42f,1.33f,.34f),art.Metal,true);
            Box("Метка посадки",new Vector3(3.63f,1.05f,4.91f),new Vector3(.31f,.24f,.04f),art.Amber);
            Box("Панель у лестницы",new Vector3(-2.35f,1.17f,-3.69f),new Vector3(.83f,1.72f,.27f),band,true);
            Box("Разрешение прохода",new Vector3(-2.35f,1.37f,-3.85f),new Vector3(.45f,.13f,.035f),art.Green);
            IndustrialArt.Sign(parent,"ВЫХОД",new Vector3(-2.35f,2.18f,-3.91f),.104f,new Color(.77f,.92f,.76f));

            // Accessible staircase behind the hall. It rises away from the ticket hall and has a real floor.
            Box("Задний торец",new Vector3(1.74f,1.71f,-8.99f),new Vector3(5.71f,3.49f,.26f),walls,true);
            Box("Простенок лестничного блока",new Vector3(-4.27f,1.61f,-8.99f),new Vector3(.71f,3.2f,.26f),walls,true);
            for(int i=0;i<9;i++){
                float z=-7.20f-i*.39f, h=(i+1)*.172f;
                Box("Ступень",new Vector3(-2.51f,.5f*h,z),new Vector3(2.80f,h,.41f),pale,true);
            }
            for(int s=-1;s<=1;s+=2){
                float x=-2.51f+s*1.46f;
                Box("Борт лестницы",new Vector3(x,1.52f,-8.87f),new Vector3(.18f,3.21f,3.76f),walls,true);
                art.Pipe(parent,new Vector3(x,.79f,-7.01f),new Vector3(x,2.29f,-10.51f),.079f,art.Amber);
            }
            Box("Последняя площадка",new Vector3(-2.51f,1.46f,-10.88f),new Vector3(2.83f,.18f,.46f),art.Concrete,true);
            Box("Ворота лестницы",new Vector3(-2.51f,2.50f,-11.08f),new Vector3(2.82f,2.1f,.19f),beam,true);
            Box("Плафон на лестнице",new Vector3(-2.51f,3.72f,-9.60f),new Vector3(1.12f,.12f,.25f),art.White);
            art.Lamp(parent,new Vector3(-2.51f,3.51f,-9.6f),new Color(.72f,.85f,.81f),5.4f,1.65f);
        }

    }
}
