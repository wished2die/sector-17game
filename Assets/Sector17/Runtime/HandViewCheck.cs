using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Test the live arm that the first-person camera actually draws. All measurements
        // use posed landmarks, rather than asset bounds or assumptions about pivot angles.
        bool CheckWristSeated()
        {
            if(skinBridge==null || sleeveMesh==null || freePalm==null) return false;
            var cuff=sleeveMesh.GetComponent<Renderer>();var wrist=skinBridge.GetComponent<Renderer>();
            return cuff!=null && wrist!=null && wrist.enabled && cuff.enabled &&
                wrist.bounds.Intersects(cuff.bounds) && wrist.bounds.SqrDistance(freePalm.position)<.0001f &&
                freePalm.gameObject.activeInHierarchy &&
                Vector3.Distance(viewArms.parent.TransformPoint(posedWrist),freePalm.position)<.004f;
        }

        bool FiveHandChains()
        {
            if(freePalm==null || flexBase.Length!=5 || flexTip.Length!=5 || tipPoint.Length!=5) return false;
            for(int i=0;i<5;i++)
            {
                var a=flexBase[i]; var b=flexTip[i]; var c=tipPoint[i];
                if(a==null || b==null || c==null || !a.IsChildOf(freePalm) ||
                    !b.IsChildOf(a) || !c.IsChildOf(b) || !c.gameObject.activeInHierarchy) return false;
                for(int j=0;j<i;j++) if(a==flexBase[j] || b==flexTip[j] || c==tipPoint[j]) return false;
            }
            return true;
        }

        Vector3[] HandShape()
        {
            var p=new Vector3[5];
            for(int i=0;i<p.Length;i++) p[i]=freePalm.InverseTransformPoint(tipPoint[i].position);
            return p;
        }

        static float HandShapeChange(Vector3[] a,Vector3[] b)
        {
            float sum=0;
            for(int i=0;i<a.Length;i++) sum+=(a[i]-b[i]).sqrMagnitude;
            return Mathf.Sqrt(sum/a.Length);
        }

        // Relative finger extension (chord / chain) distinguishes an open hand
        // from the curled fist regardless of wrist orientation or hand size.
        float HandExtension()
        {
            float n=0;
            for(int i=0;i<4;i++)
            {
                var a=flexBase[i].position;var b=flexTip[i].position;var c=tipPoint[i].position;
                n+=Vector3.Distance(a,c)/Mathf.Max(.0001f,Vector3.Distance(a,b)+Vector3.Distance(b,c));
            }
            return n*.25f;
        }

        // Sample actual prop vertices under the gameplay camera; a long item is allowed to
        // graze an edge, but the object (especially the medical pouch) must not disappear below the HUD.
        void CheckCarriedFraming(int id,float required)
        {
            var prop=heldObjects[id];int points=0,inside=0,handPoints=0;
            foreach(var part in prop.GetComponentsInChildren<MeshFilter>())
            {
                if(part.sharedMesh==null) continue;
                foreach(var local in part.sharedMesh.vertices)
                {
                    Vector3 p=eye.WorldToViewportPoint(part.transform.TransformPoint(local));points++;
                    if(p.z>eye.nearClipPlane && p.x>.005f && p.x<.995f && p.y>.019f && p.y<.995f)inside++;
                }
            }
            for(int i=-1;i<5;i++)
            {
                var world=i<0?freePalm.position:tipPoint[i].position;
                var p=eye.WorldToViewportPoint(world);
                if(p.z>eye.nearClipPlane && p.x>.02f && p.x<.98f && p.y>.09f && p.y<.93f)handPoints++;
            }
            float fraction=points==0?0:inside/(float)points;
            Debug.Log("Sector 17 hand-check: framed item "+id+" mesh="+fraction.ToString("F3")+" grip="+handPoints+"/6");
            Check(fraction>=required && handPoints>=4,"carried item "+id+" and its grip remain in the idle camera frame");
        }

        IEnumerator CheckHandView()
        {
            bool rig=FiveHandChains();
            Check(rig,"articulated right wrist with four separate fingers and an opposable thumb");
            if(!rig) yield break;

            var stock=state.pack;var bag=state.packLayout;var belt=state.packBelt;
            int slot=state.activeBeltSlot, skin=state.dSkin;
            bool light=flashOn;float scale=Time.timeScale,oldCooldown=meleeAt;
            float oldImpact=impactAt,oldStart=swingBegan,oldLength=swingLength;
            int oldAnimated=animatedItem,oldSwing=swingItem;
            float note=noticeUntil;
            var hand=freePalm;
            state.pack=(int[])stock.Clone();state.packLayout=(int[])bag.Clone();state.packBelt=(int[])belt.Clone();

            void EquipForPhoto(int id)
            {
                ResetStrike();
                if(id>=0)state.pack[id]=Mathf.Max(1,state.pack[id]);
                state.packBelt[slot]=id+1;
                RefreshHeldItem();PoseHeldHand(0);noticeUntil=0;
            }

            try
            {
                Time.timeScale=.001f;
                EquipForPhoto(-1);
                var idle=HandShape();
                bool visible=CheckWristSeated();
                for(int i=0;i<5;i++)
                {
                    var left=eye.WorldToViewportPoint(leadTips[i].position);
                    visible &= leadTips[i].gameObject.activeInHierarchy && left.x>.02f && left.x<.49f &&
                        left.y>.05f && left.y<.62f && left.z>eye.nearClipPlane;
                }
                Vector2 lo=Vector2.one,hi=Vector2.zero;
                for(int i=-1;i<5;i++)
                {
                    Vector3 p=eye.WorldToViewportPoint(i<0?freePalm.position:tipPoint[i].position);
                    visible &= p.z>eye.nearClipPlane && p.x>.43f && p.x<.98f && p.y>.04f && p.y<.62f;
                    Vector2 uv=new Vector2(p.x,p.y);lo=Vector2.Min(lo,uv);hi=Vector2.Max(hi,uv);
                }
                Debug.Log("Sector 17 hand-check: idle viewport "+lo.ToString("F3")+" to "+hi.ToString("F3"));
                Check(visible && hi.x-lo.x>.033f && hi.y-lo.y>.021f,
                    "both fists and all ten fingertips clear the crosshair and remain in view");
                yield return CaptureFrame("hand-natural-empty");

                bool seats=true;
                for(int id=0;id<=Supplies.Workbench;id++)
                {
                    EquipForPhoto(id);
                    var prop=heldObjects[id];var pose=GripFor(id);
                    bool joined=prop!=null && prop.activeInHierarchy && prop.transform.IsChildOf(heldSocket);
                    if(joined)
                    {
                        Vector3 anchor=prop.transform.TransformPoint(pose.anchor);
                        Vector3 palm=Vector3.Lerp(freePalm.position,flexBase[1].position,.58f);
                        joined=Vector3.Distance(anchor,palm)<.085f;
                        if(pose.Paired)
                        {
                            Vector3 mirrorAnchor=anchor-viewArms.TransformVector(pose.frame*Vector3.right*(2*(pose.halfWidth-.015f)));
                            var support=leadPalm.TransformPoint(pose.contact-WristJoint);
                            joined &= Vector3.Distance(mirrorAnchor,support)<.002f;
                        }
                        else
                        {
                            var axis=freePalm.InverseTransformPoint(anchor);
                            for(int digit=0;digit<4;digit++)
                            {
                                var q=freePalm.InverseTransformPoint(flexTip[digit].position)-axis;
                                float gap=Mathf.Sqrt(q.y*q.y+q.z*q.z)-pose.radius;
                                joined &= gap>.003f && gap<.027f;
                            }
                        }
                    }
                    if(!joined)Debug.Log("Sector 17 hand-check: unseated item "+id);
                    seats &= joined && leadRoot.gameObject.activeSelf==pose.Paired && CheckWristSeated() && freePalm==hand && FiveHandChains() && shownHeld==id;
                    yield return CaptureFrame("grip-"+id);
                }
                Check(seats,"all stock items keep the same articulated hand and a local palm contact when selected");
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-guard-preview")>=0)
                {
                    int frame=0;
                    foreach(var id in new[]{-1,Supplies.Hatchet,Supplies.Flashlight,0,Supplies.Stone,1})
                    {
                        EquipForPhoto(id);
                        int count=id<0?56:id==Supplies.Hatchet?39:23;
                        for(int k=0;k<count;k++)
                        {
                            if(id<0 && (k==9 || k==27))BeginHeldSwing(.58f);
                            if(id==Supplies.Hatchet && k==9)BeginHeldSwing(.70f);
                            if(swingLength>0)
                                swingBegan=Time.time-(k-(id<0 && k>=27 ? 27:9))/30f;
                            PoseHeldHand(0);
                            yield return CaptureFrame("motion-"+(frame++).ToString("D3"));
                        }
                    }
                }

                EquipForPhoto(Supplies.Hatchet);var axe=HandShape();CheckCarriedFraming(Supplies.Hatchet,.80f);yield return CaptureFrame("hand-natural-hatchet");
                EquipForPhoto(0);var kit=HandShape();CheckCarriedFraming(0,.84f);yield return CaptureFrame("hand-natural-medkit");
                EquipForPhoto(Supplies.Flashlight);CheckCarriedFraming(Supplies.Flashlight,.78f);yield return CaptureFrame("hand-natural-lamp");
                EquipForPhoto(Supplies.Hatchet);
                float close=HandShapeChange(idle,axe),vary=HandShapeChange(axe,kit);
                Debug.Log("Sector 17 hand-check: grip RMS, empty/axe "+close.ToString("F4")+", axe/pouch "+vary.ToString("F4"));
                Check(close>.006f && vary>.002f && HandShapeChange(axe,HandShape())<.001f,
                    "the pouch and axe have distinct grips and selecting the axe again restores its finger pose");
                EquipForPhoto(-1);
                Check(HandShapeChange(idle,HandShape())<.001f,"unequipping restores each resting fingertip");

                int other=(skin+2)%DClassArt.SkinCount;
                var renderer=freePalm.GetComponentInChildren<SkinnedMeshRenderer>();
                Material original=renderer==null?null:renderer.sharedMaterial;
                DressViewArm(other);PoseHeldHand(0);
                ColorUtility.TryParseHtmlString(DClassArt.SkinHex(other),out var expectedSkin);
                Check(armSkin==other && freePalm==hand && CheckWristSeated() && renderer!=null &&
                    renderer.sharedMaterial!=original && renderer.sharedMaterial.color==expectedSkin,
                    "changing the registered skin tone preserves the posed hand");
                yield return CaptureFrame("hand-natural-second-skin");
            }
            finally
            {
                DressViewArm(skin);
                state.pack=stock;state.packLayout=bag;state.packBelt=belt;state.activeBeltSlot=slot;
                Time.timeScale=scale;RefreshHeldItem();flashOn=light;UpdateFlashlightPower();
                meleeAt=oldCooldown;impactAt=oldImpact;swingBegan=oldStart;swingLength=oldLength;
                swingItem=oldSwing;animatedItem=oldAnimated;noticeUntil=note;PoseHeldHand(0);
            }
            Check(armSkin==skin && HeldSupply==StockedBeltItem(slot) &&
                object.ReferenceEquals(stock,state.pack) && object.ReferenceEquals(belt,state.packBelt),
                "hand checks restore original appearance, equipment and inventory");
        }
    }
}
