using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    [Serializable] internal sealed class Scp914Record
    {
        public string key;
        public int mode;
        // 0 empty, 1 paid input locked, 2 processed output waiting for pickup.
        public int phase;
    }
    internal sealed partial class ScpInteractiveSave
    {
        public List<Scp914Record> machines914=new List<Scp914Record>();
        public List<string> received662=new List<string>();
        public bool glasses178,mask1499Owned;
        public string mask1499Key="";
        public float influence012;
        public long pizza458AfterTicks;
        internal void NormalizeB()
        {
            machines914??=new List<Scp914Record>();received662??=new List<string>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            machines914.RemoveAll(r=>r==null||!Key(r.key)||!seen.Add(r.key)||r.mode<0||r.mode>4||r.phase<0||r.phase>2);
            if(machines914.Count>32)machines914.RemoveRange(32,machines914.Count-32);
            seen.Clear();received662.RemoveAll(k=>!Key(k)||!seen.Add(k));if(received662.Count>32)received662.RemoveRange(32,received662.Count-32);
            if(!Key(mask1499Key)){mask1499Key="";mask1499Owned=false;}
            if(float.IsNaN(influence012)||float.IsInfinity(influence012))influence012=0;
            influence012=Mathf.Clamp(influence012,0,100);
            if(pizza458AfterTicks<0||pizza458AfterTicks>DateTime.UtcNow.AddMinutes(2).Ticks)pizza458AfterTicks=0;
        }
    }

    internal sealed class Scp914Station : MonoBehaviour
    {
        internal Interaction Control,Intake,Output;
        internal Transform InToken,OutToken;
        internal bool HasImportedVisual;
        internal string StableKey=>Control?Control.Key:"";
    }

    internal sealed class Scp662Helper : MonoBehaviour
    {
        internal SectorGame Game;
        internal Interior Room;
        internal string BellKey;
        internal float Until;
        internal CharacterController Body;
        internal Interaction Use;
        internal GameObject ImportedVisual;
        internal Animator Rig;
        internal bool Greeted {get;private set;}
        internal float ActualMoveSpeed {get;private set;}
        internal const float ApproachSpeed=1.45f; // Real imported Generic walk is .92m/s at 1.6x in its controller.
        static readonly int SpeedId=Animator.StringToHash("Speed"),GreetId=Animator.StringToHash("Greet");
        internal bool HasImportedRig=>ImportedVisual&&Rig&&Rig.runtimeAnimatorController;
        internal bool Greeting=>HasImportedRig&&(Rig.GetCurrentAnimatorStateInfo(0).shortNameHash==GreetId||
            Rig.IsInTransition(0)&&Rig.GetNextAnimatorStateInfo(0).shortNameHash==GreetId);
        internal void BindImported(GameObject visual)
        {
            if(!visual)return;
            ImportedVisual=visual;Rig=visual.GetComponentInChildren<Animator>(true);
            if(!Rig||!Rig.runtimeAnimatorController){Rig=null;return;}
            bool speed=false,greet=false;
            foreach(var p in Rig.parameters)
            {speed|=p.nameHash==SpeedId&&p.type==AnimatorControllerParameterType.Float;greet|=p.nameHash==GreetId&&p.type==AnimatorControllerParameterType.Trigger;}
            if(!speed||!greet){Rig=null;return;}
            Rig.applyRootMotion=false;Rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            Rig.SetFloat(SpeedId,0);
        }
        void Update()
        {
            if(!Game||!Game.InteractiveScpAuthority||!Game.InteractiveSameRoom(Room)||Time.time>=Until)
            {Destroy(gameObject);return;}
            if(!Body||!Body.enabled||Time.deltaTime<=0)return;
            float dt=Mathf.Min(.10f,Time.deltaTime);
            var target=Game.PlayerPosition;
            var heading=Vector3.ProjectOnPlane(Room.Navigate(transform.position,target)-transform.position,Vector3.up);
            var toward=heading.sqrMagnitude>.04f?heading.normalized:Vector3.zero;
            bool close=Vector3.Distance(transform.position,target)<1.9f;
            if(close)
            {
                toward=Vector3.zero;
                if(!Greeted&&HasImportedRig)
                {
                    var face=Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
                    if(face.sqrMagnitude>.04f)transform.rotation=Quaternion.LookRotation(face);
                    // The initial greeting is an actual controller state; do not queue it again if already active.
                    if(!Greeting)Rig.SetTrigger(GreetId);
                    Greeted=true;
                }
            }
            // Do not slide the real character while its authored greeting animation is playing.
            if(Greeting)toward=Vector3.zero;
            if(toward.sqrMagnitude>.001f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(toward),dt*6);
            Vector3 before=transform.position;
            Body.Move((toward*ApproachSpeed+Vector3.down*2f)*dt);
            ActualMoveSpeed=Vector3.ProjectOnPlane(transform.position-before,Vector3.up).magnitude/dt;
            if(HasImportedRig)Rig.SetFloat(SpeedId,ActualMoveSpeed,.08f,dt);
        }
    }

    internal sealed partial class SectorGame
    {
        // Match the five recipes already shipped for 914. Phase storage means inputs
        // are physically held even across a checkpoint; outputs are not awarded twice.
        static readonly string[] R914Names={"ОЧЕНЬ ГРУБО","ГРУБО","1:1","ТОЧНО","ОЧЕНЬ ТОЧНО"};
        static readonly string[] R914Input={"cell","kit","food","scrap","sample"};
        static readonly string[] R914Output={"scrap","bandage","bandage","cell","soul"};
        static readonly int[] R914InCount={1,1,1,3,2},R914OutCount={3,2,1,1,1};
        Scp662Helper active662;
        float next662,view895Until,exposure895,notice012At;
        bool wearing1499;
        internal bool Wearing178=>state?.scpInteractive?.glasses178==true;
        internal bool Active895=>panel==Panel.Security&&Time.unscaledTime<=view895Until&&!relayDown&&blackout<=0&&
            interior!=null&&feedIndex>=0&&feedIndex<interior.Feeds.Count&&interior.Feeds[feedIndex].Lens==interior.Coffin895Lens;
        internal bool InteractiveSameRoom(Interior room)=>room!=null&&interior==room&&health>0&&panel!=Panel.Lost;

        Scp914Record Record914(string stable,bool create)
        {
            var d=InteractiveScpState;if(d==null||!ScpInteractiveSave.Key(stable))return null;
            d.machines914??=new List<Scp914Record>();
            foreach(var r in d.machines914)if(r!=null&&r.key==stable)return r;
            if(!create||!InteractiveScpAuthority||d.machines914.Count>=32)return null;
            var record=new Scp914Record{key=stable};
            d.machines914.Add(record);return record;
        }
        internal Scp914Record Read914(string key)=>Record914(key,false);

        bool Valid914(Interaction use,out Scp914Station station,out Scp914Record r,bool write)
        {
            station=interior?.Find914(use);r=null;
            if(!station||!use||Vector3.Distance(use.transform.position,EyePosition)>3.4f)return false;
            if(write&&!InteractiveAllowed())return false;
            r=Record914(station.StableKey,write);
            return !write||r!=null;
        }
        bool Set914Mode(Interaction use,int mode)
        {
            if(mode<0||mode>=R914Names.Length||!Valid914(use,out _,out var r,true)||r.phase!=0)return false;
            int old=r.mode;r.mode=mode;if(SaveInteractiveScp())return true;r.mode=old;return false;
        }
        bool Insert914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=0)return false;
            int m=r.mode,qty=R914InCount[m];string id=R914Input[m];int slot=Supplies.Slot(id);
            if(slot<0||state.pack[slot]<qty){Notice("Вход SCP-914: недостаточно материалов.");return false;}
            int old=state.pack[slot];
            if(!Spend(id,qty))return false;
            r.phase=1;
            if(!SaveInteractiveScp()){r.phase=0;state.pack[slot]=old;return false;}
            interior.Refresh914(s);Notice("SCP-914: материалы заперты во входном отсеке.");return true;
        }
        bool Process914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=1||relayDown||blackout>0)return false;
            r.phase=2;if(!SaveInteractiveScp()){r.phase=1;return false;}
            interior.Refresh914(s);Sound("relay",.55f);
            Notice("SCP-914: обработка завершена. Заберите содержимое выходного отсека.");return true;
        }
        bool Collect914(Interaction use)
        {
            if(!Valid914(use,out var s,out var r,true)||r.phase!=2)return false;
            string id=R914Output[r.mode];int qty=R914OutCount[r.mode];
            if(!CanReceiveAll(id,qty)){Notice("В рюкзаке нет места; выход останется заперт.");return false;}
            var pack=(int[])state.pack.Clone();
            var layout=state.packLayout==null?null:(int[])state.packLayout.Clone();
            var belt=state.packBelt==null?null:(int[])state.packBelt.Clone();
            int got=Receive(id,qty);
            if(got!=qty){state.pack=pack;state.packLayout=layout;state.packBelt=belt;return false;}
            r.phase=0;
            if(!SaveInteractiveScp())
            {r.phase=2;state.pack=pack;state.packLayout=layout;state.packBelt=belt;return false;}
            interior.Refresh914(s);Notice("SCP-914: выход получен.");return true;
        }
        bool Draw914Panel()
        {
            if(!Valid914(machine,out var station,out var r,false))return false;
            int mode=r?.mode??0,phase=r?.phase??0;
            Label(125,170,910,37,"SCP-914 · ВХОД / ПЕРЕКЛЮЧАТЕЛЬ / ВЫХОД",header,Moss);
            for(int i=0;i<5;i++)
                if(Button(125,220+i*58,515,45,R914Names[i],mode==i))Set914Mode(machine,i);
            string input=Supplies.Name[Supplies.Slot(R914Input[mode])]+" ×"+R914InCount[mode];
            string output=Supplies.Name[Supplies.Slot(R914Output[mode])]+" ×"+R914OutCount[mode];
            Label(680,219,430,45,"Вход: "+input,text);
            Label(680,272,430,45,"Выход: "+output,text);
            if(phase==0)
            {if(Button(680,335,430,48,"Положить во вход"))Insert914(machine);}
            else if(phase==1)
            {Label(680,328,430,38,"Вход занят и сохранён.",text,Moss);if(Button(680,379,430,48,"Запустить механизм"))Process914(machine);}
            else {Label(680,328,430,38,"Выход готов, сохранён.",text,Moss);if(Button(680,379,430,48,"Забрать выход"))Collect914(machine);}
            return true;
        }

        bool TryInteractiveScpB(Interaction item)
        {
            if(!item)return false;
            if(item.Code=="914"&&Valid914(item,out _,out _,false))
            {
                Discover("914");
                if(item.Variant==92){Collect914(item);return true;}
                machine=item;Open(Panel.Workbench);return true;
            }
            if(item.Code=="1499"&&wearing1499&&location==Location.Anomaly1499&&item.Variant==95)
            {Remove1499();return true;}
            if(item.Code=="662"&&item.Variant==96)
            {
                var helper=item.GetComponentInParent<Scp662Helper>();
                if(helper==active662)Reward662(helper);
                return true;
            }
            if(item.Code!="895"&&item.Code!="178"&&item.Code!="1499"&&item.Code!="662"&&item.Code!="012"&&item.Code!="458")
                return false;
            Discover(item.Code);
            if(!ExactInteractiveStation(item,out var station))
            {Notice("Экспонат недоступен.");return true;}
            if(item.Code=="895"){Notice("SCP-895: наблюдайте через разрешённый CCTV канал.");return true;}
            if(item.Code=="012"){Notice("SCP-012: не рассматривайте лист слишком долго.");return true;}
            if(!InteractiveAllowed())return true;
            var d=InteractiveScpState;
            switch(item.Code)
            {
                case "178":
                    bool prior=d.glasses178;d.glasses178=!prior;
                    if(!SaveInteractiveScp()){d.glasses178=prior;break;}
                    Notice(d.glasses178?"SCP-178: очки надеты; аномальные сущности видимы.":"SCP-178: очки сняты.");
                    break;
                case "1499":if(d.mask1499Owned&&d.mask1499Key!=station.Key)Notice("У вас уже есть SCP-1499.");else Wear1499(station.Key);break;
                case "662":Ring662(station);break;
                case "458":TakePizza458();break;
            }
            interior?.RefreshInteractiveScp();
            return true;
        }

        bool Wear1499(string stable)
        {
            // Existing networking encodes the previous Location enum; keep the new
            // dimension solo until a separately versioned multiplayer travel patch.
            if(LanActive||lanGuestWorld||!InteractiveAllowed()||wearing1499||location==Location.Anomaly1499||
                driving||passengerRiding||metroRiding||noclipActive||!ScpInteractiveSave.Key(stable))
            {Notice("SCP-1499: переход в это измерение доступен в одиночном мире.");return false;}
            if(Indoor&& (location==Location.Pocket||location==Location.Maze))
            {Notice("Снимите другие пространственные эффекты перед использованием.");return false;}
            var d=InteractiveScpState;
            bool old=d.mask1499Owned;string oldKey=d.mask1499Key;d.mask1499Owned=true;d.mask1499Key=stable;
            if(!SaveInteractiveScp()){d.mask1499Owned=old;d.mask1499Key=oldKey;return false;}
            wearing1499=true;Open(null);
            MoveTo(Location.Anomaly1499,stable+"/dimension");
            if(location!=Location.Anomaly1499){wearing1499=false;return false;}return true;
        }
        void ResetInteractiveBTransient()
        {wearing1499=false;view895Until=exposure895=0;next662=notice012At=0;if(active662)Destroy(active662.gameObject);active662=null;}
        void VitalsInteractiveB()
        {
            var d=state?.scpInteractive;if(d==null)return;
            if(d.glasses178&&Button(370,567,190,49,"Снять SCP-178")&&InteractiveAllowed())
            {d.glasses178=false;if(!SaveInteractiveScp())d.glasses178=true;interior?.RefreshInteractiveScp();}
            if(wearing1499&&location==Location.Anomaly1499){if(Button(566,567,210,49,"Снять SCP-1499"))Remove1499();}
            else if(d.mask1499Owned&&ScpInteractiveSave.Key(d.mask1499Key)&&Button(566,567,210,49,"Надеть SCP-1499"))Wear1499(d.mask1499Key);
        }
        bool Remove1499()
        {
            if(!wearing1499||location!=Location.Anomaly1499||previous.Count==0)return false;
            wearing1499=false;Open(null);Leave();Notice("SCP-1499: возврат к сохранённой точке входа.");
            return true;
        }
        bool Ring662(ScpInteractiveStation station)
        {
            if(!InteractiveScpAuthority||Time.time<next662||active662)
            {Notice("Помощник ещё занят.");return false;}
            next662=Time.time+45;
            var clip=Resources.Load<AudioClip>("Sector17/SCPInteractive/662Bell");
            if(clip)
            {
                // The verified CC0 recording is emitted by the actual bell station, not ambient music or a synthesized effect.
                var sound=station.GetComponent<AudioSource>();if(!sound)sound=station.gameObject.AddComponent<AudioSource>();
                sound.playOnAwake=false;sound.loop=false;sound.clip=clip;sound.volume=.65f;sound.spatialBlend=1f;
                sound.rolloffMode=AudioRolloffMode.Logarithmic;sound.minDistance=.8f;sound.maxDistance=16f;sound.Play();
            }
            active662=interior.Spawn662(station);
            Notice(active662?"Помощник SCP-662 ожидает просьбу.":"Здесь нет свободного места для помощника.");
            return active662;
        }
        bool Reward662(Scp662Helper helper)
        {
            if(!InteractiveAllowed()||!helper||helper!=active662||Vector3.Distance(PlayerPosition,helper.transform.position)>3.2f)return false;
            var d=InteractiveScpState;
            d.received662??=new List<string>();
            if(d.received662.Contains(helper.BellKey)||d.received662.Count>=32)
            {Notice("SCP-662 уже выполнил просьбу об этой поставке.");Destroy(helper.gameObject);active662=null;return false;}
            if(!CanReceiveAll("bandage",1)){Notice("В рюкзаке нет места.");return false;}
            var pack=(int[])state.pack.Clone();var layout=state.packLayout==null?null:(int[])state.packLayout.Clone();
            var belt=state.packBelt==null?null:(int[])state.packBelt.Clone();
            if(Receive("bandage",1)!=1){state.pack=pack;state.packLayout=layout;state.packBelt=belt;return false;}
            d.received662.Add(helper.BellKey);
            if(!SaveInteractiveScp())
            {d.received662.Remove(helper.BellKey);state.pack=pack;state.packLayout=layout;state.packBelt=belt;return false;}
            Notice("SCP-662 принёс один бинт.");Destroy(helper.gameObject);active662=null;return true;
        }
        bool TakePizza458()
        {
            var d=InteractiveScpState;long now=DateTime.UtcNow.Ticks;
            if(now<d.pizza458AfterTicks){Notice("SCP-458: подождите следующую порцию.");return false;}
            if(!CanReceiveAll("food",1)){Notice("В рюкзаке нет места.");return false;}
            var pack=(int[])state.pack.Clone();var layout=state.packLayout==null?null:(int[])state.packLayout.Clone();
            var belt=state.packBelt==null?null:(int[])state.packBelt.Clone();
            long old=d.pizza458AfterTicks;d.pizza458AfterTicks=DateTime.UtcNow.AddSeconds(12).Ticks;
            if(Receive("food",1)!=1||!SaveInteractiveScp())
            {d.pizza458AfterTicks=old;state.pack=pack;state.packLayout=layout;state.packBelt=belt;return false;}
            Notice("SCP-458: получена порция еды.");return true;
        }

        // Visual distortion only when a delivered selected frame actually contains
        // the coffin; stable low-frequency bars, no rapid flashing or music.
        void Observe895Feed(Camera camera,Transform lens)
        {
            var coffin=interior?.FindInteractiveScp("895");
            if(!coffin||!camera||!lens||lens!=interior.Coffin895Lens)return;
            var point=coffin.Visual.transform.position+Vector3.up*.25f;
            var v=camera.WorldToViewportPoint(point);
            if(v.z<camera.nearClipPlane||v.z>camera.farClipPlane||v.x<0||v.x>1||v.y<0||v.y>1)return;
            if(Physics.Linecast(camera.transform.position,point,1<<8,QueryTriggerInteraction.Ignore))return;
            if(Time.unscaledTime>view895Until+.35f)exposure895=0;
            view895Until=Time.unscaledTime+.26f;exposure895=Mathf.Min(8,exposure895+.12f);
            // The UI can be paused in solo; delivered-frame consequence uses the
            // same local validated spectator, and never modifies a remote player's HP.
            if(exposure895>2&&!creativeMode&&InteractiveScpAuthority)
            {health=Mathf.Max(1,health-.075f);hitFlash=Mathf.Max(hitFlash,.12f);}
        }
        void Draw895Glitch(Rect image)
        {
            if(panel!=Panel.Security||Time.unscaledTime>view895Until||relayDown||blackout>0||
                interior==null||feedIndex<0||feedIndex>=interior.Feeds.Count||
                interior.Feeds[feedIndex].Lens!=interior.Coffin895Lens)return;
            float t=Time.unscaledTime*.6f;
            for(int i=0;i<7;i++)
            {
                float y=image.y+Mathf.Repeat(i*61f+t*20f,image.height-8);
                Fill(new Rect(image.x+8,y,image.width-16,3+i%3),new Color(.14f,.27f,.26f,.22f));
            }
            Label(image.x+12,image.y+image.height-39,image.width-24,28,"SCP-895 // ПОМЕХИ КАНАЛА",small,Signal);
        }
        void TickInteractiveB(float dt)
        {
            if(Time.unscaledTime>view895Until)exposure895=Mathf.Max(0,exposure895-dt*1.6f);
            var data=InteractiveScpState;
            if(data==null||!InteractiveScpAuthority||creativeMode||noclipActive)return;
            var paper=interior?.FindInteractiveScp("012");
            bool looking=paper&&Vector3.Distance(PlayerPosition,paper.transform.position)<4f&&
                CanSee(paper.Visual.transform.position,.90f);
            if(looking)
            {
                data.influence012=Mathf.Min(100,data.influence012+dt*9f);
                energy=Mathf.Max(0,energy-dt*(.45f+data.influence012*.012f));
                if(Time.time>=notice012At){notice012At=Time.time+2.6f;Notice("SCP-012: навязчивое внимание. Отведите взгляд.");}
            }
            else data.influence012=Mathf.Max(0,data.influence012-dt*13f);
            // No score/notation, music, or audio is generated or reproduced.
        }
    }

    internal sealed partial class Interior
    {
        readonly List<Scp914Station> roster914Stations=new List<Scp914Station>(8);
        internal Transform Coffin895Lens;
        internal int Imported294Count {get;private set;}
        bool MountImportedLegacyMachine(Transform display,string code)
        {
            if(code!="914"&&code!="294")return false;
            var prefab=Resources.Load<GameObject>("Sector17/SCPInteractive/"+code);
            if(!prefab)return false;
            // Old station has authored pedestal/collider and interactions. Swap only its model renderers;
            // do not alter collision volumes, routes, stable keys or the 294 drinks logic.
            var old=display.GetComponentsInChildren<Renderer>(true);
            var model=UnityEngine.Object.Instantiate(prefab,display,false);
            model.name="SCP-"+code+" | licensed imported model";
            model.transform.localPosition=Vector3.up*.86f;model.transform.localRotation=Quaternion.identity;
            // Verified physical imported bounds: 914 3.90×3.51×2.75m; 294 .907×1.850×.846m.
            // Fit to the old .82×.98×.54m exhibit envelope without enlarging the established colliders.
            model.transform.localScale=Vector3.one*(code=="914"?.195f:.525f);
            bool valid=model.GetComponentInChildren<MeshRenderer>(true)!=null;
            if(!valid){model.SetActive(false);UnityEngine.Object.Destroy(model);return false;}
            foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var rb in model.GetComponentsInChildren<Rigidbody>(true))rb.isKinematic=true;
            foreach(var renderer in old)if(renderer)renderer.enabled=false;
            if(code=="294")Imported294Count++;
            return true;
        }

        void AttachScp914(Transform display,Interaction primary,bool importedVisual)
        {
            var s=display.gameObject.AddComponent<Scp914Station>();s.Control=primary;s.HasImportedVisual=importedVisual;
            var left=IndustrialArt.Group(display,"914 | intake",new Vector3(-.60f,.91f,-.27f));
            var right=IndustrialArt.Group(display,"914 | output",new Vector3(.60f,.91f,-.27f));
            art.Box(left,"Входной отсек",Vector3.zero,new Vector3(.34f,.09f,.42f),art.Beam);
            art.Box(right,"Выходной отсек",Vector3.zero,new Vector3(.34f,.09f,.42f),art.Beam);
            IndustrialArt.Sign(left,"IN",new Vector3(0,.15f,-.22f),.065f,Color.white);
            IndustrialArt.Sign(right,"OUT",new Vector3(0,.15f,-.22f),.065f,Color.white);
            s.InToken=art.Facet(left,"Материалы внутри",Vector3.up*.13f,Vector3.one*.18f,art.Amber).transform;
            s.OutToken=art.Facet(right,"Готовый результат",Vector3.up*.13f,Vector3.one*.18f,art.Green).transform;
            s.Intake=game.Attach(left,Vector3.up*.10f,"SCP-914: вход",ActionKind.Exhibit,primary.Key+"/intake","914",variant:91);
            s.Output=game.Attach(right,Vector3.up*.10f,"SCP-914: забрать выход",ActionKind.Exhibit,primary.Key+"/output","914",variant:92);
            roster914Stations.Add(s);Refresh914(s);
        }
        internal Scp914Station First914()=>roster914Stations.Count>0?roster914Stations[0]:null;
        internal Scp914Station Find914(Interaction use)
        {
            for(int i=0;i<roster914Stations.Count;i++)
            {var s=roster914Stations[i];if(s&&(s.Control==use||s.Intake==use||s.Output==use))return s;}
            return null;
        }
        internal void Refresh914(Scp914Station s)
        {
            if(!s)return;int phase=game.Read914(s.StableKey)?.phase??0;
            s.InToken.gameObject.SetActive(phase==1);s.OutToken.gameObject.SetActive(phase==2);
            s.Intake.Label=phase==1?"SCP-914: вход занят":"SCP-914: вход";
            s.Output.Label=phase==2?"SCP-914: забрать выход":"SCP-914: выход пуст";
        }

        void BuildInteractiveScpBatchB(Transform service,Transform medical)
        {
            var coffin=AddInteractiveStation(service,CPos(-4.9f,0,-6.5f),"895","SCP-895: досье");
            if(coffin)
            {
                if(!coffin.HasImportedVisual)
                {
                    art.Box(coffin.Visual.transform,"Гроб (временная модель)",Vector3.up*.23f,new Vector3(.65f,.38f,1.52f),art.Timber);
                    art.Facet(coffin.Visual.transform,"Крышка",Vector3.up*.45f,new Vector3(.68f,.13f,1.52f),art.Timber);
                }
                Coffin895Lens=Node(service,"895 | authorized CCTV lens",-4.9f,2.45f,-9.6f);
                Coffin895Lens.LookAt(coffin.Visual.transform.position+Vector3.up*.3f);
                Feeds.Add(new SecurityFeed("895 | риск помех",Coffin895Lens));
            }
            var glasses=AddInteractiveStation(medical,CPos(-4.6f,0,-1.1f),"178","SCP-178: надеть / снять очки");
            if(glasses&&!glasses.HasImportedVisual)
            {
                for(int s=-1;s<=1;s+=2)art.Box(glasses.Visual.transform,"Линза",new Vector3(s*.10f,.13f,0),new Vector3(.17f,.12f,.045f),s<0?art.Red:art.Paint("#456DA1"));
                art.Box(glasses.Visual.transform,"Оправа",new Vector3(0,.15f,.01f),new Vector3(.39f,.025f,.05f),art.Rubber);
            }
            var mask=AddInteractiveStation(medical,CPos(4.5f,0,-1.1f),"1499","SCP-1499: надеть противогаз");
            if(mask&&!mask.HasImportedVisual)
            {
                art.Round(mask.Visual.transform,Vector3.up*.24f,new Vector3(.33f,.41f,.25f),art.Rubber);
                art.Round(mask.Visual.transform,new Vector3(0,.14f,-.19f),Vector3.one*.18f,art.Metal);
            }
            var bell=AddInteractiveStation(medical,CPos(9.7f,0,-1.5f),"662","SCP-662: позвонить");
            if(bell&&!bell.HasImportedVisual)art.Round(bell.Visual.transform,Vector3.up*.15f,new Vector3(.21f,.31f,.21f),art.Metal);
            var paper=AddInteractiveStation(medical,CPos(-9.8f,0,-1.6f),"012","SCP-012: предупреждение");
            if(paper&&!paper.HasImportedVisual)
            {
                art.Box(paper.Visual.transform,"Абстрактный лист — без нот/партитуры",Vector3.up*.04f,new Vector3(.43f,.04f,.59f),art.White);
                for(int i=0;i<5;i++)
                {
                    var q=art.Facet(paper.Visual.transform,"Абстрактное пятно",new Vector3((i%3-1)*.09f,.068f,(i-2)*.08f),
                        new Vector3(.09f,.006f,.07f),art.Red);q.transform.localRotation=Quaternion.Euler(0,23*i,0);
                }
            }
            var pizza=AddInteractiveStation(service,CPos(-9.3f,0,-6.7f),"458","SCP-458: взять порцию");
            if(pizza&&!pizza.HasImportedVisual)art.Box(pizza.Visual.transform,"Нейтральная коробка",Vector3.up*.08f,new Vector3(.37f,.15f,.37f),art.Timber);
        }

        void RefreshInteractiveBVisual(ScpInteractiveStation station,ScpInteractiveSave data)
        {
            if(station.Code=="178"){station.Visual.SetActive(!data.glasses178);station.Use.Label=data.glasses178?"SCP-178: снять очки":"SCP-178: надеть очки";}
            if(station.Code=="1499"){bool owned=data.mask1499Owned&&data.mask1499Key==station.Key;station.Visual.SetActive(!owned);station.Use.Label=owned?"SCP-1499: надеть имеющуюся маску":"SCP-1499: взять и надеть противогаз";}
        }
        internal Scp662Helper Spawn662(ScpInteractiveStation bell)
        {
            if(!bell||!game.InteractiveScpAuthority)return null;
            Vector3 at=default;bool found=false;
            foreach(var dir in new[]{Vector3.back,Vector3.right,Vector3.left,Vector3.forward})
            {
                var guess=bell.transform.position+dir*1.9f;
                if(!Physics.Raycast(guess+Vector3.up*1.2f,Vector3.down,out var floor,2.5f,1<<8,QueryTriggerInteraction.Ignore))continue;
                guess=floor.point+Vector3.up*.045f;
                if(Mathf.Abs(guess.y-bell.transform.position.y)>1f||
                    Physics.CheckCapsule(guess+Vector3.up*.36f,guess+Vector3.up*1.43f,.28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                at=guess;found=true;break;
            }
            if(!found)return null;
            var node=IndustrialArt.Group(root,"662 | temporary helper",at-root.position);
            var helper=node.gameObject.AddComponent<Scp662Helper>();
            helper.Game=game;helper.Room=this;helper.BellKey=bell.Key;helper.Until=Time.time+45;
            var prefab=Resources.Load<GameObject>("Sector17/SCPInteractive/662Helper");
            if(prefab)
            {
                var real=UnityEngine.Object.Instantiate(prefab,node,false);
                foreach(var collider in real.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var rb in real.GetComponentsInChildren<Rigidbody>(true))rb.isKinematic=true;
                helper.BindImported(real);
            }
            else {var placeholder=DClassArt.Build(art,node,0,1,0);placeholder.name="662 helper [PLACEHOLDER MODEL]";}
            helper.Body=node.gameObject.AddComponent<CharacterController>();helper.Body.height=1.76f;
            helper.Body.radius=.28f;helper.Body.center=Vector3.up*.88f;helper.Body.stepOffset=.25f;
            helper.Use=game.Attach(node,Vector3.up*1.15f,"SCP-662: попросить бинт",ActionKind.Exhibit,bell.Key+"/helper","662",variant:96);
            return helper;
        }

        // Bounded, deterministic, separate Location. The previous stack is the return
        // point, so no change to 106 Pocket, Maze, 3008 or world generator. No imported
        // 1499-1 creature is claimed while the licensed model is absent.
        void Build1499Dimension()
        {
            art.Box(root,"1499 dimension floor",new Vector3(0,-.18f,0),new Vector3(39,.36f,39),art.Paint("#53565A",.88f,0,Stock.Masonry),true);
            foreach(int side in new[]{-1,1})
            {
                art.Box(root,"Dimension limit",new Vector3(side*19.5f,2.2f,0),new Vector3(.6f,4.4f,39),art.Concrete,true);
                art.Box(root,"Dimension limit",new Vector3(0,2.2f,side*19.5f),new Vector3(39,4.4f,.6f),art.Concrete,true);
            }
            var random=new System.Random(interiorSeed);
            for(int i=0;i<19;i++)
            {
                float x=(float)random.NextDouble()*30-15,z=(float)random.NextDouble()*30-15;
                if(x*x+z*z<30)continue;
                float h=3+random.Next(0,7);
                art.Box(root,"1499 | distant silhouette",new Vector3(x,h*.5f,z),
                    new Vector3(1.0f,h,1.0f),art.Paint("#33353D"),true);
            }
            var marker=IndustrialArt.Group(root,"1499 | return",new Vector3(0,0,2.1f));
            art.Box(marker,"Возвратный ориентир",new Vector3(0,.5f,0),Vector3.one,art.Beam,true);
            IndustrialArt.Sign(marker,"СНЯТЬ SCP-1499",new Vector3(0,.8f,-.54f),.093f,Color.white);
            game.Attach(marker,new Vector3(0,1.1f,-.53f),"Снять SCP-1499",ActionKind.Exhibit,key+"/return","1499",variant:95);
            lights.Add(art.Lamp(root,new Vector3(0,5,0),new Color(.54f,.66f,.84f),16,2.3f));
        }
    }
}