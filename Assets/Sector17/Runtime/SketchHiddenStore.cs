using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal readonly struct SketchShopPlot
    {
        internal readonly Vector2Int Cell;
        internal readonly int SiteIndex, Variant, Turn;
        internal readonly string Key;
        internal readonly Vector3 Center, Front;

        internal SketchShopPlot(Vector2Int cell, int site, int variant, int turn, float floor)
        {
            Cell=cell; SiteIndex=site; Variant=variant; Turn=turn;
            Key="retail/"+WorldLayout.Key(cell.x,cell.y);
            Center=new Vector3((cell.x+.5f)*WorldLayout.ChunkSize,floor,(cell.y+.5f)*WorldLayout.ChunkSize);
            Front=Center+Quaternion.Euler(0,90*turn,0)*new Vector3(0,.15f,-5.7f);
        }
    }

    internal sealed partial class ZoneWorld
    {
        readonly List<SketchShopPlot> retailLots=new List<SketchShopPlot>();
        readonly Dictionary<Vector2Int,SketchShopPlot> retailByCell=new Dictionary<Vector2Int,SketchShopPlot>();
        bool retailReady;
        string retailAnomaly;
        internal IReadOnlyList<SketchShopPlot> CityShops {get {PlanRetail();return retailLots;}}
        internal bool IsAnomalousShop(string key){PlanRetail();return retailAnomaly!=null && key==retailAnomaly;}

        void PlanRetail()
        {
            if(retailReady)return;
            retailReady=true;
            if(!HasHiddenShops)return;
            // Allocate plots against the seed, never against the currently streamed chunks.
            // Rank all lots before rejection, so a flood or railway just advances to the next lot.
            for(int site=1;site<=3;site++){
                Vector2Int c=Sites.Points[site].Cell;
                var possible=new List<Vector2Int>();
                for(int z=-11;z<=11;z++)for(int x=-13;x<=13;x++){
                    var t=c+new Vector2Int(x,z);
                    if(t==c || Sites.Parcel(t)!=site)continue;
                    if(Sketch.Island!=null && Sketch.Island.Districts &&
                       !SketchUrbanPlan.ShopBlock(new Vector2(x*Size,z*Size),Sketch.Island.CityOut[site]))continue;
                    possible.Add(t);
                }
                possible.Sort((a,b)=>{
                    int bandA=Mathf.Max(Mathf.Abs(a.x-c.x),Mathf.Abs(a.y-c.y))>5?1:0;
                    int bandB=Mathf.Max(Mathf.Abs(b.x-c.x),Mathf.Abs(b.y-c.y))>5?1:0;
                    if(bandA!=bandB)return bandA.CompareTo(bandB);
                    int n=WorldLayout.Hash(seed,a.x,a.y,8043).CompareTo(WorldLayout.Hash(seed,b.x,b.y,8043));
                    if(n!=0)return n;return a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y);
                });
                int selected=0;
                foreach(var t in possible){
                    Vector2 pos=new Vector2((t.x+.5f)*Size,(t.y+.5f)*Size);
                    Sketch.Sample(pos,out float w,out float road,out float rail);
                    // Centre distance excludes the whole 8 x 7 m building, the landing, and the grade shoulder.
                    if(w>-19 || road>-16 || rail>-19)continue;
                    float h=DetailedHeight(pos,t);
                    if(h<SketchRegion.WaterLevel+.6f)continue;
                    uint decor=WorldLayout.Hash(seed,t.x,t.y,8044);
                    var plot=new SketchShopPlot(t,site,(int)(decor%6),(int)((decor>>5)&3),h);
                    retailLots.Add(plot);retailByCell.Add(t,plot);
                    if(++selected==4)break;
                }
            }
            if(retailLots.Count>0){
                uint draw=WorldLayout.Hash(seed,11,29,8179);
                retailAnomaly=retailLots[(int)(draw%(uint)retailLots.Count)].Key;
            }
        }

        float RetailHeight(Vector2 p,Vector2Int cell,float natural)
        {
            PlanRetail();
            if(!retailByCell.TryGetValue(cell,out var lot))return natural;
            float radius=Mathf.Max(Mathf.Abs(p.x-lot.Center.x),Mathf.Abs(p.y-lot.Center.z));
            return Mathf.Lerp(lot.Center.y,natural,Mathf.SmoothStep(0,1,(radius-7.5f)/7.5f));
        }

        static readonly string[] retailTitles={"ПРОДУКТЫ","ГАЛАНТЕРЕЯ","ХОЗТОВАРЫ","УНИВЕРСАМ","МАСТЕРСКАЯ","ПОСУДА"};
        static readonly string[] retailPaint={"#777568","#81796A","#68766E","#767066","#758080","#817566"};
        static readonly string[] retailCanvas={"#765647","#5B7167","#676F79","#7D6748","#6B6158","#5F6F76"};
        void BuildRetailShop(Transform district,Vector2Int cell,Vector3 origin)
        {
            PlanRetail();
            if(!retailByCell.TryGetValue(cell,out var lot))return;
            int v=lot.Variant;
            var shop=IndustrialArt.Group(district,"Торговый павильон",lot.Center-origin);
            shop.localRotation=Quaternion.Euler(0,lot.Turn*90,0);
            float width=6.9f+.32f*(v%3),depth=5.8f+.24f*(v%2),face=-depth*.5f;
            Material paint=art.Paint(retailPaint[v]),trim=art.Paint(retailCanvas[v]);
            void Box(string label,float x,float y,float z,float w,float h,float d,Material m,bool solid=false){
                art.Box(shop,label,new Vector3(x,y,z),new Vector3(w,h,d),m,solid);
            }
            Box("Цоколь",0,.055f,-.2f,width+.45f,.13f,depth+.78f,art.Concrete,true);
            Box("Фасад",0,1.52f,0,width,2.95f,depth,paint,true);
            Box("Фальцевая кровля",0,3.04f,0,width+.44f,.24f,depth+.46f,art.Beam,true);
            Box("Наличник",0,1.19f,face-.05f,1.26f,2.26f,.13f,trim);
            var door=art.Box(shop,"Дверь",new Vector3(0,1.17f,face-.14f),new Vector3(1.03f,2.09f,.12f),art.Timber,true);
            Box("Окошко двери",0,1.66f,face-.21f,.66f,.66f,.04f,art.Paint("#566D70"));
            Box("Ручка",.34f,1.04f,face-.24f,.06f,.24f,.08f,art.Metal);
            for(int s=-1;s<=1;s+=2){
                float x=s*(width*.265f),ww=width*.30f;
                Box("Конструкция витрины",x,1.38f,face-.07f,ww+.17f,1.54f,.13f,trim);
                Box("Витрина",x,1.39f,face-.15f,ww,1.31f,.06f,art.Paint("#526668"));
                Box("Отражение",x-.13f,1.89f,face-.19f,ww*.75f,.07f,.025f,art.Paint("#899997"));
                Box("Переплёт",x+.18f,1.37f,face-.20f,.052f,1.37f,.06f,art.Beam);
                Box("Подоконник",x,.68f,face-.18f,ww+.21f,.12f,.29f,art.Concrete);
            }
            Placard(shop,retailTitles[v],new Vector3(0,2.80f,face-.11f),width*.77f);
            var awning=art.Box(shop,"Козырёк",new Vector3(0,2.40f,face-.48f),new Vector3(width*.88f,.11f,.88f),trim);
            awning.transform.localRotation=Quaternion.Euler(-8,0,0);
            if((v&1)==0){
                Box("Выносной ящик",width*.51f+.38f,.46f,.90f,.65f,.91f,1.02f,art.Beam,true);
                Box("Решётка",width*.51f+.72f,.52f,.90f,.04f,.42f,.74f,art.Metal);
                game.Attach(shop,new Vector3(width*.51f+.79f,.68f,.9f),"Осмотреть ящик",
                    ActionKind.Supply,lot.Key+"/outside","","scrap");
            }
            game.Attach(shop,new Vector3(0,1.4f,face-.42f),"Открыть дверь",ActionKind.Enter,lot.Key,"retail","",0,door.GetComponent<Collider>());
        }
    }

    internal sealed partial class Interior
    {
        void BuildRetailInterior()
        {
            var rng=new System.Random(interiorSeed);
            float end=6.2f+(float)rng.NextDouble()*1.1f, w=6.2f+(float)rng.NextDouble()*.8f,half=w*.5f;
            var plaster=art.Paint(rng.Next(2)==0?"#8A8575":"#78867A");
            void Box(string n,float x,float y,float z,float a,float b,float c,Material m,bool solid=true){
                art.Box(root,n,new Vector3(x,y,z),new Vector3(a,b,c),m,solid);
            }
            Box("Линолеум",0,-.12f,(end-1.6f)*.5f,w+.24f,.24f,end+1.6f,art.Paint("#716C5C"));
            Box("Потолок",0,2.94f,(end-1.6f)*.5f,w+.24f,.20f,end+1.6f,art.Concrete);
            Box("Фасадная стена",0,1.4f,-1.56f,w,2.9f,.22f,plaster);
            Box("Задняя стена",0,1.4f,end,w,2.9f,.22f,plaster);
            for(int s=-1;s<=1;s+=2){
                Box("Стена",s*half,1.4f,(end-1.6f)*.5f,.22f,2.9f,end+1.6f,plaster);
                Box("Панель",s*(half-.13f),.56f,(end-1.6f)*.5f,.07f,1f,end+1.4f,art.Timber,false);
            }
            Box("Дверь на улицу",0,1.10f,-1.38f,1.16f,2.17f,.13f,art.Timber);
            Box("Ручка двери",-.39f,1.06f,-1.29f,.07f,.20f,.12f,art.Metal,false);
            game.Attach(root,new Vector3(0,1.36f,-1.12f),"Выйти на улицу",ActionKind.Exit,key);
            TubeLight(root,new Vector3(0,2.69f,1.9f),Tube,7);
            TubeLight(root,new Vector3(.3f,2.69f,end-.8f),Tube,5);
            // Counter and two product shelves leave a man-sized aisle to the service room.
            Box("Прилавок",1.58f,.52f,2.18f,1.8f,1.04f,.74f,art.Timber);
            Box("Столешница",1.58f,1.07f,2.18f,1.93f,.10f,.83f,art.Concrete);
            Box("Кассовый аппарат",1.9f,1.22f,2.19f,.43f,.26f,.32f,art.Beam,false);
            for(int i=0;i<2;i++){
                float sz=.41f+i*2.15f;
                for(int j=0;j<3;j++){
                    float y=.43f+j*.52f;
                    Box("Торговая полка",-half+.52f,y,sz+.51f,.72f,.09f,1.84f,art.Timber);
                    for(int n=0;n<3;n++)if(rng.Next(5)!=0)
                        Box("Товар",-half+.50f,y+.17f,sz-.1f+n*.47f,.31f,.26f,.27f,n%2==0?art.Paint("#99775D"):art.Paint("#77846C"),false);
                }
            }
            Box("Перегородка",-1.02f,1.39f,end-1.87f,w-2.05f,2.78f,.15f,plaster);
            Box("Коробка поставки",-.93f,.34f,end-.6f,.87f,.68f,.70f,art.Timber);
            string item=rng.Next(3)==0?"bandage":"food";
            game.Attach(root,new Vector3(-.93f,.81f,end-.60f),"Осмотреть коробку",ActionKind.Supply,key+"/box","",item);
        }
    }
}
