using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Transform upperCloth,elbowCloth,freePalm,skinBridge;
        readonly Transform[] flexBase=new Transform[5],flexTip=new Transform[5],tipPoint=new Transform[5];
        HandSculpt handSkin;
        Mesh sleeveProfile;
        int armSkin=-1;
        Vector3 posedShoulder,posedElbow,posedWrist;
        static void ViewLayer(Transform node)
        {
            foreach(var t in node.GetComponentsInChildren<Transform>(true))t.gameObject.layer=11;
            foreach(var mr in node.GetComponentsInChildren<Renderer>(true))
            {
                // Both hands and newly equipped parts share the HDRP accent and retain world lighting.
                HdrpWorldLighting.MarkHeld(mr);
                mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            }
        }
        // The narrow binding at the end tapers over the joint between sleeve and hand.
        Mesh TailoredSleeve()
        {
            float[] z={0,.09f,.22f,.31f,.42f,.55f,.65f,.73f,.78f,.80f,.835f,.849f,.865f,.879f,.895f,.898f,.916f,.924f,.94f,.961f,.969f,.99f,1.008f};
            float[] w={.062f,.064f,.061f,.060f,.061f,.057f,.055f,.050f,.045f,.046f,.042f,.043f,.0425f,.0415f,.040f,.037f,.037f,.0374f,.036f,.0358f,.0359f,.0352f,.033f};
            const int n=16;int rows=z.Length;
            var v=new Vector3[n*rows+2];var uv=new Vector2[v.Length];var sub=new System.Collections.Generic.List<int>[5];
            for(int i=0;i<sub.Length;i++)sub[i]=new System.Collections.Generic.List<int>();
            for(int r=0;r<rows;r++)for(int j=0;j<n;j++)
            {
                float a=2*Mathf.PI*j/n,wrinkle=(.0015f*Mathf.Sin(3*a+.7f*r)+.001f*Mathf.Cos(5*a-.2f*r))*(r<9?1:.18f);
                float width=w[r]+wrinkle;
                v[r*n+j]=Hv(Mathf.Cos(a)*width,Mathf.Sin(a)*width*.83f,z[r]+.006f*Mathf.Sin(a+(r<9?.36f*r:1)));
                uv[r*n+j]=Vector2.right;
                if(r==0)continue;int q=(r-1)*n+j,k=(r-1)*n+(j+1)%n,top=q+n,topk=k+n;
                int slot=r==12 ? 2 : r==17 || r==20 ? 4 : r>=15 ? 3 : r>=10 ? 1 : 0;
                var ix=sub[slot];ix.Add(q);ix.Add(k);ix.Add(topk);ix.Add(q);ix.Add(topk);ix.Add(top);
            }
            int cap0=n*rows,cap1=cap0+1;v[cap1]=Hv(0,0,z[rows-1]);
            for(int j=0;j<n;j++)
            {int k=(j+1)%n;sub[0].Add(cap0);sub[0].Add(k);sub[0].Add(j);sub[3].Add(cap1);sub[3].Add(n*(rows-1)+j);sub[3].Add(n*(rows-1)+k);}
            var m=new Mesh{name="D-class sleeve · seam and tailored hem"};m.vertices=v;m.uv3=uv;m.subMeshCount=sub.Length;
            for(int i=0;i<sub.Length;i++)m.SetTriangles(sub[i],i);m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        void DressViewArm(int tone)
        {
            Material skin=art.Paint(DClassArt.SkinHex(tone),.08f,.095f,Stock.Hide);
            if(freePalm==null)
            {
                forearm=viewArms.GetChild(0);
                upperCloth=art.Round(viewArms,Vector3.zero,Vector3.one,art.Paint("#BF5529",.56f,.12f,Stock.Canvas));
                upperCloth.name="D-class upper sleeve";
                elbowCloth=art.Round(viewArms,Vector3.zero,Hv(.144f,.130f,.143f),art.Paint("#B34E28",.54f,.11f,Stock.Canvas));
                elbowCloth.name="Elbow fold";
                sleeveMesh=IndustrialArt.Group(forearm,"Tapered lower sleeve",Vector3.zero);
                sleeveProfile=TailoredSleeve();sleeveMesh.gameObject.AddComponent<MeshFilter>().sharedMesh=sleeveProfile;
                sleeveMesh.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{art.Paint("#C15B31",.50f,.14f,Stock.Canvas),
                    art.Paint("#AD522E",.48f,.14f,Stock.Canvas),art.Paint("#DC8951",.40f,.13f,Stock.Canvas),
                    art.Paint("#362B28",.68f,.09f,Stock.Canvas),art.Paint("#9E7149",.62f,.09f,Stock.Canvas)};
                skinBridge=art.Round(forearm,Vector3.zero,Vector3.one,skin);skinBridge.name="Exposed wrist";
                freePalm=IndustrialArt.Group(heldSocket,"Right hand · anatomical wrist",WristJoint);
                handSkin=freePalm.gameObject.AddComponent<HandSculpt>();handSkin.Make(flexBase,flexTip,tipPoint);
                ViewLayer(freePalm);ViewLayer(forearm);ViewLayer(upperCloth);ViewLayer(elbowCloth);
                CreateGuard();
                appliedGrip=int.MinValue;
            }
            if(armSkin!=tone)
            {
                var pair=handSkin.Pigment(tone);handSkin.surface.sharedMaterials=pair;
                skinBridge.GetComponent<MeshRenderer>().sharedMaterial=pair[0];armSkin=tone;
                leadHand.surface.sharedMaterials=pair;
                leadSleeve.skin.GetComponent<MeshRenderer>().sharedMaterial=pair[0];
            }
        }
        // Thumb direction is expressed in palm space. The first joint sets the webbing,
        // the next two joints oppose the fingers on the near side of the grip.
        static void WrapThumb(HandSculpt hand,Transform[] bases,Transform[] ends,Vector3 a,Vector3 b,Vector3 c)
        {
            var first=Quaternion.LookRotation(a,Vector3.left);
            var second=Quaternion.LookRotation(b,Hv(-.8f,-.2f,-.7f));
            var third=Quaternion.LookRotation(c,Hv(-.12f,-.37f,-1));
            bases[4].localRotation=first;
            hand.middle[4].localRotation=Quaternion.Inverse(first)*second;
            ends[4].localRotation=Quaternion.Inverse(second)*third;
        }
        // In the grip's YZ cross-section each joint continues from the end of the last
        // bone and touches a tangent circle offset by the thickness of the finger pad.
        static float CurlAround(ref Vector2 joint,float radius,float length)
        {
            float t=Mathf.Clamp01(radius/Mathf.Max(.001f,joint.magnitude));
            Vector2 dir=joint.normalized;
            Vector2 tangent=new Vector2(-dir.y,dir.x)*t-dir*Mathf.Sqrt(1-t*t);
            joint+=length*tangent;
            return Mathf.Atan2(-tangent.x,tangent.y)*Mathf.Rad2Deg;
        }
        static void WrapItem(HandSculpt hand,Transform[] bases,Transform[] ends,CarryPose pose,float press)
        {
            float size=Mathf.InverseLerp(.016f,.033f,pose.radius);
            float span=Mathf.InverseLerp(.026f,.044f,pose.radius);
            for(int i=0;i<4;i++)
            {
                float taper=i==3 ? -5 : i==1 ? 2 : 0;
                if(pose.Paired)
                {
                    bases[i].localRotation=Quaternion.Euler(25-21*span+taper,(i-1.42f)*4.7f,0);
                    hand.middle[i].localRotation=Quaternion.Euler(53-19*span+i*.87f,0,0);
                    ends[i].localRotation=Quaternion.Euler(62-15*span+i*.91f,0,0);
                    continue;
                }
                var p=bases[i].localPosition-(pose.contact-WristJoint);
                var joint=new Vector2(p.y,p.z);
                float radius=pose.radius+(i==3?.0071f:.0085f);
                float a=CurlAround(ref joint,radius,hand.middle[i].localPosition.z);
                float b=CurlAround(ref joint,radius-.0007f,ends[i].localPosition.z);
                float c=CurlAround(ref joint,radius-.0012f,.019f);
                bases[i].localRotation=Quaternion.Euler(a,(i-1.42f)*.72f,0);
                hand.middle[i].localRotation=Quaternion.Euler(Mathf.DeltaAngle(a,b),0,0);
                ends[i].localRotation=Quaternion.Euler(Mathf.DeltaAngle(b,c)+4,0,0);
            }
            if(pose.Paired)
                WrapThumb(hand,bases,ends,Hv(-.021f,-.023f,.002f),Hv(.013f,-.023f,.002f),Hv(.020f,-.015f,.008f));
            else if(pose.knifeGrip)
                WrapThumb(hand,bases,ends,Hv(-.019f,-.021f,.014f),Hv(.005f,-.021f,.018f),
                    Hv(.020f,-.004f,.015f));
            else if(pose.closedGrip)
                WrapThumb(hand,bases,ends,Hv(-.017f,-.024f,.008f),Hv(.008f,-.023f,.015f),
                    Hv(.023f,-.006f-size*.007f,.009f));
            else
                WrapThumb(hand,bases,ends,Hv(-.014f,-.024f,.012f-size*.012f),
                    Hv(-.002f,-.026f,.013f-size*.008f),Hv(.017f,-.010f-size*.009f,.018f+.007f*press));
        }

        // Paired props pivot about their own centre. Both hands follow the same rigid
        // motion through use and inspection, while the two elbows solve independently.
        void SupportItem(CarryPose pose)
        {
            leadRoot.localRotation=pose.frame;
            var grip=Quaternion.Inverse(pose.frame)*pose.wrist;
            var wrist=Vector3.right*(pose.halfWidth-.015f)-grip*(pose.contact-WristJoint);
            leadRoot.localPosition=jointOnArm-pose.frame*wrist;
            leadPalm.localRotation=grip;
            leadPalm.localPosition=wrist;
            var shoulder=Hv(-.2f,-.20f,-.04f);
            var end=armSpace.InverseTransformPoint(leadPalm.position);
            var d=end-shoulder;
            float bend=Mathf.Sqrt(Mathf.Max(.002f,.317f*.317f-.25f*d.sqrMagnitude));
            var elbow=(shoulder+end)*.5f+Vector3.ProjectOnPlane(Hv(-.69f,-1,.11f),d).normalized*bend;
            Vector3 Local(Vector3 p)=>leadRoot.InverseTransformPoint(armSpace.TransformPoint(p));
            leadSleeve.Place(Local(shoulder),Local(elbow),wrist,grip*Vector3.up);
            WrapItem(leadHand,leadMcp,leadDip,pose,0);
        }

        void Fingers(int id,float press)
        {
            if(freePalm==null)return;
            freePalm.localRotation=Quaternion.identity;
            freePalm.localPosition=WristJoint;
            if(id<0)
            {
                // A just-consumed item leaves the right hand easing out of its last grip.
                heldSocket.localRotation=GripFor(animatedItem).wrist;
                heldSocket.localPosition=jointOnArm-heldSocket.localRotation*WristJoint;
                return;
            }
            WrapItem(handSkin,flexBase,flexTip,GripFor(id),press);
        }
        void PoseWholeArm(int id,float phase,float press)
        {
            float cock=HandEase(0,.33f,phase)*(1-HandEase(.33f,HeldImpactPhase,phase));
            float reach=HandEase(.33f,HeldImpactPhase,phase)*(1-HandEase(.60f,1,phase));
            Fingers(id,press);
            if(freePalm==null)return;
            Vector3 shoulder=Hv(.192f,-.205f,-.037f)+Hv(.056f,.083f,-.055f)*cock+Hv(-.052f,.055f,.135f)*reach;
            Vector3 wrist=viewArms.parent.InverseTransformPoint(viewArms.TransformPoint(jointOnArm));
            Vector3 v=wrist-shoulder;float span=Mathf.Max(.001f,v.magnitude);v/=span;
            float upper=Mathf.Max(.334f,span*.475f),lower=Mathf.Max(.361f,span*.525f);
            float along=(upper*upper-lower*lower+span*span)/(2*span);
            float bend=Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Vector3 pole=(Supplies.Knife(animatedItem)||animatedItem==Supplies.Flashlight ? Hv(1,-.62f,.07f) : Hv(.71f,-1,.12f))+Hv(.19f,.15f,.44f)*cock+Hv(-.35f,.1f,.12f)*reach;
            Vector3 elbow=shoulder+along*v+Vector3.ProjectOnPlane(pole,v).normalized*bend;
            posedShoulder=shoulder;posedElbow=elbow;posedWrist=wrist;
            Vector3 Local(Vector3 p)=>viewArms.InverseTransformPoint(viewArms.parent.TransformPoint(p));
            rearSleeve.Place(Local(shoulder),Local(elbow),jointOnArm,viewArms.InverseTransformDirection(freePalm.up));
        }
    }
}
