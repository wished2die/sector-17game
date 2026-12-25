using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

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
            TestGridHidden("when first opened");
            TestUIProjection();
            TestGridHidden("after zoom and pan");
            TestMarkers();
            var layerSuite = TestLayerModes();
            while (layerSuite.MoveNext()) yield return layerSuite.Current;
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
            revision = fog.Revision;
            Require(fog.RevealAll() && fog.Revision == revision + 1 && FullyExplored(fog),
                    "reveal-all uploads once and every single R8 texel is 255, including soft edges and corners");
            revision = fog.Revision;
            Require(!fog.RevealAll() && !fog.Reveal(center) && revision == fog.Revision,
                    "reveal-all and movement are idempotent on a fully explored mask");
            var full = fog.SaveFogData();
            fog.ResetFog();
            Require(!FullyExplored(fog) && fog.LoadFogData(full) && FullyExplored(fog) &&
                    Equal(full, fog.SaveFogData()) && !fog.RevealAll(),
                    "full discovery survives reset and exact save/load round-trip without another reveal");
            Require(fog.LoadFogData(saved) && !FullyExplored(fog) && !fog.IsExplored(cfg.UVToWorld(Vector2.zero)),
                    "reloading partial exploration after a full reveal restores the original mask");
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

        void TestGridHidden(string stage)
        {
            var grid = ui.Content.GetComponentInChildren<MapGridGraphic>(true);
            var coordinate = ui.Viewport.parent.Find("GridReference");
            Require(!cfg.ShowGrid && (!grid || (!grid.isActiveAndEnabled && grid.transform.childCount == 0)) &&
                    (!coordinate || !coordinate.gameObject.activeInHierarchy),
                    "no visible grid, generated cell labels or HUD grid reference " + stage);
        }

        internal static bool FullyExplored(MapFogOfWar tested)
        {
            if (!tested || !tested.FogTexture || tested.FogTexture.format != TextureFormat.R8) return false;
            var raw = tested.FogTexture.GetRawTextureData<byte>();
            if (raw.Length == 0 || raw.Length != tested.FogTexture.width * tested.FogTexture.height) return false;
            for (int i = 0; i < raw.Length; ++i) if (raw[i] != 255) return false;
            return true;
        }

        // Inspect the geometry submitted to real CanvasRenderers, not just the input path records.
        static bool UploadedStroke(MapSplineRenderer layer, Vector2 landmark, bool glow)
        {
            bool core = false, edge = false, halo = false, anchor = false, triangles = false;
            foreach (var renderer in layer.GetComponentsInChildren<CanvasRenderer>(false))
            {
                Mesh mesh = renderer.GetMesh();
                if (!mesh || mesh.vertexCount == 0) continue;
                triangles |= mesh.subMeshCount > 0 && mesh.GetIndexCount(0) >= 3;
                var verts = mesh.vertices; var colors = mesh.colors32;
                if (colors.Length != verts.Length) return false;
                for (int i = 0; i < verts.Length; i++)
                {
                    byte a = colors[i].a;
                    core |= a >= 200; edge |= a == 0; halo |= a > 0 && a < 160;
                    anchor |= (landmark - (Vector2)verts[i]).sqrMagnitude < .01f;
                }
            }
            return triangles && core && edge && anchor && (!glow || halo);
        }

        static float OnScreenWidth(RectTransform r)
        {
            float y = r.rect.center.y;
            return Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.xMin,y,0)),
                RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.xMax,y,0)));
        }

        MapMarkerGlyph Glyph(Vector3 worldPosition)
        {
            var uv = cfg.WorldToUV(worldPosition);
            foreach (var g in ui.Content.Find("Markers").GetComponentsInChildren<MapMarkerGlyph>(true))
                if ((g.rectTransform.anchorMin - uv).sqrMagnitude < 1e-10f && g.gameObject.activeSelf) return g;
            return null;
        }

        IEnumerator TestLayerModes()
        {
            var layers = ui.Layers;
            Require(layers && layers.Mode == MapViewMode.Surface && layers.SurfaceAlpha > .99f &&
                    layers.MetroAlpha < .01f, "surface is the default with underground ink completely hidden");
            if (!layers) yield break;

            var roadStartUV = new Vector2(.27f,.51f); var stationUV = new Vector2(.57f,.69f);
            Vector2 XZ(Vector2 uv) { var v = cfg.UVToWorld(uv); return new Vector2(v.x,v.z); }
            ui.SetRoutes(new[] { new MapRoutePath(new[] { XZ(roadStartUV), XZ(new Vector2(.63f,.75f)) }, Color.white, 3f) },
                new[] { new MapRoutePath(new[] { XZ(new Vector2(.38f,.44f)), XZ(stationUV) }, Color.yellow, 3f,true),
                        new MapRoutePath(new[] { XZ(stationUV) }, Color.white, 9f,true) });
            var surface = layers.SurfaceRenderer; var metro = layers.MetroRenderer;
            var veil = ui.Content.Find("Fog"); var terrain = ui.Content.Find("Terrain");
            Require(surface && metro && surface != metro && surface.SegmentCount == 1 && surface.NodeCount == 0 &&
                    metro.SegmentCount == 1 && metro.NodeCount == 1 && surface.BatchCount > 0 && metro.BatchCount > 0,
                    "independent vector batches contain only their supplied roads, tunnels and stations");
            Require(terrain && veil && terrain.GetSiblingIndex() < surface.transform.GetSiblingIndex() &&
                    surface.transform.GetSiblingIndex() < metro.transform.GetSiblingIndex() &&
                    metro.transform.GetSiblingIndex() < veil.GetSiblingIndex() &&
                    veil.GetSiblingIndex() < ui.Content.Find("Markers").GetSiblingIndex(),
                    "both route layers render below unexplored fog; dynamic markers render above it");
            var point = cfg.UVToWorld(new Vector2(.54f,.53f));
            var station = cfg.UVToWorld(stationUV);
            var personal = cfg.UVToWorld(new Vector2(.47f,.52f));
            pins.AddMarker(MapMarkerType.POI, point, "Surface-only QA landmark", Color.gray, 0, "qa-surface-marker");
            pins.AddMarker(MapMarkerType.POI, station, "Metro QA entrance", Color.cyan, 0, "metro/qa");
            pins.TryGetWorldPosition(MapMarkerSystem.DeathMarkerId,out var death);
            Require(Glyph(point) && Glyph(station) && Glyph(personal) && Glyph(death),
                    "surface view shows discovered entrances, surface landmarks, player pins and death");

            float previous = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                layers.SetMode(MapViewMode.Metro);
                Require(layers.MetroAlpha < .99f && layers.SurfaceAlpha > .01f, "switch begins a fade, not a one-frame cut");
                double end = Time.realtimeSinceStartupAsDouble + 4.0;
                while ((layers.MetroAlpha < .99f || layers.SurfaceAlpha > .01f) && Time.realtimeSinceStartupAsDouble < end)
                    yield return null;
                Require(layers.Mode == MapViewMode.Metro && layers.MetroAlpha >= .99f && layers.SurfaceAlpha <= .01f &&
                        layers.TerrainDim > .5f, "underground mode reaches blueprint dim and hides surface routes while time is paused");
            }
            finally { Time.timeScale = previous; }
            var groundMaterial = terrain.GetComponent<RawImage>().material;
            Require(groundMaterial && groundMaterial.shader && groundMaterial.shader.isSupported &&
                    groundMaterial.HasProperty("_MetroAmount") && groundMaterial.GetFloat("_MetroAmount") > .99f,
                    "live terrain RawImage uses the supported desaturation shader at full metro strength");
            Require(!Glyph(point) && Glyph(station) && Glyph(personal) && Glyph(death),
                    "metro filters ordinary POIs but preserves station entrances, personal pins and death");
            var pin = Glyph(personal);
            float width = pin ? OnScreenWidth(pin.rectTransform) : 0f; float beforeZoom = ui.MapZoom;
            ui.ZoomAt(At(personal),2.5f);
            Require(pin && width > 1f && ui.MapZoom > beforeZoom && Mathf.Abs(OnScreenWidth(pin.rectTransform)-width) < .15f,
                    "actual marker diameter is constant in physical screen pixels across zoom");
            layers.SetMode(MapViewMode.Combined,true);
            Canvas.ForceUpdateCanvases();
            Require(layers.Mode == MapViewMode.Combined && layers.SurfaceAlpha > .05f && layers.MetroAlpha > .05f &&
                    Glyph(point) && Glyph(station), "combined view shows both transit networks and restores surface destinations");
            // Resolve the independent world-to-rect projection using the fixture's original authored UVs.
            Require(UploadedStroke(surface,Rect.NormalizedToPoint(surface.rectTransform.rect,roadStartUV),false),
                    "real UI mesh contains the projected road endpoint, indexed solid core and transparent AA fringe");
            Require(UploadedStroke(metro,Rect.NormalizedToPoint(metro.rectTransform.rect,stationUV),true),
                    "real UI mesh contains the projected station centre and an intermediate-alpha glowing halo");
            pins.RemoveMarker("qa-surface-marker"); pins.RemoveMarker("metro/qa");
            layers.SetMode(MapViewMode.Surface,true);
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
            foreach (var label in ui.Viewport.GetComponentsInChildren<TextMeshProUGUI>(false))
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
        // Read the uploaded, non-readable production texture back on the actual device.
        // Use a point-filtered copy to preserve individual texels and avoid colour-space
        // differences between the GPU and CPU versions of each graphics backend.
        static Color32[] ReadSurveyPixels(Texture2D source)
        {
            var previous = RenderTexture.active;
            bool oldSRGB = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.filterMode = FilterMode.Point;
            var read = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            var oldFilter = source.filterMode;
            try
            {
                source.filterMode = FilterMode.Point;
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                return read.GetPixels32();
            }
            finally
            {
                source.filterMode = oldFilter;
                GL.sRGBWrite = oldSRGB;
                RenderTexture.active = previous;
                UnityEngine.Object.Destroy(read);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // Read back the shipped mip-zero base on the real device. Test native detail at all four
        // possible offsets, so shifting an upscaled nearest-neighbour image cannot evade the check.
        bool CheckSurveyTerrainDetail()
        {
            if (!surveyTexture) return false;
            int w = surveyTexture.width, h = surveyTexture.height;
            if (Mathf.Max(w,h) < 1024) return false;
            var pixels = ReadSurveyPixels(surveyTexture);
            var varied = new int[4]; var total = new int[4];
            for (int y = 16; y+3 < h-16; y+=14)
            for (int x = 16; x+3 < w-16; x+=14)
            for (int phase=0; phase<4; phase++)
            {
                int i = (y+(phase>>1))*w + x+(phase&1);
                var a = pixels[i];
                if (!a.Equals(pixels[i+1]) || !a.Equals(pixels[i+w]) || !a.Equals(pixels[i+w+1])) varied[phase]++;
                total[phase]++;
            }
            float fraction = 1f;
            for (int p=0; p<4; p++) fraction = Mathf.Min(fraction,(float)varied[p]/Mathf.Max(1,total[p]));
            Debug.Log("World map terrain QA: "+w+"x"+h+", mips="+surveyTexture.mipmapCount+
                      ", minimum fraction of nonuniform native 2x2 blocks="+fraction.ToString("F3"));
            return pixels.Length == w*h && fraction > .12f;
        }

        void CheckSurveyTransport(string tag)
        {
            BuildSurveyRoutes(out var surface,out var metro);
            bool Node(System.Collections.Generic.List<WorldMap.MapRoutePath> paths, Vector2 p)
                => paths.Exists(r => r.Points.Length == 1 && (r.Points[0]-p).sqrMagnitude < .0001f);
            bool Within(Vector2 p) => surveyConfig.Contains(new Vector3(p.x,0f,p.y));
            bool AllIn(System.Collections.Generic.List<WorldMap.MapRoutePath> paths)
            {
                foreach (var r in paths) foreach (var p in r.Points) if (!Within(p)) return false;
                return true;
            }
            bool Edge(System.Collections.Generic.List<WorldMap.MapRoutePath> paths,Vector2 a,Vector2 b)
            {
                foreach (var r in paths)
                    for (int j=1;j<r.Points.Length;j++)
                        if ((r.Points[j-1]-a).sqrMagnitude < .0001f && (r.Points[j]-b).sqrMagnitude < .0001f ||
                            (r.Points[j-1]-b).sqrMagnitude < .0001f && (r.Points[j]-a).sqrMagnitude < .0001f) return true;
                return false;
            }
            int stations = 0, entrances = 0, checkedRoad = 0, checkedRiver = 0, trackChecks = 0;
            bool stationsCorrect = true, entrancesCorrect = true, isolatedRoad = true, isolatedTube = true;
            var network=world.Metro;
            if (network != null)
            {
                foreach (int id in network.Stops)
                {
                    Vector2 platform=FlatPoint(network.TrackAt(id));
                    if (Within(platform)) { ++stations; stationsCorrect &= Node(metro,platform); }
                    if (world.TryMetroEntry(id,out var entry) && Within(FlatPoint(entry)))
                    { ++entrances; entrancesCorrect &= Node(surface,FlatPoint(entry)); }
                }
                var coords=network.Line;
                for (int i=1;i<coords.Length && trackChecks<6;i++)
                {
                    var a=coords[i-1];var b=coords[i];
                    if (Within(a) && Within(b) && (b-a).sqrMagnitude > .01f)
                    { trackChecks++; isolatedTube &= Edge(metro,a,b) && !Edge(surface,a,b); }
                }
            }
            void CheckGround(Vector2[][] lines,ref int count)
            {
                foreach (var line in lines)
                {
                    for (int i=1;i<line.Length;i++) if (Within(line[i-1]) && Within(line[i]) &&
                        (line[i]-line[i-1]).sqrMagnitude > .01f)
                    {
                        count++; isolatedRoad &= Edge(surface,line[i-1],line[i]) && !Edge(metro,line[i-1],line[i]);
                        break;
                    }
                    if (count>=4) break;
                }
            }
            if (world.Sketch != null)
            {
                CheckGround(world.Sketch.Roads,ref checkedRoad); CheckGround(world.Sketch.Rivers,ref checkedRiver);
            }
            var layers = surveyUI.Layers;
            Check(layers && surface.Count>0 && metro.Count>0 && AllIn(surface) && AllIn(metro) &&
                layers.SurfaceRenderer.PathCount==surface.Count && layers.MetroRenderer.PathCount==metro.Count,
                tag + "generated and bound surface/metro geometry is clipped to the actual bounded survey rectangle");
            Check(stations>0 && stationsCorrect && entrances>0 && entrancesCorrect &&
                layers.MetroRenderer.NodeCount==stations, tag + "all real platforms and surface entrances have separate XZ-correct nodes");
            Check(checkedRoad>0 && checkedRiver>0 && isolatedRoad && trackChecks>0 && isolatedTube,
                tag + "known authored road, river and live tunnel segments appear only on their own layer");
            Debug.Log("World map transport QA: roads="+checkedRoad+", rivers="+checkedRiver+", track="+trackChecks+
                ", platforms="+stations+", entrances="+entrances+", paths="+surface.Count+"/"+metro.Count);
        }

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
                Check(world.WorldLayoutVersion == SketchRegion.CurrentLayout && WorldBounds.Enabled(world.WorldLayoutVersion) && panel == Panel.Map && surveyUI && surveyUI.IsOpen &&
                    surveyTexture && surveyConfig.WorldMin == WorldBounds.Min && surveyConfig.WorldMax == WorldBounds.Max,
                    tag + "real Map panel opens with the full bounded current-layout seed chart");
                if (!surveyUI || !surveyFog || !surveyMarkers) yield break;
                double timeout = Time.realtimeSinceStartupAsDouble + 100.0;
                while (!surveyTerrainReady && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
                var displayed = surveyUI.Content.Find("Terrain").GetComponent<RawImage>();
                var span = surveyConfig.WorldSize;
                Check(surveyTerrainReady && surveyTexture && displayed.texture == surveyTexture &&
                    Mathf.Max(surveyTexture.width,surveyTexture.height) == SurveyTerrainLongEdge &&
                    Mathf.Abs(surveyTexture.width * span.y/span.x - surveyTexture.height) <= 1.1f &&
                    surveyTexture.wrapMode == TextureWrapMode.Clamp && surveyTexture.mipmapCount > 1 &&
                    surveyTexture.filterMode == FilterMode.Trilinear,
                    tag + "preview resolves to the actual high-resolution, correctly projected and filtered terrain");
                Check(!surveyConfig.ShowGrid && CheckSurveyTerrainDetail(),
                    tag + "GPU base contains native sub-cell detail, not low-resolution repeated square blocks");
                CheckSurveyTransport(tag);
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
                bool oldCreative = creativeMode, oldGuest = lanGuestWorld;
                string oldInput = consoleInput, oldResult = consoleResult, oldCommand = lastCommand;
                try
                {
                    string Submit(string text)
                    {
                        consoleInput = text;
                        SubmitConsoleCommand();
                        return consoleResult;
                    }
                    var originalRevision = surveyFog.Revision;
                    creativeMode = false;
                    var denied = Submit("map reveal");
                    Check(denied.Contains("creative on") && surveyFog.Revision == originalRevision &&
                        !WorldMap.WorldMapCheck.FullyExplored(surveyFog), tag + "real console denies normal-mode reveal without modifying exploration");
                    creativeMode = true;
                    lanGuestWorld = true;
                    try { denied = Submit("map reveal"); }
                    finally { lanGuestWorld = oldGuest; }
                    Check(!string.IsNullOrEmpty(denied) && surveyFog.Revision == originalRevision &&
                        !WorldMap.WorldMapCheck.FullyExplored(surveyFog), tag + "guest authority gate denies reveal even with creative flag");
                    Submit("map reveal extra");
                    Check(surveyFog.Revision == originalRevision && !WorldMap.WorldMapCheck.FullyExplored(surveyFog),
                        tag + "malformed command cannot reveal the map");
                    var reply = Submit("  MAP  REVEAL  ");
                    Check(!string.IsNullOrEmpty(reply) && surveyFog.Revision == originalRevision+1 &&
                        WorldMap.WorldMapCheck.FullyExplored(surveyFog), tag + "closed-map creative console reveals every fog texel");
                    Check(surveyPlaces.Exists(p => p.kind == WorldMap.MapMarkerType.POI) && surveyPlaces.TrueForAll(p =>
                        p.added && surveyMarkers.TryGetWorldPosition(p.id,out var pos) && pos == p.position),
                        tag + "reveal unlocks every generated survey place at its actual position");
                    var fullRevision = surveyFog.Revision;
                    var repeated = Submit("map reveal");
                    Check(!string.IsNullOrEmpty(repeated) && repeated != reply && surveyFog.Revision == fullRevision &&
                        beforeCheckpoint == JsonUtility.ToJson(SaveDisk.ReadSlot(1).State),
                        tag + "repeating the command does not upload again or change the gameplay checkpoint");
                }
                finally
                {
                    creativeMode = oldCreative; lanGuestWorld = oldGuest;
                    consoleInput = oldInput; consoleResult = oldResult; lastCommand = oldCommand;
                }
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
                Check(WorldMap.WorldMapCheck.FullyExplored(surveyFog) && surveyPlaces.TrueForAll(p => p.added),
                    tag + "full reveal and its discovered POIs are restored from the personal slot journal");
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
