using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal void StepDeepMetroLifts(float dt)
        {
            if (world == null || Indoor || Frozen) return;
            world.AdvanceDeepMetroLifts(dt, !noclipActive && !driving && !passengerRiding && !metroRiding ? controller : null);
        }

        void UseDeepMetroLift(Interaction action)
        {
            if (world == null || Indoor || Frozen || !controller || !controller.enabled) return;
            var lift = world.GetDeepMetroLift(action.Variant);
            if (!lift) return;
            string message = lift.Press(action, controller.transform.position);
            if (message == null) return;
            Sound("relay", .37f);
            Notice(message);
        }
    }

    internal sealed partial class ZoneWorld
    {
        readonly Dictionary<int,DeepMetroLift> deepLiftIndex = new Dictionary<int,DeepMetroLift>();
        readonly Dictionary<int,bool> deepLiftDestinations = new Dictionary<int,bool>();

        void InstallDeepMetroLift(Transform station, int site, Vector3 upperLocal, float lowerLocalY)
        {
            var root = IndustrialArt.Group(station, "Пассажирский лифт", upperLocal);
            var lift = root.gameObject.AddComponent<DeepMetroLift>();
            bool up;
            if (!deepLiftDestinations.TryGetValue(site, out up)) up = true;
            lift.Build(art, game, site, lowerLocalY - upperLocal.y, up);
            deepLiftIndex[site] = lift;
        }

        internal DeepMetroLift GetDeepMetroLift(int site)
        {
            DeepMetroLift lift;
            return deepLiftIndex.TryGetValue(site, out lift) && lift && lift.gameObject.activeInHierarchy ? lift : null;
        }

        internal void AdvanceDeepMetroLifts(float dt, CharacterController player)
        {
            foreach (var kv in deepLiftIndex)
            {
                var lift = kv.Value;
                if (!lift || !lift.gameObject.activeInHierarchy) continue;
                if (!lift.IsMoving) continue;
                lift.Step(dt, player);
                deepLiftDestinations[kv.Key] = lift.RequestedUpper;
            }
        }
    }

    // The car is part of the actual station. Never parent or teleport the pawn:
    // keep the normal CharacterController active for the whole trip.
    internal sealed class DeepMetroLift : MonoBehaviour
    {
        enum Phase { Docked, Closing, Travel, Opening }
        Phase phase;
        bool atUpper, targetUpper;
        float bottomY, door, elapsed, travelSeconds;
        Transform car;
        PropAudioBinder liftDriveAudio;
        int doorAudioDirection;
        internal PropAudioBinder DriveAudio=>liftDriveAudio;
        internal bool ActualTravelAudioRequested=>liftDriveAudio&&liftDriveAudio.Powered;
        readonly Transform[] leaves = new Transform[6];  // car, upper landing, lower landing
        TextMesh destination, carLevel, upperLevel, lowerLevel;
        internal Interaction UpperCall { get; private set; }
        internal Interaction LowerCall { get; private set; }
        internal Interaction CarControl { get; private set; }
        internal bool IsMoving => phase != Phase.Docked;
        internal bool RequestedUpper => targetUpper;
        internal bool IsOpen(bool upper) => phase == Phase.Docked && atUpper == upper && door >= .999f;
        internal Vector3 UpperStop => transform.position;
        internal Vector3 LowerStop => transform.TransformPoint(new Vector3(0,bottomY,0));
        internal Vector3 Floor => car.position;
        internal Vector3 HallPoint(bool upper) => transform.TransformPoint(new Vector3(0,upper ? 0 : bottomY,-3.15f));
        internal Vector3 DoorwayPoint(bool upper) => transform.TransformPoint(new Vector3(0,upper ? 0 : bottomY,-1.62f));

        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);

        internal void Build(IndustrialArt a, SectorGame game, int site, float lower, bool initiallyUpper)
        {
            bottomY=lower; atUpper=targetUpper=initiallyUpper; phase=Phase.Docked; door=1;
            var enamel=a.Paint("#5B7369",.56f);
            var lining=a.Paint("#9B9A83",.64f);
            float top=2.95f, foot=bottomY-.48f, mid=(foot+top)*.5f, height=top-foot;

            // Rail enclosure: visible stanchions with independently solid continuous guards.
            for(int side=-1;side<=1;side+=2)
            {
                for(int end=-1;end<=1;end+=2)
                    a.Box(transform,"Стойка шахты",V(side*1.72f,mid,end*1.69f),V(.11f,height,.12f),a.Beam,true);
                Guard(transform,V(side*1.77f,mid,0),V(.06f,height,3.54f));
                a.Box(transform,"Направляющая",V(side*1.64f,mid,.94f),V(.065f,height,.13f),a.Metal);
                a.Box(transform,"Шахтный трос",V(side*.51f,mid,1.66f),V(.035f,height,.035f),a.Rubber);
            }
            Guard(transform,V(0,mid,1.76f),V(3.54f,height,.07f));
            float between=-(bottomY+2.55f);
            if(between>0) Guard(transform,V(0,-between*.5f,-1.72f),V(3.54f,between,.08f));
            a.Box(transform,"Дно приямка",V(0,foot-.11f,0),V(3.5f,.22f,3.5f),a.Concrete,true);

            // One mesh for all grille bars: long shafts should not cost hundreds of separate draws.
            var beams=new List<CombineInstance>();
            var sample=a.Box(transform,"Обрешётка",Vector3.zero,Vector3.one,a.Metal);
            var cube=sample.GetComponent<MeshFilter>().sharedMesh;
            System.Action<Vector3,Vector3> bar=(p,s)=>beams.Add(new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(p,Quaternion.identity,s)});
            for(int i=-3;i<=3;i++)
            {
                float v=i*.43f;
                bar(V(v,mid,1.73f),V(.035f,height,.04f));
                for(int side=-1;side<=1;side+=2)bar(V(side*1.74f,mid,v),V(.04f,height,.035f));
                if(between>0)bar(V(v,-between*.5f,-1.72f),V(.035f,between,.04f));
            }
            for(float y=foot+.33f;y<top;y+=1.17f)
            {
                bar(V(0,y,1.73f),V(3.48f,.05f,.06f));
                for(int side=-1;side<=1;side+=2)bar(V(side*1.74f,y,0),V(.06f,.05f,3.46f));
                if(y>bottomY+2.55f&&y<0)bar(V(0,y,-1.72f),V(3.48f,.05f,.06f));
            }
            grilleMesh=new Mesh{name="Решётчатая шахта"};
            grilleMesh.CombineMeshes(beams.ToArray(),true,true);
            sample.GetComponent<MeshFilter>().sharedMesh=grilleMesh;
            var sampleCollider=sample.GetComponent<Collider>(); if(sampleCollider) sampleCollider.enabled=false;

            car=IndustrialArt.Group(transform,"Кабина",V(0,atUpper?0:bottomY,0));
            liftDriveAudio=PropAudioBinder.Bind(car,RustPropAudioKind.ElevatorDrive,false);
            a.Box(car,"Несущая платформа",V(0,-.105f,0),V(3.16f,.21f,3.24f),a.Metal,true);
            a.Box(car,"Порог",V(0,.015f,-1.46f),V(1.95f,.03f,.25f),a.Amber);
            a.Box(car,"Крыша кабины",V(0,2.58f,0),V(3.14f,.13f,3.16f),a.Beam,true);
            a.Box(car,"Плафон",V(0,2.496f,.2f),V(.28f,.04f,1.35f),a.White);
            a.Lamp(car,V(0,2.31f,.08f),new Color(.83f,.92f,.76f),5.0f,1.65f);
            for(int side=-1;side<=1;side+=2)
            {
                a.Box(car,"Панель кабины",V(side*1.51f,.54f,0),V(.12f,1.08f,3.12f),enamel,true);
                Guard(car,V(side*1.51f,1.75f,0),V(.1f,1.44f,3.12f));
                for(int k=-2;k<=2;k++)
                    a.Box(car,"Переплёт окна",V(side*1.51f,1.78f,k*.64f),V(.07f,1.45f,.045f),a.Metal);
                a.Box(car,"Поручень",V(side*1.40f,.95f,0),V(.06f,.07f,2.63f),a.Amber);
                a.Box(car,"Косяк",V(side*1.23f,1.18f,-1.49f),V(.59f,2.36f,.10f),enamel,true);
            }
            a.Box(car,"Задняя стенка",V(0,1.25f,1.52f),V(3.07f,2.5f,.12f),enamel,true);
            a.Box(car,"Фартук панели",V(0,1.43f,1.435f),V(2.84f,1.60f,.025f),lining);
            a.Box(car,"Маршрутная панель",V(0,1.61f,1.395f),V(1.7f,.73f,.06f),a.Beam);
            carLevel=IndustrialArt.Sign(car,"01",V(0,1.76f,1.348f),.094f,Color.white);
            destination=IndustrialArt.Sign(car,"",V(0,1.48f,1.348f),.053f,new Color(.70f,1,.75f));
            a.Box(car,"Кнопочный пульт",V(.94f,1.30f,1.345f),V(.31f,.42f,.09f),a.Metal);
            a.Box(car,"Кнопка этажа",V(.94f,1.30f,1.284f),V(.15f,.14f,.04f),a.Green);
            CarControl=game.Attach(car,V(.91f,1.32f,1.16f),"Пульт лифта",ActionKind.MetroLift,"metro_lift_"+site,"cab","",site);

            Doors(a,car,0,0,-1.48f,enamel);
            for(int i=0;i<2;i++)
            {
                bool upper=i==0; float y=upper?0:bottomY;
                Doors(a,transform,upper?2:4,y,-1.70f,a.Metal);
                for(int side=-1;side<=1;side+=2)
                    a.Box(transform,"Портал лифта",V(side*1.33f,y+1.23f,-1.70f),V(.81f,2.46f,.17f),a.Beam,true);
                a.Box(transform,"Наддверная балка",V(0,y+2.55f,-1.70f),V(3.54f,.27f,.20f),a.Metal,true);
                a.Box(transform,"Индикатор этажа",V(0,y+2.60f,-1.82f),V(1.65f,.29f,.07f),a.Beam);
                var sign=IndustrialArt.Sign(transform,"",V(0,y+2.6f,-1.87f),.063f,Color.white);
                if(upper)upperLevel=sign;else lowerLevel=sign;
                a.Box(transform,"Пост вызова",V(1.28f,y+1.33f,-1.82f),V(.30f,.46f,.12f),enamel);
                a.Box(transform,"Кнопка вызова",V(1.28f,y+1.32f,-1.91f),V(.14f,.14f,.06f),a.Amber);
                var h=game.Attach(transform,V(1.28f,y+1.34f,-2.02f),"Вызвать лифт",ActionKind.MetroLift,"metro_lift_"+site,upper?"upper":"lower","",site);
                if(upper) UpperCall=h; else LowerCall=h;
            }
            SetDoors();
            SetLabels();
        }
        Mesh grilleMesh;
        void OnDestroy() { if(grilleMesh) Destroy(grilleMesh); }
        void OnDisable(){if(liftDriveAudio)liftDriveAudio.SetPowered(false);doorAudioDirection=0;}

        static void Guard(Transform root,Vector3 pos,Vector3 size)
        {
            var block = IndustrialArt.Group(root,"Ограждение",pos).gameObject;
            block.layer=8;
            block.AddComponent<BoxCollider>().size=size;
        }

        void Doors(IndustrialArt a,Transform parent,int first,float y,float z,Material material)
        {
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                var leaf=IndustrialArt.Group(parent,"Сдвижная створка",V(side*.46f,y,z));
                leaves[first+i]=leaf;
                var panel=a.Box(leaf,"Полотно",V(0,1.20f,0),V(.92f,2.40f,.075f),material,true);
                // Overlap the two physical leaves at the seam (float precision on the large map).
                panel.GetComponent<BoxCollider>().size=V(1.05f,1,1);
                a.Box(leaf,"Смотровое стекло",V(0,1.64f,-.044f),V(.54f,.31f,.015f),a.Rubber);
                a.Box(leaf,"Контрастная кромка",V(-side*.404f,1.20f,-.045f),V(.042f,2.24f,.014f),a.Amber);
            }
        }

        void SetDoors()
        {
            for(int i=0;i<leaves.Length;i++)
            {
                float openness=i<2?door:((i<4)==atUpper?door:0);
                var leaf=leaves[i];
                var p=leaf.localPosition;
                p.x=((i%2)==0?-1f:1f)*(.46f+.89f*openness);
                leaf.localPosition=p;
            }
            Physics.SyncTransforms();
        }

        void SetLabels()
        {
            string upper="ВЕСТИБЮЛЬ",lower="ПЛАТФОРМА";
            string mark=phase==Phase.Travel?(targetUpper?"▲":"▼"):(atUpper?"01":"−1");
            carLevel.text=mark; upperLevel.text="ЛИФТ   "+mark; lowerLevel.text="ЛИФТ   "+mark;
            destination.text=phase==Phase.Docked?(atUpper?"ВНИЗ • "+lower:"ВВЕРХ • "+upper):(targetUpper?upper:lower);
            CarControl.Label=phase==Phase.Docked?(atUpper?"Лифт: спуститься на платформу":"Лифт: подняться на поверхность"):"Лифт в пути";
            UpperCall.Label=IsOpen(true)?"Лифт открыт: войдите":"Вызвать лифт в вестибюль";
            LowerCall.Label=IsOpen(false)?"Лифт открыт: войдите":"Вызвать лифт на платформу";
        }

        bool InCab(Vector3 feet)
        {
            Vector3 p=car.InverseTransformPoint(feet);
            return Mathf.Abs(p.x)<1.50f && p.z>=-1.42f && p.z<1.53f && p.y>-.36f && p.y<2.10f;
        }

        bool Obstructed(CharacterController rider)
        {
            if(!rider || !rider.enabled) return false;
            Vector3 p=car.InverseTransformPoint(rider.transform.position);
            return Mathf.Abs(p.x)<1.12f && Mathf.Abs(p.z+1.59f)<rider.radius+.10f && p.y>-.35f && p.y<2.4f;
        }

        internal string Press(Interaction prompt,Vector3 feet)
        {
            if(!prompt || (prompt!=CarControl && prompt!=UpperCall && prompt!=LowerCall)) return null;
            Vector3 hand=feet+Vector3.up*1.25f;
            if((hand-prompt.transform.position).sqrMagnitude>4f*4f) return null;
            if(IsMoving) return "Лифт в пути";
            bool to;
            if(prompt==CarControl){if(!InCab(feet)) return "Войдите в кабину лифта";to=!atUpper;}
            else to=prompt==UpperCall;
            if(to==atUpper) return "Лифт на этаже. Войдите в кабину";
            targetUpper=to;phase=Phase.Closing;elapsed=0;SetLabels();
            return prompt==CarControl?(to?"Подъём в вестибюль":"Спуск на платформу"):"Лифт вызван";
        }

        void DoorSound(float oldDoor)
        {
            float delta=door-oldDoor;
            int direction=delta>.00001f?1:delta<-.00001f?-1:0;
            if(direction==doorAudioDirection)return;
            doorAudioDirection=direction;
            if(direction==0||!car)return;
            RustFullAudioRuntime.WorldEvent(direction>0?RustAudioCue.LiftDoorOpen:RustAudioCue.LiftDoorClose,
                car.TransformPoint(V(0,1.10f,-1.48f)),.66f,16f);
        }

        internal void Step(float dt, CharacterController rider)
        {
            while(dt>.000001f && IsMoving)
            {
                float t=Mathf.Min(.05f,dt); dt-=t;
                if(phase==Phase.Closing)
                {
                    float oldDoor=door;
                    door=Mathf.MoveTowards(door,Obstructed(rider)?1:0,t*1.6f);
                    SetDoors();
                    DoorSound(oldDoor);
                    if(door<=0)
                    {
                        phase=Phase.Travel; elapsed=0;
                        doorAudioDirection=0;
                        travelSeconds=Mathf.Max(1f,Mathf.Abs(bottomY)/5.3f+1.1f);
                        SetLabels();
                    }
                }
                else if(phase==Phase.Travel)
                {
                    elapsed+=t;
                    float progress=Mathf.Clamp01(elapsed/travelSeconds);
                    float curve=progress*progress*(3f-2f*progress);
                    float y=targetUpper?Mathf.Lerp(bottomY,0,curve):Mathf.Lerp(0,bottomY,curve);
                    float dy=y-car.localPosition.y;
                    if(liftDriveAudio&&Mathf.Abs(dy)>.00001f)liftDriveAudio.SetPowered(true);
                    bool carry=rider && rider.enabled && InCab(rider.transform.position);
                    // Carry upwards before raising the floor, downwards after lowering it.
                    if(carry && dy>0) rider.Move(Vector3.up*dy);
                    car.localPosition=V(0,y,0);
                    Physics.SyncTransforms();
                    if(carry && dy<0) rider.Move(Vector3.up*dy);
                    if(progress>=1) {if(liftDriveAudio)liftDriveAudio.SetPowered(false);atUpper=targetUpper;phase=Phase.Opening;doorAudioDirection=0;SetLabels();}
                }
                else if(phase==Phase.Opening)
                {
                    float oldDoor=door;
                    door=Mathf.MoveTowards(door,1,t*1.6f);
                    SetDoors();
                    DoorSound(oldDoor);
                    if(door>=1){phase=Phase.Docked;doorAudioDirection=0;SetLabels();}
                }
            }
        }
    }
}
