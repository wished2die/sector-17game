using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static CarryPose RangedGripProfile(RangedItem spec)
        {
            float scale=.43f,radius=.026f;
            Vector3 position=Hv(.192f,-.187f,.395f),angles=Hv(2,-9,-3);
            switch(spec.Family){
                case RangedFamily.Pistol:case RangedFamily.Revolver:case RangedFamily.Nail:
                    scale=.53f;radius=.026f;position=Hv(.184f,-.167f,.432f);angles=Hv(3,-11,-5);break;
                case RangedFamily.Smg:
                    scale=.47f;position=Hv(.202f,-.175f,.404f);break;
                case RangedFamily.Bow:
                    scale=.76f;radius=.016f;position=Hv(.156f,-.171f,.396f);angles=Hv(1,-10,-6);break;
                case RangedFamily.Crossbow:case RangedFamily.Harpoon:
                    scale=.41f;position=Hv(.181f,-.200f,.383f);break;
                case RangedFamily.Blowpipe:
                    scale=.44f;radius=.023f;position=Hv(.163f,-.163f,.42f);angles=Hv(1,-13,-4);break;
                case RangedFamily.Shotgun:
                    scale=.447f;radius=.028f;position=Hv(.183f,-.194f,.392f);angles=Hv(1,-10,-5);break;
                case RangedFamily.Sniper:
                    scale=.40f;radius=.029f;position=Hv(.194f,-.227f,.355f);angles=Hv(1,-8,-3);break;
                case RangedFamily.MachineGun:
                    scale=.394f;radius=.032f;position=Hv(.205f,-.202f,.375f);angles=Hv(1,-11,-4);break;
                case RangedFamily.Launcher:case RangedFamily.FireProjector:
                    scale=.404f;radius=.031f;position=Hv(.207f,-.220f,.369f);angles=Hv(2,-10,-4);break;
            }
            if(spec.Family==RangedFamily.Pistol||spec.Family==RangedFamily.Revolver)
            {
                scale=.64f;position=Hv(.146f,-.139f,.357f);
            }
            if(spec.Family==RangedFamily.Rifle||spec.Family==RangedFamily.Shotgun||spec.Family==RangedFamily.Sniper||
                spec.Family==RangedFamily.MachineGun||spec.Family==RangedFamily.Launcher||spec.Family==RangedFamily.FireProjector)
            {
                scale*=.86f;position+=Hv(-.023f,-.012f,.056f);
            }
            return Handle(position,angles,scale,Vector3.zero,radius,Vector3.up,Hv(-.67f,.15f,.84f));
        }

        bool PoseRangedItem(int id,RangedItem def,float stepSway)
        {
            if(id<0||id>=heldObjects.Length||heldObjects[id]==null)return false;
            var model=heldObjects[id].transform;
            var rig=model.GetComponent<FieldWeaponRig>();
            var support=rig.Support;
            var sight=rig.Sight;
            var pose=GripFor(id);
            float aim=Mathf.Clamp01(RangedAimBlend),kick=Mathf.Clamp01(RangedKick);
            float reload=Mathf.Clamp01(RangedReloadPose),charge=Mathf.Clamp01(RangedCharge);
            int stock=LoadedRanged(id);
            if(rig.HasCord){
                PoseArchery(def,rig,pose,stock,stepSway);
                return true;
            }
            rig.Animate(WeaponCycle(def),kick,ReloadFraction,charge,stock,Time.deltaTime);
            float breathe=Mathf.Sin(Time.time*1.67f)*(.0029f-.0021f*aim);
            var offset=Hv(stepSway*.22f*(1-aim),stepSway*.49f*(1-aim)+breathe+kick*.017f-reload*.054f,
                -kick*.049f-reload*.040f-charge*.016f);
            var aimed=Quaternion.Inverse(pose.item);
            if(rig.View){
                offset+=rig.View.reloadOffset*reload;
                aimed=Quaternion.Inverse(pose.item*sight.localRotation);
            }
            var rotation=Quaternion.Slerp(Quaternion.identity,aimed,aim);
            float heft=KickFor(def.Family);
            var motion=Quaternion.Euler(-kick*(4.4f+4*heft)+reload*10.7f+charge*.76f,
                reload*12.4f+kick*rangedDrift, -kick*2.7f-reload*(def.Family==RangedFamily.Revolver?32:21));
            var target=pose.arm;
            if(sight!=null){
                // Place the *actual* authored screen-sight marker below the crosshair;
                // do not move the camera nor force the weapon model through the near plane.
                var pivot=jointOnArm+pose.wrist*(pose.contact-WristJoint);
                bool hood=def.Family==RangedFamily.Rifle && def.Style==4 ||
                    def.Family==RangedFamily.MachineGun && def.Style==1 ||
                    def.Family==RangedFamily.Shotgun && def.Style==3;
                float drop=hood?0:def.Family==RangedFamily.Sniper?.014f+Mathf.SmoothStep(0,.42f,(aim-.72f)/.28f):
                    def.Family==RangedFamily.Rifle && def.Style==2?.061f:
                    def.Family==RangedFamily.MachineGun||def.Family==RangedFamily.Launcher?.047f:.019f;
                if(rig.View && def.Family!=RangedFamily.Sniper)drop=0;
                var aimOffset=sight.localPosition*pose.scale;
                if(rig.View)aimOffset=aimed*(pose.item*aimOffset);
                var desired=Hv(0,-drop,.551f)-aimOffset;
                target=Vector3.Lerp(pose.arm,desired-aimed*pivot,aim);
            }
            viewArms.localRotation=motion*rotation;
            viewArms.localPosition=target+offset;
            if(rig.View)KeepMuzzleInView(rig.Front);
            PoseWholeArm(id,-1,0);
            SeatFlash();
            if(leadRoot!=null){
                bool show=support!=null;
                if(leadRoot.gameObject.activeSelf!=show)leadRoot.gameObject.SetActive(show);
                if(show)HoldRangedSupport(rig.View?support:model,support,def,charge);
            }
            return true;
        }

        // Solve the prop from its left grip first. The rear wrist follows the nock
        // independently, so the bow cannot slide in the front hand as it is drawn.
        void PoseArchery(RangedItem w,FieldWeaponRig rig,CarryPose pose,int stock,float sway)
        {
            bool bow=w.Family==RangedFamily.Bow;
            var model=rig.transform;
            float t=cycleTime;
            float snap=(1-HandEase(.04f,.23f,t))*Mathf.Cos(28*t);
            float reload=bow&&nocking?BowNock(w):ReloadFraction;
            float load=Mathf.Sin(Mathf.PI*reload);
            float raise=HandEase(.02f,.95f,RangedAimBlend);
            float draw=HandEase(0,1,RangedCharge);
            float follow=releasedPull*(1-HandEase(.028f,.24f,t));
            if(bow&&RangedReady(w)&&!stringCycle&&!nocking)stock=1;
            rig.Animate(WeaponCycle(w),RangedKick,reload,draw,stock,Time.deltaTime,releasedPull);
            Vector3 center,grip;
            Quaternion turn,wrist;
            float ready=bow?Mathf.Max(raise,.83f*HandEase(0,.61f,Mathf.Max(draw,follow))):raise;
            float drift=1-ready;
            float stride=Mathf.Cos(handStepPhase)*handStepBlend;
            var bob=Hv(stride*.008f*drift,sway*(.24f+.46f*drift)+(.001f+.002f*drift)*Mathf.Sin(Time.time*1.72f),
                -.009f*stride*drift);
            if(bow){
                float tilt=Mathf.Lerp(-65,-12,ready)-load*13;
                turn=Quaternion.Euler(Mathf.Lerp(2,-10,ready)-snap*2-load*8,
                    Mathf.Lerp(-21,-14,ready)+load*9,tilt+snap*4);
                var pivot=Vector3.Lerp(Hv(-.045f,-.174f,.52f),Hv(.039f,-.113f,.586f),ready);
                pivot+=bob+Hv(-.04f*load,-.018f*load,-.06f*load+.024f*draw-.019f*snap);
                center=pivot-turn*(rig.Support.localPosition*pose.scale);
                // Release without following the cord forwards. Open the fingers,
                // draw the hand out of frame and return with the next arrow.
                var hook=rig.Nock;
                if(t<.115f)hook=Hv(-.041f,.091f,Mathf.Lerp(.221f,-.118f,releasedPull));
                grip=center+turn*(hook*pose.scale);
                float loose=HandEase(0,.1f,t)*(1-HandEase(.11f,.24f,t));
                if(t<.115f)grip+=Hv(.175f,-.062f,-.067f)*loose;
                if(!rig.HasRound&&reload==0&&t>=.115f)grip+=Hv(.15f,-.083f,-.04f);
                wrist=Quaternion.LookRotation(Hv(-.67f,.04f,.78f),Hv(.64f,.02f,.58f))*Quaternion.Euler(0,0,-12*load-9*loose);
            }else{
                float cock=HandEase(.012f,.177f,reload)*(1-HandEase(.435f,.66f,reload));
                float seat=HandEase(.48f,.65f,reload)*(1-HandEase(.815f,1,reload));
                turn=Quaternion.Euler(Mathf.Lerp(1,-2,ready)-cock*35+seat*9-snap*5,
                    Mathf.Lerp(-15,0,ready)+cock*17+seat*10,-6*drift-11*cock+16*seat+snap*2);
                center=Vector3.Lerp(Hv(.123f,-.159f,.31f),Hv(0,-.063f,.264f),ready)+bob;
                center+=Hv(-.089f*cock-.019f*seat,.061f*cock+.052f*seat,-.024f*load-.026f*snap);
                grip=center+turn*Hv(.009f,-.039f,-.012f);
                wrist=turn*Quaternion.Inverse(pose.item)*pose.wrist;
            }
            viewArms.localRotation=Quaternion.identity;
            viewArms.localPosition=grip-wrist*(pose.contact-WristJoint)-jointOnArm;
            heldSocket.localRotation=wrist;
            heldSocket.localPosition=jointOnArm-wrist*WristJoint;
            model.SetPositionAndRotation(armSpace.TransformPoint(center),armSpace.rotation*turn);
            PoseWholeArm(w.Item,-1,draw);
            if(bow){
                float open=HandEase(0,.052f,t)*(1-HandEase(.14f,.39f,t));
                if(!rig.HasRound&&t>.09f)open=1;
                for(int i=0;i<3;i++){
                    flexBase[i].localRotation=Quaternion.Slerp(flexBase[i].localRotation,Quaternion.Euler(13,5*(i-1),0),open);
                    handSkin.middle[i].localRotation=Quaternion.Slerp(handSkin.middle[i].localRotation,Quaternion.Euler(24,0,0),open);
                    flexTip[i].localRotation=Quaternion.Slerp(flexTip[i].localRotation,Quaternion.Euler(19,0,0),open);
                }
            }
            if(!leadRoot.gameObject.activeSelf)leadRoot.gameObject.SetActive(true);
            HoldRangedSupport(model,rig.Support,w,draw,rig.Reach);
        }

        void HoldRangedSupport(Transform model,Transform marker,RangedItem def,float charge,float reach=0)
        {
            leadRoot.localPosition=Vector3.zero;leadRoot.localRotation=Quaternion.identity;
            // The authored left hand is reflected on its parent. Positions and directions
            // use that actual local matrix so the elbow/hand do not slip side to side.
            var inv=leadRoot.worldToLocalMatrix;
            bool bow=def.Family==RangedFamily.Bow;
            Vector3 finger=inv.MultiplyVector(model.forward+model.right*(bow?.18f:.34f)).normalized;
            Vector3 dorsal=inv.MultiplyVector(-model.up+model.right*.17f).normalized;
            if(Vector3.Cross(finger,dorsal).sqrMagnitude<.0001f)dorsal=Vector3.down;
            var orientation=Quaternion.LookRotation(finger,dorsal);
            if(bow){
                finger=inv.MultiplyVector(model.forward+model.right*.65f).normalized;
                orientation=Quaternion.LookRotation(finger,Vector3.Cross(finger,inv.MultiplyVector(model.up)));
            }else if(reach>0){
                var fingers=inv.MultiplyVector(model.right*.71f+model.forward*.44f-model.up*.48f);
                orientation=Quaternion.Slerp(orientation,Quaternion.LookRotation(fingers,inv.MultiplyVector(model.up)),reach);
            }
            var contact=Hv(0,bow?-.036f:-.043f+reach*.016f,bow?.072f:.074f);
            if(activeView)contact=activeView.SupportContact;
            var wrist=inv.MultiplyPoint3x4(marker.position)-orientation*contact;
            leadPalm.localPosition=wrist;leadPalm.localRotation=orientation;
            var shoulder=inv.MultiplyPoint3x4(armSpace.TransformPoint(Hv(-.198f,-.220f,-.048f)));
            var span=wrist-shoulder;
            float distance=Mathf.Max(.001f,span.magnitude);
            var along=span/distance;
            var pole=inv.MultiplyVector(armSpace.TransformDirection(Hv(-.65f,-.98f,.15f))).normalized;
            float upper=Mathf.Max(.328f,distance*.522f),lower=Mathf.Max(.345f,distance*.524f);
            float axis=(upper*upper-lower*lower+distance*distance)/(2*distance);
            float lift=Mathf.Sqrt(Mathf.Max(.001f,upper*upper-axis*axis));
            var elbow=shoulder+along*axis+Vector3.ProjectOnPlane(pole,along).normalized*lift;
            leadSleeve.Place(shoulder,elbow,wrist,orientation*Vector3.up);
            var g=new CarryPose{contact=WristJoint+contact,radius=bow?.023f:.030f-reach*.016f};
            if(activeView)g.radius=activeView.SupportRadius;
            WrapItem(leadHand,leadMcp,leadDip,g,charge);
        }
    }
}
