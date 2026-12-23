using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Sector17
{
    internal sealed class DungeonLayout
    {
        internal const float Stride=12f;
        internal readonly struct Room
        {
            internal readonly Vector2Int Cell;
            internal readonly float HalfWidth,HalfDepth;
            internal readonly int Depth,Style;
            internal Vector3 Position=>new Vector3(Cell.x*Stride,0,Cell.y*Stride);
            internal Room(Vector2Int cell,int depth,float width,float length,int style)
            {Cell=cell;Depth=depth;HalfWidth=width;HalfDepth=length;Style=style;}
        }
        internal readonly struct Link
        {
            internal readonly int A,B;
            internal readonly bool Door;
            internal Link(int a,int b,bool door){A=a;B=b;Door=door;}
        }
        internal readonly List<Room> Rooms=new List<Room>();
        internal readonly List<Link> Links=new List<Link>();
        internal readonly int Goal,Theme;
        internal static readonly Vector2Int[] Directions={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};

        internal DungeonLayout(int seed,int theme)
        {
            Theme=Mathf.Clamp(theme,0,2);
            var rng=new Rng(seed);
            var built=new Dictionary<Vector2Int,int>();
            var degree=new List<int>();
            var cells=new List<Vector2Int>();
            int AddRoom(Vector2Int p,int parent){
                int i=cells.Count;
                cells.Add(p); built.Add(p,i); degree.Add(0);
                if(parent>=0)Connect(parent,i,rng.Next(3)==0);
                return i;
            }
            void Connect(int a,int b,bool door){
                Links.Add(new Link(a,b,door));degree[a]++;degree[b]++;
            }
            var exitBack=new Vector2Int(0,-1);
            bool CanBuild(Vector2Int p)=>Mathf.Abs(p.x)<=3 && p.y>=-2 && p.y<=6 && p!=exitBack && !built.ContainsKey(p);
            AddRoom(Vector2Int.zero,-1);
            int head=AddRoom(Vector2Int.up,0);
            int total=Theme==2?rng.Next(8,12):rng.Next(12,17);
            int spine=Theme==2?rng.Next(4,6):rng.Next(5,8);
            for(int i=2;i<spine;i++){
                var steps=(Vector2Int[])Directions.Clone();
                WorldLayout.Shuffle(steps,rng);
                if(i==2 && (seed&1)==0){var n=System.Array.IndexOf(steps,Vector2Int.up);var t=steps[0];steps[0]=steps[n];steps[n]=t;}
                foreach(var d in steps)if(CanBuild(cells[head]+d)){head=AddRoom(cells[head]+d,head);break;}
            }
            // Grow branches from the spine and then expand their tips. A bounded candidate set,
            // not unbounded random retries, keeps every generated graph connected.
            while(cells.Count<total){
                var candidates=new List<(int parent,Vector2Int cell)>();
                var forks=new List<(int parent,Vector2Int cell)>();
                for(int i=1;i<cells.Count;i++)if(degree[i]<3)
                    foreach(var d in Directions){
                        var c=cells[i]+d;
                        if(!CanBuild(c))continue;
                        candidates.Add((i,c));
                        if(degree[i]==2)forks.Add((i,c));
                    }
                if(candidates.Count==0)break;
                if(forks.Count>0 && (cells.Count<=spine+1 || rng.Next(4)==0))candidates=forks;
                var pick=candidates[rng.Next(candidates.Count)];
                AddRoom(pick.cell,pick.parent);
            }
            // Optional cross-links are ordinary doors. Keep at least one branch blind for a cache.
            var extras=new List<Link>();
            for(int i=1;i<cells.Count;i++)foreach(var d in Directions)
                if(built.TryGetValue(cells[i]+d,out int j) && j>i && degree[i]>=2 && degree[j]>=2 &&
                   !Links.Exists(l=>(l.A==i && l.B==j)||(l.A==j && l.B==i)))extras.Add(new Link(i,j,true));
            if(extras.Count>0 && rng.Next(4)!=0){var e=extras[rng.Next(extras.Count)];Connect(e.A,e.B,true);}

            var depth=new int[cells.Count];
            for(int i=1;i<depth.Length;i++)depth[i]=-1;
            var open=new Queue<int>();open.Enqueue(0);
            while(open.Count>0){
                int i=open.Dequeue();
                foreach(var edge in Links){
                    int j=edge.A==i?edge.B:edge.B==i?edge.A:-1;
                    if(j<0 || depth[j]>=0)continue;
                    depth[j]=depth[i]+1;open.Enqueue(j);
                }
            }
            int deepest=1;
            for(int i=2;i<cells.Count;i++)if(depth[i]>depth[deepest] || (depth[i]==depth[deepest] && degree[i]<degree[deepest]))deepest=i;
            Goal=deepest;
            for(int i=0;i<cells.Count;i++)
                Rooms.Add(new Room(cells[i],depth[i],3.40f+rng.Next(7)*.15f,3.55f+rng.Next(6)*.17f,i==0?0:i==Goal?6:rng.Next(1,6)));
        }

        internal int PassageTo(int index,Vector2Int step)
        {
            Vector2Int other=Rooms[index].Cell+step;
            foreach(var l in Links){
                int j=l.A==index?l.B:l.B==index?l.A:-1;
                if(j>=0 && Rooms[j].Cell==other)return j;
            }
            return -1;
        }
        internal bool HasPassage(int index,Vector2Int step)=>PassageTo(index,step)>=0;
    }

    internal sealed partial class SectorGame
    {
        internal bool HasProceduralDungeons=>world!=null && world.WorldLayoutVersion>=1;

        internal Interaction PlaceDungeonEntrance(Transform parent,Vector3 localPos,string sourceKey,int theme=2,float yaw=0)
        {
            if(!HasProceduralDungeons)return null;
            var hatch=IndustrialArt.Group(parent,"Подвальный люк",localPos);
            hatch.localRotation=Quaternion.Euler(0,yaw,0);
            var frame=art.Box(hatch,"Рама люка",new Vector3(0,.026f,0),new Vector3(1.19f,.065f,1.15f),art.Concrete);
            art.Box(hatch,"Стальная крышка",new Vector3(0,.063f,0),new Vector3(1.06f,.055f,1.02f),art.Metal);
            for(int i=-2;i<=2;i++)
                art.Box(hatch,"Рифлёная полоса",new Vector3(0,.095f,i*.18f),new Vector3(.94f,.023f,.057f),art.Beam);
            art.Pipe(hatch,new Vector3(-.25f,.12f,-.35f),new Vector3(.25f,.12f,-.35f),.078f,art.Amber);
            art.Box(hatch,"Жёлтая кромка",new Vector3(0,.078f,.547f),new Vector3(1.06f,.023f,.049f),art.Amber);
            string label=theme==0?"Спуститься на технический уровень":theme==1?"Спуститься в коллектор":"Открыть люк в подвал";
            var entry=Attach(hatch,new Vector3(0,.14f,0),label,ActionKind.DungeonEnter,sourceKey,"","",theme,frame.GetComponent<Collider>());
            return entry;
        }

        void EnterDungeon(Interaction action)
        {
            if(HasProceduralDungeons) MoveTo(Location.Dungeon,action.Key,action.Variant);
        }
    }

    internal sealed partial class Interior
    {
        const float DungeonAisle=2.48f,DungeonOpening=2.48f,DungeonWallHeight=3.12f;
        internal DungeonLayout DungeonPlan {get;private set;}
        static readonly string[] DungeonLabels={"Шлюз","Фильтры","Запасные части","Щитовая","Насосная","Мастерская","Резерв"};
        static readonly string[] DungeonSupplies={"cell","scrap","bandage","food","scrap","kit"};

        void BuildDungeon(int theme)
        {
            var plan=DungeonPlan=new DungeonLayout(interiorSeed,theme);
            var floor=art.Paint(theme==0?"#4C5554":theme==1?"#554B43":"#62594D",.43f,0,Stock.Masonry);
            var wall=art.Paint(theme==0?"#626E69":theme==1?"#6C5B4C":"#77634F");
            var accent=art.Paint(theme==0?"#608678":theme==1?"#A36B42":"#A29469");
            string label=theme==0?"ТЕХНИЧЕСКИЙ УРОВЕНЬ":theme==1?"ДРЕНАЖНЫЙ КОЛЛЕКТОР":"ПОДЗЕМНЫЙ СКЛАД";
            for(int i=0;i<plan.Rooms.Count;i++){
                var room=plan.Rooms[i];
                var node=IndustrialArt.Group(root,"Узел "+(i+1)+" · "+DungeonLabels[room.Style],room.Position);
                float w=room.HalfWidth,l=room.HalfDepth;
                art.Box(node,"Пол",new Vector3(0,-.16f,0),new Vector3(w*2,.32f,l*2),floor,true);
                art.Box(node,"Потолок",new Vector3(0,DungeonWallHeight+.12f,0),new Vector3(w*2+.16f,.24f,l*2+.16f),art.Concrete,true);
                foreach(var side in DungeonLayout.Directions){
                    bool alongX=side.x==0;
                    float a=alongX?w:l,d=alongX?l:w;
                    var tangent=alongX?Vector3.right:Vector3.forward;
                    var normal=new Vector3(side.x,0,side.y);
                    Vector3 size(float length,float height,float thick)=>alongX?new Vector3(length,height,thick):new Vector3(thick,height,length);
                    int next=plan.PassageTo(i,side);
                    if(next<0)
                        art.Box(node,"Глухая стена",normal*d+Vector3.up*(DungeonWallHeight*.5f),size(a*2+.19f,DungeonWallHeight,.19f),wall,true);
                    else{
                        float flank=a-DungeonAisle*.5f;
                        for(int s=-1;s<=1;s+=2)
                            art.Box(node,"Простенок",normal*d+tangent*s*(DungeonAisle*.5f+flank*.5f)+Vector3.up*(DungeonWallHeight*.5f),
                                size(flank+.03f,DungeonWallHeight,.19f),wall,true);
                        art.Box(node,"Перемычка",normal*d+Vector3.up*(DungeonOpening+(DungeonWallHeight-DungeonOpening)*.5f),
                            size(DungeonAisle+.14f,DungeonWallHeight-DungeonOpening,.22f),art.Beam,true);
                        art.Box(node,"Кромка проёма",normal*(d-.14f)+Vector3.up*(DungeonOpening-.11f),
                            size(DungeonAisle,.070f,.12f),accent);
                        string code=next==0?"ШЛЮЗ":(next+1).ToString("00")+"  /  "+DungeonLabels[plan.Rooms[next].Style].ToUpperInvariant();
                        IndustrialArt.Sign(node,code,normal*(d-.19f)+Vector3.up*2.75f,.075f,
                            new Color(.83f,.89f,.78f),Mathf.Atan2(normal.x,normal.z)*Mathf.Rad2Deg);
                    }
                }
                TubeLight(node,new Vector3(.35f,2.88f,.31f),theme==1?new Color(.97f,.65f,.36f):Tube,7.5f);
                if(i==0){
                    var door=new Vector3(0,0,-2.62f);
                    art.Box(node,"Выходной блок",door+new Vector3(0,1.21f,-.25f),new Vector3(1.54f,2.43f,.20f),art.Beam,true);
                    art.Box(node,"Метка выхода",door+new Vector3(0,2.31f,-.14f),new Vector3(.92f,.12f,.10f),art.Green);
                    IndustrialArt.Sign(node,"ВЫХОД",door+new Vector3(0,2.04f,-.12f),.135f,Color.white,180);
                    game.Attach(node,door+new Vector3(0,.90f,0),"Вернуться к входу",ActionKind.Exit,key);
                    IndustrialArt.Sign(node,label,new Vector3(0,2.14f,2.1f),.100f,new Color(.89f,.90f,.77f));
                }
                else DecorateDungeon(node,room,i,i==plan.Goal,accent);
            }
            for(int i=0;i<plan.Links.Count;i++){
                var edge=plan.Links[i];var a=plan.Rooms[edge.A];var b=plan.Rooms[edge.B];
                bool x=a.Cell.x!=b.Cell.x;
                var direction=(b.Position-a.Position).normalized;
                var first=a.Position+direction*(x?a.HalfWidth:a.HalfDepth);
                var last=b.Position-direction*(x?b.HalfWidth:b.HalfDepth);
                var corridor=IndustrialArt.Group(root,"Переход "+(edge.A+1)+"-"+(edge.B+1),(first+last)*.5f);
                corridor.localRotation=Quaternion.LookRotation(direction);
                float length=Vector3.Distance(first,last);
                art.Box(corridor,"Настил перехода",new Vector3(0,-.16f,0),new Vector3(DungeonAisle,.32f,length+.04f),floor,true);
                art.Box(corridor,"Перекрытие перехода",new Vector3(0,2.69f,0),new Vector3(DungeonAisle+.32f,.21f,length+.21f),art.Beam,true);
                for(int s=-1;s<=1;s+=2)
                    art.Box(corridor,"Стена прохода",new Vector3(s*(DungeonAisle*.5f+.09f),1.27f,0),new Vector3(.24f,2.55f,length+.18f),wall,true);
                if(!edge.Door)continue;
                var gate=art.Box(corridor,"Сдвижная дверь",new Vector3(0,1.19f,0),new Vector3(DungeonAisle-.12f,2.38f,.17f),art.Metal,true);
                art.Box(gate.transform,"Полоса",new Vector3(0,.15f,0),new Vector3(.91f,.07f,1.26f),accent);
                var door=new Door(gate.transform,gate.GetComponent<Collider>()); doors.Add(door);
                for(int s=-1;s<=1;s+=2)
                    game.Attach(corridor,new Vector3(0,1.10f,s*.40f),"Поднять дверь",ActionKind.DungeonDoor,key+"/gate/"+i).Door=door;
            }
        }

        void DecorateDungeon(Transform node,DungeonLayout.Room room,int index,bool goal,Material accent)
        {
            uint random=WorldLayout.Hash(interiorSeed,room.Cell.x,room.Cell.y,9235);
            float side=(random&1)==0?-1f:1f;
            float w=room.HalfWidth,d=room.HalfDepth;
            var pos=new Vector3((w-.78f)*side,0,d-.78f);
            if(room.Style==1 || room.Style==4){
                art.Facet(node,room.Style==1?"Фильтровальная колонка":"Напорный насос",pos+Vector3.up*.92f,
                    new Vector3(.93f,1.83f,.93f),art.Metal,true);
                art.Pipe(node,pos+Vector3.up*1.48f,pos+new Vector3(-side*.91f,2.22f,0),.19f,accent);
                art.Drain(node,new Vector3(-side*(w-1.13f),.011f,-d+1.15f));
            }
            else if(room.Style==3){
                art.Box(node,"Электрошкаф",pos+Vector3.up*.94f,new Vector3(.93f,1.88f,.78f),art.Metal,true);
                for(int i=-1;i<=1;i++)
                    art.Box(node,"Индикатор",pos+new Vector3(.22f*i,1.29f,-.40f),new Vector3(.074f,.11f,.039f),i==0?art.Green:art.Amber);
            }
            else {
                for(int s=0;s<3;s++)
                    art.Box(node,"Полка",pos+new Vector3(-side*.32f,.29f+s*.58f,0),new Vector3(1.48f,.10f,.67f),art.Timber,true);
                art.Box(node,"Стойка стеллажа",pos+Vector3.up*.83f,new Vector3(.09f,1.65f,.78f),art.Metal,true);
            }
            if(goal || (room.Style==2 && (random&3)==2) || (room.Depth==2 && random%3==0)){
                var crate=new Vector3(-side*(w-1.09f),0,-d+1.12f);
                art.Crate(node,crate,true);
                if(goal){
                    art.Lamp(node,crate+Vector3.up*1.81f,new Color(.62f,.91f,.60f),4.4f,1.85f);
                    IndustrialArt.Sign(node,"РЕЗЕРВ",crate+new Vector3(0,1.35f,.48f),.10f,new Color(.83f,.91f,.67f),180);
                }
                string item=DungeonSupplies[(int)((random>>3)%(uint)DungeonSupplies.Length)];
                if(goal && DungeonPlan.Theme==0)item="kit";
                if(goal && DungeonPlan.Theme==1)item="scrap";
                game.Attach(node,crate+Vector3.up*.54f,goal?"Забрать резерв":"Обыскать ящик",ActionKind.Supply,
                    key+"/dungeon-cache/"+index,"",item);
            }
        }
    }
}
