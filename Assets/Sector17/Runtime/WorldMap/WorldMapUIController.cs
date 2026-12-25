using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Sector17.WorldMap
{
    /// <summary>North-up uGUI atlas. The exploration service stays active while its canvas is closed.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldMapUIController : MonoBehaviour
    {
        [Header("Standalone prefab (optional when calling Configure)")]
        [SerializeField] WorldMapConfig config;
        [SerializeField] Transform player;
        [SerializeField] MapFogOfWar fog;
        [SerializeField] MapMarkerSystem markers;
        [SerializeField] MapBackgroundCapture background;
        [SerializeField] KeyCode openKey = KeyCode.M;
        [SerializeField] bool externalInput;
        [SerializeField] bool manageCursor = true;

        public event Action<bool> OpenChanged;
        public bool IsOpen { get; private set; }
        public float MapZoom { get; private set; } = 1f;
        public RectTransform Viewport { get; private set; }
        public RectTransform Content { get; private set; }
        public MapLayerController Layers { get; private set; }

        static readonly Color Ink = new Color32(22,24,26,255);
        static readonly Color Muted = new Color32(174,180,185,255);
        static readonly Color Amber = new Color(.96f,.77f,.41f,1f);

        GameObject canvasObject;
        RectTransform markerLayer, playerArrow, colorButton, iconButton, alternateButton, closeButton;
        readonly RectTransform[] viewButtons = new RectTransform[3];
        readonly Image[] viewBackgrounds = new Image[3];
        MapSplineRenderer surfaceRenderer, metroRenderer;
        RawImage underlay, veil;
        MapGridGraphic grid;
        Material fogMaterial;
        Font font;
        TextMeshProUGUI cellText, iconText, zoomText, alternateText, refinementText;
        Image swatch;
        CursorLockMode previousLock;
        bool previousCursor, configured, dragging;
        Vector2 previousPointer, viewportSize;
        string previousCell, alternateLabel;
        Action alternateAction;
        int openedFrame;

        void Start()
        {
            if (configured || !config || !player) return;
            if (!fog) fog = GetComponent<MapFogOfWar>();
            if (!markers) markers = GetComponent<MapMarkerSystem>();
            if (!background) background = GetComponent<MapBackgroundCapture>();
            if (!fog || !markers || !background) return;
            fog.Configure(config,player);
            background.Configure(config);
            background.EnsureBackground();
            Configure(config,player,fog,markers,background,externalInput,manageCursor);
        }

        /// <summary>Bind an existing exploration service and background provider. For game-managed keys/cursor set externalInput=true and manageCursor=false.</summary>
        public void Configure(WorldMapConfig config, Transform player, MapFogOfWar fog, MapMarkerSystem markers,
            MapBackgroundCapture background, bool externalInput = false, bool manageCursor = true)
        {
            if (!config || !player || !fog || !markers || !background) throw new ArgumentException("World map references must be assigned.");
            SetOpen(false);
            this.config=config; this.player=player; this.fog=fog; this.markers=markers; this.background=background;
            this.externalInput=externalInput; this.manageCursor=manageCursor;
            if (!canvasObject) BuildUI();
            grid.gameObject.SetActive(config.ShowGrid);
            cellText.gameObject.SetActive(config.ShowGrid);
            previousCell=null;
            zoomText.rectTransform.anchoredPosition=new Vector2(config.ShowGrid ? 299 : 224,-8);
            grid.Configure(config,Viewport,font);
            markers.Configure(config,markerLayer,player);
            Layers.Configure(config,underlay,surfaceRenderer,metroRenderer);
            ApplyModeStyle(Layers.Mode);
            MapZoom=config.MinZoom;
            Content.anchoredPosition=Vector2.zero;
            viewportSize=Vector2.zero;
            RefreshStyle();
            configured=true;
        }

        /// <summary>Expose another atlas or project action without coupling this UI to a specific game.</summary>
        public void SetAlternateAction(string label, Action callback)
        {
            alternateLabel=label; alternateAction=callback;
            if (alternateButton) { alternateButton.gameObject.SetActive(callback != null); alternateText.text=label; }
        }

        /// <summary>Assign surface roads and underground routes in world XZ after Configure.</summary>
        public void SetRoutes(IReadOnlyList<MapRoutePath> surface, IReadOnlyList<MapRoutePath> metro) =>
            Layers.SetRoutes(surface,metro);

        /// <summary>Show a low-key status only while a progressive terrain preview is being refined.</summary>
        public void SetTerrainRefining(bool refining)
        {
            if (refinementText && refinementText.gameObject.activeSelf != refining)
                refinementText.gameObject.SetActive(refining);
        }

        public void ToggleMap() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (open == IsOpen || (open && (!configured || !isActiveAndEnabled))) return;
            IsOpen=open;
            if (open)
            {
                if (manageCursor)
                {
                    previousLock=Cursor.lockState; previousCursor=Cursor.visible;
                    Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
                }
                canvasObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
                background.EnsureBackground();
                SyncTextures();
                RefreshGeometry(true);
                RefreshStyle();
                UpdatePlayer();
                openedFrame=Time.frameCount;
            }
            else
            {
                dragging=false;
                if (Layers) Layers.SetMode(Layers.Mode,true);
                if (markers) markers.ClearHover();
                if (canvasObject) canvasObject.SetActive(false);
                if (manageCursor) { Cursor.lockState=previousLock; Cursor.visible=previousCursor; }
            }
            OpenChanged?.Invoke(open);
        }

        void Update()
        {
            if (!configured) return;
            if (!externalInput)
            {
                if (openKey != KeyCode.None && Input.GetKeyDown(openKey)) { ToggleMap(); return; }
                if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) { SetOpen(false); return; }
            }
            if (!IsOpen) return;
            RefreshGeometry(false);
            SyncTextures(); UpdatePlayer();
            if (Time.frameCount == openedFrame) return;

            Vector2 screen = Input.mousePosition;
            bool left = Input.GetMouseButtonDown(0);
            if (left)
            {
                if (Hit(closeButton,screen)) { SetOpen(false); return; }
                if (alternateAction != null && Hit(alternateButton,screen)) { alternateAction(); return; }
                for (int i=0; i<viewButtons.Length; ++i)
                    if (Hit(viewButtons[i],screen)) { dragging=false; Layers.SetMode((MapViewMode)i); return; }
                if (Hit(colorButton,screen))
                { markers.SetPersonalStyle((markers.SelectedColor+1)%Mathf.Max(1,markers.ColorCount),markers.SelectedIcon); RefreshStyle(); return; }
                if (Hit(iconButton,screen))
                { markers.SetPersonalStyle(markers.SelectedColor,(markers.SelectedIcon+1)%Mathf.Max(1,markers.IconCount)); RefreshStyle(); return; }
            }

            bool inside=Hit(Viewport,screen);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport,screen,null,out Vector2 pointer);
            if (!dragging && inside && (Input.GetMouseButtonDown(2) || (left && Input.GetKey(KeyCode.Space))))
            { dragging=true; previousPointer=pointer; }
            if (dragging)
            {
                if (!Input.GetMouseButton(2) && !(Input.GetKey(KeyCode.Space) && Input.GetMouseButton(0))) dragging=false;
                else { PanBy((pointer-previousPointer)*config.PanSpeed); previousPointer=pointer; markers.ClearHover(); return; }
            }
            if (inside && Input.mouseScrollDelta.y != 0f) ZoomAt(screen,Input.mouseScrollDelta.y);
            if (inside && TryScreenToWorld(screen,out Vector3 world))
            {
                if (left) markers.TryPlacePersonal(world);
                if (Input.GetMouseButtonDown(1)) markers.TryRemovePersonalAt(screen,null);
                markers.UpdateHover(screen,null);
                if (config.ShowGrid)
                {
                    string cell=GridCellAt(world);
                    if (previousCell!=cell) { previousCell=cell; cellText.text=cell; }
                }
            }
            else
            {
                markers.ClearHover();
                if (previousCell!=null) { previousCell=null; cellText.text="··"; }
            }
        }

        /// <summary>Converts a screen click to a world XZ position; ignores margins and letterboxing.</summary>
        public bool TryScreenToWorld(Vector2 screenPoint,out Vector3 world)
        {
            world=default;
            if (!IsOpen || !Hit(Viewport,screenPoint) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(Content,screenPoint,null,out Vector2 p)) return false;
            Rect r=Content.rect;
            if (r.width<=0f || r.height<=0f || p.x<r.xMin || p.x>r.xMax || p.y<r.yMin || p.y>r.yMax) return false;
            world=config.UVToWorld(new Vector2((p.x-r.xMin)/r.width,(p.y-r.yMin)/r.height));
            return true;
        }

        public string GridCellAt(Vector3 world) => grid && config ? grid.CellAt(config.WorldToUV(world)) : string.Empty;

        /// <summary>Zoom around the mouse, then constrain camera translation to the chart extents.</summary>
        public void ZoomAt(Vector2 screenPoint,float wheelDelta)
        {
            if (!IsOpen || !Hit(Viewport,screenPoint) || wheelDelta==0f) return;
            float next=Mathf.Clamp(MapZoom*Mathf.Exp(Mathf.Clamp(wheelDelta*config.ZoomSensitivity,-6f,6f)),config.MinZoom,config.MaxZoom);
            if (Mathf.Approximately(next,MapZoom)) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport,screenPoint,null,out Vector2 p);
            Vector2 target=p-(p-Content.anchoredPosition)*(next/MapZoom);
            MapZoom=next;
            ApplyTransform(target,true);
        }

        /// <summary>Pan in viewport-local units (already independent of canvas resolution).</summary>
        public void PanBy(Vector2 viewportLocalDelta)
        {
            if (IsOpen && viewportLocalDelta.sqrMagnitude>0f) ApplyTransform(Content.anchoredPosition+viewportLocalDelta,false);
        }

        void RefreshGeometry(bool force)
        {
            Vector2 v = Viewport.rect.size;
            if ((!force && v==viewportSize) || v.x<=0 || v.y<=0) return;
            Vector2 old=Content.sizeDelta;
            viewportSize=v;
            Vector2 span=config.WorldMax-config.WorldMin;
            Content.sizeDelta=span*Mathf.Min(v.x/span.x,v.y/span.y);
            Vector2 target=Content.anchoredPosition;
            if (old.x>0 && old.y>0) target=Vector2.Scale(target,new Vector2(Content.sizeDelta.x/old.x,Content.sizeDelta.y/old.y));
            ApplyTransform(target,true);
        }

        void ApplyTransform(Vector2 target,bool resized)
        {
            Vector2 margin=(Content.sizeDelta*MapZoom-Viewport.rect.size)*.5f;
            margin=Vector2.Max(Vector2.zero,margin);
            if (resized)
            {
                Content.localScale=Vector3.one*MapZoom;
                playerArrow.localScale=Vector3.one/MapZoom;
                markers.SetViewScale(MapZoom);
                Layers.SetZoom(MapZoom);
                zoomText.text="×"+MapZoom.ToString("0.0");
            }
            Content.anchoredPosition=new Vector2(Mathf.Clamp(target.x,-margin.x,margin.x),Mathf.Clamp(target.y,-margin.y,margin.y));
            if (config.ShowGrid) grid.Refresh(MapZoom,resized);
        }

        internal void FocusExploredArea()
        {
            if(!IsOpen || !player || !config.Contains(player.position) || Content.sizeDelta.x<=0)return;
            // Keep the first explored circle legible on kilometre-scale maps.
            float radius=config.RevealRadius*Content.sizeDelta.x/config.WorldSize.x;
            MapZoom=Mathf.Clamp(36f/Mathf.Max(radius,.01f),config.MinZoom,config.MaxZoom);
            var offset=Vector2.Scale(config.WorldToUV(player.position)-Vector2.one*.5f,Content.sizeDelta);
            ApplyTransform(-offset*MapZoom,true);
        }

        void UpdatePlayer()
        {
            bool visible=player && config.Contains(player.position);
            if (playerArrow.gameObject.activeSelf!=visible) playerArrow.gameObject.SetActive(visible);
            if (!visible) return;
            Vector2 uv=config.WorldToUV(player.position);
            if (playerArrow.anchorMin!=uv) { playerArrow.anchorMin=playerArrow.anchorMax=uv; playerArrow.anchoredPosition=Vector2.zero; }
            playerArrow.localRotation=Quaternion.Euler(0,0,-player.eulerAngles.y);
        }

        void SyncTextures()
        {
            Texture map=background.BackgroundTexture;
            if (underlay.texture!=map) underlay.texture=map;
            underlay.enabled=map;
            Texture mask=fog.FogTexture;
            // Fail closed if a project's custom build rules stripped this Resources shader.
            veil.texture=fogMaterial && mask ? mask : Texture2D.whiteTexture;
            veil.enabled=true;
        }

        void ApplyModeStyle(MapViewMode mode)
        {
            for (int i=0; i<viewBackgrounds.Length; ++i)
                viewBackgrounds[i].color=(int)mode==i ? new Color32(205,65,43,255) : new Color32(44,48,52,255);
            if (markers) markers.SetDisplayMode(mode);
        }

        void ModeButton(RectTransform parent, MapViewMode mode, string caption, float x, float width)
        {
            var r=Button(parent,"Mode"+mode,new Vector2(.5f,1),new Vector2(0,1),new Vector2(x,-46),
                new Vector2(width,28),out var label);
            label.text=caption;
            viewButtons[(int)mode]=r;
            viewBackgrounds[(int)mode]=r.GetComponent<Image>();
        }

        void RefreshStyle()
        {
            swatch.color=markers.GetPaletteColor(markers.SelectedColor);
            iconText.text=markers.GetIconName(markers.SelectedIcon)+"  ›";
        }

        static bool Hit(RectTransform rt,Vector2 p) =>
            rt && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt,p,null);

        void BuildUI()
        {
            font=RustUITheme.LegacyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=Node("WorldMapCanvas",transform);
            canvasObject=root.gameObject;
            var canvas=canvasObject.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=900;
            var scaler=canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight=.5f;

            var panel=Fill("Chart",root);
            Paint(panel,Ink);
            if(RustUITheme.Grain){var grain=Fill("LicensedGrain",panel).gameObject.AddComponent<RawImage>();grain.texture=RustUITheme.Grain;grain.uvRect=new Rect(0,0,4,3);grain.color=new Color(.38f,.39f,.40f,.022f);grain.raycastTarget=false;}
            var title=Label("Title",panel,"ПОЛЕВАЯ КАРТА",20,TextAnchor.MiddleLeft,Color.white);
            Box(title.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(20,-8),new Vector2(210,36));
            cellText=Label("GridReference",panel,"··",18,TextAnchor.MiddleLeft,Amber);
            Box(cellText.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(224,-8),new Vector2(72,36));
            zoomText=Label("Scale",panel,"",14,TextAnchor.MiddleLeft,Muted);
            Box(zoomText.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(299,-8),new Vector2(78,36));
            alternateButton=Button(panel,"OtherAtlas",new Vector2(1,1),new Vector2(1,1),new Vector2(-122,-8),new Vector2(192,35),out alternateText);
            alternateText.text=alternateLabel; alternateButton.gameObject.SetActive(alternateAction!=null);
            closeButton=Button(panel,"Close",new Vector2(1,1),new Vector2(1,1),new Vector2(-16,-8),new Vector2(98,35),out var close);
            close.text="Закрыть";

            // Dedicated control strip outside the viewport: switching a view cannot also drop/remove a pin.
            refinementText=Label("TerrainRefining",panel,"Уточнение карты…",13,TextAnchor.MiddleLeft,Muted);
            Box(refinementText.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(20,-46),new Vector2(150,28));
            refinementText.gameObject.SetActive(false);
            ModeButton(panel,MapViewMode.Surface,"Поверхность",-142,120);
            ModeButton(panel,MapViewMode.Metro,"Метро",-18,76);
            ModeButton(panel,MapViewMode.Combined,"Вместе",62,80);
            Viewport=Fill("Viewport",panel); Viewport.offsetMin=new Vector2(16,54); Viewport.offsetMax=new Vector2(-16,-80);
            Paint(Viewport,new Color(.09f,.12f,.12f,1)); Viewport.gameObject.AddComponent<RectMask2D>();
            Content=Node("MapContent",Viewport); Content.anchorMin=Content.anchorMax=Content.pivot=new Vector2(.5f,.5f);
            underlay=Fill("Terrain",Content).gameObject.AddComponent<RawImage>(); underlay.raycastTarget=false;
            Layers=Content.gameObject.AddComponent<MapLayerController>();
            Layers.ModeChanged+=ApplyModeStyle;
            surfaceRenderer=Fill("SurfaceRoutes",Content).gameObject.AddComponent<MapSplineRenderer>();
            metroRenderer=Fill("MetroRoutes",Content).gameObject.AddComponent<MapSplineRenderer>();
            veil=Fill("Fog",Content).gameObject.AddComponent<RawImage>(); veil.raycastTarget=false; veil.color=new Color(.085f,.115f,.12f,1);
            var shader=Resources.Load<Shader>("Sector17/WorldMapFog");
            if (shader && shader.isSupported) { fogMaterial=new Material(shader) {name="World map fog (runtime)"}; veil.material=fogMaterial; }
            else Debug.LogError("WorldMapFog shader unavailable: unexplored terrain will stay covered.",this);
            grid=Fill("Grid",Content).gameObject.AddComponent<MapGridGraphic>();
            markerLayer=Fill("Markers",Content);
            playerArrow=Node("PlayerHeading",Content); playerArrow.sizeDelta=new Vector2(24,24);
            playerArrow.gameObject.AddComponent<WorldMapPlayerGraphic>().raycastTarget=false;

            colorButton=Button(panel,"PinColor",Vector2.zero,Vector2.zero,new Vector2(16,8),new Vector2(107,35),out var colorText);
            colorText.text="Цвет  ›"; colorText.rectTransform.offsetMin=new Vector2(20,0);
            var chip=Node("Swatch",colorButton);
            Box(chip,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(10,0),new Vector2(13,13));
            swatch=Paint(chip,Amber);
            iconButton=Button(panel,"PinSymbol",Vector2.zero,Vector2.zero,new Vector2(130,8),new Vector2(115,35),out iconText);
            var hints=Label("Controls",panel,"ЛКМ: метка     ПКМ: убрать     Колесо: масштаб     СКМ: сдвиг",14,TextAnchor.MiddleRight,Muted);
            hints.rectTransform.anchorMin=Vector2.zero; hints.rectTransform.anchorMax=Vector2.right;
            hints.rectTransform.offsetMin=new Vector2(254,8); hints.rectTransform.offsetMax=new Vector2(-16,43);
            canvasObject.SetActive(false);
        }

        RectTransform Button(RectTransform parent,string name,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size,out TextMeshProUGUI label)
        {
            var box=Node(name,parent); Box(box,anchor,pivot,pos,size);
            Paint(box,new Color32(44,48,52,255)); label=Label("Label",box,"",15,TextAnchor.MiddleCenter,Color.white);
            return box;
        }

        TextMeshProUGUI Label(string name,RectTransform parent,string value,int size,TextAnchor alignment,Color color)
        {
            var label=Fill(name,parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget=false; label.font=RustUITheme.Typeface; label.fontSize=size; label.color=color;
            label.alignment=alignment==TextAnchor.MiddleCenter?TextAlignmentOptions.Center:alignment==TextAnchor.MiddleRight?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode=TextWrappingModes.Normal; label.overflowMode=TextOverflowModes.Truncate; label.richText=false; label.text=value;
            return label;
        }

        static RectTransform Node(string name,Transform parent)
        {
            var obj=new GameObject(name,typeof(RectTransform)); obj.layer=5;
            var rect=(RectTransform)obj.transform; rect.SetParent(parent,false); return rect;
        }

        static RectTransform Fill(string name,Transform parent)
        {
            var r=Node(name,parent); r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one;
            r.offsetMin=Vector2.zero; r.offsetMax=Vector2.zero; return r;
        }

        static void Box(RectTransform rt,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size)
        { rt.anchorMin=rt.anchorMax=anchor; rt.pivot=pivot; rt.sizeDelta=size; rt.anchoredPosition=position; }

        static Image Paint(RectTransform rect,Color color)
        { var image=rect.gameObject.AddComponent<Image>(); image.color=color; image.raycastTarget=false; return image; }

        void OnDisable() => SetOpen(false);
        void OnDestroy()
        {
            SetOpen(false);
            if (Layers) Layers.ModeChanged-=ApplyModeStyle;
            if (fogMaterial) Destroy(fogMaterial);
            if (canvasObject) Destroy(canvasObject);
        }
    }
}