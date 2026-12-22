using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    // Trigger-only pickup support for fallen visual characters. It is not a movement obstacle.
    internal sealed class ArrowRestTarget : MonoBehaviour {}

    internal sealed partial class Creature
    {
        internal Transform ArrowAnchor => shell;
        ArrowRestTarget restTarget;

        void MakeArrowRestTarget()
        {
            if(restTarget!=null)return;
            var t=IndustrialArt.Group(shell,"Контур лежащего персонажа",Vector3.zero);
            t.gameObject.layer=2;
            var capsule=t.gameObject.AddComponent<CapsuleCollider>();
            capsule.isTrigger=true;
            capsule.direction=1;
            capsule.radius=Mathf.Clamp(height*.18f,.12f,.32f);
            capsule.height=height;
            capsule.center=Vector3.up*(height*.49f);
            restTarget=t.gameObject.AddComponent<ArrowRestTarget>();
        }

        void FallenArrowSurface(bool retainActor)
        {
            body.enabled=false;
            shell.gameObject.SetActive(true);
            shell.localPosition=Vector3.up*Mathf.Min(.22f,height*.14f);
            shell.localRotation=Quaternion.Euler(90,0,0);
            MakeArrowRestTarget();
            if(retainActor)return;
            // Do not keep a defeated NPC in AI, clear-room, or spawn-limit bookkeeping.
            shell.SetParent(transform.parent,true);
            shell.name="Останки · "+Code;
            Object.Destroy(shell.gameObject,25f);
        }
    }

    internal sealed partial class SectorGame
    {
        readonly Transform[] arrowFlightViews=new Transform[12];
        readonly bool[] flightVisualBolts=new bool[12];
        readonly RaycastHit[] arrowBodyHits=new RaycastHit[20];
        static bool ArrowKind(RangedFamily f)=>f==RangedFamily.Bow || f==RangedFamily.Crossbow;
        const int LooseArrowAmmo=RangedCatalog.FirstAmmo+(int)RangedAmmo.Arrow;
        static float ShaftLength(bool bolt)=>bolt?.45f:.70f;

        // A shared-asset silhouette in screen/game units; the front of the model is local +Z.
        void BuildArrowVisual(Transform root,bool bolt)
        {
            float l=ShaftLength(bolt);
            var shaft=art.Paint("#AD8550",.53f,0,Stock.Timber);
            var feather=art.Paint(bolt?"#C9974D":"#D7C583",.43f,.12f,Stock.Canvas);
            var stripe=art.Paint("#9B4231",.62f,0,Stock.Canvas);
            art.Pipe(root,new Vector3(0,0,-l),new Vector3(0,0,-.045f),.027f,shaft);
            var head=art.Cone(root,new Vector3(0,0,-.026f),new Vector3(.048f,.09f,.048f),art.Metal);
            head.localRotation=Quaternion.Euler(90,0,0);
            for(int i=0;i<3;i++){
                var vane=IndustrialArt.Group(root,"Перо",new Vector3(0,0,-l*.83f));
                vane.localRotation=Quaternion.Euler(0,0,i*120+15);
                var leaf=art.Facet(vane,"Метка стрелы",new Vector3(0,.026f,0),new Vector3(.012f,.16f,.061f),feather);
                leaf.transform.localRotation=Quaternion.Euler(70,0,0);
            }
            art.Pipe(root,new Vector3(0,0,-l+.015f),new Vector3(0,0,-l+.06f),.035f,stripe);
        }

        void SetArrowFlightView(int index,Vector3 tip,Vector3 forward,bool bolt)
        {
            var t=arrowFlightViews[index];
            if(t && flightVisualBolts[index]!=bolt){t.gameObject.SetActive(false);Object.Destroy(t.gameObject);t=null;}
            if(!t){
                t=IndustrialArt.Group(generated,bolt?"Летящий болт":"Летящая стрела",Vector3.zero);
                BuildArrowVisual(t,bolt);arrowFlightViews[index]=t;flightVisualBolts[index]=bolt;
            }
            t.SetPositionAndRotation(tip,Quaternion.LookRotation(forward));
            if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
        }
        void HideArrowFlight(int index){var t=arrowFlightViews[index];if(t && t.gameObject.activeSelf)t.gameObject.SetActive(false);}
        readonly RaycastHit[] arrowFocusHits=new RaycastHit[24];
        Interaction ArrowFocusBehindPrompt(Ray sight)
        {
            // A large tree-use trigger must not hide an exposed arrow shaft. Solid walls still
            // block pickup and normal E interactions use the regular non-drop ray.
            int n=Physics.RaycastNonAlloc(sight,arrowFocusHits,3.55f,1<<HoldLayer,QueryTriggerInteraction.Collide);
            if(n==arrowFocusHits.Length)return null;
            float best=3.55f;Interaction pick=null;
            for(int i=0;i<n;i++){
                var h=arrowFocusHits[i];if(h.distance>best)continue;
                var a=h.collider.GetComponent<Interaction>();
                if(a!=null && a.Kind==ActionKind.DroppedItem && a.Item=="embedded_arrow" && DropInLineOfSight(a)){
                    best=h.distance;pick=a;
                }
            }
            return pick;
        }

        int ReservedArrowDrops(){
            int n=0;foreach(var f in flyingRounds)if(f.Remaining>0 && f.Room==Encounter && ArrowKind(f.Kind))n++;return n;
        }

        bool ArrowContact(Vector3 origin,Vector3 unit,float range,out RaycastHit hit)
        {
            bool found=RangedRay(origin,unit,range,out hit) && hit.distance<=range;
            float closest=found?hit.distance:range;
            int n=Physics.RaycastNonAlloc(origin,unit,arrowBodyHits,closest,1<<2,QueryTriggerInteraction.Collide);
            var hits=n==arrowBodyHits.Length?Physics.RaycastAll(origin,unit,closest,1<<2,QueryTriggerInteraction.Collide):arrowBodyHits;
            if(hits!=arrowBodyHits)n=hits.Length;
            for(int i=0;i<n;i++){
                var h=hits[i];if(h.distance>closest || !h.collider.GetComponent<ArrowRestTarget>())continue;
                hit=h;closest=h.distance;found=true;
            }
            return found;
        }

        void EmbedArrow(Vector3 at,Vector3 direction,Collider collider,bool bolt)
        {
            string area=DropAreaKey;
            if(area==null || state==null)return;
            if(state.droppedItems==null)state.droppedItems=new System.Collections.Generic.List<DroppedItemRecord>();
            if(state.droppedItems.Count>=MaximumDroppedRecords)return;
            var npc=collider?collider.GetComponentInParent<Creature>():null;
            var corpse=collider?collider.GetComponent<ArrowRestTarget>():null;
            var anchor=npc?npc.ArrowAnchor:corpse?corpse.transform.parent:collider?collider.transform:null;
            Vector3 axis=direction.normalized;
            var r=new DroppedItemRecord{id=Guid.NewGuid().ToString("N"),area=area,item=LooseArrowAmmo,count=1,
                position=at,stuckArrow=true,arrowForward=axis,arrowBolt=bolt,arrowMobile=npc || corpse ||
                    (collider && collider.GetComponent<WildlifeHitbox>()) ||
                    (anchor && (anchor.GetComponentInParent<SketchDriveCar>() || anchor.GetComponentInParent<SketchRailTraffic>()))};
            if(anchor)BindArrow(r,anchor);
            state.droppedItems.Add(r);
            RefreshDroppedItems(true);
        }

        static void BindArrow(DroppedItemRecord r,Transform anchor)
        {
            r.arrowHost=anchor;r.arrowLocalTip=anchor.InverseTransformPoint(r.position);
            r.arrowLocalAxis=anchor.InverseTransformDirection(r.arrowForward);
        }

        void AdvanceArrowAttachments(bool streamingPass)
        {
            if(state?.droppedItems==null)return;
            string area=DropAreaKey;
            foreach(var r in state.droppedItems){
                if(r==null || !r.stuckArrow || r.area!=area)continue;
                if(r.arrowHost && r.arrowHost.gameObject.activeInHierarchy){
                    r.position=r.arrowHost.TransformPoint(r.arrowLocalTip);
                    r.arrowForward=r.arrowHost.TransformDirection(r.arrowLocalAxis).normalized;
                }else if(streamingPass && (r.position-PlayerPosition).sqrMagnitude<68*68 &&
                    (Indoor || world.DropChunkPresent(r.position))){
                    r.arrowHost=null;
                    // Re-identify deterministic scenery after streaming. Dynamic actors may no longer
                    // exist after a checkpoint: retain the one pickup and settle it on the local floor.
                    if(!r.arrowSettled && !r.arrowMobile && RangedRay(r.position-r.arrowForward*.25f,r.arrowForward,.56f,out var support) &&
                        !support.collider.GetComponentInParent<Creature>()){
                        BindArrow(r,support.collider.transform);
                    }else if(Physics.Raycast(r.position+Vector3.up*.15f,Vector3.down,out var floor,180f,DropFloorMask,QueryTriggerInteraction.Ignore)
                          && !floor.collider.GetComponentInParent<Creature>()){
                        var flat=Vector3.ProjectOnPlane(r.arrowForward,floor.normal);
                        r.arrowForward=flat.sqrMagnitude>.005f?flat.normalized:Vector3.Cross(floor.normal,Vector3.right).normalized;
                        if(r.arrowForward.sqrMagnitude<.01f)r.arrowForward=Vector3.forward;
                        r.position=floor.point+floor.normal*.045f;r.arrowSettled=true;
                        BindArrow(r,floor.collider.transform);
                    }
                }
                if(dropViews.TryGetValue(r.id,out var use) && use)
                    use.transform.parent.SetPositionAndRotation(r.position,Quaternion.LookRotation(r.arrowForward));
            }
        }
    }
}
