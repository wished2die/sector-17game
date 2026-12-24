using UnityEngine;
namespace Sector17
{
    /// <summary>Ground mesh stores the exact generated dominant terrain paint without querying allocating TerrainData.GetAlphamaps per step.</summary>
    internal sealed class RustTerrainAudioGrid : MonoBehaviour
    {
        byte[] surface;int nx,nz;float size;
        internal static void Register(Transform root,float[,,] paint,float width)
        {
            if(!root||paint==null)return;
            var g=root.GetComponent<RustTerrainAudioGrid>()??root.gameObject.AddComponent<RustTerrainAudioGrid>();
            g.nx=paint.GetLength(1);g.nz=paint.GetLength(0);g.size=width;g.surface=new byte[g.nx*g.nz];
            for(int z=0;z<g.nz;z++)for(int x=0;x<g.nx;x++){
                float green=paint[z,x,0]+(paint.GetLength(2)>3?paint[z,x,3]:0);
                g.surface[z*g.nx+x]=(byte)(green>=paint[z,x,1]&&green>=paint[z,x,2]?1:paint[z,x,2]>paint[z,x,1]?2:0);
            }
        }
        // A 1-byte-per-cell cache for the authored HDRP range terrain. Read alphamaps once at creation, not per contact.
        internal static void RegisterRange(Terrain terrain)
        {
            if(!terrain||!terrain.terrainData)return;
            var t=terrain.terrainData;
            var g=terrain.GetComponent<RustTerrainAudioGrid>()??terrain.gameObject.AddComponent<RustTerrainAudioGrid>();
            if(g.surface!=null)return;
            g.nx=t.alphamapWidth;g.nz=t.alphamapHeight;g.size=t.size.x;g.surface=new byte[g.nx*g.nz];
            var layers=t.terrainLayers;var mapped=new byte[layers.Length];
            for(int i=0;i<layers.Length;i++){
                string name=layers[i]?layers[i].name:string.Empty;
                mapped[i]=(byte)(name.IndexOf("rock",System.StringComparison.OrdinalIgnoreCase)>=0?2:
                    name.IndexOf("grass",System.StringComparison.OrdinalIgnoreCase)>=0?1:0);
            }
            var paint=t.GetAlphamaps(0,0,g.nx,g.nz);
            for(int z=0;z<g.nz;z++)for(int x=0;x<g.nx;x++){
                int best=0;for(int i=1;i<mapped.Length;i++)if(paint[z,x,i]>paint[z,x,best])best=i;
                g.surface[z*g.nx+x]=mapped[best];
            }
        }
        internal RustSurface At(Vector3 world)
        {
            if(surface==null||nx<=0||nz<=0||size<=0)return RustSurface.Dirt;
            Vector3 p=transform.InverseTransformPoint(world);
            int i=Mathf.Clamp(Mathf.FloorToInt(p.x/size*nx),0,nx-1),j=Mathf.Clamp(Mathf.FloorToInt(p.z/size*nz),0,nz-1);
            return surface[j*nx+i]==1?RustSurface.Grass:surface[j*nx+i]==2?RustSurface.Stone:RustSurface.Dirt;
        }
    }
    /// <summary>Resolve surface at actual ground contact, on event only, not in every Update.</summary>
    internal static class RustSurfaceAudio
    {
        internal static bool IsLooseWheelContact(Collider c,Vector3 point)
        {
            if(!c)return false;
            var grid=c.GetComponentInParent<RustTerrainAudioGrid>();
            if(grid){var acoustic=grid.At(point);return acoustic==RustSurface.Dirt||acoustic==RustSurface.Grass;}
            var tag=c.GetComponentInParent<SurfaceMaterialTag>();
            if(tag)return tag.Material==RustSurface.Dirt||tag.Material==RustSurface.Grass;
            // Do not assume unknown collider names (e.g. bare concrete) mean gravel.
            return false;
        }
        internal static RustSurface Resolve(RaycastHit hit,bool water,bool indoor)=>Resolve(hit.collider,hit.point,water,indoor);
        internal static RustSurface Resolve(Collider c,Vector3 point,bool water,bool indoor)
        {
            if(water)return RustSurface.Water;
            if(!c)return indoor?RustSurface.Stone:RustSurface.Dirt;
            var grid=c.GetComponentInParent<RustTerrainAudioGrid>();
            if(grid)return grid.At(point);
            var tag=c.GetComponentInParent<SurfaceMaterialTag>();
            if(tag)return SurfaceMaterialTag.Resolve(c,point);
            // Stock IDs of the game's actual procedural material, not color/name inference.
            var renderer=c.GetComponent<Renderer>();
            var m=renderer?renderer.sharedMaterial:null;
            if(m){var tex=m.HasProperty("_BaseColorMap")?m.GetTexture("_BaseColorMap"):null;
                if(tex&&tex.name.IndexOf("asphalt",System.StringComparison.OrdinalIgnoreCase)>=0)return RustSurface.Stone;}
            if(m&&m.shader&&m.shader.name=="Sector17/Industrial"&&m.HasProperty("_Stock")){
                switch((Stock)(int)m.GetFloat("_Stock")){
                    case Stock.Timber:return RustSurface.Wood;
                    case Stock.Steel:case Stock.Enamel:return RustSurface.Metal;
                    case Stock.Masonry:case Stock.Plaster:return RustSurface.Stone;
                    case Stock.Field:return RustSurface.Grass;
                }
            }
            // Stage 6's shared tag resolver covers imported collider materials and curated names.
            return SurfaceMaterialTag.Resolve(c,point);
        }
    }
    /// <summary>Actual CharacterController collision contact on the current movement frame.
    /// No retained hit survives teleporting or becoming airborne; the caller checks isGrounded.</summary>
    internal sealed class RustFootGroundContact : MonoBehaviour
    {
        Collider floor;
        Vector3 point;
        int frame=-1;
        float up;
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if(hit==null||!hit.collider||hit.normal.y<.35f)return;
            int current=Time.frameCount;
            if(current!=frame||hit.normal.y>up)
            {frame=current;up=hit.normal.y;floor=hit.collider;point=hit.point;}
        }
        internal bool TryCurrent(out Collider collider,out Vector3 contact)
        {collider=floor;contact=point;return frame==Time.frameCount&&floor&&floor.enabled&&floor.gameObject.activeInHierarchy;}
    }
    internal sealed partial class SectorGame
    {
        RustFullAudioRuntime rustFullAudio;
        internal bool RustAudioActive=>started&&!Frozen&&eye;
        internal bool RustAudioSession=>started&&eye;
        readonly RaycastHit[] rustFootContacts=new RaycastHit[32];
        RustFootGroundContact rustGroundContact;
        internal bool RustAudioInterior=>Indoor;
        internal bool RustAudioNight=>Night;
        internal float RustAudioForest
        {
            get
            {
                if(Indoor||world==null||world.Sketch==null)return 0;
                var w=world.Sketch.BiomeWeights(new Vector2(PlayerPosition.x,PlayerPosition.z));
                return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.68f,w.x));
            }
        }
        internal void EnsureRustAudio()
        {
            if(!rustFullAudio)rustFullAudio=RustFullAudioRuntime.For(this);
            if(!rustGroundContact&&pawn)rustGroundContact=pawn.GetComponent<RustFootGroundContact>()??pawn.gameObject.AddComponent<RustFootGroundContact>();
        }
        internal float RustExteriorAudio()=>rustFullAudio?1-rustFullAudio.Coverage:1;
        internal void RustKeySound(RustAudioCue cue){EnsureRustAudio();rustFullAudio?.Play(cue,PlayerPosition,.67f,8,true);}
        internal void RustCrateOpened(Interaction action)
        {
            EnsureRustAudio();if(action)rustFullAudio?.Play(RustAudioCue.CrateOpen,action.transform.position,.65f,14,false);
        }
        internal bool RustStep(float volume)
        {
            if(!controller.isGrounded||noclipActive||driving||passengerRiding||metroRiding)return false;
            EnsureRustAudio();if(!rustFullAudio)return false;
            Collider ground=null;Vector3 point=default;
            if(rustGroundContact)rustGroundContact.TryCurrent(out ground,out point);
            // A cached collision is only valid if it came from this movement frame and lies underneath the capsule.
            if(!rustGroundContact||!rustGroundContact.TryCurrent(out ground,out point)||Mathf.Abs(point.y-PlayerPosition.y)>.45f)
            {
                ground=null;
                float closest=float.PositiveInfinity;
                int mask=Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<11);
                int count=Physics.RaycastNonAlloc(PlayerPosition+Vector3.up*.50f,Vector3.down,rustFootContacts,.95f,mask,QueryTriggerInteraction.Ignore);
                PickGround(count,ref closest,ref ground,ref point);
                // Actual grounded capsule may stand on an edge where its centre ray misses: use a narrow physical footprint.
                if(!ground){
                    count=Physics.SphereCastNonAlloc(PlayerPosition+Vector3.up*.48f,.16f,Vector3.down,rustFootContacts,.82f,mask,QueryTriggerInteraction.Ignore);
                    PickGround(count,ref closest,ref ground,ref point);
                }
            }
            if(!ground)return false;
            bool water=!Indoor&&world!=null&&world.Sketch!=null&&world.Sketch.Water(new Vector2(point.x,point.z))>0&&point.y<SketchRegion.WaterLevel+.09f;
            var renderer=ground.GetComponent<Renderer>();
            RustSurface surface=!water&&renderer&&renderer.sharedMaterial==art.Asphalt?RustSurface.Stone:RustSurfaceAudio.Resolve(ground,point,water,Indoor);
            return rustFullAudio.Step(surface,point,volume);
        }
        void PickGround(int count,ref float closest,ref Collider ground,ref Vector3 point)
        {
            for(int i=0;i<count;i++){
                var h=rustFootContacts[i];
                if(!h.collider||h.collider==controller||h.collider.transform.IsChildOf(pawn)||h.normal.y<.35f||
                    Mathf.Abs(h.point.y-PlayerPosition.y)>.38f||h.distance>=closest)continue;
                ground=h.collider;point=h.point;closest=h.distance;
            }
        }
    }
}
