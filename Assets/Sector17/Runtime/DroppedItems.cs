using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Experimental.Rendering;
using Object=UnityEngine.Object;

namespace Sector17
{
    [Serializable]
    internal sealed class DroppedItemRecord
    {
        public string id,area;
        public int item,count,loaded;
        public NoiseCondition soundCondition;
        public Vector3 position;
        public float yaw;
        // Missing in legacy saves: ordinary floor stack. A stuck arrow is always one paid shot.
        public bool stuckArrow,arrowBolt,arrowMobile,arrowSettled;
        public Vector3 arrowForward;
        [NonSerialized] internal Transform arrowHost;
        [NonSerialized] internal Vector3 arrowLocalTip,arrowLocalAxis;
    }

    // The mask contains only samples which pass the player's real scene depth.
    // The second pass colours the INSIDE edge, never pixels on an occluding wall.
    [Serializable]
    internal sealed class DropFocusPass : CustomPass
    {
        [NonSerialized] internal Camera camera;
        [NonSerialized] internal Transform subject;
        [NonSerialized] internal bool available;
        readonly List<MeshRenderer> parts=new List<MeshRenderer>();
        Transform previous;
        Material material;
        RTHandle mask;
        static readonly int Mask=Shader.PropertyToID("_S17PickupMask");
        static readonly int Ink=Shader.PropertyToID("_S17PickupInk");
        static readonly int Viewport=Shader.PropertyToID("_S17PickupSize");

        protected override void Setup(ScriptableRenderContext context,CommandBuffer cmd)
        {
            var shader=Resources.Load<Shader>("Sector17/DropFocus");
            if(shader&&shader.isSupported)material=CoreUtils.CreateEngineMaterial(shader);
            else Debug.LogWarning("Sector17: pickup outline shader unavailable");
        }

        protected override void Execute(CustomPassContext ctx)
        {
            if(!camera||ctx.hdCamera.camera!=camera||!material)return;
            if(!subject||!subject.gameObject.activeInHierarchy){
                previous=null;parts.Clear();return;
            }
            if(subject!=previous){
                parts.Clear();
                subject.GetComponentsInChildren(true,parts);
                previous=subject;
            }
            if(parts.Count==0)return;
            if(mask==null)mask=RTHandles.Alloc(Vector2.one,GraphicsFormat.R8_UNorm,
                slices:TextureXR.slices,dimension:TextureXR.dimension,filterMode:FilterMode.Point,
                wrapMode:TextureWrapMode.Clamp,name:"Sector17_PickupMask");
            var cmd=ctx.cmd;
            CoreUtils.SetRenderTarget(cmd,mask,ctx.cameraDepthBuffer,ClearFlag.Color,Color.clear);
            foreach(var part in parts){
                if(!part||!part.enabled||part.forceRenderingOff||!part.gameObject.activeInHierarchy||
                    (camera.cullingMask&(1<<part.gameObject.layer))==0||
                    !part.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                int count=filter.sharedMesh.subMeshCount;
                for(int i=0;i<count;i++)cmd.DrawRenderer(part,material,i,0);
            }
            CoreUtils.SetRenderTarget(cmd,ctx.cameraColorBuffer,ctx.cameraDepthBuffer);
            int w=ctx.hdCamera.actualWidth,h=ctx.hdCamera.actualHeight;
            var props=ctx.propertyBlock;
            props.SetTexture(Mask,mask.rt);
            props.SetVector(Viewport,new Vector4(w,h,Mathf.Clamp(Mathf.RoundToInt(h/550f),1,4),0));
            props.SetColor(Ink,available?new Color(.64f,.95f,.77f,.94f):new Color(1f,.45f,.13f,.94f));
            CoreUtils.DrawFullScreen(cmd,material,props,1);
        }

        protected override void Cleanup()
        {
            mask?.Release();mask=null;
            CoreUtils.Destroy(material);material=null;
            parts.Clear();previous=null;
        }
    }

    internal sealed partial class Interior
    {
        internal string ItemDropArea=>kind+"/"+key;
    }

    internal sealed partial class ZoneWorld
    {
        internal bool DropChunkPresent(Vector3 at)=>chunks.ContainsKey(Coordinate(at));
    }

    internal sealed partial class SectorGame
    {
        internal const int MaximumDroppedRecords=384;
        const float DropMergeDistance=1.28f,DropRefreshSeconds=.24f;
        const int DropFloorMask=(1<<0)|(1<<8);
        readonly Collider[] dropBlockers=new Collider[20];
        readonly Dictionary<string,Interaction> dropViews=new Dictionary<string,Interaction>();
        readonly HashSet<string> dropDesired=new HashSet<string>();
        readonly List<string> dropRemove=new List<string>();
        Transform dropViewRoot,dropViewOwner;
        float nextDropRefresh;
        bool dropKeyHeld;

        internal string DropAreaKey=>!started || world==null || metroRiding?null:Indoor?interior?.ItemDropArea:"";
        bool CanMoveDrops=>!metroRiding && !passengerRiding && !driving && !noclipActive;

        static bool CanStackOnGround(int item)=>!Supplies.Unique(item);
        static int DropStackLimit(int item)=>!CanStackOnGround(item)?1:RangedCatalog.AmmoCapacity(item);

        static bool ValidDropped(DroppedItemRecord d)=>d!=null && !string.IsNullOrEmpty(d.id) && d.area!=null &&
            d.item>=0 && d.item<Supplies.Id.Length && d.count>0 && d.count<=DropStackLimit(d.item) &&
            (!d.stuckArrow || d.item==LooseArrowAmmo && d.count==1 && d.arrowForward.sqrMagnitude>.8f && d.arrowForward.sqrMagnitude<1.2f) &&
            d.position.sqrMagnitude<=400000000f && !float.IsNaN(d.yaw) && !float.IsInfinity(d.yaw);

        internal int DropFromPack(bool belt,int cell,bool wholeStack)
        {
            string area=DropAreaKey;
            if(panel!=Panel.Inventory || state==null)return 0;
            if(area==null || !CanMoveDrops){Notice("Выйдите на неподвижный пол, чтобы выбросить предмет.");return 0;}
            SyncPackSlots();
            var layout=belt?state.packBelt:state.packLayout;
            if(cell<0 || cell>=layout.Length || layout[cell]==0)return 0;
            int item=layout[cell]-1,have=state.pack[item];
            bool stackable=CanStackOnGround(item);
            int amount=wholeStack && stackable?have:1;
            if(have<=0)return 0;
            if(!FindDropSurface(item,out var ground,out float direction)){Notice("Рядом нет места на полу.");return 0;}
            if(state.droppedItems==null)state.droppedItems=new List<DroppedItemRecord>();
            var records=state.droppedItems;
            var merge=new List<(DroppedItemRecord drop,int units)>();
            int left=amount,limit=DropStackLimit(item);
            if(stackable){
                foreach(var d in records){
                    if(!ValidDropped(d) || d.stuckArrow || d.item!=item || d.area!=area || d.loaded!=0 || d.count>=limit ||
                       (d.position-ground).sqrMagnitude>DropMergeDistance*DropMergeDistance)continue;
                    if(Physics.Linecast(ground+Vector3.up*.27f,d.position+Vector3.up*.27f,DropFloorMask,QueryTriggerInteraction.Ignore))continue;
                    int units=Math.Min(left,limit-d.count);
                    if(units<=0)continue;
                    merge.Add((d,units));left-=units;
                    if(left==0)break;
                }
            }
            if(left>0 && (records.Count+ReservedArrowDrops()>=MaximumDroppedRecords || left>limit)){
                Notice("Лимит предметов на полу. Подберите или объедините соседние стопки.");return 0;
            }

            // Allocate any new descriptor before touching inventory or changing a pile.
            DroppedItemRecord fresh=left>0?new DroppedItemRecord{
                id=Guid.NewGuid().ToString("N"),area=area,item=item,count=left,loaded=LoadedRanged(item),
                position=ground,yaw=direction
            }:null;
            if(fresh!=null){if(NoiseProps.Kind(item)!=0)fresh.soundCondition=TakeCondition(item);records.Add(fresh);}
            // A single Q can fill several existing piles AND create a remainder.
            foreach(var pair in merge){
                pair.drop.count+=pair.units;
                if(dropViews.TryGetValue(pair.drop.id,out var view)&&view&&
                    view.transform.parent.TryGetComponent<DropFlight>(out var flight))flight.SyncStackMass();
            }
            if(RangedCatalog.IsWeapon(item))SetLoadedRanged(item,0);
            state.pack[item]-=amount;
            if(state.pack[item]==0)layout[cell]=0;
            detailId=-1;
            SyncPackSlots();
            RefreshHeldItem();
            RefreshDroppedItems(true);
            LaunchDrop(fresh??merge[0].drop,fresh==null);
            Notice("На полу · "+Supplies.Name[item]+" ×"+amount);
            Sound("page",.30f);
            return amount;
        }

        bool FindDropSurface(int item,out Vector3 ground,out float direction)
        {
            ground=default;direction=yaw;
            Vector3 foot=PlayerPosition;
            Quaternion angle=Quaternion.Euler(0,yaw,0);
            Vector3 forward=angle*Vector3.forward,right=angle*Vector3.right;
            float radius=Mathf.Clamp(DropItemArt.TargetExtent(item)*.52f,.16f,.38f);
            foreach(var offset in DropOffsets)
            {
                var point=foot+forward*offset.y+right*offset.x;
                if(!Physics.Raycast(point+Vector3.up*1.04f,Vector3.down,out var hit,1.93f,DropFloorMask,QueryTriggerInteraction.Ignore))continue;
                if(hit.collider.gameObject.layer==0 && hit.collider.GetComponent<BenchGround>()==null)continue;
                if(hit.normal.y<.81f || hit.point.y-foot.y>.36f || foot.y-hit.point.y>.82f)continue;
                if(hit.collider is CharacterController || hit.collider.GetComponentInParent<Creature>()!=null ||
                   hit.collider.GetComponentInParent<SketchDriveCar>()!=null || hit.collider.GetComponentInParent<SketchRailTraffic>()!=null)continue;
                if(!Indoor && world.Sketch!=null && world.Sketch.Water(FlatPoint(hit.point))>0 && hit.point.y<=SketchRegion.WaterLevel+.09f)continue;
                var rest=hit.point+Vector3.up*.026f;
                int n=Physics.OverlapBoxNonAlloc(rest+Vector3.up*.19f,new Vector3(radius,.104f,radius),dropBlockers,angle,DropFloorMask,QueryTriggerInteraction.Ignore);
                if(n==dropBlockers.Length)continue;
                bool blocked=false;
                for(int i=0;i<n;i++){
                    var obstacle=dropBlockers[i];
                    if(obstacle==controller || obstacle.gameObject.layer==0 && obstacle.GetComponent<BenchGround>()!=null)continue;
                    blocked=true;break;
                }
                if(blocked || Physics.Linecast(eye.transform.position,rest+Vector3.up*.23f,out var occluder,DropFloorMask,QueryTriggerInteraction.Ignore) && occluder.collider!=controller)continue;
                ground=rest;return true;
            }
            return false;
        }
        static readonly Vector2[] DropOffsets={new Vector2(0,1.22f),new Vector2(.53f,1.27f),new Vector2(-.53f,1.27f),
            new Vector2(0,.82f),new Vector2(.72f,.87f),new Vector2(-.72f,.87f),new Vector2(0,1.63f)};

        DropFocusPass focusPass;
        Interaction focusedDrop;
        string pickupPrompt;
        bool pickupFits;

        // Only the interaction selected by normal gameplay is eligible. Recheck
        // after movement and streaming, before presenting either HUD or outline.
        void UpdateDropFocus()
        {
            focusedDrop=null;
            pickupPrompt=null;
            if(focusPass!=null)focusPass.subject=null;
            if(!started||Frozen||!CanMoveDrops||!eye||!eye.isActiveAndEnabled||
                !target||target.Kind!=ActionKind.DroppedItem||!target.gameObject.activeInHierarchy||
                string.IsNullOrEmpty(target.Key)||!dropViews.TryGetValue(target.Key,out var registered)||registered!=target||
                (target.transform.position-eye.transform.position).sqrMagnitude>3.59f*3.59f||
                FindInteraction()!=target||!DropInLineOfSight(target))return;
            var area=DropAreaKey;
            if(area==null||state?.droppedItems==null)return;
            foreach(var record in state.droppedItems){
                if(!ValidDropped(record)||record.area!=area||record.id!=target.Key)continue;
                int available=PackAcceptable(record.item);
                pickupFits=available>0;
                focusedDrop=target;
                if(!pickupFits)pickupPrompt=RangedCatalog.IsWeapon(record.item)&&state.pack[record.item]>0?
                    "Уже в рюкзаке · "+Supplies.Name[record.item]:"Нет места · "+Supplies.Name[record.item];
                else if(available<record.count)
                    pickupPrompt=$"Подобрать {Supplies.Name[record.item]} · {available} из {record.count}";
                else pickupPrompt=target.Label;
                if(hudHidden||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)break;
                if(focusPass==null||focusPass.camera!=eye){
                    var volume=eye.gameObject.AddComponent<CustomPassVolume>();
                    volume.targetCamera=eye;
                    volume.injectionPoint=CustomPassInjectionPoint.BeforePostProcess;
                    focusPass=new DropFocusPass{
                        name="Sector 17 | Pickup silhouette",camera=eye,
                        targetColorBuffer=CustomPass.TargetBuffer.Camera,
                        targetDepthBuffer=CustomPass.TargetBuffer.Camera
                    };
                    volume.customPasses.Add(focusPass);
                }
                focusPass.subject=target.transform.parent;
                focusPass.available=pickupFits;
                break;
            }
        }

        internal bool TryPickupDroppedInFocus()
        {
            var aimed=FindInteraction();
            if(aimed==null || aimed.Kind!=ActionKind.DroppedItem || !DropInLineOfSight(aimed))return false;
            TryPickDropped(aimed);
            // Even a full inventory consumes F for this focus, rather than toggling the flashlight.
            return true;
        }

        readonly RaycastHit[] dropSightHits=new RaycastHit[32];
        bool DropInLineOfSight(Interaction pickup)
        {
            if(!pickup || !eye)return false;
            var holder=pickup.transform.parent;
            if(!holder)return false;
            Vector3 from=eye.transform.position,delta=pickup.transform.position-from;
            float distance=delta.magnitude;if(distance<=.0001f)return true;
            int n=Physics.RaycastNonAlloc(from,delta/distance,dropSightHits,distance,DropFloorMask,QueryTriggerInteraction.Ignore);
            if(n>=dropSightHits.Length)return false; // Never assume an omitted hit is clear.
            for(int i=0;i<n;i++){
                var c=dropSightHits[i].collider;
                if(!c || c==controller || c.transform==holder || c.transform.IsChildOf(holder))continue;
                return false; // A wall or another item's collider still blocks the interaction.
            }
            return true;
        }

        internal int TryPickDropped(Interaction pickup)
        {
            string area=DropAreaKey;
            if(pickup==null || pickup.Kind!=ActionKind.DroppedItem || area==null || !CanMoveDrops || Frozen || state?.droppedItems==null ||
               !pickup.gameObject.activeInHierarchy || Vector3.Distance(eye.transform.position,pickup.transform.position)>3.59f)return 0;
            if(!dropViews.TryGetValue(pickup.Key,out var actual) || actual!=pickup)return 0;
            if(!DropInLineOfSight(pickup))return 0;
            var record=state.droppedItems.Find(d=>d!=null && d.id==pickup.Key);
            if(!ValidDropped(record) || record.area!=area)return 0;
            int id=record.item;
            SyncPackSlots();
            int moved=Math.Min(record.count,PackAcceptable(id));
            if(moved<=0){Notice(RangedCatalog.IsWeapon(id) && state.pack[id]>0?"Такой предмет уже есть в рюкзаке.":"В рюкзаке нет места.");return 0;}
            state.pack[id]+=moved;
            if(NoiseProps.Kind(id)!=0)PutCondition(id,record.soundCondition??new NoiseCondition());
            if(RangedCatalog.IsWeapon(id))SetLoadedRanged(id,record.loaded);
            record.count-=moved;
            if(record.count==0)state.droppedItems.Remove(record);
            else if(pickup.transform.parent.TryGetComponent<DropFlight>(out var flight))flight.SyncStackMass();
            SyncPackSlots();
            RefreshHeldItem();
            RefreshDroppedItems(true);
            Notice("Подобрано · "+Supplies.Name[id]+" ×"+moved);
            Sound("page",.32f);
            Sound("thud",.12f);
            return moved;
        }

        internal void RefreshDroppedItems(bool force=false)
        {
            bool streamingPass=force || Time.unscaledTime>=nextDropRefresh;
            AdvanceArrowAttachments(streamingPass);
            if(!streamingPass)return;
            nextDropRefresh=Time.unscaledTime+DropRefreshSeconds;
            if(dropViewOwner!=generated){
                if(dropViewRoot!=null){dropViewRoot.gameObject.SetActive(false);Object.Destroy(dropViewRoot.gameObject);}
                dropViewOwner=generated;dropViewRoot=null;dropViews.Clear();
            }
            dropDesired.Clear();
            string area=DropAreaKey;
            if(area!=null && generated!=null && state?.droppedItems!=null){
                float distance=Indoor?42f:64f;
                foreach(var drop in state.droppedItems){
                    if(!ValidDropped(drop) || area!=drop.area ||
                       (drop.position-PlayerPosition).sqrMagnitude>distance*distance ||
                       (!Indoor && !world.DropChunkPresent(drop.position)) || !dropDesired.Add(drop.id))continue;
                    if(!dropViews.TryGetValue(drop.id,out var use) || use==null){
                        if(dropViewRoot==null)dropViewRoot=IndustrialArt.Group(generated,"Предметы на полу",Vector3.zero);
                        var model=IndustrialArt.Group(dropViewRoot,drop.stuckArrow?(drop.arrowBolt?"Застрявший болт":"Застрявшая стрела"):"На полу · "+Supplies.Name[drop.item],Vector3.zero);
                        model.SetPositionAndRotation(drop.position,drop.stuckArrow?Quaternion.LookRotation(drop.arrowForward):DropFlight.FloorPose(drop));
                        if(drop.stuckArrow)BuildArrowVisual(model,drop.arrowBolt);else DropItemArt.Build(art,model,drop.item);
                        float reach=Mathf.Clamp(DropItemArt.TargetExtent(drop.item)*.54f,.28f,.42f);
                        if(drop.stuckArrow)reach=drop.arrowBolt?.20f:.26f;
                        use=Attach(model,drop.stuckArrow?Vector3.back*(ShaftLength(drop.arrowBolt)*.56f):new Vector3(0,.13f,0),Supplies.Name[drop.item],ActionKind.DroppedItem,drop.id,item:drop.stuckArrow?"embedded_arrow":"");
                        use.GetComponent<SphereCollider>().radius=reach;
                        dropViews[drop.id]=use;
                        if(drop.soundCondition!=null)SetDropNoiseArt(use,drop.soundCondition.wear);
                    }
                    use.Label=drop.stuckArrow?(drop.arrowBolt?"Забрать болт":"Забрать стрелу"):"Подобрать "+Supplies.Name[drop.item]+(CanStackOnGround(drop.item)?" ×"+drop.count:"");
                }
            }
            dropRemove.Clear();
            foreach(var pair in dropViews)if(!dropDesired.Contains(pair.Key))dropRemove.Add(pair.Key);
            foreach(var id in dropRemove){
                var use=dropViews[id];
                if(use!=null){
                    if(target==use)target=null;
                    var dropped=use.transform.parent.gameObject;
                    dropped.SetActive(false);Object.Destroy(dropped);
                }
                dropViews.Remove(id);
            }
            if(force)Physics.SyncTransforms();
        }

        bool RoutePackDropKey(Event e)
        {
            if(e==null || !GameKeys.Matches(KeyCode.Q,e))return false;
            if(e.type==EventType.KeyUp){dropKeyHeld=false;return false;}
            if(panel!=Panel.Inventory || e.type!=EventType.KeyDown)return false;
            bool first=!dropKeyHeld;
            dropKeyHeld=true;
            if(first && dragCell<0){
                int belt=HitPack(e.mousePosition,true);
                int cell=belt>=0?belt:HitPack(e.mousePosition,false);
                if(cell>=0)DropFromPack(belt>=0,cell,e.shift);
            }
            e.Use();return true;
        }
    }
}
