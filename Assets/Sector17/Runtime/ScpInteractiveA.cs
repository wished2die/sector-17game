using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Additive optional data. No existing item ID, save version, or faction key changes.
    [Serializable] internal sealed class Scp079ControlRecord
    {
        public string key;
        public bool doorOpen;
        public bool lampOn=true;
    }
    [Serializable] internal sealed partial class ScpInteractiveSave
    {
        public string mask035="";
        public float maskExposure;
        public bool crystal409;
        public float crystalProgress;
        public List<string> used500=new List<string>();
        public List<Scp079ControlRecord> controls079=new List<Scp079ControlRecord>();
        internal static bool Key(string k)=>!string.IsNullOrEmpty(k)&&k.Length<=160;
        internal void Normalize()
        {
            if(!Key(mask035))mask035="";
            maskExposure=Finite(maskExposure,120);crystalProgress=Finite(crystalProgress,100);
            if(!crystal409)crystalProgress=0;
            used500??=new List<string>();controls079??=new List<Scp079ControlRecord>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            used500.RemoveAll(k=>!Key(k)||!seen.Add(k));if(used500.Count>64)used500.RemoveRange(64,used500.Count-64);
            NormalizeB();
            seen.Clear();
            controls079.RemoveAll(r=>r==null||!Key(r.key)||!seen.Add(r.key));
            if(controls079.Count>32)controls079.RemoveRange(32,controls079.Count-32);
        }
        static float Finite(float f,float max)=>float.IsNaN(f)||float.IsInfinity(f)?0:Mathf.Clamp(f,0,max);
    }

    // One scoped authored station. Imported visual prefab can replace the explicit
    // placeholder without changing the interaction/saved key/physics.
    internal sealed class ScpInteractiveStation : MonoBehaviour
    {
        internal string Code,Key;
        internal GameObject Visual;
        internal Interaction Use;
        internal Collider CrystalTouch;
        internal Door TestDoor;
        internal Collider TestDoorCollider;
        internal Light TestLamp;
        internal bool HasImportedVisual;
    }

    internal sealed partial class SectorGame
    {
        internal bool InteractiveScpAuthority=>!lanGuestWorld&&(!LanActive||LanIsHost);
        internal ScpInteractiveSave InteractiveScpState
        {
            get
            {
                if(state==null)return null;
                return state.scpInteractive??=new ScpInteractiveSave();
            }
        }
        float scpStatusSaveAt;
        bool SaveInteractiveScp()=>InteractiveScpAuthority&&WriteCurrentCheckpoint();

        // All gameplay mutations below are host/solo only. Existing LAN message
        // layouts are unchanged; guest UI can read but cannot actuate these devices.
        bool InteractiveAllowed()
        {
            if(InteractiveScpAuthority)return true;
            Notice("Изменения SCP доступны владельцу мира.");return false;
        }
        internal Scp079ControlRecord Find079(string key,bool create)
        {
            var data=InteractiveScpState;
            if(data==null||!ScpInteractiveSave.Key(key))return null;
            data.controls079??=new List<Scp079ControlRecord>();
            foreach(var r in data.controls079)if(r!=null&&r.key==key)return r;
            if(!create||!InteractiveScpAuthority||data.controls079.Count>=32)return null;
            var entry=new Scp079ControlRecord{key=key,lampOn=true};
            data.controls079.Add(entry);return entry;
        }

        bool ExactInteractiveStation(Interaction item,out ScpInteractiveStation station)
        {
            station=interior?.FindInteractiveScp(item);
            return station&&station.Use==item&&item&&
                Vector3.Distance(item.transform.position,EyePosition)<=3.40f;
        }

        bool TryInteractiveScp(Interaction item)
        {
            if(!item||!(item.Code=="079"||item.Code=="035"||item.Code=="500"||item.Code=="409"))return false;
            Discover(item.Code);
            if(!ExactInteractiveStation(item,out var station))
            {Notice("Станция SCP недоступна с этой позиции.");return true;}
            if(item.Code=="079")
            {
                if(relayDown||blackout>0){Notice("Терминал SCP-079 обесточен.");return true;}
                machine=item;Open(Panel.Workbench);return true;
            }
            if(!InteractiveAllowed())return true;
            switch(item.Code)
            {
                case "035":Toggle035(station.Key);break;
                case "500":Use500(station.Key);break;
                case "409":
                    if(interior.Interactive409Near(PlayerPosition+Vector3.up*.90f,station))
                        Expose409();
                    else Notice("SCP-409: опасность непосредственного контакта. Не касайтесь кристалла.");
                    break;
            }
            interior.RefreshInteractiveScp();
            return true;
        }

        void Draw079Panel()
        {
            // Called by existing Workbench screen branch. Revalidate exact station and
            // proximity on every button press, not only when the GUI was first opened.
            if(!ExactInteractiveStation(machine,out var station)||station.Code!="079")
            {Label(130,186,930,46,"Терминал недоступен.",body,Signal);return;}
            var r=Find079(station.Key,false);
            bool door=r!=null&&r.doorOpen,lamp=r==null||r.lampOn;
            Label(125,185,900,42,"SCP-079 // ИСПЫТАТЕЛЬНЫЙ ИНТЕРФЕЙС",header,Moss);
            Label(130,235,955,85,
                "Удалённый шлюз и свет отдельного испытательного отсека. Двери содержания, лифты и пропускные пункты недоступны.",body,Moss);
            Label(130,333,900,26,relayDown||blackout>0?"СЕТЬ: НЕТ ПИТАНИЯ":InteractiveScpAuthority?"СЕТЬ: ВЛАДЕЛЕЦ":"СЕТЬ: ТОЛЬКО ЧТЕНИЕ",text,Signal);
            if(Button(130,380,580,46,door?"Закрыть испытательную дверь":"Открыть испытательную дверь"))
                Operate079(machine,true);
            if(Button(130,438,580,46,lamp?"Выключить испытательный свет":"Включить испытательный свет"))
                Operate079(machine,false);
            Label(730,382,380,48,door?"ДВЕРЬ ОТКРЫТА":"ДВЕРЬ ЗАКРЫТА",text,Moss);
            Label(730,440,380,48,lamp?"СВЕТ ВКЛЮЧЁН":"СВЕТ ВЫКЛЮЧЕН",text,Moss);
        }

        internal bool Operate079(Interaction item,bool door)
        {
            if(!InteractiveAllowed()||relayDown||blackout>0||
                !ExactInteractiveStation(item,out var station)||station.Code!="079"||!station.TestLamp||station.TestDoor==null)return false;
            var r=Find079(station.Key,true);if(r==null)return false;
            bool oldDoor=r.doorOpen,oldLamp=r.lampOn;
            if(door)r.doorOpen=!r.doorOpen;else r.lampOn=!r.lampOn;
            if(!SaveInteractiveScp())
            {r.doorOpen=oldDoor;r.lampOn=oldLamp;Notice("Команда не сохранена.");return false;}
            interior.Apply079(station);
            Notice(door?"SCP-079: команда двери выполнена.":"SCP-079: команда освещения выполнена.");
            // Existing licensed relay effect, not new generated audio.
            Sound("relay",.38f);return true;
        }

        internal bool Toggle035(string key)
        {
            if(!InteractiveAllowed()||!ScpInteractiveSave.Key(key))return false;
            var save=InteractiveScpState;if(save==null)return false;
            if(!string.IsNullOrEmpty(save.mask035)&&save.mask035!=key)
            {Notice("Другая маска SCP-035 уже надета.");return false;}
            string before=save.mask035;save.mask035=before==key?"":key;
            if(!SaveInteractiveScp())
            {save.mask035=before;Notice("Смена маски не сохранена.");return false;}
            Notice(string.IsNullOrEmpty(save.mask035)?"SCP-035 снята.":"SCP-035: энергия восстанавливается быстрее, влияние на здоровье нарастает.");
            interior?.RefreshInteractiveScp();return true;
        }
        internal bool Remove035()
        {
            var save=InteractiveScpState;
            if(save==null||string.IsNullOrEmpty(save.mask035))return false;
            return Toggle035(save.mask035);
        }

        internal bool Use500(string key)
        {
            if(!InteractiveAllowed()||!ScpInteractiveSave.Key(key))return false;
            var save=InteractiveScpState;if(save==null)return false;
            save.used500??=new List<string>();
            if(save.used500.Contains(key)||save.used500.Count>=64)
            {Notice("SCP-500: упаковка пуста.");return false;}
            bool need=health<MaxHealth||infection>0||cardiacAt>=0||save.crystal409||
                !string.IsNullOrEmpty(save.mask035)||save.maskExposure>0;
            foreach(float part in trauma)need|=part>0;
            if(!need){Notice("Сейчас лечение не требуется. Таблетка сохранена.");return false;}
            string mask=save.mask035;float exposure=save.maskExposure,progress=save.crystalProgress;
            bool crystal=save.crystal409;
            save.used500.Add(key);save.mask035="";save.maskExposure=0;save.crystal409=false;save.crystalProgress=0;
            if(!SaveInteractiveScp())
            {
                save.used500.Remove(key);save.mask035=mask;save.maskExposure=exposure;
                save.crystal409=crystal;save.crystalProgress=progress;
                Notice("Таблетка не израсходована: сохранение недоступно.");return false;
            }
            infection=0;cardiacAt=-1;recoveryAt=0;Array.Clear(trauma,0,trauma.Length);
            hitFlash=0;flashlightBuzz=0;blinkClock=0;
            health=MaxHealth;stamina=MaxStamina;energy=MaxEnergy;
            Notice("SCP-500: здоровье восстановлено, заражения и кристаллизация очищены.");
            interior?.RefreshInteractiveScp();return true;
        }

        internal bool Expose409()
        {
            if(!InteractiveAllowed()||creativeMode||noclipActive)return false;
            var save=InteractiveScpState;
            if(save==null||save.crystal409)return false;
            save.crystal409=true;save.crystalProgress=0;
            if(!SaveInteractiveScp())
            {save.crystal409=false;return false;}
            Notice("Контакт с SCP-409! Началась кристаллизация.");
            return true;
        }

        float InteractiveMoveMultiplier()
        {
            var d=state?.scpInteractive;
            return d!=null&&d.crystal409?Mathf.Lerp(1,.38f,Mathf.Clamp01(d.crystalProgress/100f)):1;
        }
        void TickInteractiveScp(float dt)
        {
            if(!InteractiveScpAuthority||!(dt>0)||state==null||panel==Panel.Lost||health<=0)return;
            var d=InteractiveScpState;
            if(d==null)return;
            if(!creativeMode&&!noclipActive&&interior!=null&&interior.Interactive409Near(PlayerPosition+Vector3.up*.90f))
                Expose409();
            bool mask=!string.IsNullOrEmpty(d.mask035);
            if(mask)
            {
                d.maskExposure=Mathf.Min(120,d.maskExposure+dt);
                // User-requested gameplay tradeoff: stronger energy recovery while a
                // persistent corrupting health cost builds up. Not a claim of canon.
                energy=Mathf.Min(MaxEnergy,energy+dt*.85f);
                if(!creativeMode)health-=dt*(.16f+.57f*d.maskExposure/120f);
            }
            else d.maskExposure=Mathf.Max(0,d.maskExposure-dt*.3f);
            if(d.crystal409&&!creativeMode)
            {
                d.crystalProgress=Mathf.Min(100,d.crystalProgress+dt*2.35f);
                float t=d.crystalProgress/100f;
                health-=dt*(.35f+t*2.25f);
                hitFlash=Mathf.Max(hitFlash,.10f*t);
                trauma[3]=Mathf.Max(trauma[3],t*.65f);
                if(d.crystalProgress>=100)health=0;
            }
            // Keep persistent exposure bounded and checkpointed, never on every frame.
            if((mask||d.crystal409||d.maskExposure>0)&&Time.time>=scpStatusSaveAt)
            {scpStatusSaveAt=Time.time+5f;SaveInteractiveScp();}
        }
        void ResetInteractiveScpOnLoss()
        {
            var d=state?.scpInteractive;
            if(d==null||!InteractiveScpAuthority)return;
            if(d.crystal409||d.maskExposure>0||!string.IsNullOrEmpty(d.mask035))
            {
                d.mask035="";d.maskExposure=0;d.crystal409=false;d.crystalProgress=0;
                SaveInteractiveScp();interior?.RefreshInteractiveScp();
            }
        }

        string InteractiveScpStatus()
        {
            var d=state?.scpInteractive;if(d==null)return "";
            string text="";
            if(!string.IsNullOrEmpty(d.mask035))text+="SCP-035: воздействие "+Mathf.RoundToInt(d.maskExposure)+"\n";
            if(d.crystal409)text+="SCP-409: кристаллизация "+Mathf.RoundToInt(d.crystalProgress)+"%\n";
            if(d.glasses178)text+="SCP-178: надеты очки\n";
            if(d.influence012>0)text+="SCP-012: влияние "+Mathf.RoundToInt(d.influence012)+"%\n";
            return text;
        }
    }

    internal sealed partial class Interior
    {
        readonly ScpInteractiveStation[] scpStations=new ScpInteractiveStation[12];
        int interactiveScpCount;
        bool scpPower=true;

        ScpInteractiveStation AddInteractiveStation(Transform parent,Vector3 local,string code,string label)
        {
            if(interactiveScpCount>=scpStations.Length)return null;
            var node=IndustrialArt.Group(parent,"SCP-"+code+" | exhibit",local);
            var station=node.gameObject.AddComponent<ScpInteractiveStation>();
            station.Code=code;station.Key=key+"/interactive/"+code;
            art.Box(node,"Изолирующая тумба",Vector3.up*.40f,new Vector3(.84f,.8f,.84f),art.Beam,true);
            art.Box(node,"Панель",new Vector3(0,.61f,-.45f),new Vector3(.72f,.28f,.05f),art.Metal);
            IndustrialArt.Sign(node,"SCP-"+code,new Vector3(0,.61f,-.485f),.085f,Color.white);
            var visual=IndustrialArt.Group(node,"SCP-"+code+" | visual",Vector3.up*.86f);
            station.Visual=visual.gameObject;
            var prefab=Resources.Load<GameObject>("Sector17/SCPInteractive/"+code);
            if(prefab)
            {
                var obj=UnityEngine.Object.Instantiate(prefab,visual,false);
                station.HasImportedVisual=obj.GetComponentInChildren<Renderer>(true)!=null;
                // Imported mesh never replaces the authored gameplay collider/interaction.
                foreach(var c in obj.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var rb in obj.GetComponentsInChildren<Rigidbody>(true))rb.isKinematic=true;
                if(!station.HasImportedVisual){obj.SetActive(false);UnityEngine.Object.Destroy(obj);}
            }
            // Explicit and temporary geometric fixtures until verified licensed models exist.
            // These are not announced as imported models.
            if(!station.HasImportedVisual)
            {
                visual.name+=" [PLACEHOLDER — NO LICENSED PREFAB YET]";
                if(code=="079")
                {
                    art.Box(visual,"CRT",new Vector3(0,.32f,0),new Vector3(.69f,.56f,.62f),art.Rubber,true);
                    art.Box(visual,"Экран",new Vector3(0,.34f,-.32f),new Vector3(.56f,.42f,.035f),art.Green);
                    art.Box(visual,"Клавиатура",new Vector3(0,.04f,-.32f),new Vector3(.60f,.07f,.27f),art.Beam);
                }
                else if(code=="035")
                {
                    art.Facet(visual,"Маска",new Vector3(0,.19f,0),new Vector3(.34f,.45f,.13f),art.White);
                    for(int s=-1;s<=1;s+=2)art.Round(visual,new Vector3(s*.078f,.25f,-.07f),Vector3.one*.081f,art.Rubber);
                    art.Box(visual,"Рот",new Vector3(0,.11f,-.077f),new Vector3(.13f,.043f,.025f),art.Rubber);
                }
                else if(code=="500")
                {
                    art.Round(visual,new Vector3(0,.16f,0),new Vector3(.23f,.31f,.23f),art.White);
                    art.Round(visual,new Vector3(0,.32f,0),new Vector3(.23f,.055f,.23f),art.Red);
                }
                else if(code=="409")
                {
                    for(int i=0;i<5;i++)
                    {
                        var r=Quaternion.Euler(0,72*i,0)*Vector3.forward*.14f;
                        art.Facet(visual,"Кристалл",r+Vector3.up*.22f,new Vector3(.14f,.43f,.14f),
                            art.Paint("#95AFCB",.29f)).transform.localRotation=Quaternion.Euler(i*7,72*i,i*6);
                    }
                }
            }
            station.Use=game.Attach(node,new Vector3(0,1.14f,-.47f),label,ActionKind.Exhibit,station.Key,code);
            scpStations[interactiveScpCount++]=station;
            return station;
        }

        void BuildInteractiveScpBatchA(Transform service,Transform medical)
        {
            // Additive objects in existing spare floor space; no historical gate changes.
            var crt=AddInteractiveStation(service,CPos(3.2f,0,-6.7f),"079","Терминал SCP-079");
            if(crt)
            {
                var bay=IndustrialArt.Group(service,"079 | independent I/O test bay",CPos(8.7f,0,-4.3f));
                Part(bay,"Малый испытательный отсек",0,1.25f,2.1f,3.8f,2.5f,.2f,art.Concrete,true);
                for(int s=-1;s<=1;s+=2)
                {
                    Part(bay,"Боковая стена",s*1.86f,1.25f,1.0f,.20f,2.5f,2.2f,art.Concrete,true);
                    Part(bay,"Косяк",s*1.41f,1.30f,0,.78f,2.6f,.28f,art.Beam,true);
                }
                Part(bay,"Перемычка",0,2.62f,0,3.8f,.3f,.28f,art.Beam,true);
                var door=Part(bay,"079 | independent test door",0,1.24f,0,2.02f,2.48f,.19f,art.Metal,true);
                crt.TestDoorCollider=door.GetComponent<Collider>();
                crt.TestDoor=new Door(door.transform,crt.TestDoorCollider);
                doors.Add(crt.TestDoor);
                crt.TestLamp=art.Lamp(bay,CPos(0,2.35f,1.2f),new Color(.72f,.92f,.65f),5,1.3f);
                Apply079(crt);
            }
            AddInteractiveStation(medical,CPos(-4.2f,0,-7.2f),"035","SCP-035: надеть / снять");
            AddInteractiveStation(medical,CPos(4.2f,0,-7.2f),"500","SCP-500: принять таблетку");
            var crystal=AddInteractiveStation(medical,CPos(8.1f,0,-7.2f),"409","SCP-409: опасный кристалл");
            if(crystal)
            {
                var touch=crystal.Visual.AddComponent<SphereCollider>();
                touch.radius=.43f;touch.center=Vector3.up*.20f;touch.isTrigger=true;
                crystal.CrystalTouch=touch;
            }
            RefreshInteractiveScp();
        }

        internal ScpInteractiveStation FindInteractiveScp(string code)
        {
            for(int i=0;i<interactiveScpCount;i++){var s=scpStations[i];if(s&&s.Code==code)return s;}
            return null;
        }
        internal ScpInteractiveStation FindInteractiveScp(Interaction use)
        {
            for(int i=0;i<interactiveScpCount;i++)
            {var s=scpStations[i];if(s&&s.Use==use)return s;}
            return null;
        }
        internal bool Interactive409Near(Vector3 chest,ScpInteractiveStation specific=null)
        {
            for(int i=0;i<interactiveScpCount;i++)
            {
                var station=scpStations[i];
                if(!station||station.Code!="409"||specific&&station!=specific||!station.CrystalTouch||
                    !station.CrystalTouch.enabled||!station.CrystalTouch.gameObject.activeInHierarchy)continue;
                var closest=station.CrystalTouch.ClosestPoint(chest);
                // Not merely a radial proximity flag: contact with a real collider and
                // no solid wall between that contact point and the player's body.
                if((closest-chest).sqrMagnitude>.38f*.38f)continue;
                if(Physics.Linecast(chest,closest,1<<8,QueryTriggerInteraction.Ignore))continue;
                return true;
            }
            return false;
        }
        internal void Apply079(ScpInteractiveStation station)
        {
            if(!station||station.Code!="079"||station.TestDoor==null||!station.TestLamp)return;
            var r=game.Find079(station.Key,false);
            station.TestDoor.Open=r!=null&&r.doorOpen;
            station.TestLamp.enabled=scpPower&&(r==null||r.lampOn);
        }
        void UpdateInteractiveScpPower(bool power)
        {
            if(scpPower==power)return;scpPower=power;
            for(int i=0;i<interactiveScpCount;i++)if(scpStations[i]&&scpStations[i].Code=="079")Apply079(scpStations[i]);
        }
        internal void RefreshInteractiveScp()
        {
            var s=game.InteractiveScpState;if(s==null)return;
            for(int i=0;i<interactiveScpCount;i++)
            {
                var station=scpStations[i];if(!station||!station.Visual||!station.Use)continue;
                RefreshInteractiveBVisual(station,s);
                if(station.Code=="035")
                {
                    bool equipped=s.mask035==station.Key;
                    station.Visual.SetActive(!equipped);
                    station.Use.Label=equipped?"SCP-035: снять маску":"SCP-035: надеть маску";
                }
                if(station.Code=="500")
                {
                    bool used=s.used500!=null&&s.used500.Contains(station.Key);
                    station.Visual.SetActive(!used);station.Use.Label=used?"SCP-500: упаковка пуста":"SCP-500: принять таблетку";
                }
            }
        }
    }
}