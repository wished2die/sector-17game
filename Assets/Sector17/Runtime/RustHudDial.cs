using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>Resolution-independent radial cooldown; one retained mesh without per-frame textures.</summary>
    internal sealed class RustHudDial : MaskableGraphic
    {
        const int Segments=28;
        static readonly Color32 Track=new(88,93,94,225), Ready=new(172,187,154,255), Waiting=new(222,144,61,255);
        bool ready;
        int steps;
        internal void Set(bool canUse,float cooldown)
        {
            int n=Mathf.Clamp(Mathf.CeilToInt(Segments*Mathf.Clamp01(cooldown)),0,Segments);
            if(ready==canUse && n==steps)return;ready=canUse;steps=n;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var center=rectTransform.rect.center;float r=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.48f;
            for(int n=0;n<Segments;n++)
            {
                Color32 shade=steps>0 && n<steps?Waiting:steps==0&&ready?Ready:Track;
                float a=n*Mathf.PI*2/Segments,b=(n+1)*Mathf.PI*2/Segments;
                Vector2 v=new(Mathf.Sin(a),Mathf.Cos(a)),w=new(Mathf.Sin(b),Mathf.Cos(b));
                int j=mesh.currentVertCount;mesh.AddVert(center+v*r,shade,Vector2.zero);mesh.AddVert(center+w*r,shade,Vector2.zero);
                mesh.AddVert(center+w*(r-2.25f),shade,Vector2.zero);mesh.AddVert(center+v*(r-2.25f),shade,Vector2.zero);
                mesh.AddTriangle(j,j+1,j+2);mesh.AddTriangle(j,j+2,j+3);
            }
        }
    }
}
