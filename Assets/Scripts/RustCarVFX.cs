using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Actual multi-axle contact VFX. Nothing emits from airborne wheels; dust and tread
/// share the sampled ground type, exhaust follows throttle and spark bursts follow real collisions.</summary>
[RequireComponent(typeof(RustCarController),typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class RustCarVFX : MonoBehaviour
{
    [SerializeField] WheelCollider[] wheels;
    [SerializeField] ParticleSystem[] dust;
    [SerializeField] ParticleSystem exhaust,impact;
    [SerializeField] Material treadMaterial;
    [SerializeField] Vector3 exhaustOutlet=new Vector3(.82f,-.46f,-2.62f);
    public const int TreadCapacity=384;
    const float StampSpacing=.30f,MarkLife=29f;
    const int VertsPerStamp=8,IndicesPerStamp=12;
    RustCarController controller;
    Rigidbody body;
    Mesh marks;
    GameObject markObject;
    MeshRenderer markRenderer;
    float[] dustAccum;
    Vector3[] lastMark;
    bool[] hasMark;
    GroundSample[] samples;
    Vector3[] vertices;
    Color32[] colors;
    Vector2[] uv;
    int[] indices;
    Stamp[] saved;
    int cursor,activeStamps;
    float nextMeshRefresh,exhaustAccum,lastImpact=-100;
    bool meshDirty;
    uint rng=5134771u;
    public int DustEmitCount {get;private set;}
    public int ExhaustEmitCount {get;private set;}
    public int ImpactBursts {get;private set;}
    public int GroundedWheels {get;private set;}
    public int TrackCount=>activeStamps;
    public float LastImpactSpeed {get;private set;}
    public ParticleSystem[] WheelDust=>dust;
    public ParticleSystem Exhaust=>exhaust;
    public ParticleSystem Impact=>impact;
    public string LastGroundType {get;private set;}="None";

    enum Soil { Loam, Mud, Grass, Stone, Pavement, Water }
    struct Stamp { public float time; public bool active; public Color32 color; }
    struct GroundSample
    {
        public Collider collider;
        public TerrainCollider terrain;
        public TerrainLayer[] layers;
        public Texture2D[] maps;
        public Soil surface;
        public float next;
    }

    /// <summary>Editor authors the four real emitters once on the master pickup prefab.</summary>
    public void Configure(WheelCollider[] contacts,ParticleSystem[] contactDust,ParticleSystem tailpipe,ParticleSystem sparks,Material tread)
    { wheels=contacts;dust=contactDust;exhaust=tailpipe;impact=sparks;treadMaterial=tread; }

    void Awake()
    {
        body=GetComponent<Rigidbody>();controller=GetComponent<RustCarController>();
        if(wheels==null||wheels.Length<4||dust==null||dust.Length!=wheels.Length||!exhaust||!impact||!treadMaterial)
        { Debug.LogError("RustCarVFX: missing authored wheel effects; refusing placeholder emitters.",this);enabled=false;return; }
        dustAccum=new float[wheels.Length];lastMark=new Vector3[wheels.Length];
        hasMark=new bool[wheels.Length];samples=new GroundSample[wheels.Length];
        rng^=unchecked((uint)GetInstanceID());
        for(int i=0;i<wheels.Length;i++){if(!wheels[i]||!dust[i]){enabled=false;return;}StartManual(dust[i]);}
        StartManual(exhaust);StartManual(impact);CreateTreadMesh();
    }

    static void StartManual(ParticleSystem ps)
    {
        if(!ps)return;
        var main=ps.main;main.loop=true;main.playOnAwake=true;
        var em=ps.emission;em.enabled=false;ps.Play();
    }

    void OnEnable()
    {
        if(dust!=null)foreach(var p in dust)if(p&&Application.isPlaying)StartManual(p);
        if(Application.isPlaying){StartManual(exhaust);StartManual(impact);}
    }
    void OnDisable()
    {
        if(dust!=null)foreach(var p in dust)if(p)p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        if(exhaust)exhaust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        if(impact)impact.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        if(markObject)markObject.SetActive(false);
    }
    void OnDestroy()
    {
        if(markObject)Destroy(markObject);
        if(marks)Destroy(marks);
    }

    float Noise()
    {
        rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;
        return (rng&0xFFFFFFu)/16777215f;
    }
    float Range(float a,float b)=>Mathf.Lerp(a,b,Noise());
    Vector3 Scatter(float radius)=>new Vector3(Range(-radius,radius),Range(-radius,radius),Range(-radius,radius));

    static bool Has(string s,string term)=>!string.IsNullOrEmpty(s)&&s.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
    static Soil Surface(string s)
    {
        if(Has(s,"water")||Has(s,"lake"))return Soil.Water;if(Has(s,"mud")||Has(s,"wet")||Has(s,"track"))return Soil.Mud;
        if(Has(s,"asphalt")||Has(s,"concrete")||Has(s,"metal")||Has(s,"tarmac")||Has(s,"paving"))return Soil.Pavement;
        if(Has(s,"rock")||Has(s,"stone")||Has(s,"gravel"))return Soil.Stone;
        if(Has(s,"grass")||Has(s,"forest")||Has(s,"forrest")||Has(s,"moss"))return Soil.Grass;
        return Soil.Loam;
    }

    Soil Ground(int i,WheelHit hit)
    {
        ref var sample=ref samples[i];
        if(sample.collider!=hit.collider)
        {
            sample=default;sample.collider=hit.collider;
            sample.terrain=hit.collider as TerrainCollider;
            if(sample.terrain&&sample.terrain.terrainData)
            {
                var d=sample.terrain.terrainData;sample.layers=d.terrainLayers;sample.maps=d.alphamapTextures;
            }
            else
            {
                var renderer=hit.collider.GetComponentInParent<Renderer>();
                var material=renderer?renderer.sharedMaterial:null;
                sample.surface=Surface(material?material.name:hit.collider.sharedMaterial?hit.collider.sharedMaterial.name:hit.collider.name);
                // Stage .50's explicit ground tags take precedence over inferred mesh names.
                var tag=hit.collider.GetComponentInParent<Sector17.SurfaceMaterialTag>();
                if(tag)
                {
                    switch(tag.Material)
                    {
                        case Sector17.RustSurface.Grass:sample.surface=Soil.Grass;break;
                        case Sector17.RustSurface.Stone:sample.surface=Soil.Stone;break;
                        case Sector17.RustSurface.Metal:case Sector17.RustSurface.Wood:sample.surface=Soil.Pavement;break;
                        case Sector17.RustSurface.Water:sample.surface=Soil.Water;break;
                        default:break;
                    }
                }
            }
        }
        // Terrain alphamaps are actually sampled, only four times/second per wheel.
        // If a platform has made its splatmap GPU-only, use the conservative loam fallback;
        // never call GetAlphamaps or allocate a new array per physics frame.
        if(sample.terrain&&sample.maps!=null&&sample.layers!=null&&Time.time>=sample.next)
        {
            sample.next=Time.time+.25f;
            Vector3 local=hit.point-sample.terrain.transform.position;
            Vector3 size=sample.terrain.terrainData.size;
            float u=Mathf.Clamp01(local.x/size.x),v=Mathf.Clamp01(local.z/size.z),weight=0;
            int layer=-1;
            for(int j=0;j<sample.maps.Length;j++)
            {
                var map=sample.maps[j];if(!map||!map.isReadable)continue;
                Color channels=map.GetPixelBilinear(u,v);
                for(int k=0;k<4&&j*4+k<sample.layers.Length;k++)
                    if(channels[k]>weight){weight=channels[k];layer=j*4+k;}
            }
            if(layer>=0&&sample.layers[layer])sample.surface=Surface(sample.layers[layer].name);
        }
        return sample.surface;
    }

    static Color DustTint(Soil s)
    {
        switch(s){
            case Soil.Mud:return new Color(.42f,.31f,.20f,.57f);
            case Soil.Grass:return new Color(.54f,.50f,.32f,.33f);
            case Soil.Stone:return new Color(.65f,.62f,.55f,.42f);
            case Soil.Pavement:return new Color(.39f,.39f,.39f,.22f);
            default:return new Color(.61f,.48f,.32f,.55f);
        }
    }

    void FixedUpdate()
    {
        if(!controller||!body||body.isKinematic||!controller.isActiveAndEnabled)
        {GroundedWheels=0;for(int i=0;i<wheels.Length;i++){dustAccum[i]=0;hasMark[i]=false;}exhaustAccum=0;return;}
        float dt=Time.fixedDeltaTime,speed=body.linearVelocity.magnitude;
        GroundedWheels=0;
        for(int i=0;i<wheels.Length;i++)
        {
            if(!wheels[i]||!wheels[i].enabled||!wheels[i].GetGroundHit(out var hit)||!hit.collider)
            {dustAccum[i]=0;hasMark[i]=false;continue;}
            GroundedWheels++;
            var soil=Ground(i,hit);LastGroundType=soil==Soil.Mud?"Mud":soil==Soil.Grass?"Grass":soil==Soil.Stone?"Stone":soil==Soil.Pavement?"Pavement":soil==Soil.Water?"Water":"Loam";
            float slip=Mathf.Max(Mathf.Abs(hit.sidewaysSlip),Mathf.Abs(hit.forwardSlip)*.72f);
            float motion=Mathf.InverseLerp(.7f,17f,speed),spin=Mathf.InverseLerp(.12f,1.3f,slip);
            float gain=soil==Soil.Water?0f:soil==Soil.Pavement?.05f:soil==Soil.Grass?.62f:soil==Soil.Mud?.48f:1f;
            float rate=(motion*21f+spin*25f)*gain;
            dustAccum[i]=Mathf.Min(dustAccum[i]+rate*dt,5f);
            int count=(int)dustAccum[i];dustAccum[i]-=count;
            Color tint=DustTint(soil);
            for(int j=0;j<count;j++)
            {
                Vector3 p=hit.point+hit.normal*.15f+hit.sidewaysDir*Range(-.17f,.17f);
                Vector3 direction=-hit.forwardDir*Range(.18f,1.1f)+hit.normal*Range(.35f,1.3f)+Scatter(.27f);
                direction-=body.linearVelocity*.05f;
                Sector17.RustVfxParticles.Emit(dust[i],p,direction,Range(.22f,.45f)+motion*.24f,Range(.9f,2.1f),tint,1);
                DustEmitCount++;
            }
            bool tread=marks&&speed>.9f&&soil!=Soil.Water&&(soil!=Soil.Pavement||slip>.48f);
            if(!tread){hasMark[i]=false;continue;}
            Vector3 stamp=hit.point+hit.normal*.028f;
            if(!hasMark[i]||(stamp-lastMark[i]).sqrMagnitude>=StampSpacing*StampSpacing)
            {
                StampTread(stamp,hit.forwardDir,hit.sidewaysDir,hit.normal,soil,Mathf.Max(.17f,spin));
                hasMark[i]=true;lastMark[i]=stamp;
            }
        }
        float pedal=controller.AudioThrottle;
        float rpm=Mathf.InverseLerp(900f,6300f,controller.Rpm);
        exhaustAccum=Mathf.Min(exhaustAccum+dt*(1.4f+pedal*14f+rpm*3.5f),4);
        int smokeCount=(int)exhaustAccum;exhaustAccum-=smokeCount;
        for(int j=0;j<smokeCount;j++)
        {
            Vector3 at=transform.TransformPoint(exhaustOutlet);
            Vector3 vel=-transform.forward*(.65f+pedal*.85f)+Vector3.up*.29f+Scatter(.18f)+body.linearVelocity*.1f;
            Sector17.RustVfxParticles.Emit(exhaust,at,vel,Range(.15f,.25f)+pedal*.07f,Range(.6f,1.3f),
                new Color(.54f,.55f,.58f,Mathf.Lerp(.21f,.54f,pedal)),1);
            ExhaustEmitCount++;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if(!impact||!controller||!controller.isActiveAndEnabled||Time.time-lastImpact<.25f||collision.contactCount==0)return;
        float speed=collision.relativeVelocity.magnitude;
        if(speed<3.2f)return;
        var contact=collision.GetContact(0);
        // Normal load is not an impact. An actual collision against an obstacle or hard landing is.
        float normalSpeed=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,contact.normal));
        if(normalSpeed<2.6f)return;
        lastImpact=Time.time;LastImpactSpeed=speed;ImpactBursts++;
        int n=Mathf.Clamp(Mathf.RoundToInt(speed*3.1f),9,37);
        for(int i=0;i<n;i++)
        {
            Vector3 v=contact.normal*Range(2.4f,5.7f)+Vector3.up*Range(.6f,2.8f)+Scatter(2.4f);
            Sector17.RustVfxParticles.Emit(impact,contact.point+contact.normal*.04f,v,Range(.055f,.13f),Range(.18f,.49f),new Color(1,.70f,.32f,1),1);
        }
    }

    void CreateTreadMesh()
    {
        markObject=new GameObject("RustCar bounded world-space tread marks");
        SceneManager.MoveGameObjectToScene(markObject,gameObject.scene);
        markRenderer=markObject.AddComponent<MeshRenderer>();markRenderer.sharedMaterial=treadMaterial;
        markRenderer.shadowCastingMode=ShadowCastingMode.Off;markRenderer.receiveShadows=false;
        markRenderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
        marks=new Mesh{name="384 reusable contact tread stamps"};marks.MarkDynamic();
        markObject.AddComponent<MeshFilter>().sharedMesh=marks;
        vertices=new Vector3[TreadCapacity*VertsPerStamp];colors=new Color32[vertices.Length];
        uv=new Vector2[vertices.Length];indices=new int[TreadCapacity*IndicesPerStamp];saved=new Stamp[TreadCapacity];
        for(int i=0;i<TreadCapacity;i++)for(int l=0;l<2;l++)
        {
            int v=i*VertsPerStamp+l*4,k=i*IndicesPerStamp+l*6;
            uv[v]=Vector2.zero;uv[v+1]=Vector2.right;uv[v+2]=Vector2.one;uv[v+3]=Vector2.up;
            indices[k]=v;indices[k+1]=v+1;indices[k+2]=v+2;indices[k+3]=v;indices[k+4]=v+2;indices[k+5]=v+3;
        }
        marks.vertices=vertices;marks.colors32=colors;marks.uv=uv;marks.triangles=indices;
        marks.RecalculateBounds();markRenderer.enabled=false;
    }

    void StampTread(Vector3 p,Vector3 forward,Vector3 side,Vector3 normal,Soil soil,float slip)
    {
        forward=Vector3.ProjectOnPlane(forward,normal).normalized;
        side=Vector3.ProjectOnPlane(side,normal).normalized;
        int n=cursor;cursor=(cursor+1)%TreadCapacity;
        if(!saved[n].active)activeStamps++;
        float a=soil==Soil.Mud?.62f:soil==Soil.Pavement?.36f:.33f;
        Color32 color=new Color(.095f,.079f,.062f,a*Mathf.Lerp(.68f,1f,slip));
        saved[n]=new Stamp{time=Time.time,active=true,color=color};
        int v=n*VertsPerStamp;
        // Two independent chevron strips based on tyre contact, not a floating flat decal.
        for(int sign=-1;sign<=1;sign+=2)
        {
            int j=v+(sign>0?4:0);
            Vector3 inner=p+side*(sign*.017f)+forward*.042f;
            Vector3 outer=p+side*(sign*.124f)-forward*.047f;
            Vector3 strip=forward*.043f;
            vertices[j]=inner-strip;vertices[j+1]=outer-strip;vertices[j+2]=outer+strip;vertices[j+3]=inner+strip;
        }
        for(int j=0;j<VertsPerStamp;j++)colors[v+j]=color;
        meshDirty=true;
    }

    void LateUpdate()
    {
        if(!marks)return;
        if(!markObject.activeSelf)markObject.SetActive(true);
        if(!meshDirty&&Time.time<nextMeshRefresh)return;
        nextMeshRefresh=Time.time+.23f;
        bool vertexChange=meshDirty,colorChange=meshDirty;meshDirty=false;
        for(int i=0;i<TreadCapacity;i++)
        {
            if(!saved[i].active)continue;
            float age=Time.time-saved[i].time;
            var col=saved[i].color;int v=i*VertsPerStamp;
            if(age>=MarkLife)
            {
                saved[i].active=false;activeStamps--;col.a=0;
                for(int j=0;j<VertsPerStamp;j++){vertices[v+j]=Vector3.zero;colors[v+j]=col;}
                vertexChange=colorChange=true;
            }
            else if(age>MarkLife-8f)
            {
                col.a=(byte)Mathf.RoundToInt(saved[i].color.a*Mathf.Clamp01((MarkLife-age)/8f));
                if(col.a!=colors[v].a){for(int j=0;j<VertsPerStamp;j++)colors[v+j]=col;colorChange=true;}
            }
        }
        if(vertexChange){
            marks.vertices=vertices;
            // Fixed capacity stores unused/expired stamps as zero vertices. A full
            // RecalculateBounds includes world origin even for distant vehicles.
            // Bound only active triangles so HDRP can cull the whole tread batch.
            Bounds bounds=default;bool first=true;
            for(int i=0;i<TreadCapacity;i++)if(saved[i].active){
                int v=i*VertsPerStamp;
                for(int j=0;j<VertsPerStamp;j++){
                    if(first){bounds=new Bounds(vertices[v+j],Vector3.zero);first=false;}
                    else bounds.Encapsulate(vertices[v+j]);
                }
            }
            if(!first)bounds.Expand(.03f);
            marks.bounds=bounds;
        }
        if(colorChange)marks.colors32=colors;
        markRenderer.enabled=activeStamps>0;
    }
}
