using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Floor prop pipeline: recognizable shared art, with a collision-free, grounded presentation.
    internal static class DropItemArt
    {
        internal static float TargetExtent(int supplyId)
        {
            if(Supplies.IsMushroom(supplyId))return supplyId==Supplies.Mushroom?.109f:.081f;
            if(supplyId==Supplies.Scp714)return .075f;
            if(RangedCatalog.TryGet(supplyId,out var item)){
                switch(item.Family){
                    case RangedFamily.Pistol:case RangedFamily.Revolver:return .32f;
                    case RangedFamily.Smg:return .52f;
                    case RangedFamily.Nail:return .36f;
                    case RangedFamily.Bow:return 1.48f;
                    case RangedFamily.Crossbow:return item.Style==1?.46f:.61f;
                    case RangedFamily.Blowpipe:return .54f;
                    case RangedFamily.Harpoon:return .63f;
                    case RangedFamily.Shotgun:case RangedFamily.Rifle:case RangedFamily.Sniper:return .67f;
                    default:return .72f;
                }
            }
            if(RangedCatalog.IsAmmo(supplyId))switch(RangedCatalog.AmmoKind(supplyId)){
                case RangedAmmo.Arrow:return .43f;
                case RangedAmmo.Harpoon:return .53f;
                case RangedAmmo.Dart:return .26f;
                case RangedAmmo.Charge:return .30f;
                case RangedAmmo.Fuel:return .34f;
                case RangedAmmo.Precision:return .30f;
                default:return .20f;
            }
            return supplyId switch {
                0=>.33f,1=>.198f,2=>.17f,3=>.19f,4=>.165f,5=>.25f,6=>.265f,7=>.247f,
                8=>.23f,9=>.175f,10=>.276f,11=>.249f,
                Supplies.Flashlight=>.265f,Supplies.Stone=>.167f,Supplies.Stick=>.345f,Supplies.Hatchet=>.45f,
                Supplies.Wood=>.338f,Supplies.Workbench=>.64f,_=>.23f
            };
        }

        // The 0.088 contact was computed from old procedural vertices, not a catalog dimension.
        // Capture it once per mapped supply. The inactive reference never renders or enters physics.
        static readonly Dictionary<int,Vector3> priorContactSizes=new Dictionary<int,Vector3>();
        internal static Transform Build(IndustrialArt art,Transform parent,int supplyId,bool allowAuthored=true)
        {
            if(supplyId<0 || supplyId>=Supplies.Id.Length)return null;
            var model=IndustrialArt.Group(parent,"Предмет на земле · "+Supplies.Name[supplyId],Vector3.zero);
            var authored=allowAuthored?FieldProp089.For(supplyId):null;
            if(authored){
                if(!priorContactSizes.TryGetValue(supplyId,out var contactSize)){
                    var isolated=IndustrialArt.Group(model,"Inactive 088 contact reference",Vector3.zero);
                    isolated.gameObject.SetActive(false);
                    try {
                        var old=Build(art,isolated,supplyId,false);
                        var original=old?old.GetComponent<BoxCollider>():null;
                        if(original){contactSize=original.size;priorContactSizes.Add(supplyId,contactSize);}
                    } finally {
                        isolated.SetParent(null,false);
                        Object.Destroy(isolated.gameObject);
                    }
                }
                if(contactSize.sqrMagnitude>0){
                    var visual=IndustrialArt.Group(model,"Field display",Vector3.zero);
                    var b0=authored.bounds;
                    float m=TargetExtent(supplyId)/Mathf.Max(.000001f,Mathf.Max(b0.size.x,Mathf.Max(b0.size.y,b0.size.z)));
                    visual.localScale=Vector3.one*m;
                    visual.localPosition=new Vector3(-b0.center.x*m,.006f-b0.min.y*m,-b0.center.z*m);
                    authored.Draw(visual,true);
                    model.gameObject.layer=8;
                    var contact=model.gameObject.AddComponent<BoxCollider>();contact.size=contactSize;
                    contact.center=Vector3.up*(contactSize.y*.5f+.006f);
                    return model;
                }
            }
            var shape=IndustrialArt.Group(model,"Модель · "+Supplies.Id[supplyId],Vector3.zero);
            if(RangedCatalog.IsAmmo(supplyId))BuildFieldPack(art,shape,RangedCatalog.AmmoKind(supplyId));
            else if(supplyId==9)Glue(art,shape);
            else if(supplyId==7)Sample(art,shape);
            else InventoryStudio.CreateItem(art,shape,supplyId);

            shape.localRotation=FloorRotation(supplyId);
            // These are visual meshes only, even when shared inventory art used primitive GameObjects.
            foreach(var c in shape.GetComponentsInChildren<Collider>(true)){c.enabled=false;Object.Destroy(c);}
            if(LocalBounds(shape,model,out Bounds b))
            {
                float extent=Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
                float scale=Mathf.Clamp(TargetExtent(supplyId)/Mathf.Max(.006f,extent),.09f,10f);
                shape.localScale=Vector3.one*scale;
                shape.localPosition=new Vector3(-b.center.x*scale,.006f-b.min.y*scale,-b.center.z*scale);
                model.gameObject.layer=8;
                var contact=model.gameObject.AddComponent<BoxCollider>();
                Vector3 ext=b.size*scale;
                contact.size=new Vector3(Mathf.Max(.035f,ext.x),Mathf.Clamp(ext.y,.035f,.27f),Mathf.Max(.035f,ext.z));
                contact.center=Vector3.up*(contact.size.y*.5f+.006f);
            }
            return model;
        }

        static Quaternion FloorRotation(int id)
        {
            if(RangedCatalog.IsWeapon(id))return Quaternion.Euler(0,5+(id%7)*7,id%2==0?87:-88);
            if(RangedCatalog.IsAmmo(id))return Quaternion.Euler(0,17+(id%5)*8,0);
            if(id==Supplies.Hatchet)return Quaternion.Euler(14,-31,87);
            if(id==Supplies.Flashlight)return Quaternion.Euler(-2,33,66);
            if(id==Supplies.Stick || id==Supplies.Wood)return Quaternion.Euler(0,33,3);
            if(id==1 || id==3 || id==4 || id==9)return Quaternion.Euler(0,12+(id%3)*16,78+id%4*3);
            if(id==0 || id==5)return Quaternion.Euler(82,(id*27+13)%91,0);
            if(id==Supplies.Workbench)return Quaternion.Euler(0,152,0);
            return Quaternion.Euler(0,14+(id%5)*12,2+id%3);
        }

        internal static bool LocalBounds(Transform shape,Transform frame,out Bounds bounds)
        {
            bounds=default;bool seen=false;
            var data=new List<Vector3>(256);var baseInverse=frame.worldToLocalMatrix;
            foreach(var filter in shape.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;if(mesh==null || mesh.vertexCount==0)continue;
                Matrix4x4 toLocal=baseInverse*filter.transform.localToWorldMatrix;
                // Exact floor fit for tilted tools. Imported immutable meshes have an AABB fallback.
                if(mesh.isReadable){
                    data.Clear();mesh.GetVertices(data);
                    foreach(var vertex in data){
                        var p=toLocal.MultiplyPoint3x4(vertex);
                        if(!seen){bounds=new Bounds(p,Vector3.zero);seen=true;}else bounds.Encapsulate(p);
                    }
                } else {
                    var b=mesh.bounds;
                    for(int j=0;j<8;j++){
                        var p=toLocal.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,
                            new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1)));
                        if(!seen){bounds=new Bounds(p,Vector3.zero);seen=true;}else bounds.Encapsulate(p);
                    }
                }
            }
            return seen;
        }

        static void Glue(IndustrialArt art,Transform p)
        {
            var ochre=art.Paint("#AD8B55",.57f,0,Stock.Enamel);
            var ink=art.Paint("#494941",.56f);
            var label=art.Paint("#CBC2A3",.39f,0,Stock.Canvas);
            art.Box(p,"Помятый тюбик",new Vector3(0,-.045f,0),new Vector3(.255f,.49f,.142f),ochre);
            art.Box(p,"Завальцованный хвост",new Vector3(.008f,-.292f,0),new Vector3(.270f,.074f,.048f),ink);
            art.Facet(p,"Крышка тюбика",new Vector3(0,.239f,0),new Vector3(.135f,.14f,.135f),ink);
            art.Box(p,"Этикетка клея",new Vector3(0,.022f,.075f),new Vector3(.172f,.188f,.024f),label);
            for(int i=0;i<3;i++)art.Box(p,"Маркировка тюбика",new Vector3(0,.074f-i*.058f,.090f),new Vector3(i==0?.097f:.121f,.017f,.008f),ink);
        }

        static void Sample(IndustrialArt art,Transform p)
        {
            var teal=art.Paint("#64817A",.36f,0,Stock.Enamel);
            var glass=art.Paint("#91A89E",.23f,.23f,Stock.Enamel);
            var closure=art.Paint("#9E925C",.52f);
            art.Box(p,"Герметичный контейнер",new Vector3(0,.006f,0),new Vector3(.292f,.216f,.676f),teal);
            art.Box(p,"Смотровое стекло",new Vector3(0,.120f,-.012f),new Vector3(.203f,.039f,.443f),glass);
            art.Facet(p,"Стабилизированный образец",new Vector3(-.013f,.155f,-.081f),new Vector3(.122f,.084f,.159f),art.Paint("#7F634E",.68f));
            for(int s=-1;s<=1;s+=2){
                art.Box(p,"Запор пенала",new Vector3(0,.025f,s*.307f),new Vector3(.310f,.218f,.086f),closure);
                art.Box(p,"Торцевая пломба",new Vector3(0,.133f,s*.301f),new Vector3(.143f,.026f,.049f),art.Rubber);
            }
        }

        // Eleven different field containers, rather than one box distinguished only by its tint.
        // All are sealed stylized props and contain no operational details.
        static void BuildFieldPack(IndustrialArt a,Transform p,RangedAmmo ammo)
        {
            Material dark=a.Paint("#494841",.57f),rim=a.Paint("#74766A",.57f);
            var mark=a.Paint("#CBC19B",.41f,0,Stock.Canvas);
            var tape=a.Paint("#91876B",.59f,0,Stock.Canvas);
            var red=a.Paint("#9D5942",.65f,0,Stock.Enamel);
            var khaki=a.Paint("#747D58",.69f,0,Stock.Enamel);
            var violet=a.Paint("#79677B",.48f,0,Stock.Enamel);
            var seaworn=a.Paint("#5B817A",.62f,0,Stock.Enamel);
            var yellow=a.Paint("#B58B4C",.63f,0,Stock.Enamel);
            void B(string name,float x,float y,float z,float w,float h,float d,Material m)
                =>a.Box(p,name,new Vector3(x,y,z),new Vector3(w,h,d),m);
            void F(string name,float x,float y,float z,float w,float h,float d,Material m,bool horizontal=false)
            {
                var obj=a.Facet(p,name,new Vector3(x,y,z),new Vector3(w,h,d),m);
                if(horizontal)obj.transform.localRotation=Quaternion.Euler(90,0,0);
            }
            switch(ammo)
            {
                case RangedAmmo.Light:
                    B("Низкая картонная пачка",0,.016f,0,.62f,.154f,.447f,violet);
                    B("Крышка пачки",0,.102f,0,.641f,.064f,.465f,dark);
                    B("Штамп лёгких",0,.137f,.012f,.377f,.012f,.197f,mark);
                    break;
                case RangedAmmo.Heavy:
                    B("Короткий металлический футляр",0,.071f,0,.518f,.398f,.462f,rim);
                    B("Колпак",0,.263f,0,.553f,.095f,.490f,red);
                    for(int s=-1;s<=1;s+=2)B("Угловая скоба",s*.192f,.130f,-.235f,.059f,.278f,.030f,dark);
                    B("Ручка футляра",0,.323f,0,.285f,.088f,.094f,dark);
                    break;
                case RangedAmmo.Shell:
                    B("Двойная обойма картонной упаковки",-.169f,.023f,0,.338f,.230f,.579f,red);
                    B("Двойная обойма картонной упаковки",.169f,.023f,0,.338f,.230f,.579f,red);
                    B("Бумажный пояс",0,.029f,.068f,.690f,.249f,.151f,mark);
                    B("Верхняя складка коробки",0,.157f,-.091f,.630f,.033f,.046f,dark);
                    break;
                case RangedAmmo.Carbine:
                    B("Низкий ребристый кейс",0,.021f,0,.481f,.206f,.733f,khaki);
                    B("Кант кейса",0,.129f,0,.515f,.085f,.761f,dark);
                    for(int i=-2;i<=2;i++)B("Ребро",i*.078f,.180f,-.055f,.031f,.039f,.473f,rim);
                    B("Замок кейса",0,.106f,-.397f,.145f,.098f,.034f,mark);
                    break;
                case RangedAmmo.Precision:
                    B("Плоский удлинённый пенал",0,0,0,.336f,.188f,.919f,dark);
                    B("Фиксатор чехла",0,.076f,-.232f,.348f,.085f,.304f,violet);
                    B("Контрастная полоса",0,.123f,.113f,.205f,.019f,.347f,mark);
                    for(int s=-1;s<=1;s+=2)B("Защитный торец",0,.001f,s*.411f,.353f,.207f,.138f,rim);
                    break;
                case RangedAmmo.Arrow:
                    F("Мешок со связкой деревянных заготовок",0,.026f,0,.226f,1.08f,.219f,tape,true);
                    for(int s=-1;s<=1;s+=2)F("Ремень мешка",0,.027f,s*.314f,.238f,.114f,.231f,dark,true);
                    B("Яркая перевязь",.081f,.024f,.319f,.124f,.043f,.168f,mark);
                    break;
                case RangedAmmo.Nail:
                    F("Низкая жестяная банка",0,.053f,0,.547f,.178f,.547f,rim);
                    F("Крышка банки",0,.151f,0,.566f,.063f,.566f,yellow);
                    F("Ручка крышки",0,.192f,0,.138f,.055f,.124f,dark);
                    B("Складская метка",0,.178f,-.094f,.229f,.014f,.161f,mark);
                    break;
                case RangedAmmo.Harpoon:
                    B("Транспортный футляр",0,.016f,0,.259f,.257f,1.11f,seaworn);
                    for(int s=-1;s<=1;s+=2)B("Толстое кольцо чехла",0,.025f,s*.355f,.277f,.274f,.119f,rim);
                    B("Ручка транспортного футляра",0,.190f,-.022f,.126f,.113f,.323f,dark);
                    break;
                case RangedAmmo.Dart:
                    for(int s=-1;s<=1;s+=2)
                        F("Парный полевой тубус",s*.112f,.031f,0,.180f,.629f,.190f,s<0?seaworn:tape,true);
                    B("Ремешок тубусов",0,.066f,-.017f,.434f,.285f,.147f,violet);
                    B("Бирка тубусов",0,.221f,-.010f,.223f,.019f,.089f,mark);
                    break;
                case RangedAmmo.Charge:
                    F("Опломбированный восьмигранный контейнер",0,.138f,0,.510f,.389f,.538f,red);
                    F("Нижняя обечайка",0,-.032f,0,.558f,.084f,.570f,dark);
                    F("Крышка опломбированного контейнера",0,.339f,0,.555f,.091f,.569f,rim);
                    B("Транспортная пломба",0,.393f,.013f,.245f,.018f,.214f,mark);
                    break;
                case RangedAmmo.Fuel:
                    B("Полевой топливный контейнер",0,.008f,0,.402f,.526f,.567f,yellow);
                    B("Матовая боковая панель",0,.006f,.291f,.291f,.332f,.032f,dark);
                    for(int z=-1;z<=1;z+=2)B("Стойка ручки",0,.310f,z*.126f,.084f,.156f,.068f,rim);
                    B("Ручка контейнера",0,.392f,0,.085f,.071f,.301f,rim);
                    B("Маркировка контейнера",0,.051f,.310f,.124f,.140f,.016f,mark);
                    break;
            }
        }
    }
}
