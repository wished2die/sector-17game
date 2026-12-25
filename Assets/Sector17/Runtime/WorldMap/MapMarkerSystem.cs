using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Sector17.WorldMap
{
    public enum MapMarkerType { Personal, Death, POI, Base }

    /// <summary>World-space marker registry and its non-interactive uGUI projection. The map routes pointer input.</summary>
    [DisallowMultipleComponent]
    public sealed class MapMarkerSystem : MonoBehaviour
    {
        public const string DeathMarkerId = "death";
        const int PersonalLimitMax = 128;
        const int MaxTextLength = 96;
        const int PersonalIconCount = 4;
        const float IconSize = 23f;
        const float PickRadius = 13f;

        [SerializeField] WorldMapConfig config;
        [SerializeField] RectTransform markerLayer;
        [SerializeField] Transform player;
        [SerializeField, Range(1, PersonalLimitMax)] int personalLimit = 12;
        [SerializeField] Color32[] palette =
        {
            new Color32(255, 185, 71, 255), new Color32(85, 201, 232, 255),
            new Color32(235, 102, 101, 255), new Color32(135, 214, 126, 255),
            new Color32(211, 159, 241, 255)
        };

        [Serializable]
        sealed class Record
        {
            public string id;
            public MapMarkerType type;
            public Vector3 world;
            public string name;
            public Color32 color;
            public int icon;
            [NonSerialized] public MapMarkerGlyph glyph;
        }

        [Serializable]
        sealed class Saved { public int version; public Record[] markers; }

        readonly Dictionary<string, Record> byId = new Dictionary<string, Record>(StringComparer.Ordinal);
        readonly List<Record> ordered = new List<Record>(32);
        readonly Stack<MapMarkerGlyph> pool = new Stack<MapMarkerGlyph>();
        RectTransform boundary, tip;
        TextMeshProUGUI tipText;
        Record hover;
        int hoverDistance = int.MinValue;
        int version, pickedVersion = -1;
        Vector2 lastLocal, lastLayerSize;
        float viewScale = 1f;
        MapViewMode displayMode;

        public event Action PersonalChanged;
        public int MarkerCount => ordered.Count;
        public int PersonalCount { get; private set; }
        public int PersonalLimit => Mathf.Clamp(personalLimit, 1, PersonalLimitMax);
        public int ColorCount => Mathf.Max(1, palette != null ? palette.Length : 0);
        public int IconCount => PersonalIconCount;
        public int SelectedColor { get; private set; }
        public int SelectedIcon { get; private set; }

        void Start()
        {
            if (config && markerLayer && !boundary) Configure(config, markerLayer, player);
        }

        /// <summary>Use a stretched, unrotated layer with the same rectangle as the map texture (+Z up).</summary>
        public void Configure(WorldMapConfig mapConfig, RectTransform layer, Transform trackedPlayer)
        {
            if (!mapConfig || !layer) throw new ArgumentException("World map config and marker layer are required.");
            ClearHover();
            config = mapConfig;
            markerLayer = layer;
            player = trackedPlayer;
            var mask = layer.GetComponentInParent<RectMask2D>(true);
            boundary = mask ? mask.rectTransform : layer;
            if (tip) tip.SetParent(boundary, false);
            for (int i = 0; i < ordered.Count; ++i)
            {
                var record = ordered[i];
                if (!record.glyph) record.glyph = Acquire();
                record.glyph.rectTransform.SetParent(layer, false);
                Project(record);
            }
            foreach (var glyph in pool) if (glyph) glyph.transform.SetParent(layer, false);
            ++version;
        }

        public void SetPersonalStyle(int colorIndex, int iconIndex)
        {
            SelectedColor = Mathf.Clamp(colorIndex, 0, ColorCount - 1);
            SelectedIcon = Mathf.Clamp(iconIndex, 0, PersonalIconCount - 1);
        }

        public Color GetPaletteColor(int index) =>
            palette != null && palette.Length != 0 ? (Color)palette[Mathf.Clamp(index, 0, palette.Length - 1)] : Color.white;

        /// <summary>Returns the stable ID, or null on invalid input/limit. Reusing an ID of the same kind updates its marker.</summary>
        public string AddMarker(MapMarkerType type, Vector3 world, string name, Color color, int iconIndex = 0, string id = null)
        {
            if (!config || !markerLayer || !ValidPosition(world) || (uint)type > (uint)MapMarkerType.Base) return null;
            if (type == MapMarkerType.Death) id = DeathMarkerId;
            else if (id == DeathMarkerId) return null;
            if (id == null) id = Guid.NewGuid().ToString("N");
            if (id.Length == 0 || id.Length > MaxTextLength) return null;
            var existing = byId.TryGetValue(id, out var record);
            if (existing && record.type != type) return null;
            if (!existing && type == MapMarkerType.Personal && PersonalCount >= PersonalLimit) return null;
            if (!existing)
            {
                record = new Record { id = id, type = type, glyph = Acquire() };
                byId.Add(id, record);
                ordered.Add(record);
                if (type == MapMarkerType.Personal) ++PersonalCount;
            }
            record.world = world;
            record.color = color;
            record.name = string.IsNullOrWhiteSpace(name) ? DefaultName(type)
                : name.Length <= MaxTextLength ? name : name.Substring(0, MaxTextLength);
            record.icon = Mathf.Clamp(iconIndex, 0, PersonalIconCount - 1);
            Project(record);
            if (record == hover) hoverDistance = int.MinValue;
            ++version;
            if (Persistent(type)) NotifyPersonalChanged();
            return id;
        }

        public bool TryPlacePersonal(Vector3 world) =>
            AddMarker(MapMarkerType.Personal, world, DefaultName(MapMarkerType.Personal),
                      GetPaletteColor(SelectedColor), SelectedIcon) != null;

        /// <summary>Only the last death is shown. Height is retained in the data, not in the map projection.</summary>
        public void SetDeathMarker(Vector3 world) =>
            AddMarker(MapMarkerType.Death, world, "Последняя гибель", new Color32(245, 104, 96, 255));

        public bool TryGetWorldPosition(string id, out Vector3 position)
        {
            if (id != null && byId.TryGetValue(id, out var record)) { position = record.world; return true; }
            position = default;
            return false;
        }

        public bool RemoveMarker(string id)
        {
            if (id == null || !byId.TryGetValue(id, out var record)) return false;
            RemoveRecord(record);
            if (Persistent(record.type)) NotifyPersonalChanged();
            return true;
        }

        public void ClearAllMarkers()
        {
            bool changed = PersonalCount > 0 || byId.ContainsKey(DeathMarkerId);
            for (int i = ordered.Count - 1; i >= 0; --i) RemoveRecord(ordered[i]);
            if (changed) NotifyPersonalChanged();
        }

        void RemoveRecord(Record record)
        {
            if (hover == record) ClearHover();
            ordered.Remove(record);
            byId.Remove(record.id);
            if (record.type == MapMarkerType.Personal) --PersonalCount;
            if (record.glyph)
            {
                record.glyph.gameObject.SetActive(false);
                if (pool.Count < 32) pool.Push(record.glyph); else Destroy(record.glyph.gameObject);
            }
            record.glyph = null;
            ++version;
        }

        MapMarkerGlyph Acquire()
        {
            MapMarkerGlyph glyph = null;
            while (!glyph && pool.Count > 0) glyph = pool.Pop();
            if (!glyph)
            {
                var go = new GameObject("Map marker", typeof(RectTransform), typeof(CanvasRenderer));
                go.transform.SetParent(markerLayer, false);
                glyph = go.AddComponent<MapMarkerGlyph>();
                glyph.raycastTarget = false;
            }
            glyph.transform.SetAsLastSibling();
            glyph.gameObject.SetActive(true);
            return glyph;
        }

        void Project(Record record)
        {
            var glyph = record.glyph;
            Vector2 uv = config.WorldToUV(record.world);
            var rt = glyph.rectTransform;
            rt.anchorMin = rt.anchorMax = uv;
            rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(IconSize, IconSize);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one / viewScale;
            glyph.SetAppearance(record.type, record.icon, record.color);
            SetProjectionVisibility(record);
        }

        /// <summary>Use actual localScale applied to the content; pass 1 when zoom resizes rather than scales it.</summary>
        public void SetViewScale(float zoom)
        {
            if (float.IsNaN(zoom) || float.IsInfinity(zoom)) return;
            zoom = Mathf.Max(.001f, zoom);
            if (Mathf.Approximately(viewScale, zoom)) return;
            viewScale = zoom;
            var inv = Vector3.one / zoom;
            for (int i = 0; i < ordered.Count; ++i)
                if (ordered[i].glyph) ordered[i].glyph.rectTransform.localScale = inv;
            ++version;
        }

        /// <summary>Filter only the visible/pickable projection. Pins, discovery and save data are not changed.</summary>
        public void SetDisplayMode(MapViewMode mode)
        {
            if (mode == displayMode) return;
            displayMode = mode;
            ClearHover();
            for (int i = 0; i < ordered.Count; ++i) SetProjectionVisibility(ordered[i]);
            ++version;
        }

        void SetProjectionVisibility(Record record)
        {
            if (!record.glyph) return;
            bool visible = displayMode != MapViewMode.Metro || Persistent(record.type) ||
                           record.id.StartsWith("metro/", StringComparison.Ordinal);
            if (record.glyph.gameObject.activeSelf != visible) record.glyph.gameObject.SetActive(visible);
        }

        static bool Persistent(MapMarkerType type) => type == MapMarkerType.Personal || type == MapMarkerType.Death;
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        bool ValidPosition(Vector3 p) => Finite(p.x) && Finite(p.y) && Finite(p.z) && config.Contains(p);
        static string DefaultName(MapMarkerType type) => type == MapMarkerType.Personal ? "Моя метка" :
            type == MapMarkerType.Death ? "Последняя гибель" : type == MapMarkerType.Base ? "База" : "Точка интереса";

        bool TryPointer(Vector2 screen, Camera cam, out Vector2 local)
        {
            local = default;
            return markerLayer && boundary && markerLayer.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(boundary, screen, cam)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(markerLayer, screen, cam, out local)
                && markerLayer.rect.Contains(local, true);
        }

        Record Pick(Vector2 local, bool personalOnly)
        {
            var rect = markerLayer.rect;
            float best = PickRadius * PickRadius / (viewScale * viewScale);
            Record result = null;
            for (int i = ordered.Count - 1; i >= 0; --i)
            {
                var record = ordered[i];
                if ((personalOnly && record.type != MapMarkerType.Personal) || !record.glyph || !record.glyph.gameObject.activeSelf) continue;
                var point = Rect.NormalizedToPoint(rect, record.glyph.rectTransform.anchorMin);
                float d = (local - point).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                result = record;
            }
            return result;
        }

        public bool TryRemovePersonalAt(Vector2 screenPoint, Camera uiCamera)
        {
            if (!TryPointer(screenPoint, uiCamera, out var p)) return false;
            var record = Pick(p, true);
            return record != null && RemoveMarker(record.id);
        }

        public string GetIconName(int index)
        {
            switch (Mathf.Clamp(index, 0, PersonalIconCount - 1))
            {
                case 1: return "Флаг";
                case 2: return "Крест";
                case 3: return "Ромб";
                default: return "Метка";
            }
        }

        /// <summary>Call while the pointer is over the open map. Cached picking avoids idle-frame scans.</summary>
        public void UpdateHover(Vector2 screenPoint, Camera uiCamera)
        {
            if (!TryPointer(screenPoint, uiCamera, out var local)) { ClearHover(); return; }
            var size = markerLayer.rect.size;
            if (version != pickedVersion || size != lastLayerSize || local != lastLocal)
            {
                var candidate = Pick(local, false);
                if (candidate != hover)
                {
                    hover = candidate;
                    hoverDistance = int.MinValue;
                }
                pickedVersion = version;
                lastLayerSize = size;
                lastLocal = local;
            }
            if (hover == null)
            {
                if (tip && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
                return;
            }
            EnsureTip();
            if (!tip.gameObject.activeSelf) { tip.SetAsLastSibling(); tip.gameObject.SetActive(true); }
            var from = player ? player.position : hover.world;
            float dx = from.x - hover.world.x, dz = from.z - hover.world.z;
            int distance = player ? Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dz * dz)) : -1;
            if (distance != hoverDistance)
            {
                hoverDistance = distance;
                tipText.text = distance < 0 ? hover.name : hover.name + "  ·  " + distance + " м";
            }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boundary, screenPoint, uiCamera, out var p)) return;
            var bounds = boundary.rect;
            float width = Mathf.Min(244f, bounds.width), height = Mathf.Min(34f, bounds.height);
            var extent = new Vector2(width, height);
            if (tip.sizeDelta != extent) tip.sizeDelta = extent;
            var pos = new Vector2(Mathf.Clamp(p.x + 12, bounds.xMin, bounds.xMax - width),
                                  Mathf.Clamp(p.y + 12, bounds.yMin, bounds.yMax - height));
            if (tip.anchoredPosition != pos) tip.anchoredPosition = pos;
        }

        void EnsureTip()
        {
            if (tip) return;
            var bg = new GameObject("Marker tooltip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tip = (RectTransform)bg.transform;
            tip.SetParent(boundary, false);
            tip.anchorMin = tip.anchorMax = boundary.pivot;
            tip.pivot = Vector2.zero;
            var image = bg.GetComponent<Image>();
            image.color = new Color(.07f, .08f, .09f, .96f);
            image.raycastTarget = false;
            var label = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            tipText = label.GetComponent<TextMeshProUGUI>();
            var rt = tipText.rectTransform;
            rt.SetParent(tip, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8, 2); rt.offsetMax = new Vector2(-8, -2);
            tipText.font = RustUITheme.Typeface;
            tipText.fontSize = 15; tipText.alignment = TextAlignmentOptions.MidlineLeft;
            tipText.textWrappingMode=TextWrappingModes.Normal; tipText.overflowMode=TextOverflowModes.Truncate;
            tipText.enableAutoSizing=true; tipText.fontSizeMin=10; tipText.fontSizeMax=15;
            tipText.raycastTarget=false; tipText.richText=false;
        }

        public void ClearHover()
        {
            hover = null;
            pickedVersion = -1;
            if (tip && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }

        void OnDisable() => ClearHover();

        void OnDestroy()
        {
            for (int i = 0; i < ordered.Count; ++i)
                if (ordered[i].glyph) Destroy(ordered[i].glyph.gameObject);
            while (pool.Count != 0)
            {
                var glyph = pool.Pop();
                if (glyph) Destroy(glyph.gameObject);
            }
            if (tip) Destroy(tip.gameObject);
        }

        public string SavePersonalData()
        {
            var records = new Record[PersonalCount + (byId.ContainsKey(DeathMarkerId) ? 1 : 0)];
            int at = 0;
            for (int i = 0; i < ordered.Count; ++i)
                if (Persistent(ordered[i].type)) records[at++] = ordered[i];
            return JsonUtility.ToJson(new Saved { version = 1, markers = records });
        }

        /// <summary>Restores only personal/death pins. Invalid payloads leave current data unchanged.</summary>
        public bool LoadPersonalData(string json)
        {
            if (!config || !markerLayer || string.IsNullOrEmpty(json) || json.Length > 131072) return false;
            Saved data;
            try { data = JsonUtility.FromJson<Saved>(json); }
            catch (ArgumentException) { return false; }
            if (data == null || data.version != 1 || data.markers == null || data.markers.Length > PersonalLimitMax + 1) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int personal = 0;
            foreach (var r in data.markers)
            {
                if (r == null || !Persistent(r.type) || string.IsNullOrEmpty(r.id) || r.id.Length > MaxTextLength ||
                    !ids.Add(r.id) || (r.type == MapMarkerType.Death) != (r.id == DeathMarkerId) || !ValidPosition(r.world) ||
                    (byId.TryGetValue(r.id, out var old) && !Persistent(old.type))) return false;
                if (r.type == MapMarkerType.Personal && ++personal > PersonalLimit) return false;
            }
            restoring = true;
            try
            {
                for (int i = ordered.Count - 1; i >= 0; --i) if (Persistent(ordered[i].type)) RemoveRecord(ordered[i]);
                foreach (var r in data.markers) AddMarker(r.type, r.world, r.name, r.color, r.icon, r.id);
            }
            finally { restoring = false; }
            return true;
        }

        bool restoring;
        void NotifyPersonalChanged() { if (!restoring) PersonalChanged?.Invoke(); }
    }

    /// <summary>Small procedural UI icons, independent of fonts, atlases and imported sprites.</summary>
    internal sealed class MapMarkerGlyph : MaskableGraphic
    {
        int symbol;
        public void SetAppearance(MapMarkerType type, int icon, Color tint)
        {
            int shape = type == MapMarkerType.Death ? 4 : type == MapMarkerType.Base ? 5 : icon;
            if (symbol != shape) { symbol = shape; SetVerticesDirty(); }
            color = tint;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * .46f;
            Draw(mesh, rect.center, radius, new Color32(24, 27, 30, 245));
            Draw(mesh, rect.center, radius * .76f, color);
        }

        void Draw(VertexHelper mesh, Vector2 center, float s, Color32 c)
        {
            switch (symbol)
            {
                case 1: // flag
                    Quad(mesh, center, s, c, -.6f, -1, -.4f, -1, -.4f, 1, -.6f, 1);
                    Tri(mesh, center, s, c, -.42f, 1, .95f, .56f, -.42f, .12f); break;
                case 2: // cross
                    Quad(mesh, center, s, c, -.26f, -1, .26f, -1, .26f, 1, -.26f, 1);
                    Quad(mesh, center, s, c, -1, -.26f, 1, -.26f, 1, .26f, -1, .26f); break;
                case 3: // diamond
                    Quad(mesh, center, s, c, 0, -1, 1, 0, 0, 1, -1, 0); break;
                case 4: // death
                    Quad(mesh, center, s, c, -.92f, -.61f, -.61f, -.92f, .92f, .61f, .61f, .92f);
                    Quad(mesh, center, s, c, .61f, -.92f, .92f, -.61f, -.61f, .92f, -.92f, .61f); break;
                case 5: // base
                    Quad(mesh, center, s, c, -.61f, -.8f, .61f, -.8f, .61f, .15f, -.61f, .15f);
                    Tri(mesh, center, s, c, -.97f, .07f, .97f, .07f, 0, 1); break;
                default: // pin
                    Tri(mesh, center, s, c, 0, -1, .75f, .2f, -.75f, .2f);
                    Quad(mesh, center, s, c, -.75f, .2f, .75f, .2f, .53f, .87f, -.53f, .87f); break;
            }
        }

        static void Tri(VertexHelper m, Vector2 p, float s, Color32 c, float ax, float ay, float bx, float by, float cx, float cy)
        {
            int n = m.currentVertCount;
            m.AddVert(p + new Vector2(ax, ay) * s, c, Vector2.zero);
            m.AddVert(p + new Vector2(bx, by) * s, c, Vector2.zero);
            m.AddVert(p + new Vector2(cx, cy) * s, c, Vector2.zero);
            m.AddTriangle(n, n + 2, n + 1);
        }

        static void Quad(VertexHelper m, Vector2 p, float s, Color32 c, float ax, float ay, float bx, float by,
            float cx, float cy, float dx, float dy)
        {
            int n = m.currentVertCount;
            m.AddVert(p + new Vector2(ax, ay) * s, c, Vector2.zero);
            m.AddVert(p + new Vector2(bx, by) * s, c, Vector2.zero);
            m.AddVert(p + new Vector2(cx, cy) * s, c, Vector2.zero);
            m.AddVert(p + new Vector2(dx, dy) * s, c, Vector2.zero);
            m.AddTriangle(n, n + 2, n + 1); m.AddTriangle(n, n + 3, n + 2);
        }
    }
}
