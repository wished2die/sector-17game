using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Sector17.Editor
{
    /// <summary>Repeatable import of exactly five documented real models and recorded sounds.
    /// Does not access the live scene, change gameplay colliders, or modify any unrelated prefab.</summary>
    public static partial class SCPVisualAssetImporter049
    {
        const string Models="Assets/Models/SCP/", Audio="Assets/Audio/SCP/", Prefabs="Assets/Prefabs/SCP/", BankPath="Assets/Resources/Sector17/ScpVisualBank.asset";
        static readonly string[] Codes={"173","049","106","939","049-2"};
        static readonly float[] Heights={1.9f,1.9f,1.9f,1.42f,1.9f};
        static readonly int[] Triangles={18999,52000,32996,39879,36000};
        [Serializable] sealed class SlotFile { public Slot[] slots; }
        [Serializable] sealed class Slot
        {
            public string slot,originalSlot,BaseColor,Normal,MaskHDRP;
            public float[] BaseColorValue;
            public float RoughnessValue=.65f, MetallicValue, EmissionStrength;
            public string ShadowMode;
            public float ShadowAlpha=1f;
        }
        static void Require(bool ok,string detail) { if(!ok)throw new InvalidOperationException("SCP049 import: "+detail); }
        static string Folder(string code)=>Models+code+"/";
        static string FileCode(string code)=>"SCP"+code;
        static void EnsureFolder(string path)
        {
            path=path.TrimEnd('/'); if(AssetDatabase.IsValidFolder(path))return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
        static Texture2D ImportMap(string folder,string name,bool color,bool normal,bool mask)
        {
            if(string.IsNullOrEmpty(name))return null;
            string path=folder+name;Require(File.Exists(path),"actual texture file "+path);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var i=AssetImporter.GetAtPath(path) as TextureImporter;Require(i!=null,"texture importer "+path);
            var kind=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            var alpha=mask?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
            bool change=i.textureType!=kind||i.sRGBTexture!=color||i.alphaSource!=alpha||i.alphaIsTransparency||i.isReadable||!i.mipmapEnabled||i.maxTextureSize!=2048||i.wrapMode!=TextureWrapMode.Repeat||i.filterMode!=FilterMode.Trilinear||i.anisoLevel!=4||i.textureCompression!=TextureImporterCompression.CompressedHQ||(normal&&(i.convertToNormalmap||i.flipGreenChannel));
            if(change)
            {
                i.textureType=kind;i.sRGBTexture=color;i.alphaSource=alpha;i.alphaIsTransparency=false;i.isReadable=false;
                i.mipmapEnabled=true;i.maxTextureSize=2048;i.wrapMode=TextureWrapMode.Repeat;i.filterMode=FilterMode.Trilinear;i.anisoLevel=4;
                i.textureCompression=TextureImporterCompression.CompressedHQ;
                if(normal){i.convertToNormalmap=false;i.flipGreenChannel=false;}
                i.SaveAndReimport();
            }
            var map=AssetDatabase.LoadAssetAtPath<Texture2D>(path);Require(map&&map.width>1&&map.height>1,"usable map "+path);return map;
        }
        static void SetFloat(Material m,string property,float value){if(m.HasProperty(property))m.SetFloat(property,value);}
        static Color ColorOf(float[] c)=>c!=null&&c.Length>=3?new Color(c[0],c[1],c[2],c.Length>3?c[3]:1):Color.white;
        static Dictionary<string,Material> CreateMaterials(string code)
        {
            string folder=Folder(code), dir=folder+"Materials/";EnsureFolder(dir);
            var file=JsonUtility.FromJson<SlotFile>("{\"slots\":"+File.ReadAllText(folder+"materials.json")+"}");
            Require(file!=null&&file.slots!=null&&file.slots.Length>0,"material slot manifest "+code);
            var lit=Shader.Find("HDRP/Lit");Require(lit&&lit.isSupported,"HDRP Lit shader");
            var material=new Dictionary<string,Material>(StringComparer.Ordinal);
            foreach(var s in file.slots)
            {
                var b=ImportMap(folder,s.BaseColor,true,false,false);var n=ImportMap(folder,s.Normal,false,true,false);var mask=ImportMap(folder,s.MaskHDRP,false,false,true);
                var path=dir+s.slot+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m){m=new Material(lit){name=s.slot};AssetDatabase.CreateAsset(m,path);}else m.shader=lit;
                m.SetColor("_BaseColor",b?Color.white:ColorOf(s.BaseColorValue));
                m.SetTexture("_BaseColorMap",b);m.SetTexture("_NormalMap",n);m.SetTexture("_MaskMap",mask);
                SetFloat(m,"_NormalScale",1f);SetFloat(m,"_NormalMapSpace",0f);SetFloat(m,"_UVBase",0f);
                SetFloat(m,"_Metallic",mask?0:Mathf.Clamp01(s.MetallicValue));SetFloat(m,"_Smoothness",mask?.5f:1f-Mathf.Clamp01(s.RoughnessValue));
                SetFloat(m,"_MetallicRemapMin",0);SetFloat(m,"_MetallicRemapMax",1);SetFloat(m,"_AORemapMin",0);SetFloat(m,"_AORemapMax",1);SetFloat(m,"_SmoothnessRemapMin",0);SetFloat(m,"_SmoothnessRemapMax",1);
                if(m.HasProperty("_UVMappingMask"))m.SetVector("_UVMappingMask",new Vector4(1,0,0,0));
                // No emitted light from source creature eyes, including 939's removed eyes.
                if(m.HasProperty("_EmissiveColor"))m.SetColor("_EmissiveColor",Color.black);
                if(m.HasProperty("_EmissiveColorLDR"))m.SetColor("_EmissiveColorLDR",Color.black);
                if(m.HasProperty("_EmissiveColorMap"))m.SetTexture("_EmissiveColorMap",null);
                ApplyShadowMaterialMode(m,s);
                m.EnableKeyword("_DISABLE_DECALS");HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
                material.Add(s.slot,m);
            }
            AssetDatabase.SaveAssets();return material;
        }
        static string ClipTail(string n)
        {
            int p=n.LastIndexOf('|');if(p>=0)n=n.Substring(p+1);
            int colon=n.LastIndexOf(':');if(colon>=0)n=n.Substring(colon+1);
            return n.Trim().ToLowerInvariant();
        }
        static bool Loop(string name)=>new[]{"idle","walk","run","trot"}.Contains(ClipTail(name));
        static void ConfigureModel(string path,bool rigged,Dictionary<string,Material> mats)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var i=AssetImporter.GetAtPath(path) as ModelImporter;Require(i!=null,"FBX model importer "+path);
            var mode=rigged?ModelImporterAnimationType.Generic:ModelImporterAnimationType.None;
            bool changed=i.animationType!=mode||i.importAnimation!=rigged||i.addCollider||i.importCameras||i.importLights||i.optimizeGameObjects||i.isReadable||!i.bakeAxisConversion||i.globalScale!=1f||i.importNormals!=ModelImporterNormals.Import||i.importTangents!=ModelImporterTangents.CalculateMikk;
            i.animationType=mode;i.importAnimation=rigged;i.addCollider=false;i.importCameras=false;i.importLights=false;i.optimizeGameObjects=false;i.isReadable=false;i.bakeAxisConversion=true;i.globalScale=1f;
            i.importNormals=ModelImporterNormals.Import;i.importTangents=ModelImporterTangents.CalculateMikk;
            if(rigged&&i.avatarSetup!=ModelImporterAvatarSetup.CreateFromThisModel){i.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;changed=true;}
            var remaps=i.GetExternalObjectMap();
            foreach(var pair in mats)
            {
                var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),pair.Key);
                if(!remaps.TryGetValue(id,out var old)||old!=pair.Value){i.AddRemap(id,pair.Value);changed=true;}
            }
            if(changed)i.SaveAndReimport();
            if(!rigged)return;
            var clips=i.clipAnimations;if(clips==null||clips.Length==0)clips=i.defaultClipAnimations;
            Require(clips!=null&&clips.Length>0,"actual imported animation stacks "+path);
            bool clipChange=i.clipAnimations.Length==0;
            foreach(var clip in clips){bool loop=Loop(clip.name);if(clip.loopTime!=loop||clip.loopPose!=loop){clip.loopTime=loop;clip.loopPose=loop;clipChange=true;}}
            if(clipChange){i.clipAnimations=clips;i.SaveAndReimport();}
        }
        static AnimationClip Pick(AnimationClip[] clips,params string[] candidates)
        {
            foreach(var n in candidates){var clip=clips.FirstOrDefault(c=>ClipTail(c.name)==n);if(clip)return clip;}
            return null;
        }
        static AnimatorController Animation(string code,string fbx,SCPVisualActor actor)
        {
            var clips=AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__",StringComparison.Ordinal)).ToArray();
            var states=new Dictionary<string,AnimationClip>{["Idle"]=Pick(clips,"idle"),["Walk"]=Pick(clips,"walk","trot"),["Run"]=Pick(clips,"run","trot"),["Attack"]=Pick(clips,"attack","bite","bark","scream"),["Hug"]=Pick(clips,"hug"),["Retreat"]=Pick(clips,"retreat")};
            Require(states["Walk"],"real walking clip "+code+" available: "+string.Join(", ",clips.Select(c=>c.name)));
            actor.hasIdle=states["Idle"];actor.hasWalk=states["Walk"];actor.hasRun=states["Run"];actor.hasAttack=states["Attack"];actor.hasHug=states["Hug"];actor.hasRetreat=states["Retreat"];
            string path=Folder(code)+FileCode(code)+".controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm=controller.layers[0].stateMachine;
            foreach(var existing in sm.states)sm.RemoveState(existing.state);
            AnimatorState first=null;
            foreach(var pair in states)
            {
                if(!pair.Value)continue;
                var st=sm.AddState(pair.Key);st.motion=pair.Value;st.writeDefaultValues=true;
                if(first==null||pair.Key=="Idle")first=st;
            }
            sm.defaultState=first;EditorUtility.SetDirty(controller);EditorUtility.SetDirty(sm);
            Debug.Log("SCP049 clips "+code+": "+string.Join(", ",states.Where(k=>k.Value).Select(k=>k.Key+"="+k.Value.name)));
            return controller;
        }
        static AudioSource Emitter(Transform root,string label,float y,float max,float volume)
        {
            var go=new GameObject(label);go.transform.SetParent(root,false);go.transform.localPosition=Vector3.up*y;
            var src=go.AddComponent<AudioSource>();src.playOnAwake=false;src.loop=false;src.spatialBlend=1;src.rolloffMode=AudioRolloffMode.Linear;
            src.minDistance=1.2f;src.maxDistance=max;src.dopplerLevel=0;src.volume=volume;src.priority=128;return src;
        }
        static AudioClip AudioClipFile(string name)=>AudioClipFile(name,48000);
        static AudioClip AudioClipFile(string name,int expectedRate)
        {
            string path=Audio+name+".wav";Require(File.Exists(path)&&new FileInfo(path).Length>10000,"real WAV "+path);
            var i=AssetImporter.GetAtPath(path) as AudioImporter;Require(i!=null,"audio importer "+path);
            var s=i.defaultSampleSettings;bool changed=i.forceToMono!=true||s.loadType!=AudioClipLoadType.DecompressOnLoad||s.compressionFormat!=AudioCompressionFormat.PCM||s.sampleRateSetting!=AudioSampleRateSetting.PreserveSampleRate;
            if(changed){i.forceToMono=true;s.loadType=AudioClipLoadType.DecompressOnLoad;s.compressionFormat=AudioCompressionFormat.PCM;s.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;i.defaultSampleSettings=s;i.SaveAndReimport();}
            var c=AssetDatabase.LoadAssetAtPath<AudioClip>(path);Require(c&&c.channels==1&&c.frequency==expectedRate&&c.samples>6000,"decoded mono "+expectedRate+"Hz actual clip "+path);return c;
        }
        static AudioClip[] Clips(params string[] names)=>names.Select(name=>AudioClipFile(name)).ToArray();
        static void AudioBank(SCPVisualRegistry.Entry e)
        {
            switch(e.code)
            {
                case "173":e.stepSounds=Clips("scp173_stone_scrape","scp173_stone_scrape_2");break;
                case "049":e.stepSounds=Clips("scp049_step_1","scp049_step_2","scp049_step_3");e.attackSounds=Clips("scp049_grunt");break;
                case "106":e.voiceSounds=Clips("scp106_breath","scp106_breath_2");break;
                case "939":e.stepSounds=Clips("scp939_step_1","scp939_step_2","scp939_step_3");e.voiceSounds=Clips("scp939_growl","scp939_growl_2");e.attackSounds=e.voiceSounds;break;
                case "049-2":e.voiceSounds=Clips("scp049_2_groan","scp049_2_groan_2");e.attackSounds=e.voiceSounds;break;
                case "682":e.voiceSounds=new[]{AudioClipFile("682Growl",44100)};e.attackSounds=new[]{AudioClipFile("682Hiss",44100)};break;
                case "1048-A":e.attackSounds=new[]{AudioClipFile("1048AShriek",44100)};break;
            }
        }
        // Renderer.bounds on a skinned model is an animation/culling envelope, not the actual rest mesh.
        // Measure baked vertices at the real imported rest pose, with world transform applied once.
        static Bounds ActualBounds(Renderer renderer,Mesh mesh)
        {
            if(renderer is SkinnedMeshRenderer skin)
            {
                var baked=new Mesh();
                try
                {
                    // Unity's imported doctor has a 0.01 renderer/root-bone scale; using false
                    // produces already-scaled vertices there, then TransformPoint scales again.
                    // true returns actual renderer-local vertices for this FBX hierarchy.
                    skin.BakeMesh(baked,true);
                    var vertices=baked.vertices;
                    Require(vertices.Length>0,"baked rest pose has vertices "+renderer.name);
                    var result=new Bounds(renderer.transform.TransformPoint(vertices[0]),Vector3.zero);
                    for(int i=1;i<vertices.Length;i++)result.Encapsulate(renderer.transform.TransformPoint(vertices[i]));
                    return result;
                }
                finally {Object.DestroyImmediate(baked);}
            }
            var local=mesh.bounds;var lo=local.min;var hi=local.max;
            var bounds=new Bounds(renderer.transform.TransformPoint(lo),Vector3.zero);
            for(int i=0;i<8;i++)bounds.Encapsulate(renderer.transform.TransformPoint(new Vector3((i&1)==0?lo.x:hi.x,(i&2)==0?lo.y:hi.y,(i&4)==0?lo.z:hi.z)));
            return bounds;
        }
        static SCPVisualRegistry.Entry Prefab(string code,float height,int expected)
        {
            string fbx=Folder(code)+FileCode(code)+".fbx";Require(File.Exists(fbx),"real licensed FBX "+fbx);
            bool rigged=code!="173";var mats=CreateMaterials(code);ConfigureModel(fbx,rigged,mats);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);Require(model,"imported model "+code);
            var root=new GameObject(FileCode(code)+"_Visual");
            try
            {
                // Actual Unity front/back review confirmed these five FBX face -Z. A separate
                // visual-only yaw pivot maps them onto Creature.transform.forward (+Z) without
                // disturbing the source FBX root axis compensation, animation, or hitbox.
                var facing=new GameObject("Visual facing +Z");facing.transform.SetParent(root.transform,false);
                facing.transform.localRotation=Quaternion.Euler(0,180,0);
                var vis=(GameObject)PrefabUtility.InstantiatePrefab(model,facing.transform);Require(vis,"FBX nested model "+code);
                // Preserve the imported axis/scale compensation. Ground-centering is already authored
                // in the source FBX; never erase Blender's -90-degree Z-up conversion.
                vis.transform.localPosition=model.transform.localPosition;
                vis.transform.localRotation=model.transform.localRotation;
                vis.transform.localScale=model.transform.localScale;
                int tri=0,renderers=0;bool gotBounds=false;Bounds bounds=default;var used=new HashSet<string>();
                foreach(var renderer in vis.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh mesh=renderer is SkinnedMeshRenderer skin?skin.sharedMesh:renderer.TryGetComponent<MeshFilter>(out var filter)?filter.sharedMesh:null;
                    if(!mesh||mesh.vertexCount==0)continue;renderers++;
                    for(int i=0;i<mesh.subMeshCount;i++)tri+=(int)(mesh.GetIndexCount(i)/3);
                    var a=renderer.sharedMaterials;
                    for(int k=0;k<a.Length;k++)
                    {
                        string slot=a[k]?a[k].name:"";Material m=null;
                        if(!mats.TryGetValue(slot,out m)&&mats.Count==1)m=mats.Values.First();
                        Require(m,"named real material binding "+code+" / "+slot);a[k]=m;used.Add(m.name);
                    }
                    renderer.sharedMaterials=a;
                    var real=ActualBounds(renderer,mesh);if(!gotBounds){bounds=real;gotBounds=true;}else bounds.Encapsulate(real);
                }
                Require(renderers>0&&gotBounds&&Math.Abs(tri-expected)<10&&tri<100000,"triangle count "+code+" "+tri);
                // 939's eye geometry was deliberately deleted. Unity removes its unused, zero-face
                // slot; every actual renderer slot is already matched above, and all other expected
                // source materials must remain present. Never accept arbitrary missing material slots.
                bool onlyRemovedEyes=code=="939"&&mats.Count-used.Count==1&&mats.ContainsKey("SCP939__Eye_Fire")&&!used.Contains("SCP939__Eye_Fire");
                Require(used.Count==mats.Count||onlyRemovedEyes,"all used material slots explicitly bound "+code);
                Require(bounds.size.y>height*.87f&&bounds.size.y<height*1.13f&&Mathf.Abs(bounds.min.y)<.13f,"actual rest size/ground origin "+code+" "+bounds.size+" bottom "+bounds.min.y+" imported Euler "+vis.transform.localEulerAngles);
                // Only a tiny measured residual pivot correction, never rescale the visual or collider.
                float bottom=bounds.min.y;
                vis.transform.localPosition-=Vector3.up*bottom;
                bounds.center-=Vector3.up*bottom;
                Debug.Log("SCP049 rest-pose dimensions "+code+" "+bounds.size+" ground correction "+bottom+" source Euler "+vis.transform.localEulerAngles);
                Require(root.GetComponentsInChildren<Collider>(true).Length==0&&root.GetComponentsInChildren<Rigidbody>(true).Length==0,"visual cannot add duplicate gameplay collision "+code);
                var actor=root.AddComponent<SCPVisualActor>();actor.sourceCode=code;
                if(rigged)
                {
                    var animator=vis.GetComponentInChildren<Animator>(true);Require(animator&&animator.avatar&&animator.avatar.isValid,"generic valid rig "+code);
                    actor.animator=animator;animator.runtimeAnimatorController=Animation(code,fbx,actor);animator.applyRootMotion=false;
                    animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
                }
                ConfigureShadowRenderers(code,vis,actor);
                actor.footSource=Emitter(root.transform,"Recorded steps",.18f,17f,1f);
                actor.voiceSource=Emitter(root.transform,"Recorded voice",height*.72f,15f,1f);
                var path=Prefabs+FileCode(code)+".prefab";var prefab=PrefabUtility.SaveAsPrefabAsset(root,path);Require(prefab,"visual prefab "+path);
                var entry=new SCPVisualRegistry.Entry{code=code,prefab=prefab,modelHeight=height,animated=rigged};AudioBank(entry);
                Debug.Log("SCP049 REAL ASSET PASS "+code+" tris="+tri+" size="+bounds.size+" materials="+used.Count+" recorded="+(entry.stepSounds.Length+entry.voiceSounds.Length+entry.attackSounds.Length));
                return entry;
            }
            finally {Object.DestroyImmediate(root);}
        }
        [MenuItem("Sector17/SCP/Import verified 0.49 visual bank")]
        public static void Build()
        {
            EnsureFolder(Prefabs);EnsureFolder(Models);EnsureFolder(Audio);EnsureFolder("Assets/Resources/Sector17");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var entries=new List<SCPVisualRegistry.Entry>();
            for(int i=0;i<Codes.Length;i++)entries.Add(Prefab(Codes[i],Heights[i],Triangles[i]));
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            if(!bank){bank=ScriptableObject.CreateInstance<SCPVisualRegistry>();AssetDatabase.CreateAsset(bank,BankPath);}
            // Exactly these five are updated; preserve other registry entries if a later patch has added them.
            if(bank.entries!=null)entries.AddRange(bank.entries.Where(e=>e!=null&&!Codes.Contains(e.code)));
            bank.entries=entries.ToArray();EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            Debug.Log("SCP049 baked visual/audio bank ready: five real prefabs; other entries preserved.");
        }
    }
}
