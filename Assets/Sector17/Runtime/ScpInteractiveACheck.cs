using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string InteractiveProof="SCP interactive A: ";
        IEnumerator VerifyScpInteractiveA()
        {
            const int seed=874321;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            const string roomKey="QA/scp-interactive/vault";
            MoveTo(Location.Vault,roomKey);
            var room=interior;
            var crt=room.FindInteractiveScp("079");var mask=room.FindInteractiveScp("035");
            var pill=room.FindInteractiveScp("500");var crystal=room.FindInteractiveScp("409");
            Check(crt&&mask&&pill&&crystal,
                InteractiveProof+"four physical new stations coexist in preserved B3 vault");
            if(!crt||!mask||!pill||!crystal)yield break;
            Check(crt.HasImportedVisual&&mask.HasImportedVisual&&pill.HasImportedVisual&&crystal.HasImportedVisual,
                InteractiveProof+"all four physical stations use actual imported licensed Resources prefab visuals");

            bool Aim(ScpInteractiveStation station)
            {
                Open(null);
                foreach(var direction in new[]{Vector3.back,Vector3.forward,Vector3.left,Vector3.right})
                {
                    if(NoclipGroundAt(station.Use.transform.position+direction*1.35f,out var feet)&&TransportAim(station.Use,feet))
                        return true;
                }
                return false;
            }
            bool Use(ScpInteractiveStation station)
            {
                if(!Aim(station))return false;
                AdvanceInteraction(FindInteraction(),true,true,.05f);return true;
            }

            Check(Use(crt)&&panel==Panel.Workbench,InteractiveProof+"physical F on CRT opens existing UI, not a console cheat");
            bool command=Operate079(crt.Use,true);
            Check(command&&crt.TestDoor.Open,InteractiveProof+"terminal actuates only dedicated physical test door");
            Open(null);
            for(int i=0;i<10;i++)crt.TestDoor.Tick(.1f);
            Check(crt.TestDoorCollider&&!crt.TestDoorCollider.enabled,InteractiveProof+"real barrier opens and releases collision");
            Check(Use(crt)&&Operate079(crt.Use,false)&&!crt.TestLamp.enabled,
                InteractiveProof+"terminal switches actual dedicated light");
            var r=Find079(crt.Key,false);
            Check(r!=null&&r.doorOpen&&!r.lampOn,InteractiveProof+"door/light state in stable save record");
            // Directly exercise existing guest-authority gate in disposable test mode,
            // not a claim that two remote clients are already synchronized.
            bool oldGuest=lanGuestWorld;lanGuestWorld=true;
            bool refused=!Operate079(crt.Use,true)&&crt.TestDoor.Open;
            lanGuestWorld=oldGuest;
            Check(refused,InteractiveProof+"guest cannot actuate saved 079 controls");
            Open(null);

            Check(Use(mask)&&InteractiveScpState.mask035==mask.Key&&!mask.Visual.activeSelf,
                InteractiveProof+"real mask interaction equips and hides its physical exhibit");
            var save=InteractiveScpState;
            health=Mathf.Min(MaxHealth-1,health);energy=MaxEnergy-10;
            float hp=health,ee=energy;
            TickInteractiveScp(.6f);
            Check(health<hp&&energy>ee&&save.maskExposure>0,
                InteractiveProof+"wearing 035 builds influence, real health cost and energy benefit");
            Check(Remove035()&&save.mask035==""&&mask.Visual.activeSelf,
                InteractiveProof+"health panel removal returns the physical mask");

            var at=crystal.CrystalTouch.bounds.center;
            // Put a real capsule beside the exposed crystal; the closest-point query
            // must confirm physical contact, not just a dossier ID.
            var approach=at+Vector3.back*.72f;
            approach.y=crystal.transform.position.y+.04f;
            Teleport(approach,0);Physics.SyncTransforms();
            Check(room.Interactive409Near(PlayerPosition+Vector3.up*.90f,crystal),
                InteractiveProof+"actual crystal collider contacts player capsule");
            TickInteractiveScp(.2f);hp=health;
            TickInteractiveScp(2f);
            Check(save.crystal409&&save.crystalProgress>4&&health<hp&&InteractiveMoveMultiplier()<1,
                InteractiveProof+"physical SCP-409 exposure spreads, damages, slows movement");
            health=Mathf.Max(1,MaxHealth-25);infection=20;cardiacAt=Time.time;trauma[0]=.6f;
            Check(Use(pill)&&save.used500.Contains(pill.Key)&&!pill.Visual.activeSelf&&Mathf.Approximately(health,MaxHealth)&&
                infection==0&&cardiacAt<0&&!save.crystal409&&save.crystalProgress==0&&trauma[0]==0,
                InteractiveProof+"actual single-use SCP-500 heals HP, trauma, illness, 409 and cardiac status");
            health=MaxHealth-15;
            Check(Use(pill)&&health<MaxHealth&&save.used500.FindAll(k=>k==pill.Key).Count==1,
                InteractiveProof+"repeat interaction cannot duplicate the pill or heal");
            string crtKey=crt.Key,pillKey=pill.Key;
            Check(WriteCurrentCheckpoint(),InteractiveProof+"actual checkpoint stores optional new SCP data");
            Begin(seed,-1,respawn:true);MoveTo(Location.Vault,roomKey);
            var restored=InteractiveScpState;var restoredCrt=interior.FindInteractiveScp("079");
            Check(restored.used500.Contains(pillKey)&&Find079(crtKey,false)?.doorOpen==true&&
                Find079(crtKey,false)?.lampOn==false&&restoredCrt&&restoredCrt.TestDoor.Open&&!restoredCrt.TestLamp.enabled,
                InteractiveProof+"Continue restores exact station consumption and test bay door/light state");
            Check(interior.Resident049&&interior.Resident096,
                InteractiveProof+"original containment residents remain");
            yield return null;
        }
    }
}