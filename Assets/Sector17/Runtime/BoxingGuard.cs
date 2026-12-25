using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Solve both sides in a right-handed local frame. Only the left rig's parent is
        // reflected, keeping bone rotations, skin weights and thumb opposition consistent.
        Transform leadRoot,leadPalm;
        HandSculpt leadHand;
        readonly Transform[] leadMcp=new Transform[5],leadDip=new Transform[5],leadTips=new Transform[5];
        bool leadStrike=true,nextLead=true,fistContact;
        SleeveRig leadSleeve,rearSleeve;

        struct SleeveRig
        {
            public Transform upper,fold,lower,cloth,skin;
            public void Place(Vector3 shoulder,Vector3 elbow,Vector3 wrist,Vector3 dorsal)
            {
                Vector3 b=elbow-shoulder,d=wrist-elbow;
                upper.localPosition=(shoulder+elbow)*.5f;
                upper.localRotation=Quaternion.LookRotation(b,Vector3.up);
                upper.localScale=Hv(.156f,.143f,b.magnitude+.057f);
                fold.localPosition=elbow;
                fold.localRotation=upper.localRotation;
                float length=d.magnitude;
                lower.localRotation=Quaternion.LookRotation(d,dorsal);
                lower.localPosition=elbow;
                cloth.localScale=Hv(1,1,length);
                skin.localPosition=Hv(0,0,length*.932f);
                skin.localScale=Hv(.068f,.054f,length*.244f);
            }
        }

        void CreateGuard()
        {
            rearSleeve=new SleeveRig { upper=upperCloth,fold=elbowCloth,lower=forearm,cloth=sleeveMesh,skin=skinBridge };
            leadRoot=IndustrialArt.Group(viewArms,"Левая рука",Vector3.zero);
            leadRoot.localScale=Hv(-1,1,1);
            // Share the sleeve mesh and its materials, never clone the equipment socket.
            var lower=Instantiate(forearm,leadRoot,false);
            leadSleeve=new SleeveRig {
                upper=Instantiate(upperCloth,leadRoot,false), fold=Instantiate(elbowCloth,leadRoot,false),lower=lower,
                cloth=lower.GetChild(sleeveMesh.GetSiblingIndex()),skin=lower.GetChild(skinBridge.GetSiblingIndex())
            };
            leadPalm=IndustrialArt.Group(leadRoot,"Левая кисть",Vector3.zero);
            leadHand=leadPalm.gameObject.AddComponent<HandSculpt>();
            leadHand.Make(leadMcp,leadDip,leadTips);
            ViewLayer(leadRoot);
            leadRoot.gameObject.SetActive(false);
        }

        static void CloseFist(HandSculpt hand,Transform[] baseJoints,Transform[] ends,float squeeze)
        {
            for(int i=0;i<4;i++)
            {
                baseJoints[i].localRotation=Quaternion.Euler(72+i*3.1f+6*squeeze,1.1f-i*.93f,1.4f-i*.85f);
                hand.middle[i].localRotation=Quaternion.Euler(99-i*1.6f+4*squeeze,0,0);
                ends[i].localRotation=Quaternion.Euler(60+i*2.7f+3*squeeze,0,0);
            }
            // The pad rests across the index and middle fingers, outside the folded fingers.
            var saddle=Quaternion.LookRotation(Hv(-.013f,-.014f,.021f),Vector3.left);
            var proximal=Quaternion.LookRotation(Hv(.002f,-.020f,.017f),Hv(-1,-.42f,0));
            var distal=Quaternion.LookRotation(Hv(.021f,-.007f-.002f*squeeze,.012f),Hv(-.27f,-1,0));
            baseJoints[4].localRotation=saddle;
            hand.middle[4].localRotation=Quaternion.Inverse(saddle)*proximal;
            ends[4].localRotation=Quaternion.Inverse(proximal)*distal;
        }

        struct GuardPose
        {
            internal Vector3 wrist,elbow,shoulder;
            internal Quaternion turn;
            internal float tension;
        }

        GuardPose GuardSide(bool left,float phase,float sway)
        {
            bool strike=left==leadStrike;
            float peak=leadStrike?.235f:.275f;
            float swing=HandEase(peak,HeldImpactPhase,phase);
            float draw=HandEase(0,peak,phase)*(1-swing);
            float returnAt=fistContact?.525f:.575f;
            float back=HandEase(returnAt,.965f,phase);
            float drive=swing*(1-back);
            float trail=HandEase(HeldImpactPhase,returnAt,phase)*(1-back);
            float arc=4*swing*(1-swing);
            float recover=4*back*(1-back);
            float breath=Mathf.Sin(Time.time*1.94f+(left?.57f:0));
            float side=left?-1:1;
            var rest=left ? Hv(.206f,-.126f,.359f) : Hv(.210f,-.138f,.332f);
            // Relax outwards when inspecting the ground. Keep the centre line
            // open for boots and knees. Return to the strike target during drive.
            float down=HandEase(.70f,.97f,-eye.transform.forward.y)*(1-drive);
            rest+=Hv(.058f,.025f,.034f)*down;
            var wrist=rest+Hv(sway*.42f*side+.002f*breath,.005f*breath+sway*.61f*side,-.55f*sway*side);
            var angles=left ? Hv(-40,-29,-77) : Hv(-43,-32,-79);
            var shoulder=Hv(.225f,-.217f,-.053f);
            var pole=Hv(.54f,-1,.19f);
            if(strike)
            {
                // A short lead jab and a wider rear cross meet the same gameplay contact
                // frame. On a miss the shoulder carries on; a solid hit rebounds earlier.
                wrist+= (left ? Hv(.038f,.037f,-.050f) : Hv(.057f,.058f,-.055f))*draw;
                wrist=Vector3.Lerp(wrist,left?Hv(.041f,-.030f,.564f):Hv(.042f,-.034f,.58f),drive);
                wrist+=Hv(left?.018f:.055f,.017f,0)*arc;
                wrist+=(fistContact?Hv(.012f,-.008f,-.032f):Hv(-.034f,-.014f,.022f))*trail;
                wrist+=Hv(.018f,-.045f,.004f)*recover;
                angles+=Hv(-10,14,-14)*draw;
                angles=Vector3.Lerp(angles,left?Hv(-21,-18,-16):Hv(-22,-19,-2),drive);
                angles+=Hv(6,-6,8)*trail+Hv(6,-4,-5)*recover;
                shoulder+=Hv(.025f,.03f,-.026f)*draw+Hv(-.053f,.048f,.126f)*drive;
                pole+=Hv(.29f,.19f,.16f)*draw+Hv(.19f,.15f,0)*arc-Hv(.23f,0,0)*drive;
            }
            else
            {
                // Counter-rotation brings the other fist up beside the cheek.
                wrist+=Hv(-.015f,.039f,-.026f)*drive+Hv(-.008f,.016f,.026f)*draw;
                shoulder+=Hv(.007f,.024f,-.04f)*drive;
                angles+=Hv(-6,5,-8)*drive;
            }
            Vector3 axis=wrist-shoulder;
            float span=axis.magnitude;
            axis/=span;
            const float upper=.307f,lower=.294f;
            float along=(upper*upper-lower*lower+span*span)/(2*span);
            float bend=Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            return new GuardPose {
                wrist=wrist,shoulder=shoulder,turn=Quaternion.Euler(angles),
                elbow=shoulder+along*axis+Vector3.ProjectOnPlane(pole,axis).normalized*bend,
                tension=strike ? Mathf.Max(draw,drive) : drive*.37f
            };
        }

        void PoseGuard(float phase,float sway)
        {
            if(!leadRoot.gameObject.activeSelf)leadRoot.gameObject.SetActive(true);
            var right=GuardSide(false,phase,sway);
            var left=GuardSide(true,phase,sway);
            viewArms.localRotation=Quaternion.identity;
            viewArms.localPosition=right.wrist-jointOnArm;
            // Keep the original wrist and all its attachment points for the next equipped item.
            heldSocket.localRotation=right.turn;
            freePalm.localRotation=Quaternion.identity;
            freePalm.localPosition=WristJoint;
            heldSocket.localPosition=jointOnArm-right.turn*WristJoint;
            posedShoulder=right.shoulder;posedElbow=right.elbow;posedWrist=right.wrist;
            rearSleeve.Place(right.shoulder-viewArms.localPosition,right.elbow-viewArms.localPosition,
                             jointOnArm,right.turn*Vector3.up);
            leadRoot.localPosition=-viewArms.localPosition;
            leadRoot.localRotation=Quaternion.identity;
            leadPalm.localPosition=left.wrist;
            leadPalm.localRotation=left.turn;
            leadSleeve.Place(left.shoulder,left.elbow,left.wrist,left.turn*Vector3.up);
            CloseFist(handSkin,flexBase,flexTip,right.tension);
            CloseFist(leadHand,leadMcp,leadDip,left.tension);
        }
    }
}
