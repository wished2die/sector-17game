using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool WalkLab(Vector3 goal)
        {
            for(int i=0;i<580;i++){
                var delta=goal-PlayerPosition;delta.y=0;
                if(delta.sqrMagnitude<.0081f)return Mathf.Abs(PlayerPosition.y-goal.y)<.38f;
                controller.Move(delta.normalized*.064f-Vector3.up*.053f);
                CrossResearchDoor(.014f);
            }
            Debug.LogWarning($"atrium: obstruction at {PlayerPosition} on way to {goal}");
            return false;
        }
        bool TestLabEntry(Interaction gate)
        {
            if(!gate)return false;
            var block=gate.GetComponentInParent<ResearchBlock>();
            if(!block)return false;
            var origin=block.transform.position;
            Teleport(origin+Hv(.8f,.25f,-14.39f),0);
            Physics.SyncTransforms();
            if(FindInteraction()!=gate)return false;
            Teleport(origin+Hv(0,.29f,-16.10f),0);
            Physics.SyncTransforms();
            var before=PlayerPosition;
            if(FindInteraction()!=gate)return false;
            AdvanceInteraction(gate,true,true,.02f);
            bool stays=controller.enabled&&!Indoor&&block.Rooms!=null&&PlayerPosition==before;
            for(int i=0;i<36;i++)CrossResearchDoor(1/60f);
            Physics.SyncTransforms();
            return stays&&WalkLab(origin+Hv(0,.21f,-10.20f))&&OnResearchFloor&&
                block.gameObject.activeInHierarchy&&interior.Structure.parent==block.transform&&
                Vector3.Distance(interior.Structure.position,origin+ResearchBlock.Anchor)<.005f;
        }
        void TestLabExit()
        {
            if(!OnResearchFloor||!openedBlock)return;
            var origin=openedBlock.transform.position;
            Teleport(origin+Hv(0,.29f,-11.22f),180);
            bool ok=WalkLab(origin+Hv(0,.16f,-15.86f));
            Check(ok&&!Indoor&&controller.enabled&&openedBlock.Rooms.Structure.gameObject.activeInHierarchy,
                "atrium: character walks out to the same pavement while the hall stays loaded");
        }
        IEnumerator InspectResearchBlock(Vector3 site)
        {
            var block=System.Array.Find(generated.GetComponentsInChildren<ResearchBlock>(),b=>(b.transform.position-site).sqrMagnitude<1);
            Check(block&&block.Access,"atrium: research building has an actual street door");
            if(!block)yield break;
            float prior=clock;
            int previousSlot=state.activeBeltSlot;
            SelectBelt(BeltCount-1);
            bool previousRelay=relayDown,previousNight=lastNight;
            void Shot(float x,float z,float h,float a,float pitchAngle){
                Teleport(site+Hv(x,h,z),a);pitch=pitchAngle;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                noticeUntil=0;UpdateAmbience();
            }
            clock=ShiftLength*.35f;
            Shot(-11,-37,2.86f,25,-12);
            yield return CaptureFrame("atrium-facade");
            clock=ShiftLength*.81f;
            lastNight=true;
            Shot(1,-31,1.34f,-4,-13);
            yield return CaptureFrame("atrium-night");
            Shot(-5.4f,-19.8f,.28f,55,-7);
            yield return CaptureFrame("atrium-yard");
            Shot(-1,-19.7f,.29f,10,-8);
            yield return CaptureFrame("atrium-gate");
            clock=prior;lastNight=previousNight;relayDown=previousRelay;
            Check(TestLabEntry(block.Access),"atrium: E slides the door without moving the pawn and B1 is entered on foot");
            if(!OnResearchFloor)yield break;
            var basePos=interior.Structure.position;
            var room=interior;
            Check(room.Feeds.Count==4&&room.Structure.GetComponentsInChildren<Interaction>().Length>60,
                "atrium: four research departments and their interactables are generated in the same building");
            yield return CaptureFrame("atrium-hall");
            bool path=WalkLab(basePos+Hv(0,0,15.2f));
            for(int i=0;path&&i<3;i++){
                var foot=basePos+Vector3.up*(i*Interior.DeckRise);
                path=WalkLab(foot+Hv(6.7f,2.1f,15.2f))&&WalkLab(foot+Hv(6.7f,2.1f,17.55f))&&
                     WalkLab(foot+Hv(0,4.2f,17.55f))&&WalkLab(foot+Hv(0,4.2f,15.2f));
            }
            path=path&&WalkLab(basePos+Hv(0,12.6f,-6.8f));
            Check(path&&OnResearchFloor&&interior==room,"atrium: walk the full stairwell to the fourth-floor archive");
            if(path){
                pawn.rotation=Quaternion.Euler(0,180,0);yaw=180;
                yield return CaptureFrame("atrium-archive");
                path=WalkLab(basePos+Hv(0,12.6f,17.55f));
                for(int i=2;path&&i>=0;i--){
                    var foot=basePos+Vector3.up*(i*Interior.DeckRise);
                    path=WalkLab(foot+Hv(6.7f,2.1f,17.55f))&&WalkLab(foot+Hv(6.7f,2.1f,15.2f))&&
                         WalkLab(foot+Hv(0,0,15.2f))&&(i==0||WalkLab(foot+Hv(0,0,17.55f)));
                }
                Check(path&&WalkLab(basePos+Hv(0,0,-15.92f)),"atrium: descend all three flights and reach the lobby on foot");
            }
            TestLabExit();
            if(Indoor)yield break;
            pawn.rotation=Quaternion.identity;yaw=0;
            Check(WalkLab(basePos+Hv(0,0,-14.8f))&&OnResearchFloor&&interior==room,
                "atrium: walking back through the open gate keeps the same room instances");
            SelectBelt(previousSlot);
        }
    }
}
