using System.Collections;
using UnityEngine;
using Random=System.Random;

namespace Sector17
{
    internal sealed class FellableTree : MonoBehaviour
    {
        internal string Key;
        internal MeshCollider Bark { get; private set; }
        internal int Perfect { get; private set; }
        internal int Ordinary => 13+2*(Perfect-4);
        internal int Health { get; private set; }
        internal bool Felled => Health==0;
        Vector3[] spine;
        internal void Configure(MeshCollider bark,Vector3[] axis,float height)
        {
            Bark=bark; spine=axis;
            Perfect=height<8.25f?4:height<10f?5:height<12.25f?6:7;
            Health=Perfect*Ordinary;
        }
        internal void HitBark(bool marked) => Health=Mathf.Max(0,Health-(marked?Ordinary:Perfect));
        internal Vector3 Axis(float height)
        {
            float y=height/transform.lossyScale.y;
            int k=1; while(k<spine.Length-1 && spine[k].y<y) ++k;
            return transform.TransformPoint(Vector3.Lerp(spine[k-1],spine[k],Mathf.InverseLerp(spine[k-1].y,spine[k].y,y)));
        }
        internal bool Surface(float height,Vector3 outward,out RaycastHit hit)
        {
            return Bark.Raycast(new Ray(Axis(height)+outward*2.5f,-outward),out hit,3.8f);
        }
        internal void Fall(Vector3 away)
        {
            GetComponent<Collider>().enabled=false;
            StartCoroutine(Tip(away));
        }
        IEnumerator Tip(Vector3 away)
        {
            var axis=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(away,Vector3.up)).normalized;
            if(axis.sqrMagnitude<.01f) axis=Vector3.right;
            var upright=transform.rotation; var origin=transform.position;
            for(float t=0;t<1;t+=Time.deltaTime/.88f)
            {
                transform.rotation=Quaternion.AngleAxis(88*t*t,axis)*upright;
                transform.position=origin-Vector3.up*(t*t*.36f);
                yield return null;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    internal sealed partial class ZoneWorld
    {
        readonly System.Collections.Generic.List<Vector2> forageObstacles=new System.Collections.Generic.List<Vector2>(64);
        static string TreeKey(Vector2Int cell,string group,int ordinal) =>
            "tree/"+WorldLayout.Key(cell.x,cell.y)+"/"+group+"/"+ordinal;
        void GrowTree(Transform holder,Vector3 p,float size,int yaw,int variant,string key)
        {
            if(FactionGroundReserved(holder.position.x+p.x,holder.position.z+p.z,2f))return;
            forageObstacles.Add(new Vector2(p.x,p.z));
            if(game.Harvested(key)) return;
            art.Woodland(holder,p,size,yaw,variant,true).GetComponent<FellableTree>().Key=key;
        }
        void AddForage(Transform holder,Vector3 origin,Vector2Int cell,bool site)
        {
            if(site&&ResearchParcel(cell))return;
            // Independent stream: no previous biome, landmark or tree shifts when pickups are added.
            var rolls=new Random((int)WorldLayout.Hash(seed,cell.x,cell.y,2441));
            void Place(int id,float x,float z,int yaw,string suffix)
            {
                string key="forage/"+WorldLayout.Key(cell.x,cell.y)+"/"+suffix;
                chunks[cell].Pickups.Add(new Vector2(x,z));
                forageObstacles.Add(new Vector2(x,z));
                if(game.Harvested(key)) return;
                float px=origin.x+x,pz=origin.z+z;
                var p=new Vector3(x,Ground(px,pz)+.018f,z);
                var group=IndustrialArt.Group(holder,Supplies.Name[id],p);
                group.localRotation=Quaternion.Euler(0,yaw,0);
                GatheringArt.Build(art,group,id);
                var pick=game.Attach(group,Vector3.up*.12f,"Подобрать: "+Supplies.Name[id],
                    ActionKind.Gather,key,"",Supplies.Id[id],id);
                pick.GetComponent<SphereCollider>().radius=.44f;
            }
            if(cell==Vector2Int.zero)
            {
                // Spawn at (24,12), facing +Z. This lane is kept free of grass and buildings.
                Place(Supplies.Stone,23.20f,13.55f,29,"start/0"); Place(Supplies.Stick,24.76f,13.86f,51,"start/1");
                Place(Supplies.Stick,23.15f,15.46f,119,"start/2"); Place(Supplies.Stone,25.22f,15.64f,171,"start/3");
                GrowTree(holder,new Vector3(28.55f,Ground(28.55f,14.85f),14.85f),.92f,28,2,TreeKey(cell,"start",0));
            }
            for(int i=0;i<6;i++)
            {
                float x=2+(float)rolls.NextDouble()*44, z=2+(float)rolls.NextDouble()*44;
                int yaw=rolls.Next(360);
                if(site && Mathf.Abs(x-24)<14 && Mathf.Abs(z-24)<15) continue;
                // Keep loose resources clear of solid scenery and each other.
                bool clear=true;
                var spot=new Vector2(x,z);
                foreach(var obstacle in forageObstacles)
                    if((obstacle-spot).sqrMagnitude<1.6f){clear=false;break;}
                if(clear && (!IsSketch || !ExcludeSketch(origin.x+x,origin.z+z,.35f))) Place((i%2)==0?Supplies.Stone:Supplies.Stick,x,z,yaw,"wild/"+i);
            }
            AddMushroomForage(holder,cell);
        }
    }

    internal sealed partial class SectorGame
    {
        FellableTree aimedTree;
        AudioClip woodKnock;
        internal bool Harvested(string key)=>collected.Contains(key);
        void Gather(Interaction resource)
        {
            if(LanActive && RequestLanGather(resource))return;
            if(!resource.gameObject.activeInHierarchy || collected.Contains(resource.Key) || Receive(resource.Item)!=1)return;
            collected.Add(resource.Key);Sound("page",.34f);
            var item=resource.transform.parent.gameObject;
            item.SetActive(false); Destroy(item); target=holding=null;
        }
        const int TreeSight=Physics.DefaultRaycastLayers & ~(1<<11);
        const float ChopReach=2.50f;
        FellableTree AimTree(out RaycastHit hit)
        {
            hit=default;
            if(Indoor || !Physics.Raycast(eye.transform.position,eye.transform.forward,out hit,ChopReach,
                TreeSight,QueryTriggerInteraction.Ignore)) return null;
            return hit.collider.GetComponent<FellableTree>();
        }
        void WoodSound()
        {
            if(woodKnock==null)
            {
                const int hz=22050,n=4410;
                var pcm=new float[n]; var random=new Random(792); float damp=0;
                for(int i=0;i<n;i++)
                {
                    float t=(float)i/hz;
                    damp=.7f*damp+.3f*((float)random.NextDouble()*2-1);
                    pcm[i]=.46f*Mathf.Exp(-35*t)*Mathf.Sin(2*Mathf.PI*(168*t-100*t*t))
                         +.29f*Mathf.Exp(-42*t)*Mathf.Sin(2*Mathf.PI*533*t)+.48f*Mathf.Exp(-58*t)*damp;
                }
                woodKnock=AudioClip.Create("Удар по стволу",n,1,hz,false); woodKnock.SetData(pcm,0);
            }
            sounds.PlayOneShot(woodKnock,.85f);
        }
        bool ChopTree()
        {
            var tree=AimTree(out var hit);
            if(tree==null || tree.Felled || Harvested(tree.Key)) return false;
            if(PackAcceptable(Supplies.Wood)<4){Notice("Освободите место для древесины.");return true;}
            bool precise=IsMarkedHit(tree,hit);
            tree.HitBark(precise); WoodSound();
            EmitNoise(new NoiseEvent(NoiseSource.Player,hit.point,34,.94f));
            if(!tree.Felled)
            {
                if(precise) PlaceTreeMark(tree,true);
                else if(aimedTree!=tree) PlaceTreeMark(tree,false);
                return true;
            }
            ClearTreeMark();
            collected.Add(tree.Key); tree.Fall(eye.transform.forward);
            Receive("wood",4);
            Notice("Дерево срублено · древесина +4"); return true;
        }
    }
}
