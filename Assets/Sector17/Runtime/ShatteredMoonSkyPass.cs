using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    /// <summary>
    /// The approved V7 fractured satellite, rendered as genuine distant solid meshes.
    /// No world GameObjects, lights, shadow/RT casters, post-volume changes or probe
    /// radiance. Only the real player's color/depth target receives the sky presentation.
    /// </summary>
    [Serializable]
    internal sealed class ShatteredMoonSkyPass : CustomPass
    {
        internal const float Distance=15.1f, CycleSeconds=10f, LoopSeconds=90f, OrbitSeconds=1500f, BodyRadius=4.65f, FixedAltitude=27f;
        const float OuterRadius=8.65f, GlowRadius=8.4f;
        const string Resource="Sector17/ShatteredMoon/";
        static readonly int State=Shader.PropertyToID("_S17MoonState");
        static readonly int Phase=Shader.PropertyToID("_S17MoonPhase");
        static readonly int Orbit=Shader.PropertyToID("_S17MoonOrbit");
        static readonly int SlowLoop=Shader.PropertyToID("_S17MoonLoopPhase");
        static readonly int NightTone=Shader.PropertyToID("_S17MoonNightTone");
        static readonly int Albedo=Shader.PropertyToID("_LunarAlbedo");
        static readonly int Relief=Shader.PropertyToID("_LunarRelief");
        [NonSerialized] internal Camera Eye;
        [NonSerialized] Mesh stone, energy, haze;
        [NonSerialized] Material material;
        [NonSerialized] bool attempted, visible;
        [NonSerialized] Quaternion rotation;
        [NonSerialized] Vector3 direction;
        [NonSerialized] Vector4 display;
        internal bool Ready=>stone&&energy&&haze&&material;
        internal int OrbitalShardCount {get;private set;}
        [NonSerialized] float testOrbit=-1f,testPulse=-1f,testLoop=-1f;
        [NonSerialized] bool qaLegacyTone=false,qaSuppressEnergy=false;
        internal float LastLoopPhase {get;private set;}
        internal void QALoop(float phase){if(SaveDisk.TestMode)testLoop=phase;}
        internal void QAUseLegacyTone(bool legacy){if(SaveDisk.TestMode)qaLegacyTone=legacy;}
        // Isolated actual A/B of the native cloud attenuation of violet current.
        internal void QASuppressEnergy(bool off){if(SaveDisk.TestMode)qaSuppressEnergy=off;}
        internal float LastOrbitPhase {get;private set;}
        internal void QAPulse(float phase){if(SaveDisk.TestMode)testPulse=phase;}
        internal void QAOrbit(float phase){if(SaveDisk.TestMode)testOrbit=phase;}
        internal bool Visible=>Ready&&visible;
        internal Vector3 Direction=>direction;
        internal int DrawnFrames {get;private set;}
        internal int ResourceGeneration {get;private set;}
        internal int LastDrawCount {get;private set;}
        internal int LastDepthResetCount {get;private set;}
        internal float Darkness=>display.x;
        internal float DisplayOpacity=>display.z;
        internal float EnergyGain=>display.w;

        /// <summary>Fixed eastern visual body; the real sun and zero-lux lunar light
        /// keep their original independent day/night simulation.</summary>
        static readonly Quaternion FixedEast=Quaternion.LookRotation(
            Vector3.right*Mathf.Cos(FixedAltitude*Mathf.Deg2Rad)+Vector3.up*Mathf.Sin(FixedAltitude*Mathf.Deg2Rad),Vector3.up);
        internal static Quaternion VisualRotation(float time)=>FixedEast;

        internal void Evaluate(bool skyVisible,float t,float darkness,float clarity,float transmission)
        {
            visible=skyVisible&&transmission>.001f;
            rotation=VisualRotation(t);
            direction=rotation*Vector3.forward;
            darkness=Mathf.Clamp01(darkness);clarity=Mathf.Clamp01(clarity);
            // A pale daytime satellite remains readable through atmospheric haze.
            // Night luminance is bounded, independent of the player's fixed EV.
            float opacity=Mathf.Lerp(.25f,.985f,darkness)*Mathf.Lerp(.52f,1f,clarity)*transmission;
            float glow=Mathf.Lerp(.085f,.78f,darkness)*Mathf.Lerp(.45f,1f,clarity)*transmission;
            display=new Vector4(darkness,clarity,opacity,glow);
        }

        internal static float PulsePhase(double seconds)=>(float)(seconds/CycleSeconds-Math.Floor(seconds/CycleSeconds));
        internal static float OrbitPhase(double seconds)=>(float)(seconds/OrbitSeconds-Math.Floor(seconds/OrbitSeconds));
        internal static float LoopPhase(double seconds)=>(float)(seconds/LoopSeconds-Math.Floor(seconds/LoopSeconds));

        // Explicit packed format emitted by the checked Blender export. Construct
        // both immutable Mesh buffers once, not on camera turns or during pulses.
        internal bool Prepare(Camera cam)
        {
            Eye=cam;
            if(attempted)return Ready;
            attempted=true;
            TextAsset blob=null, orbitBlob=null;
            try {
                var shader=Resources.Load<Shader>("Sector17/ShatteredMoon");
                var albedo=Resources.Load<Texture2D>(Resource+"LunarAlbedo");
                var relief=Resources.Load<Texture2D>(Resource+"LunarRelief");
                blob=Resources.Load<TextAsset>(Resource+"MoonGeometry");
                orbitBlob=Resources.Load<TextAsset>(Resource+"MoonOrbits");
                if(!shader||!shader.isSupported||!albedo||!relief||!blob||!orbitBlob)
                    throw new InvalidDataException("Shattered lunar shader, textures or geometry missing");
                using(var stream=new MemoryStream(blob.bytes,false))
                using(var b=new BinaryReader(stream)) {
                    if(b.ReadByte()!=(byte)'S'||b.ReadByte()!=(byte)'1'||b.ReadByte()!=(byte)'7'||b.ReadByte()!=(byte)'M'||b.ReadInt32()!=1)
                        throw new InvalidDataException("Unknown moon mesh format");
                    int nv=Count(b,700000),ns=Count(b,1800000),nf=Count(b,1800000),ne=Count(b,500000),ni=Count(b,1800000);
                    long expected=28L+32L*nv+4L*(ns+nf)+64L*ne+4L*ni;
                    if(expected!=stream.Length||ns%3!=0||nf%3!=0||ni%3!=0)throw new InvalidDataException("Invalid lunar asset length");
                    var positions=new Vector3[nv];var normals=new Vector3[nv];var uv=new Vector2[nv];
                    for(int i=0;i<nv;i++){positions[i]=Read3(b);normals[i]=Read3(b);uv[i]=new Vector2(b.ReadSingle(),b.ReadSingle());}
                    var si=ReadIndices(b,ns,nv);var fi=ReadIndices(b,nf,nv);
                    stone=new Mesh{name="Sector17 | V7 lunar rock LOD",indexFormat=IndexFormat.UInt32,vertices=positions,normals=normals,uv=uv,subMeshCount=2};
                    stone.SetIndices(si,MeshTopology.Triangles,0,false);stone.SetIndices(fi,MeshTopology.Triangles,1,false);
                    // Each independently authored orbital fragment contributes its local pivot
                    // and stable group ID. Static lunar pieces/interior rubble have zero IDs.
                    using(var os=new MemoryStream(orbitBlob.bytes,false))
                    using(var ob=new BinaryReader(os)){
                        if(ob.ReadUInt32()!=0x4F373153u||ob.ReadInt32()!=1||ob.ReadInt32()!=nv)
                            throw new InvalidDataException("Invalid lunar orbit map");
                        int groups=Count(ob,254);
                        if(os.Length!=16L+groups*12L+nv)throw new InvalidDataException("Invalid lunar orbit length");
                        var pivots=new Vector4[groups+1];
                        for(int k=1;k<=groups;k++){var p=Read3(ob);pivots[k]=new Vector4(p.x,p.y,p.z,k);}
                        var vertexOrbits=new List<Vector4>(nv);
                        for(int k=0;k<nv;k++){int id=ob.ReadByte();if(id>groups)throw new InvalidDataException("Invalid debris ID");vertexOrbits.Add(pivots[id]);}
                        stone.SetUVs(1,vertexOrbits);OrbitalShardCount=groups;
                    }
                    stone.bounds=new Bounds(Vector3.zero,Vector3.one*18f);stone.UploadMeshData(true);
                    var ep=new Vector3[ne];var u=new List<Vector4>(ne);
                    var d1=new List<Vector3>(ne);var d2=new List<Vector3>(ne);var d3=new List<Vector3>(ne);
                    for(int i=0;i<ne;i++){ep[i]=Read3(b);u.Add(new Vector4(b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle()));d1.Add(Read3(b));d2.Add(Read3(b));d3.Add(Read3(b));}
                    var ei=ReadIndices(b,ni,ne);
                    energy=new Mesh{name="Sector17 | V7 10s plasma tube LOD",indexFormat=IndexFormat.UInt32,vertices=ep};
                    energy.SetUVs(0,u);energy.SetUVs(1,d1);energy.SetUVs(2,d2);energy.SetUVs(3,d3);
                    energy.SetIndices(ei,MeshTopology.Triangles,0,false);
                    energy.bounds=new Bounds(Vector3.zero,Vector3.one*18f);energy.UploadMeshData(true);
                    // A tiny procedural scattering carrier (not a moon image); rock, shards
                    // and energy remain true meshes. The halo fades to zero before its edges.
                    haze=new Mesh{name="Sector17 | lunar scattering carrier",vertices=new[]{new Vector3(-GlowRadius,-GlowRadius,.45f),new Vector3(GlowRadius,-GlowRadius,.45f),new Vector3(GlowRadius,GlowRadius,.45f),new Vector3(-GlowRadius,GlowRadius,.45f)},uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},triangles=new[]{0,2,1,0,3,2}};
                    haze.UploadMeshData(true);
                    material=CoreUtils.CreateEngineMaterial(shader);
                    if(material.passCount!=5)throw new InvalidDataException("Invalid lunar shader passes");
                    material.SetTexture(Albedo,albedo);material.SetTexture(Relief,relief);
                    ResourceGeneration++;
                    Debug.Log($"SHATTERED_MOON_ASSET rockTris={(ns+nf)/3} plasmaTris={ni/3} passes=4+1 exact-far depth reset before-native-clouds cycle=10s outerLoop=90s shards={OrbitalShardCount} orbitalCycle=1500s");
                }
            }catch(Exception e){
                Debug.LogError("Sector17 shattered lunar presentation unavailable; retaining legacy sky disc: "+e.Message);
                Release();
            }finally{if(blob)Resources.UnloadAsset(blob);if(orbitBlob)Resources.UnloadAsset(orbitBlob);}
            return Ready;
        }

        static int Count(BinaryReader b,int maximum){int v=b.ReadInt32();if(v<=0||v>maximum)throw new InvalidDataException("Lunar buffer bounds");return v;}
        static Vector3 Read3(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        static int[] ReadIndices(BinaryReader b,int count,int maximum)
        {
            var a=new int[count];for(int i=0;i<count;i++){int v=b.ReadInt32();if(v<0||v>=maximum)throw new InvalidDataException("Invalid lunar triangle");a[i]=v;}return a;
        }

        protected override void Setup(ScriptableRenderContext context,CommandBuffer cmd){if(Eye&&!attempted)Prepare(Eye);}

        protected override void Execute(CustomPassContext ctx)
        {
            if(!Eye||ctx.hdCamera.camera!=Eye)return;
            LastDrawCount=0;LastDepthResetCount=0;
            if(!Visible||Eye.orthographic)return;
            // Conservative angular test includes the irregular debris and all loops.
            // Most forward player views avoid all three mesh draws entirely.
            float tan=Mathf.Tan(Eye.fieldOfView*Mathf.Deg2Rad*.5f);
            float cone=Mathf.Atan(tan*Mathf.Sqrt(1f+Eye.aspect*Eye.aspect))+Mathf.Atan(OuterRadius/Distance)+.025f;
            if(Vector3.Dot(Eye.transform.forward,direction)<Mathf.Cos(cone))return;
            var cmd=ctx.cmd;
            CoreUtils.SetRenderTarget(cmd,ctx.cameraColorBuffer,ctx.cameraDepthBuffer);
            var pb=ctx.propertyBlock;
            pb.SetVector(State,display);pb.SetFloat(NightTone,qaLegacyTone?0f:1f);
            pb.SetFloat(Phase,testPulse>=0f?testPulse:PulsePhase(Time.unscaledTimeAsDouble));
            LastLoopPhase=testLoop>=0f?testLoop:LoopPhase(Time.unscaledTimeAsDouble);
            pb.SetFloat(SlowLoop,LastLoopPhase);
            LastOrbitPhase=testOrbit>=0f?testOrbit:OrbitPhase(Time.unscaledTimeAsDouble);
            pb.SetFloat(Orbit,LastOrbitPhase);
            var matrix=Matrix4x4.TRS(Eye.transform.position+direction*Distance,rotation,Vector3.one);
            cmd.DrawMesh(haze,matrix,material,0,3,pb);
            cmd.DrawMesh(stone,matrix,material,0,0,pb);
            cmd.DrawMesh(stone,matrix,material,1,1,pb);
            if(!qaSuppressEnergy)cmd.DrawMesh(energy,matrix,material,0,2,pb);
            // The camera is now at true sky depth exactly where the lunar
            // geometry drew, so every native cloud is in front regardless of
            // the finite camera far clip. Color and other stencil bits untouched.
            cmd.DrawProcedural(Matrix4x4.identity,material,4,MeshTopology.Triangles,3,1,pb);
            LastDepthResetCount=1;
            LastDrawCount=qaSuppressEnergy?3:4;DrawnFrames++;
        }

        void Release(){CoreUtils.Destroy(stone);CoreUtils.Destroy(energy);CoreUtils.Destroy(haze);CoreUtils.Destroy(material);stone=null;energy=null;haze=null;material=null;OrbitalShardCount=0;}
        // HDRP invokes Cleanup when switching pipeline assets or disabling the volume.
        // Its own isSetup flag is reset; our resource-load guard must reset too.
        protected override void Cleanup(){Release();attempted=false;LastDrawCount=0;LastDepthResetCount=0;}
        // The owner may be destroyed before Setup ever executes; HDRP does not then
        // call CleanupPassInternal. Release the eager resources in either ordering.
        internal void Shutdown(){Eye=null;visible=false;Release();attempted=true;LastDrawCount=0;LastDepthResetCount=0;}
    }

}
