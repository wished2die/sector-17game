using System;
using UnityEngine;

namespace Sector17
{
    internal sealed class WildlifeHitbox : MonoBehaviour
    {
        internal WildlifeAnimal Animal;
        internal CapsuleCollider Body;
        internal int Cuts, Leather, Bone, Meat, Head;
        SphereCollider skull;
        BoxCollider legs;
        Transform poll;
        float halfLength,shoulder,width;

        internal void Fit(float h,float len,float girth,float depth,Transform head)
        {
            halfLength=len;shoulder=h;width=girth;poll=head;
            Body=gameObject.AddComponent<CapsuleCollider>();
            Body.direction=2;
            Body.radius=Mathf.Max(.12f,depth*1.08f);
            Body.center=new Vector3(0,h-depth*.72f,-.05f*len);
            Body.height=2.1f*len;
            legs=gameObject.AddComponent<BoxCollider>();
            legs.center=new Vector3(0,h*.46f,0);
            legs.size=new Vector3(1.86f*girth,h*.9f,len*1.56f);
            skull=gameObject.AddComponent<SphereCollider>();
            skull.radius=Mathf.Max(.10f,girth*.86f);
            LateUpdate();
        }
        void LateUpdate()
        {
            if(Animal.Health<=0)return;
            skull.center=poll?transform.InverseTransformPoint(poll.position+poll.forward*skull.radius*.44f)
                :new Vector3(0,shoulder*1.22f,halfLength*.71f);
        }
        internal void LayDown()
        {
            transform.localRotation*=Quaternion.Euler(0,0,90);
            transform.position+=Vector3.up*width;
            legs.center=new Vector3(0,shoulder*.56f,.10f*halfLength);
            legs.size=new Vector3(2*width,shoulder*1.12f,halfLength*2.35f);
        }
    }

    internal sealed class FieldStove : MonoBehaviour
    {
        internal FieldDevice Device;
        internal GameObject Fire;
        Interaction prompt;
        bool hot;
        internal static readonly System.Collections.Generic.HashSet<FieldStove> Active=new();
        void OnEnable()=>Active.Add(this);
        void OnDisable()=>Active.Remove(this);
        void Awake()=>prompt=GetComponent<Interaction>();

        void Update()
        {
            long now=DateTime.UtcNow.Ticks;
            bool cooking=Device.cookReadyAt>now;
            bool burning=Device.campfire?Device.lit:cooking;
            if(hot!=burning){hot=burning;Fire.SetActive(hot);}
            if(Device.campfire){
                prompt.Label=!burning?"Костёр · камень в руке, зажмите ЛКМ или ПКМ":
                    cooking?(Device.cookingMushroom?"Костёр · грибы готовятся":"Костёр · мясо готовится"):
                    Device.cookReadyAt>0?(Device.cookingMushroom?"Костёр · забрать грибы":"Костёр · забрать мясо"):
                    "Костёр · готовить мясо или грибы из руки; бег + взаимодействие: потушить";
                return;
            }
            string label=cooking?"Печка · мясо готовится":Device.cookReadyAt>0?"Печка · забрать мясо":"Печка · мясо и 2 древесины";
            if(prompt.Label!=label)prompt.Label=label;
        }
    }

    internal sealed partial class SectorGame
    {
        internal bool Sneaking=>crouched && !noclipActive;

        bool HitWildlife(Collider hit,float damage,Vector3 source,bool harvest)
        {
            var body=hit.GetComponent<WildlifeHitbox>();
            if(!body || Indoor)return false;
            var animal=body.Animal;
            if(animal.Health>0)
            {
                animal.Health=Mathf.Max(0,animal.Health-damage);
                world.StartleHerd(animal,source);
                AnimalCall(animal,true);
                if(animal.Health<=0)
                {
                    body.LayDown();
                    body.Leather=animal.Size<.82f?1:2;
                    body.Bone=animal.Size<.82f?1:3;
                    body.Meat=animal.Size<.82f?1:2;
                    body.Head=UnityEngine.Random.value<.10f?1:0;
                    Notice("Добыча · [ЛКМ] разделать");
                }
                return true;
            }
            if(!harvest){Notice("Возьмите инструмент для разделки");return true;}
            if(++body.Cuts<3){Sound("slice",.42f);Notice("Разделка · "+body.Cuts+" / 3");return true;}
            body.Leather-=Receive("leather",body.Leather);
            body.Bone-=Receive("bone",body.Bone);
            body.Meat-=Receive("raw_meat",body.Meat);
            body.Head-=Receive("trophy_head",body.Head);
            if(body.Leather+body.Bone+body.Meat+body.Head==0)
            {
                world.FinishHarvest(animal);
                Sound("page",.36f);
                Notice("Добыча разделана");
            }
            else Notice("Освободите место и продолжите разделку");
            SyncPackSlots();
            return true;
        }

        void PlaceHearth(int kit)
        {
            if(!PlacementSite(kit,out var position,out var rotation)){
                Notice(!Indoor&&HearthOnRoad(kit,position)?"Отойдите от дороги, чтобы поставить костёр или печку":
                    "Нужна ровная свободная площадка снаружи");return;
            }
            bool camp=kit==Supplies.Campfire;
            var stove=new FieldDevice{stove=!camp,campfire=camp,position=position,yaw=rotation.eulerAngles.y};
            world.Register(stove);
            state.devices.Add(stove);
            state.pack[kit]--;HideWorkbenchPreview();Sound("wood-set",.64f);
            SyncPackSlots();RefreshHeldItem();
            Notice(camp?"Возьмите камень и удерживайте ЛКМ или ПКМ у костра":$"Печка установлена · [{GameKeys.Label(KeyCode.F)}] приготовить мясо");
        }

        void UseStove(Interaction action)
        {
            var stove=action.GetComponent<FieldStove>().Device;
            if(stove.campfire && stove.lit && GameKeys.Held(KeyCode.LeftShift)){ExtinguishHearth(stove);return;}
            if(stove.campfire && !stove.lit){Notice("Камень в руке · удерживайте ЛКМ или ПКМ");return;}
            long now=DateTime.UtcNow.Ticks;
            if(stove.cookReadyAt>now)
            {
                int sec=Mathf.CeilToInt((float)TimeSpan.FromTicks(stove.cookReadyAt-now).TotalSeconds);
                Notice((stove.cookingMushroom?"Грибы готовятся · ":"Мясо готовится · ")+sec+" с");
                return;
            }
            if(stove.cookReadyAt>0)
            {
                string result=stove.cookingMushroom?"cooked_mushroom":stove.campfire?"roast":"cooked_meat";
                if(Receive(result)>0){stove.cookReadyAt=0;stove.cookingMushroom=false;SaveHearthState(stove);}
                return;
            }
            // A selected raw mushroom chooses the safe cooked recipe. Without a
            // mushroom in hand, preserve existing F-to-cook-meat; if only mushrooms
            // are available, F also works. The field stove remains the meat recipe.
            bool mushroom=stove.campfire && (HeldSupply==Supplies.Mushroom ||
                (state.pack[Supplies.RawMeat]<1&&state.pack[Supplies.Mushroom]>0));
            int ingredient=mushroom?Supplies.Mushroom:Supplies.RawMeat;
            if(state.pack[ingredient]<1 || !stove.campfire && state.pack[Supplies.Wood]<2)
            {
                Notice(stove.campfire?"Нужно сырое мясо или сырой гриб":"Нужны сырое мясо и две единицы древесины");return;
            }
            state.pack[ingredient]--;
            if(!stove.campfire)state.pack[Supplies.Wood]-=2;
            stove.cookingMushroom=mushroom;
            stove.cookReadyAt=now+TimeSpan.FromSeconds(stove.campfire?9:18).Ticks;
            SaveHearthState(stove);
            SyncPackSlots();RefreshHeldItem();
            Sound("sizzle",.34f);
            Notice(stove.campfire?(mushroom?"Грибы на углях · 9 секунд":"На углях · 9 секунд"):"Печка растоплена · 18 секунд");
        }
    }

    internal sealed partial class ZoneWorld
    {
        void BuildStove(Transform holder,FieldDevice device,string key)
        {
            holder.localRotation=Quaternion.Euler(0,device.yaw,0);
            SurvivalArt.Stove(art,holder,true);
            var fire=IndustrialArt.Group(holder,"Угли",new Vector3(0,.3f,-.27f));
            art.Box(fire,"Жар",Vector3.zero,new Vector3(.35f,.13f,.024f),art.Paint("#AD522B",.32f,.89f));
            fire.gameObject.SetActive(false);
            PropAudioBinder.Bind(fire,RustPropAudioKind.Furnace,true);
            var use=game.Attach(holder,new Vector3(0,.44f,-.38f),"Полевая печка",ActionKind.Stove,key);
            var stove=use.gameObject.AddComponent<FieldStove>();
            stove.Device=device;stove.Fire=fire.gameObject;
        }

        GameObject berryPrefab;
        void BuildBerryBushes(Transform holder,Vector3 origin,Vector2Int cell)
        {
            for(int i=0;i<5;i++)
            {
                uint roll=WorldLayout.Hash(seed,cell.x,cell.y,89171+i);
                float x=3+(roll&1023)*42f/1023, z=3+((roll>>10)&1023)*42f/1023;
                var p=new Vector2(origin.x+x,origin.z+z);
                if(ExcludeSketch(p.x,p.y,1.8f) || Sketch.BiomeWeights(p).z>.55f)continue;
                string key=TreeKey(cell,"berries",i);
                var bush=IndustrialArt.Group(holder,"Ягодный куст",new Vector3(x,Ground(p.x,p.y),z));
                bush.localRotation=Quaternion.Euler(0,roll%360,0);
                bush.localScale=Vector3.one*(.77f+((roll>>20)&63)/135f);
                bool full=!game.Harvested(key);
                // Stable high bits select the two separate Blender harvestable varieties; no RNG draw changes.
                var selected=Fix14VegetationLibrary.BerryPrefab(roll);
                if(!selected){if(!berryPrefab)berryPrefab=Resources.Load<GameObject>("Sector17/BerryBush");selected=berryPrefab;}
                if(!selected)throw new InvalidOperationException("Missing imported berry bush prefab");
                var model=UnityEngine.Object.Instantiate(selected,bush,false);
                var fruit=model.transform.Find("Fruit");
                if(!fruit)throw new InvalidOperationException("Berry prefab has no separate fruit mesh");
                if(full){
                    var use=game.Attach(model.transform,new Vector3(0,.47f,0),"Ягоды · собрать",ActionKind.Supply,key,"","berries");
                    fruit.SetParent(use.transform,true);
                }else fruit.gameObject.SetActive(false);

            }
        }
    }

    internal static partial class SurvivalArt
    {
        internal static void Stove(IndustrialArt art,Transform t,bool solid)
        {
            var iron=art.Paint("#444843",.82f,0,Stock.Steel);
            art.Box(t,"Корпус печки",new Vector3(0,.35f,0),new Vector3(.65f,.52f,.54f),iron,solid);
            art.Box(t,"Дверца",new Vector3(0,.33f,-.278f),new Vector3(.44f,.29f,.037f),art.Beam);
            art.Box(t,"Ручка",new Vector3(.19f,.32f,-.32f),new Vector3(.08f,.043f,.044f),art.Timber);
            for(int j=0;j<4;j++)
                art.Box(t,"Ножка",new Vector3((j%2==0?-.24f:.24f),.08f,(j<2?-.19f:.19f)),new Vector3(.08f,.16f,.08f),iron);
            art.Pipe(t,new Vector3(.15f,.60f,.13f),new Vector3(.15f,.94f,.13f),.078f,iron);
            art.Box(t,"Конфорка",new Vector3(-.09f,.622f,-.04f),new Vector3(.25f,.025f,.24f),art.Beam);
        }

        internal static void Item(IndustrialArt art,Transform t,int id)
        {
            if(Supplies.IsMushroom(id)){Fix15MushroomAssets.BuildItem(t,id);return;}
            if(NoiseProps.Kind(id)!=0){NoiseProps.Build(art,t,NoiseProps.Kind(id));return;}
            if(id==Supplies.Campfire){FireRing(art,t,false);return;}
            if(id==Supplies.Stove){Stove(art,t,false);return;}
            if(id==Supplies.Backpack)
            {
                var canvas=art.Paint("#474A33",.62f,0,Stock.Canvas);
                art.Box(t,"Корпус рюкзака",new Vector3(0,.06f,0),new Vector3(.34f,.45f,.18f),canvas);
                art.Box(t,"Клапан",new Vector3(0,.25f,-.025f),new Vector3(.36f,.095f,.22f),art.Paint("#5C5D42",.67f,0,Stock.Canvas));
                for(int s=-1;s<=1;s+=2)
                {
                    art.Box(t,"Лямка",new Vector3(s*.10f,.05f,.112f),new Vector3(.031f,.39f,.027f),art.Timber);
                    art.Box(t,"Пряжка",new Vector3(s*.09f,.13f,-.114f),new Vector3(.043f,.051f,.018f),art.Beam);
                }
                return;
            }
            if(Supplies.Knife(id))
            {
                bool bone=id==Supplies.BoneKnife;
                art.Pipe(t,Vector3.back*.049f,Vector3.forward*.079f,.033f,art.Timber);
                for(int i=0;i<8;i++){
                    var z=Vector3.forward*(i*.014f-.041f);
                    art.Pipe(t,z,z+Vector3.forward*.011f,.036f,art.Paint("#624634",.65f));
                }
                art.Box(t,"Гарда",Vector3.forward*.078f,new Vector3(.043f,.078f,.015f),art.Beam);
                var edge=art.Paint(bone?"#D6C6A0":"#737977",.63f);
                art.Facet(t,bone?"Костяное лезвие":"Скол кремня",Vector3.forward*.15f,
                    new Vector3(.023f,.057f,.174f),edge);
                art.Cone(t,Vector3.forward*.227f,new Vector3(.016f,.105f,.034f),edge)
                    .transform.localRotation=Quaternion.Euler(90,0,0);
                return;
            }
            string tint=id==Supplies.Bone?"#C9BA99":id==Supplies.Leather?"#796044":id==Supplies.TrophyHead?"#655A44":
                id==Supplies.Berries?"#8E3948":id==Supplies.RawMeat?"#9B554E":"#744330";
            var finish=id==Supplies.Leather||id==Supplies.TrophyHead?IndustrialArt.LooseFinish.Hide:
                id==Supplies.Berries||id==Supplies.RawMeat?IndustrialArt.LooseFinish.Fresh:IndustrialArt.LooseFinish.Dry;
            var material=art.LooseSurface(finish,tint);
            if(id==Supplies.Berries)
            {
                var stem=art.LooseSurface(IndustrialArt.LooseFinish.Dry,"#484C24");
                for(int i=0;i<10;i++){
                    float a=i*2.4f,r=i<6?.048f:.026f;
                    var p=new Vector3(Mathf.Sin(a)*r,i<6?0:.036f,Mathf.Cos(a)*r);
                    art.Pipe(t,p,new Vector3(.004f,.064f,0),.005f,stem);
                    art.Facet(t,"Ягода",p,Vector3.one*.048f,i%3==0?art.LooseSurface(IndustrialArt.LooseFinish.Fresh,"#B64B4A"):material);
                    art.Facet(t,"Чашелистик",p+p.normalized*.021f,Vector3.one*.011f,stem);
                }
                for(int i=-1;i<=1;i+=2)
                    art.Facet(t,"Лист",new Vector3(i*.034f,.07f,.006f),new Vector3(.088f,.011f,.041f),stem)
                        .transform.localRotation=Quaternion.Euler(0,27*i,15*i);
                return;
            }
            if(id==Supplies.Bone)
            {
                art.Pipe(t,new Vector3(-.06f,0,0),new Vector3(.06f,.01f,0),.017f,material);
                for(int s=-1;s<=1;s+=2)art.Facet(t,"Сустав",new Vector3(s*.065f,0,0),new Vector3(.046f,.037f,.041f),material);
                return;
            }
            var size=id==Supplies.Leather?new Vector3(.24f,.033f,.17f):new Vector3(.14f,.073f,.16f);
            art.Facet(t,Supplies.Name[id],Vector3.zero,size,material);
            if(id==Supplies.TrophyHead)
                art.Facet(t,"Морда",new Vector3(0,-.014f,.083f),new Vector3(.09f,.054f,.13f),material);
        }
    }
}
