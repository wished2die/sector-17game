using UnityEngine;

namespace Sector17
{
    // Proximity voice and item damage have different thresholds: ordinary speech is
    // audible to an NPC without ever being loud enough to damage the player's gear.
    internal static class MobVoiceHearing
    {
        internal const float Range=32f,Threshold=.12f,Startle=.42f;
        static readonly RaycastHit[] blockers=new RaycastHit[24];
        internal static float Strength(float level,float meters,bool muffled)
        {
            if(!(level>0)||!(meters>=0)||meters>=Range)return 0;
            float t=Mathf.Clamp01((meters-1)/(Range-1));
            return Mathf.Clamp01(level)*(1-t)*(muffled?.24f:1f);
        }

        // Perception stops on the listener's side of the nearest actual wall. Hearing
        // does not hand pathfinding a hidden player's location or a live Transform.
        internal static float Sample(Vector3 listener,Transform own,Vector3 sourceEar,float level,float best,out Vector3 clue)
        {
            clue=default;var delta=sourceEar-listener;float distance=delta.magnitude;
            float strength=Strength(level,distance,false);
            if(strength<Threshold||strength<=best)return 0;
            clue=sourceEar-Vector3.up*1.45f;
            if(distance<.16f)return strength;
            var dir=delta/distance;float margin=.065f;
            int count=Physics.RaycastNonAlloc(listener+dir*margin,dir,blockers,distance-2*margin,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==blockers.Length)return 0; // A saturated query is not evidence of clear line of sight.
            float nearest=float.PositiveInfinity;
            for(int i=0;i<count;i++){
                var c=blockers[i].collider;
                if(!c||c is CharacterController||own&&c.transform.IsChildOf(own))continue;
                nearest=Mathf.Min(nearest,blockers[i].distance+margin);
            }
            if(float.IsPositiveInfinity(nearest))return strength;
            strength=Strength(level,distance,true);
            if(strength<Threshold||strength<=best)return 0;
            // Do not leak the height of the speaker behind a solid wall/floor.
            var toward=listener+dir*Mathf.Max(0,nearest-.85f);
            clue=new Vector3(toward.x,own?own.position.y:listener.y,toward.z);
            return strength;
        }
    }

    internal sealed partial class SectorGame
    {
        // Called with only fresh, accepted PCM energy, after the listener's local
        // geometry and the talkers' validated areas/spaces are known.
        partial void HearMobVoices()
        {
            if(noiseShouts.Count==0||!started||panel==Panel.Lost||metroRiding||!LanActive&&Frozen)return;
            PublishSpeech();
            var encounter=Encounter;
            if(encounter!=null)foreach(var c in encounter.Creatures){
                if(!c||!c.AcceptsVoiceClues)continue;
                float heard=VoiceAtMob(c.Eyes,c.transform,out var clue);
                if(heard>0)c.ListenForVoice(clue,heard);
            }
            if(Indoor||world==null)return;
            foreach(var animal in world.LandFauna){
                if(animal.Health<=0||!animal.Root||!animal.Root.gameObject.activeInHierarchy)continue;
                float heard=VoiceAtMob(animal.Root.position+Vector3.up*Mathf.Max(.27f,.76f*animal.Size),animal.Root,out var clue);
                if(heard>0)world.ListenForAnimalVoice(animal,clue,heard);
            }
            if(fieldFlight&&fieldFlight.gameObject.activeInHierarchy)fieldFlight.ListenForBirdVoice(this);
        }

        internal float VoiceAtMob(Vector3 ear,Transform own,out Vector3 clue)
        {
            float best=0;clue=default;int area=LanLocalArea;string space=LanLocalSpace;
            foreach(var s in noiseShouts){
                if(!NoiseAcoustics.SameSpace(area,space,s.Area,s.Space))continue;
                float heard=MobVoiceHearing.Sample(ear,own,s.Ear,s.Level,best,out var point);
                if(heard>best){best=heard;clue=point;}
            }
            return best;
        }
    }

    internal sealed partial class Creature
    {
        float voiceClueUntil;
        internal Vector3 LastHeardVoice{get;private set;}
        internal bool InvestigatingVoice=>Time.time<voiceClueUntil;
        // The statue still requires its own gaze rules; voice is not an alternate
        // way to trigger 096. Immobile/dead/friendly summoned minions keep their logic.
        internal bool AcceptsVoiceClues=>gameObject.activeInHierarchy&&HitPoints>0&&fallen<=0&&Stun<=0&&
            Code!="939"&&!Minion&&!Forgotten&&Time.time>=RetreatUntil&&Code!="096"&&Code!="173"&&Code!="017"&&Code!="529"&&Code!="2295"&&Code!="524"&&(Profile==null||Profile.speed>0);
        internal void ListenForVoice(Vector3 clue,float strength)
        {
            if(!InvestigatingVoice||(clue-LastHeardVoice).sqrMagnitude>1.8f*1.8f)routeAt=0;
            LastHeardVoice=clue;voiceClueUntil=Time.time+Mathf.Lerp(3.2f,6.2f,strength);
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal void ListenForAnimalVoice(WildlifeAnimal n,Vector3 clue,float strength)
        {
            if(strength>=MobVoiceHearing.Startle){TakeFlight(n,clue);return;}
            if(n.Mood==WildlifeMood.Flee)return;
            n.Threat=clue;
            if(n.Mood!=WildlifeMood.Alert)SetMood(n,WildlifeMood.Alert,1.15f);
            else n.StateTime=Mathf.Max(n.StateTime,.65f);
        }
    }

    internal sealed partial class AmbientFlightHabitat
    {
        internal void ListenForBirdVoice(SectorGame game)
        {
            if(groups==null)return;
            void Hear(Group g)
            {
                if(g==null||!g.Active||g.Flying||!g.Root||!g.Root.gameObject.activeInHierarchy)return;
                foreach(var f in g.Members){
                    if(game.VoiceAtMob(f.Root.position,f.Root,out var clue)<MobVoiceHearing.Startle)continue;
                    Depart(g,clue,true);return;
                }
            }
            for(int i=0;i<3;i++){Hear(groups[i]);Hear(manual[i]);} // perched birds, not butterflies
        }
    }
}
