using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // All coordinates are in world X/Z; the drawing is a topology, not a texture stamped on the floor.
    internal sealed partial class SketchRegion
    {
        public const float WaterLevel=1.6f;
        public const float MetersPerPixel=12;
        public static Vector2 FromPixel(float px,float py)=>new Vector2((px-735f)*MetersPerPixel+24,(750f-py)*MetersPerPixel+12);
        public readonly Vector2[][] Rivers,Roads,Boundary;
        public readonly Vector2[] Coast,Bridges;
        public readonly Vector2 Lake,LakeRadii,BrokenBridge;
        readonly Vector2 forestWest,forestEast;
        public readonly float[] RiverWidths={4.9f,3.8f,3.4f,3.6f,2.7f};
        internal readonly IslandPlan Island;
        internal readonly int TerrainVersion;
        internal readonly int BridgeStyleVersion;
        public float TrackScale=>TerrainVersion>=3?1.5f:1;
        int firstRuralLink=int.MaxValue;
        internal int RuralLinkCount=>firstRuralLink==int.MaxValue?0:Roads.Length-firstRuralLink;
        public float RoadHalfWidth(int index)=>index>=firstRuralLink?2.85f:index>=roadRef.Length?(TerrainVersion>=3?4.7f:3.5f):index>=5?(TerrainVersion>=3?2.05f:1.55f):(TerrainVersion>=3?4.2f:2.8f);
        public readonly List<Crossing> Crossings=new List<Crossing>();
        readonly SketchRelief relief;
        readonly int seed;
        readonly float sx,sz;
        // Segments are binned, so a streamed chunk never scans the whole river network.
        struct Seg{public Vector2 a,v;public float inv,w;public int kind;}
        readonly Dictionary<Vector2Int,List<Seg>> buckets=new Dictionary<Vector2Int,List<Seg>>();
        const float Bin=32;
        public struct Crossing { public Vector2 p,dir; public float length,width; public bool rail,broken; internal SketchSpan span; internal float midArc; internal float gapHalf; }
        static readonly float[][] riverRef={
            new float[]{983,-8,901,16,839,41,777,52,735,103,655,155,681,172,673,216,660,276,637,321,598,358,564,419,524,467,477,493,412,496,364,502},
            new float[]{598,358,619,397,640,456,660,506,662,549,680,597,707,633,760,677,809,711,869,769},
            new float[]{381,73,428,64,465,72,506,73,552,94,583,139,610,155,655,155},
            new float[]{655,155,717,155,768,165,818,187,852,225,886,253,926,286,957,321,985,337,1004,426,973,456,980,485,1014,503},
            new float[]{566,643,603,637,639,625,661,615,680,597}};
        static readonly float[][] roadRef={
            new float[]{255,234,291,276,322,310,351,318,382,305,402,280,435,261,477,264,495,282,546,281,557,266,557,229,596,230,638,232},
            new float[]{382,305,390,339,411,361,447,373,462,387,469,415,497,444},
            new float[]{638,232,679,278,700,315,742,348,786,366,843,375,902,381,941,383},
            new float[]{638,232,614,209,587,197,573,179,546,178,557,229},
            new float[]{546,178,584,176,627,175,646,175,653,149,685,126,724,106,752,82},
            // A rough pedestrian track connects the drawn southern camp to the western network.
            new float[]{735,750,732,733,702,710,665,683,605,667,541,643,496,612,479,566,479,519,496,473,497,444},
            new float[]{541,643,488,640,431,639,381,644,315,654,242,668,169,665,84,680},
            new float[]{497,444,452,453,411,475,374,507,340,546}};
        static readonly float[] railRef={85,260,92,224,142,171,174,128,194,81,226,65,278,57,334,62,369,85,431,90,466,99,489,121,504,157,523,175,548,180,585,192,626,218,663,239,693,262,735,264,775,264,800,277,839,292,851,316,851,363,850,405,835,436,799,461,772,492,779,520,809,550,849,574,896,593,913,615,902,647,893,666,869,676,807,684,750,685,676,684,623,674,568,669,536,671,502,691,474,705,429,715,381,719,324,717,263,708,205,690,155,679,132,650,114,616,99,571,96,523,82,482,67,449,66,417,77,372,80,330,81,293,85,260};
        public SketchRegion(int seed,int terrainVersion=1,int bridgeStyleVersion=0,int worldLayoutVersion=0,bool districts=false)
        {
            this.seed=seed;
            TerrainVersion=terrainVersion;
            BridgeStyleVersion=terrainVersion>=3?Mathf.Clamp(bridgeStyleVersion,0,1):0;
            WorldLayoutVersion=terrainVersion>=3?Mathf.Clamp(worldLayoutVersion,0,CurrentLayout):0;
            Island=WorldLayoutVersion>=2?new IslandPlan(seed,WorldLayoutVersion>=3,WorldLayoutVersion>=4,WorldBounds.Enabled(WorldLayoutVersion)):null;
            CentralMassif=Island!=null?Island.Massif:LayoutPoint(500,399)+(WorldLayoutVersion>0?new Vector2(RegionMix(8702)-.5f,RegionMix(8703)-.5f)*316:Vector2.zero);
            if(terrainVersion>=3)for(int i=0;i<RiverWidths.Length;i++)RiverWidths[i]*=4;
            sx=(WorldLayout.Hash(seed,0,0,671)%65521)*.013f;
            sz=(WorldLayout.Hash(seed,0,0,672)%65519)*.013f;
            if(Island!=null){
                forestWest=Island.WestForest;forestEast=Island.EastForest;
                Lake=Island.Lake;LakeRadii=Island.LakeRadii;Rivers=Island.Rivers;
                Roads=Island.Roads;Boundary=new[]{Island.Rail};Coast=Island.Coast;
            }else{
            forestWest=LayoutPoint(646,494);forestEast=LayoutPoint(949,460);
            Lake=WarpWorld(FromPixel(553,352)+new Vector2(W(553,352,2),W(553,352,5))*MetersPerPixel*6);
            LakeRadii=new Vector2(16+4*W(550,350,18),10+2*W(550,350,1))*MetersPerPixel;
            Rivers=new Vector2[riverRef.Length][];for(int i=0;i<Rivers.Length;i++) Rivers[i]=Line(riverRef[i],0);
            Roads=new Vector2[roadRef.Length+2][];
            for(int i=0;i<roadRef.Length;i++)Roads[i]=Line(roadRef[i],1);
            // Flat, dry approach to the southern start. The short verge links the starter vehicle to the road network.
            float parkingX=735f+(13.1f-24)/MetersPerPixel;
            Roads[roadRef.Length]=new[]{FromPixel(parkingX,748.6f),FromPixel(parkingX,772)};
            Roads[roadRef.Length+1]=new[]{FromPixel(parkingX,748.6f),FromPixel(735,750)};
            if(terrainVersion>=2)
            {
                var cell=WorldLayoutVersion>0?SketchSitePlan.AnchorCell(this,7):SketchSites.CellFor(SiteKind.Laboratory);
                var door=new Vector2((cell.x+.5f)*WorldLayout.ChunkSize,(cell.y+.5f)*WorldLayout.ChunkSize);
                var added=new List<Vector2[]>(Roads){new[]{Roads[7][Roads[7].Length-1],door+new Vector2(-24,17),door+new Vector2(-20,-14),door+new Vector2(0,-14)}};
                Roads=added.ToArray();
            }
            if(WorldLayoutVersion>0)Roads=ConnectSeededSites(Roads);
            Boundary=new[]{Line(railRef,2)};
            Coast=Line(new float[]{820,-25,862,13,880,41,912,56,950,76,972,105,999,159,1054,208,1126,155,1126,-65,820,-25},0);
            }
            if(districts && WorldLayoutVersion>=3)Island.PlanLowlandCities(new SketchRelief(this,seed));
            if(WorldLayoutVersion>=4)Roads=Island.PlanReferenceSites();
            coastLo=Vector2.one*float.PositiveInfinity;coastHi=Vector2.one*float.NegativeInfinity;
            foreach(var q in Coast){coastLo=Vector2.Min(coastLo,q);coastHi=Vector2.Max(coastHi,q);}
            for(int i=0;i<Rivers.Length;i++) Index(Rivers[i],0,RiverWidths[i]);
            for(int i=0;i<Roads.Length;i++) Index(Roads[i],1,RoadHalfWidth(i));
            Index(Boundary[0],2,2.05f*TrackScale);
            if(terrainVersion>=3){
                for(int i=0;i<Roads.Length;i++)WideCrossings(Roads[i],false,i);
                WideCrossings(Boundary[0],true,-1);
            }else{
                for(int i=0;i<Roads.Length;i++)Intersections(Roads[i],false,i);
                Intersections(Boundary[0],true,-1);
            }
            if(Island!=null){
                // Keep all arterial and passenger connections intact. Derelict spans use their own spurs.
                StyleExistingBridges();Roads=PlantAbandonedBridges();
                foreach(var span in Crossings)if(span.broken){BrokenBridge=span.p;break;}
            }else{
            // The northeasterly road is marked as a ruined bridge on the plan.
            Vector2 expected=LayoutPoint(662,153); float closest=48f*MetersPerPixel; int selected=-1;
            for(int i=0;i<Crossings.Count;i++){var c=Crossings[i]; if(c.rail)continue;float d=Vector2.Distance(c.p,expected);if(d<closest){closest=d;selected=i;}}
            if(selected!=-1){var c=Crossings[selected];c.broken=true;Crossings[selected]=c;BrokenBridge=c.p;}
            else
            {
                // In seeds which bend away from the mapped road, an old spur still reaches the damaged crossing.
                var river=Rivers[0];int best=1;float min=float.PositiveInfinity;
                for(int j=1;j<river.Length-1;j++){float ds=(river[j]-expected).sqrMagnitude;if(ds<min){min=ds;best=j;}}
                var p=river[best];var v=(river[best+1]-river[best-1]).normalized;var perpendicular=new Vector2(-v.y,v.x);
                Vector2 near=Roads[4][0];float nr=float.PositiveInfinity;
                foreach(var q in Roads[4]){float ds=(q-p).sqrMagnitude;if(ds<nr){nr=ds;near=q;}}
                if(Vector2.Dot(near-p,perpendicular)<0)perpendicular=-perpendicular;
                var spur=terrainVersion>=3?new[]{near,p+perpendicular*56,p,p-perpendicular*58}:new[]{near,p+perpendicular*12,p,p-perpendicular*28};
                var routes=new List<Vector2[]>(Roads);routes.Add(spur);Roads=routes.ToArray();Index(spur,1,terrainVersion>=3?RoadHalfWidth(routes.Count-1):2.4f);
                if(terrainVersion>=3)AddBrokenWide(p,perpendicular);
                else Crossings.Add(new Crossing{p=p,dir=perpendicular,length=18,width=4.4f,broken=true});
                BrokenBridge=p;
            }
            if(BridgeStyleVersion>0){StyleExistingBridges();Roads=PlantAbandonedBridges();}
            }
            if(WorldLayoutVersion>=12 && Island!=null){
                firstRuralLink=Roads.Length;
                Roads=JoinRuralRoads(Roads);
            }
            var pts=new List<Vector2>();foreach(var c in Crossings)pts.Add(c.p);Bridges=pts.ToArray();
            if(terrainVersion>=2)relief=new SketchRelief(this,seed);
        }
        float W(float x,float y,int salt)=>(Mathf.PerlinNoise(x*.0037f+sx+salt*13.53f,y*.0037f+sz+salt*5.72f)-.5f)*2.65f;
        Vector2 Warp(Vector2 uv,int group)
        {
            // A coherent displacement field gives all tributaries exactly the same confluence on each seed.
            float a=group==0?36:group==1?8:4;
            float protection=Mathf.SmoothStep(0,1,Vector2.Distance(uv,new Vector2(735,746))/40f);
            if(group==0)a*=Mathf.Lerp(.48f,1f,Mathf.SmoothStep(0,1,Vector2.Distance(uv,new Vector2(650,227))/100));
            Vector2 off=new Vector2(W(uv.x,uv.y,group*4+7),W(uv.x,uv.y,group*4+8))*a*protection;
            if(group==1){float fade=1;foreach(var anchor in roadAnchors)fade=Mathf.Min(fade,Mathf.SmoothStep(0,1,Vector2.Distance(uv,anchor)/23f));off*=fade;}
            var result=WarpRegionalRoute(FromPixel(uv.x+off.x,uv.y+off.y),uv,group);
            // Route the thalweg away from fixed story doors without disconnecting cartography from the channel.
            if(group==0)for(int ai=0;ai<SketchSites.Points.Length;ai++){
                var anchor=SketchSites.Points[ai];
                if(anchor.Kind==SiteKind.None && anchor.Place!=SketchPlace.Base && !(TerrainVersion>=3 && (SketchSites.IsCity(anchor.Place)||anchor.Place==SketchPlace.Village)))continue;
                var cell=WorldLayoutVersion>0?SketchSitePlan.AnchorCell(this,ai):anchor.Cell;
                var center=new Vector2(cell.x*48+24,cell.y*48+24);
                float yd=Mathf.Abs(result.y-center.y),xd=Mathf.Abs(result.x-center.x);
                if(yd>=(TerrainVersion>=3?97:40) || xd>=(TerrainVersion>=3?66:36))continue;
                float sign=LayoutPoint(uv.x,uv.y).x>=center.x?1:-1;
                float side=TerrainVersion>=3?Mathf.Lerp(57,0,Mathf.SmoothStep(0,1,(yd-31)/66)):Mathf.Lerp(30f,0f,Mathf.SmoothStep(0,1,(yd-18f)/22f));
                if(xd<side)result.x=center.x+sign*side;
            }
            return result;
        }
        static readonly Vector2[] roadAnchors={new Vector2(255,234),new Vector2(638,232),new Vector2(941,383),new Vector2(546,178),new Vector2(497,444),new Vector2(541,643),new Vector2(84,680),new Vector2(340,546),new Vector2(735,750)};
        Vector2[] Line(float[] data,int group)
        {
            int n=data.Length/2;var pts=new Vector2[n];
            for(int i=0;i<n;i++)pts[i]=new Vector2(data[i*2],data[i*2+1]);
            var output=new List<Vector2>();
            for(int i=0;i<n-1;i++)
            {
                var a=pts[Math.Max(0,i-1)];var b=pts[i];var c=pts[i+1];var d=pts[Math.Min(n-1,i+2)];
                float spacing=Mathf.Clamp(32/MetersPerPixel,1.8f,7f);
                int k=Math.Max(1,Mathf.CeilToInt((c-b).magnitude/spacing));
                for(int s=0;s<k;s++){float t=(float)s/k,t2=t*t;output.Add(Warp(.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*(t2*t)),group));}
            }
            output.Add(Warp(pts[n-1],group));return output.ToArray();
        }
        static Vector2Int Cell(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Bin),Mathf.FloorToInt(p.y/Bin));
        void Index(Vector2[] p,int kind,float width)
        {
            for(int i=1;i<p.Length;i++){
                var a=p[i-1];var b=p[i];var v=b-a; float w=width*(kind==0?1+.13f*Mathf.Sin((a.x+a.y)*.035f):1);
                var edge=new Seg{a=a,v=v,inv=1/Mathf.Max(.00001f,v.sqrMagnitude),w=w,kind=kind};
                var lo=Cell(Vector2.Min(a,b)-Vector2.one*(w+13));var hi=Cell(Vector2.Max(a,b)+Vector2.one*(w+13));
                for(int x=lo.x;x<=hi.x;x++) for(int z=lo.y;z<=hi.y;z++){var key=new Vector2Int(x,z);if(!buckets.TryGetValue(key,out var l)){l=new List<Seg>();buckets[key]=l;}l.Add(edge);}
            }
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        void Intersections(Vector2[] route,bool rail,int roadIndex)
        {
            for(int i=1;i<route.Length;i++)for(int k=0;k<Rivers.Length;k++){var river=Rivers[k];
                for(int j=1;j<river.Length;j++){
                    var a=route[i-1];var r=route[i]-a;var b=river[j-1];var s=river[j]-b;
                    float det=Cross(r,s);if(Mathf.Abs(det)<.001f)continue;
                    float t=Cross(b-a,s)/det,u=Cross(b-a,r)/det;if(t<0||t>1||u<0||u>1)continue;
                    var pt=a+r*t;bool duplicate=false;foreach(var c in Crossings)if(c.rail==rail&&(c.p-pt).sqrMagnitude<20){duplicate=true;break;}
                    if(duplicate)continue;
                    float sin=Mathf.Abs(Cross(r.normalized,s.normalized));
                    float length=Mathf.Clamp((2*RiverWidths[k]+8f)/Mathf.Max(.37f,sin),13,44);
                    Crossings.Add(new Crossing{p=pt,dir=r.normalized,length=length,width=rail?3.5f:roadIndex>=5?2.45f:4.7f, rail=rail});
                }
            }
        }
        // Fail closed on old islands/coasts, any indexed bucket, or any standing-water band.
        // On success the exact original Sample initializes all three outputs to -999 and
        // cannot update them for any point inside this inclusive rectangle.
        internal bool EmptyCoverTransport(Vector2 lo,Vector2 hi)
        {
            if(WorldLayoutVersion<12||Island==null||!Island.Mainland ||
               lo.x>hi.x||lo.y>hi.y)return false;
            float dx=(Mathf.Clamp(Lake.x,lo.x,hi.x)-Lake.x)/LakeRadii.x;
            float dz=(Mathf.Clamp(Lake.y,lo.y,hi.y)-Lake.y)/LakeRadii.y;
            if(!(1-dx*dx-dz*dz< -6.01f))return false;
            foreach(var outlet in Island.Outlets)if(!outlet.ExcludesCoverRect(lo,hi))return false;
            var a=Cell(lo);var b=Cell(hi);
            for(int z=a.y;z<=b.y;z++)for(int x=a.x;x<=b.x;x++)
                if(buckets.ContainsKey(new Vector2Int(x,z)))return false;
            return true;
        }

        public void Sample(Vector2 p,out float water,out float road,out float rail)=>
            Sample(p,Island!=null?Island.StandingWater(p):-999,out water,out road,out rail);
        internal void Sample(Vector2 p,float standingWater,out float water,out float road,out float rail)
        {
            road=-999;rail=-999;float dx=(p.x-Lake.x)/LakeRadii.x,dz=(p.y-Lake.y)/LakeRadii.y;
            water=1-dx*dx-dz*dz> -6 ? (1-Mathf.Sqrt(dx*dx+dz*dz))*Mathf.Min(LakeRadii.x,LakeRadii.y):-999;
            if(Island!=null)water=Mathf.Max(water,standingWater);
            else if(WorldLayoutVersion>0 ? p.x>coastLo.x-30 && p.x<coastHi.x+30 && p.y>coastLo.y-30 && p.y<coastHi.y+30 : p.x>FromPixel(750,0).x && p.y>FromPixel(0,291).y) {bool inside=false;float d2=float.MaxValue;
                for(int i=1;i<Coast.Length;i++){var a=Coast[i-1];var b=Coast[i];var v=b-a;
                    if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude));d2=Mathf.Min(d2,(p-(a+t*v)).sqrMagnitude);}
                water=Mathf.Max(water,(inside?1:-1)*Mathf.Sqrt(d2));}
            if(!buckets.TryGetValue(Cell(p),out var segs))return;
            for(int i=0;i<segs.Count;i++){var seg=segs[i];var q=p-seg.a;var t=Mathf.Clamp01(Vector2.Dot(q,seg.v)*seg.inv);
                float dist=seg.w-(q-seg.v*t).magnitude;
                if(seg.kind==0)water=Mathf.Max(water,dist);else if(seg.kind==1)road=Mathf.Max(road,dist);else rail=Mathf.Max(rail,dist);}
        }
        public float Water(Vector2 p){Sample(p,out float w,out _,out _);return w;}
        public float Road(Vector2 p){Sample(p,out _,out float d,out _);return d;}
        public float Rail(Vector2 p){Sample(p,out _,out _,out float d);return d;}
        public float Forest(Vector2 p)
        { var d=(p-forestWest)/MetersPerPixel; var e=(p-forestEast)/MetersPerPixel;float a=1-(d.x*d.x/(91*91)+d.y*d.y/(118*118));float b=1-(e.x*e.x/(68*68)+e.y*e.y/(64*64)); if(WorldLayoutVersion>=4 && Island.ReferenceReady){var f=p-PrototypeAnchor(3);b=Mathf.Max(b,1-f.x*f.x/(375f*375f)-f.y*f.y/(315f*315f));} return Mathf.Clamp01(Mathf.Max(a,b)*2+.22f*W(p.x/MetersPerPixel,p.y/MetersPerPixel,12)); }
        public Vector4 BiomeWeights(Vector2 p)
        {
            float forest=Forest(p);
            return relief!=null?relief.BiomeWeights(p,forest):new Vector4(forest,.18f*(1-forest),.13f*(1-forest),.69f*(1-forest));
        }
        public Color ReliefSoil(Vector2 p,float h,Vector4 weights)=>relief.Soil(p,h,weights);
        public float Mountain(Vector2 p)
        { if(relief!=null)return relief.Mountain(p);var d=(p-FromPixel(348,543))/MetersPerPixel;float a=(d.x+.39f*d.y)/125,b=d.y/91;
            return Mathf.SmoothStep(0,1,Mathf.Clamp01(1-a*a-b*b+.12f*W(p.x/MetersPerPixel,p.y/MetersPerPixel,17))); }
        public float Surface(Vector2 p,float low,float detail)
        {
            if(relief!=null)return relief.Surface(p);
            float m=Mountain(p); float crest=.72f+.28f*Mathf.Cos((p.x+p.y*.35f)*.014f+W(p.x/MetersPerPixel,p.y/MetersPerPixel,7));
            float raw=7f+low*.57f+detail*.4f+m*(152*crest+24f*W(p.x/MetersPerPixel,p.y/MetersPerPixel,13));
            float w=Water(p);if(w<=-12)return raw;
            if(w>=0)return WaterLevel-.12f-Mathf.Min(1.35f,w*.28f);
            return Mathf.Lerp(WaterLevel-.12f,raw,Mathf.SmoothStep(0,1,-w/12f));
        }
    }
}
