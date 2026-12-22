using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        void LaunchDrop(DroppedItemRecord drop,bool merge)
        {
            if(!dropViews.TryGetValue(drop.id,out var use) || !use)return;
            var floor=use.transform.parent;
            var body=merge?DropItemArt.Build(art,floor,drop.item):floor.GetChild(0);
            if(!body)return;
            // Keep the save position and pickup attached to the validated floor.
            // A merging stack gets its own short-lived visual, never extra stock.
            var visual=body.GetChild(0);
            if(merge)foreach(var c in body.GetComponentsInChildren<Collider>())c.enabled=false;
            foreach(var r in visual.GetComponentsInChildren<Renderer>()){
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
            }
            var origin=eye.transform.position+pawn.forward*.35f+pawn.right*.115f-Vector3.up*.27f;
            if(Physics.Linecast(origin,drop.position+Vector3.up*.13f,1<<8,QueryTriggerInteraction.Ignore))
                origin=Vector3.Lerp(eye.transform.position,drop.position,.25f);
            var flight=body.gameObject.AddComponent<DropFlight>();
            flight.Throw(this,visual,origin,merge);
        }
    }

    internal sealed class DropFlight : MonoBehaviour
    {
        Transform shape;
        SectorGame game;
        Vector3 start,rest;
        Quaternion orientation;
        float age,duration;
        bool merged,landed;
        internal void Throw(SectorGame owner,Transform model,Vector3 origin,bool stack)
        {
            game=owner;shape=model;merged=stack;
            start=origin;rest=shape.position;orientation=shape.rotation;
            float height=Mathf.Max(.08f,start.y-rest.y);
            duration=(.75f+Mathf.Sqrt(.5625f+19.62f*height))/9.81f;
            Move(0);
        }
        void Move(float u)
        {
            var p=Vector3.Lerp(start,rest,u)+Vector3.up*(4.905f*duration*duration*u*(1-u));
            var spin=Quaternion.AngleAxis((u-1)*242,new Vector3(.74f,.26f,.39f).normalized);
            shape.SetPositionAndRotation(p,spin*orientation);
        }
        void Update()
        {
            // The backpack freezes simulation. Animate with the render clock.
            age+=Time.unscaledDeltaTime;
            if(age<duration){Move(age/duration);return;}
            if(!landed){game.Spatial("thud",rest,.27f,7);landed=true;}
            float t=Mathf.Clamp01((age-duration)/.145f);
            float bounce=4*t*(1-t);
            shape.SetPositionAndRotation(rest+Vector3.up*(.026f*bounce),Quaternion.Euler(5*bounce,0,0)*orientation);
            if(t<1)return;
            if(merged)Destroy(gameObject);else Destroy(this);
        }
    }
}
