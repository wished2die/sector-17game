using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17.WorldMap
{
    /// <summary>One mesh for grid lines and a bounded pool of visible cell labels. A1 is northwest.</summary>
    public sealed class MapGridGraphic : MaskableGraphic
    {
        const int MaxLabels = 192;
        readonly List<Text> labels = new List<Text>(MaxLabels);
        string[] names;
        bool drawGrid;
        int columns, rows, used;
        float scale = 1f;
        Font font;
        RectTransform viewport;
        int previousX0 = -1, previousX1, previousY0, previousY1, previousStepX, previousStepY;

        public void Configure(WorldMapConfig config, RectTransform clip, Font labelFont)
        {
            drawGrid = config.ShowGrid;
            viewport = clip;
            font = labelFont;
            columns = config.GridColumns;
            rows = config.GridRows;
            names = new string[rows * columns];
            for (int x = 0; x < columns; x++)
            {
                string column = ColumnName(x);
                for (int row = 0; row < rows; row++) names[row * columns + x] = column + (row + 1);
            }
            color = new Color(.73f, .81f, .72f, .27f);
            raycastTarget = false;
            previousX0 = -1;
            SetVerticesDirty();
        }

        public string CellAt(Vector2 uv)
        {
            if (names == null || uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return string.Empty;
            return names[Mathf.Min(rows - 1, (int)((1f - uv.y) * rows)) * columns
                + Mathf.Min(columns - 1, (int)(uv.x * columns))];
        }

        static string ColumnName(int zero)
        {
            string label = string.Empty;
            for (int n = zero + 1; n > 0; n = (n - 1) / 26) label = (char)('A' + (n - 1) % 26) + label;
            return label;
        }

        /// <summary>Only reconsider label assignment when the visible cell range or zoom changes.</summary>
        public void Refresh(float zoom, bool geometryChanged = false)
        {
            if (!drawGrid || !viewport || names == null) return;
            bool resized = geometryChanged || !Mathf.Approximately(scale, zoom);
            if (resized) { scale = Mathf.Max(.001f, zoom); SetVerticesDirty(); }
            RectTransform content = (RectTransform)rectTransform.parent;
            Rect r = content.rect;
            if (r.width <= 0f || r.height <= 0f) return;
            Vector2 size = r.size * scale, origin = content.anchoredPosition - size * .5f;
            Vector2 cell = new Vector2(size.x / columns, size.y / rows);
            Rect clip = viewport.rect;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((clip.xMin - origin.x) / cell.x), 0, columns - 1);
            int x1 = Mathf.Clamp(Mathf.FloorToInt((clip.xMax - origin.x) / cell.x), 0, columns - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((origin.y + size.y - clip.yMax) / cell.y), 0, rows - 1);
            int y1 = Mathf.Clamp(Mathf.FloorToInt((origin.y + size.y - clip.yMin) / cell.y), 0, rows - 1);
            int sx = Mathf.Max(1, Mathf.CeilToInt(46f / cell.x)), sy = Mathf.Max(1, Mathf.CeilToInt(36f / cell.y));
            while (((x1-x0)/sx+1) * ((y1-y0)/sy+1) > MaxLabels) { if ((x1-x0)/sx > (y1-y0)/sy) sx++; else sy++; }
            if (!resized && x0 == previousX0 && x1 == previousX1 && y0 == previousY0 && y1 == previousY1
                && sx == previousStepX && sy == previousStepY) return;
            previousX0=x0; previousX1=x1; previousY0=y0; previousY1=y1; previousStepX=sx; previousStepY=sy;
            int n = 0;
            for (int y = ((y0 + sy - 1) / sy) * sy; y <= y1; y += sy)
            for (int x = ((x0 + sx - 1) / sx) * sx; x <= x1; x += sx)
            {
                Text label = n < labels.Count ? labels[n] : NewLabel();
                if (n >= used) label.gameObject.SetActive(true);
                label.text = names[y * columns + x];
                RectTransform box = label.rectTransform;
                box.anchorMin = box.anchorMax = new Vector2((float)x / columns, 1f - (float)y / rows);
                box.anchoredPosition = new Vector2(4f / scale, -2f / scale);
                box.localScale = Vector3.one / scale;
                n++;
            }
            for (int i = n; i < used; i++) labels[i].gameObject.SetActive(false);
            used = n;
        }

        Text NewLabel()
        {
            var obj = new GameObject("Cell", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            obj.layer = gameObject.layer;
            obj.transform.SetParent(transform, false);
            var label = obj.GetComponent<Text>();
            label.font=font; label.fontSize=11; label.alignment=TextAnchor.UpperLeft;
            label.raycastTarget=false; label.color=new Color(.91f,.93f,.83f,.82f);
            label.rectTransform.pivot=new Vector2(0f,1f); label.rectTransform.sizeDelta=new Vector2(58f,18f);
            labels.Add(label); return label;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!drawGrid || rows <= 0 || columns <= 0) return;
            Rect r = rectTransform.rect;
            float t = .7f / scale;
            for (int x=0;x<=columns;x++) { float p=Mathf.Lerp(r.xMin,r.xMax,(float)x/columns); Quad(mesh,p,r.yMin,p+t,r.yMax); }
            for (int y=0;y<=rows;y++) { float p=Mathf.Lerp(r.yMin,r.yMax,(float)y/rows); Quad(mesh,r.xMin,p,r.xMax,p+t); }
        }

        void Quad(VertexHelper mesh, float x0,float y0,float x1,float y1)
        {
            int n=mesh.currentVertCount; Color32 c=color;
            mesh.AddVert(new Vector3(x0,y0,0),c,Vector2.zero); mesh.AddVert(new Vector3(x0,y1,0),c,Vector2.zero);
            mesh.AddVert(new Vector3(x1,y1,0),c,Vector2.zero); mesh.AddVert(new Vector3(x1,y0,0),c,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
        }
    }

    /// <summary>A north-pointing arrow with a dark outline; does not depend on a font glyph or sprite.</summary>
    internal sealed class WorldMapPlayerGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Arrow(mesh, 1f, new Color32(18,30,30,255));
            Arrow(mesh, .72f, new Color32(135,246,195,255));
        }
        static void Arrow(VertexHelper mesh, float s, Color32 c)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(0,12,0)*s,c,Vector2.zero); mesh.AddVert(new Vector3(8,-9,0)*s,c,Vector2.zero);
            mesh.AddVert(new Vector3(0,-5,0)*s,c,Vector2.zero); mesh.AddVert(new Vector3(-8,-9,0)*s,c,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
        }
    }
}