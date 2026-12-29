using System;
using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // This is a local life transition, never a world reload. Keep the generation, clock,
        // inventories, faction/SCP progression, transport state and network session alive.
        bool survivalRespawnPending,verifyNoStarterBase;
        Vector3 continuousHostStart;
        float survivalRetryAt, survivalSaveAt, survivalSaveNoticeAt;
        const float SurvivalAutosaveInterval=60f, SurvivalAutosaveRetry=10f, SurvivalAutosaveNoticeInterval=60f;
        readonly Dictionary<string,Interior> survivalRooms = new Dictionary<string,Interior>(StringComparer.Ordinal);
        internal bool ContinuousRespawnPending => survivalRespawnPending;
        internal void RetireContinuousRooms()
        {
            foreach(var room in survivalRooms.Values)room.Dispose();
            survivalRooms.Clear();survivalRespawnPending=false;survivalRetryAt=0;survivalSaveAt=0;survivalSaveNoticeAt=0;
        }
        void RetainSurvivalRoom(Interior room)
        {
            if(room==null||room.AttachedLab)return;
            room.Show(false);
            if(survivalRooms.TryGetValue(room.ItemDropArea,out var prior)&&prior!=room)prior.Dispose();
            survivalRooms[room.ItemDropArea]=room;
        }
        Interior RestoreContinuousRoom(Location dest,string key)
        {
            var id=dest+"/"+key;
            if(!survivalRooms.TryGetValue(id,out var room))return null;
            survivalRooms.Remove(id);room.Show(true);return room;
        }
        Vector3 SurvivalExteriorAnchor()
        {
            for(int i=0;i<previous.Count;i++)if(previous[i].Location==Location.Zone)return previous[i].Position;
            return Indoor?world.Base:PlayerPosition;
        }
        bool SurvivalLanding(Vector3 center,float minRadius,float maxRadius,int seed,out Vector3 landing,bool allowNearFactionBase=false)
        {
            landing=default;
            var war=state.factionWar;
            bool validatedGuestWar=lanGuestWorld&&LanActive&&FactionWar.Valid(war,state.seed);
            if(allowNearFactionBase&&!validatedGuestWar)return false;
            var random=new System.Random(seed);
            // Bounded work per attempt: no new chunk load for each candidate.
            for(int i=0;i<64;i++)
            {
                float a=(float)random.NextDouble()*Mathf.PI*2;
                float r=Mathf.Lerp(minRadius,maxRadius,(float)random.NextDouble());
                var q=center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                if(!ExteriorAllows(q,PlayerBoundaryMargin))continue;
                if(world.Sketch!=null&&world.Sketch.Water(FlatPoint(q))>-.6f)continue;
                float y=world.Height(q.x,q.z);
                if(float.IsNaN(y)||float.IsInfinity(y))continue;
                if(!Physics.Raycast(new Vector3(q.x,y+1.25f,q.z),Vector3.down,out var h,2.65f,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                    h.normal.y<.8f||Mathf.Abs(h.point.y-y)>.8f||h.collider.attachedRigidbody!=null||
                    h.collider.transform.IsChildOf(pawn))continue;
                float rad=controller.radius+.04f;
                var p=h.point+Vector3.up*.085f;
                if(Physics.CheckCapsule(p+Vector3.up*rad,p+Vector3.up*(1.76f-rad),rad,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                    Physics.CheckCapsule(p+Vector3.up*rad,p+Vector3.up*(1.76f-rad),rad,1<<HazardLayer,QueryTriggerInteraction.Collide))continue;
                bool threatened=false;
                foreach(var mob in outdoors.Creatures)
                    if(mob!=null&&mob.HitPoints>0&&(mob.Position-p).sqrMagnitude<100f){threatened=true;break;}
                if(threatened)continue;
                if(validatedGuestWar&&SurvivalGuestFactionThreat(war,p))continue;
                if(!allowNearFactionBase&&state.factionWar?.bases!=null)
                    foreach(var b in state.factionWar.bases)
                        if(b!=null&&(FactionFloor(b.position)-p).sqrMagnitude<22*22){threatened=true;break;}
                if(threatened)continue;
                // A collision-only guard cannot rule out a tree, door or hazard.
                // Materialize the candidate itself and repeat the capsule checks before committing.
                if(!world.StreamHasChunk(world.Coordinate(p)))
                {
                    world.PrepareLanding(p);
                    Physics.SyncTransforms();
                    if(Physics.CheckCapsule(p+Vector3.up*rad,p+Vector3.up*(1.76f-rad),rad,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                       Physics.CheckCapsule(p+Vector3.up*rad,p+Vector3.up*(1.76f-rad),rad,1<<HazardLayer,QueryTriggerInteraction.Collide))
                    {
                        world.ReleaseSectorVisuals(world.Coordinate(p));
                        continue;
                    }
                }
                landing=p;return true;
            }
            return false;
        }
        // A guest cannot exceed the existing host pose limits. Relax only the abstract
        // HQ radius when a validated host snapshot proves no combat-capable squad or
        // independent dangerous SCP is near this candidate. All physical probes remain.
        bool SurvivalGuestFactionThreat(FactionWarSave war,Vector3 position)
        {
            var p=FlatPoint(position);
            foreach(var squad in war.squads)
            {
                if(squad.hp<=0||war.defeated[(int)squad.side])continue;
                bool dangerous=FactionWar.ActiveEncounter(war,squad)||
                    (!FactionWar.Ally(war,squad.side,state.role)&&
                     (squad.side==FactionId.Goc||squad.side==FactionId.Foundation||squad.aggressiveUntil>war.clock));
                if(!dangerous)continue;
                // ContactRadius is the same radius used by ordinary faction targeting.
                float radius=FactionWar.ContactRadius(squad,war.clock)*1.35f+3f;
                if((FormationPoint(war,squad,0)-p).sqrMagnitude<radius*radius||
                    (squad.hp>38&&(FormationPoint(war,squad,1)-p).sqrMagnitude<radius*radius))return true;
            }
            foreach(var anomaly in war.anomalies)
                if(!anomaly.isDClass&&FactionWar.Dangerous(anomaly.code)&&
                    (anomaly.status==FactionObjectStatus.Wild||anomaly.status==FactionObjectStatus.Freed)&&
                    (anomaly.position-p).sqrMagnitude<144f)return true;
            return false;
        }

        void QueueSurvivalRespawn()
        {
            // Allow the cause and elapsed time to be read before auto-respawn.
            // The world keeps ticking, and the button can still skip the delay.
            survivalRespawnPending=true;survivalRetryAt=Time.unscaledTime+2.5f;
        }
        bool TryContinuousRespawn()
        {
            if(!started||state==null||world==null||panel!=Panel.Lost)return false;
            var anchor=SurvivalExteriorAnchor();
            // The host independently validates guest Pose and indoorв†’surface returns.
            // Keep a guest's ordinary respawn within the existing 18m/80m gates.
            if(lanGuestWorld&&LanActive&&LanFind(LanSelfId)!=null)
            {
                var peer=LanFind(LanSelfId);
                if(peer.Area==0)anchor=peer.Position;
                else if(peer.HadOutside)anchor=peer.Outside;
            }
            world.Show(true);outdoors.Show(true);
            world.LoadAround(anchor,true);world.RefreshVehicles(anchor);Physics.SyncTransforms();
            var wasEnabled=controller.enabled;controller.enabled=false;
            bool found=SurvivalLanding(anchor,lanGuestWorld?5f:42f,lanGuestWorld?10f:86f,
                UnityEngine.Random.Range(int.MinValue/2,int.MaxValue/2),out var at);
            if(!found&&lanGuestWorld&&LanActive)
                found=SurvivalLanding(anchor,5f,10f,UnityEngine.Random.Range(int.MinValue/2,int.MaxValue/2),out at,allowNearFactionBase:true);
            controller.enabled=wasEnabled;
            if(!found)
            {
                // Leave the actual life dead; retry safely rather than dropping through geometry.
                if(Indoor&&!OnResearchFloor){world.Show(false);outdoors.Show(false);}
                survivalRetryAt=Time.unscaledTime+2f;
                return false;
            }
            ResetMetroSession();ResetPassenger();ResetDriving();ResetNoclip();Reset1499Session();
            // Keep interiors and their instance-specific doors/loot. A research floor is owned
            // by its chunk and is NOT disposed here.
            if(!RetainExpandedScpRoom(interior,location))RetainSurvivalRoom(interior);
            foreach(var frame in previous)if(!RetainExpandedScpRoom(frame.Interior,frame.Location))RetainSurvivalRoom(frame.Interior);
            previous.Clear();interior=null;location=Location.Zone;
            // Keep the live attached research gate pointer. Normal walking out of B1
            // also leaves its open door and inactive console intact; CrossResearchDoor
            // needs this pointer for the next physical entry. Destroyed chunks reset naturally.
            if(!openedBlock)openedBlock=null;
            world.Show(true);outdoors.Show(true);
            infection=adrenaline=protection=boost=invisible=blackout=nightVision=phaseDelay=0;
            state.mushroomPoisonRemaining=0;
            biteBleed=0;cardiacAt=-1;pendingPocket=false;airBulletSpent=false;recoil=Vector3.zero;
            wardUntil=markUntil=scanUntil=dashClock=rollClock=hitFlash=blinkClock=0;
            Array.Clear(trauma,0,trauma.Length);marked=null;Running=false;
            health=MaxHealth;stamina=MaxStamina;energy=MaxEnergy;battery=100;
            Teleport(at,UnityEngine.Random.Range(0f,360f));
            world.LoadAround(at,true);
            damageGrace=Time.time+5f;
            // Metro boarding disabled the legacy on-foot arm space. A death reset
            // releases coach/audio, not its arm visibility; restore the actual foot rig.
            if(viewArms)viewArms.gameObject.SetActive(true);
            RefreshHeldItem();
            survivalRespawnPending=false;RustStartLife();Open(null);UpdateAmbience();
            if(LanActive)UpdateLanPose();
            if(!lanGuestWorld&&!verifying&&!WriteCurrentCheckpoint())Notice("Не удалось сохранить мир после возрождения.");
            else Notice("Вы возродились. Мир продолжает жить.");
            return true;
        }
        void TickDeadContinuousWorld(float dt,float clockDt=-1f)
        {
            if(dt<=0||world==null||state==null)return;
            // Do not advance personal damage, movement, or a suspended passenger coach while dead.
            // These are normal authority-bound world systems, with no passenger/body registered.
            AdvanceShiftClock(clockDt<0?dt:clockDt);
            StepFactionWorld(dt);
            world.AdvanceDeepMetroLifts(dt,null);
        }
        void TickContinuousSurvival()
        {
            if(!started||state==null)return;
            if(survivalRespawnPending&&Time.unscaledTime>=survivalRetryAt){TryContinuousRespawn();return;}
            if(verifying||lanGuestWorld||health<=0||Time.unscaledTime<survivalSaveAt)return;
            if(WriteCurrentCheckpoint()){
                survivalSaveAt=Time.unscaledTime+SurvivalAutosaveInterval;
                survivalSaveNoticeAt=0f;
            }else{
                // A failed automatic checkpoint is not a successful save. Retry,
                // but do not hammer a full/unavailable disk or spam the HUD.
                survivalSaveAt=Time.unscaledTime+SurvivalAutosaveRetry;
                if(Time.unscaledTime>=survivalSaveNoticeAt){
                    survivalSaveNoticeAt=Time.unscaledTime+SurvivalAutosaveNoticeInterval;
                    Notice("Не удалось автоматически сохранить мир. Повтор через 10 секунд.");
                }
            }
        }
        void CaptureContinuousCheckpoint()
        {
            if(!started||state==null||world==null)return;
            state.found=new List<string>(collected);state.known=new List<string>(known);
            state.savedWorldClock=Mathf.Repeat(clock,ShiftLength);
            state.hasSavedWorldClock=true;
            // Do not store a car seat, train cabin, anomaly interior or noclip position
            // as an exterior spawn. Last known exterior point stays intact in the save.
            if(health>0&&!Indoor&&!driving&&!metroRiding&&!passengerRiding&&!noclipActive&&
                ExteriorAllows(PlayerPosition,PlayerBoundaryMargin))
            {
                var p=PlayerPosition;
                if(Mathf.Abs(p.y-world.Height(p.x,p.z))<1.6f)
                {state.savedSurfacePosition=p;state.hasSavedSurfacePosition=true;}
            }
        }
        Vector3 ContinuousStartCenter()=>lanGuestWorld&&LanActive?lan.World.Start:
            state.hasSavedSurfacePosition&&ExteriorAllows(state.savedSurfacePosition,PlayerBoundaryMargin)?state.savedSurfacePosition:world.Base;
        Vector3? SelectContinuousStart()
        {
            var center=ContinuousStartCenter();
            // Begin loaded terrain and spawned the actual parking records before this point.
            world.RefreshVehicles(center);Physics.SyncTransforms();
            bool was=controller.enabled;controller.enabled=false;
            bool restore=state.hasSavedSurfacePosition;
            int probeSeed=unchecked(state.seed+(lanGuestWorld?LanSelfId:0));
            bool found=SurvivalLanding(center,lanGuestWorld?1.5f:(restore?0:38f),lanGuestWorld?10f:(restore?3f:92f),probeSeed,out var p);
            if(!found&&!lanGuestWorld)found=SurvivalLanding(center,20f,95f,unchecked(state.seed+831),out p);
            controller.enabled=was;
            return found?(Vector3?)p:null;
        }
    }
}
