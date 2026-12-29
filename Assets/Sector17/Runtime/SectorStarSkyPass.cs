using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    // Camera-only. The owner inserts this BEFORE the moon in the same AfterOpaqueAndSky
    // volume; HDRP then composites the real fog, volumetric clouds and transparents.
    [Serializable]
    internal sealed class SectorStarSkyPass : CustomPass
    {
        internal const int FieldStars=11264, BandStars=11264, CatalogueSize=FieldStars+BandStars;
        internal const double WavePeriod=192.0, SiderealPeriod=86164.1;
        const string ShaderPath="Sector17/SectorStarSky";
        static readonly int SkyState=Shader.PropertyToID("_S17StarState");
        [NonSerialized] Camera eye;
        [NonSerialized] Material material;
        [NonSerialized] bool attempted,stopped;
        internal bool Ready=>material;
        internal float Visibility {get; private set;}
        internal int DrawnFrames {get; private set;}
        internal int LastDrawCount {get; private set;}

        internal static SectorStarSkyPass Create(Camera owner)
        {
            var pass=new SectorStarSkyPass{eye=owner,name="Sector17 | procedural Milky Way and stars",
                targetColorBuffer=TargetBuffer.Camera,targetDepthBuffer=TargetBuffer.Camera};
            pass.Prepare();
            return pass;
        }
        void Prepare()
        {
            if(attempted||stopped||!eye)return;
            attempted=true;
            var shader=Resources.Load<Shader>(ShaderPath);
            if(shader&&shader.isSupported)material=CoreUtils.CreateEngineMaterial(shader);
            if(!material)Debug.LogWarning("Sector17: procedural star shader unavailable; ordinary sky retained.");
        }
        internal static float NightVisibility(bool openSky,float darkness,float clarity,float transmission)
        {
            if(!openSky)return 0;
            // Do not light up a daytime or civil-twilight sky. The brighter stars
            // become legible first as the entire field lifts above its background.
            var night=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,1f,darkness));
            return night*Mathf.Lerp(.20f,1f,Mathf.Clamp01(clarity))*Mathf.Clamp01(transmission);
        }
        internal void Evaluate(bool openSky,float darkness,float clarity,float transmission)
        {
            Visibility=NightVisibility(openSky,darkness,clarity,transmission);
        }
        // Wrap in double before conversion; wave harmonics are integers so no wrap jump.
        internal static float Phase(double t,double period)
            => (float)((t/period-Math.Floor(t/period))*(2.0*Math.PI));
        protected override void Setup(ScriptableRenderContext context,CommandBuffer cmd)=>Prepare();
        protected override void Execute(CustomPassContext ctx)
        {
            if(stopped||!eye||ctx.hdCamera.camera!=eye)return;
            LastDrawCount=0;
            if(Visibility<=.0001f||!material||eye.orthographic)return;
            double seconds=Time.unscaledTimeAsDouble;
            float rotation=Phase(seconds,SiderealPeriod);
            var pb=ctx.propertyBlock;
            pb.SetVector(SkyState,new Vector4(Visibility,Phase(seconds,WavePeriod),Mathf.Sin(rotation),Mathf.Cos(rotation)));
            CoreUtils.SetRenderTarget(ctx.cmd,ctx.cameraColorBuffer,ctx.cameraDepthBuffer);
            // One fullscreen triangle for faint galactic dust, then a small analytic
            // PSF triangle per star. No texture, mesh, per-star object, or per-frame CPU catalogue.
            ctx.cmd.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,
                3*(1+CatalogueSize),1,pb);
            DrawnFrames++;LastDrawCount=1;
        }
        protected override void Cleanup()
        {
            CoreUtils.Destroy(material);material=null;attempted=false;LastDrawCount=0;
        }
        internal void Shutdown(){stopped=true;eye=null;Visibility=0;Cleanup();}
    }
}
