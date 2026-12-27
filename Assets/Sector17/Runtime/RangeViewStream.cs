using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // One instance per range. The title uses the expedition eye in an additive scene.
    [DefaultExecutionOrder(900)]
    internal sealed class RangeViewStream : MonoBehaviour
    {
        const int ChangesPerFrame = 8;
        const float CellSize = 24;
        readonly StreamingView view = new StreamingView();
        readonly Dictionary<Vector2Int, Cell> cells = new();
        readonly Dictionary<string, Group> groups = new();
        Camera eye;

        sealed class Cell
        {
            internal Bounds Bounds;
            internal readonly List<Item> Items = new();
        }
        sealed class Item
        {
            internal ViewSectorAnchor Anchor;
            internal Group Group;
            internal Bounds Bounds;
            internal GameObject Instance;
            internal bool Wanted;
        }
        sealed class Group
        {
            internal int Wanted, Live;
            internal ResourceRequest Request;
            internal ViewSectorModel Model;
            internal bool Failed;

            internal void StartLoad(string key)
            {
                Request = Resources.LoadAsync<ViewSectorModel>(key);
                Request.completed += Complete;
            }

            // ResourceRequest cannot be cancelled. Completion never instantiates anything.
            void Complete(AsyncOperation operation)
            {
                Model = Request.asset as ViewSectorModel;
                Request = null;
                if (!Model)
                {
                    Failed = true;
                    Debug.LogError("Missing streamed range model. Rebuild view sectors.");
                }
                ReleaseUnused();
            }

            internal void ReleaseUnused()
            {
                if (Wanted != 0 || Live != 0 || !Model) return;
                Model.Release();
                Model = null;
            }
        }

        internal void Bind(Camera camera, Transform forest, Transform roadside)
        {
            eye = camera;
            Index(forest);
            Index(roadside);
        }

        void Index(Transform root)
        {
            foreach (var anchor in root.GetComponentsInChildren<ViewSectorAnchor>())
            {
                var bounds = anchor.WorldBounds();
                var key = new Vector2Int(Mathf.FloorToInt(bounds.center.x / CellSize),
                                         Mathf.FloorToInt(bounds.center.z / CellSize));
                if (!cells.TryGetValue(key, out var cell))
                    cells.Add(key, cell = new Cell {Bounds = bounds});
                if (!groups.TryGetValue(anchor.resource, out var group))
                    groups.Add(anchor.resource, group = new Group());
                cell.Bounds.Encapsulate(bounds);
                cell.Items.Add(new Item {Anchor = anchor, Bounds = bounds, Group = group});
            }
        }

        void LateUpdate()
        {
            view.Capture(eye && eye.isActiveAndEnabled ? eye : null);
            foreach (var group in groups.Values) group.Wanted = 0;
            int removals = ChangesPerFrame;
            foreach (var cell in cells.Values)
            {
                bool visible = view.InRange(cell.Bounds, 420);
                foreach (var item in cell.Items)
                {
                    item.Wanted = visible && item.Anchor && item.Anchor.isActiveAndEnabled &&
                                  view.InRange(item.Bounds, 420);
                    if (item.Wanted) item.Group.Wanted++;
                    else if (item.Instance)
                    {
                        if (item.Instance.activeSelf) item.Instance.SetActive(false);
                        if (removals <= 0) continue;
                        removals--;
                        Destroy(item.Instance);
                        item.Instance = null;
                        item.Group.Live--;
                    }
                }
            }

            int creations = ChangesPerFrame;
            bool requested = false;
            foreach (var pair in groups)
            {
                var group = pair.Value;
                if (group.Wanted == 0) { group.ReleaseUnused(); continue; }
                if (!requested && !group.Failed && !group.Model && group.Request == null)
                {
                    group.StartLoad(pair.Key);
                    requested = true;
                }
            }
            // Nearest missing item first, including newly finished async loads.
            while (creations-- > 0)
            {
                Item best = null;
                float distance = float.PositiveInfinity;
                foreach (var cell in cells.Values)
                foreach (var item in cell.Items)
                {
                    if (!item.Wanted || !item.Group.Model || (item.Instance && item.Instance.activeSelf)) continue;
                    float d = item.Bounds.SqrDistance(eye.transform.position);
                    if(!view.Includes(item.Bounds,420))d+=4f*420f*420f;
                    if (d >= distance) continue;
                    best = item;
                    distance = d;
                }
                if (best == null) break;
                if (best.Instance) best.Instance.SetActive(true);
                else
                {
                    best.Instance = best.Group.Model.Create(best.Anchor.transform);
                    best.Group.Live++;
                }
            }
        }

        void OnDisable()
        {
            foreach (var cell in cells.Values)
            foreach (var item in cell.Items)
                if (item.Instance)
                {
                    item.Instance.SetActive(false);
                    Destroy(item.Instance);
                    item.Instance = null;
                }
            foreach (var group in groups.Values)
            {
                group.Wanted = group.Live = 0;
                group.ReleaseUnused();
            }
        }
    }
}
