using System.Diagnostics;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        VistaRoadCoverage vistaRoutes;
        bool vistaRoutesUnavailable;

        /// <summary>True after the actual regional road mask has been uploaded to the panorama material.</summary>
        internal bool VistaRoutesReady=>vistaRoutes!=null && vistaRoutes.Texture!=null;
        internal Texture2D VistaRoutesTexture=>vistaRoutes?.Texture;

        /// <summary>Only optional visual work. The mixture of physical sectors is unchanged.</summary>
        void TickVistaRoutes(float remainingMs)
        {
            if(vistaRoutesUnavailable || VistaRoutesReady || !IsSketch || !vistaMaterial || remainingMs<.08f)return;
            if(vistaRoutes==null)
            {
                if(remainingMs<.35f)return;
                if(!SystemInfo.SupportsTextureFormat(TextureFormat.R8)){vistaRoutesUnavailable=true;return;}
                vistaRoutes=new VistaRoadCoverage(Sketch);
            }
            try
            {
                if(!vistaRoutes.Tick(remainingMs))return;
                vistaMaterial.SetTexture("_VistaRouteMask",vistaRoutes.Texture);
                vistaMaterial.SetVector("_VistaRouteRect",vistaRoutes.Rect);
            }
            catch(UnityException error)
            {
                // Older/limited render devices retain the previous panorama.
                UnityEngine.Debug.LogWarning("Sector17 vista route texture unavailable: "+error.Message);
                DisposeVistaRoutes();
                vistaRoutesUnavailable=true;
            }
        }

        void DisposeVistaRoutes()
        {
            vistaRoutes?.Dispose();
            vistaRoutes=null;
        }
    }

    /// <summary>
    /// Single deterministic, mipmapped R8 coverage map of the real regional routes.
    /// CPU work is sliced by scanline, the staging array is released after upload,
    /// and no gameplay geometry, physics, route or save state is touched.
    /// </summary>
    internal sealed class VistaRoadCoverage
    {
        const int LargestTexture=2048;
        const float PreferredMetresPerTexel=6f, FilterRadius=.78f;
        const byte Paved=255, Track=180;
        static readonly double TickMs=1000.0/Stopwatch.Frequency;
        readonly SketchRegion region;
        readonly int size;
        readonly float pixelsPerMetre;
        byte[] staging;
        int route,segment=1,row,lastRow,left,right;
        bool segmentOpen,rasterDone;
        Vector2 a,delta;
        float inverseLength,radius;
        byte intensity;

        /// <summary>Texture transform: world minimum X/Z then reciprocal world extent.</summary>
        internal Vector4 Rect {get;}
        internal Texture2D Texture {get;private set;}

        internal VistaRoadCoverage(SketchRegion region)
        {
            this.region=region;
            Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;
            foreach(var road in region.Roads)
                foreach(var point in road){min=Vector2.Min(min,point);max=Vector2.Max(max,point);}
            if(float.IsInfinity(min.x)){min=Vector2.zero;max=Vector2.one;}
            // Padding prevents clamp sampling from extending any road beyond the surveyed area.
            float extent=Mathf.Max(max.x-min.x,max.y-min.y)+144f;
            extent=Mathf.Max(192,Mathf.Ceil(extent/48)*48);
            size=Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(extent/PreferredMetresPerTexel)),256,LargestTexture);
            pixelsPerMetre=size/extent;
            var origin=(min+max)*.5f-Vector2.one*(extent*.5f);
            Rect=new Vector4(origin.x,origin.y,1/extent,1/extent);
            staging=new byte[size*size];
        }

        Vector2 Pixel(Vector2 p)=>new Vector2((p.x-Rect.x)*pixelsPerMetre-.5f,(p.y-Rect.y)*pixelsPerMetre-.5f);

        /// <summary>Set up the next segment's bounded scanline range, with a one-texel coverage fringe.</summary>
        bool OpenSegment()
        {
            while(route<region.Roads.Length)
            {
                var road=region.Roads[route];
                if(segment>=road.Length){route++;segment=1;continue;}
                a=Pixel(road[segment-1]);var b=Pixel(road[segment++]);
                delta=b-a;
                inverseLength=1/Mathf.Max(.000001f,delta.sqrMagnitude);
                radius=region.RoadHalfWidth(route)*pixelsPerMetre;
                intensity=route<5 || region.IsPrototypeRoad(route)?Paved:Track;
                var low=Vector2.Min(a,b)-Vector2.one*(radius+FilterRadius);
                var high=Vector2.Max(a,b)+Vector2.one*(radius+FilterRadius);
                left=Mathf.Clamp(Mathf.FloorToInt(low.x),0,size-1);
                right=Mathf.Clamp(Mathf.CeilToInt(high.x),0,size-1);
                row=Mathf.Clamp(Mathf.FloorToInt(low.y),0,size-1);
                lastRow=Mathf.Clamp(Mathf.CeilToInt(high.y),0,size-1);
                segmentOpen=true;
                return true;
            }
            return false;
        }

        void RasterRow()
        {
            int offset=row*size;
            float fringe=radius+FilterRadius;
            float limit=fringe*fringe;
            float y=row-a.y;
            for(int x=left;x<=right;x++)
            {
                var p=new Vector2(x-a.x,y);
                float t=Mathf.Clamp01(Vector2.Dot(p,delta)*inverseLength);
                float sq=(p-delta*t).sqrMagnitude;
                if(sq>=limit)continue;
                // Coverage rather than nearest-neighbour binary marks keeps even
                // narrow diagonal tracks continuous after bilinear/mip filtering.
                int value=Mathf.RoundToInt(intensity*Mathf.Clamp01((fringe-Mathf.Sqrt(sq))/(FilterRadius*2)));
                if(value>staging[offset+x])staging[offset+x]=(byte)value;
            }
            if(++row>lastRow)segmentOpen=false;
        }

        /// <summary>Spend a fraction of the existing stream budget; submit one texture on completion.</summary>
        internal bool Tick(float remainingMs)
        {
            if(Texture)return true;
            if(rasterDone)
            {
                // The GPU upload is one bounded submission. Keep it out of an
                // already-expired stream budget and discard all CPU pixel storage.
                if(remainingMs<.35f)return false;
                Texture=new Texture2D(size,size,TextureFormat.R8,true,true)
                {
                    name="Sector17 regional vista roads",filterMode=FilterMode.Trilinear,
                    wrapMode=TextureWrapMode.Clamp,anisoLevel=4
                };
                Texture.SetPixelData(staging,0);
                Texture.Apply(true,true);
                staging=null;
                return true;
            }

            long start=Stopwatch.GetTimestamp();
            float budget=Mathf.Clamp(remainingMs,.08f,.50f);
            do
            {
                if(!segmentOpen && !OpenSegment()){rasterDone=true;break;}
                RasterRow();
            }
            while((Stopwatch.GetTimestamp()-start)*TickMs<budget);
            return false;
        }

        internal void Dispose()
        {
            if(Texture)Object.Destroy(Texture);
            Texture=null;
            staging=null;
        }
    }
}
