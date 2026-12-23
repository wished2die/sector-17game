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
