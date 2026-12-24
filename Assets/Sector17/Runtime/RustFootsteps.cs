using UnityEngine;

namespace Sector17
{
    /// <summary>Real imported recordings only. Distance advances from actual CharacterController travel.</summary>
    public sealed class RustFootsteps : MonoBehaviour
    {
        readonly RaycastHit[] groundHits=new RaycastHit[12];
        AudioSource feet,breath,actions;
        RustPlayerAudioBank bank;
        float distance;int variant;
        public AudioClip LastFootstep {get;private set;}
        public RustSurface LastSurface {get;private set;}
        public int StepCount {get;private set;}
        public RustPlayerAudioBank Bank=>bank;
        public void Initialize(RustPlayerAudioBank imported)
        {
            bank=imported;
            feet=Source(1,13);actions=Source(1,12);breath=Source(0,2);breath.loop=true;
        }
        AudioSource Source(float spatial,float range)
        {
            var a=gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=spatial;
            a.dopplerLevel=0;a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=1;a.maxDistance=range;return a;
        }
        RustSurface Probe()
        {
            int n=Physics.RaycastNonAlloc(transform.position+Vector3.up*.27f,Vector3.down,groundHits,.9f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;Collider collider=null;Vector3 at=transform.position;
            for(int i=0;i<n;i++)
            {
                var h=groundHits[i];if(!h.collider||h.collider.transform.IsChildOf(transform)||h.distance>=nearest)continue;
                nearest=h.distance;collider=h.collider;at=h.point;
            }
            return RustSurfaceAudio.Resolve(collider,at,false,false);
        }
        public void Tick(float actualMetres,bool grounded,bool sprint,bool crouch,float energy,bool driving)
        {
            if(!bank||!feet)return;
            if(grounded&&!driving&&actualMetres>.001f)
            {
                distance+=actualMetres;
                float stride=crouch?1.05f:sprint?2.05f:1.55f;
                if(distance>=stride)
                {
                    distance%=stride;LastSurface=Probe();var clips=bank.Surface(LastSurface);
                    if(clips!=null&&clips.Length>0)
                    {
                        variant=(variant+1)%clips.Length;var clip=clips[variant];
                        if(clip){LastFootstep=clip;feet.pitch=UnityEngine.Random.Range(.96f,1.04f);
                            feet.PlayOneShot(clip,crouch?.21f:sprint?.57f:.38f);StepCount++;}
                    }
                }
            }
            else distance=Mathf.Min(distance,.35f);
            var wanted=energy<35||sprint?bank.breathingHeavy:bank.breathing;
            if(driving||!wanted){breath.Stop();return;}
            if(breath.clip!=wanted){breath.clip=wanted;breath.volume=0;if(!breath.isPlaying)breath.Play();else breath.Play();}
            if(!breath.isPlaying)breath.Play();
            breath.volume=Mathf.MoveTowards(breath.volume,sprint||energy<35?.16f:.07f,Time.deltaTime*.24f);
        }
        void Play(AudioClip clip,float volume=.65f){if(actions&&clip)actions.PlayOneShot(clip,volume);}
        public void Jump(){if(bank)Play(bank.jump,.55f);}
        public void Landing(){if(bank)Play(Probe()==RustSurface.Grass?bank.landGrass:bank.landDirt,.67f);}
        public void Sit(){if(bank)Play(bank.sit,.55f);}
        public void Stand(){if(bank)Play(bank.stand,.55f);}
        public void Dash(){if(bank)Play(bank.jump,.45f);}
        public void Scan(){if(bank)Play(bank.scanner,.5f);}
        public void Heal(){if(bank)Play(bank.heal,.55f);}
    }
}