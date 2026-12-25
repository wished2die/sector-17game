using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17.EditorTools
{
    /// <summary>
    /// Refines the single released campfire using the existing scanned fuel mesh and licensed
    /// photographic flame, ember and CC0 smoke art. No scene/gameplay/audio/light ownership changes.
    /// </summary>
    public static class RustCampfireRefinement
    {
        const string PrefabPath="Assets/Resources/Sector17/RustCampfire.prefab";
        static readonly string[] LogNames={"Scanned charred crossed log 0","Scanned charred crossed log 1","Scanned charred crossed log 2"};
        [MenuItem("Tools/Sector 17/Rust VFX/Refine campfire only")]
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Refine(root);
                if(!PrefabUtility.SaveAsPrefabAsset(root,PrefabPath))throw new IOException("Unable to save campfire prefab.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            Debug.Log("[FireVfxNext] Existing scanned ring/logs; four bounded layers, retained literal audio/light and collision.");
        }

        internal static void Refine(GameObject root)
        {
            var rig=root.GetComponent<RustCampfire>();
            if(!rig||!rig.HotRoot||!rig.Flame||!rig.SecondaryFlame||!rig.Embers||!rig.Smoke||!rig.Glow)
                throw new InvalidDataException("Released campfire references missing; no replacement performed.");
            if(root.GetComponentsInChildren<ParticleSystem>(true).Length!=4 ||
                root.GetComponentsInChildren<AudioSource>(true).Length!=1 ||
                root.GetComponentsInChildren<Light>(true).Length!=1)
                throw new InvalidDataException("Campfire must own four particles, one real sound, and one light.");
            var audio=root.GetComponentInChildren<AudioSource>(true);
            if(!audio.clip || audio.clip.length<=0 || !audio.loop)
                throw new InvalidDataException("The released fire crackle recording is missing.");
            var all=root.GetComponentsInChildren<Transform>(true);
            var logs=LogNames.Select(n=>all.SingleOrDefault(t=>t.name==n)).ToArray();
            if(logs.Any(x=>!x))throw new InvalidDataException("Original scanned crossed logs missing.");
            var coals=all.Where(t=>t.name.StartsWith("Scanned charcoal chunk ",StringComparison.Ordinal)).ToArray();
            if(coals.Length!=7)throw new InvalidDataException("Original charcoal scans missing.");
            // The 3.051 m licensed timber scan forms real uneven 0.65–0.80m split fuel.
            // Offset ends, overlap naturally, and tip pieces inward instead of three identical flat layers.
            SetFuel(logs[0],new Vector3(-.052f,.13f,.019f),new Vector3(3,14,9),new Vector3(.255f,.36f,.42f));
            SetFuel(logs[1],new Vector3(.038f,.20f,-.027f),new Vector3(-8,87,-6),new Vector3(.236f,.42f,.34f));
            SetFuel(logs[2],new Vector3(.018f,.245f,.042f),new Vector3(7,149,-11),new Vector3(.215f,.31f,.40f));
            for(int i=0;i<coals.Length;i++)
            {
                float a=i*2.39996323f,r=.07f+((i*3)%7)*.028f;
                coals[i].localPosition=new Vector3(Mathf.Cos(a)*r,.102f+(i%3)*.016f,Mathf.Sin(a)*r);
                coals[i].localRotation=Quaternion.Euler(13*i,i*73,12*(i%3)-7);
                coals[i].localScale=new Vector3(.071f+(i%3)*.008f,.061f,.063f+(i%2)*.021f);
                Record(coals[i]);
            }
            // Only the irregular charcoal chunks glow now. The real wood stays naturally black, lit by
            // the existing shielded point light, instead of giving every whole log a plastic emissive tint.
            var coalRenderers=coals.SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>(true)).Cast<Renderer>().ToArray();
            if(coalRenderers.Length<7||coalRenderers.Any(r=>!r.sharedMaterial||!r.sharedMaterial.GetTexture("_BaseColorMap")))
                throw new InvalidDataException("Missing scanned charcoal materials.");
            rig.Configure(rig.HotRoot,rig.Glow,rig.Flame,rig.SecondaryFlame,rig.Embers,rig.Smoke,coalRenderers);
            EditorUtility.SetDirty(rig);
            Flame(rig.Flame,false);
            Flame(rig.SecondaryFlame,true);
            Embers(rig.Embers);
            Smoke(rig.Smoke);
        }

        static void SetFuel(Transform t,Vector3 position,Vector3 angles,Vector3 scale)
        {
            if(!t.GetComponentInChildren<MeshFilter>(true))throw new InvalidDataException("Missing real timber geometry.");
            t.localPosition=position;t.localRotation=Quaternion.Euler(angles);t.localScale=scale;
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r.sharedMaterial||!r.sharedMaterial.GetTexture("_NormalMap"))
                    throw new InvalidDataException("Licensed PBR timber missing.");
            }
            foreach(var c in t.GetComponentsInChildren<Collider>(true))
                if(c.enabled)throw new InvalidDataException("Decorative split log has an unexpected gameplay collider.");
            Record(t);
        }
        static void Record(UnityEngine.Object a)
        {if(PrefabUtility.IsPartOfPrefabInstance(a))PrefabUtility.RecordPrefabInstancePropertyModifications(a);EditorUtility.SetDirty(a);}

        static ParticleSystem.MinMaxCurve Range(float a,float b)=>new ParticleSystem.MinMaxCurve(a,b);
        static void Fade(ParticleSystem ps,GradientColorKey[] colors,GradientAlphaKey[] alpha)
        {
            var c=ps.colorOverLifetime;c.enabled=true;
            var g=new Gradient();g.SetKeys(colors,alpha);c.color=g;
        }
        static void Size(ParticleSystem ps,params Keyframe[] keys)
        {var s=ps.sizeOverLifetime;s.enabled=true;s.separateAxes=false;s.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(keys));}
        static void Turbulence(ParticleSystem ps,float strength,float frequency,float scroll)
        {
            var n=ps.noise;n.enabled=true;n.separateAxes=false;n.strength=strength;n.frequency=frequency;
            n.scrollSpeed=scroll;n.damping=true;n.octaveCount=2;n.octaveMultiplier=.45f;n.octaveScale=1.8f;
            n.quality=ParticleSystemNoiseQuality.Medium;n.positionAmount=1f;n.rotationAmount=.05f;n.sizeAmount=0f;
        }
        static void Begin(ParticleSystem ps,int capacity,float lifeMin,float lifeMax,float speedMin,float speedMax,float rate,float radius,float angle)
        {
            var m=ps.main;m.maxParticles=capacity;m.loop=true;m.playOnAwake=true;m.simulationSpace=ParticleSystemSimulationSpace.World;
            m.cullingMode=ParticleSystemCullingMode.Pause;
            m.startLifetime=Range(lifeMin,lifeMax);m.startSpeed=Range(speedMin,speedMax);
            var e=ps.emission;e.enabled=true;e.rateOverTime=rate;
            var s=ps.shape;s.enabled=true;s.shapeType=ParticleSystemShapeType.Cone;s.angle=angle;s.radius=radius;
            s.rotation=new Vector3(-90,0,0);
            var r=ps.GetComponent<ParticleSystemRenderer>();
            if(!r||!r.sharedMaterial||!r.sharedMaterial.GetTexture("_MainTex")||r.sharedMaterial.shader.name!="Sector17/HDRP/SoftRecordedParticles")
                throw new InvalidDataException("Expected real HDRP depth-faded texture on "+ps.name);
        }
        static void Flame(ParticleSystem ps,bool tips)
        {
            ps.transform.localPosition=tips?new Vector3(.015f,.37f,.015f):new Vector3(-.018f,.235f,-.02f);
            Begin(ps,tips?24:40,tips?.27f:.49f,tips?.61f:.87f,tips?.51f:.40f,tips?1.12f:.91f,tips?13f:22f,tips?.17f:.19f,tips?17f:11f);
            var m=ps.main;m.startSize3D=true;m.startSizeX=tips?Range(.15f,.31f):Range(.28f,.47f);
            m.startSizeY=tips?Range(.29f,.58f):Range(.49f,.81f);m.startSizeZ=.3f;
            m.startColor=Color.white;m.startRotation=Range(-.13f,.13f);
            Fade(ps,new[]{new GradientColorKey(new Color(1,.70f,.32f),0),new GradientColorKey(new Color(1,1,.76f),.22f),
                new GradientColorKey(new Color(1,.65f,.30f),.58f),new GradientColorKey(new Color(1,.29f,.08f),1)},
                new[]{new GradientAlphaKey(.0f,0),new GradientAlphaKey(tips?.63f:.84f,.10f),new GradientAlphaKey(.57f,.44f),new GradientAlphaKey(0,1)});
            Size(ps,new Keyframe(0,.52f),new Keyframe(.18f,.90f),new Keyframe(.55f,1.04f),new Keyframe(1,.62f));
            Turbulence(ps,tips?.41f:.28f,tips?2.3f:1.55f,.52f);
            Record(ps);Record(ps.transform);
        }
        static void Embers(ParticleSystem ps)
        {
            ps.transform.localPosition=new Vector3(0,.33f,0);
            Begin(ps,38,.68f,1.95f,.6f,1.55f,10f,.16f,25f);
            var m=ps.main;m.startSize3D=false;m.startSize=Range(.014f,.039f);m.startColor=Color.white;
            m.gravityModifier=.10f;m.startRotation=Range(0,6.283f);
            Fade(ps,new[]{new GradientColorKey(new Color(1,.94f,.62f),0),new GradientColorKey(new Color(1,.45f,.13f),.55f),
                    new GradientColorKey(new Color(.65f,.14f,.03f),1)},
                new[]{new GradientAlphaKey(.2f,0),new GradientAlphaKey(.98f,.10f),new GradientAlphaKey(.62f,.60f),new GradientAlphaKey(0,1)});
            Size(ps,new Keyframe(0,.65f),new Keyframe(.35f,1),new Keyframe(1,.2f));
            Turbulence(ps,.23f,1.75f,.36f);Record(ps);Record(ps.transform);
        }
        static void Smoke(ParticleSystem ps)
        {
            ps.transform.localPosition=new Vector3(.023f,.46f,.02f);
            Begin(ps,72,3.8f,6.6f,.37f,.79f,10f,.12f,12f);
            var m=ps.main;m.startColor=Color.white;m.startSize3D=false;m.startSize=Range(.25f,.53f);m.startRotation=Range(-3.14f,3.14f);
            Fade(ps,new[]{new GradientColorKey(new Color(.45f,.34f,.27f),0),new GradientColorKey(new Color(.42f,.43f,.45f),.24f),
                    new GradientColorKey(new Color(.64f,.65f,.68f),1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.34f,.14f),new GradientAlphaKey(.33f,.34f),
                    new GradientAlphaKey(.17f,.72f),new GradientAlphaKey(0,1)});
            Size(ps,new Keyframe(0,.58f),new Keyframe(.30f,1.45f),new Keyframe(.72f,2.50f),new Keyframe(1,3.30f));
            var drift=ps.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;
            drift.x=Range(.07f,.19f);drift.y=Range(.03f,.13f);drift.z=Range(-.09f,.12f);
            Turbulence(ps,.31f,.61f,.22f);
            var spin=ps.rotationOverLifetime;spin.enabled=true;spin.z=Range(-.17f,.17f);
            Record(ps);Record(ps.transform);
        }
    }
}
