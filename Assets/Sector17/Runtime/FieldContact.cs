using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static float KnifePower(int item)=>item==Supplies.BoneKnife?32:26;
        readonly RaycastHit[] bladeHits=new RaycastHit[24];
        bool MeleeTrace(out RaycastHit contact)
        {
            var view=eye.transform;
            var p=view.position;var f=view.forward;
            const float reach=2.5f;
            float limit=reach;
            if(RangedRay(p,f,reach,out contact)){
                if(contact.collider.GetComponent<WildlifeHitbox>() || contact.collider.GetComponent<FactionSoldier>() || contact.collider.GetComponentInParent<Creature>())return true;
                limit=contact.distance;
            }
            // Only widen the search for living targets or carcasses. Recast to the
            // candidate surface so a nearby wall still stops an off-centre strike.
            int mask=Physics.DefaultRaycastLayers & ~(1<<HoldLayer) & ~(1<<11);
            int count=Physics.SphereCastNonAlloc(p,.19f,f,bladeHits,limit,mask,QueryTriggerInteraction.Ignore);
            bool found=false;
            for(int i=0;i<count;i++){
                var h=bladeHits[i];
                if(h.collider==controller || !h.collider.GetComponent<WildlifeHitbox>() && !h.collider.GetComponent<FactionSoldier>() && !h.collider.GetComponentInParent<Creature>())continue;
                var d=h.point-p;
                if(d.magnitude>=limit || !RangedRay(p,d.normalized,d.magnitude+.04f,out var ray) ||
                    ray.collider.transform!=h.collider.transform)continue;
                contact=ray;limit=ray.distance;found=true;
            }
            return found;
        }

        void BladeContact(RaycastHit hit)
        {
            Spatial("slice",hit.point,.77f,12);
            ContactDust(hit.point,false);
            // The camera hand has a limited reach. Show the tip at the actual
            // contact in world space, parented to the target through recoil.
            var blade=IndustrialArt.Group(hit.collider.transform,"Клинок",Vector3.zero);
            var axis=eye.transform.forward;
            blade.SetPositionAndRotation(hit.point-axis*.159f,Quaternion.LookRotation(axis));
            var edge=art.Paint(swingItem==Supplies.BoneKnife?"#D6C6A0":"#737977",.63f);
            art.Facet(blade,"Остриё",Vector3.zero,new Vector3(.026f,.052f,.207f),edge);
            blade.gameObject.AddComponent<BladeTip>();
        }
        void ContactDust(Vector3 p,bool spark)
        {
            var tint=spark?art.Paint("#FFB737",.2f,2.4f):art.Paint("#781F19",.5f);
            for(int i=0;i<8;i++){
                float a=i*2.39996f;
                var chip=art.Facet(generated,spark?"Искра":"Капля",Vector3.zero,
                    new Vector3(.012f,.026f,.012f)*(1+i%3*.34f),tint).transform;
                chip.position=p;
                var v=new Vector3(Mathf.Sin(a),.8f+(i%4)*.43f,Mathf.Cos(a))*(spark?1.12f:.73f);
                chip.gameObject.AddComponent<ContactParticle>().Velocity=v;
            }
        }
        internal void AnimalCall(WildlifeAnimal n,bool hurt)
        {
            string id=n.Species switch {
                WildlifeSpecies.Cow=>"cow", WildlifeSpecies.Chicken=>"hen",
                WildlifeSpecies.Sheep or WildlifeSpecies.Goat=>"sheep",
                WildlifeSpecies.Pig or WildlifeSpecies.Boar=>hurt?"boar":"pig",
                WildlifeSpecies.Wolf or WildlifeSpecies.Fox=>"growl",
                WildlifeSpecies.Hare=>hurt?"rustle":null,
                _=>"deer"
            };
            if(id!=null && n.Root)
            {
                Spatial(id,n.Root.position,hurt?.61f:.28f,hurt?21:17);
                EmitNoise(new NoiseEvent(NoiseSource.Animal,n.Root.position+Vector3.up*.6f,hurt?21:17,hurt?.61f:.28f));
            }
        }
    }

    internal sealed class BladeTip : MonoBehaviour
    {
        float age;
        Vector3 start;
        void Start()=>start=transform.localPosition;
        void Update()
        {
            age+=Time.deltaTime;
            if(age>.16f){Destroy(gameObject);return;}
            float depth=Mathf.SmoothStep(0,1,age/.045f)*(1-Mathf.SmoothStep(0,1,(age-.09f)/.07f));
            transform.localPosition=start+transform.localRotation*Vector3.forward*(depth*.12f);
        }
    }

    internal sealed class ContactParticle : MonoBehaviour
    {
        internal Vector3 Velocity;
        float age;
        void Update()
        {
            float dt=Time.deltaTime;
            age+=dt;
            if(age>.29f){Destroy(gameObject);return;}
            transform.position+=Velocity*dt+Physics.gravity*(.5f*dt*dt);
            Velocity+=Physics.gravity*dt;
            transform.rotation=Quaternion.FromToRotation(Vector3.up,Velocity);
        }
    }
}
