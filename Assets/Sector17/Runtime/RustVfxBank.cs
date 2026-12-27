using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    /// <summary>One shared asset bank; materials reference the original CC0 textures outside Resources.</summary>
    public sealed class RustVfxBank : ScriptableObject
    {
        public Material dust,dustVariant,exhaust,impact,smoke,ember,flame,tread;
        public GameObject campfire;
        static RustVfxBank current;
        public static RustVfxBank Current
        {
            get
            {
                if(!current)current=Resources.Load<RustVfxBank>("Sector17/RustVfxBank");
                return current;
            }
        }
        public bool Ready=>dust&&dustVariant&&exhaust&&impact&&smoke&&ember&&flame&&tread;
    }

    /// <summary>Shared bounded HDRP particle construction. World simulation keeps emitted dust behind the vehicle.</summary>
    public static class RustVfxParticles
    {
        public static ParticleSystem Create(Transform parent,string name,Material material,Vector3 position,int capacity,float life,
            float size,float speed,Color color,float rate,bool stretch=false)
        {
            var obj=new GameObject(name);obj.transform.SetParent(parent,false);obj.transform.localPosition=position;
            var ps=obj.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=rate>0;main.duration=5;main.playOnAwake=rate>0;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.scalingMode=ParticleSystemScalingMode.Shape;
            main.maxParticles=capacity;main.startLifetime=new ParticleSystem.MinMaxCurve(life*.72f,life*1.22f);
            main.startSize=new ParticleSystem.MinMaxCurve(size*.72f,size*1.12f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.7f,speed*1.3f);
            main.startRotation=new ParticleSystem.MinMaxCurve(-.35f,.35f);
            main.startColor=color;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=ps.emission;emission.enabled=rate>0;emission.rateOverTime=rate;
            var shape=ps.shape;shape.enabled=rate>0;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=23;shape.radius=.11f;
            shape.rotation=new Vector3(-90,0,0); // particle shape points up from the fire bed
            var lifetime=ps.colorOverLifetime;lifetime.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(
                new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.73f,.45f),new GradientAlphaKey(0,1)});
            lifetime.color=gradient;
            var sizing=ps.sizeOverLifetime;sizing.enabled=true;sizing.size=new ParticleSystem.MinMaxCurve(1,
                new AnimationCurve(new Keyframe(0,.35f),new Keyframe(.34f,.78f),new Keyframe(1,1.35f)));
            var renderer=obj.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.renderMode=stretch?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            renderer.velocityScale=stretch?.16f:0f;renderer.lengthScale=stretch?1.8f:1f;
            renderer.alignment=ParticleSystemRenderSpace.View;renderer.sortMode=ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.maxParticleSize=stretch?.09f:.48f;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            if(Application.isPlaying&&rate>0&&obj.activeInHierarchy)ps.Play();
            return ps;
        }

        public static void Emit(ParticleSystem ps,Vector3 position,Vector3 velocity,float size,float life,Color color,int count)
        {
            if(!ps||count<1)return;
            var ep=new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=size,startLifetime=life,startColor=color,
                applyShapeToPosition=false};
            ps.Emit(ep,Mathf.Min(count,ps.main.maxParticles));
        }
    }

    /// <summary>Ambient tint only for the particle surfaces, using the existing solar evaluation.</summary>
    public static class RustVfxLighting
    {
        static readonly int Daylight=Shader.PropertyToID("_S17VfxDaylight");
        static float previousDaylight=float.NaN;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            // Always publish the initial value, including domain-reload-disabled play sessions.
            previousDaylight=float.NaN;
            SetDaylight(1);
        }
        public static void SetDaylight(float daylight)
        {
            daylight=Mathf.Clamp01(daylight);
            // The one writer of this shader global. No tolerance/quantization or clock delay.
            if(previousDaylight==daylight)return;
            Shader.SetGlobalFloat(Daylight,daylight);
            previousDaylight=daylight;
        }
    }
}
