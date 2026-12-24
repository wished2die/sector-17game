using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // SCP-049 first roster increment: additive helpers. The existing Creature rig and
    // profile path are retained; special 096 dispatch remains the first branch.
    internal enum RosterNoiseKind : byte { Footstep, Shot, Vehicle }

    internal sealed partial class SectorGame
    {
        struct RosterNoise
        {
            internal Interior Room;
            internal Vector3 Ear;
            internal float Level,Radius,Until;
        }
        readonly RosterNoise[] rosterSounds=new RosterNoise[32];
        readonly RaycastHit[] rosterSoundOccluders=new RaycastHit[24];
        int rosterSoundCursor;
        float rosterVehicleNoiseAt;

        // Only existing accepted gameplay events are pushed here, not arbitrary Unity
        // AudioSource playback (which would incorrectly attract monsters to themselves).
        void EmitRosterNoise(RosterNoiseKind kind,Vector3 position,float strength)
        {
            if(!started||state==null||panel==Panel.Lost||Encounter==null||!(strength>0))return;
            float radius=kind==RosterNoiseKind.Shot?44f:kind==RosterNoiseKind.Vehicle?38f:14f;
            float ttl=kind==RosterNoiseKind.Vehicle?.7f:kind==RosterNoiseKind.Shot?2.5f:1.05f;
            rosterSounds[rosterSoundCursor++%rosterSounds.Length]=new RosterNoise{
                Room=Encounter,Ear=position,Level=Mathf.Clamp01(strength),Radius=radius,Until=Time.time+ttl};
            if(rosterSoundCursor>=rosterSounds.Length)rosterSoundCursor=0;
        }

        void TickRosterVehicleNoise()
        {
            if(Indoor||Time.time<rosterVehicleNoiseAt)return;
            rosterVehicleNoiseAt=Time.time+.24f;
            var car=drivenCar?drivenCar:lastSoundCar;
            if(!car||!car.gameObject.activeInHierarchy||!car.AudioRig||!car.AudioRig.EngineRunning)return;
            float strength=Mathf.Clamp01(.28f+Mathf.Abs(car.Speed)*.025f+Mathf.Abs(car.AudioThrottle)*.28f);
            EmitRosterNoise(RosterNoiseKind.Vehicle,car.transform.position+Vector3.up*.8f,strength);
        }

        internal bool Sample939Sound(Creature who,out Vector3 clue,out float strength)
        {
            clue=default;strength=0;
            if(!who||who.Code!="939")return false;
            var listener=who.Eyes;
            for(int i=0;i<rosterSounds.Length;i++)
            {
                var s=rosterSounds[i];
                if(s.Room!=Encounter||s.Until<Time.time||s.Radius<=0)continue;
                Vector3 delta=s.Ear-listener;
                float distance=delta.magnitude;
                if(distance>=s.Radius)continue;
                float gain=s.Level*(1-Mathf.Clamp01(distance/s.Radius));
                if(gain<=strength||gain<MobVoiceHearing.Threshold)continue;
                Vector3 point=s.Ear;
                if(distance>.16f)
                {
                    Vector3 direction=delta/distance;
                    int count=Physics.RaycastNonAlloc(listener+direction*.06f,direction,rosterSoundOccluders,
                        distance-.12f,1<<8,QueryTriggerInteraction.Ignore);
                    if(count>=rosterSoundOccluders.Length)continue;
                    float nearest=float.PositiveInfinity;
                    for(int j=0;j<count;j++)
                    {
                        var hit=rosterSoundOccluders[j];
                        if(!hit.collider||hit.collider.transform.IsChildOf(who.transform))continue;
                        nearest=Mathf.Min(nearest,hit.distance+.06f);
                    }
                    if(!float.IsPositiveInfinity(nearest))
                    {
                        gain*=.24f;
                        // Hidden sources never hand the creature the exact remote position.
                        point=listener+direction*Mathf.Max(.12f,nearest-.85f);
                    }
                }
                if(gain<=strength||gain<MobVoiceHearing.Threshold)continue;
                strength=gain;clue=new Vector3(point.x,who.Position.y,point.z);
            }
            // Existing PCM-derived proximity voice clues already validate area, space,
            // energy and occlusion. Reuse them without reading/storing anyone's voice.
            float voice=VoiceAtMob(listener,who.transform,out var voicePoint);
            if(voice>strength){strength=voice;clue=voicePoint;}
            return strength>=MobVoiceHearing.Threshold;
        }

        internal bool StatueObserved(Creature statue)
        {
            if(!statue||statue.Code!="173")return false;
            if(!Frozen&&(CanSee(statue.Eyes,.66f)||WatchesThrough173Pane(statue)))return true;
            if(panel!=Panel.Security||interior==null||relayDown||blackout>0||
                feedIndex<0||feedIndex>=interior.Feeds.Count||!feedTexture||!feedTexture.IsCreated())return false;
            return statue.StatueCameraWitness(interior.Feeds[feedIndex].Lens);
        }

        internal bool RosterFatalContact(Creature who)
        {
            if(!who||!started||state==null||health<=0||panel==Panel.Lost||creativeMode||
                noclipActive||passengerRiding||metroRiding||Time.time<damageGrace)return false;
            if(who.Code=="173"&&StatueObserved(who))return false;
            if(who.Code!="173"&&who.Code!="049")return false;
            Discover(who.Code);
            Lose();
            return true;
        }

        // Interior AI in the pre-existing project is locally simulated. Patient
        // persistence is deliberately host/solo only, not inferred from remote yaw.
        internal bool RosterPatientAuthority=>!lanGuestWorld&&(!LanActive||LanIsHost);
        const int RosterPatientLimit=64;
        internal int RosterPatientStatus(string key)
        {
            if(state?.scpRosterPatients==null||string.IsNullOrEmpty(key))return 0;
            if(state.scpRosterPatients.Contains("scp049/patient/dead/"+key))return 2;
            return state.scpRosterPatients.Contains("scp049/patient/converted/"+key)?1:0;
        }
        internal bool RecordRosterPatient(string key,int value)
        {
            if(!RosterPatientAuthority||state==null||string.IsNullOrEmpty(key)||key.Length>128||
                value<1||value>2)return false;
            state.scpRosterPatients??=new List<string>();
            string prefix="scp049/patient/";
            string record=prefix+(value==1?"converted/":"dead/")+key;
            if(state.scpRosterPatients.Contains(record))return true;
            int n=0;
            foreach(string item in state.scpRosterPatients)
                if(item!=null&&item.StartsWith(prefix,StringComparison.Ordinal))n++;
            if(n>=RosterPatientLimit)return false;
            state.scpRosterPatients.Add(record);
            return true;
        }
    }

    internal sealed partial class Creature
    {
        Transform rosterStatueLens;
        float rosterStatueObservedUntil,rosterPhaseAfter;
        readonly RaycastHit[] rosterViewOccluders=new RaycastHit[20];
        internal string RosterPatientKey;

        bool RosterViewPoint(Camera camera,Vector3 point)
        {
            var vp=camera.WorldToViewportPoint(point);
            if(vp.z<camera.nearClipPlane||vp.z>camera.farClipPlane||vp.x<0||vp.x>1||vp.y<0||vp.y>1)
                return false;
            if((camera.cullingMask&(1<<shell.gameObject.layer))==0)return false;
            Vector3 from=camera.transform.position,d=point-from;float len=d.magnitude;
            if(len<.02f)return true;
            int count=Physics.RaycastNonAlloc(from,d/len,rosterViewOccluders,len-.012f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count>=rosterViewOccluders.Length)return false;
            for(int i=0;i<count;i++)
            {
                var c=rosterViewOccluders[i].collider;
                if(!c||c.transform.IsChildOf(transform)||camera.transform.IsChildOf(c.transform))continue;
                // Transparent observation pane is not an opaque wall; opaque frame bars
                // remain blockers. This matches the established physical 096 camera logic.
                var r=c.GetComponent<Renderer>();
                if(r&&r.sharedMaterial&&r.sharedMaterial.renderQueue>=3000)continue;
                return false;
            }
            return true;
        }
        internal void ObserveStatueFeed(Camera camera,Transform lens)
        {
            if(Code!="173"||!camera||!lens||!gameObject.activeInHierarchy||HitPoints<=0||!shell)return;
            bool shown=RosterViewPoint(camera,Eyes)||
                RosterViewPoint(camera,Position+Vector3.up*(height*.58f));
            if(!shown)return;
            rosterStatueLens=lens;rosterStatueObservedUntil=Time.unscaledTime+.26f;
        }
        internal bool StatueCameraWitness(Transform lens)=>Code=="173"&&lens&&lens==rosterStatueLens&&
            Time.unscaledTime<=rosterStatueObservedUntil;

        // A separate physical phase, not globally disabled collision. The controller
        // remains solid throughout ordinary movement and other SCP paths.
        bool TryRoster106Phase(Interior room,Vector3 target)
        {
            if(Code!="106"||Time.time<rosterPhaseAfter||!body||!body.enabled)return false;
            var from=Position;
            if(!room.Try106Exit(transform,from,target,body.height,body.radius,out var at))
            {rosterPhaseAfter=Time.time+.28f;return false;}
            rosterPhaseAfter=Time.time+4.0f;
            body.enabled=false;
            transform.position=at;
            body.enabled=true;
            Physics.SyncTransforms();
            routeAt=0;recoil=Vector3.zero;vertical=0;
            room.Roster106Stain(from);room.Roster106Stain(at);
            return true;
        }
    }

    internal sealed class Roster049Patient : MonoBehaviour
    {
        internal string Key;
        internal GameObject Visual;
        internal CapsuleCollider Capsule;
        internal float ReadyAt,ConvertAt;
        internal Creature Doctor;
        internal bool Down,Converted;
        internal Vector3 Position=>transform.position;
    }

    internal sealed partial class Interior
    {
        readonly Roster049Patient[] rosterPatients=new Roster049Patient[4];
        int rosterPatientCount;
        readonly Transform[] rosterStains=new Transform[8];
        readonly Collider[] rosterLandingHits=new Collider[20];
        int rosterStainCursor;

        // A bounded one-time real D-class fixture in the existing medical area.
        // Never binds or consumes a faction objective, player avatar or other SCP.
        internal void AddRoster049Patient(Transform cell,Vector3 local,string stableSuffix="b3-patient")
        {
            if(!game.RosterPatientAuthority||!cell||rosterPatientCount>=rosterPatients.Length)return;
            string stable=key+"/"+stableSuffix;
            int prior=game.RosterPatientStatus(stable);
            Vector3 worldPoint=cell.TransformPoint(local);
            if(prior==2)return;
            if(prior==1)
            {
                var p=Array.Find(game.Profiles,v=>v.code=="049-2");
                var zombie=SpawnAt(worldPoint,"049-2",p);
                zombie.RosterPatientKey=stable;
                return;
            }
            var node=IndustrialArt.Group(cell,"049 | medical patient",local);
            var patient=node.gameObject.AddComponent<Roster049Patient>();
            patient.Key=stable;
            patient.Visual=DClassArt.Build(art,node,0,1,0);
            patient.Capsule=node.gameObject.AddComponent<CapsuleCollider>();
            patient.Capsule.center=Vector3.up*.87f;patient.Capsule.height=1.74f;
            patient.Capsule.radius=.29f;patient.Capsule.isTrigger=false;
            patient.ReadyAt=Time.time+5f;
            rosterPatients[rosterPatientCount++]=patient;
        }

        internal Roster049Patient RosterPatientFor(Creature doctor)
        {
            if(!game.RosterPatientAuthority||!doctor||doctor.Code!="049"||doctor.HitPoints<=0)return null;
            Roster049Patient best=null;float bestDistance=14f;
            for(int i=0;i<rosterPatientCount;i++)
            {
                var p=rosterPatients[i];
                if(!p||p.Converted||Time.time<p.ReadyAt||p.Doctor&&p.Doctor!=doctor)continue;
                float dist=Vector3.Distance(p.Position,doctor.Position);
                if(dist>=bestDistance)continue;
                best=p;bestDistance=dist;
            }
            return best;
        }

        internal bool StepRosterPatient(Roster049Patient patient,Creature doctor)
        {
            if(!game.RosterPatientAuthority||!patient||!doctor||doctor.Code!="049"||doctor.HitPoints<=0||
                patient.Converted||Vector3.Distance(patient.Position,doctor.Position)>1.65f||
                !Clear(doctor.Position,patient.Position))return false;
            if(patient.Doctor&&patient.Doctor!=doctor)return false;
            if(!patient.Down)
            {
                patient.Doctor=doctor;patient.Down=true;patient.ConvertAt=Time.time+4f;
                patient.Capsule.enabled=false;
                patient.Visual.transform.localRotation=Quaternion.Euler(80,0,0);
                patient.Visual.transform.localPosition=Vector3.up*.16f;
                return true;
            }
            if(Time.time<patient.ConvertAt)return true;
            // Allocate at most one converted entity per stable patient. Stage position is
            // physically clear of the former capsule; persistent marker precedes spawn.
            if(!game.RecordRosterPatient(patient.Key,1))return true;
            patient.Converted=true;
            var profile=Array.Find(game.Profiles,v=>v.code=="049-2");
            var converted=SpawnAt(patient.Position,"049-2",profile);
            converted.RosterPatientKey=patient.Key;
            patient.gameObject.SetActive(false);
            return true;
        }

        internal bool Try106Exit(Transform own,Vector3 from,Vector3 target,float height,float radius,out Vector3 point)
        {
            point=default;
            if(kind==Location.Zone||Mathf.Abs(target.y-from.y)>1.4f)return false;
            var d=Vector3.ProjectOnPlane(target-from,Vector3.up);float len=d.magnitude;
            if(len<1.2f||len>16f)return false;
            var dir=d/len;
            if(!Physics.Raycast(from+Vector3.up*.94f,dir,out var wall,Mathf.Min(len,1.42f),
                1<<8,QueryTriggerInteraction.Ignore)||!wall.collider||!wall.collider.transform.IsChildOf(root))return false;
            float shellRadius=Mathf.Max(.16f,radius+.035f);
            for(float travel=wall.distance+shellRadius*1.5f;travel<=Mathf.Min(len-.8f,3.8f);travel+=.22f)
            {
                var guess=from+dir*travel;
                if(!Physics.Raycast(guess+Vector3.up*.75f,Vector3.down,out var floor,1.4f,
                    1<<8,QueryTriggerInteraction.Ignore)||floor.normal.y<.64f||
                    Mathf.Abs(floor.point.y-from.y)>.48f||!floor.collider.transform.IsChildOf(root))continue;
                var at=floor.point+Vector3.up*.045f;
                int n=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*(shellRadius+.025f),
                    at+Vector3.up*Mathf.Max(shellRadius+.025f,height-shellRadius),shellRadius,
                    rosterLandingHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n>=rosterLandingHits.Length)continue;
                bool occupied=false;
                for(int i=0;i<n;i++)
                {
                    var c=rosterLandingHits[i];
                    if(c&&(!own||!c.transform.IsChildOf(own))){occupied=true;break;}
                }
                if(occupied)continue;
                if(Clear(from,at))continue; // actual solid barrier was crossed
                point=at;return true;
            }
            return false; // no safe landing, no phase
        }

        internal void Roster106Stain(Vector3 worldPoint)
        {
            if(kind==Location.Zone)return;
            int i=rosterStainCursor++%rosterStains.Length;
            if(rosterStainCursor>=rosterStains.Length)rosterStainCursor=0;
            var stain=rosterStains[i];
            if(!stain)stain=rosterStains[i]=art.Box(root,"106 | corrosion trace",
                Vector3.zero,new Vector3(.76f,.018f,.58f),art.Paint("#241C17",.95f),false).transform;
            stain.position=worldPoint+Vector3.up*.013f;
            stain.rotation=Quaternion.Euler(0,i*41,0);
        }
    }
}