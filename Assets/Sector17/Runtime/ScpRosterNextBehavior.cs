using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum Sleep966Phase : byte { Roam, Stalk, Waiting, Strike, Retreat }
    internal enum JosiePhase : byte { Roam, Follow, Rest, Flee }

    /// <summary>
    /// SCP-966 and SCP-529 gameplay for the existing Creature, not parallel actor systems.
    /// Lore: SCP-966 by Enma Ai and SCP-529 by unknown author, SCP Wiki, CC BY-SA 3.0.
    /// The sleep-disrupting anomaly is deliberately compressed into a reversible fatigue
    /// status (no permanent save damage or real-world audio processing).
    /// </summary>
    internal sealed partial class Creature
    {
        internal const float Sleep966Height=1.55f,Sleep966Radius=.25f;
        internal const float JosieHeight=.34f,JosieRadius=.115f;
        internal Sleep966Phase Sleep966State{get;private set;}
        internal JosiePhase JosieState{get;private set;}
        Renderer[] sleep966Renderers;
        float josieFear,josieLastHP;

        /// <summary>Authored visual scale and a matching stable controller. The profile
        /// array and keys are unchanged, so old seeded room selection stays identical.</summary>
        internal static bool RosterNextBody(string code,out float h,out float radius)
        {
            if(code=="966"){h=Sleep966Height;radius=Sleep966Radius;return true;}
            if(code=="529"){h=JosieHeight;radius=JosieRadius;return true;}
            h=radius=0;return false;
        }
        void RosterNextSetUpBody()
        {
            if(!RosterNextBody(Code,out float h,out float radius))return;
            height=h;body.radius=radius;body.height=Mathf.Max(h,radius*2+.02f);
            body.center=Vector3.up*(body.height*.5f);
            body.skinWidth=Mathf.Min(.03f,radius*.10f);
            body.stepOffset=Code=="529"?.075f:.24f;
            josieLastHP=HitPoints;
        }
        void RosterNextSetUpVisual()
        {
            if(Code!="966")return;
            // Allocate once at actor creation. Preserve any renderer already disabled
            // by the artist; hide only draw calls, keeping the real rig, sound and collider.
            var rs=shell.GetComponentsInChildren<Renderer>(true);
            var active=new List<Renderer>(rs.Length);
            foreach(var renderer in rs)if(renderer&&renderer.enabled)active.Add(renderer);
            sleep966Renderers=active.ToArray();
        }
        internal bool Sleep966VisualVisible=>!phaseHidden;
        internal void Refresh966Visual(SectorGame game)
        {
            if(Code!="966"||sleep966Renderers==null)return;
            bool show=game.Sleep966Vision;
            if(phaseHidden==!show)return;
            phaseHidden=!show;
            foreach(var renderer in sleep966Renderers)if(renderer)renderer.enabled=show;
        }
        internal bool Sleep966Emitter=>Code=="966"&&HitPoints>0&&gameObject.activeInHierarchy&&
            body&&body.enabled&&!Minion&&!Forgotten&&Stun<=0&&fallen<=0&&Time.time>=RetreatUntil;

        bool Sleep966Forgotten(SectorGame game,float dt)
        {
            if(game.Erasing||Forgotten)
            {
                if(Watching(game)){unseen=0;Forgotten=false;}
                else if(!Forgotten&&(unseen+=dt)>=2)Forgotten=true;
            }
            else unseen=0;
            return Forgotten;
        }
        void RosterNextRecoil(float dt)
        {
            if(recoil.sqrMagnitude>.0001f)body.Move(recoil*dt);
            recoil=Vector3.Lerp(recoil,Vector3.zero,dt*7f);
        }
        void TickSleep966(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0))return;
            dt=Mathf.Min(dt,.12f);stun=Mathf.Max(0,stun-dt);attackTimer=Mathf.Max(0,attackTimer-dt);
            Refresh966Visual(game);
            var player=game.PlayerPosition;
            float distance=stage5PlayerDistance=Vector3.Distance(player,Position);
            if(distance>35f){Sleep966State=Sleep966Phase.Roam;return;}
            if(!phaseHidden&&!observed&&distance<8&&game.CanSee(Eyes,.66f))
            {if(Profile!=null)game.LogSpecimen(Profile);else game.Discover(Code);observed=true;}
            bool forbidden=Sleep966Forgotten(game,dt)||game.Hidden||game.Repel(Position);
            bool sees=!forbidden&&distance<16f&&Mathf.Abs(player.y-Position.y)<1.9f&&
                Interior.Clear(Position,player);
            if(Time.time<RetreatUntil)
            {
                Sleep966State=Sleep966Phase.Retreat;var away=Vector3.ProjectOnPlane(Position-player,Vector3.up);
                if(away.sqrMagnitude<.01f)away=-transform.forward;
                Stage5Move(room,Position+away.normalized*3.5f,2.1f,dt,true,stun>0);
                RosterNextRecoil(dt);return;
            }
            bool exhausted=sees&&game.Sleep966Exhausted&&game.Sleep966CanAffect;
            if(sees&&exhausted&&distance<1.53f&&stun<=0&&attackTimer<=0)
            {
                Sleep966State=Sleep966Phase.Strike;
                if(RosterVisual)RosterVisual.Attack();
                game.CreatureAttack(Code,Profile!=null?Mathf.Clamp(Profile.damage*2.15f,4f,11f):6.5f,Position);
                attackTimer=1.7f;
                Stage5Look(player,dt);Stage5Move(room,player,0,dt,false,true);
                return;
            }
            if(sees)
            {
                // A healthy player is stalked, not swarmed immediately. The hunter
                // waits outside contact range while the local fatigue effect builds.
                float gap=exhausted?1.12f:2.6f;
                bool stop=distance<=gap||stun>0;
                Sleep966State=stop?Sleep966Phase.Waiting:Sleep966Phase.Stalk;
                if(stop&&stun<=0)Stage5Look(player,dt);
                Stage5Move(room,player,exhausted?2.45f:1.55f,dt,exhausted,stop);
                if(exhausted&&!stop&&distance<11f&&Time.time>=stepTime&&(!RosterVisual||!RosterVisual.HasFootsteps))
                {game.Spatial("step",Position,.19f,9f);stepTime=Time.time+.41f;}
            }
            else
            {
                Sleep966State=Sleep966Phase.Roam;
                bool heard=!forbidden&&InvestigatingVoice;
                var goal=heard?LastHeardVoice:Home+new Vector3(Mathf.Sin(Time.time*.22f+Home.z)*1.25f,0,Mathf.Cos(Time.time*.18f+Home.x)*1.25f);
                Stage5Move(room,goal,heard?1.4f:.61f,dt,false,stun>0||(Position-goal).sqrMagnitude<.1f);
            }
            RosterNextRecoil(dt);
        }

        void TickJosie(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0))return;
            dt=Mathf.Min(dt,.12f);stun=Mathf.Max(0,stun-dt);
            if(HitPoints<josieLastHP-.001f){josieFear=5.0f;routeAt=0f;}
            josieLastHP=HitPoints;josieFear=Mathf.Max(0,josieFear-dt);
            var player=game.PlayerPosition;
            float distance=stage5PlayerDistance=Vector3.Distance(player,Position);
            if(distance>30f){JosieState=JosiePhase.Roam;return;}
            if(!observed&&distance<8&&game.CanSee(Eyes,.66f))
            {if(Profile!=null)game.LogSpecimen(Profile);else game.Discover(Code);observed=true;}
            // A small affectionate cat is never a generic hostile combatant, even
            // after injury or a role's mark. Fear allows retreat, not an attack.
            if(josieFear>0||Time.time<RetreatUntil)
            {
                if(JosieState!=JosiePhase.Flee)routeAt=0;
                JosieState=JosiePhase.Flee;
                var away=Vector3.ProjectOnPlane(Position-player,Vector3.up);
                if(away.sqrMagnitude<.01f)away=-transform.forward;
                bool stop=distance>8f||stun>0;
                Stage5Move(room,Position+away.normalized*3.2f,2.65f,dt,true,stop);
            }
            else if(!game.Hidden&&distance<10&&Mathf.Abs(player.y-Position.y)<.8f&&Interior.Clear(Position,player))
            {
                bool close=distance<1.65f;
                var phase=close?JosiePhase.Rest:JosiePhase.Follow;if(JosieState!=phase)routeAt=0;
                JosieState=phase;
                if(close&&stun<=0)Stage5Look(player,dt);
                Stage5Move(room,player,1.35f,dt,false,close||stun>0);
            }
            else
            {
                if(JosieState!=JosiePhase.Roam)routeAt=0;
                JosieState=JosiePhase.Roam;
                var goal=Home+new Vector3(Mathf.Sin(Time.time*.31f+Home.z)*1.35f,0,Mathf.Cos(Time.time*.23f+Home.x)*1.1f);
                Stage5Move(room,goal,.68f,dt,false,stun>0||(Position-goal).sqrMagnitude<.09f);
            }
            RosterNextRecoil(dt);
        }
    }

    internal sealed partial class SectorGame
    {
        const float Sleep966EffectRadius=16f;
        float sleep966Fatigue,sleep966SampleLeft,sleep966Strength;
        bool sleep966Warned;
        Vector3 sleep966SamplePosition;
        Interior sleep966SampleRoom;
        internal bool Sleep966Vision=>Scanning||nightVision>0;
        internal bool Sleep966CanAffect=>Stage5PlayerDamageAllowed&&!Hidden&&!driving;
        internal float Sleep966Fatigue=>sleep966Fatigue;
        internal float Sleep966Recovery=>1f-.82f*sleep966Fatigue;
        internal bool Sleep966Exhausted=>sleep966Fatigue>=.70f&&
            (stamina<=MaxStamina*.28f||energy<=MaxEnergy*.22f);

        void ResetSleep966()
        {
            sleep966Fatigue=sleep966SampleLeft=sleep966Strength=0f;
            sleep966Warned=false;sleep966SampleRoom=null;sleep966SamplePosition=default;
        }
        float Sleep966ExposureFrom(Creature who)
        {
            if(!who||!who.Sleep966Emitter||Repel(who.Position))return 0;
            float distance=Vector3.Distance(PlayerPosition,who.Position);
            if(distance>=Sleep966EffectRadius||Mathf.Abs(PlayerPosition.y-who.Position.y)>1.9f||
                !Interior.Clear(who.Position,PlayerPosition)||
                Physics.Linecast(who.Eyes,EyePosition,1<<8,QueryTriggerInteraction.Ignore))return 0;
            return 1f-distance/Sleep966EffectRadius;
        }
        float SampleSleep966()
        {
            float strength=0;
            if(Encounter!=null)foreach(var who in Encounter.Creatures)
                strength=Mathf.Max(strength,Sleep966ExposureFrom(who));
            // Outdoor faction actors have an independent controller while Wild/Freed.
            // Held/carried/remote proxy actors cannot apply this gameplay effect.
            if(!Indoor&&FactionAuthority)foreach(var who in factionSpecimens)
                strength=Mathf.Max(strength,Sleep966ExposureFrom(who));
            return strength;
        }
        /// <summary>5 Hz geometry sampling, strongest nearby source only, bounded
        /// gameplay fatigue and no new serialized state or network message.</summary>
        void TickSleep966Exposure(float dt)
        {
            if(!(dt>0)||state==null)return;
            dt=Mathf.Min(dt,.15f);
            bool allowed=Sleep966CanAffect;
            sleep966SampleLeft-=dt;
            if(!allowed){sleep966Strength=0;sleep966SampleLeft=0;}
            else if(sleep966SampleLeft<=0||sleep966SampleRoom!=Encounter||
                (PlayerPosition-sleep966SamplePosition).sqrMagnitude>4f)
            {
                sleep966SampleRoom=Encounter;sleep966SamplePosition=PlayerPosition;
                sleep966SampleLeft=.20f;sleep966Strength=SampleSleep966();
            }
            if(sleep966Strength>.01f)
            {
                float protectionGain=protection>0?.55f:1f;
                sleep966Fatigue=Mathf.Clamp01(sleep966Fatigue+dt*.16f*sleep966Strength*protectionGain);
                if(sleep966Fatigue>.15f&&!sleep966Warned)
                {sleep966Warned=true;Notice("SCP-966 · бессонница. Используйте сканер или ночное зрение и уйдите за преграду.");}
                float burden=Mathf.InverseLerp(.48f,1f,sleep966Fatigue)*sleep966Strength*protectionGain;
                stamina=Mathf.Max(0,stamina-dt*18f*burden);
                energy=Mathf.Max(0,energy-dt*10f*burden);
            }
            else
            {
                sleep966Fatigue=Mathf.Max(0,sleep966Fatigue-dt*.070f);
                if(sleep966Fatigue<.05f)sleep966Warned=false;
            }
        }
    }
}
