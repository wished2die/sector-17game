using System;
using UnityEngine;

namespace Sector17
{
    internal enum NoiseSource : byte { Player, Animal, Vehicle, Shot, Voice }

    internal readonly struct NoiseEvent
    {
        internal readonly NoiseSource Source;
        internal readonly Vector3 Position;
        internal readonly float Radius, Loudness;
        internal NoiseEvent(NoiseSource source, Vector3 position, float radius, float loudness)
        {
            Source=source;
            Position=position;
            Radius=radius;
            Loudness=Mathf.Clamp01(loudness);
        }

        internal static NoiseEvent Step(Vector3 at, bool crouched, bool sprint)
            => new NoiseEvent(NoiseSource.Player,at,crouched?2.7f:sprint?32:13,crouched?.3f:sprint?.92f:.6f);

        internal float Gain(float metres) => Radius>0 && metres>=0 && metres<Radius
            ? Loudness*(1-metres/Radius) : 0;

        internal bool AlertPack => Loudness>=.7f && Radius>=28 && Source!=NoiseSource.Voice;
    }

    // Main-thread ring, scoped to a single encounter. Readers advance independently.
    internal sealed class NoiseBus
    {
        struct Slot { internal NoiseEvent Sound; internal float At; }
        readonly Slot[] history=new Slot[64];
        internal long Sequence {get; private set;}
        internal long ClearedAt {get; private set;}
        internal void Clear()
        {
            Array.Clear(history,0,history.Length);
            // Keep sequence monotonic for actors revisited after an area transition.
            ClearedAt=Sequence;
        }
        internal void Publish(NoiseEvent sound,float now)
        {
            if(!(sound.Loudness>0) || !(sound.Radius>0))return;
            history[++Sequence%history.Length]=new Slot{Sound=sound,At=now};
        }

        internal bool Listen(Vector3 ear,float now,ref long cursor,out Vector3 clue,out float gain,out long alert)
        {
            clue=default;gain=0;alert=0;
            long previous=cursor;
            cursor=Sequence;
            for(long i=Sequence;i>previous && i>Sequence-history.Length;i--)
            {
                var slot=history[i%history.Length];
                var s=slot.Sound;
                if(s.Radius<=0 || now-slot.At>.5f)continue;
                Vector3 delta=s.Position-ear;
                // Surface and metro share the outdoor encounter. Do not transmit
                // a street-level target straight through the ceiling of the bore.
                if(Mathf.Abs(delta.y)>10 || delta.sqrMagnitude>=s.Radius*s.Radius)continue;
                float strength=s.Gain(delta.magnitude);
                if(!(strength>gain) || strength<.035f)continue;
                Vector3 point=s.Position;
                // Static architecture, metro colliders and doors share layer 8.
                if(Physics.Linecast(ear,point,out var hit,1<<8,QueryTriggerInteraction.Ignore))
                {
                    strength*=.24f;
                    if(strength<.12f || strength<=gain)continue;
                    point=Vector3.MoveTowards(hit.point,ear,.8f);
                }
                gain=strength;
                clue=point;
                alert=s.AlertPack?i:0;
            }
            return gain>0;
        }
    }

    internal sealed partial class SectorGame
    {
        readonly NoiseBus noises=new NoiseBus();
        Interior acousticRoom;
        LanSession acousticSession;
        float nextEngineNoise;
        readonly System.Collections.Generic.Dictionary<int,float> nextSpeechNoise=
            new System.Collections.Generic.Dictionary<int,float>(5);

        void BindAcoustics()
        {
            if(acousticRoom==Encounter && acousticSession==lan)return;
            if(acousticRoom!=null)
                foreach(var c in acousticRoom.Creatures)if(c)c.Reset939();
            acousticRoom=Encounter;
            acousticSession=lan;
            noises.Clear();
            nextSpeechNoise.Clear();
            nextEngineNoise=0;
        }
        void EmitNoise(NoiseEvent sound)
        {
            if(!started || state==null || panel==Panel.Lost || Encounter==null || metroRiding)return;
            BindAcoustics();
            noises.Publish(sound,Time.time);
        }
        internal NoiseBus EncounterSounds { get { BindAcoustics();return noises; } }

        void TickRosterVehicleNoise()
        {
            BindAcoustics();
            if(Indoor || Time.time<nextEngineNoise)return;
            nextEngineNoise=Time.time+.24f;
            if(LanActive)
                foreach(var peer in LanRoster)
                {
                    if(peer==null || peer.Id==LanSelfId || !peer.CarAudio.Motor || !lan.CarPoseFresh(peer) ||
                        !NoiseAcoustics.SameSpace(LanLocalArea,LanLocalSpace,peer.Area,peer.Space))continue;
                    EngineNoise(peer.Position+peer.CarAudio.Offset,peer.CarAudio.Speed,peer.CarAudio.Throttle);
                }
            var car=drivenCar?drivenCar:lastSoundCar;
            if(!car || !car.gameObject.activeInHierarchy || !car.AudioRig || !car.AudioRig.EngineRunning)return;
            EngineNoise(car.transform.position,car.Speed,car.AudioThrottle);
        }

        void EngineNoise(Vector3 position,float speed,float throttle)
        {
            float level=Mathf.Clamp01(.36f+Mathf.Abs(speed)*.06f+Mathf.Abs(throttle)*.45f);
            EmitNoise(new NoiseEvent(NoiseSource.Vehicle,position+Vector3.up*.8f,42,level));
        }

        void PublishSpeech()
        {
            BindAcoustics();
            foreach(var s in noiseShouts)
            {
                if(s.Level<=0 || !NoiseAcoustics.SameSpace(LanLocalArea,LanLocalSpace,s.Area,s.Space))continue;
                if(nextSpeechNoise.TryGetValue(s.Id,out float due) && Time.time<due)continue;
                if(nextSpeechNoise.Count>=8 && !nextSpeechNoise.ContainsKey(s.Id))nextSpeechNoise.Clear();
                nextSpeechNoise[s.Id]=Time.time+.16f;
                EmitNoise(new NoiseEvent(NoiseSource.Voice,s.Ear,45,Mathf.Sqrt(s.Level)));
            }
        }
    }
}
