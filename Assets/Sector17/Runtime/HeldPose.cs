using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Grip points are measured in the shared item meshes. Wrist orientation follows
        // the local shaft, so a swing cannot slide the fingers along the handle.
        struct CarryPose
        {
            public Vector3 arm,anchor,contact;
            public Quaternion wrist,item,frame;
            public float scale,radius,halfWidth;
            public bool closedGrip,knifeGrip;
            public bool Paired=>halfWidth>0;
        }
        static Vector3 Hv(float x,float y,float z) => new Vector3(x,y,z);
        static readonly Vector3 WristJoint=Hv(.052f,-.049f,-.079f);

        static CarryPose Handle(Vector3 at,Vector3 angles,float scale,Vector3 anchor,float radius,Vector3 axis,Vector3 reach)
        {
            Quaternion item=Quaternion.Euler(angles);
            Vector3 shaft=(item*axis).normalized;
            Vector3 palm=Vector3.ProjectOnPlane(reach,shaft).normalized;
            var wrist=Quaternion.LookRotation(palm,Vector3.Cross(palm,-shaft));
            return new CarryPose { arm=at, wrist=wrist, item=item, anchor=anchor, scale=scale,
                closedGrip=axis==Vector3.forward, contact=WristJoint+Hv(-.002f,-radius-.014f,.073f),radius=radius };
        }
        static CarryPose Pair(Vector3 at,Vector3 angles,float scale,Vector3 center,float halfWidth,float depth,float yaw=180)
        {
            Quaternion frame=Quaternion.Euler(angles), orient=Quaternion.Euler(0,yaw,0);
            Vector3 edge=Vector3.right*(halfWidth-.015f);
            return new CarryPose { frame=frame,item=frame*orient,wrist=frame*Quaternion.Euler(0,0,-90),
                arm=at+frame*edge,anchor=center+Quaternion.Inverse(orient)*edge/scale,
                halfWidth=halfWidth,scale=scale,radius=depth,contact=WristJoint+Hv(0,-.031f,depth+.043f) };
        }

        static readonly Vector3 Upright=Vector3.up,ForwardGrip=Hv(-1,.19f,.42f);
        static readonly CarryPose[] Carry={
            Pair(Hv(.008f,-.129f,.426f),Hv(-9,-7,-5),.251f,Hv(0,-.038f,0),.100f,.04f),
            Handle(Hv(.218f,-.148f,.403f),Hv(4,148,8),.161f,Hv(0,-.043f,0),.030f,Upright,ForwardGrip),
            Handle(Hv(.227f,-.147f,.405f),Hv(-5,148,-51),.144f,Hv(.025f,0,0),.032f,Hv(-.975f,.225f,0),ForwardGrip),
            Handle(Hv(.204f,-.142f,.374f),Hv(6,140,12),.171f,Hv(0,-.038f,0),.029f,Upright,ForwardGrip),
            Handle(Hv(.214f,-.155f,.383f),Hv(-125,15,-18),.191f,Hv(0,.026f,0),.017f,Vector3.down,Hv(-1,.35f,.48f)),
            Pair(Hv(.004f,-.123f,.396f),Hv(-6,8,2),.233f,Hv(0,-.006f,0),.073f,.029f),
            Handle(Hv(.216f,-.121f,.405f),Hv(-4,121,-35),.281f,Hv(.12f,.09f,.09f),.020f,Quaternion.Euler(32,7,-54)*Upright,Hv(-.43f,.04f,1)),
            Handle(Hv(.218f,-.149f,.39f),Hv(7,150,9),.176f,Hv(0,-.018f,0),.026f,Upright,ForwardGrip),
            Handle(Hv(.228f,-.139f,.412f),Hv(2,179,3),.192f,Hv(.002f,-.096f,-.032f),.032f,Upright,ForwardGrip),
            Handle(Hv(.224f,-.136f,.41f),Hv(1,159,11),.175f,Hv(0,-.035f,0),.030f,Upright,ForwardGrip),
            Pair(Hv(.009f,-.13f,.408f),Hv(4,7,-2),.25f,Hv(0,.019f,0),.074f,.044f),
            Handle(Hv(.241f,-.138f,.404f),Hv(9,148,13),.212f,Hv(.019f,-.09f,0),.024f,Hv(-.208f,.978f,0),ForwardGrip),
            Handle(Hv(.197f,-.131f,.453f),Hv(-3,-9,4),.425f,Hv(0,0,-.019f),.027f,Vector3.forward,Hv(-.8f,-.53f,.45f)),
            Pair(Hv(.008f,-.14f,.42f),Hv(5,-9,-3),.65f,Hv(.003f,.051f,0),.090f,.041f,0),
            Handle(Hv(.248f,-.151f,.433f),Hv(-60,-29,11),.74f,Hv(-.011f,.034f,-.102f),.021f,Hv(.286f,.02f,1),ForwardGrip),
            Handle(Hv(.269f,-.155f,.457f),Hv(9,-42,6),.764f,Hv(-.003f,.012f,.002f),.019f,Hv(.021f,.99f,.156f),Hv(-.79f,.19f,1)),
            Pair(Hv(.009f,-.132f,.415f),Hv(-2,6,6),.625f,Hv(0,.072f,.011f),.115f,.041f,90),
            Pair(Hv(.055f,-.187f,.434f),Hv(-12,10,-6),.245f,Hv(0,0,.043f),.107f,.018f,0)
        };
        CarryPose GripFor(int item)
        {
            if(item<0)return new CarryPose { arm=Hv(.23f,-.165f,.37f),wrist=Quaternion.identity };
            CarryPose pose;
            if(RangedCatalog.TryGet(item,out var ranged))
            {
                pose=RangedGripProfile(ranged);
                if(item==shownHeld && activeView)
                {
                    pose.wrist=pose.item*activeView.GripRotation*Quaternion.Inverse(pose.item)*pose.wrist;
                    pose.radius=activeView.gripRadius;
                    pose.contact.y=WristJoint.y-pose.radius-.014f;
                }
            }
            else if(Supplies.Knife(item))
            {
                // Place the centre of the wrap between the two middle fingers. Roll around
                // the shaft so the knuckles face left and the thumb closes over the index.
                pose=Handle(Hv(.205f,-.147f,.425f),Hv(-51,-28,8),1f,Hv(0,0,.003f),
                    .018f,Vector3.forward,Hv(-1,-.24f,-.09f));
                pose.contact+=Hv(.002f,-.003f,.009f);
                pose.knifeGrip=true;
            }
            else if(item==Supplies.Scp714)pose=Pair(Hv(.025f,-.155f,.435f),Hv(8,15,-14),.24f,Vector3.zero,.044f,.018f,0);
            else if(Supplies.IsMushroom(item))pose=Pair(Hv(.008f,-.142f,.399f),Hv(12,6,-3),1.04f,Hv(0,.034f,0),.044f,.022f,0);
            else if(item==Supplies.Berries)pose=Pair(Hv(.008f,-.142f,.399f),Hv(12,6,-3),1.04f,Hv(0,.01f,0),.079f,.032f,0);
            else if(item==Supplies.Campfire)pose=Pair(Hv(.005f,-.156f,.451f),Hv(9,-6,-2),.405f,Hv(0,.074f,0),.208f,.04f,0);
            else if(item==Supplies.CookedMeat || item==Supplies.Roast || item==Supplies.RawMeat)
                pose=Pair(Hv(0,-.129f,.419f),Hv(6,-7,-3),1.12f,Vector3.zero,.078f,.04f,0);
            else if(item==Supplies.Stove)pose=Carry[Supplies.Workbench];
            else if(item==Supplies.Backpack)pose=Pair(Hv(.015f,-.165f,.46f),Hv(-9,8,2),.74f,Hv(0,.034f,0),.126f,.060f,0);
            else if(item==Supplies.Leather)pose=Pair(Hv(0,-.135f,.42f),Hv(-14,6,-3),1f,Vector3.zero,.113f,.045f,0);
            else if(item==Supplies.TrophyHead)pose=Pair(Hv(.01f,-.15f,.41f),Hv(4,8,-2),1f,Vector3.zero,.068f,.048f,0);
            else if(item==Supplies.Bone)pose=Handle(Hv(.207f,-.14f,.39f),Hv(0,-8,63),1.1f,Hv(0,.005f,0),.011f,Vector3.right,ForwardGrip);
            else if(item==Supplies.GlassFlask)pose=Handle(Hv(.214f,-.143f,.403f),Hv(4,155,8),.64f,Hv(0,.08f,0),.034f,Upright,ForwardGrip);
            else if(NoiseProps.Wearable(item))pose=Pair(Hv(0,-.15f,.43f),Hv(-6,4,-3),.92f,Hv(0,.08f,0),.097f,.045f,0);
            else if(item<Carry.Length)pose=Carry[item];
            else if(RangedCatalog.IsAmmo(item))pose=Carry[5];
            else pose=Carry[1];
            // The authored point is a surface on the item. Work backwards to the arm pivot.
            pose.arm-=jointOnArm+pose.wrist*(pose.contact-WristJoint);
            return pose;
        }
        Vector3 jointOnArm;
        Transform boundSocket,forearm,sleeveMesh,armSpace;

        readonly GripSurface[] gripSurfaces=new GripSurface[Supplies.Id.Length];
        readonly Renderer[][] heldSurfaces=new Renderer[Supplies.Id.Length][];
        float wallScale=1;
        int wallItem=int.MinValue;

        // Pose all sockets at unit scale first. Every clearance and reach constraint
        // is then a bound on the SAME optical scale, with no offset pivot.
        void BeginHandFrame(int id)
        {
            if(id!=wallItem){wallItem=id;wallScale=1;}
            armSpace.localPosition=Vector3.zero;
            armSpace.localScale=Vector3.one;
        }

        // Include active moving parts, exclude dormant variants and VFX. Convert each
        // local box once into the prop's oriented frame, including negative scales.
        static bool VisualEnvelope(Transform frame,Renderer[] surfaces,out Bounds box)
        {
            box=default;
            if(surfaces==null)return false;
            var inverse=frame.worldToLocalMatrix;
            bool found=false;
            foreach(var r in surfaces){
                if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy||
                    !(r is MeshRenderer||r is SkinnedMeshRenderer||r is LineRenderer))continue;
                var matrix=inverse*r.localToWorldMatrix;
                var b=r.localBounds;
                var x=matrix.MultiplyVector(Vector3.right*b.extents.x);
                var y=matrix.MultiplyVector(Vector3.up*b.extents.y);
                var z=matrix.MultiplyVector(Vector3.forward*b.extents.z);
                var ext=Vector3.Max(x,-x)+Vector3.Max(y,-y)+Vector3.Max(z,-z);
                var bounds=new Bounds(matrix.MultiplyPoint3x4(b.center),2*ext);
                if(found)box.Encapsulate(bounds);else{box=bounds;found=true;}
            }
            return found;
        }

        // An optical contraction sweeps a cone, including the back of a long prop.
        // At each candidate the full-size box swept from the eye contains the entire
        // smaller path. Explicit overlaps cover initial overlap and endpoint grazing.
        internal static float ClearVolume(Vector3 origin,Vector3 center,Vector3 extent,Quaternion rotation,float limit)
        {
            var ray=center-origin;
            float distance=ray.magnitude;
            const int mask=1<<8;
            bool Blocked(float k){
                var half=extent*k+Vector3.one*.012f;
                return Physics.CheckBox(origin,half,rotation,mask,QueryTriggerInteraction.Ignore)||
                    Physics.CheckBox(origin+ray*k,half,rotation,mask,QueryTriggerInteraction.Ignore)||
                    (distance>.0001f&&Physics.BoxCast(origin,half,ray/distance,rotation,distance*k,mask,QueryTriggerInteraction.Ignore));
            }
            if(!Blocked(limit))return limit;
            float lo=0,hi=limit;
            for(int j=0;j<10;j++){
                float mid=(lo+hi)*.5f;
                if(Blocked(mid))hi=mid;else lo=mid;
            }
            return lo;
        }

        void FinishHandFrame(int id)
        {
            Vector3 origin=eye.transform.position;
            float limit=1;
            GripSurface surface=null;
            // Keep the guard's forward clearance margin even for a fully extended
            // cross. A side contact can only tighten the bound, never cancel it.
            if((id<0||RangedCatalog.IsWeapon(id))&&Physics.SphereCast(origin,.18f,eye.transform.forward,
                out var hit,.93f,1<<8,QueryTriggerInteraction.Ignore))
                limit=Mathf.Clamp01((hit.distance+.072f)/.99f);
            if(id>=0&&id<heldObjects.Length&&heldObjects[id]&&heldObjects[id].activeInHierarchy){
                var model=heldObjects[id].transform;
                if(freePalm&&leadPalm){
                    // Sample the equipped, visible shape only on first seating. Contacts
                    // are stored relative to the owning part, not to the world or wrist.
                    if(gripSurfaces[id]==null)
                        gripSurfaces[id]=new GripSurface(heldSurfaces[id],freePalm,tipPoint,leadPalm,leadTips);
                    surface=gripSurfaces[id];
                }
                if(VisualEnvelope(model,heldSurfaces[id],out var box)){
                    var half=Vector3.Scale(box.extents,model.lossyScale);
                    limit=ClearVolume(origin,model.TransformPoint(box.center),Vector3.Max(half,-half),model.rotation,limit);
                }
            }
            void BoundHand(Transform wrist,Transform[] bases,Transform[] tips){
                if(!wrist||!wrist.gameObject.activeInHierarchy)return;
                var b=new Bounds(wrist.position,Vector3.zero);
                for(int d=0;d<5;d++){
                    b.Encapsulate(bases[d].position);
                    b.Encapsulate(tips[d].position);
                }
                limit=ClearVolume(origin,b.center,b.extents+Vector3.one*.042f,Quaternion.identity,limit);
            }
            BoundHand(freePalm,flexBase,tipPoint);
            BoundHand(leadPalm,leadMcp,leadTips);
            // Contract immediately. Ease out only inside the freshly verified volume.
            wallScale=Mathf.Min(limit,Mathf.Lerp(wallScale,1,1-Mathf.Exp(-19*Time.deltaTime)));
            armSpace.localScale=Vector3.one*Mathf.Max(.001f,wallScale);
            if(expeditionRetarget&&expeditionRetarget.isActiveAndEnabled){
                bool guard=id<0&&(swingLength<=0||animatedItem<0)&&leadRoot;
                float freeGuard=guard?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,1,wallScale)):0;
                // Keep the existing action targets for interactions, but the
                // imported locomotion owns genuinely idle unarmed arms.
                bool emptyOnFoot=id<0&&ExpeditionOnFoot;
                expeditionRetarget.SetGrip(surface,freeGuard,emptyOnFoot,emptyOnFoot&&swingLength<=0);
                expeditionRetarget.RefreshPose();
            }
        }

        int appliedGrip=int.MinValue;

        void SeatHeldProp(Transform prop,int id)
        {
            var g=GripFor(id);
            prop.localScale=Vector3.one*g.scale;
            prop.localRotation=Quaternion.Inverse(g.wrist)*g.item;
            prop.localPosition=g.contact-prop.localRotation*(g.anchor*g.scale);
            gripSurfaces[id]=null;
            heldSurfaces[id]=prop.GetComponentsInChildren<Renderer>(true);
        }
        void FitGlove(int id)
        {
            if(heldSocket==null || viewArms==null) return;
            if(boundSocket!=heldSocket)
            {
                boundSocket=heldSocket;
                jointOnArm=heldSocket.localPosition+heldSocket.localRotation*WristJoint;
                appliedGrip=int.MinValue;
            }
            if(appliedGrip==id) return;
            appliedGrip=id;
            var g=GripFor(id);
            heldSocket.localRotation=g.wrist;
            heldSocket.localPosition=jointOnArm-heldSocket.localRotation*WristJoint;
        }

        // Gameplay resolves contact on this frame of the downstroke, not on mouse-down.
        const float HeldImpactPhase=.47f;
        int animatedItem;
        bool lightingStroke;
        Transform secondStone;
        float swingBegan,swingLength;
        void BeginHeldSwing(float duration)
        {
            lightingStroke=false;
            animatedItem=HeldSupply;
            swingBegan=Time.time;
            swingLength=Mathf.Max(duration,.001f);
            if(animatedItem<0)
            {
                leadStrike=nextLead;
                nextLead=!nextLead;
                fistContact=false;
            }
        }
        void CancelHeldSwing(){swingLength=0;nextLead=true;fistContact=false;}
        static readonly Vector3 CockArm=Hv(.058f,.201f,-.062f),CockTurn=Hv(-38,6,-18);
        static readonly Vector3 HitArm=Hv(-.1965f,.0247f,.214f),HitTurn=Hv(25,13,-5);
        static readonly Vector3 EndArm=Hv(-.340f,.012f,.149f),EndTurn=Hv(75,-24,42);
        static void SwingFrame(float phase,out Vector3 offset,out Vector3 turns)
        {
            if(phase<=.33f)
            {
                float u=Mathf.SmoothStep(0,1,phase/.33f);
                offset=CockArm*u+Hv(.035f,-.014f,-.026f)*(4*u*(1-u));
                turns=CockTurn*HandEase(.036f,.33f,phase);
            }
            else if(phase<=HeldImpactPhase)
            {
                float t=(phase-.33f)/(HeldImpactPhase-.33f),u=t*t*(1.70f-.70f*t);
                offset=Vector3.LerpUnclamped(CockArm,HitArm,u)+Hv(.024f,.05f,.012f)*(4*u*(1-u));
                turns=Vector3.LerpUnclamped(CockTurn,HitTurn,u);
            }
            else if(phase<=.60f)
            {
                float t=(phase-HeldImpactPhase)/(.60f-HeldImpactPhase),u=1-(1-t)*(1-t)*(1-t);
                offset=Vector3.LerpUnclamped(HitArm,EndArm,u);turns=Vector3.LerpUnclamped(HitTurn,EndTurn,u);
            }
            else
            {
                float u=1-HandEase(.60f,1,phase);
                offset=EndArm*u+Hv(.024f,-.058f,-.047f)*(4*u*(1-u));turns=EndTurn*u;
            }
        }
        // Item use has its own timeline: reach, work/hold, release. No backswing,
        // fast downward cut, or melee recoil is shared with the inspection clips.
        struct UseGesture
        {
            public Vector3 reach,turn,work,twist;
            public UseGesture(Vector3 a,Vector3 r,Vector3 b,Vector3 t){reach=a;turn=r;work=b;twist=t;}
        }
        static readonly UseGesture[] UseGestures={
            new UseGesture(Hv(-.025f,.061f,-.058f),Hv(-8,12,-12),Hv(-.023f,-.025f,-.01f),Hv(4,-1,9)), // dressing against chest
            new UseGesture(Hv(-.095f,.088f,-.04f),Hv(-11,-9,21),Hv(0,-.024f,.02f),Hv(0,27,-4)), // insert and turn cell
            new UseGesture(Hv(-.20f,.062f,-.042f),Hv(-7,11,40),Hv(.016f,.020f,.012f),Hv(3,-9,25)), // wrap
            new UseGesture(Hv(-.12f,.135f,-.085f),Hv(-12,10,5),Hv(0,.009f,-.023f),Hv(-22,5,-12)), // tilt serum
            new UseGesture(Hv(-.205f,.045f,-.027f),Hv(-4,42,12),Hv(-.042f,-.012f,-.031f),Hv(1,-2,3)), // injector press
            new UseGesture(Hv(.002f,.115f,-.082f),Hv(-16,10,-12),Hv(0,.018f,-.018f),Hv(-11,0,3)), // food to mouth
            new UseGesture(Hv(-.06f,.092f,.014f),Hv(-7,17,13),Hv(.009f,0,0),Hv(0,17,-4)), // turn scrap and inspect joints
            new UseGesture(Hv(-.11f,.107f,.011f),Hv(-10,16,5),Hv(0,.007f,0),Hv(0,13,9)), // hold sample up to light
            new UseGesture(Hv(-.116f,.098f,.024f),Hv(0,13,-13),Hv(-.01f,0,0),Hv(5,23,2)), // look through crystal facets
            new UseGesture(Hv(-.125f,.066f,.045f),Hv(16,-9,38),Hv(0,-.023f,.011f),Hv(9,-1,6)), // tilt applicator and dab
            new UseGesture(Hv(-.014f,.25f,-.13f),Hv(-32,0,-13),Hv(0,.047f,-.043f),Hv(-16,0,4)), // raise cap to head
            new UseGesture(Hv(-.083f,.085f,.06f),Hv(5,-11,-19),Hv(.012f,-.007f,0),Hv(0,-3,24)), // articulate multitool jaws by wrist
            new UseGesture(Hv(-.018f,.012f,-.008f),Hv(-1,2,-2),Hv(0,-.002f,0),Hv(.7f,-.8f,1)), // click with thumb, stable beam
            new UseGesture(Hv(-.023f,.083f,.011f),Hv(-7,11,16),Hv(.012f,0,.005f),Hv(-5,24,-3)), // turn the cleaved face towards the light
            new UseGesture(Hv(-.075f,.081f,.028f),Hv(-8,13,-9),Hv(.004f,.007f,0),Hv(-7,18,3)), // examine the fork
            default(UseGesture), // hatchet always uses the chop timeline
            new UseGesture(Hv(-.071f,.072f,.016f),Hv(-8,10,14),Hv(.006f,0,-.007f),Hv(4,-23,7)), // turn the cut end
            new UseGesture(Hv(0,-.015f,.033f),Hv(4,0,0),Hv(0,-.026f,.035f),Hv(5,0,0))
        };
        static bool SwingClip(int id)=>id<0 || id==Supplies.Hatchet || Supplies.Knife(id);
        const float HeldUsePhase=.55f;
        static float HeldContactPhase(int id)=>SwingClip(id)?HeldImpactPhase:HeldUsePhase;
        static float HandEase(float start,float end,float phase)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,phase));
        static void UseFrame(int id,float phase,out Vector3 offset,out Vector3 turns)
        {
            var g=UseGestures[id];
            float reach=HandEase(0,.40f,phase)*(1-HandEase(.68f,1,phase));
            float work=HandEase(.36f,HeldUsePhase,phase)*(1-HandEase(.65f,.91f,phase));
            offset=g.reach*reach+g.work*work; turns=g.turn*reach+g.twist*work;
            if(id==2)
            {
                float t=Mathf.InverseLerp(.25f,.76f,phase)*2*Mathf.PI;
                offset+=Hv(.018f*Mathf.Sin(t),.012f*(1-Mathf.Cos(t)),0);
            }
        }
        void PoseHeldHand(float sway)
        {
            if(viewArms==null || heldSocket==null)return;
            int id=HeldSupply;
            BeginHandFrame(id);
            PoseHandTargets(id,sway);
            FinishHandFrame(id);
        }
        void PoseHandTargets(int id,float sway)
        {
            FitGlove(id);
            if(secondStone&&id!=Supplies.Stone)secondStone.gameObject.SetActive(false);
            if(swingLength>0 && Time.time-swingBegan>=swingLength) swingLength=0;
            if(RangedCatalog.TryGet(id,out var ranged)&&PoseRangedItem(id,ranged,sway))return;
            if(id<0 && (swingLength<=0 || animatedItem<0) && leadRoot!=null)
            {
                float phase=swingLength>0 ? Mathf.Clamp01((Time.time-swingBegan)/swingLength) : -1;
                PoseGuard(phase,sway);
                return;
            }
            var grip=GripFor(id);
            if(leadRoot!=null && leadRoot.gameObject.activeSelf!=grip.Paired) leadRoot.gameObject.SetActive(grip.Paired);
            Vector3 offset=Vector3.zero,turns=Vector3.zero;
            Vector3 basePosition=grip.arm; float thumbPress=0, combatPhase=-1;
            if(swingLength>0)
            {
                float phase=Mathf.Clamp01((Time.time-swingBegan)/swingLength);
                if(Supplies.Knife(animatedItem)){
                    combatPhase=phase;
                    float wind=HandEase(0,.23f,phase)*(1-HandEase(.23f,HeldImpactPhase,phase));
                    float jab=HandEase(.23f,HeldImpactPhase,phase)*(1-HandEase(.61f,1,phase));
                    // Presentation only; impact phase and gameplay stay unchanged.
                    // Overshooting the visible hand pulled the sleeve across the screen
                    // and forced the mirrored IK shoulder to float.
                    offset=Hv(.035f,-.02f,-.082f)*wind+Hv(-.112f,.070f,.115f)*jab;
                    turns=Hv(-9,6,6)*wind+Hv(30,14,-4)*jab;
                }
                else if(animatedItem==Supplies.Hatchet){
                    combatPhase=phase;SwingFrame(phase,out offset,out turns);
                }
                else if(Supplies.Placeable(animatedItem)){
                    float set=HandEase(0,HeldUsePhase,phase)*(1-HandEase(HeldUsePhase,1,phase));
                    offset=Hv(0,-.132f,.18f)*set;turns=Hv(14,0,0)*set;
                }
                else if(animatedItem==Supplies.Stone && lightingStroke){
                    float strike=HandEase(.25f,HeldUsePhase,phase)*(1-HandEase(.60f,.96f,phase));
                    float lift=HandEase(0,.25f,phase)*(1-HandEase(.25f,HeldUsePhase,phase));
                    offset=Hv(.073f,.091f,-.043f)*lift+Hv(-.048f,-.028f,.059f)*strike;
                    turns=Hv(-18,10,19)*lift+Hv(13,-6,-14)*strike;
                }
                else if(animatedItem>=0 && animatedItem<UseGestures.Length)
                {
                    UseFrame(animatedItem,phase,out offset,out turns);
                    // The last ration/dressing may be consumed mid-clip. Continue returning
                    // the now-empty hand rather than reinterpreting that clip as a punch.
                    basePosition=Vector3.Lerp(GripFor(animatedItem).arm,grip.arm,HandEase(HeldUsePhase,1,phase));
                    if(animatedItem==Supplies.Flashlight)
                        thumbPress=HandEase(.32f,HeldUsePhase,phase)*(1-HandEase(.59f,.86f,phase));
                }
                else if(animatedItem==Supplies.CookedMeat || animatedItem==Supplies.Roast || animatedItem==Supplies.Berries || Supplies.IsMushroom(animatedItem))
                    UseFrame(5,phase,out offset,out turns);
            }
            float arc=Mathf.Cos(handStepPhase)*handStepBlend;
            viewArms.localRotation=Quaternion.Euler(turns+Hv(sway*130,-arc*.85f,-arc*2.7f));
            viewArms.localPosition=basePosition+offset+Hv(arc*.010f,sway*.75f,-arc*.008f);
            PoseWholeArm(id,combatPhase,thumbPress);
            if(grip.Paired && leadRoot!=null) SupportItem(grip);
            bool lighting=id==Supplies.Stone && lightingStroke && swingLength>0;
            if(lighting && leadPalm!=null){
                if(!secondStone){
                    secondStone=IndustrialArt.Group(leadPalm,"Кремень",Hv(0,-.042f,.078f));
                    GatheringArt.MakeStone(art,secondStone);
                    secondStone.localScale=Vector3.one*.38f;
                    ViewLayer(secondStone);
                }
                leadRoot.localPosition-=offset*.82f;
            }
            if(secondStone)secondStone.gameObject.SetActive(lighting);
        }

        void KeepMuzzleInView(Transform muzzle)
        {
            var ray=muzzle.position-eye.transform.position;
            float distance=ray.magnitude;
            if(distance<.001f)return;
            if(Physics.SphereCast(eye.transform.position,.045f,ray/distance,out var hit,distance,
                1<<8,QueryTriggerInteraction.Ignore))
                armSpace.localScale*=Mathf.Clamp((hit.distance-.01f)/distance,.08f,1f);
        }
    }
}
