using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        void LaunchDrop(DroppedItemRecord drop,bool merge)
        {
            if(!dropViews.TryGetValue(drop.id,out var use)||!use)return;
            var root=use.transform.parent;
            if(merge){
                // The existing stack already owns both the stock and the pickup trigger.
                Spatial("thud",root.position,.2f,7);
                return;
            }
            var box=root.GetChild(0).GetComponent<BoxCollider>();
            if(!box)return;
            foreach(var r in box.GetComponentsInChildren<Renderer>()){
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
            }
            var origin=eye.transform.position+pawn.forward*.61f+pawn.right*.09f-Vector3.up*.35f;
            // Do not spawn a wide prop through the pawn, a wall or a low ceiling.
            var half=box.size*.5f;
            var center=root.rotation*box.center;
            if(Physics.CheckBox(origin+center,half,root.rotation,DropFloorMask,QueryTriggerInteraction.Ignore)||
               Physics.Linecast(eye.transform.position,origin,1<<8,QueryTriggerInteraction.Ignore)){
                origin=drop.position+Vector3.up*.42f;
                if(Physics.CheckBox(origin+center,half,root.rotation,DropFloorMask,QueryTriggerInteraction.Ignore))
                    origin=drop.position;
            }
            root.gameObject.AddComponent<DropFlight>().Throw(this,drop,origin,box);
        }
    }

    // One compound body carries both the pickup trigger and the item's existing solid.
    // The last supported location remains safe to save even if streaming interrupts flight.
    internal sealed class DropFlight : MonoBehaviour
    {
        static PhysicsMaterial grip;
        Rigidbody body;
        SectorGame game;
        DroppedItemRecord record;
        bool sounded;
        float unsupported;

        internal static Quaternion FloorPose(DroppedItemRecord item)
        {
            var yaw=Quaternion.Euler(0,item.yaw,0);
            if(Physics.Raycast(item.position+Vector3.up*.09f,Vector3.down,out var hit,.19f,
                (1<<0)|(1<<8),QueryTriggerInteraction.Ignore)&&hit.normal.y>=.81f&&
                !(hit.collider is CharacterController)&&!hit.rigidbody)
                return Quaternion.FromToRotation(Vector3.up,hit.normal)*yaw;
            return yaw;
        }

        internal void Throw(SectorGame owner,DroppedItemRecord item,Vector3 start,BoxCollider solid)
        {
            game=owner;record=item;
            if(!grip)grip=new PhysicsMaterial("Sector 17 • floor items"){
                dynamicFriction=.72f,staticFriction=.88f,bounciness=.025f,
                frictionCombine=PhysicsMaterialCombine.Maximum,hideFlags=HideFlags.HideAndDontSave};
            solid.sharedMaterial=grip;
            transform.position=start;
            body=gameObject.AddComponent<Rigidbody>();
            SyncStackMass();
            body.constraints=RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.linearDamping=.16f;
            body.useGravity=true;
            var delta=item.position-start;
            float lift=delta.y<-.1f?.46f:0;
            float duration=(lift+Mathf.Sqrt(lift*lift+2*Mathf.Abs(Physics.gravity.y)*Mathf.Max(.01f,-delta.y)))/
                Mathf.Max(.01f,Mathf.Abs(Physics.gravity.y));
            body.linearVelocity=Vector3.ProjectOnPlane(delta,Vector3.up)/duration+Vector3.up*lift;
        }

        internal void SyncStackMass()
        {
            if(!body||record==null||record.count<=0)return;
            float size=DropItemArt.TargetExtent(record.item);
            float unit=record.item==Supplies.Stone?1.1f:record.item==Supplies.Wood?.85f:
                record.item==Supplies.Hatchet?1.3f:Mathf.Clamp(4*size*size,.09f,2.4f);
            float mass=Mathf.Min(6f,unit*Mathf.Sqrt(record.count));
            if(Mathf.Approximately(body.mass,mass))return;
            bool resting=body.IsSleeping();
            body.mass=mass;
            if(resting)body.Sleep();
        }

        void OnCollisionEnter(Collision hit)=>Support(hit);
        void OnCollisionStay(Collision hit)=>Support(hit);
        void Support(Collision hit)
        {
            if(hit.rigidbody||hit.collider is CharacterController)return;
            for(int i=0;i<hit.contactCount;i++){
                var normal=hit.GetContact(i).normal;
                if(normal.y<.81f)continue;
                unsupported=0;
                if(!sounded){
                    sounded=true;
                    game.Spatial("thud",body.position,Mathf.Lerp(.16f,.38f,Mathf.Clamp01(body.mass/3f)),7);
                    body.linearDamping=3.5f;
                    // Keep CCD through subsequent contacts, including a bounce off an edge.
                }
                record.position=body.position;
                if(body.linearVelocity.sqrMagnitude<.0016f&&hit.relativeVelocity.sqrMagnitude<.01f)body.Sleep();
                return;
            }
        }

        void FixedUpdate()
        {
            if(body.IsSleeping())return;
            unsupported+=Time.fixedDeltaTime;
            if(unsupported<2.5f&&body.position.y>record.position.y-3f)return;
            // Missing streamed floor or a fall out of the playable area.
            body.linearVelocity=Vector3.zero;
            body.position=record.position;
            body.Sleep();
        }
    }
}
