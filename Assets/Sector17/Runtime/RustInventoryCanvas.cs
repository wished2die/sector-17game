using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    // One retained, non-raycasting layer; the expedition's original input router is authoritative.
    internal sealed class RustInventoryCanvas : MonoBehaviour
    {
        sealed class Node
        {
            internal Graphic graphic;
            internal RectTransform rect;
            internal int stamp;
        }
        readonly Dictionary<string,Node> nodes=new Dictionary<string,Node>(260);
        RectTransform board;
        Canvas canvas;
        CanvasGroup fade;
        SectorGame owner;
        int stamp, order;
        internal static RustInventoryCanvas Attach(SectorGame owner)
        {
            var obj=new GameObject("RustInventoryCanvas",typeof(RectTransform),typeof(Canvas),typeof(RustInventoryCanvas));
            obj.transform.SetParent(owner.transform,false);
            var view=obj.GetComponent<RustInventoryCanvas>();
            view.owner=owner; view.canvas=obj.GetComponent<Canvas>();view.canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            view.canvas.sortingOrder=180;view.fade=obj.AddComponent<CanvasGroup>();view.fade.blocksRaycasts=false;view.fade.interactable=false;view.fade.alpha=1;
            view.board=new GameObject("InventoryBoard",typeof(RectTransform)).GetComponent<RectTransform>();
            view.board.SetParent(obj.transform,false);view.board.anchorMin=view.board.anchorMax=view.board.pivot=new Vector2(.5f,.5f);
            view.board.sizeDelta=new Vector2(1280,720);
            return view;
        }
        void LateUpdate(){if(canvas && canvas.enabled && (!owner || !owner.RustInventoryVisible))canvas.enabled=false;}
        internal void Hide(){if(canvas)canvas.enabled=false;}
        internal void Begin(float scale)
        {
            // The inventory is already interactive on its first repaint. Its backdrop
            // has intentional transparency; do not also fade the entire readable UI.
            if(!canvas.enabled)canvas.enabled=true;
            fade.alpha=1;
            if(!Mathf.Approximately(canvas.scaleFactor,scale))canvas.scaleFactor=scale;
            stamp++;order=0;
        }
        T Take<T>(string id,Rect r,Color color) where T:Graphic
        {
            if(!nodes.TryGetValue(id,out var node))
            {
                var obj=new GameObject(id,typeof(RectTransform),typeof(T));
                var rect=obj.GetComponent<RectTransform>();rect.SetParent(board,false);
                rect.anchorMax=rect.anchorMin=rect.pivot=new Vector2(0,1);
                var g=obj.GetComponent<T>();g.raycastTarget=false;
                nodes.Add(id,node=new Node{graphic=g,rect=rect});
            }
            node.stamp=stamp;var rt=node.rect;
            if(!rt.gameObject.activeSelf)rt.gameObject.SetActive(true);
            if(rt.GetSiblingIndex()!=order)rt.SetSiblingIndex(order);order++;
            var pos=new Vector2(r.x,-r.y);
            if(rt.anchoredPosition!=pos)rt.anchoredPosition=pos;
            if(rt.sizeDelta!=r.size)rt.sizeDelta=r.size;
            if(node.graphic.color!=color)node.graphic.color=color;
            return (T)node.graphic;
        }
        internal void Box(string key,Rect r,Color c)=>Take<Image>(key,r,c);
        internal void Tex(string key,Rect r,Texture source,Color c,bool fit=true)
        {
            if(!source)return;
            if(fit && source.width>0 && source.height>0){
                float k=Mathf.Min(r.width/source.width,r.height/source.height);
                var sz=new Vector2(source.width*k,source.height*k);r=new Rect(r.center-sz*.5f,sz);
            }
            var img=Take<RawImage>(key,r,c);if(img.texture!=source)img.texture=source;
            if(key=="Stock")img.uvRect=new Rect(0,0,r.width/240f,r.height/240f);
        }
        internal void Sprite(string key,Rect r,Sprite sprite,Color c)
        {
            if(!sprite)return;
            var img=Take<Image>(key,r,c);if(img.sprite!=sprite)img.sprite=sprite;
            img.preserveAspect=true;
        }
        internal void Text(string key,Rect r,string s,float size,Color c,bool bold=false,
            TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool wrap=false)
        {
            if(string.IsNullOrEmpty(s))return;
            var t=Take<TextMeshProUGUI>(key,r,c);
            var font=RustUITheme.Typeface;if(font && t.font!=font)t.font=font;
            if(t.fontSize!=size)t.fontSize=size;
            t.richText=false;t.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Truncate;t.alignment=align;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            if(t.text!=s)t.text=s;
        }
        internal void End()
        {
            foreach(var pair in nodes)if(pair.Value.stamp!=stamp && pair.Value.rect.gameObject.activeSelf)
                pair.Value.rect.gameObject.SetActive(false);
        }
    }
}