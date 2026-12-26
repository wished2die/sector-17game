using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    /// <summary>Single photographed flame/ember/smoke stack, cold scanned firepit and charred real wood.
    /// FieldStove remains the owner of the persisted lit flag via HotRoot.SetActive; this rig owns only visuals/audio.</summary>
    [DisallowMultipleComponent]
    public sealed class RustCampfire : MonoBehaviour
    {
        [SerializeField] GameObject hotRoot;
        [SerializeField] Light glow;
        [SerializeField] ParticleSystem flame,secondaryFlame,embers,smoke;
        [SerializeField] Renderer[] reactiveCoals;
        HDAdditionalLightData glowData;
        AudioSource crackle;
        MaterialPropertyBlock block;
        static readonly int Emissive=Shader.PropertyToID("_EmissiveColor");
        bool previousHot,traced,ready;
        public GameObject HotRoot=>hotRoot;
        public Light Glow=>glow;
        public HDAdditionalLightData GlowData=>glowData;
        public AudioSource Crackle=>crackle;
        public ParticleSystem Flame=>flame;
        public ParticleSystem SecondaryFlame=>secondaryFlame;
        public ParticleSystem Embers=>embers;
        public ParticleSystem Smoke=>smoke;
        public bool IsLit=>hotRoot&&hotRoot.activeSelf;
        public int ToggleCount {get;private set;}
        static bool missingReported;

        public void Configure(GameObject hot,Light point,ParticleSystem primary,ParticleSystem secondary,ParticleSystem emberSystem,ParticleSystem smokeSystem,Renderer[] coals)
        {hotRoot=hot;glow=point;flame=primary;secondaryFlame=secondary;embers=emberSystem;smoke=smokeSystem;reactiveCoals=coals;}

        public static RustCampfire Spawn(Transform beneath,bool solid)
        {
            var prefab=Resources.Load<GameObject>("Sector17/RustCampfire");
            if(!prefab)
            {
                if(!missingReported){Debug.LogError("RustCampfire prefab missing; no generated fire assets substituted.");missingReported=true;}
                return null;
            }
            var go=Instantiate(prefab,beneath,false);go.name="RustCampfire | scanned rocks and charcoal";
            var rig=go.GetComponent<RustCampfire>();
            if(!rig){Destroy(go);return null;}
            rig.SetLit(false);
            if(!solid)
            {
                foreach(var collider in go.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                rig.enabled=false;
            }
            return rig;
        }

        void Awake()
        {
            if(!hotRoot||!glow||!flame||!secondaryFlame||!embers||!smoke)
            {Debug.LogError("RustCampfire: unconfigured visual rig.",this);enabled=false;return;}
            block=new MaterialPropertyBlock();
            glowData=HdrpWorldLighting.InitFireLight(glow);
            // 930 lm from the fuel, with only 28% escaping the low stone/log ring into
            // the landscape. This is one physically bounded source, not a second fill;
            // it avoids clipping the surrounding rusty props under the game's dark adaptation.
            glow.intensity=930f;glowData.lightDimmer=.28f;glowData.volumetricDimmer=.055f;
            // A broad emitting bed avoids a point singularity on adjacent leaves
            // and soil. Keep the existing flux, range, warm colour and shadow path.
            glowData.shapeRadius=.49f;
            glowData.affectSpecular=false;
            foreach(var system in new[]{flame,secondaryFlame,embers}){
                if(!system.TryGetComponent<ParticleSystemRenderer>(out var particle))continue;
                block.Clear();particle.GetPropertyBlock(block);
                block.SetFloat("_S17FireShoulder",1f);
                particle.SetPropertyBlock(block);
            }
            block.Clear();
            // Crucially use exactly the .46 source on the same hot child. It starts and stops
            // when FieldStove toggles this child's active state; never add a second sound or light.
            crackle=RealEnvironmentAudio.AttachFire(hotRoot.transform);
            ready=true;previousHot=!IsLit;SyncHot();
        }

        void OnDestroy()=>RealEnvironmentAudio.DetachFire(crackle);

        public void SetLit(bool lit)
        {
            if(!hotRoot)return;
            if(hotRoot.activeSelf!=lit)hotRoot.SetActive(lit);
            if(ready)SyncHot();
        }

        void SyncHot()
        {
            bool current=IsLit;
            if(current==previousHot)return;
            previousHot=current;ToggleCount++;
            // FieldStove may activate the same child repeatedly across chunk loading/re-lighting.
            // Ensure the four real particle layers restart once rather than relying on one Awake.
            if(current&&hotRoot.activeInHierarchy)
            {
                if(!flame.isPlaying)flame.Play();
                if(!secondaryFlame.isPlaying)secondaryFlame.Play();
                if(!embers.isPlaying)embers.Play();
                if(!smoke.isPlaying)smoke.Play();
            }
            else
            {
                flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                secondaryFlame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                embers.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if(glow)glow.enabled=current;
            if(crackle&&crackle.clip)
            {
                if(current&&hotRoot.activeInHierarchy&&!crackle.isPlaying)crackle.Play();
                if(!current&&crackle.isPlaying)crackle.Stop();
            }
            if(reactiveCoals!=null)
            {
                foreach(var renderer in reactiveCoals)if(renderer)
                {
                    renderer.GetPropertyBlock(block);
                    block.SetColor(Emissive,current?new Color(.13f,.034f,.006f):Color.black);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        void Update()
        {
            if(!ready)return;
            SyncHot();
            if(!IsLit)return;
            float t=Time.time+(GetInstanceID()&15)*.63f;
            // Small physically normal variation, no giant temporal spikes and no duplicate glow.
            glow.intensity=930f+36f*Mathf.Sin(9*t)+24f*Mathf.Sin(14*t);
            bool next=HdrpNativeRayTracing.Enabled;
            if(next!=traced||glowData.useRayTracedShadows!=next)
            {traced=next;HdrpWorldLighting.UpdateTracedShadows(glowData,traced);}
            if(reactiveCoals==null)return;
            // Actual albedo maps shape the coal emission; warm slow pulse.
            float f=.85f+.14f*Mathf.Sin(4.7f*t);
            foreach(var renderer in reactiveCoals)if(renderer)
            {
                renderer.GetPropertyBlock(block);
                block.SetColor(Emissive,new Color(.13f*f,.034f*f,.006f*f));
                renderer.SetPropertyBlock(block);
            }
        }
    }
}
