using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17.WorldMap
{
    /// <summary>Opt-in standalone acceptance suite. No user world, PlayerPrefs or save files are used.</summary>
    internal sealed class WorldMapCheck : MonoBehaviour
    {
        public const string Switch = "-sector17-world-map-only";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Switch) >= 0)
                new GameObject("World map QA").AddComponent<WorldMapCheck>();
        }

        int checks, errors;
        WorldMapConfig cfg;
        Transform target;
        MapFogOfWar fog;
        MapMarkerSystem pins;
        MapBackgroundCapture background;
        WorldMapUIController ui;

        void Require(bool ok, string description)
        {
            ++checks;
            if (!ok) ++errors;
            Debug.Log("World map " + (ok ? "OK: " : "FAIL: ") + description);
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert || type == LogType.Error) ++errors;
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            var suite = Run();
            while (true)
            {
                bool next;
                try { next = suite.MoveNext(); }
                catch (Exception ex) { Require(false, ex.ToString()); break; }
                if (!next) break;
                yield return suite.Current;
            }
            if (cfg) Destroy(cfg);
            Application.logMessageReceived -= OnLog;
            Debug.Log("World map checks complete. Checks: " + checks + "; Errors: " + errors);
            Application.Quit(errors == 0 ? 0 : 1);
        }

        IEnumerator Run()
        {
            cfg = ScriptableObject.CreateInstance<WorldMapConfig>();
            cfg.SetBounds(new Vector2(-310, -50), new Vector2(202, 206)); // 2:1, asymmetric, crosses origin.
            target = new GameObject("QA player").transform;
            target.SetParent(transform, false);
            var center = cfg.UVToWorld(new Vector2(.5f, .5f), 12f);
            target.SetPositionAndRotation(center,Quaternion.Euler(0f,123f,0f));
            fog = gameObject.AddComponent<MapFogOfWar>();
            fog.Configure(cfg, target);
            background = gameObject.AddComponent<MapBackgroundCapture>();
            background.Configure(cfg);
            background.SetStaticTexture(Texture2D.whiteTexture);
            Require(background.EnsureBackground() == Texture2D.whiteTexture &&
                    background.EnsureBackground() == background.BackgroundTexture, "static texture is borrowed and reused");
            TestCoordinates();
            TestFog(center);
            pins = gameObject.AddComponent<MapMarkerSystem>();
            ui = gameObject.AddComponent<WorldMapUIController>();
            ui.Configure(cfg, target, fog, pins, background, true, false);
            var oldLock = Cursor.lockState; bool oldVisible = Cursor.visible;
            ui.SetOpen(true);
            Canvas.ForceUpdateCanvases();
            Require(ui.IsOpen && ui.Viewport && ui.Content && ui.Viewport.gameObject.activeInHierarchy,
                    "real uGUI viewport opens");
            var heading = ui.Content.Find("PlayerHeading") as RectTransform;
            Require(heading && Vector2.Distance(heading.anchorMin,cfg.WorldToUV(center)) < .0001f &&
                    Mathf.Abs(Mathf.DeltaAngle(heading.localEulerAngles.z,-123f)) < .01f,
                    "player arrow projects XZ and rotates clockwise with real player yaw");
            TestUIProjection();
            TestMarkers();
            var view = ui.Content.GetComponentsInChildren<RawImage>(true);
            bool ground = false, mask = false;
            foreach (var r in view)
            {
                ground |= r.texture == Texture2D.whiteTexture;
                mask |= r.texture == fog.FogTexture && r.material && r.material.shader && r.material.shader.isSupported
                    && r.material.shader.name != "UI/Default";
            }
            Require(ground && mask, "static atlas and R8 fog use distinct real uGUI layers and supported fog shader");
            ui.SetOpen(false);
            Require(!ui.IsOpen && oldLock == Cursor.lockState && oldVisible == Cursor.visible,
                    "closing the external-input map respects cursor ownership");
            var remote = cfg.UVToWorld(new Vector2(.9f,.92f));
            target.position = remote;
            yield return null;
            yield return null;
            Require(fog.IsExplored(remote), "exploration continues while the map window is closed");
            uint revision = fog.Revision;
            yield return null;
            Require(fog.Revision == revision, "standing still does not upload a new fog texture");
            ui.SetOpen(true);
            Require(pins.PersonalCount == pins.PersonalLimit && fog.IsExplored(remote),
                    "reopening the UI retains exploration and markers");

            // The orthographic proof is a real world-space mesh, high-contrast unlit material, and
            // an empty patch of the very same map. It is far from all authored scene geometry.
            var captureCfg = ScriptableObject.CreateInstance<WorldMapConfig>();
            captureCfg.SetBounds(new Vector2(46000,-51000),new Vector2(46512,-50744));
            var sampleUV = new Vector2(.27f,.68f);
            var clearUV = new Vector2(.8f,.17f);
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "QA snapshot world geometry";
            roof.transform.SetParent(transform,false);
            roof.transform.position = captureCfg.UVToWorld(sampleUV,90f);
            roof.transform.localScale = new Vector3(80f,12f,46f);
            var roofRenderer = roof.GetComponent<MeshRenderer>();
            roof.GetComponent<Collider>().enabled = false;
            var shader = Shader.Find("HDRP/Unlit");
            Require(shader && shader.isSupported, "actual lighting-independent fixture shader is available");
            Material roofMaterial = null;
            if (shader && shader.isSupported)
            {
                roofMaterial = new Material(shader);
                roofMaterial.SetColor("_UnlitColor",new Color(4f,.02f,.03f,1f));
                roofRenderer.sharedMaterial = roofMaterial;
            }
            var capture = new GameObject("QA snapshot").AddComponent<MapBackgroundCapture>();
            capture.transform.SetParent(transform, false);
            capture.Configure(captureCfg);
            yield return null;
            var first = capture.EnsureBackground() as RenderTexture;
            Require(first && first.IsCreated() && first.width == first.height * 2 && capture.EnsureBackground() == first,
                    "orthographic camera rendered one reusable texture with correct 2:1 aspect");
            yield return null;
            bool liveCapture = false;
            foreach (var cam in Resources.FindObjectsOfTypeAll<Camera>()) liveCapture |= cam.name == "World map snapshot camera";
            Require(!liveCapture, "temporary snapshot camera does not render subsequent frames");
            if (first && first.IsCreated() && roofMaterial)
            {
                var painted = SnapshotPixels(first);
                Vector3 objectColor = RegionRgb(painted,first.width,first.height,sampleUV);
                Vector3 clearColor = RegionRgb(painted,first.width,first.height,clearUV);
                roofRenderer.enabled = false;
                var empty = new GameObject("QA empty snapshot").AddComponent<MapBackgroundCapture>();
                empty.transform.SetParent(transform,false);
                empty.Configure(captureCfg);
                var blank = empty.EnsureBackground() as RenderTexture;
                Require(blank && blank.IsCreated() && blank.width == first.width && blank.height == first.height,
                        "independent empty reference snapshot uses the same real camera projection");
                if (blank && blank.IsCreated() && blank.width == first.width && blank.height == first.height)
                {
                    var baseline = SnapshotPixels(blank);
                    float changed = (objectColor - RegionRgb(baseline,blank.width,blank.height,sampleUV)).magnitude;
                    float backgroundDelta = (clearColor - RegionRgb(baseline,blank.width,blank.height,clearUV)).magnitude;
                    float contrast = (objectColor-clearColor).magnitude;
                    Debug.Log("World map GPU snapshot: object delta="+changed.ToString("F1")+
                              ", clear delta="+backgroundDelta.ToString("F1")+", contrast="+contrast.ToString("F1"));
                    Require(changed > 24f && contrast > 24f && changed > backgroundDelta + 20f,
                            "real GPU pixels show the world mesh at its expected asymmetric north-up UV, not everywhere");
                }
                yield return null;
                var still = SnapshotPixels(first);
                Require(capture.EnsureBackground() == first &&
                        (RegionRgb(still,first.width,first.height,sampleUV)-objectColor).sqrMagnitude < 1f,
                        "once-captured atlas stays identical after the scene fixture is hidden");
                Destroy(empty.gameObject);
            }
            else Require(false,"real GPU snapshot pixels and fixture material are available");
            capture.SetStaticTexture(Texture2D.whiteTexture);
            Require(capture.BackgroundTexture == Texture2D.whiteTexture && (!first || !first.IsCreated()),
                    "changing to an external atlas releases the owned render texture");
            Destroy(capture.gameObject); Destroy(roof);
            if (roofMaterial) Destroy(roofMaterial);
            Destroy(captureCfg);
            ui.SetOpen(false);
        }

        static Color32[] SnapshotPixels(RenderTexture source)
        {
            var previous = RenderTexture.active;
            var image = new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active = source;
                image.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(image);
            }
        }

        // Average a 9x9 central patch, rather than a single potentially antialiased edge pixel.
        static Vector3 RegionRgb(Color32[] pixels,int w,int h,Vector2 uv)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(uv.x*(w-1)),4,w-5);
            int y = Mathf.Clamp(Mathf.RoundToInt(uv.y*(h-1)),4,h-5);
            Vector3 sum = Vector3.zero;
            for (int j=-4;j<=4;j++) for (int i=-4;i<=4;i++)
            { Color32 c = pixels[(y+j)*w+x+i]; sum += new Vector3(c.r,c.g,c.b); }
            return sum / 81f;
        }

        void TestCoordinates()
        {
            var c = new Vector3(-182, 63, 142);
            Require(cfg.WorldToUV(c) == new Vector2(.25f,.75f) && cfg.UVToWorld(cfg.WorldToUV(c),c.y) == c,
                    "asymmetric XZ -> UV -> XZ preserves literal position and height");
            var sw = cfg.UVToWorld(Vector2.zero);
            var ne = cfg.UVToWorld(Vector2.one);
            Require(cfg.Contains(sw) && cfg.Contains(ne) && !cfg.Contains(ne + Vector3.forward) &&
                    cfg.WorldToUV(ne + Vector3.forward).y > 1f, "inclusive edges; out-of-world points are not clamped");
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; ++i) if (a[i] != b[i]) return false;
            return true;
        }

        void TestFog(Vector3 center)
        {
            var tex = fog.FogTexture;
            Require(tex && tex.format == TextureFormat.R8 && tex.width == cfg.FogResolution &&
                    tex.GetRawTextureData<byte>().Length == tex.width * tex.height && !fog.IsExplored(center),
                    "new R8 fog allocates one byte per texel and begins undiscovered");
            float r = cfg.RevealRadius;
            Require(fog.Reveal(center) && fog.IsExplored(center) && fog.IsExplored(center + Vector3.right * (r*.7f))
                    && fog.IsExplored(center - Vector3.forward * (r*.7f)) && !fog.IsExplored(center + Vector3.right * (r*1.12f))
                    && !fog.IsExplored(center + Vector3.forward * (r*1.12f)), "world-space radius is circular on non-square terrain");
            bool gradient = false;
            var raw = tex.GetRawTextureData<byte>();
            for (int i = 0; i < raw.Length; i++) if (raw[i] > 0 && raw[i] < 255) { gradient = true; break; }
            Require(gradient, "partially explored texels exist across the soft reveal edge");
            uint revision = fog.Revision;
            Require(!fog.Reveal(center) && revision == fog.Revision, "identical reveals do not trigger uploads");
            var ne = cfg.UVToWorld(Vector2.one);
            Require(fog.Reveal(ne) && fog.IsExplored(ne) && fog.IsExplored(center) &&
                    !fog.IsExplored(cfg.UVToWorld(Vector2.zero)) && !fog.Reveal(ne + Vector3.right),
                    "edge reveal is monotonic, clipped and never wraps to the opposite edge");
            byte[] saved = fog.SaveFogData();
            fog.ResetFog();
            Require(!fog.IsExplored(center) && !fog.IsExplored(ne), "reset clears the mask");
            Require(fog.LoadFogData(saved) && fog.IsExplored(center) && fog.IsExplored(ne) &&
                    Equal(saved, fog.SaveFogData()), "fog save round-trips exact bytes");
            var damaged = (byte[])saved.Clone();
            damaged[0] ^= 0x7f;
            Require(!fog.LoadFogData(damaged) && !fog.LoadFogData(new byte[8]) && !fog.LoadFogData(null) &&
                    Equal(saved, fog.SaveFogData()), "bad header, truncated data and null cannot mutate exploration");
            var other = ScriptableObject.CreateInstance<WorldMapConfig>();
            other.SetBounds(cfg.WorldMin + Vector2.one,cfg.WorldMax + Vector2.one);
            var go = new GameObject("Other map");
            var otherFog = go.AddComponent<MapFogOfWar>();
            otherFog.Configure(other,null);
            Require(!otherFog.LoadFogData(saved) && !otherFog.IsExplored(center), "same resolution with different extents rejects save");
            Destroy(go); Destroy(other);
        }

        Vector2 At(Vector3 p)
        {
            Vector2 uv = cfg.WorldToUV(p);
            var r = ui.Content;
            return RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(Rect.NormalizedToPoint(r.rect, uv)));
        }

        void TestUIProjection()
        {
            var point = cfg.UVToWorld(new Vector2(.54f,.5f));
            Vector2 cursor = At(point);
            Require(ui.TryScreenToWorld(cursor,out var a) && (a-point).sqrMagnitude < .01f,
                    "actual content transform picks the correct world position");
            float before = ui.MapZoom;
            ui.ZoomAt(cursor, 3f);
            Require(ui.MapZoom > before && ui.TryScreenToWorld(cursor,out var b) && (b-point).sqrMagnitude < .01f,
                    "wheel zoom at off-centre cursor leaves that world point under the cursor");
            var pos = ui.Content.anchoredPosition;
            ui.PanBy(new Vector2(31f,0f));
            Require((ui.Content.anchoredPosition-pos).sqrMagnitude > 1 &&
                    ui.TryScreenToWorld(At(point),out var c) && (c-point).sqrMagnitude < .01f,
                    "panning moves the actual content and preserves inverse projection");
            Require(ui.GridCellAt(cfg.UVToWorld(new Vector2(.001f,.999f))) == "A1" &&
                    ui.GridCellAt(cfg.UVToWorld(new Vector2(1.5f/cfg.GridColumns,1f-1.5f/cfg.GridRows))) == "B2",
                    "grid coordinates label northwest A1 and one cell southeast B2");
        }

        void TestMarkers()
        {
            int dirty = 0;
            pins.PersonalChanged += () => ++dirty;
            Vector3 p = cfg.UVToWorld(new Vector2(.47f,.52f));
            var poi = pins.AddMarker(MapMarkerType.POI, p, "Map QA POI", Color.yellow, 0, "qa-poi");
            var home = pins.AddMarker(MapMarkerType.Base, p + Vector3.forward*18, "Map QA home", Color.white, 0, "qa-base");
            Require(poi == "qa-poi" && home == "qa-base" && dirty == 0, "POI and base have stable IDs and no player-save dirtiness");
            Require(!pins.TryRemovePersonalAt(At(p),null) && pins.TryGetWorldPosition(poi,out var pp) && pp == p,
                    "right-click cannot remove a world POI");
            pins.UpdateHover(At(p),null);
            int metres = Mathf.RoundToInt(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(target.position.x,target.position.z)));
            bool tip = false;
            foreach (var label in ui.Viewport.GetComponentsInChildren<Text>(false))
                tip |= label.text.Contains("Map QA POI") && label.text.Contains(metres.ToString());
            Require(tip, "pointer hover displays the POI name and actual XZ distance in metres");
            pins.ClearHover();
            pins.SetPersonalStyle(1,2);
            Require(pins.SelectedColor == 1 && pins.SelectedIcon == 2, "personal color and glyph are selectable");
            Require(pins.TryPlacePersonal(p) && pins.PersonalCount == 1 && pins.TryRemovePersonalAt(At(p),null)
                    && pins.PersonalCount == 0 && pins.TryGetWorldPosition(poi,out _),
                    "normal placement/removal hit-test works after zoom/pan without deleting overlapping POI");
            Require(!pins.TryPlacePersonal(cfg.UVToWorld(Vector2.one) + Vector3.forward), "out-of-bounds click cannot create pin");
            var d = p + Vector3.right * 8;
            pins.SetDeathMarker(p); pins.SetDeathMarker(d);
            Require(pins.MarkerCount == 3 && pins.TryGetWorldPosition(MapMarkerSystem.DeathMarkerId,out var death) && death == d,
                    "last death replaces previous location rather than adding duplicates");
            bool all = true;
            for (int i = 0; i < pins.PersonalLimit; i++) all &= pins.TryPlacePersonal(p + Vector3.right*(.01f*i));
            Require(all && pins.PersonalCount == pins.PersonalLimit && !pins.TryPlacePersonal(p),
                    "personal cap does not count world markers or last death");
            var saved = pins.SavePersonalData();
            pins.ClearAllMarkers();
            pins.AddMarker(MapMarkerType.Base, p, "A world-owned base", Color.white, 0, "qa-other");
            Require(pins.LoadPersonalData(saved) && pins.PersonalCount == pins.PersonalLimit &&
                    pins.TryGetWorldPosition("qa-other",out _) && !pins.TryGetWorldPosition(poi,out _) &&
                    pins.TryGetWorldPosition(MapMarkerSystem.DeathMarkerId,out var last) && last == d &&
                    saved == pins.SavePersonalData(), "restore keeps exact pin styles/IDs/positions and death, never persists POI/base");
            Require(!pins.LoadPersonalData("{}") && pins.SavePersonalData() == saved && pins.RemoveMarker("qa-other")
                    && !pins.RemoveMarker("qa-other"), "bad marker payload is atomic; code-based removal is idempotent");
        }
    }
}

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        /// <summary>Exercises the real Expedition map and slot journal, with generated disposable saves only.</summary>
        IEnumerator VerifyRustWorldMapIntegration()
        {
            const string tag = "World map integration: ";
            const int seed = 781433;
            if (!SaveDisk.TestMode || started) { Check(false,tag + "requires isolated empty fixture"); yield break; }
            var oldDir = SaveDisk.SlotTestDirectory;
            var oldSketch = verifySketchWorld;
            var oldTerrain = verifyTerrainVersion;
            var oldBridge = verifyBridgeStyleVersion;
            var oldShop = verifyShopVersion;
            var oldLayout = verifyWorldLayoutVersion;
            var oldUrban = verifyUrbanStyleVersion;
            SaveDisk.SlotTestDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "S17-WorldMap-" + Guid.NewGuid().ToString("N"));
            try
            {
                ExpeditionSave fresh;
                bool wasVerifying = verifying;
                try { verifying = false; fresh = FreshWorldState(seed, AntiMemory); }
                finally { verifying = wasVerifying; }
                verifySketchWorld=true; verifyTerrainVersion=fresh.terrainVersion; verifyShopVersion=fresh.shopVersion;
                verifyBridgeStyleVersion=fresh.bridgeStyleVersion; verifyUrbanStyleVersion=fresh.urbanStyleVersion;
                verifyWorldLayoutVersion=fresh.worldLayoutVersion;
                if (!OpenWildFixture(1, seed)) { Check(false,tag + "could not open production world"); yield break; }
                Open(Panel.Map);
                yield return null;
                Check(world.WorldLayoutVersion == 5 && panel == Panel.Map && surveyUI && surveyUI.IsOpen &&
                    surveyTexture && surveyConfig.WorldMin == WorldBounds.Min && surveyConfig.WorldMax == WorldBounds.Max,
                    tag + "real Map panel opens with the full bounded V5 seed chart");
                if (!surveyUI || !surveyFog || !surveyMarkers) yield break;
                Check(surveyPlaces.Count > 0 && surveyFog.IsExplored(surveyAnchor.position),
                    tag + "spawned player is explored; generated world has survey destinations");
                var undiscovered = surveyPlaces.Find(p => !p.added && p.kind == WorldMap.MapMarkerType.POI);
                if (undiscovered != null)
                {
                    bool hidden = !surveyMarkers.TryGetWorldPosition(undiscovered.id,out _);
                    surveyFog.Reveal(undiscovered.position);
                    RevealSurveyPlaces();
                    Check(hidden && surveyMarkers.TryGetWorldPosition(undiscovered.id,out var unlocked) &&
                        unlocked == undiscovered.position, tag + "unknown real POI appears at its exact position only after exploration");
                }
                else Check(false,tag + "fixture needs at least one unvisited generated POI");
                SwitchSurveyAtlas();
                SketchChart();
                Check(panel == Panel.Map && !surveyUI.IsOpen && surveyLegacy && mapImage,
                    tag + "old expedition atlas remains accessible, with route texture and same modal panel");
                SwitchSurveyAtlas();
                Check(panel == Panel.Map && surveyUI.IsOpen && !surveyLegacy, tag + "return to survey from old atlas");
                var remote = surveyConfig.UVToWorld(new Vector2(.933f,.872f));
                if (Vector3.Distance(remote,surveyAnchor.position) < 400f) remote = surveyConfig.UVToWorld(new Vector2(.12f,.09f));
                surveyFog.Reveal(remote);
                var pin = surveyMarkers.AddMarker(WorldMap.MapMarkerType.Personal, remote, "QA pin", Color.cyan, 2, "qa-integrated-pin");
                Open(Panel.Lost);
                var deathSpot = surveyAnchor.position;
                Check(surveyMarkers.TryGetWorldPosition(WorldMap.MapMarkerSystem.DeathMarkerId,out var lastDeath) && lastDeath == deathSpot,
                    tag + "existing Lost panel records the correct exterior death position");
                Open(Panel.Map);
                string beforeCheckpoint = JsonUtility.ToJson(SaveDisk.ReadSlot(1).State);
                SaveSurveyJournal();
                Check(pin == "qa-integrated-pin" && beforeCheckpoint == JsonUtility.ToJson(SaveDisk.ReadSlot(1).State),
                    tag + "saving survey data does not write or advance the gameplay checkpoint");
                Open(null);
                Check(!surveyUI.IsOpen && panel == null, tag + "existing menu close releases survey UI");
                Open(Panel.Map);
                surveyUI.SetOpen(false);
                Check(panel == null && !surveyUI.IsOpen && lanInputFrame == Time.frameCount,
                    tag + "toolbar close consumes the pointer frame and cannot leave gameplay paused");
                if (!SelectFixtureWorld(1)) { Check(false,tag + "could not reload slot 1"); yield break; }
                Open(Panel.Map);
                yield return null;
                Check(surveyFog.IsExplored(remote) && surveyMarkers.TryGetWorldPosition(pin,out var restored) && restored == remote &&
                    surveyMarkers.TryGetWorldPosition(WorldMap.MapMarkerSystem.DeathMarkerId,out var death) && death == deathSpot,
                    tag + "re-entering the same saved slot restores exact fog, custom pin and last death");
                if (!OpenWildFixture(2, seed)) { Check(false,tag + "could not create second same-seed slot"); yield break; }
                Open(Panel.Map);
                yield return null;
                Check(!surveyFog.IsExplored(remote) && surveyMarkers.PersonalCount == 0 &&
                    !surveyMarkers.TryGetWorldPosition(WorldMap.MapMarkerSystem.DeathMarkerId,out _),
                    tag + "a distinct slot with the same seed cannot inherit exploration or player markers");
            }
            finally
            {
                if (started) BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir; verifySketchWorld=oldSketch; verifyTerrainVersion=oldTerrain;
                verifyBridgeStyleVersion=oldBridge; verifyShopVersion=oldShop; verifyWorldLayoutVersion=oldLayout;
                verifyUrbanStyleVersion=oldUrban;
            }
        }
    }
}
