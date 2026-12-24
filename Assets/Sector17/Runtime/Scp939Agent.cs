using UnityEngine;

namespace Sector17
{
    internal static class Scp939Config
    {
        internal const float Patrol=1.65f, Search=4.3f, Hunt=6.4f, Leap=9f, Retreat=4.6f;
        internal const float PackRange=30, HearingPeriod=.125f, BiteRange=2.35f, BiteCooldown=1f;
        // Close finishing attacks use only a still-valid direct acoustic clue.
        internal const float CloseBiteClueRange=1.25f, CloseBiteConfidence=.12f, BiteVerticalRange=1.15f;
        internal const float BodyHeight=1.96f, BodyRadius=.62f, Health=480f, BiteHealthFraction=.76f;
        internal static float FootPursuit(float walk,bool hunt) => Mathf.Max(walk*(hunt?1.90f:1.26f),1.6f);
        internal static float RidePursuit(float foot,float ride) => Mathf.Max(foot,Mathf.Min(90f,ride*.90f));
        internal const float Critical=.25f, LureMin=14, LureMax=24;
    }

    internal enum Scp939Mode { Patrol, Lurk, MimicLure, Scent, Investigate, Hunt, Pounce, Stagger, Retreat }

    internal sealed partial class Creature
    {
        Scp939Agent scp939;
        internal Scp939Mode Mode939 => scp939?.Mode ?? Scp939Mode.Lurk;
        internal bool Wild939, Underground939;
        internal void Reset939() => scp939?.Reset();
        internal void Signal939(string text) => scp939?.Mimic.Push(text);

        // Lives and dies with its Creature. Never stores a player, camera or remote peer.
        sealed class Scp939Agent
        {
            readonly Creature owner;
            internal readonly Scp939MimicBuffer Mimic=new Scp939MimicBuffer();
            internal Scp939Mode Mode {get; private set;}
            Vector3 target, heading;
            float nextListen, until, nextLure, lastHp, lastSound, confidence, nextMove, nextBiteAt, staggerReady, nextScent;
            long cursor, sharedSequence;
            bool attacked, lastWasShared;
            int patrolIndex;
            Vector3 Here=>owner.Position;
            float Now=>Time.time;

            internal Scp939Agent(Creature actor)
            {
                owner=actor;
                patrolIndex=(int)(actor.GetEntityId().GetRawData()&127UL);
                Reset();
            }

            internal void Reset()
            {
                Mimic.Clear();
                Mode=Scp939Mode.Lurk;
                target=Here;
                until=Now+2.5f;
                nextLure=Now+5+patrolIndex%6;
                lastHp=owner.HitPoints;
                owner.voiceClueUntil=confidence=nextListen=nextMove=0;
                lastSound=-100;
                nextBiteAt=staggerReady=0;
                nextScent=Now+3+patrolIndex%3;
            }

            void Enter(Scp939Mode mode,Vector3 point,float seconds)
            {
                if(Mode==Scp939Mode.MimicLure)Mimic.Stop();
                Mode=mode;
                target=point;
                until=Now+seconds;
                nextMove=0;
            }

            void Hear(Vector3 point,float gain,bool shared)
            {
                if(Mode==Scp939Mode.Stagger || Mode==Scp939Mode.Retreat || Mode==Scp939Mode.Pounce)return;
                if(shared && owner.InvestigatingVoice && Now-lastSound<.6f)return;
                bool repeated=!lastWasShared && Now-lastSound<2.4f && (target-point).sqrMagnitude<15*15;
                lastWasShared=shared;
                confidence=shared?.36f:Mathf.Min(1,gain+(repeated?confidence*.78f+.26f:0));
                lastSound=Now;
                point.y=Here.y;
                owner.ListenForVoice(point,confidence);
                Enter(confidence>=.76f?Scp939Mode.Hunt:Scp939Mode.Investigate,point,0);
            }

            void Listen(SectorGame game,Interior room)
            {
                if(Now<nextListen)return;
                var bus=game.EncounterSounds;
                if(cursor<bus.ClearedAt)cursor=bus.ClearedAt;
                if(cursor==bus.Sequence)return;
                nextListen=Now+Scp939Config.HearingPeriod;
                if(!bus.Listen(owner.Eyes,Now,ref cursor,out var point,out float gain,out long alert))return;
                Hear(point,gain,false);
                if(alert==0)return;
                foreach(var c in room.Creatures)
                {
                    if(!c || c==owner || c.scp939==null || c.HitPoints<=0 || c.Minion ||
                       !c.gameObject.activeInHierarchy || c.scp939.cursor>=alert || c.scp939.sharedSequence>=alert ||
                       (c.Position-Here).sqrMagnitude>Scp939Config.PackRange*Scp939Config.PackRange ||
                       Mathf.Abs(c.Position.y-Here.y)>5 || !Interior.Clear(Here,c.Position))continue;
                    c.scp939.sharedSequence=alert;
                    c.scp939.Hear(point,gain,true);
                }
            }

            Vector3 Escape(Interior room)
            {
                Vector3 retreat=owner.Home;
                float best=30*30;
                foreach(var c in room.Creatures)
                {
                    if(!c || c==owner || c.scp939==null || c.HitPoints<=0 || !c.gameObject.activeInHierarchy)continue;
                    float d=(Here-c.Position).sqrMagnitude;
                    if(d<4 || d>=best || Mathf.Abs(Here.y-c.Position.y)>4)continue;
                    best=d;
                    retreat=c.Position;
                }
                if(best<900)return retreat;
                var away=Here-owner.LastHeardVoice;away.y=0;
                if(!owner.InvestigatingVoice || away.sqrMagnitude<.1f)away=-owner.transform.forward;
                return Cover(away.normalized);
            }

            // Prefer a reachable recess with a nearby wall. Fall back to the patrol route.
            Vector3 Cover(Vector3 forward)
            {
                Vector3 fallback=Here;
                float bestCover=0;
                for(int i=0;i<8;i++)
                {
                    Vector3 direction=Quaternion.Euler(0,(i%2==0?1:-1)*45*((i+1)/2),0)*forward;
                    Vector3 p=Here+direction*4;
                    if(!CanStep(direction,4))continue;
                    if(fallback==Here)fallback=p;
                    Vector3 side=Vector3.Cross(direction,Vector3.up);
                    int score=Physics.Raycast(p+Vector3.up,Vector3.up,out _,5,1<<8,QueryTriggerInteraction.Ignore)?1:0;
                    if(!Interior.Clear(p,p+side*2) || !Interior.Clear(p,p-side*2))score+=2;
                    if(score>bestCover){fallback=p;bestCover=score;}
                    if(score==3)break;
                }
                return fallback;
            }

            bool CanStep(Vector3 direction,float metres)
            {
                var origin=Here+Vector3.up*.74f;
                if(Physics.SphereCast(origin,owner.body.radius*.91f,direction,out _,metres,1<<8,QueryTriggerInteraction.Ignore))return false;
                return Physics.Raycast(origin+direction*metres,Vector3.down,out var floor,1.65f,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && !(floor.collider is CharacterController) && floor.normal.y>.64f;
            }

            void Idle(SectorGame game)
            {
                if(Mode==Scp939Mode.MimicLure && Now<until)return;
                // Finish the short approach to a recess before stopping to call.
                if(Mode==Scp939Mode.Patrol && Now<until && (target-Here).sqrMagnitude>.6f)return;
                if(Now>=nextLure)
                {
                    Enter(Scp939Mode.MimicLure,Here,3.45f);
                    Mimic.Play(game,owner,patrolIndex);
                    nextLure=Now+Mathf.Lerp(Scp939Config.LureMin,Scp939Config.LureMax,Mathf.Repeat(patrolIndex*.618f,1));
                    return;
                }
                if(Mode==Scp939Mode.Patrol)
                    Enter(Scp939Mode.Lurk,Here,2);
                else if(Mode!=Scp939Mode.Patrol && Now>=until)
                {
                    Vector3 dir=Quaternion.Euler(0,++patrolIndex*137.5f,0)*Vector3.forward;
                    var point=(Here-owner.Home).sqrMagnitude>9*9?owner.Home:Cover(dir);
                    Enter(Scp939Mode.Patrol,point,5);
                }
            }

            bool FollowScent(SectorGame game,Interior room,float dt,float distance)
            {
                // Preserve idle call windows and all ordinary hearing/stealth logic.
                if(Mode==Scp939Mode.MimicLure && Now<until || Now>=nextLure)return false;
                if(Mode==Scp939Mode.Scent)
                {
                    if(Now<until && (target-Here).sqrMagnitude>.65f)
                    {
                        Move(room,2f,dt,distance);
                        return true;
                    }
                    Enter(Scp939Mode.Lurk,Here,.9f);
                }
                if(Now<nextScent)return false;
                nextScent=Now+8f;
                if(!game.Try939ScentHint(Here,patrolIndex,out var hint))return false;
                // The hint is a short approximate waypoint, not a player's position.
                Enter(Scp939Mode.Scent,hint,5.5f);
                Move(room,2f,dt,distance);
                return true;
            }

            void Move(Interior room,float speed,float dt,float distance)
            {
                var o=owner;
                if(speed<=0)heading=Vector3.zero;
                else if(Now>=nextMove)
                {
                    nextMove=Now+.16f;
                    var waypoint=Mode==Scp939Mode.Pounce?target:room.Navigate(Here,target);
                    var dir=waypoint-Here;dir.y=0;
                    heading=Vector3.zero;
                    if(dir.sqrMagnitude>.16f)
                    {
                        dir.Normalize();
                        int tries=Mode==Scp939Mode.Pounce?1:5;
                        for(int i=0;i<tries;i++)
                        {
                            var turn=Quaternion.Euler(0,((i+1)/2)*(i%2==0?46:-46),0)*dir;
                            if(CanStep(turn,Mathf.Clamp(speed*.18f,.72f,1.6f))){heading=turn;break;}
                        }
                    }
                }
                bool moving=speed>0 && heading.sqrMagnitude>.01f && (target-Here).sqrMagnitude>.12f;
                if(moving)o.transform.rotation=Quaternion.RotateTowards(o.transform.rotation,Quaternion.LookRotation(heading),dt*490);
                if(o.RosterVisual)o.RosterVisual.Motion(moving,speed>=4,Mode==Scp939Mode.Stagger,speed,distance);
                else o.Pose939(moving?speed:0,dt);
                o.vertical=o.body.isGrounded?-2:Mathf.Max(-20,o.vertical-18*dt);
                Vector3 travel=moving?Vector3.ClampMagnitude(heading*speed*dt,(target-Here).magnitude):Vector3.zero;
                if(travel.magnitude>1.2f)
                {
                    // Fast rail pursuit uses short collision-tested steps. It cannot
                    // jump gaps, skip walls, or teleport to a vehicle.
                    float remaining=travel.magnitude;
                    Vector3 direction=travel.normalized;
                    while(remaining>.001f)
                    {
                        float step=Mathf.Min(.8f,remaining);
                        if(!CanStep(direction,step))break;
                        Vector3 before=o.Position;
                        o.body.Move(direction*step);
                        remaining-=step;
                        if((o.Position-before).sqrMagnitude<step*step*.15f)break;
                    }
                    o.body.Move((o.recoil+Vector3.up*o.vertical)*dt);
                }
                else o.body.Move(travel+(o.recoil+Vector3.up*o.vertical)*dt);
                o.recoil=Vector3.Lerp(o.recoil,Vector3.zero,dt*8);
            }

            float nextCoverCheck;
            bool Covered(SectorGame game)
            {
                nextCoverCheck=Now+.25f;
                return !Interior.Clear(Here,game.PlayerPosition);
            }

            bool BitePathClear(SectorGame game)
            {
                // A bite is physical, never an attack through a floor, wall, occupied ride or noclip.
                var p=game.PlayerPosition;
                return game.Scp939CanBite && Mathf.Abs(Here.y-p.y)<Scp939Config.BiteVerticalRange &&
                    Interior.Clear(Here,p) &&
                    !Physics.Linecast(Here+Vector3.up*.8f,p+Vector3.up*.8f,1<<8,QueryTriggerInteraction.Ignore);
            }

            bool CloseAcquiredBite(SectorGame game,float distance)
            {
                // Ordinary investigation/scent is not a live player target. Permit a finishing
                // bite only if a prior direct audible clue still exists and the player remains
                // physically close to both the creature and the last heard position.
                if(!owner.InvestigatingVoice || lastWasShared || confidence<Scp939Config.CloseBiteConfidence ||
                   distance>=Scp939Config.BiteRange || !BitePathClear(game))return false;
                var fromClue=game.PlayerPosition-owner.LastHeardVoice;
                fromClue.y=0;
                return fromClue.sqrMagnitude<Scp939Config.CloseBiteClueRange*Scp939Config.CloseBiteClueRange;
            }

            internal void Tick(SectorGame game,Interior room,float dt)
            {
                var o=owner;
                if(!game || room==null || !o.body || !o.body.enabled || dt<=0)return;
                dt=Mathf.Min(.06f,dt);
                o.Stun=Mathf.Max(0,o.Stun-dt);
                o.attackTimer-=dt;
                float distance=Vector3.Distance(Here,game.PlayerPosition);
                if(!o.observed && distance<(game.Scanning?25:8) && game.CanSee(o.Eyes,game.Scanning?.44f:.66f))
                {
                    o.observed=true;
                    if(o.Profile!=null)game.LogSpecimen(o.Profile);else game.Discover(o.Code);
                }
                bool wounded=o.HitPoints<lastHp;
                // Ordinary melee cannot hold the larger creature in a permanent stagger.
                // Longer explicit stun effects still work.
                if(wounded && o.Stun<=.32f)
                {
                    if(Now>=staggerReady)
                    {
                        o.Stun=Mathf.Min(o.Stun,.18f);
                        Enter(Scp939Mode.Stagger,Here,.18f);
                        staggerReady=Now+.85f;
                    }
                    else if(Mode!=Scp939Mode.Stagger)o.Stun=0;
                    else o.Stun=Mathf.Min(o.Stun,Mathf.Max(0,until-Now));
                }
                else if(o.Stun>0 && Mode!=Scp939Mode.Stagger)
                    Enter(Scp939Mode.Stagger,Here,.32f);
                lastHp=o.HitPoints;
                if(distance>95 && !o.InvestigatingVoice)return;
                if(Mode==Scp939Mode.Stagger && (Now<until || o.Stun>0))
                {
                    Move(room,0,dt,distance);
                    return;
                }
                bool flee=o.HitPoints<=o.maxHealth*Scp939Config.Critical || Now<o.RetreatUntil || game.Repel(Here);
                if(flee && Mode!=Scp939Mode.Retreat)
                {
                    var escape=Escape(room);
                    o.voiceClueUntil=confidence=0;
                    lastSound=-100;
                    Enter(Scp939Mode.Retreat,escape,4);
                }
                if(Mode==Scp939Mode.Retreat)
                {
                    if(Now<until || flee)
                    {
                        if(Now>=until)Enter(Scp939Mode.Retreat,Escape(room),5);
                        Move(room,Scp939Config.Retreat,dt,distance);
                        return;
                    }
                    Enter(Scp939Mode.Lurk,Here,1);
                }
                if(Mode==Scp939Mode.Stagger)Enter(Scp939Mode.Lurk,Here,.7f);
                if(Mode!=Scp939Mode.Pounce)Listen(game,room);
                if(o.InvestigatingVoice && game.Sneaking && Now-lastSound>1.3f && Now>=nextCoverCheck && Covered(game))
                {
                    // No live retargeting. Occluded, quiet movement breaks the trail.
                    o.voiceClueUntil=confidence=0;
                    lastSound=-100;
                }
                // A tactile contact is the sole exception to acoustic acquisition.
                if(distance<o.body.radius+.34f && Mode!=Scp939Mode.Pounce && Interior.Clear(Here,game.PlayerPosition))
                    Hear(game.PlayerPosition,1,false);
                if(Mode==Scp939Mode.Pounce)
                {
                    if(!attacked && Now>=until-.26f && distance<Scp939Config.BiteRange &&
                       (game.PlayerPosition-target).sqrMagnitude<4f && BitePathClear(game))
                    {
                        attacked=true;
                        game.CreatureAttack("939",game.Scp939BiteDamage,Here);
                    }
                    if(Now<until){Move(room,Now<until-.26f?0:Mathf.Max(Scp939Config.Leap,game.Scp939FootPursuit(true)*1.12f),dt,distance);return;}
                    // Preserve a recent sound clue through the attack recovery, not live tracking.
                    if(!o.InvestigatingVoice || (Now-lastSound>=2f && !CloseAcquiredBite(game,distance)))
                    {
                        o.voiceClueUntil=confidence=0;
                        Enter(Scp939Mode.Lurk,Here,.4f);
                    }
                    else Enter(Scp939Mode.Investigate,o.LastHeardVoice,0);
                }
                if(o.InvestigatingVoice)
                {
                    target=o.LastHeardVoice;
                    bool freshPounce=confidence>=.70f && Now-lastSound<1.7f &&
                        (target-Here).sqrMagnitude<3.0f*3.0f && Interior.Clear(Here,target);
                    if(Now>=nextBiteAt && game.Scp939CanBite &&
                       (freshPounce || CloseAcquiredBite(game,distance)))
                    {
                        Enter(Scp939Mode.Pounce,target,.42f);
                        attacked=false;
                        nextBiteAt=Now+Scp939Config.BiteCooldown;
                        if(o.RosterVisual)o.RosterVisual.Attack();
                        Move(room,0,dt,distance);
                        return;
                    }
                    Mode=confidence>=.76f && Now-lastSound<2?Scp939Mode.Hunt:Scp939Mode.Investigate;
                    bool hunting=Mode==Scp939Mode.Hunt;
                    float chase=game.Scp939FootPursuit(hunting);
                    // Never obtain a target from driving; a current audible clue
                    // is still required. Speed alone is allowed to respond to a ride.
                    if(Now-lastSound<1.7f && game.Scp939TransportSpeed>0f)
                        chase=Scp939Config.RidePursuit(chase,game.Scp939TransportSpeed);
                    Move(room,chase,dt,distance);
                    return;
                }
                if(Mode==Scp939Mode.Hunt || Mode==Scp939Mode.Investigate)Enter(Scp939Mode.Lurk,Here,1);
                if(FollowScent(game,room,dt,distance))return;
                Idle(game);
                Move(room,Mode==Scp939Mode.Patrol?Scp939Config.Patrol:0,dt,distance);
            }
        }
    }
    internal sealed partial class SectorGame
    {
        internal bool Try939ScentHint(Vector3 origin,int variant,out Vector3 hint)
        {
            // Local simulation: pick the nearest eligible player in this encounter.
            // Do not save identity, exact point, or alert confidence.
            hint=default;
            Vector3 best=Vector3.zero;
            float bestDistance=65f*65f;
            bool found=false;
            void Consider(Vector3 position)
            {
                Vector3 delta=position-origin;
                if(Mathf.Abs(delta.y)>6f)return;
                delta.y=0;
                float d=delta.sqrMagnitude;
                if(d<=8f*8f || d>=bestDistance)return;
                bestDistance=d;best=delta;found=true;
            }
            if(!noclipActive && !Hidden && pawn)Consider(PlayerPosition);
            if(LanActive)
                foreach(var peer in LanRoster)
                    if(peer!=null && peer.Id!=LanSelfId &&
                       NoiseAcoustics.SameSpace(LanLocalArea,LanLocalSpace,peer.Area,peer.Space))
                        Consider(peer.Position);
            if(!found)return false;
            // Eight broad sectors with deterministic offset; never reveal exact point.
            float angle=Mathf.Atan2(best.x,best.z)*Mathf.Rad2Deg;
            float coarse=Mathf.Round(angle/45f)*45f+(variant%3-1)*9f;
            float step=Mathf.Clamp((Mathf.Sqrt(bestDistance)-8f)*.38f,2f,12f);
            hint=origin+Quaternion.Euler(0,coarse,0)*Vector3.forward*step;
            return true;
        }
        internal float Scp939BiteDamage => MaxHealth*Scp939Config.BiteHealthFraction;
        internal bool Scp939OnRail => metroRiding || passengerRiding;
        internal bool Scp939CanBite => !Scp939OnRail && !driving && !noclipActive && !Hidden;
        internal float Scp939FootPursuit(bool hunt)
        {
            float walk=FootMoveSpeed(false)*InteractiveMoveMultiplier()/(crouched?.53f:1f);
            return Scp939Config.FootPursuit(walk,hunt);
        }
        float scp939TrainSampleAt, scp939TrainSpeed, scp939TrainNoiseAt;
        Vector3 scp939TrainPosition;
        bool scp939TrainSampling;
        internal float Scp939TransportSpeed => driving && drivenCar ? Mathf.Abs(drivenCar.Speed) :
            Scp939OnRail?scp939TrainSpeed:0f;
        void Tick939RailAcoustics()
        {
            if(!Scp939OnRail || Encounter==null)
            {
                scp939TrainSampling=false;scp939TrainSpeed=0;scp939TrainNoiseAt=0;
                return;
            }
            float now=Time.time;
            Vector3 position=metroRiding?MetroMapPosition:PlayerPosition;
            if(!scp939TrainSampling)
            {
                scp939TrainSampling=true;scp939TrainSampleAt=now;scp939TrainPosition=position;scp939TrainSpeed=0;
            }
            else if(now-scp939TrainSampleAt>=.15f)
            {
                float seconds=now-scp939TrainSampleAt;
                scp939TrainSpeed=Mathf.Clamp(Vector3.Distance(position,scp939TrainPosition)/seconds,0,100);
                scp939TrainPosition=position;scp939TrainSampleAt=now;
            }
            if(now<scp939TrainNoiseAt)return;
            scp939TrainNoiseAt=now+.24f;
            // Train noise is local to encounter; walls and floor separation still apply.
            BindAcoustics();
            noises.Publish(new NoiseEvent(NoiseSource.Vehicle,position+Vector3.up*.8f,42,
                Mathf.Clamp01(.4f+scp939TrainSpeed*.06f)),now);
        }
        void Tick939DuringMetro(float dt)
        {
            Tick939RailAcoustics();
            if(!metroRiding || outdoors==null || world==null)return;
            Tick939Habitat();
            // The ordinary metro branch freezes the rest of the exterior roster.
            // Advance only existing 939 actors; never teleport or manufacture followers.
            var actors=outdoors.Creatures;
            for(int i=actors.Count-1;i>=0;i--)
            {
                var c=actors[i];
                if(c && c.Code=="939" && c.HitPoints>0 && c.gameObject.activeInHierarchy &&
                   Mathf.Abs(c.Position.y-PlayerPosition.y)<8 &&
                   (c.Position-PlayerPosition).sqrMagnitude<90*90)
                    c.Tick(this,outdoors,Night,dt);
            }
        }
    }

}
