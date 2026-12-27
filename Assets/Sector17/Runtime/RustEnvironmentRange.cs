using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.AI;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Sector17
{
    /// <summary>Explicit opt-in range boot. The normal player never leaves Expedition and does not initialize this scene.</summary>
    internal static class RustEnvironmentLaunch
    {
        internal const string SceneName = "RustEnvironmentQA";
        static bool entered;
        internal static bool HasFlag(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
        internal static bool TryEnter()
        {
            if (entered || (!HasFlag("-sector17-rust-environment") && !HasFlag("-sector17-rust-environment-check") &&
                !HasFlag("-sector17-rust-player") && !HasFlag("-sector17-rust-player-check"))) return false;
            entered = true;
            if (!Application.CanStreamedLevelBeLoaded(SceneName))
            {
                Debug.LogError("Rust Environment QA is not included in this player.");
                if (HasFlag("-sector17-rust-environment-check")||HasFlag("-sector17-rust-player-check")) Application.Quit(1);
                return false;
            }
            SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            return true;
        }
    }

    /// <summary>Playable self-contained 300-metre verification range. No save, network, player preferences,
    /// or Expedition-world mutations occur here. Reuses the real production native nighttime HDRP path.</summary>
    public sealed partial class RustEnvironmentRange : MonoBehaviour
    {
        [SerializeField] Terrain terrain;
        [SerializeField] RustCarController pickup;
        [SerializeField] Camera gameCamera;
        [SerializeField] Light sun, campfire;
        [SerializeField] Transform camp, forest, props, flameSprite;
        [SerializeField] GameObject editorPreviewLighting;
        [SerializeField] Vector3 carStart, cameraOffset, focusOffset, flameScale;
        [SerializeField] int seed = 481731;
        [SerializeField] NavMeshData navMesh;
        [SerializeField] int navAgentType;
        [SerializeField] Vector3 navFrom,navTo;
        NavMeshDataInstance navInstance;
        MarkerState state;
        HdrpWorldLighting lighting;
        HDAdditionalLightData fireData;
        RustCampfire fireRig;
        AudioSource fireAudio, wind;
        Light[] headlamps;
        HDAdditionalLightData[] headlampData;
        bool configuredRays, freeView, hudHidden;
        Vector3 velocity;

        enum MarkerState { Uninitialized, Live, Faulted }

        public void SetSceneReferences(Terrain land, RustCarController car, Camera cam, Light daylight, Light fire,
            Transform campRoot, Transform forestRoot, Transform propRoot, Transform flame, GameObject preview, int worldSeed)
        {
            terrain = land; pickup = car; gameCamera = cam; sun = daylight; campfire = fire;
            camp = campRoot; forest = forestRoot; props = propRoot; flameSprite=flame; editorPreviewLighting = preview; seed = worldSeed;
            if(flameSprite)flameScale=flameSprite.localScale;
            carStart = pickup.transform.position;
            var flat = FlatHeading();
            cameraOffset = Quaternion.Inverse(flat) * (gameCamera.transform.position - carStart);
            focusOffset = Quaternion.Inverse(flat) * (gameCamera.transform.position + gameCamera.transform.forward * 16f - carStart);
        }

        public void SetNavigation(NavMeshData baked,int agentType,Vector3 from,Vector3 to)
        {
            navMesh=baked;navAgentType=agentType;navFrom=from;navTo=to;
        }

        void OnDestroy()
        {
            if(navInstance.valid)NavMesh.RemoveNavMeshData(navInstance);
        }

        Quaternion FlatHeading()
        {
            Vector3 f = pickup ? Vector3.ProjectOnPlane(pickup.transform.forward, Vector3.up) : Vector3.forward;
            return Quaternion.LookRotation(f.sqrMagnitude > .0001f ? f.normalized : Vector3.forward, Vector3.up);
        }

        internal void BindStream(Camera camera)
        {
            gameObject.AddComponent<RangeViewStream>().Bind(camera, forest, props);
        }

        void Start()
        {
            if (!terrain || !pickup || !gameCamera || !sun || !campfire || !camp || !forest || !props)
            { state = MarkerState.Faulted; Debug.LogError("RUST_ENVIRONMENT: missing generated scene references."); return; }

            BindStream(gameCamera);
            if (editorPreviewLighting) editorPreviewLighting.SetActive(false);
            if(navMesh)navInstance=NavMesh.AddNavMeshData(navMesh);
            // The authored edit-mode volume is removed; the actual gameplay lighting component drives Play.
            if (!gameCamera.GetComponent<AudioListener>()) gameCamera.gameObject.AddComponent<AudioListener>();
            gameCamera.tag = "MainCamera";
            var monitor=gameCamera.GetComponent<MonitorEffect>();if(!monitor)monitor=gameCamera.gameObject.AddComponent<MonitorEffect>();
            monitor.Pixels = 0; monitor.Vhs = 0; monitor.Helmet = false; monitor.NightVision = false; monitor.EdgeAA = true;
            HdrpNativeRayTracing.Bind(monitor);
            monitor.UseRays = true; // explicit DXR range only; never Save PlayerPrefs.

            var dummyArms = new GameObject("Range has no first-person arms");
            dummyArms.transform.SetParent(transform, false);
            var unusedFill = new GameObject("Unused held-light").AddComponent<Light>();
            unusedFill.transform.SetParent(transform, false);
            unusedFill.type = LightType.Point; unusedFill.enabled = false; unusedFill.range = .1f;
            lighting = gameObject.AddComponent<HdrpWorldLighting>();
            lighting.Init(gameCamera, sun, unusedFill, dummyArms.transform);
            lighting.Seed(seed);
            // Range-only broad reflection of the moonlit atmosphere beneath dense crowns.
            // No second sun/sky disc, no specular hotspot, no fake shadow or traced emission.
            // It is intentionally absent from Expedition and its native DXR exposure.
            var bounce=new GameObject("Range moonlit atmosphere diffuse bounce");
            bounce.transform.SetParent(transform,false);
            Vector3 fromCamera=Vector3.ProjectOnPlane(camp.position-gameCamera.transform.position,Vector3.up).normalized;
            bounce.transform.rotation=Quaternion.LookRotation((fromCamera+Vector3.down*.68f).normalized,Vector3.up);
            var ambient=bounce.AddComponent<Light>();ambient.type=LightType.Directional;ambient.lightUnit=LightUnit.Lux;
            ambient.intensity=.78f;ambient.color=new Color32(133,167,220,255);ambient.shadows=LightShadows.None;
            var fillData=ambient.GetComponent<HDAdditionalLightData>();if(!fillData)fillData=bounce.AddComponent<HDAdditionalLightData>();
            fillData.affectSpecular=false;fillData.interactsWithSky=false;fillData.volumetricDimmer=0f;

            fireRig=camp.GetComponentInChildren<RustCampfire>(true);
            if(!fireRig){state=MarkerState.Faulted;Debug.LogError("Range scanned campfire rig missing.");return;}
            fireRig.SetLit(true);fireData=fireRig.GlowData;fireAudio=fireRig.Crackle;
            wind = RealEnvironmentAudio.CreateNightWind(transform);
            if (wind && wind.clip) { wind.volume = .18f; wind.Play(); }
            RustFullAudioRuntime.ForRange(this,gameCamera.transform,true);
            RustTerrainAudioGrid.RegisterRange(terrain);
            RustRangeAudioProp.BindCamp(camp);

            // Keep the actual 0.47 pickup and controller. Toggle its front lamps only once if needed.
            if (!pickup.HeadlightsOn) pickup.ToggleHeadlights();
            var all = pickup.GetComponentsInChildren<Light>(true);
            var slots = new System.Collections.Generic.List<Light>();
            foreach (var l in all) if (l.type == LightType.Spot && l.enabled) slots.Add(l);
            headlamps = slots.ToArray();
            headlampData = new HDAdditionalLightData[headlamps.Length];
            for (int i = 0; i < headlamps.Length; i++)
            {
                var h=headlamps[i].GetComponent<HDAdditionalLightData>();if(!h)h=headlamps[i].gameObject.AddComponent<HDAdditionalLightData>();
                h.includeForRayTracing = true; h.volumetricDimmer = .30f; headlamps[i].lightUnit=LightUnit.Lumen;headlamps[i].intensity=1400f;headlamps[i].range=48f;
                headlamps[i].shadows = LightShadows.Soft;
                headlampData[i] = h;
            }
            ConfigureTracing(true);
            state = MarkerState.Live;
            Debug.Log("RUST_ENVIRONMENT: isolated terrain range initialized with the existing pickup and production lighting.");
            if(WantRustPlayer)
            {
                try{InitializeRangePlayer();}
                catch(Exception e)
                {
                    state=MarkerState.Faulted;Debug.LogError("RUST_PLAYER FAILED: "+e);
                    if(RustEnvironmentLaunch.HasFlag("-sector17-rust-player-check"))Application.Quit(1);
                }
            }
            else if (RustEnvironmentLaunch.HasFlag("-sector17-rust-environment-check")) StartCoroutine(VerifyRange());
        }

        void ConfigureTracing(bool force)
        {
            bool rays = HdrpNativeRayTracing.Enabled;
            if (!force && configuredRays == rays) return;
            configuredRays = rays;
            // RustCampfire owns its single traced light and temporal flicker.
            // Native shadows on the dominant two real light beams only; no simulated duplicate beam.
            foreach (var h in headlampData) if (h) HdrpWorldLighting.UpdateTracedShadows(h, rays);
        }

        void Update()
        {
            if (state != MarkerState.Live) return;
            // 20:25 game time: production moon is 20° above horizon, continuous physical sky + RTX Quality.
            lighting.Apply(true, false, false, false, false, false, (20*60+25)/1440f, 0f, 0f, 0f, 420f, 1f);
            ConfigureTracing(false);
            // The scanned fire rig owns actual flame/ember/smoke lifetimes and physical flicker.
            // No second light or synthetic flame.
            bool swap = false, goBack = false, toggleFire=false, toggleHud=false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null) { swap = k.cKey.wasPressedThisFrame; goBack = k.escapeKey.wasPressedThisFrame;toggleFire=k.eKey.wasPressedThisFrame;toggleHud=k.f1Key.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            swap = Input.GetKeyDown(KeyCode.C); goBack = Input.GetKeyDown(KeyCode.Escape);toggleFire=Input.GetKeyDown(KeyCode.E);toggleHud=Input.GetKeyDown(KeyCode.F1);
#endif
            if(toggleHud&&Application.isFocused){hudHidden=!hudHidden;if(rangePlayer&&rangePlayer.HUD)rangePlayer.HUD.SetHudHidden(hudHidden);}
            if (swap&&!rangePlayer) { freeView = !freeView; velocity = Vector3.zero; }
            if(toggleFire&&!rangePlayer&&fireRig&&Vector3.Distance(pickup.transform.position,camp.position)<=8.5f)fireRig.SetLit(!fireRig.IsLit);
            // This isolated tool never loads or writes an actual expedition save on exit.
            if(goBack)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            }
        }

        void OnGUI(){if(!hudHidden&&state==MarkerState.Live&&!rangePlayer&&fireRig&&Vector3.Distance(pickup.transform.position,camp.position)<=8.5f)GUI.Label(new Rect(18,Screen.height-48,450,30),fireRig.IsLit?"[E] Потушить костёр":"[E] Разжечь костёр");}

        void LateUpdate()
        {
            if (state != MarkerState.Live) return;
            if(flameSprite){
                Vector3 toCamera=Vector3.ProjectOnPlane(gameCamera.transform.position-flameSprite.position,Vector3.up);
                if(toCamera.sqrMagnitude>.0001f)flameSprite.rotation=Quaternion.LookRotation(toCamera.normalized,Vector3.up);
                float t=Time.unscaledTime;flameSprite.localScale=new Vector3(flameScale.x*(1f+.055f*Mathf.Sin(7.5f*t)),flameScale.y*(1f+.085f*Mathf.Sin(9.3f*t+.5f)),flameScale.z);
            }
            if(freeView||rangePlayer)return;
            Quaternion heading = FlatHeading();
            Vector3 p = pickup.transform.position;
            Vector3 desired = p + heading * cameraOffset;
            // Collision-safe follow while driving: preserve the authored initial composition.
            desired.y = Mathf.Max(desired.y, terrain.SampleHeight(desired) + terrain.transform.position.y + 1.65f);
            gameCamera.transform.position = Vector3.SmoothDamp(gameCamera.transform.position, desired, ref velocity, .22f);
            Vector3 look = p + heading * focusOffset - gameCamera.transform.position;
            if (look.sqrMagnitude > .01f)
                gameCamera.transform.rotation = Quaternion.Slerp(gameCamera.transform.rotation,
                    Quaternion.LookRotation(look, Vector3.up), 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        }

        IEnumerator VerifyRange()
        {
            // Use an ordinary visible DX12 player. Wait for imported texture loading, actual RT
            // camera frames and temporal denoising; never test only asset checkbox values.
            float until = Time.realtimeSinceStartup + 2.5f;
            do { yield return null; } while (Time.realtimeSinceStartup < until);
            int errors = 0;
            void Check(bool success, string label)
            { if (success) Debug.Log("RUST_ENVIRONMENT OK: " + label); else { errors++; Debug.LogError("RUST_ENVIRONMENT FAILED: " + label); } }
            var td = terrain.terrainData;var groundCollider=terrain.GetComponent<TerrainCollider>();
            Check(td && Mathf.Abs(td.size.x-300)<.01f && Mathf.Abs(td.size.z-300)<.01f &&
                groundCollider && groundCollider.terrainData == td, "actual 300×300 metre TerrainData and TerrainCollider");
            bool pbr = td && td.terrainLayers.Length >= 3;
            if (pbr) foreach (var layer in td.terrainLayers) pbr &= layer && layer.diffuseTexture && layer.normalMapTexture && layer.maskMapTexture;
            Check(pbr && terrain.materialTemplate && terrain.materialTemplate.shader.name.Contains("TerrainLit"), "all real terrain PBR layers and native HDRP TerrainLit");
            int trees = forest.GetComponentsInChildren<LODGroup>().Length;
            int capsules = forest.GetComponentsInChildren<CapsuleCollider>().Length;
            int anchors = forest.GetComponentsInChildren<ViewSectorAnchor>().Length;
            Check(anchors == capsules && capsules >= 150 && trees > 0 && trees < anchors,
                $"streamed forest: {trees} visible LOD groups, {capsules} physical trunks");
            int meshes = props.GetComponentsInChildren<MeshCollider>().Length;
            Check(meshes >= 20, "real roadside rocks/logs with mesh colliders: "+meshes);
            Vector3 d = camp.position-carStart; d.y=0f;
            Check(d.magnitude >= 23f && d.magnitude <= 27f, "camp distance from original pickup: "+d.magnitude.ToString("F2")+"m");
            Check(pickup.HeadlightsOn && headlamps.Length >= 2 && pickup.GetComponent<RustCarAudio>(),
                "0.47 pickup, real recorded audio rig and active headlights");
            Check(fireRig&&fireRig.IsLit&&fireRig.Flame.particleCount>0&&fireRig.SecondaryFlame.particleCount>0&&fireRig.Embers.particleCount>0&&fireRig.Smoke.particleCount>0&&
                fireRig.GetComponentsInChildren<Light>(true).Length==1&&fireRig.GetComponentsInChildren<AudioSource>(true).Length==1,
                "scanned campfire actual four live particle layers and sole physical light/audio");
            Check(fireAudio && fireAudio.clip && fireAudio.clip.name == "campfire_crackle" && fireAudio.loop && fireAudio.isPlaying &&
                Mathf.Abs(fireAudio.maxDistance-15f)<.01f && fireAudio.spatialBlend>.99f, "one recorded 3D campfire source, 15m falloff");
            var filter=new NavMeshQueryFilter{agentTypeID=navAgentType,areaMask=NavMesh.AllAreas};
            var path=new NavMeshPath();
            bool traversable=navMesh && navInstance.valid && NavMesh.SamplePosition(navFrom,out var from,3f,filter) &&
                NavMesh.SamplePosition(navTo,out var to,3f,filter) && NavMesh.CalculatePath(from.position,to.position,filter,path) &&
                path.status==NavMeshPathStatus.PathComplete && path.corners.Length>=2;
            Check(traversable,"actual persistent collider-sourced NavMesh loaded; road path corners="+path.corners.Length);
            var hdCamera = HDCamera.GetOrCreate(gameCamera);
            var stack = hdCamera.volumeStack;
            var gi = stack.GetComponent<GlobalIllumination>();
            var refl = stack.GetComponent<ScreenSpaceReflection>();
            var ao = stack.GetComponent<ScreenSpaceAmbientOcclusion>();
            bool native = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12 && SystemInfo.supportsRayTracingShaders && HdrpNativeRayTracing.Available;
            Check(native && configuredRays && hdCamera.frameSettings.IsEnabled(FrameSettingsField.RayTracing) &&
                gi.enable.value && gi.tracing.value==RayCastingMode.RayTracing &&
                refl.enabled.value && refl.tracing.value==RayCastingMode.RayTracing &&
                ao.rayTracing.value && fireData.useRayTracedShadows,
                "rendered real DX12 HDRP RTGI/RTR/RTAO, traced campfire shadows");
            if (!Application.isBatchMode)
            {
                yield return new WaitForEndOfFrame();
                var capture=ScreenCapture.CaptureScreenshotAsTexture();
                if (capture)
                {
                    string folder=Path.Combine(Application.temporaryCachePath,"RustEnvironment048");Directory.CreateDirectory(folder);
                    string file=Path.Combine(folder,"Game-Night-DX12.png");File.WriteAllBytes(file,capture.EncodeToPNG());Destroy(capture);
                    Debug.Log("RUST_ENVIRONMENT evidence="+file);
                }
                else Check(false,"actual Game screenshot was not available");
            }
            else Check(false,"launch a visible player for the Game screenshot, not batchmode");
            Debug.Log("RUST_ENVIRONMENT CHECK Errors: "+errors);
            Application.Quit(errors==0?0:1);
        }
    }
}
