using UnityEngine;

namespace Sector17
{
    internal enum Stock { Steel, Masonry, Canvas, Rubber, Timber, Field, Enamel, Hide, Plaster, Window }

    internal sealed partial class IndustrialArt
    {
        // Shared linear, periodic mask. Mipmaps keep the fine pores from crawling at a distance.
        // R = oxidised patches, G = fibres, B = grit, A = aggregate with recessed mortar.
        readonly Texture2D stockMask = MakeStockMask();
        Material forage;
        internal Material ForageStock()
        {
            if(forage!=null) return forage;
            forage=Paint("#FDFEFC",.35f,0,Stock.Hide);
            forage.SetFloat("_TintByVertex",1);
            return forage;
        }

        internal enum LooseFinish { Stone, Wood, Hide, Dry, Fresh }

        // Item finishes stay with the model (inventory, hand and floor), not scene coordinates.
        internal Material LooseSurface(LooseFinish finish,string hex,bool vertexColor=false)
        {
            string key="item/"+finish+"/"+hex+"/"+vertexColor;
            if(palette.TryGetValue(key,out var cached))return cached;
            bool stone=finish==LooseFinish.Stone,wood=finish==LooseFinish.Wood,hide=finish==LooseFinish.Hide;
            var m=new Material(PortTemplate(stone?"Rock":wood?"Wood":hide?"Cloth":"Paint")){name=key,enableInstancing=true};
            ColorUtility.TryParseHtmlString(hex,out var tint);
            m.SetColor("_BaseColor",tint);m.SetColor("_Color",tint);
            m.SetFloat("_TintByVertex",vertexColor?1:0);
            m.SetFloat("_ObjectSpaceUVMapping",1);m.SetFloat("_Wear",0);
            m.SetFloat("_Metallic",0);m.SetFloat("_MetallicRemapMin",0);m.SetFloat("_MetallicRemapMax",0);
            m.SetFloat("_PortGain",stone?1.7f:wood?2.6f:hide?2.1f:1);
            // These are food, bone and leaves, not painted or oxidized metal. Keep their
            // authored pigment and the existing HDRP lighting path without a paint pattern.
            if(!stone&&!wood&&!hide){
                float gloss=finish==LooseFinish.Fresh?.41f:.22f;
                m.SetTexture("_BaseColorMap",Texture2D.whiteTexture);
                m.SetTexture("_MaskMap",Texture2D.whiteTexture);m.SetFloat("_NormalScale",0);
                m.SetFloat("_Smoothness",gloss);m.SetFloat("_SmoothnessRemapMin",gloss);m.SetFloat("_SmoothnessRemapMax",gloss);
            }
            palette.Add(key,m);return m;
        }

        static Texture2D MakeStockMask()
        {
            const int size=256;
            var pixels=new Color32[size*size];
            var noise=new float[size*size];
            var rng=new System.Random(170337);
            for(int i=0;i<noise.Length;i++) noise[i]=(float)rng.NextDouble();
            float Sample(int x,int y,int period) => noise[(x&(period-1))+size*(y&(period-1))];
            float At(float u,float v,int period)
            {
                float x=u*period,y=v*period;
                int a=Mathf.FloorToInt(x),b=Mathf.FloorToInt(y);
                float t=Mathf.SmoothStep(0,1,x-a),s=Mathf.SmoothStep(0,1,y-b);
                return Mathf.Lerp(Mathf.Lerp(Sample(a,b,period),Sample(a+1,b,period),t),
                    Mathf.Lerp(Sample(a,b+1,period),Sample(a+1,b+1,period),t),s);
            }
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=x/(float)size,v=y/(float)size;
                float patch=At(u,v,4)*.45f+At(u,v,8)*.26f+At(u,v,16)*.16f+
                    At(u,v,32)*.08f+At(u,v,64)*.05f;
                float fibre=At(u*8,v,16)*.6f+At(u*4,v,8)*.4f;
                float grit=noise[x+y*size];
                float nearest=4,second=4;
                int gx=x/8,gy=y/8;
                for(int j=gy-1;j<=gy+1;j++)
                for(int i=gx-1;i<=gx+1;i++)
                {
                    float dx=i+Sample(i,j,32)-u*32,dy=j+Sample(i+9,j-7,32)-v*32;
                    float d=dx*dx+dy*dy;
                    if(d<nearest) {second=nearest;nearest=d;}
                    else if(d<second) second=d;
                }
                float grain=Mathf.SmoothStep(0,1,(second-nearest)*3.5f)*(1-.55f*nearest);
                pixels[x+size*y]=new Color(patch,fibre,grit,grain);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
            {
                name="Патина, волокна и щебень",wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear,anisoLevel=2
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}
