using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        float FieldFov=>RustFieldFov;
        const int RangedFxCount=32;
        int rangedItem=-1, rangedBurst, rangedShotsFired;
        bool rangedDrawing, rangedDry;
        bool airBulletSpent; // Per continuous flight, not per weapon or trigger press.
        float rangedWait, rangedReloadLeft, rangedReloadTotal, rangedDrawTime, rangedHit;
        float rangedDrift, dispersion, cycleTime=10, travelPenalty;
        bool stringCycle, nocking;
        float releasedPull;
        float BowNock(RangedItem w)=>nocking?Mathf.Clamp01((cycleTime-.115f)/w.Reload):0;
        float ReloadFraction=>RangedReloading?1-rangedReloadLeft/Mathf.Max(.01f,rangedReloadTotal):0;
        float WeaponCycle(RangedItem spec)=>Mathf.Clamp01(cycleTime/Mathf.Max(.055f,spec.Interval));
        static bool LoadsOne(RangedItem w)=>w.Family==RangedFamily.Shotgun && w.Style>=1 && w.Style<=2;
        void StartLoad(RangedItem w)
        {
            rangedReloadTotal=rangedReloadLeft=LoadsOne(w)?w.Reload*.39f:w.Reload;
            rangedDrawing=false;rangedDrawTime=RangedCharge=0;rangedBurst=0;
            stringCycle=nocking=false;
            HandleSound(w);
        }
        Vector3 rangedLastImpact;
        readonly RaycastHit[] rangedHits=new RaycastHit[48];
        readonly LineRenderer[] rangedTraces=new LineRenderer[RangedFxCount];
        readonly float[] rangedTraceEnds=new float[RangedFxCount];
        int rangedTraceHead;
        Material rangedTraceMaterial;
        internal float RangedAimBlend{get;private set;}
        internal float RangedKick{get;private set;}
        internal float RangedCharge{get;private set;}
        internal bool RangedAiming{get;private set;}
        internal bool RangedReloading=>rangedReloadLeft>0;
        internal float RangedReloadPose=>RangedReloading?
            Mathf.Sin(Mathf.PI*Mathf.Clamp01(1-rangedReloadLeft/Mathf.Max(.01f,rangedReloadTotal))):0;

        int RangedReserve(int id)=>state!=null && state.pack!=null && id>=0 && id<state.pack.Length?
            Mathf.Max(0,state.pack[id]):0;

        void CancelRanged()
        {
            if(manipulation)manipulation.Stop();
            EndFlash();
            stringCycle=nocking=false;releasedPull=0;
            rangedItem=-1;rangedBurst=0;
            rangedDrift=dispersion=travelPenalty=0;cycleTime=10;
            rangedDrawing=rangedDry=RangedAiming=false;
            rangedDrawTime=rangedReloadLeft=rangedReloadTotal=rangedHit=RangedCharge=RangedKick=RangedAimBlend=0;
            if(eye!=null)eye.fieldOfView=FieldFov;
            for(int i=0;i<rangedTraces.Length;i++)if(rangedTraces[i]!=null)rangedTraces[i].enabled=false;
        }

        // Real on-foot input passes through this same step used by the standalone fixture.
        bool StepRanged(float dt,bool fireDown,bool fireHeld,bool fireUp,bool aimHeld,bool reloadDown)
        {
            // Movement already updated the controller's contact. Observe landings even when unarmed.
            if(controller!=null && controller.enabled && controller.isGrounded)airBulletSpent=false;
            dt=Mathf.Clamp(dt,0,.25f);
            float carry=Mathf.Clamp(dt-rangedWait,0,dt);
            bool continuous=rangedWait>0 && (rangedBurst>0 || (fireHeld && !fireDown));
            rangedWait=Mathf.Max(0,rangedWait-dt);
            cycleTime+=dt;
            dispersion=Mathf.MoveTowards(dispersion,0,dt*(crouched?1.64f:1.04f));
            AdvanceMissiles(dt);
            rangedHit=Mathf.Max(0,rangedHit-dt);
            RangedKick=Mathf.MoveTowards(RangedKick,0,dt*4.6f);
            for(int i=0;i<rangedTraces.Length;i++)
                if(rangedTraces[i]!=null && rangedTraces[i].enabled && Time.time>=rangedTraceEnds[i])
                    rangedTraces[i].enabled=false;
            if(!RangedCatalog.TryGet(HeldSupply,out var item) || Frozen || driving || passengerRiding || metroRiding || noclipActive)
            {
                if(rangedItem>=0 || RangedAimBlend>0)CancelRanged();
                return false;
            }
            if(rangedItem!=item.Item)
            {
                CancelRanged();
                rangedItem=item.Item;
            }
            if(!fireHeld || fireDown)rangedDry=false;
            float delay=EjectDelay(item);
            if(delay>0 && cycleTime>=delay && cycleTime-dt<delay)ThrowCase(item,0);
            // Return from the release before reaching for another arrow. A bow
            // only presents a reserve arrow, while the latch takes an actual bolt.
            if(stringCycle && cycleTime>=.115f){
                stringCycle=false;
                if(RangedReserve(item.Ammo)>0){
                    if(item.Family==RangedFamily.Crossbow)StartLoad(item);
                    else {nocking=true;HandleSound(item);}
                }
            }
            if(nocking&&BowNock(item)>=1)nocking=false;
            float move=Running?1:controller.enabled?Mathf.Clamp01(controller.velocity.magnitude*.135f):0;
            travelPenalty=Mathf.MoveTowards(travelPenalty,move,dt*4);
            if(fireDown && RangedReloading && LoadsOne(item) && LoadedRanged(item.Item)>0)
            {
                rangedReloadLeft=0;
                manipulation.Stop();
            }
            if(reloadDown && !RangedReloading && !nocking && !stringCycle && LoadedRanged(item.Item)<item.Capacity)
            {
                if(RangedReserve(item.Ammo)>0)
                {
                    StartLoad(item);
                }
                else Notice("Боеприпасы закончились");
            }
            if(RangedReloading)
            {
                float previous=ReloadFraction;
                rangedReloadLeft=Mathf.Max(0,rangedReloadLeft-dt);
                if(RetainsBrass(item)&&previous<.22f&&(!RangedReloading||ReloadFraction>=.22f))
                    EjectRetained(item);
                if(!RangedReloading)
                {
                    int already=LoadedRanged(item.Item), missing=Mathf.Max(0,item.Capacity-already);
                    int moved=ConsumeRangedReserve(item.Ammo,LoadsOne(item)?Mathf.Min(1,missing):missing);
                    if(moved>0)SetLoadedRanged(item.Item,already+moved);
                    if(moved>0 && LoadsOne(item) && missing>moved && RangedReserve(item.Ammo)>0)
                        StartLoad(item);
                }
            }

            bool stringWeapon=item.Family==RangedFamily.Crossbow||item.Family==RangedFamily.Bow;
            RangedAiming=aimHeld&&!RangedReloading&&!nocking;
            RangedAimBlend=Mathf.MoveTowards(RangedAimBlend,RangedAiming?1:0,
                dt*(stringWeapon?(RangedAiming?4.7f:6.25f):(RangedAiming?7.4f:10.4f)));
            float zoom=item.Family==RangedFamily.Sniper?(item.Style==0?31:24):
                item.Family==RangedFamily.Rifle?(item.Style==2?38:49):
                item.Family==RangedFamily.Pistol||item.Family==RangedFamily.Revolver?55:
                item.Family==RangedFamily.Bow || item.Family==RangedFamily.Crossbow?56:53;
            eye.fieldOfView=Mathf.Lerp(FieldFov,zoom,RangedAimBlend*RangedAimBlend);
            if(RangedReloading || reloadDown)return true;

            if(item.Mode==RangedMode.Charge)
            {
                bool newBowDraw=false;
                if(fireDown && rangedWait<=0)
                {
                    if(RangedReady(item)){rangedDrawing=true;rangedDrawTime=0;newBowDraw=item.Family==RangedFamily.Bow;HandleSound(item,true);}
                    else RangedDryClick();
                }
                if(rangedDrawing && !newBowDraw && (fireHeld || fireUp))
                    rangedDrawTime=Mathf.Min(Mathf.Max(.15f,item.Charge),rangedDrawTime+dt);
                RangedCharge=rangedDrawing?Mathf.Clamp01(rangedDrawTime/Mathf.Max(.15f,item.Charge)):0;
                if(rangedDrawing && (fireUp || (!fireHeld&&!fireDown)))
                {
                    manipulation.Stop();
                    if(fireUp){
                        if(item.Family==RangedFamily.Bow){
                            if(TryBowDrawPower(RangedCharge,out var power)) FireRanged(item,power);
                        }else if(RangedCharge>=.14f)FireRanged(item,Mathf.Lerp(.48f,1,RangedCharge));
                    }
                    rangedDrawing=false;rangedDrawTime=RangedCharge=0;
                }
                return true;
            }

            bool requested=item.Mode==RangedMode.Auto ? fireDown||fireHeld : fireDown;
            if(item.Mode==RangedMode.Burst)
            {
                if(fireDown && rangedWait<=0 && rangedBurst==0)rangedBurst=Mathf.Clamp(item.Burst,2,5);
                requested=rangedBurst>0;
            }
            if(requested && rangedWait<=0)
            {
                if(FireRanged(item,1))
                {
                    if(continuous && (item.Automatic || rangedBurst>0))
                        rangedWait=Mathf.Max(.001f,rangedWait-Mathf.Min(item.Interval*.85f,carry));
                    if(rangedBurst>0 && --rangedBurst==0)rangedWait=Mathf.Max(rangedWait,.25f);
                }
                else rangedBurst=0;
            }
            return true;
        }

        bool RangedReady(RangedItem item)=>LoadedRanged(item.Item)>0 ||
            (item.Family==RangedFamily.Bow && RangedReserve(item.Ammo)>0);

        void RangedDryClick()
        {
            if(rangedDry)return;
            rangedDry=true;
            Sound("range-dry",.53f);
            rangedWait=Mathf.Max(rangedWait,.17f);
            Notice(RangedCatalog.TryGet(HeldSupply,out var spec) && RangedReserve(spec.Ammo)>0?
                $"Пусто · [{GameKeys.Label(KeyCode.R)}] перезарядить":"Нет боеприпасов");
        }

        float ShotSpread(RangedItem item)
        {
            float stability=(crouched?.78f:1)*(1+travelPenalty*.83f+dispersion*.87f);
            float focus=Mathf.Lerp(1,item.Pellets>1?.76f:.28f,RangedAimBlend);
            if(item.Pellets==1 && !item.Automatic && item.Mode!=RangedMode.Burst)
                focus*=Mathf.Clamp01(.63f*(1-RangedAimBlend)+travelPenalty*.61f+dispersion*.73f);
            return item.Spread*stability*focus;
        }

        // Arcade draw tuning. Flight.Power and Flight.Remaining take this same release snapshot.
        static bool TryBowDrawPower(float draw,out float power){
            power=0;if(!(draw>=.14f))return false;
            float t=Mathf.Clamp01((draw-.14f)/.86f);
            power=Mathf.Lerp(.22f,1f,t*(.65f+.35f*t));return true;
        }
        static float BowFlightSpeed(float power)=>43f*Mathf.Lerp(.28f,1f,Mathf.Clamp01(power));

        bool FireRanged(RangedItem item,float power)
        {
            if(ArrowKind(item.Family) && (ReservedArrowDrops()+(state.droppedItems?.Count??0)>=MaximumDroppedRecords ||
               System.Array.TrueForAll(flyingRounds,f=>f.Remaining>0 && f.Room==Encounter))){
                Notice("Сначала подберите оставленные стрелы.");return false;
            }
            bool airborneBullet=FiresBrass(item) && controller!=null && controller.enabled && !controller.isGrounded;
            if(airborneBullet && airBulletSpent)return false;
            int loaded=LoadedRanged(item.Item);
            if(loaded>0)SetLoadedRanged(item.Item,loaded-1);
            // The bow can nock directly from reserve. Nothing is removed until a real release.
            else if(item.Family!=RangedFamily.Bow || ConsumeRangedReserve(item.Ammo,1)!=1)
            {RangedDryClick();return false;}
            if(airborneBullet)airBulletSpent=true; // Only a successful ammunition spend uses the allowance.
            rangedWait=Mathf.Max(.055f,item.Interval);
            rangedShotsFired++;
            cycleTime=0;
            rangedDrift=Mathf.Sin(rangedShotsFired*2.39f)*1.53f;
            RangedKick=Mathf.Min(1,RangedKick+KickFor(item.Family)*(crouched?.83f:1));
            Report(item,power);
            float reportRadius=item.Family==RangedFamily.Bow?26:item.Family==RangedFamily.Crossbow?32:60;
            EmitNoise(new NoiseEvent(NoiseSource.Shot,eye.transform.position,reportRadius,reportRadius==60?1:.82f));
            if(item.Family==RangedFamily.Bow||item.Family==RangedFamily.Crossbow){
                releasedPull=RangedCharge;stringCycle=true;
            }
            TriggerEffects(item);

            var view=eye.transform;
            var origin=view.position;
            var muzzle=RangedMuzzle(origin+view.forward*.45f+view.right*.18f-view.up*.15f);
            int pellets=Mathf.Clamp(item.Pellets,1,14);
            float spread=ShotSpread(item);
            dispersion=Mathf.Min(1,dispersion+KickFor(item.Family)*.64f);
            Vector3 flightAxis=Quaternion.AngleAxis(spread*.37f*rangedDrift,view.up)*view.forward;
            if(LaunchMissile(item,origin,muzzle,flightAxis,power))return true;
            bool struck=false;
            Creature primary=null;
            for(int i=0;i<pellets;i++)
            {
                float noise=pellets==1?.34f+.38f*dispersion:Mathf.Sqrt((i+.42f)/pellets);
                float angle=(i*2.399963f+rangedShotsFired*.7548777f);
                var dir=Quaternion.AngleAxis(Mathf.Sin(angle)*spread*noise,view.right)*
                    Quaternion.AngleAxis(Mathf.Cos(angle)*spread*noise,view.up)*view.forward;
                var end=origin+dir*item.Range;
                if(BallisticContact(item,origin,dir,out var hit))
                {
                    end=hit.point;
                    var target=hit.collider.GetComponentInParent<Creature>();
                    if(i==0)primary=target;
                    float edge=Mathf.SmoothStep(0,1,(hit.distance/item.Range-.56f)/.44f);
                    float falloff=item.Family==RangedFamily.Sniper?0:item.Pellets>1?.49f:.24f;
                    float damage=item.Damage*power*(1-falloff*edge);
                    bool soldier=HitFactionCollider(hit.collider,damage,origin);
                    bool animal=HitWildlife(hit.collider,damage,origin,false);
                    struck|=soldier || animal || RangedHurt(target,damage,origin);
                    if(!target&&!animal&&!soldier&&(FiresBrass(item)||item.Family==RangedFamily.Shotgun||item.Family==RangedFamily.Nail))
                        BulletMark(item,hit,i==0);
                    if(i==0 && target==null && !animal)ImpactSparks(hit.point,hit.normal,false);
                }
                if(i==0)rangedLastImpact=end;
                if(i<4)DrawRangedTrace(muzzle,end,item.Family);
            }
            if(item.Family==RangedFamily.FireProjector)
                struck|=ScorchCone(origin,view.forward,item,primary);
            if(struck)
            {
                rangedHit=.19f;
                Sound("clang",.21f);
            }
            return true;
        }

        bool BallisticContact(RangedItem item,Vector3 start,Vector3 direction,out RaycastHit hit)
        {
            if(!FiresBrass(item)&&item.Family!=RangedFamily.Shotgun)
                return RangedRay(start,direction,item.Range,out hit);
            float speed=item.Family==RangedFamily.Sniper?760:item.Family==RangedFamily.Shotgun?310:470;
            int steps=Mathf.Clamp(Mathf.CeilToInt(item.Range/30),1,7);
            Vector3 from=start;
            for(int i=1;i<=steps;i++)
            {
                float travel=item.Range*i/steps,seconds=travel/speed;
                var to=start+direction*travel+Vector3.down*(4.9f*seconds*seconds);
                var segment=to-from;
                if(RangedRay(from,segment.normalized,segment.magnitude,out hit))
                {
                    hit.distance=Vector3.Distance(start,hit.point);
                    return true;
                }
                from=to;
            }
            hit=default;
            return false;
        }

        bool RangedRay(Vector3 start,Vector3 direction,float range,out RaycastHit nearest)
        {
            nearest=default;
            float closest=Mathf.Max(.1f,range);
            int mask=Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<11);
            int count=Physics.RaycastNonAlloc(start,direction,rangedHits,closest,mask,QueryTriggerInteraction.Ignore);
            if(count==rangedHits.Length)
            {
                foreach(var h in Physics.RaycastAll(start,direction,closest,mask,QueryTriggerInteraction.Ignore))
                    if(ShotSurface(h.collider) && h.distance<closest){nearest=h;closest=h.distance;}
            }
            else
                for(int i=0;i<count;i++)
                {
                    var h=rangedHits[i];
                    if(ShotSurface(h.collider) && h.distance<closest){nearest=h;closest=h.distance;}
                }
            Stage5ProxyRay(start,direction,ref closest,ref nearest);
            return nearest.collider!=null;
        }

        bool ShotSurface(Collider surface)=>surface!=controller && !surface.GetComponent<FenceMovementBarrier>();

        bool RangedHurt(Creature creature,float damage,Vector3 origin,Stage5Damage damageClass=Stage5Damage.Ranged)
        {
            if(creature==null || !creature.gameObject.activeInHierarchy || creature.Minion || creature.HitPoints<=0)return false;
            if(!creature.Stage5DamageIfBoss(Mathf.Max(0,damage),damageClass))creature.HitPoints=Mathf.Max(0,creature.HitPoints-Mathf.Max(0,damage));
            if(creature.Code!="096")creature.Stun=Mathf.Max(creature.Stun,.18f);
            if(damage>=36)creature.Knockback(origin);
            return true;
        }

        bool RangedPulse(Vector3 center,float damage)
        {
            if(Encounter==null)return false;
            bool struck=false;
            foreach(var creature in Encounter.Creatures)
            {
                if(creature==null || !creature.gameObject.activeInHierarchy || creature.HitPoints<=0)continue;
                var delta=creature.Eyes-center;
                float distance=delta.magnitude;
                if(distance>3.6f || distance<.08f)continue;
                Vector3 start=center+delta.normalized*.08f;
                if(RangedRay(start,delta.normalized,Mathf.Max(.1f,distance-.10f),out var h) &&
                    h.collider.GetComponentInParent<Creature>()!=creature)continue;
                struck|=RangedHurt(creature,damage*(1-distance/4.2f),center,Stage5Damage.Pulse);
            }
            return struck;
        }

        Vector3 RangedMuzzle(Vector3 fallback)
        {
            if(shownHeld==HeldSupply && shownHeld>=0 && shownHeld<heldObjects.Length && heldObjects[shownHeld]!=null)
            {
                var socket=heldObjects[shownHeld].GetComponent<FieldWeaponRig>()?.Front;
                if(socket!=null)return socket.position;
            }
            return fallback;
        }

        struct Flight
        {
            internal Interior Room;
            internal Vector3 Start,Position,Velocity,Offset;
            internal RangedFamily Kind;
            internal float Remaining,Power,Gravity,Age;
            internal bool Spent;
        }
        readonly Flight[] flyingRounds=new Flight[12];
        int nextFlight;
        bool LaunchMissile(RangedItem w,Vector3 origin,Vector3 tip,Vector3 forward,float force)
        {
            float speed,fall;
            switch(w.Family)
            {
                case RangedFamily.Bow:speed=BowFlightSpeed(force);fall=10.4f;break;
                case RangedFamily.Crossbow:speed=56;fall=10.4f;break;
                case RangedFamily.Blowpipe:speed=39;fall=8;break;
                case RangedFamily.Harpoon:speed=42;fall=9;break;
                case RangedFamily.Launcher:speed=32+w.Style*6;fall=w.Style==0?15:3;break;
                default:return false;
            }
            int k=nextFlight++%flyingRounds.Length;
            for(int j=0;j<flyingRounds.Length;j++){
                int candidate=(k+j)%flyingRounds.Length;
                if(flyingRounds[candidate].Remaining<=0 || flyingRounds[candidate].Room!=Encounter){k=candidate;break;}
                if(j==flyingRounds.Length-1 && ArrowKind(flyingRounds[k].Kind)){
                    int other=System.Array.FindIndex(flyingRounds,f=>!ArrowKind(f.Kind));
                    if(other<0)return true;k=other;
                }
            }
            HideArrowFlight(k);
            if(ArrowKind(w.Family))SetArrowFlightView(k,tip,forward,w.Family==RangedFamily.Crossbow);
            flyingRounds[k]=new Flight{Room=Encounter,Start=origin,Position=origin,Offset=tip-origin,
                Velocity=forward*speed,Gravity=fall,Kind=w.Family,Remaining=w.Range*force,Power=w.Damage*force};
            return true;
        }

        void AdvanceMissiles(float dt)
        {
            if(Frozen || dt<=0)return;
            for(int i=0;i<flyingRounds.Length;i++)
            {
                ref var f=ref flyingRounds[i];
                if(f.Remaining<=0){HideArrowFlight(i);continue;}
                if(f.Room!=Encounter){HideArrowFlight(i);f=default;continue;}
                bool arrow=ArrowKind(f.Kind);
                int steps=Mathf.CeilToInt(dt*60);
                float tick=dt/steps;
                var previous=f.Position+f.Offset*Mathf.Max(0,1-f.Age*8);
                for(int s=0;s<steps;s++)
                {
                    var change=Vector3.down*(f.Gravity*tick);
                    if(arrow)change-=f.Velocity*((.17f+f.Velocity.magnitude*.0035f)*tick);
                    Vector3 stride=(f.Velocity+change*.5f)*tick;
                    f.Velocity+=change;
                    float travel=Mathf.Min(stride.magnitude,f.Remaining);
                    var unit=stride.normalized;
                    RaycastHit hit;
                    if((arrow?ArrowContact(f.Position,unit,travel,out hit):RangedRay(f.Position,unit,travel,out hit)) && hit.distance<=travel)
                    {
                        f.Position=rangedLastImpact=hit.point;f.Remaining=0;
                        var victim=hit.collider.GetComponentInParent<Creature>();
                        if(arrow)EmbedArrow(hit.point,unit,hit.collider,f.Kind==RangedFamily.Crossbow);
                        bool direct=!f.Spent && (HitFactionCollider(hit.collider,f.Power,f.Start)||HitWildlife(hit.collider,f.Power,f.Start,false)||RangedHurt(victim,f.Power,f.Start));
                        bool blast=f.Kind==RangedFamily.Launcher;
                        if(blast)
                        {
                            direct|=RangedPulse(hit.point+hit.normal*.15f,f.Power*.46f);
                            Sound("range-heavy",.61f);
                        }
                        if(direct)
                        {
                            if(f.Kind==RangedFamily.Blowpipe&&victim!=null&&victim.Code!="096")
                                victim.Stun=Mathf.Max(victim.Stun,.83f);
                            rangedHit=.19f;Sound("clang",.21f);
                        }
                        else if(!blast)Sound("clang",.125f);
                        if(!arrow && (blast||!direct))ImpactSparks(hit.point,hit.normal,blast);
                        break;
                    }
                    f.Position+=unit*travel;f.Age+=tick;
                    f.Remaining-=travel;
                    if(arrow && f.Remaining<=0 && !f.Spent)
                    {
                        f.Spent=true;
                        f.Remaining=28;
                        f.Velocity=Vector3.ClampMagnitude(f.Velocity,9);
                    }
                    if(arrow && !Indoor && !world.DropChunkPresent(f.Position) && unit.y<0){
                        float land=world.Height(f.Position.x,f.Position.z);
                        if(f.Position.y<=land){var at=new Vector3(f.Position.x,land,f.Position.z);EmbedArrow(at,unit,null,f.Kind==RangedFamily.Crossbow);f.Remaining=0;}
                    }
                    if(f.Remaining<=0)break;
                }
                var tip=f.Position+f.Offset*(f.Remaining>0?Mathf.Max(0,1-f.Age*8):0);
                if(arrow){
                    if(f.Remaining>0)SetArrowFlightView(i,tip,f.Velocity.normalized,f.Kind==RangedFamily.Crossbow);
                    else HideArrowFlight(i);
                }else DrawRangedTrace(previous,tip,f.Kind);
                if(f.Remaining<=0)f=default;
            }
        }

        bool ScorchCone(Vector3 source,Vector3 direction,RangedItem w,Creature primary)
        {
            if(Encounter==null)return false;
            bool caught=false;
            foreach(var c in Encounter.Creatures)
            {
                if(!c||c==primary||!c.gameObject.activeInHierarchy||c.HitPoints<=0)continue;
                var delta=c.Eyes-source;
                float range=delta.magnitude;
                if(range>w.Range||range<.1f||Vector3.Dot(direction,delta)<range*.978f)continue;
                if(RangedRay(source,delta/range,range,out var hit)&&hit.collider.GetComponentInParent<Creature>()!=c)continue;
                caught|=RangedHurt(c,w.Damage*.67f,source);
            }
            return caught;
        }
        void ImpactSparks(Vector3 p,Vector3 normal,bool blast)
        {
            Vector3 right=Vector3.Cross(normal,Mathf.Abs(normal.y)>.96f?Vector3.right:Vector3.up).normalized;
            Vector3 up=Vector3.Cross(normal,right);
            for(int j=0;j<(blast?10:3);j++)
            {
                float a=j*2.39996f+rangedShotsFired;
                var direction=(Mathf.Cos(a)*right+Mathf.Sin(a)*up)+normal*.71f;
                DrawRangedTrace(p,p+direction*((blast?.91f:.103f)*(1+.29f*Mathf.Cos(a*3))),RangedFamily.Launcher,true);
            }
        }

        void DrawRangedTrace(Vector3 from,Vector3 to,RangedFamily family,bool flare=false)
        {
            if((to-from).sqrMagnitude<.0002f)return;
            if(rangedTraceMaterial==null)
            {
                var shader=Resources.Load<Shader>("Sector17/Ember");
                if(shader==null)return;
                rangedTraceMaterial=new Material(shader){name="Sector17 · игровая трасса"};
            }
            int i=rangedTraceHead++%RangedFxCount;
            if(rangedTraces[i]==null)
            {
                var line=IndustrialArt.Group(transform,"Игровой след выстрела",Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.positionCount=2;line.useWorldSpace=true;line.sharedMaterial=rangedTraceMaterial;
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.textureMode=LineTextureMode.Stretch;
                rangedTraces[i]=line;
            }
            var trace=rangedTraces[i];
            bool flame=family==RangedFamily.FireProjector;
            bool arrow=family==RangedFamily.Bow||family==RangedFamily.Crossbow||family==RangedFamily.Harpoon||family==RangedFamily.Blowpipe;
            Vector3 end=to-from;
            if(!flame && !arrow && end.sqrMagnitude>75*75)to=from+end.normalized*75;
            trace.startColor=flame?new Color(1,.36f,.10f,.83f):arrow?new Color(.82f,.91f,.72f,.55f):new Color(1,.78f,.42f,.71f);
            trace.endColor=new Color(trace.startColor.r,trace.startColor.g,trace.startColor.b,.14f);
            trace.startWidth=flame?.11f:flare?.049f:arrow?.027f:.018f;
            trace.endWidth=flame?.31f:flare?.002f:.009f;
            trace.SetPosition(0,from);trace.SetPosition(1,to);trace.enabled=true;
            rangedTraceEnds[i]=Time.time+(flame?.125f:flare?.045f:arrow?.026f:.046f);
        }

        static float KickFor(RangedFamily f)
        {
            switch(f)
            {
                case RangedFamily.Sniper:
                case RangedFamily.Shotgun:
                case RangedFamily.Launcher:return .82f;
                case RangedFamily.Bow:
                case RangedFamily.Blowpipe:return .29f;
                case RangedFamily.FireProjector:
                case RangedFamily.MachineGun:
                case RangedFamily.Smg:return .39f;
                default:return .55f;
            }
        }


        bool RangedHudActive(out RangedItem item)=>RangedCatalog.TryGet(HeldSupply,out item) &&
            !driving && !passengerRiding && !metroRiding && !noclipActive;

        string RangedHudText(RangedItem item)
        {
            string mode=item.Mode==RangedMode.Auto?"АВТО":item.Mode==RangedMode.Burst?"ОЧЕРЕДЬ":
                item.Mode==RangedMode.Charge?"НАТЯЖЕНИЕ":"ОДИН";
            if(RangedReloading)mode="ПЕРЕЗАРЯДКА";
            return $"{LoadedRanged(item.Item)} / {RangedReserve(item.Ammo)}     ·     {mode}";
        }

        Texture2D opticShade;
        void DrawScope()
        {
            if(opticShade==null)
            {
                const int n=512;
                opticShade=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                var pixel=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    float dx=x-255.5f,dy=y-255.5f;
                    float radius=Mathf.Sqrt(dx*dx+dy*dy);
                    byte opacity=(byte)(242*Mathf.SmoothStep(0,1,(radius-181)/60));
                    var tone=new Color32(7,10,9,opacity);
                    if(Mathf.Abs(radius-230)<1.2f||Mathf.Abs(radius-241)<.7f)tone=new Color32(130,113,73,239);
                    else if(radius>212&&radius<228&&Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy,dx)*32))<.106f)
                        tone=new Color32(174,157,120,204);
                    pixel[y*n+x]=tone;
                }
                opticShade.SetPixels32(pixel);opticShade.Apply(false,true);
            }
            float strength=Mathf.SmoothStep(0,1,(RangedAimBlend-.73f)/.22f);
            Color saved=GUI.color;
            GUI.color=new Color(1,1,1,strength);
            GUI.DrawTexture(new Rect(280,0,720,720),opticShade);
            var shade=new Color(.027f,.039f,.035f,.949f*strength);
            float xpad=uiPadX/uiScale,ypad=uiPadY/uiScale;
            Fill(new Rect(-xpad,-ypad,280+xpad,720+2*ypad),shade);
            Fill(new Rect(1000,-ypad,280+xpad,720+2*ypad),shade);
            if(ypad>0){Fill(new Rect(280,-ypad,720,ypad),shade);Fill(new Rect(280,720,720,ypad),shade);}
            for(int s=-1;s<=1;s+=2)
            {
                float start=s<0?-309:12;
                Fill(new Rect(640+start,359,297,2),shade);
                Fill(new Rect(639,360+start,2,297),shade);
                for(int i=1;i<=8;i++)
                {
                    float h=i%4==0?9:4;
                    Fill(new Rect(639+s*i*28,360-h,2,h*2),shade);
                    Fill(new Rect(640-h,359+s*i*28,2*h,2),shade);
                }
            }
            GUI.color=saved;
        }
        bool DrawRangedCrosshair()
        {
            if(!RangedHudActive(out var item))return false;
            Color tint=rangedHit>0?Signal:new Color(.86f,.91f,.83f,.77f);
            if(RangedReloading)
            {
                Meter(609,376,62,3,1-rangedReloadLeft/Mathf.Max(.01f,rangedReloadTotal),Signal);
                return true;
            }
            float gap=Mathf.Lerp(7+Mathf.Min(14,ShotSpread(item)*1.85f),4,RangedAimBlend)+RangedKick*7;
            if(rangedHit>0)gap+=2;
            DrawSight(tint,gap);
            if(RangedCharge>0)Meter(607,381,66,3,RangedCharge,Signal);
            return true;
        }
    }
}
