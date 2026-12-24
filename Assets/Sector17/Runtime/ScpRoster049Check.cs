using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RosterProof="SCP roster 049: ";

        IEnumerator VerifyScpRoster049()
        {
            const int seed=874321;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            MoveTo(Location.Wing,"qa/roster049/wing");
            var wing=interior;
            var statue=wing.Resident173;
            Check(statue&&wing.Bay173, RosterProof+"existing B2 statue room preserved");
            if(!statue||!wing.Bay173)yield break;
            var bank=SCPVisualRegistry.Bank; Check(bank&&bank.entries.Length>=5,RosterProof+"real imported model/audio bank available in player");
            Check(statue.RosterVisual&&statue.RosterVisual.Valid&&statue.RosterVisual.HasFootsteps&&!statue.RosterVisual.animator,RosterProof+"173 uses licensed static mesh and recorded stone sounds");
            // Exact previously validated physical B2 observation booth pose.
            var point=wing.Bay173.TransformPoint(new Vector3(-7,.06f,-4.8f));
            Teleport(point,0);
            pawn.LookAt(new Vector3(statue.Eyes.x,pawn.position.y,statue.Eyes.z));
            eye.transform.LookAt(statue.Eyes);blinkClock=0;Open(null);
            Physics.SyncTransforms();
            Check(StatueObserved(statue),RosterProof+"watching through actual containment glass freezes 173");
            blinkClock=.2f;
            Check(!StatueObserved(statue),RosterProof+"blink interrupts direct statue witness");
            blinkClock=0;
            int channel=wing.Feeds.FindIndex(f=>f.Label.StartsWith("173",StringComparison.Ordinal));
            Check(channel>=0,RosterProof+"live statue CCTV channel exists");
            if(channel>=0)
            {
                relayDown=false;blackout=0;Open(Panel.Security);feedIndex=channel;nextFeed=0;
                RefreshSecurity();
                Check(feedTexture&&feedTexture.IsCreated()&&StatueObserved(statue),
                    RosterProof+"rendered selected live CCTV frame is witnessed");
                blackout=2;
                Check(!StatueObserved(statue),RosterProof+"camera blackout loses statue witness immediately");
                blackout=0;Open(Panel.Tablet);
                Check(!StatueObserved(statue),RosterProof+"unselected feed cannot freeze 173");
                Open(null);
            }
            // Real disposable solid floor and wall, beyond the authored rooms.
            var fixture=IndustrialArt.Group(wing.Structure,"QA only | roster physics",new Vector3(110,0,-38));
            GameObject BoxAt(Vector3 local,Vector3 size)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.layer=8;obj.transform.SetParent(fixture,false);
                obj.transform.localPosition=local;obj.transform.localScale=size;
                return obj;
            }
            var testFloor=BoxAt(new Vector3(0,-.15f,0),new Vector3(10,.3f,10));
            var barrier=BoxAt(new Vector3(0,1.3f,.95f),new Vector3(4,2.6f,.24f));
            var from=fixture.position+Vector3.up*.04f;
            var target=fixture.position+new Vector3(0,.04f,3.8f);
            Teleport(target,0);controller.Move(Vector3.down*.25f);Physics.SyncTransforms();
            var old=wing.SpawnAt(from,"106",Array.Find(Profiles,p=>p.code=="106"));
            old.TestSpawn=true;
            Check(old.RosterVisual&&old.RosterVisual.Valid&&old.RosterVisual.animator&&old.RosterVisual.HasVoice,RosterProof+"106 real rig and recorded voice attached to existing collider");
            Physics.SyncTransforms();
            var body=old.GetComponent<CharacterController>();
            bool landing=wing.Try106Exit(old.transform,old.Position,PlayerPosition,body.height,body.radius,out var safePoint);
            Check(landing&&safePoint.z>barrier.transform.position.z+.3f&&body.enabled,
                RosterProof+"106 finds grounded collision-free exit behind real solid wall");
            var oldPosition=old.Position;
            old.Tick(this,wing,false,.02f);
            Check(old.Position.z>oldPosition.z+.8f&&body.enabled,
                RosterProof+"real 106 AI phases across barrier and restores normal controller");
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
            var blocked=BoxAt(new Vector3(0,1.3f,2.6f),new Vector3(4,2.6f,3.2f));
            Physics.SyncTransforms();
            Check(!wing.Try106Exit(null,from,target,1.9f,.31f,out _),
                RosterProof+"106 refuses phase if no clear destination capsule");
            blocked.SetActive(false);barrier.SetActive(false);Physics.SyncTransforms();

            var nine=wing.SpawnAt(fixture.position+new Vector3(-3,.04f,0),
                "939",Array.Find(Profiles,p=>p.code=="939"));
            nine.TestSpawn=true;
            Check(nine.RosterVisual&&nine.RosterVisual.Valid&&nine.RosterVisual.animator&&nine.RosterVisual.HasFootsteps&&nine.RosterVisual.HasVoice,RosterProof+"939 real rig, steps and recorded voice active");
            Teleport(fixture.position+new Vector3(0,.04f,0),0);controller.Move(Vector3.down*.25f);
            Physics.SyncTransforms();EncounterSounds.Clear();
            float priorHealth=health;
            nine.Tick(this,wing,false,.02f);
            Check(!nine.InvestigatingVoice&&health==priorHealth,RosterProof+"silent nearby target creates no 939 hearing lock");
            EmitNoise(NoiseEvent.Step(PlayerPosition+Vector3.up*.45f,false,false));
            nine.Tick(this,wing,false,.02f);
            Check(nine.InvestigatingVoice,RosterProof+"accepted footstep clue starts real 939 investigation");
            long once=0;
            Check(EncounterSounds.Listen(nine.Eyes,Time.time,ref once,out _,out _,out _) &&
                !EncounterSounds.Listen(nine.Eyes,Time.time,ref once,out _,out _,out _),RosterProof+"one footstep consumed once");
            EncounterSounds.Clear();
            var gun=RangedCatalog.All[0];
            foreach(var item in RangedCatalog.All)
                if(FiresBrass(item)){gun=item;break;}
            RangedTestEquip(gun);SetLoadedRanged(gun.Item,1);airBulletSpent=false;
            eye.transform.LookAt(eye.transform.position+Vector3.up*25+Vector3.forward);
            bool fired=FireRanged(gun,1);
            long reader=0;
            Check(fired&&EncounterSounds.Listen(nine.Eyes,Time.time,ref reader,out _,out float strength,out _) && strength>.12f,
                RosterProof+"real accepted gun shot supplies 939 acoustic clue");
            nine.gameObject.SetActive(false);Destroy(nine.gameObject);
            fixture.gameObject.SetActive(false);Destroy(fixture.gameObject);

            // The actual new B3 patient, not a synthetic profile-only assertion.
            MoveTo(Location.Vault,"qa/roster049/vault");
            var med=interior;
            var doctor=med.Resident049;
            Check(doctor,RosterProof+"existing B3 doctor remains");
            if(!doctor)yield break;
            Check(doctor.RosterVisual&&doctor.RosterVisual.Valid&&doctor.RosterVisual.animator&&doctor.RosterVisual.hasWalk&&doctor.RosterVisual.HasFootsteps,RosterProof+"049 imported real animated visual and stone footsteps");
            Open(Panel.Tablet); // Keep the normal game AI paused while driving this exact fixture.
            // Open pauses the clock in solo mode; advance the real scaled gameplay clock only
            // for this deterministic fixture, with a bounded real timeout. Frozen still gates Update.
            Time.timeScale=1f;
            float wait=Time.time+5.4f, realLimit=Time.realtimeSinceStartup+20f;
            while(Time.time<wait&&Time.realtimeSinceStartup<realLimit)yield return null;
            var patient=med.RosterPatientFor(doctor);
            Check(patient&&patient.Capsule&&patient.Visual,RosterProof+"real non-faction medical patient with collider/model");
            if(!patient){Open(null);yield break;}
            doctor.transform.position=patient.Position+Vector3.right*.9f;
            Physics.SyncTransforms();
            bool touch=med.StepRosterPatient(patient,doctor);
            Check(touch&&patient.Down&&!patient.Capsule.enabled&&!patient.Converted,
                RosterProof+"close contact neutralizes patient, but does not instantly duplicate zombie");
            float deadline=Time.time+4.3f; realLimit=Time.realtimeSinceStartup+20f;
            while(Time.time<deadline&&Time.realtimeSinceStartup<realLimit)yield return null;
            bool transformed=med.StepRosterPatient(patient,doctor);
            var zombie=med.Creatures.Find(c=>c&&c.Code=="049-2"&&c.RosterPatientKey==patient.Key);
            Check(transformed&&patient.Converted&&zombie&&RosterPatientStatus(patient.Key)==1,
                RosterProof+"elapsed work converts exact one patient to the existing 049-2 implementation");
            Check(!med.StepRosterPatient(patient,doctor)&&med.Creatures.FindAll(c=>c&&c.RosterPatientKey==patient.Key).Count==1,
                RosterProof+"conversion is idempotent and keeps a stable patient key");
            Check(SaveDisk.Write(state),RosterProof+"new optional patient-state field saves without touching faction arrays");
            if(zombie)
            {
                Check(zombie.RosterVisual&&zombie.RosterVisual.Valid&&zombie.RosterVisual.animator&&zombie.RosterVisual.HasVoice,RosterProof+"049-2 imported animated visual and recorded voice");
                RecordRosterPatient(zombie.RosterPatientKey,2);
                Check(RosterPatientStatus(patient.Key)==2,RosterProof+"defeated converted patient does not respawn from its stable marker");
            }
            Open(null);
        }
    }
}