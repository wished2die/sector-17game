using UnityEngine;

namespace Sector17
{
    internal static partial class SurvivalArt
    {
        internal static void Instrument(IndustrialArt a,Transform t,bool terminal,bool solid)
        {
            if(terminal){
                a.Box(t,"Полевой терминал",new Vector3(0,.60f,0),new Vector3(.94f,1.2f,.69f),a.Metal,solid);
                a.Box(t,"Экран",new Vector3(0,1.07f,-.36f),new Vector3(.73f,.30f,.04f),a.Green);
                return;
            }
            for(int s=-1;s<=1;s+=2)
                a.Pipe(t,new Vector3(s*.32f,.02f,.19f),Vector3.up*1.16f,.075f,a.Metal,solid);
            a.Pipe(t,new Vector3(0,.02f,-.34f),Vector3.up*1.16f,.075f,a.Metal,solid);
            a.Box(t,"Корпус камеры",Vector3.up*1.21f,new Vector3(.57f,.26f,.34f),a.Beam,solid);
            a.Facet(t,"Объектив",new Vector3(0,1.21f,-.23f),new Vector3(.22f,.20f,.22f),a.White);
        }

        internal static void FireRing(IndustrialArt a,Transform parent,bool solid)
        {
            RustCampfire.Spawn(parent,solid);
        }
    }

    internal sealed partial class ZoneWorld
    {
        RustCampfire BuildFire(Transform holder,FieldDevice device,string key)
        {
            holder.rotation=Quaternion.Euler(0,device.yaw,0);
            var rig=RustCampfire.Spawn(holder,true);
            if(!rig)return null;
            rig.SetLit(false);
            var use=game.Attach(holder,Vector3.up*.26f,"Костёр",ActionKind.Stove,key);
            use.GetComponent<SphereCollider>().radius=.59f;
            var stove=use.gameObject.AddComponent<FieldStove>();
            stove.Device=device;stove.Fire=rig.HotRoot;
            return rig;
        }

        static Mesh looseHearthRock;
        static Material hearthRockMaterial;
        static Vector3 CampStockOffset(int n)=>n==0?new Vector3(1.34f,0,-.52f):new Vector3(-1.37f,0,.24f);
        internal bool NaturalStockPoint(Vector2Int cell,int n,out Vector3 p,out int item)
        {
            p=default;item=-1;
            if(n<0||n>1||!TryWildernessRuin(cell,out var site)||site.Kind!=WildernessKind.Firepit)return false;
            p=CampWorldPoint(site,n);item=n==0?Supplies.Stone:Supplies.Wood;return true;
        }
        Vector3 CampWorldPoint(WildernessSite s,int n)
        {
            var p=new Vector3(s.Center.x,0,s.Center.y)+Quaternion.Euler(0,s.Yaw,0)*CampStockOffset(n);
            p.y=Ground(p.x,p.z);return p;
        }
        void BuildNaturalHearth(Transform marker,Vector2Int cell,WildernessSite site)
        {
            string cellKey=WorldLayout.Key(cell.x,cell.y),key="wildfire/"+seed+"/"+cellKey;
            var device=game.FindNaturalHearth(key,marker.position,site.Yaw);
            // BuildFire applies the stored world yaw; the marker also owns the rotated stock offsets.
            var holder=IndustrialArt.Group(marker,"Стоянка",Vector3.zero);
            var rig=BuildFire(holder,device,key);

            if(!rig)return;

            // Both are existing on-disk art, not procedural stand-ins. One existing fuel log is
            // moved to the side, not duplicated. The authored firebed remains usable after gathering it.
            Transform looseLog=rig.transform.Find("Scanned charred crossed log 0");
            for(int n=0;n<2;n++){
                string loot="forage/"+cellKey+"/camp/"+n;
                if(game.Harvested(loot)){if(n==1 && looseLog){looseLog.gameObject.SetActive(false);Object.Destroy(looseLog.gameObject);}continue;}
                var at=CampWorldPoint(site,n);
                var part=IndustrialArt.Group(marker,n==0?"Камень стоянки":"Полено стоянки",Vector3.zero);
                part.position=at;Renderer rend=null;Transform visualRoot=null;
                if(n==0){
                    if(!looseHearthRock)looseHearthRock=Resources.Load<Mesh>("FieldSurvey/ClosedRock_24");
                    if(!hearthRockMaterial)hearthRockMaterial=Resources.Load<Material>("FieldSurvey/SurveyRock");
                    if(looseHearthRock&&hearthRockMaterial){
                        var visual=IndustrialArt.Group(part,"Камень",Vector3.zero);
                        visualRoot=visual;visual.localScale=new Vector3(.35f,.25f,.31f);
                        visual.gameObject.AddComponent<MeshFilter>().sharedMesh=looseHearthRock;
                        rend=visual.gameObject.AddComponent<MeshRenderer>();rend.sharedMaterial=hearthRockMaterial;
                    }
                }else if(looseLog){
                    visualRoot=looseLog;looseLog.SetParent(part,true);looseLog.position=at;
                    rend=looseLog.GetComponentInChildren<Renderer>(true);
                }
                if(!rend){Object.Destroy(part.gameObject);Debug.LogWarning("Natural hearth: missing pickup art "+loot);continue;}
                // Use rendered bounds: the scanned log's pivot is not guaranteed to sit on terrain.
                var mid=rend.bounds.center;
                visualRoot.position+=new Vector3(at.x-mid.x,at.y-rend.bounds.min.y-.012f,at.z-mid.z);
                int item=n==0?Supplies.Stone:Supplies.Wood;
                var pick=game.Attach(part,new Vector3(0,Mathf.Clamp(rend.bounds.center.y-at.y,.09f,.32f),0),
                    "Подобрать: "+Supplies.Name[item],ActionKind.Gather,loot,"",Supplies.Id[item],item);
                pick.GetComponent<SphereCollider>().radius=n==0?.23f:.31f;
            }
        }
    }

    internal sealed partial class SectorGame
    {
        FieldStove pendingFire;
        internal void Crackle(Transform flame) => RealEnvironmentAudio.AttachFire(flame);
        internal FieldDevice FindNaturalHearth(string key,Vector3 position,float yaw)=>state.FindNaturalHearth(key,position,yaw);
        void SaveHearthState(FieldDevice d)=>state.SaveHearthState(d);
        bool ExtinguishHearth(FieldDevice d)
        {
            if(d==null||!d.campfire||!d.lit)return false;
            if(d.cookReadyAt!=0){Notice("Сначала завершите готовку и заберите еду");return false;}
            d.lit=false;SaveHearthState(d);Spatial("sizzle",d.position,.33f,5);Notice("Костёр потушен");return true;
        }
        internal bool NearFlame(Vector3 p,float radius,out Vector3 fire)
        {
            fire=default;
            if(state==null)return false;
            float best=radius*radius;FieldDevice nearest=null;
            void Scan(System.Collections.Generic.List<FieldDevice> list){
                if(list==null)return;
                foreach(var d in list){
                    if(d==null||!d.campfire||!d.lit)continue;
                    float dist=(d.position-p).sqrMagnitude;
                    if(dist>=best)continue;
                    best=dist;nearest=d;
                }
            }
            Scan(state.devices);Scan(state.wildernessHearths);
            if(nearest==null)return false;
            fire=nearest.position;return true;
        }
        float campfireContactClock;
        bool inCampfireFlame;
        readonly RaycastHit[] fireContactHits=new RaycastHit[16];
        void TickCampfireContact(float dt)
        {
            inCampfireFlame=false;
            if(creativeMode||Indoor||driving||passengerRiding||metroRiding||noclipActive||health<=0||!controller||!controller.enabled)
            {campfireContactClock=0;return;}
            var center=controller.transform.TransformPoint(controller.center);
            float radius=controller.radius*Mathf.Max(Mathf.Abs(controller.transform.lossyScale.x),Mathf.Abs(controller.transform.lossyScale.z));
            float half=Mathf.Max(radius,controller.height*Mathf.Abs(controller.transform.lossyScale.y)*.5f);
            foreach(var stove in FieldStove.Active){
                if(!stove||stove.Device==null||!stove.Device.campfire||!stove.Device.lit||!stove.Fire||!stove.Fire.activeInHierarchy)continue;
                var point=stove.Device.position;
                if(!SurvivalRulesFix15.FlameContact(center.x-point.x,center.z-point.z,center.y-half,center.y+half,radius,point.y))continue;
                // Do not turn warmth near the fire or behind an adjacent wall into damage.
                var flame=point+Vector3.up*.42f;var toward=center-flame;
                bool blocked=false;
                int count=Physics.RaycastNonAlloc(flame,toward.normalized,fireContactHits,toward.magnitude,1<<8,QueryTriggerInteraction.Ignore);
                if(count==fireContactHits.Length)continue;
                for(int i=0;i<count;i++){
                    var hit=fireContactHits[i].collider;
                    if(hit && hit!=controller && !hit.transform.IsChildOf(stove.transform.parent)){blocked=true;break;}
                }
                if(!blocked){inCampfireFlame=true;break;}
            }
            if(!inCampfireFlame){campfireContactClock=0;return;}
            campfireContactClock+=dt;
            if(campfireContactClock>=SurvivalRulesFix15.FireTickSeconds){
                campfireContactClock-=SurvivalRulesFix15.FireTickSeconds;
                Damage(SurvivalRulesFix15.FireTickDamage,-1);
            }
        }
        void RestAtFire(float dt)
        {
            if(inCampfireFlame || Indoor || driving || noclipActive || !NearFlame(PlayerPosition,4,out var p) ||
                Physics.Linecast(p+Vector3.up*.56f,PlayerPosition+Vector3.up*.8f,1<<8,QueryTriggerInteraction.Ignore))return;
            if(health>0 && cardiacAt<0 && infection<=0 && Time.time>=recoveryAt)
                health=Mathf.Min(MaxHealth,health+1.5f*dt);
            stamina=Mathf.Min(MaxStamina,stamina+6*dt*Sleep966Recovery);
            energy=Mathf.Min(MaxEnergy,energy+3*dt*Sleep966Recovery);
        }
        FieldStove UnlitFire()
        {
            var use=FindInteraction();
            if(!use || use.Kind!=ActionKind.Stove || Indoor || (use.transform.position-PlayerPosition).sqrMagnitude>8.41f)return null;
            var fire=use.GetComponent<FieldStove>();
            return fire && fire.Device.campfire && !fire.Device.lit?fire:null;
        }
        bool TryKindle()
        {
            var fire=UnlitFire();
            if(!fire)return false;
            if(impactAt<0 && Time.time>=meleeAt){
                Strike();
                if(impactAt>=0){pendingFire=fire;lightingStroke=true;}
            }
            return true;
        }
        void StrikeFlint(bool held,float roll)
        {
            var fire=pendingFire;pendingFire=null;
            if(!fire || !held || HeldSupply!=Supplies.Stone || fire!=UnlitFire())return;
            var p=fire.Device.position+Vector3.up*.34f;
            Spatial("flint",p,.67f,9);
            ContactDust(p,true);
            fire.Device.lit=roll<.38f;
            if(fire.Device.lit){SaveHearthState(fire.Device);Spatial("sizzle",p,.7f,9);}
            Notice(fire.Device.lit?$"Костёр горит · [{GameKeys.Label(KeyCode.F)}] готовить":"Искры · продолжайте чиркать");
        }
    }
}
