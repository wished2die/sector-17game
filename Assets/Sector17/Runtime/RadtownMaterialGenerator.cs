using System;
using UnityEngine;

namespace Sector17
{
    /// <summary>Four shared slots: concrete, oxidized steel, timber and translucent dirty glass.
    /// Call on the Unity main thread; assign the result to Renderer.sharedMaterials.</summary>
    public static class RadtownMaterialGenerator
    {
        public const int SlotCount = 4;
        const int Size = 256;
        const int Wrap = Size - 1;
        static readonly string[] Names = { "Concrete", "Oxidized steel", "Timber", "Clouded glass" };
        static Material[] shared;
        static readonly Material[] owned = new Material[SlotCount];
        static readonly Texture2D[] maps = new Texture2D[SlotCount * 3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            for (int i = 0; i < owned.Length; ++i) { Discard(owned[i]); owned[i] = null; }
            for (int i = 0; i < maps.Length; ++i) { Discard(maps[i]); maps[i] = null; }
            shared = null;
        }
        static void Discard(UnityEngine.Object item)
        {
            if (!item) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        public static Material[] GetMaterials()
        {
            if (shared != null && shared[0] && shared[1] && shared[2] && shared[3]) return shared;
            ResetCache();
            var options = Resources.Load<RadtownMaterialOverrides>("Sector17/RadtownMaterialOverrides");
            var result = new Material[SlotCount];
            try
            {
                for (int k = 0; k < result.Length; ++k)
                {
                    if (options && options.At(k)) { result[k] = options.At(k); continue; }
                    string path = k == 3 ? "Sector17/RadtownGlass" : "Sector17/RadtownSurface";
                    var shader = Resources.Load<Shader>(path);
                    // A loaded authored shader can report unsupported on the Null device,
                    // which has no rendering backend. Only the isolated city LAN gameplay QA
                    // may retain that real material so mesh slots/physics remain unchanged.
                    // A genuinely missing shader still fails, even in QA.
                    bool nullCityQa = shader && !shader.isSupported && SaveDisk.TestMode &&
                        Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null &&
                        (Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-world-cities-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-reclamation-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-expanded-scp-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-freight-terminal-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-storage-depot-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-authored-rail-lan-qa") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-authored-rail-survey") >= 0);
                    if (nullCityQa)
                        Debug.LogWarning("City LAN QA: retaining authored Radtown shader on Null device; no rendering evidence: " + path);
                    if (!shader || (!shader.isSupported && !nullCityQa))
                        throw new InvalidOperationException("Radtown: required HDRP shader unavailable: " + path);
                    var material = new Material(shader) {
                        name = "Radtown | " + Names[k], enableInstancing = true, hideFlags = HideFlags.DontSave
                    };
                    owned[k] = material;
                    material.SetFloat("_Stock", k);
                    material.SetFloat("_TexWorldScale", k == 2 ? .54f : k == 3 ? .62f : .38f);
                    material.SetFloat("_NormalScale", k == 0 ? .67f : k == 1 ? .57f : k == 2 ? .64f : .17f);
                    Bake(k, material);
                    result[k] = material;
                }
                shared = result;
                return shared;
            }
            catch { ResetCache(); throw; }
        }

        // Positive modulo and integer lattice gradients make the maps seamless at all mip levels.
        static int Mod(int a, int n) { int r = a % n; return r < 0 ? r + n : r; }
        static uint Hash(int x, int y, int seed)
        {
            unchecked {
                uint h = (uint)x * 0x85ebca6bu ^ (uint)y * 0xc2b2ae35u ^ (uint)seed * 0x27d4eb2du;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; return h ^ (h >> 16);
            }
        }
        static float Grad(uint h, float x, float y)
        {
            switch ((int)(h & 7u))
            {
                case 0: return x; case 1: return -x; case 2: return y; case 3: return -y;
                case 4: return (x + y) * .707107f; case 5: return (x - y) * .707107f;
                case 6: return (y - x) * .707107f; default: return (-x - y) * .707107f;
            }
        }
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Mix(float a, float b, float t) => a + (b - a) * t;
        // A periodic two-dimensional gradient Perlin field, possibly stretched in one axis.
        static float Perlin(float u, float v, int width, int height, int seed)
        {
            float x = u * width, y = v * height;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float dx = x - ix, dy = y - iy;
            int a = Mod(ix, width), b = Mod(iy, height), c = (a + 1) % width, d = (b + 1) % height;
            float hx = Fade(dx);
            float lo = Mix(Grad(Hash(a,b,seed),dx,dy),Grad(Hash(c,b,seed),dx-1,dy),hx);
            float hi = Mix(Grad(Hash(a,d,seed),dx,dy-1),Grad(Hash(c,d,seed),dx-1,dy-1),hx);
            return Mathf.Clamp01(.5f + .86f * Mix(lo,hi,Fade(dy)));
        }
        // F2-F1 in a periodic jittered Voronoi cell: near zero at mineral or fracture boundaries.
        static float Edge(float u, float v, int cells, int seed)
        {
            float x=u*cells, y=v*cells; int ix=(int)x, iy=(int)y;
            float f1=8, f2=8;
            for (int j=-1;j<=1;++j)
                for (int i=-1;i<=1;++i) {
                    uint h=Hash(Mod(ix+i,cells),Mod(iy+j,cells),seed);
                    float dx=ix+i+.12f+.76f*((h&65535u)/65535f)-x;
                    float dy=iy+j+.12f+.76f*((h>>16)/65535f)-y;
                    float q=dx*dx+dy*dy;
                    if(q<f1){f2=f1;f1=q;}else if(q<f2)f2=q;
                }
            return Mathf.Sqrt(f2)-Mathf.Sqrt(f1);
        }
        static byte Byte(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x*255f),0,255);
        static Color32 Pigment(float r,float g,float b) => new Color32(Byte(r),Byte(g),Byte(b),255);
        static Texture2D Map(int k, int index, string label, Color32[] pixels, bool linear)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true, linear) {
                name = "Radtown " + Names[k] + " " + label, wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave
            };
            maps[k*3+index]=tex; tex.SetPixels32(pixels); tex.Apply(true,true); return tex;
        }

        static void Bake(int k, Material material)
        {
            int length=Size*Size, seed=389+137*k;
            var albedo=new Color32[length]; var packed=new Color32[length];
            var normals=new Color32[length]; var height=new float[length];
            for(int y=0;y<Size;++y) for(int x=0;x<Size;++x)
            {
                int i=y*Size+x; float u=(x+.5f)/Size, v=(y+.5f)/Size;
                float macro=Perlin(u,v,4,4,seed), fleck=Perlin(u,v,44,44,seed+7);
                float mid=Perlin(u,v,13,13,seed+13);
                float streak=Perlin(u+.026f*(macro-.5f),v,21,3,seed+29);
                float metallic=0, ao=1, smooth=.23f, deposit=.5f;
                if(k==0) {
                    float seam=(1-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Edge(u,v,12,seed+3)/.115f)))*Mathf.Clamp01((mid-.44f)*3.2f);
                    float s=.44f+.19f*(macro-.5f)+.10f*(fleck-.5f)-.09f*seam;
                    albedo[i]=Pigment(s*1.04f,s*1.015f,s*.94f);
                    height[i]=.49f+.27f*mid+.32f*fleck-.22f*seam;
                    ao=.84f+.13f*fleck-.18f*seam; smooth=.07f+.105f*macro; deposit=.31f+.46f*streak+.16f*seam;
                } else if(k==1) {
                    float scale=Mathf.Clamp01((macro*.63f+mid*.28f+fleck*.09f-.34f)*3.7f);
                    float rust=scale*scale*(3f-2f*scale), steel=.35f+.17f*fleck;
                    albedo[i]=Pigment(Mix(steel*.94f,.38f+.21f*mid,rust),Mix(steel, .17f+.12f*mid,rust),Mix(steel*1.04f,.095f+.085f*mid,rust));
                    metallic=.93f*(1-rust); smooth=Mix(.45f,.25f+.075f*fleck,rust);
                    ao=.91f+.08f*fleck-.11f*rust; height[i]=.42f+.18f*fleck+rust*(.13f+.27f*mid);
                    deposit=.21f+.47f*streak+.25f*rust;
                } else if(k==2) {
                    float warp=.024f*(2f*macro-1f),grain=Perlin(u+warp,v,44,4,seed+79);
                    float groove=Mathf.Clamp01((.39f-grain)*4.1f), grey=.35f+.48f*macro;
                    float s=.34f+.16f*grain+.07f*mid-.10f*groove;
                    albedo[i]=Pigment(s*Mix(1.13f,1.02f,grey),s*Mix(.84f,.96f,grey),s*Mix(.64f,.85f,grey));
                    height[i]=.43f+.41f*grain-.16f*groove; ao=.91f-.17f*groove; smooth=.10f+.095f*grain; deposit=.26f+.42f*streak+.15f*groove;
                } else {
                    float fracture=(1-Mathf.Clamp01(Edge(u,v,5,seed+3)/.052f))*Mathf.Clamp01((mid-.47f)*4.6f);
                    float cloud=Mathf.Clamp01(.55f*macro+.39f*streak+.17f*fracture);
                    albedo[i]=Pigment(.29f+.19f*cloud,.36f+.17f*cloud,.35f+.17f*cloud);
                    height[i]=.48f+.10f*mid-.14f*fracture; ao=.94f+.05f*macro;
                    smooth=.84f-.26f*cloud; deposit=cloud;
                }
                packed[i]=new Color32(Byte(metallic),Byte(ao),Byte(deposit),Byte(smooth));
            }
            for(int y=0;y<Size;++y) for(int x=0;x<Size;++x) {
                float dx=(height[y*Size+((x+1)&Wrap)]-height[y*Size+((x-1)&Wrap)])*2.7f;
                float dy=(height[((y+1)&Wrap)*Size+x]-height[((y-1)&Wrap)*Size+x])*2.7f;
                float inv=1f/Mathf.Sqrt(1f+dx*dx+dy*dy);
                normals[y*Size+x]=new Color32(Byte(.5f-.5f*dx*inv),Byte(.5f-.5f*dy*inv),Byte(.5f+.5f*inv),255);
            }
            material.SetTexture("_BaseColorMap",Map(k,0,"albedo (sRGB)",albedo,false));
            material.SetTexture("_NormalMap",Map(k,1,"normal (raw tangent XYZ)",normals,true));
            material.SetTexture("_MaskMap",Map(k,2,"metal AO soil smoothness",packed,true));
        }
    }
}
