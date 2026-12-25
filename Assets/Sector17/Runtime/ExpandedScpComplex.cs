using System;
using UnityEngine;
namespace Sector17
{
    internal sealed class ExpandedScpAccess : MonoBehaviour
    {
        internal string SectorKey,Part;
        internal Interaction Use;
        internal Door Gate;
        internal GameObject Token;
        internal Renderer Indicator;
        internal void Refresh(SectorGame game,bool immediately)
        {
            bool done=game.ExpandedScpMarked(SectorKey,Part);
            if(Token)Token.SetActive(!done);
            if(Gate!=null)
            {
                Gate.Open=done;
                if(immediately)Gate.Tick(1f);
                if(Indicator)Indicator.sharedMaterial=done?game.ExpandedScpGreen:game.ExpandedScpAmber;
                if(Use)Use.Label=done?"Пропуск разрешён":Part=="gate-lcz"?"Считыватель карты LCZ":"Считыватель карты HCZ";
            }
        }
    }

    internal sealed partial class Interior
    {
        // V8 is additive: the existing physical B1, B2 campus and B3 retain all object and save keys.
        // On B2, two sealed cross-campus bulkheads divide the existing walkable 126 x 168m shell
        // into a continuous Entrance Zone / LCZ / HCZ route. No new Location/scene or LAN area IDs.
        internal const int ExpandedComplexLayout=8;
        internal const float ExpandedLczBoundary=9f,ExpandedHczBoundary=37f;
        internal string ExpandedComplexKey=>key;
        internal float ExpandedComplexZ(Vector3 at)=>root.InverseTransformPoint(at).z;
        internal bool HasExpandedComplex=>kind==Location.Wing&&game.ExpandedScpWorld;
        internal bool ExpandedScpHas(string part)=>game.ExpandedScpMarked(key,part);
        void BuildExpandedComplex(Transform h)
        {
            if(!HasExpandedComplex)return;
            var wall=art.ArchitecturePaint("CrackedConcrete",art.Concrete);
            var steel=art.ArchitecturePaint("RustSteel",art.Metal);
            var enamel=art.Paint("#CBD6CC",.48f,0,Stock.Enamel);
            var amber=art.Paint("#E2A038",.42f,.14f,Stock.Enamel);
            var navy=art.Paint("#2B515E",.68f,0,Stock.Enamel);
            var gray=art.Paint("#687473",.85f,0,Stock.Masonry);
            var secure=Node(h,"rt_scp_v8_access_and_zoning",0,0,0);
            void Plate(Transform t,string name,Vector3 position,Vector3 size,Material mat,bool solid=false)
                =>art.Box(t,name,position,size,mat,solid);
            void LabelAt(Transform t,string text,Vector3 pos,float scale)
                =>IndustrialArt.Sign(t,text,pos,scale,Color.white);
            // Real localized V8 fixtures; never mutate the world/exposure or old campus lights.
            // Spot strength is native candela, not the legacy 245x art intensity conversion.
            void AimFixture(Light light,Vector3 direction,Color color,float cd,float range,float angle,float inner,bool shadow)
            {
                light.type=LightType.Spot;
                light.transform.localRotation=Quaternion.LookRotation(direction,Vector3.forward);
                light.useColorTemperature=false;light.color=color;light.range=range;
                light.spotAngle=angle;light.innerSpotAngle=inner;
                var hd=HdrpWorldLighting.InitPunctual(light);
                // Explicit native photometric unit after type/optics configuration.
                light.lightUnit=UnityEngine.Rendering.LightUnit.Candela;light.enableSpotReflector=true;
                light.intensity=cd;
                light.shadows=shadow?LightShadows.Soft:LightShadows.None;
                hd.shapeRadius=.12f;hd.volumetricDimmer=.08f;hd.includeForRayTracing=true;
                if(shadow){hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);}
            }
            void EmergencyFixture(Transform gate,string id,int side,int face)
            {
                // A sealed local battery pack and projecting wall arm with an independently
                // powered directional LED head on either approach face of each bulkhead.
                Vector3 pos=new Vector3(side*3.1f,3.8f,face*1.35f);
                var battery=IndustrialArt.Group(gate,"V8 emergency battery "+id,pos);
                Plate(battery,"Battery enclosure",new Vector3(0,.1f,-face*.87f),new Vector3(.43f,.48f,.23f),navy);
                Plate(battery,"Battery charge indicator",new Vector3(0,.10f,-face*.73f),new Vector3(.15f,.055f,.035f),art.Green);
                Plate(battery,"Wall bracket",new Vector3(0,.23f,-face*.42f),new Vector3(.12f,.10f,.92f),steel);
                var head=IndustrialArt.Group(battery,"Emergency LED head",Vector3.zero);
                // Wide emergency illumination predominantly washes the approach/threshold,
                // rather than projecting a small bright pool behind the closed leaf.
                Vector3 direction=new Vector3(-side*2.7f,-2.05f,face*.38f);
                head.localRotation=Quaternion.LookRotation(direction,Vector3.forward);
                Plate(head,"Battery lamp housing",Vector3.zero,new Vector3(.46f,.28f,.22f),steel);
                Plate(head,"Battery lamp diffuser",new Vector3(0,0,.13f),new Vector3(.35f,.2f,.04f),art.White);
                var node=IndustrialArt.Group(battery,"V8 emergency fixture "+id,direction.normalized*.24f);
                var light=node.gameObject.AddComponent<Light>();
                if(side<0)
                {
                    // One real diffuse emergency head per approach, with an exposed
                    // lens, fills the near floor/wall/reader even when the mains fail.
                    light.type=LightType.Point;
                    var hd=HdrpWorldLighting.InitPunctual(light);
                    light.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
                    light.color=new Color(1f,.88f,.72f);light.useColorTemperature=false;
                    light.intensity=950f;light.range=9f;light.shadows=LightShadows.Soft;
                    hd.shapeRadius=.12f;hd.volumetricDimmer=.06f;hd.includeForRayTracing=true;
                    hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);
                }
                else AimFixture(light,direction,new Color(1f,.88f,.72f),1800f,9f,150f,128f,true);
                // Battery fixtures intentionally are never added to lights or strips:
                // B1 relay loss/blackout blacks out networked fixtures, not emergency egress.
            }
            void PoweredFixture(Transform parent,string id,Vector3 pos,Color color,float cd,float range,bool shadow)
            {
                TubeLight(parent,pos,color,range);
                var light=lights[lights.Count-1];light.name="V8 powered fixture "+id;
                AimFixture(light,Vector3.down,color,cd,range,150f,125f,shadow);
            }
            void RoomGlobe(Transform room,string id,Color color)
            {
                // One physically suspended diffuse fixture per 8x13m room illuminates
                // walls and the sides of benches/crates, not just downward floor pools.
                Vector3 pos=new Vector3(0,2.85f,0);
                Plate(room,"Diffuse utility lamp hanger",pos+Vector3.up*.51f,new Vector3(.075f,.82f,.075f),steel);
                Plate(room,"Diffuse utility lamp housing",pos+Vector3.up*.135f,new Vector3(.44f,.14f,.38f),steel);
                var lens=art.Box(room,"Diffuse utility lamp diffuser",pos+Vector3.up*.045f,new Vector3(.34f,.085f,.31f),lightsOn?art.White:art.Beam);
                strips.Add(lens.GetComponent<MeshRenderer>());
                var node=IndustrialArt.Group(room,"V8 powered fixture globe/"+id,pos-Vector3.up*.11f);
                var light=node.gameObject.AddComponent<Light>();light.type=LightType.Point;
                var hd=HdrpWorldLighting.InitPunctual(light);
                light.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
                light.useColorTemperature=false;light.color=color;light.intensity=650f;light.range=6.5f;
                light.shadows=LightShadows.Soft;light.enabled=lightsOn;
                hd.shapeRadius=.12f;hd.volumetricDimmer=.06f;hd.includeForRayTracing=true;
                hd.SetShadowResolutionOverride(false);hd.SetShadowResolutionLevel(0);lights.Add(light);
            }
            void Bulkhead(float at,string part,string title,Material dye)
            {
                var t=Node(secure,"rt_scp_gate_"+part,0,0,at);
                const float opening=4.2f;
                const float height=8.35f;
                // Wall runs meet the existing deck's side walls; solid roof above all three
                // zones prevents a path over the door. Central opening remains >2m tall/wide.
                const float side=(CampusWidth-opening)*.5f;
                for(int s=-1;s<=1;s+=2)
                {
                    Plate(t,"Защитная стена",new Vector3(s*(opening*.5f+side*.5f),height*.5f,0),
                        new Vector3(side,height,.52f),wall,true);
                    Plate(t,"Портальная колонна",new Vector3(s*(opening*.5f+.18f),2.18f,-.32f),
                        new Vector3(.35f,4.36f,.42f),steel,true);
                    for(int i=1;i<=5;i++)
                    {
                        float x=s*(opening*.5f+i*8.6f);
                        Plate(t,"Пояс сектора",new Vector3(x,4.46f,-.29f),new Vector3(7.7f,.55f,.08f),dye);
                        Plate(t,"Пояс сектора",new Vector3(x,4.46f,.29f),new Vector3(7.7f,.55f,.08f),dye);
                    }
                }
                Plate(t,"Перемычка шлюза",new Vector3(0,(height+2.9f)*.5f,0),
                    new Vector3(opening,height-2.9f,.52f),wall,true);
                Plate(t,"Табличка",new Vector3(0,4.75f,-.35f),new Vector3(4.5f,.56f,.09f),dye);
                LabelAt(t,title,new Vector3(0,4.75f,-.41f),.15f);
                IndustrialArt.Sign(t,"← ВОЗВРАТ",new Vector3(0,4.75f,.39f),.14f,Color.white,180);
                var leaf=art.Box(t,"Подъёмная дверь "+part,new Vector3(0,1.45f,0),new Vector3(opening,2.9f,.28f),steel,true);
                var door=new Door(leaf.transform,leaf.GetComponent<Collider>());
                doors.Add(door);
                var cp=t.gameObject.AddComponent<ExpandedScpAccess>();cp.SectorKey=key;cp.Part=part;cp.Gate=door;
                Plate(t,"Блок считывателя",new Vector3(2.44f,1.26f,-.38f),new Vector3(.32f,.5f,.18f),enamel,true);
                cp.Indicator=art.Box(t,"Индикатор доступа",new Vector3(2.44f,1.36f,-.49f),new Vector3(.18f,.1f,.02f),amber).GetComponent<Renderer>();
                cp.Use=game.Attach(t,new Vector3(2.44f,1.23f,-.58f),title,ActionKind.ExpandedScpAccess,key+"/complex-v8/"+part,part);
                cp.Refresh(game,true);
                for(int gateSide=-1;gateSide<=1;gateSide+=2)
                    for(int face=-1;face<=1;face+=2)
                        EmergencyFixture(t,part+"/"+gateSide+"/"+face,gateSide,face);
            }
            void Card(Transform t,Vector3 pos,string part,string caption)
            {
                var station=IndustrialArt.Group(t,"scp_token_"+part,pos);
                var cp=station.gameObject.AddComponent<ExpandedScpAccess>();cp.SectorKey=key;cp.Part=part;
                Plate(station,"Стойка карточки",new Vector3(0,.52f,0),new Vector3(.62f,1.04f,.42f),steel,true);
                Plate(station,"Столешница",new Vector3(0,1.05f,0),new Vector3(.76f,.08f,.55f),enamel,true);
                var card=IndustrialArt.Group(station,"Карта доступа",new Vector3(0,1.12f,0));
                var finish=part=="card-lcz"?art.Green:art.Amber;
                Plate(card,caption,Vector3.zero,new Vector3(.16f,.019f,.098f),finish);
                Plate(card,"Полоса",new Vector3(0,.012f,0),new Vector3(.11f,.008f,.025f),art.White);
                LabelAt(station,caption,new Vector3(0,1.55f,-.24f),.082f);
                cp.Token=card.gameObject;
                cp.Use=game.Attach(card,Vector3.up*.12f,"Взять "+caption,ActionKind.ExpandedScpAccess,key+"/complex-v8/"+part,part);
                cp.Refresh(game,true);
            }
            Bulkhead(ExpandedLczBoundary,"gate-lcz","LCZ  /  ДОПУСК 01",navy);
            Bulkhead(ExpandedHczBoundary,"gate-hcz","HCZ  /  ДОПУСК 02",amber);
            // Entry card on public floor, away from the unchanged duty desk and B1 return lift.
            Card(secure,new Vector3(2.75f,0,1.25f),"card-lcz","Карта LCZ");
            Plate(secure,"Панель регистрации",new Vector3(-5.65f,3.20f,8.67f),new Vector3(2.7f,.72f,.1f),navy);
            LabelAt(secure,"ENTRANCE ZONE",new Vector3(-5.65f,3.20f,8.60f),.15f);
            // Two newly built complete LCZ rooms in previously unused gaps between central
            // corridor columns (+/-7.4m) and the existing duty/rest wings (x=+/-17..53m).
            // Preserve all existing rooms, door locations, notes, specimens and supply keys.
            var clearance=Suite(secure,"LCZ · архив допуска",-12,22,8,13,3.8f,gray,2.2f);
            Card(clearance,new Vector3(0,0,2.8f),"card-hcz","Карта HCZ");
            art.Bench(clearance,new Vector3(-2.2f,0,-1.7f));
            game.PlaceHouseCrate(clearance,new Vector3(2.25f,.025f,3.7f),key+"/complex-v8/lcz-archive/0",interiorSeed^0x731a);
            var depot=Suite(secure,"LCZ · медицинский резерв",12,22,8,13,3.8f,gray,2.2f);
            art.Bench(depot,new Vector3(-2,0,0));
            for(int i=0;i<2;i++)
                game.PlaceHouseCrate(depot,new Vector3(2.1f,.025f,1.2f+i*2.7f),
                    key+"/complex-v8/lcz-med/"+i,interiorSeed^0x7331^i);
            Caption(secure,"LCZ / АРХИВ ДОПУСКА  ←",0,3.4f,15.2f,.13f);
            Caption(secure,"HCZ / КАМЕРЫ СОДЕРЖАНИЯ",0,3.5f,40.5f,.14f);
            for(int i=0;i<3;i++)
            {
                Plate(secure,"Разметка LCZ",new Vector3(-2.72f,.025f,14+i*8),new Vector3(.16f,.02f,4.2f),navy);
                Plate(secure,"Разметка HCZ",new Vector3(2.72f,.025f,46+i*10),new Vector3(.16f,.02f,5.2f),amber);
            }
            // Two broad high-bays per complete room: native center beam ~388lux
            // at floor before material loss; the lower diffuser illuminates walls.
            for(int i=0;i<2;i++)
            {
                float z=i==0?-3f:3f;
                PoweredFixture(clearance,"archive/"+i,new Vector3(0,3.55f,z),new Color(.86f,.92f,.89f),4200f,9f,true);
                PoweredFixture(depot,"medical/"+i,new Vector3(0,3.55f,z),new Color(.91f,.95f,.89f),4200f,9f,true);
            }
            RoomGlobe(clearance,"archive",new Color(.86f,.92f,.89f));
            RoomGlobe(depot,"medical",new Color(.91f,.95f,.89f));
            // Suspended efficient central corridor fixtures: leave collision and existing
            // overhead clearance untouched. Native 4400cd at 3.94m gives ~283lux,
            // while six distant unobstructed stretches cost no extra shadow atlas maps.
            float[] aisle={4f,15f,29f,44f,59f,76f,93f,110f,128f,147f};
            for(int i=0;i<aisle.Length;i++)
            {
                var pos=new Vector3(0,4.2f,aisle[i]);
                for(int side=-1;side<=1;side+=2)
                    Plate(secure,"Suspended lamp hanger",pos+new Vector3(side*.48f,2.1f,0),new Vector3(.075f,4.1f,.075f),steel);
                PoweredFixture(secure,"aisle/"+i,pos,new Color(.89f,.94f,.95f),4400f,15f,i<4);
            }
        }

        // Ordinary B1 research-room leaves may remain physically open in V8. The 173/055/096
        // security doors and timed D-617 shutter remain governed by their original dynamic rules.
        void RestoreExpandedLabDoor(Door door,string roomKey,int dept)
        {
            if(game.ExpandedScpWorld&&AttachedLab&&game.ExpandedScpLabDoorMarked(roomKey,dept))
            {door.Open=true;door.Tick(1f);}
        }
    }

    internal sealed partial class SectorGame
    {
        string expandedWingKey;
        // The life-transition cache is the sole owner of inactive interiors. Never
        // duplicate a reference in a second dictionary or dispose an active frame.
        void DisposeExpandedScpRooms()
        {
            var keys=new System.Collections.Generic.List<string>();
            foreach(var pair in survivalRooms)
                if(pair.Key.StartsWith("Wing/",StringComparison.Ordinal)||
                   pair.Key.StartsWith("Vault/",StringComparison.Ordinal))keys.Add(pair.Key);
            foreach(string k in keys)
            {
                var old=survivalRooms[k];survivalRooms.Remove(k);old.Dispose();
            }
            expandedWingKey=null;
        }
        Interior RestoreExpandedScpRoom(Location destination,string area)
        {
            if(!ExpandedScpWorld||(destination!=Location.Wing&&destination!=Location.Vault))return null;
            if(destination==Location.Wing&&expandedWingKey!=area)
            {
                DisposeExpandedScpRooms();expandedWingKey=area;
            }
            return RestoreContinuousRoom(destination,area);
        }
        bool RetainExpandedScpRoom(Interior room,Location departing)
        {
            if(!ExpandedScpWorld||room==null||room.AttachedLab||(departing!=Location.Wing&&departing!=Location.Vault))return false;
            if(departing==Location.Wing&&expandedWingKey==null)expandedWingKey=room.ExpandedComplexKey;
            string keep=room.ItemDropArea,prefix=departing+"/";
            // There can be at most one hidden B2 and one hidden B3. This also applies
            // when dying in B3 with a B2 return frame, not just normal lift travel.
            var obsolete=new System.Collections.Generic.List<string>();
            foreach(var pair in survivalRooms)
                if(pair.Key!=keep&&pair.Key.StartsWith(prefix,StringComparison.Ordinal))obsolete.Add(pair.Key);
            foreach(string k in obsolete)
            {
                var old=survivalRooms[k];survivalRooms.Remove(k);old.Dispose();
            }
            RetainSurvivalRoom(room);
            return true;
        }

        internal bool ExpandedScpWorld=>state!=null&&state.worldLayoutVersion>=Interior.ExpandedComplexLayout;
        bool ExpandedScpActive=>ExpandedScpWorld&&interior!=null&&location==Location.Wing;
        // Local eye adaptation to the actual dark B2 interior, independent of global
        // lighting, creature illumination, world clock and network/save state.
        float ExpandedScpEyeExposure(Vector3 cameraPosition,bool powerless)
        {
            if(!ExpandedScpActive||!interior.Structure||!interior.Structure.gameObject.activeInHierarchy)return float.NaN;
            var at=interior.Structure.InverseTransformPoint(cameraPosition);
            if(Mathf.Abs(at.x)>63f||at.z< -7f||at.z>161f||at.y<0f||at.y>8.35f)return float.NaN;
            if(powerless)return 3.6f;
            // Real enclosed LCZ suites are brighter than the vast corridor.
            // Ease over the first metre inside the 8x13x3.8m rooms, leaving the
            // archive/medical center at a moderate EV to retain highlight detail.
            float fromWall=4f-Mathf.Abs(Mathf.Abs(at.x)-12f);
            float fromEnd=6.5f-Mathf.Abs(at.z-22f);
            float fromCeiling=3.8f-at.y;
            float roomWeight=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Mathf.Min(fromWall,Mathf.Min(fromEnd,fromCeiling))));
            return Mathf.Lerp(4.2f,5.25f,roomWeight);
        }
        internal Material ExpandedScpGreen=>art.Green;
        internal Material ExpandedScpAmber=>art.Amber;
        static string ExpandedScpToken(string area,string part)=>"scpcomplex/v8/"+area+"/"+part;
        internal bool ExpandedScpMarked(string area,string part)=>lanGuestWorld&&ExpandedScpWire.Bit(part)!=0?
            ExpandedGuestAccess(area,part):collected.Contains(ExpandedScpToken(area,part));
        internal bool ExpandedScpLabDoorMarked(string room,int dept)=>dept>=0&&dept<state.clearance.Length&&
            state.clearance[dept]&&ExpandedScpMarked(room,"lab-open");
        bool SaveExpandedScpToken(string area,string part)
        {
            string token=ExpandedScpToken(area,part);
            if(collected.Contains(token))return true;
            collected.Add(token);
            // The four shared B2 checkpoint tokens never belong to the guest. The
            // legacy ordinary B1 door remains a local non-shared interaction.
            if(lanGuestWorld){
                if(ExpandedScpWire.Bit(part)!=0){collected.Remove(token);return false;}
                return true;
            }
            var oldFound=state.found;var oldKnown=state.known;
            state.found=new System.Collections.Generic.List<string>(collected);
            state.known=new System.Collections.Generic.List<string>(known);
            if(WriteCurrentCheckpoint()){CommitExpandedScpProgress(area,part);return true;}
            collected.Remove(token);state.found=oldFound;state.known=oldKnown;
            Notice("Не удалось сохранить допуск.");return false;
        }
        bool PersistExpandedScpLabDoor(Interaction action)
        {
            return !ExpandedScpWorld||!OnResearchFloor||SaveExpandedScpToken(action.Key,"lab-open");
        }
        void ActivateExpandedScp(Interaction action)
        {
            if(!ExpandedScpActive||action==null)return;
            var access=action.GetComponentInParent<ExpandedScpAccess>();
            if(!access||access.Use!=action||access.SectorKey!=interior.ExpandedComplexKey||
                !access.transform.IsChildOf(interior.Structure))return;
            string part=access.Part;
            if(part!="card-lcz"&&part!="card-hcz"&&part!="gate-lcz"&&part!="gate-hcz")return;
            if(lanGuestWorld){Notice("Доступ к комплексу открывает создатель мира.");return;}
            if(ExpandedScpMarked(access.SectorKey,part)){Notice("Допуск уже сохранён.");return;}
            if(part=="card-hcz"&&!ExpandedScpMarked(access.SectorKey,"gate-lcz")){Notice("Сначала пройдите шлюз LCZ.");return;}
            if(part=="gate-lcz"||part=="gate-hcz")
            {
                if(relayDown||blackout>0){Notice("Восстановите питание на B1.");return;}
                string card=part=="gate-lcz"?"card-lcz":"card-hcz";
                if(!ExpandedScpMarked(access.SectorKey,card)){Notice("Необходима карта доступа этого сектора.");return;}
            }
            if(!SaveExpandedScpToken(access.SectorKey,part))return;
            access.Refresh(this,false);Sound("relay",.63f);
            Notice(part.StartsWith("card",StringComparison.Ordinal)?"Карта доступа сохранена.":"Шлюз разблокирован.");
        }
        string ExpandedScpZoneLabel()
        {
            if(location==Location.Vault)return "HCZ · грузовой сектор B3";
            if(!ExpandedScpActive)return "B2 · Сектор содержания";
            var z=interior.ExpandedComplexZ(PlayerPosition);
            return z<Interior.ExpandedLczBoundary?"ENTRANCE ZONE · B2":
                z<Interior.ExpandedHczBoundary?"LCZ · сектор допуска":"HCZ · сектор содержания";
        }
        string ExpandedScpObjective()
        {
            if(!interior.ExpandedScpHas("card-lcz"))return "Получите карту LCZ у регистрационной стойки рядом с лифтом B1.";
            if(!interior.ExpandedScpHas("gate-lcz"))return "Приложите карту LCZ к считывателю первого шлюза. Нужна активная сеть.";
            if(!interior.ExpandedScpHas("card-hcz"))return "В LCZ найдите карту HCZ в западном архиве допуска.";
            if(!interior.ExpandedScpHas("gate-hcz"))return "Приложите карту HCZ к второму шлюзу. Нужна активная сеть.";
            return "В HCZ исследуйте камеры SCP или пройдите к грузовому лифту B3.";
        }
        // RT remains a locator and safe local teleport, not a way to skip the new
        // physical checkpoints. The existing surface/guest/creative authorization is unchanged.
        bool ExpandedScpAllowsPoint(Vector3 at)
        {
            if(!ExpandedScpActive)return true;
            float z=interior.ExpandedComplexZ(at);
            return (z<Interior.ExpandedLczBoundary-.55f||interior.ExpandedScpHas("gate-lcz"))&&
                   (z<Interior.ExpandedHczBoundary-.55f||interior.ExpandedScpHas("gate-hcz"));
        }
        void AddExpandedScpRt(RtCatalog catalog)
        {
            if(!ExpandedScpActive)return;
            void Add(string id,string label,Vector3 local,Vector3 approach)
            {
                var p=interior.Structure.TransformPoint(local);
                var a=interior.Structure.TransformPoint(approach);
                if(ExpandedScpAllowsPoint(a))catalog.Add(id,label,p,a,label);
            }
            Add("rt_scp_entrance","SCP B2 / ENTRANCE",new Vector3(0,0,1.3f),new Vector3(0,0,5));
            Add("rt_scp_lcz","SCP B2 / LCZ",new Vector3(0,0,20),new Vector3(0,0,13));
            Add("rt_scp_lcz_archive","SCP LCZ / Архив допуска",new Vector3(-12,0,22),new Vector3(-12,0,14.4f));
            Add("rt_scp_lcz_medical","SCP LCZ / Медицинский резерв",new Vector3(12,0,22),new Vector3(12,0,14.4f));
            Add("rt_scp_hcz","SCP B2 / HCZ",new Vector3(0,0,64),new Vector3(0,0,40));
        }


        bool ExpandedScpCanFreight()
        {
            if(!ExpandedScpActive)return true;
            if(interior.ExpandedScpHas("gate-hcz"))return true;
            Notice("Грузовой лифт находится в HCZ. Пройдите оба шлюза.");return false;
        }
        void DrawExpandedScpPlan()
        {
            Frame("Подземный комплекс B2","ENTRANCE / LCZ / HCZ");
            var area=new Rect(129,166,520,440);
            Fill(area,new Color(.055f,.08f,.09f,.95f));
            float Y(float z)=>area.yMax-(z+7f)/168f*area.height;
            float X(float x)=>area.center.x+x/126f*area.width;
            void Zone(float start,float end,Color c,string name)
            {
                var r=new Rect(area.x+1,Y(end),area.width-2,Y(start)-Y(end));
                Fill(r,c);Label(r.x+8,r.center.y-12,r.width-16,25,name,centered,Ink);
            }
            Zone(-7,9,new Color(.22f,.33f,.34f,.65f),"ENTRANCE ZONE");
            Zone(9,37,new Color(.15f,.39f,.50f,.7f),"LCZ · АРХИВ И МЕДБЛОК");
            Zone(37,161,new Color(.42f,.27f,.10f,.6f),"HCZ · КАМЕРЫ SCP");
            void Gate(float z,string part)
            {
                bool open=interior.ExpandedScpHas(part);
                Fill(new Rect(area.x,Y(z)-2,area.width,4),open?Moss:Signal);
                Fill(new Rect(area.center.x-10,Y(z)-5,20,10),open?Color.green:Color.red);
            }
            Gate(9,"gate-lcz");Gate(37,"gate-hcz");
            var p=interior.Structure.InverseTransformPoint(PlayerPosition);
            Fill(new Rect(X(Mathf.Clamp(p.x,-62,62))-4,Y(Mathf.Clamp(p.z,-6,160))-4,8,8),Color.white);
            Label(688,169,439,36,ExpandedScpZoneLabel(),text,Signal);
            Label(688,221,439,31,"Карта LCZ: "+(interior.ExpandedScpHas("card-lcz")?"получена":"не найдена"),small,Ink);
            Label(688,258,439,31,"Карта HCZ: "+(interior.ExpandedScpHas("card-hcz")?"получена":"не найдена"),small,Ink);
            Label(688,309,439,154,ExpandedScpObjective(),body,Ink);
            Label(688,476,439,46,"Белая метка — вы · B3 за вторым шлюзом.",small,Moss);
            if(Button(688,557,439,44,"Закрыть"))Open(null);
        }
    }
}
