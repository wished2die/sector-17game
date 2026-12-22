using System;
using UnityEngine;

namespace Sector17
{
    internal sealed class WildlifeHitbox : MonoBehaviour
    {
        internal WildlifeAnimal Animal;
        internal CapsuleCollider Body;
        internal int Cuts, Leather, Bone, Meat, Head;
    }

    internal sealed class FieldStove : MonoBehaviour
    {
        internal FieldDevice Device;
        internal GameObject Fire;
        Interaction prompt;
        bool hot;

        void Awake()=>prompt=GetComponent<Interaction>();

        void Update()
        {
            long now=DateTime.UtcNow.Ticks;
            bool cooking=Device.cookReadyAt>now;
            if(hot!=cooking){hot=cooking;Fire.SetActive(hot);}
            string label=cooking?"Печка · мясо готовится":Device.cookReadyAt>0?"Печка · забрать мясо":"Печка · мясо и 2 древесины";
            if(prompt.Label!=label)prompt.Label=label;
        }
    }

    internal sealed partial class SectorGame
    {
        internal bool Sneaking=>crouched && !noclipActive;

        bool StrikeWildlife(int item)
        {
            var view=eye.transform;
            return RangedRay(view.position,view.forward,2.4f,out var hit) &&
                HitWildlife(hit.collider,14+Stat(0)*3+(item==Supplies.Hatchet?10:item==Supplies.BoneKnife?5:0),
                    PlayerPosition,item==Supplies.Hatchet);
        }

        bool HitWildlife(Collider hit,float damage,Vector3 source,bool harvest)
        {
            var body=hit.GetComponent<WildlifeHitbox>();
            if(!body || Indoor)return false;
            var animal=body.Animal;
            if(animal.Health>0)
            {
                animal.Health=Mathf.Max(0,animal.Health-damage);
                world.StartleHerd(animal,source);
                if(animal.Health<=0)
                {
                    animal.Root.localRotation*=Quaternion.Euler(0,0,90);
                    animal.Root.position+=Vector3.up*(body.Body.radius*.8f);
                    body.Body.center=new Vector3(0,0,.03f);
                    body.Leather=animal.Size<.82f?1:2;
                    body.Bone=animal.Size<.82f?1:3;
                    body.Meat=animal.Size<.82f?1:2;
                    body.Head=UnityEngine.Random.value<.10f?1:0;
                    Notice("Добыча · разделайте каменным топором");
                }
                return true;
            }
            if(!harvest){Notice("Для разделки нужен каменный топор");return true;}
            if(++body.Cuts<3){Sound("step",.24f);Notice("Разделка · "+body.Cuts+" / 3");return true;}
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

        void PlaceStove()
        {
            if(!WorkbenchSite(out var position,out var rotation)){
                Notice("Печке нужна ровная свободная площадка снаружи");return;
            }
            var stove=new FieldDevice{stove=true,position=position,yaw=rotation.eulerAngles.y};
            world.Register(stove);
            state.devices.Add(stove);
            state.pack[Supplies.Stove]--;
            SyncPackSlots();RefreshHeldItem();
            Notice("Печка установлена · [E] приготовить мясо");
        }

        void UseStove(Interaction action)
        {
            var stove=action.GetComponent<FieldStove>().Device;
            long now=DateTime.UtcNow.Ticks;
            if(stove.cookReadyAt>now)
            {
                int sec=Mathf.CeilToInt((float)TimeSpan.FromTicks(stove.cookReadyAt-now).TotalSeconds);
                Notice("Мясо готовится · "+sec+" с");
                return;
            }
            if(stove.cookReadyAt>0)
            {
                if(Receive("cooked_meat")>0)stove.cookReadyAt=0;
                return;
            }
            if(state.pack[Supplies.RawMeat]<1 || state.pack[Supplies.Wood]<2)
            {
                Notice("Нужны сырое мясо и две единицы древесины");return;
            }
            state.pack[Supplies.RawMeat]--;
            state.pack[Supplies.Wood]-=2;
            stove.cookReadyAt=now+TimeSpan.FromSeconds(18).Ticks;
            SyncPackSlots();RefreshHeldItem();
            Sound("relay",.34f);
            Notice("Печка растоплена · 18 секунд");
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
            var use=game.Attach(holder,new Vector3(0,.44f,-.38f),"Полевая печка",ActionKind.Stove,key);
            var stove=use.gameObject.AddComponent<FieldStove>();
            stove.Device=device;stove.Fire=fire.gameObject;
        }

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
                for(int j=0;j<5;j++)
                {
                    float a=j*2.39996f;
                    var pos=new Vector3(Mathf.Cos(a)*.30f,.39f+(j%3)*.10f,Mathf.Sin(a)*.30f);
                    art.Facet(bush,"Листья",pos,new Vector3(.58f,.57f,.55f),art.Paint(j%2==0?"#495C30":"#354C2D",.54f));
                }
                if(full)
                {
                    var use=game.Attach(bush,new Vector3(0,.6f,0),"Ягоды · собрать",ActionKind.Supply,key,"","berries");
                    var fruit=IndustrialArt.Group(use.transform,"Грозди",Vector3.zero);
                    for(int j=0;j<9;j++)
                    {
                        float a=j*2.39996f;
                        art.Facet(fruit,"Ягода",new Vector3(Mathf.Cos(a)*.48f,(j%3)*.06f-.02f,Mathf.Sin(a)*.47f),
                            Vector3.one*.079f,art.Paint("#8E3948",.39f));
                    }
                }
            }
        }
    }

    internal static class SurvivalArt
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
            if(id==Supplies.BoneKnife)
            {
                art.Pipe(t,new Vector3(0,0,-.055f),new Vector3(0,0,.053f),.022f,art.Timber);
                var blade=art.Facet(t,"Заточенная кость",new Vector3(0,0,.12f),new Vector3(.028f,.052f,.17f),art.Paint("#BDAD8B",.63f));
                blade.transform.localRotation=Quaternion.Euler(-7,0,0);
                return;
            }
            string tint=id==Supplies.Bone?"#C9BA99":id==Supplies.Leather?"#796044":id==Supplies.TrophyHead?"#655A44":
                id==Supplies.Berries?"#8E3948":id==Supplies.RawMeat?"#9B554E":"#744330";
            var material=art.Paint(tint,.63f);
            if(id==Supplies.Berries)
            {
                for(int i=0;i<7;i++)
                    art.Facet(t,"Ягода",new Vector3(Mathf.Sin(i*2.4f)*.04f,(i%3)*.022f,Mathf.Cos(i*2.4f)*.046f),Vector3.one*.048f,material);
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
