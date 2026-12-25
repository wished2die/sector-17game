using System.Collections;
using System.Collections.Generic;
using Sector17.WorldMap;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int SurveyLegacyMpp = 16;
        GameObject surveyRoot;
        Transform surveyAnchor;
        WorldMapConfig surveyConfig;
        MapFogOfWar surveyFog;
        MapMarkerSystem surveyMarkers;
        WorldMapUIController surveyUI;
        MapBackgroundCapture surveyBackground;
        Texture2D surveyTexture;
        IEnumerator surveyTerrainRefiner;
        uint surveyTerrainGeneration;
        bool surveyTerrainReady;
        SaveDisk.MapJournal surveyJournal;
        bool surveyLegacy, surveyPersonalDirty;
        uint surveySavedRevision, surveyDisplayedRevision;
        float surveyFlushTime, surveyOwnershipAt;
        readonly int[] surveyOwners = { -1, -1, -1, -1 };
        readonly List<SurveyPlace> surveyPlaces = new List<SurveyPlace>(64);

        sealed class SurveyPlace
        {
            internal string id, title;
            internal Vector3 position;
            internal Color color;
            internal MapMarkerType kind;
            internal bool added;
        }

        // The player in an indoor simulation is not at that interior's coordinates on the exterior map.
        void SyncSurveyAnchor()
        {
            if (surveyAnchor && pawn)
                surveyAnchor.SetPositionAndRotation(ExteriorPoint, Quaternion.Euler(0, previous.Count == 0 ? yaw : previous[0].Yaw, 0));
        }

        void BeginSurveyMap()
        {
            for (int i = 0; i < surveyOwners.Length; ++i) surveyOwners[i] = -1;
            var template = Resources.Load<WorldMapConfig>("Sector17/WorldMapConfig");
            surveyConfig = template ? Instantiate(template) : ScriptableObject.CreateInstance<WorldMapConfig>();
            if (BoundedAtlas) surveyConfig.SetBounds(WorldBounds.Min, WorldBounds.Max);
            else
            {
                bool sketch = world.Sketch != null;
                var center = sketch ? AtlasOverview : FlatPoint(world.Base);
                var extent = new Vector2(170, 113) * (sketch ? AtlasInitialScale(0) : SurveyLegacyMpp);
                surveyConfig.SetBounds(center - extent, center + extent);
            }
            surveyRoot = new GameObject("Карта разведки");
            surveyRoot.transform.SetParent(transform, false);
            surveyAnchor = new GameObject("Указатель исследователя").transform;
            surveyAnchor.SetParent(surveyRoot.transform, false);
            SyncSurveyAnchor();
            surveyFog = surveyRoot.AddComponent<MapFogOfWar>();
            surveyFog.Configure(surveyConfig, surveyAnchor);
            surveyMarkers = surveyRoot.AddComponent<MapMarkerSystem>();
            // Pins and exploration exist even if the player never opens the canvas.
            var parking = new GameObject("Метки до открытия карты", typeof(RectTransform));
            parking.transform.SetParent(surveyRoot.transform, false);
            parking.SetActive(false);
            surveyMarkers.Configure(surveyConfig, (RectTransform)parking.transform, surveyAnchor);
            surveyJournal = new SaveDisk.MapJournal(activeWorldSlot, activeWorldKey, state.seed, lanGuestWorld ? lastEndpoint ?? "" : null);
            if (surveyJournal.TryRead(out var fog, out var pins))
            {
                surveyFog.LoadFogData(fog);
                surveyMarkers.LoadPersonalData(pins);
            }
            surveySavedRevision = surveyFog.Revision;
            surveyPersonalDirty = false;
            surveyMarkers.PersonalChanged += SurveyPinsChanged;
            surveyFog.Reveal(surveyAnchor.position);
            surveyFlushTime = Time.unscaledTime + 30;
        }

        void SurveyPinsChanged() => surveyPersonalDirty = true;

        string SurveyMapCommand(string[] args)
        {
            if (args.Length != 2 || args[1] != "reveal")
                return "map reveal — открыть всю карту текущего мира (creative on, одиночная игра или хозяин).";
            if (!started || state == null || !surveyFog || !surveyMarkers) return "Сначала откройте мир.";
            if (lanGuestWorld || (lan != null && !lan.Hosting)) return "Команда доступна только хозяину мира.";
            if (!creativeMode) return "Чтобы открыть карту целиком, введите creative on.";
            bool changed = surveyFog.RevealAll();
            if (changed && surveyUI) RevealSurveyPlaces(); // Unbuilt POIs are discovered when the map first opens.
            SaveSurveyJournal(); // Never overwrite the expedition checkpoint; retries an earlier failed journal write.
            if (surveySavedRevision != surveyFog.Revision || surveyPersonalDirty)
                return "Карта открыта, но пока не записана в журнал мира.";
            return changed ? "Туман войны снят: карта полностью открыта." : "Карта уже полностью открыта.";
        }

        void SaveSurveyJournal()
        {
            if (!surveyFog || !surveyMarkers || (!surveyPersonalDirty && surveySavedRevision == surveyFog.Revision)) return;
            if (surveyJournal.TryWrite(surveyFog.SaveFogData(), surveyMarkers.SavePersonalData()))
            {
                surveySavedRevision = surveyFog.Revision;
                surveyPersonalDirty = false;
            }
        }

        void RetireSurveyMap()
        {
            CancelSurveyTerrain();
            if (!surveyRoot) return;
            SaveSurveyJournal();
            surveyMarkers.PersonalChanged -= SurveyPinsChanged;
            if (surveyUI) surveyUI.OpenChanged -= SurveyVisibilityChanged;
            surveyRoot.SetActive(false);
            Destroy(surveyRoot);
            if (surveyTexture) Destroy(surveyTexture);
            if (surveyConfig) Destroy(surveyConfig);
            surveyRoot = null; surveyAnchor = null; surveyFog = null; surveyMarkers = null;
            surveyUI = null; surveyBackground = null; surveyConfig = null; surveyTexture = null; surveyLegacy = false;
            surveyPlaces.Clear();
        }

        void TickSurveyMap()
        {
            if (!surveyRoot || !started) return;
            SyncSurveyAnchor();
            if (panel == Panel.Map && !surveyLegacy && surveyUI)
            {
                // A chat editor above a modal map owns the pointer exclusively.
                if (surveyUI.IsOpen == lanChatOpen) surveyUI.SetOpen(!lanChatOpen);
                if (surveyUI.IsOpen) StepSurveyTerrain();
                if (surveyUI.IsOpen && (surveyDisplayedRevision != surveyFog.Revision || Time.unscaledTime >= surveyOwnershipAt)) RevealSurveyPlaces();
            }
            if (Time.unscaledTime < surveyFlushTime) return;
            surveyFlushTime = Time.unscaledTime + 30;
            SaveSurveyJournal();
        }

        void SyncSurveyWindow(Panel? next)
        {
            if (!surveyRoot) return;
            if (next != Panel.Map)
            {
                if (surveyUI && surveyUI.IsOpen) { surveyUI.SetOpen(false); SaveSurveyJournal(); }
                if (next == Panel.Lost)
                {
                    SyncSurveyAnchor();
                    surveyMarkers.SetDeathMarker(surveyAnchor.position);
                    SaveSurveyJournal();
                }
                return;
            }
            surveyLegacy = (location == Location.Laboratory && interior != null)||ExpandedScpActive;
            if(ExpandedScpActive){if(surveyUI)surveyUI.SetOpen(false);return;}
            if (surveyLegacy) { Chart(); return; }
            ShowSurveyMap();
        }

        void ShowSurveyMap()
        {
            bool firstOpen=!surveyUI;
            if (firstOpen)
            {
                IndexSurveyPlaces();
                surveyTexture = BuildSurveyTerrainPreview();
                surveyBackground = surveyRoot.AddComponent<MapBackgroundCapture>();
                surveyBackground.Configure(surveyConfig);
                surveyBackground.SetStaticTexture(surveyTexture);
                surveyUI = surveyRoot.AddComponent<WorldMapUIController>();
                surveyUI.Configure(surveyConfig, surveyAnchor, surveyFog, surveyMarkers, surveyBackground, true, false);
                BuildSurveyRoutes(out var surfaceRoutes, out var metroRoutes);
                surveyUI.SetRoutes(surfaceRoutes, metroRoutes);
                BeginSurveyTerrainRefinement();
                surveyUI.SetAlternateAction("Атлас / сводка", SwitchSurveyAtlas);
                surveyUI.OpenChanged += SurveyVisibilityChanged;
            }
            SyncSurveyAnchor();
            surveyFog.Reveal(surveyAnchor.position);
            RevealSurveyPlaces();
            surveyUI.SetOpen(!lanChatOpen);
            if(firstOpen)surveyUI.FocusExploredArea();
        }

        // External UI close button must release the game's modal state too. Chat and legacy atlas own their own transitions.
        void SurveyVisibilityChanged(bool open)
        {
            if (!open && started && !surveyLegacy && !lanChatOpen && panel == Panel.Map)
            {
                // Swallow this left click even if this UI updates before SectorGame input.
                lanInputFrame = Time.frameCount;
                SaveSurveyJournal();
                Open(null);
            }
        }

        void SwitchSurveyAtlas()
        {
            if (panel != Panel.Map || lanChatOpen) return;
            surveyLegacy = !surveyLegacy;
            if (surveyLegacy)
            {
                if (surveyUI) surveyUI.SetOpen(false);
                factionBoard = false;
                labPlan = location == Location.Laboratory;
                Chart();
            }
            else ShowSurveyMap();
        }

        // The preview and final atlas are owned by this expedition; the UI provider only borrows them.
        void BeginSurveyTerrainRefinement()
        {
            surveyUI.SetTerrainRefining(true);
            uint generation = surveyTerrainGeneration;
            surveyTerrainRefiner = RefineSurveyTerrain(finished =>
            {
                if (!finished) return;
                if (generation != surveyTerrainGeneration || !surveyBackground)
                {
                    Destroy(finished);
                    return;
                }
                var previousTexture = surveyTexture;
                surveyBackground.SetStaticTexture(finished);
                surveyTexture = finished;
                surveyTerrainReady = true;
                if (previousTexture && previousTexture != finished) Destroy(previousTexture);
            });
        }

        // RefineSurveyTerrain yields one null per bounded work slice. The game's unscaled UI tick
        // advances it while the map pauses simulation; closing it pauses work until the next open.
        void StepSurveyTerrain()
        {
            var job = surveyTerrainRefiner;
            if (job == null) return;
            try
            {
                if (job.MoveNext()) return;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("World map: detailed terrain unavailable; keeping preview. " + e.Message, this);
            }
            if (ReferenceEquals(surveyTerrainRefiner, job))
            {
                surveyTerrainRefiner = null;
                if (surveyUI) surveyUI.SetTerrainRefining(false);
                (job as System.IDisposable)?.Dispose();
            }
        }

        void CancelSurveyTerrain()
        {
            unchecked { ++surveyTerrainGeneration; }
            surveyTerrainReady = false;
            var job = surveyTerrainRefiner;
            surveyTerrainRefiner = null;
            (job as System.IDisposable)?.Dispose();
        }

        // Cache discoverable places once. Routes, raster terrain and overlays have their own sources.
        void IndexSurveyPlaces()
        {
            if (world.Sketch == null)
            {
                var origin = world.Coordinate(world.Base);
                int reach = Mathf.CeilToInt(surveyConfig.WorldSize.x / (2 * WorldLayout.ChunkSize)) + 1;
                for (int x = origin.x - reach; x <= origin.x + reach; ++x)
                for (int z = origin.y - reach; z <= origin.y + reach; ++z)
                {
                    var kind = WorldLayout.Site(state.seed, x, z);
                    if (kind != SiteKind.None)
                        AddSurveyPlace("site/" + x + "/" + z, SiteLabels[(int)kind], world.SiteCenter(x, z), Marks[(int)kind]);
                }
            }
            else
            {
                BuildAtlasPlaces(false);
                BuildMetroAtlasStops();
                for (int i = 0; i < atlasSpots.Length; ++i)
                {
                    var s = atlasSpots[i];
                    AddSurveyPlace("poi/" + i, s.Name, new Vector3(s.P.x, 0, s.P.y), s.Color);
                }
                foreach (var s in atlasMetroSpots)
                    AddSurveyPlace("metro/" + s.Site, s.Name, s.Entry, new Color(.74f, .52f, .92f));
            }
            if(world.HasStarterBase)AddSurveyPlace("home", "Сторожевой пост", world.Post, Moss, MapMarkerType.Base);
            if(world.TryReclamationSite(out var reclaim,out _))AddSurveyPlace("rt_reclamation","Комплекс переработки",reclaim,new Color(.85f,.68f,.42f));
            if(world.TryFreightTerminal(out var freight,out _))AddSurveyPlace("rt_freight_port","Грузовой терминал",freight,new Color(.68f,.78f,.87f));
            if(world.TryStorageDepot(out var depot,out _))AddSurveyPlace("rt_storage_depot","Складской комплекс",depot,new Color(.68f,.84f,.72f));
        }

        void AddSurveyPlace(string id, string name, Vector3 p, Color color, MapMarkerType type = MapMarkerType.POI)
        {
            if (surveyConfig.Contains(p))
                surveyPlaces.Add(new SurveyPlace { id = id, title = name, position = p, color = color, kind = type });
        }

        void RevealSurveyPlaces()
        {
            surveyDisplayedRevision = surveyFog.Revision;
            surveyOwnershipAt = Time.unscaledTime + 1f;
            foreach (var p in surveyPlaces)
            {
                if (p.added || (p.kind != MapMarkerType.Base && !surveyFog.IsExplored(p.position))) continue;
                p.added = surveyMarkers.AddMarker(p.kind, p.position, p.title, p.color, 0, p.id) != null;
            }
            var bases = state.factionWar?.bases;
            if (bases == null) return;
            foreach (var b in bases)
            {
                if (b == null || (uint)b.id >= surveyOwners.Length || surveyOwners[b.id] == (int)b.owner) continue;
                var p = new Vector3(b.position.x, 0f, b.position.y);
                if (surveyFog.IsExplored(p) && surveyMarkers.AddMarker(MapMarkerType.Base, p,
                    WarBaseName(b), WarInk(b.owner), 0, "hq/" + b.id) != null) surveyOwners[b.id] = (int)b.owner;
            }
        }
    }
}