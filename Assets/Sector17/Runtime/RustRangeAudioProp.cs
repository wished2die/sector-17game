using UnityEngine;
namespace Sector17
{
    /// <summary>Actual scanned camp props, with real colliders; state is local to the save-free demonstration range.</summary>
    public sealed class RustRangeAudioProp : MonoBehaviour
    {
        bool crate,opened;
        float hitAt;
        PropAudioBinder binder;
        public bool IsOpen=>opened;
        public int TapCount{get;private set;}
        public int OpenCount{get;private set;}
        public string Prompt=>crate?(opened?"[E] Закрыть ящик":"[E] Открыть ящик"):"[E] Постучать по бочке";
        internal static int BindCamp(Transform camp)
        {
            if(!camp)return 0;
            int count=0;
            // Direct scene children have stable authored prefab IDs supplied by RustEnvironmentBuilder.BuildCamp.
            for(int i=0;i<camp.childCount;i++){
                var node=camp.GetChild(i);
                bool isBarrel=node.name=="barrel_03",isCrate=node.name=="old_military_crate";
                if(!isBarrel&&!isCrate)continue;
                var colliders=node.GetComponentsInChildren<MeshCollider>(true);
                if(colliders.Length==0)continue; // Do not turn a visual-only decoration into a contact source.
                var prop=node.GetComponent<RustRangeAudioProp>()??node.gameObject.AddComponent<RustRangeAudioProp>();
                prop.crate=isCrate;prop.binder=PropAudioBinder.Bind(node,isCrate?RustPropAudioKind.Crate:RustPropAudioKind.MetalBarrel);
                var tag=node.GetComponent<SurfaceMaterialTag>()??node.gameObject.AddComponent<SurfaceMaterialTag>();
                tag.Material=isCrate?RustSurface.Wood:RustSurface.Metal;
                var action=node.GetComponent<RustRangeInteractable>()??node.gameObject.AddComponent<RustRangeInteractable>();
                action.Type=RustRangeInteractable.Kind.Inspect;action.Acoustic=prop;action.Title=isCrate?"Старый ящик":"Стальная бочка";
                if(isBarrel)foreach(var collider in colliders){
                    if(!collider.sharedMesh||!collider.enabled)continue;
                    var contact=collider.GetComponent<RustRangePropCollision>()??collider.gameObject.AddComponent<RustRangePropCollision>();
                    contact.Owner=prop;
                }
                count++;
            }
            return count;
        }
        internal void Interact(RustPlayerController player)
        {
            if(!player||!binder)return;
            if(crate){
                opened=!opened;
                if(opened){OpenCount++;binder.Opened();}
                player.Status(opened?"Ящик открыт: пусто":"Ящик закрыт");
            }else{
                Tap(transform.position+Vector3.up*.45f);
                player.Status("Удар по стальной бочке");
            }
        }
        internal void Tap(Vector3 point)
        {
            if(crate||!binder||Time.unscaledTime<hitAt)return;
            hitAt=Time.unscaledTime+.30f;
            TapCount++;binder.Hit(point);
        }
    }
    /// <summary>PhysX callback for the actual imported steel barrel collider. Ordinary overlap or a nearby key does not count.</summary>
    public sealed class RustRangePropCollision : MonoBehaviour
    {
        internal RustRangeAudioProp Owner;
        void OnCollisionEnter(Collision hit)
        {
            if(!Owner||hit==null||!hit.rigidbody||hit.contactCount==0||hit.relativeVelocity.sqrMagnitude<2.25f)return;
            Owner.Tap(hit.GetContact(0).point);
        }
    }
}
