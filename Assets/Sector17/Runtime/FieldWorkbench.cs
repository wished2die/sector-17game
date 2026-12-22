using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Only zone terrain is a legal foundation. Roofs, pickups and other furniture are never supports.
    internal sealed class BenchGround : MonoBehaviour {}

    internal sealed partial class SectorGame
    {
        GameObject benchGhost;
        Renderer benchPreviewRenderer;
        int benchTurns;
        readonly Collider[] benchObstacles=new Collider[32];
        const int BenchMask=Physics.DefaultRaycastLayers & ~(1<<11);
        const float BenchHalfWidth=.59f, BenchHalfDepth=.36f;

        bool WorkbenchSite(out Vector3 place,out Quaternion facing)
        {
            float down=eye.transform.forward.y;
            float distance=down<-.14f ? Mathf.Clamp((eye.transform.position.y-pawn.position.y)*Mathf.Sqrt(Mathf.Max(0,1-down*down))/-down,1.35f,3.0f) : 2.6f;
            place=pawn.position+pawn.forward*distance;
            facing=Quaternion.Euler(0,pawn.eulerAngles.y+90*benchTurns,0);
            if(Indoor || !Physics.Raycast(place+Vector3.up*1.6f,Vector3.down,out var center,3.4f,BenchMask,QueryTriggerInteraction.Ignore))return false;
            place=center.point;
            if(world.Sketch!=null && world.Sketch.Water(new Vector2(place.x,place.z))>-.45f)return false;
            if(center.normal.y<.955f || center.collider.GetComponent<BenchGround>()==null) return false;
            // Each foot must meet the real mesh; reject ledges and differential height, not just steep normals.
            float high=place.y,low=place.y;
            for(int i=0;i<4;i++)
            {
                var off=facing*new Vector3((i%2==0?-1:1)*BenchHalfWidth,0,(i<2?-1:1)*BenchHalfDepth);
                if(world.Sketch!=null && world.Sketch.Water(new Vector2(place.x+off.x,place.z+off.z))>-.45f)return false;
                if(!Physics.Raycast(place+off+Vector3.up*.45f,Vector3.down,out var foot,.9f,BenchMask,QueryTriggerInteraction.Ignore)
                    || foot.collider.GetComponent<BenchGround>()==null || foot.normal.y<.955f)return false;
                high=Mathf.Max(high,foot.point.y);low=Mathf.Min(low,foot.point.y);
            }
            if(high-low>.15f)return false;
            place.y=low+.015f;
            if(Physics.Linecast(eye.transform.position,place+Vector3.up*.88f,BenchMask,QueryTriggerInteraction.Ignore))return false;
            int n=Physics.OverlapBoxNonAlloc(place+Vector3.up*.845f,new Vector3(BenchHalfWidth,.815f,BenchHalfDepth),benchObstacles,facing,BenchMask,QueryTriggerInteraction.Collide);
            if(n>=benchObstacles.Length)return false;
            for(int i=0;i<n;i++)if(benchObstacles[i].GetComponent<BenchGround>()==null)return false;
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
            if(Indoor || Frozen || HeldSupply!=Supplies.Workbench){HideWorkbenchPreview();return;}
            bool ok=WorkbenchSite(out var place,out var facing);
            if(benchGhost==null)
            {
                benchGhost=WorkbenchArt.Build(transform); benchGhost.name="Предпросмотр верстака";
                benchPreviewRenderer=benchGhost.GetComponentInChildren<Renderer>();
                benchPreviewRenderer.shadowCastingMode=ShadowCastingMode.Off;benchPreviewRenderer.receiveShadows=false;
            }
            benchGhost.transform.SetPositionAndRotation(place,facing);
            benchPreviewRenderer.sharedMaterial=ok?art.Paint("#477B63",.36f,.09f):art.Paint("#9E4435",.36f,.12f);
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
            Sound("relay",.45f);Notice("Верстак I установлен · E — открыть");return true;
        }
    }
}
