using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Furniture and fire rings require outdoor terrain. Portable instruments also accept flat floors.
    internal sealed class BenchGround : MonoBehaviour {}

    internal sealed partial class SectorGame
    {
        GameObject benchGhost;
        Renderer[] previewParts;
        int previewKit=int.MinValue;
        int PlacementKit=>Supplies.Placeable(HeldSupply)?HeldSupply:blueprint>=-1?-2:-3;
        int benchTurns;
        readonly Collider[] benchObstacles=new Collider[32];
        const int BenchMask=Physics.DefaultRaycastLayers & ~(1<<11);
        const float BenchHalfWidth=.59f, BenchHalfDepth=.36f;

        bool WorkbenchSite(out Vector3 place,out Quaternion facing)
            =>PlacementSite(PlacementKit,out place,out facing);

        bool HearthOnRoad(int kit,Vector3 position)
        {
            if((kit!=Supplies.Campfire&&kit!=Supplies.Stove)||world?.Sketch==null)return false;
            var point=new Vector2(position.x,position.z);
            // Signed distances are positive on the carriageway. Account for the
            // entire ring / rotated stove, without excluding whole urban plazas.
            float radius=kit==Supplies.Campfire?.55f:Mathf.Sqrt(2)*.36f;
            if(world.Sketch.Road(point)>=-radius)return true;
            var plan=world.UrbanPlan;
            if(plan==null)return false;
            plan.Paving(point,out float asphalt,out _);
            return asphalt>=-radius;
        }

        bool PlacementSite(int kit,out Vector3 place,out Quaternion facing)
        {
            bool instrument=kit==-2;
            bool Support(Collider c)
            {
                if(c.TryGetComponent<BenchGround>(out _))return true;
                if(!instrument || c.attachedRigidbody || c is CharacterController || c.GetComponentInParent<SketchDriveCar>())return false;
                var size=c.bounds.size;
                return size.x>=1.15f && size.z>=1.15f && size.y<=.65f;
            }
            float width=kit==Supplies.Campfire?.55f:kit==Supplies.Stove?.36f:BenchHalfWidth;
            float depth=kit==Supplies.Campfire?.55f:kit==-2?.48f:BenchHalfDepth;
            float height=kit==Supplies.Campfire?.82f:kit==Supplies.Stove?1.01f:1.66f;
            float down=eye.transform.forward.y;
            float distance=instrument?2.25f:down<-.14f ? Mathf.Clamp((eye.transform.position.y-pawn.position.y)*Mathf.Sqrt(Mathf.Max(0,1-down*down))/-down,1.35f,3.0f) : 2.6f;
            place=pawn.position+pawn.forward*distance;
            facing=Quaternion.Euler(0,pawn.eulerAngles.y+(instrument?0:90*benchTurns),0);
            if(Indoor || !Physics.Raycast(place+Vector3.up*1.6f,Vector3.down,out var center,3.4f,BenchMask,QueryTriggerInteraction.Ignore))return false;
            place=center.point;
            if(HearthOnRoad(kit,place))return false;
            if(world.Sketch!=null && world.Sketch.Water(new Vector2(place.x,place.z))>-.45f)return false;
            if(center.normal.y<.955f || !Support(center.collider)) return false;
            // Each foot must meet the real mesh; reject ledges and differential height, not just steep normals.
            float high=place.y,low=place.y;
            for(int i=0;i<4;i++)
            {
                var off=facing*new Vector3((i%2==0?-1:1)*width,0,(i<2?-1:1)*depth);
                if(world.Sketch!=null && world.Sketch.Water(new Vector2(place.x+off.x,place.z+off.z))>-.45f)return false;
                if(!Physics.Raycast(place+off+Vector3.up*.45f,Vector3.down,out var foot,.9f,BenchMask,QueryTriggerInteraction.Ignore)
                    || !Support(foot.collider) || foot.normal.y<.955f)return false;
                high=Mathf.Max(high,foot.point.y);low=Mathf.Min(low,foot.point.y);
            }
            if(high-low>.15f)return false;
            place.y=low+.015f;
            var sight=instrument?pawn.position+Vector3.up*(crouched?.96f:1.58f):eye.transform.position;
            if(Physics.Linecast(sight,place+Vector3.up*.88f,BenchMask,QueryTriggerInteraction.Ignore))return false;
            int n=Physics.OverlapBoxNonAlloc(place+Vector3.up*(height*.5f+.03f),new Vector3(width,height*.5f,depth),benchObstacles,facing,BenchMask,QueryTriggerInteraction.Collide);
            if(n>=benchObstacles.Length)return false;
            for(int i=0;i<n;i++)if(benchObstacles[i]!=center.collider && !benchObstacles[i].GetComponent<BenchGround>())return false;
            return true;
        }

        // Folded blueprint book: the actual model is reserved for the world and inventory icon.
        void CreateBenchPlan(Transform parent)
        {
            Material blue=art.Paint("#3C6774",.46f), ink=art.Paint("#C2CCBB",.22f);
            Material paper=art.Paint("#B5AD8E",.66f), band=art.Paint("#6B5037",.60f);
            art.Box(parent,"Сложенный чертёж",Vector3.zero,new Vector3(.86f,.047f,.43f),paper);
            art.Box(parent,"Синяя копия",new Vector3(0,.027f,0),new Vector3(.87f,.010f,.43f),blue);
            void Rule(float x,float z,float w,float d) =>
                art.Box(parent,"Линия чертежа",new Vector3(x,.036f,z),new Vector3(w,.003f,d),ink);
            Rule(-.19f,0,.011f,.28f);Rule(.13f,0,.011f,.28f);
            Rule(-.03f,-.115f,.37f,.012f);Rule(-.03f,-.02f,.35f,.012f);Rule(-.03f,.105f,.35f,.012f);
            Rule(.241f,.036f,.011f,.18f);Rule(.243f,.141f,.077f,.009f);Rule(.243f,-.07f,.077f,.009f);
            art.Box(parent,"Кожаная лента",new Vector3(-.292f,0,0),new Vector3(.036f,.07f,.445f),band);
            art.Box(parent,"Пломба",new Vector3(-.29f,.04f,-.048f),new Vector3(.065f,.02f,.08f),art.Paint("#B88E55"));
        }

        void HideWorkbenchPreview() { if(benchGhost!=null && benchGhost.activeSelf) benchGhost.SetActive(false); }

        void UpdateWorkbenchPreview()
        {
            int kit=PlacementKit;
            if(Indoor || Frozen || kit==-3){HideWorkbenchPreview();return;}
            bool ok=WorkbenchSite(out var place,out var facing);
            int model=kit==-2?(blueprint<0?-2:-1):kit;
            if(benchGhost==null || previewKit!=model)
            {
                if(benchGhost!=null){benchGhost.SetActive(false);Destroy(benchGhost);}
                previewKit=model;
                benchGhost=IndustrialArt.Group(transform,"Место установки",Vector3.zero).gameObject;
                var t=benchGhost.transform;
                if(kit==Supplies.Workbench)WorkbenchArt.Build(t);
                else if(kit==-2)SurvivalArt.Instrument(art,t,blueprint<0,false);
                else SurvivalArt.Item(art,t,kit);
                foreach(var c in t.GetComponentsInChildren<Collider>()){c.enabled=false;Destroy(c);}
                previewParts=t.GetComponentsInChildren<Renderer>();
                foreach(var part in previewParts){
                    part.shadowCastingMode=ShadowCastingMode.Off;
                    part.receiveShadows=false;
                }
            }
            benchGhost.transform.SetPositionAndRotation(place,facing);
            var tint=ok?art.Paint("#477B63",.36f,.09f):art.Paint("#9E4435",.36f,.12f);
            foreach(var part in previewParts)part.sharedMaterial=tint;
            benchGhost.SetActive(true);
        }

        bool PlaceWorkbench()
        {
            if(HeldSupply!=Supplies.Workbench || Frozen)return false;
            if(!WorkbenchSite(out var position,out var rotation)){
                Notice(Indoor?"Верстак ставится снаружи, в Зоне":"Нет места: нужна ровная свободная площадка");return false;
            }
            var device=new FieldDevice {workbench=true,position=position,yaw=rotation.eulerAngles.y};
            world.Register(device); state.devices.Add(device);
            // Creative makes the recipe free; each placed unit still consumes the held kit.
            state.pack[Supplies.Workbench]--;SyncPackSlots();RefreshHeldItem();HideWorkbenchPreview();
            Sound("wood-set",.45f);Notice($"Верстак {GameKeys.Label(KeyCode.I)} установлен · {GameKeys.Label(KeyCode.F)} — открыть");return true;
        }
    }
}
