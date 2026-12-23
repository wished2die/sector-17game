using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One streamed parcel per addition. The main city's streets and the staffed SCP research
    // building are existing destinations, not prefabs to clone on top of them.
    internal sealed partial class ZoneWorld
    {
        Dictionary<Vector2Int,int> prototypeParcels;
        Dictionary<Vector2Int,int> PrototypeParcels {
            get {
                if(prototypeParcels!=null)return prototypeParcels;
                var cells=new Dictionary<Vector2Int,int>(4);
                for(int i=1;i<=4;i++)cells.Add(SketchUrbanPlan.Cell(Sketch.PrototypeAnchor(i)),i);
                return prototypeParcels=cells;
            }
        }

        bool PrototypeParcelReserved(Vector2 p)
        {
            // Reserve the entire 48 m tile for these authored spaces, including their gates:
            // a scatter tree, wilderness ruin or a random annex must not plug an entrance.
            return PrototypeParcels.TryGetValue(SketchUrbanPlan.Cell(p),out var id) && id!=2;
        }

        void InitPrototypePads()
        {
            // Only the warehouse yard and the footprint of the weather shelter need level ground.
            // Neither the forest floor nor the mountain outside the small footing is flattened.
            void Footing(int index,float inner,float outer) {
                var p=Sketch.PrototypeAnchor(index);
                var cell=SketchUrbanPlan.Cell(p);
                var pad=new ReliefPad{Center=p,Height=Mathf.Max(Sketch.Surface(p,0,0),SketchRegion.WaterLevel+2.6f),Inner=inner,Outer=outer};
                int reach=Mathf.CeilToInt(outer/Size);
                for(int dx=-reach;dx<=reach;dx++)for(int dz=-reach;dz<=reach;dz++){
                    var k=cell+new Vector2Int(dx,dz);
                    if(!reliefPads.TryGetValue(k,out var list))reliefPads.Add(k,list=new List<ReliefPad>());
                    list.Add(pad);
                }
            }
            Footing(1,20.2f,33);Footing(4,9.5f,22);
        }

        static Vector3 ProtoV(float x,float y,float z)=>new Vector3(x,y,z);

        void BuildPrototypeParcel(Transform chunk,Vector2Int cell,Vector3 origin)
        {
            if(!PrototypeParcels.TryGetValue(cell,out int id))return;
            var anchor=Sketch.PrototypeAnchor(id);
            var position=new Vector3(anchor.x,Height(anchor.x,anchor.y),anchor.y)-origin;
            string name=id==1?"rt_proto_depot":id==2?"Лабораторный фильтропост":id==3?"rt_proto_forest":"rt_proto_ridge";
            var root=IndustrialArt.Group(chunk,name,position);
            float LocalY(float x,float z)=>Height(anchor.x+x,anchor.y+z)-position.y;
            int localSeed=unchecked((int)WorldLayout.Hash(seed,cell.x,cell.y,94251+id));
            switch(id){
                case 1:
                    // Reuse walk-in Radtown storage halls, loading ramp, checkpoint and actual
                    // persistent house crates. Its entrance lane is open on the southern edge.
                    RadtownComplexGenerator.Build(root,RadtownComplexKind.Military,localSeed,new Vector2(38,38),
                        p=>LocalY(p.x,p.y),(parent,pos,key,salt)=>game.PlaceHouseCrate(parent,pos,key,salt));
                    var desk=IndustrialArt.Group(root,"Номер грузового двора",ProtoV(-10,LocalY(-10,-19.2f),-19.2f));
                    ProtoBoard(desk,"ЗАПАДНЫЙ СКЛАД","ПРИЁМКА ГРУЗОВ  /  ВОРОТА 01",4.8f);
                    break;
                case 2: BuildPrototypeLabSign(root);break;
                case 3: BuildPrototypeForest(root,cell,LocalY);break;
                case 4: BuildPrototypeRidge(root,cell,localSeed,LocalY);break;
            }
        }

        void ProtoBoard(Transform parent,string title,string sub,float width)
        {
            for(int side=-1;side<=1;side+=2)
                art.Box(parent,"Опора щита",ProtoV(side*(width*.38f),.97f,0),ProtoV(.11f,2f,.15f),art.Metal,true);
            art.Box(parent,"Эмалированный щит",ProtoV(0,1.8f,0),ProtoV(width,.89f,.10f),art.Paint("#29443F"),true);
            art.Box(parent,"Разделительная полоса",ProtoV(0,1.75f,-.062f),ProtoV(width-.18f,.035f,.023f),art.Amber);
            IndustrialArt.Sign(parent,title,ProtoV(0,1.99f,-.077f),.114f,new Color(.94f,.93f,.77f));
            IndustrialArt.Sign(parent,sub,ProtoV(0,1.57f,-.077f),.068f,new Color(.81f,.81f,.69f));
        }

        void BuildPrototypeLabSign(Transform root)
        {
            // The original ResearchBlock owns both side wings, gate, road, locks and its
            // B1/B2/B3 links. Add a sign facing the access road, and equipment in the western
            // service strip (between the wall at -13.1 and the original fence at -19).
            var board=IndustrialArt.Group(root,"Название исследовательского участка",ProtoV(-12.2f,0,-22.30f));
            ProtoBoard(board,"ЛАБОРАТОРИИ SCP","КОРПУС СОДЕРЖАНИЯ  /  ВХОД ЧЕРЕЗ КПП",5);
            var baseMark=IndustrialArt.Group(root,"Станция отбора воздуха",ProtoV(-16.15f,0,3.8f));
            art.Box(baseMark,"Поддон",ProtoV(0,.11f,0),ProtoV(2.6f,.22f,4.35f),art.Concrete,true);
            for(int j=-1;j<=1;j++){
                art.Facet(baseMark,"Кассета фильтра",ProtoV(0,1.1f,j*1.35f),ProtoV(1.13f,1.9f,1.1f),art.Metal,true);
                art.Pipe(baseMark,ProtoV(0,2,j*1.35f),ProtoV(0,2.7f,j*1.35f),.18f,art.Amber);
            }
            art.Pipe(baseMark,ProtoV(0,2.7f,-1.35f),ProtoV(0,2.7f,1.35f),.23f,art.Metal);
            art.Pipe(baseMark,ProtoV(0,2.7f,1.35f),ProtoV(3.12f,2.7f,1.35f),.23f,art.Metal);
        }

        // Real fence pieces follow the slope; their physical barrier exactly follows each
        // straight section. The chain is open, leaving a 5.6 m gap at the south approach.
        void BuildPrototypeForest(Transform root,Vector2Int cell,System.Func<float,float,float> ground)
        {
            var fence=new[]{new Vector2(-2.8f,-15),new Vector2(-11,-15),new Vector2(-17,-9),
                new Vector2(-19,0),new Vector2(-17,10),new Vector2(-10,16),new Vector2(0,18),
                new Vector2(10,16),new Vector2(17,10),new Vector2(19,1),new Vector2(17,-9),
                new Vector2(10,-15),new Vector2(2.8f,-15)};
            var posts=new List<Vector3>(48);
            Vector3 Surface(Vector2 q)=>ProtoV(q.x,ground(q.x,q.y),q.y);
            posts.Add(Surface(fence[0]));
            for(int i=1;i<fence.Length;i++){
                var a=fence[i-1];var b=fence[i];int n=Mathf.CeilToInt(Vector2.Distance(a,b)/4.2f);
                for(int j=1;j<=n;j++)posts.Add(Surface(Vector2.Lerp(a,b,(float)j/n)));
            }
            var wire=art.Paint("#76786D",.75f);
            for(int i=0;i<posts.Count;i++){
                Vector3 p=posts[i];
                art.Box(root,"Стойка кордона",p+Vector3.up*1.03f,ProtoV(.14f,2.38f,.14f),art.Metal,true);
                if(i==0)continue;
                Vector3 a=posts[i-1],run=p-a;var flat=new Vector2(run.x,run.z);
                for(int j=0;j<3;j++)
                    art.Pipe(root,a+Vector3.up*(.44f+.77f*j),p+Vector3.up*(.44f+.77f*j),j==2?.068f:.037f,wire);
                // No invisible wall across the entrance, just the visible runs of fencing.
                var barrier=IndustrialArt.Group(root,"Панель ограды",.5f*(p+a));
                barrier.localRotation=Quaternion.LookRotation(new Vector3(flat.x,0,flat.y),Vector3.up);
                float rise=Mathf.Abs(run.y);
                FenceBlocker(barrier,Vector3.up*.99f,ProtoV(.105f,1.98f+rise,flat.magnitude));
            }
            var xy=new[]{new Vector2(-12,8),new Vector2(-14,1),new Vector2(-10,-4),new Vector2(-8,12),
                new Vector2(-5,5),new Vector2(-3,13),new Vector2(3,10),new Vector2(6,5),
                new Vector2(9,11),new Vector2(12,4),new Vector2(14,-2),new Vector2(9,-5)};
            for(int i=0;i<xy.Length;i++){
                string key=TreeKey(cell,"proto-cordon",i);if(game.Harvested(key))continue;
                var q=xy[i];uint hash=WorldLayout.Hash(seed,cell.x,cell.y,6153+i);
                var tree=art.Woodland(root,Surface(q)-Vector3.up*.055f,.75f+(hash%38)*.01f,(int)(hash%360),i%4,true);
                tree.GetComponent<FellableTree>().Key=key;
            }
            // A clearing down the middle gives an actual line of sight from the entrance to
            // three field sensors. None are new hostiles or quest blockers.
            for(int i=0;i<3;i++){
                var q=new Vector2(i==0?-4.3f:i==1?3.7f:.8f,i==0?-5.1f:i==1?-3.8f:1.9f);
                var rig=IndustrialArt.Group(root,"Пробоотборник "+(i+1),Surface(q));
                for(int j=0;j<3;j++){
                    var foot=Quaternion.Euler(0,120*j,0)*Vector3.forward*.66f;
                    art.Pipe(rig,foot,Vector3.up*1.53f,.084f,art.Metal,true);
                }
                art.Box(rig,"Датчик",Vector3.up*1.58f,ProtoV(.63f,.35f,.48f),art.Beam,true);
                art.Box(rig,"Индикатор",ProtoV(0,1.6f,-.245f),ProtoV(.26f,.073f,.018f),art.Green);
            }
            var plaque=IndustrialArt.Group(root,"У входа в лес",Surface(new Vector2(6.7f,-16.5f)));
            ProtoBoard(plaque,"ЛЕСНОЙ КОРДОН","ЭКОЛОГИЧЕСКОЕ НАБЛЮДЕНИЕ",4.4f);
        }

        void BuildPrototypeRidge(Transform root,Vector2Int cell,int localSeed,System.Func<float,float,float> ground)
        {
            // Open-front station: a weather shelter and its outdoor survey mast, not a closed
            // facade. A player walks in from the south at ground level, between the two piers.
            var deck=IndustrialArt.Group(root,"Укрытие наблюдателей",ProtoV(0,0,1.6f));
            art.Box(deck,"Плита",ProtoV(0,.025f,0),ProtoV(8.7f,.17f,5.75f),art.Concrete,true);
            var skin=art.Paint("#657875",.81f,0,Stock.Enamel);
            for(int side=-1;side<=1;side+=2){
                art.Box(deck,"Торцевая стенка",ProtoV(side*4.15f,1.16f,.48f),ProtoV(.21f,2.32f,4.02f),skin,true);
                art.Box(deck,"Опора козырька",ProtoV(side*4.15f,1.38f,-2.62f),ProtoV(.15f,2.75f,.15f),art.Metal,true);
            }
            art.Box(deck,"Задняя стенка",ProtoV(0,1.22f,2.53f),ProtoV(8.4f,2.44f,.20f),skin,true);
            art.Box(deck,"Навес",ProtoV(0,2.9f,-.1f),ProtoV(9,.20f,6.12f),art.Beam,true)
                .transform.localRotation=Quaternion.Euler(3,0,0);
            art.Bench(deck,ProtoV(-2.3f,.12f,1.52f));
            game.PlaceHouseCrate(deck,ProtoV(2.62f,.12f,1.24f),"prototype-v4/ridge/"+cell.x+"_"+cell.y,localSeed,173);
            IndustrialArt.Sign(deck,"МЕТЕОПОСТ   /   04",ProtoV(0,1.8f,2.415f),.148f,new Color(.91f,.89f,.68f));
            var mast=IndustrialArt.Group(root,"Триангуляционная вышка",ProtoV(6.65f,0,5.4f));
            Tower(mast,8.35f);
            art.Pipe(mast,Vector3.up*8.28f,Vector3.up*10.15f,.085f,art.Metal);
            var wind=IndustrialArt.Group(mast,"Флюгер",Vector3.up*9.67f);
            wind.localRotation=Quaternion.Euler(0,(int)((uint)localSeed%360),0);
            art.Pipe(wind,Vector3.back*.86f,Vector3.forward*1.13f,.065f,art.Metal);
            var vane=art.Box(wind,"Хвост флюгера",ProtoV(0,0,.79f),ProtoV(.045f,.45f,.68f),art.Amber);
            vane.transform.localRotation=Quaternion.Euler(-14,0,0);
            var board=IndustrialArt.Group(root,"Указатель к посту",ProtoV(-4.3f,ground(-4.3f,-11.2f),-11.2f));
            ProtoBoard(board,"ГОРНЫЙ ПОСТ","УКРЫТИЕ И МЕТЕОСТАНЦИЯ",4.1f);
        }
    }
}
