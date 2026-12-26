using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Continuous world-space relief, independent of chunk load order and mesh resolution.
    internal sealed class SketchRelief
    {
        readonly SketchRegion region;
        readonly float ox,oz;
        readonly Vector2 bedding;
        const int Cell=192;
        const float CorridorRange=218;
        readonly Dictionary<Vector2Int,List<Line>> routes=new Dictionary<Vector2Int,List<Line>>();
        struct Line {public Vector2 Start, Delta; public float Inverse;public bool Wet;}
        readonly Vector2 Western,Northern,EastHills;
        readonly Vector2[] centralRidges;
        readonly float[] centralTops;
        readonly Vector2[] centralDirection;

        internal SketchRelief(SketchRegion region,int seed)
        {
            this.region=region;
            if(region.TerrainVersion>=4){
                float strike=6.283185f*Roll(seed,83379);
                bedding=new Vector2(Mathf.Cos(strike),Mathf.Sin(strike));
            }
            Western=region.Island!=null?region.Island.Western:region.LayoutPoint(334,519);
            Northern=region.Island!=null?region.Island.Northern:region.LayoutPoint(312,101);
            EastHills=region.Island!=null?region.Island.Eastern:region.LayoutPoint(818,473);
            if(region.WorldLayoutVersion>0){
                float centralYaw=Roll(seed,4792)*6.283185f;var side=new Vector2(Mathf.Sin(centralYaw),Mathf.Cos(centralYaw));var across=new Vector2(-side.y,side.x);
                centralRidges=new[]{region.CentralMassif-side*(318+172*Roll(seed,4793))+across*120,
                    region.CentralMassif+side*(265+231*Roll(seed,4794))+across*(156+143*Roll(seed,4795)),region.CentralMassif-across*(240+228*Roll(seed,4796))};
                centralTops=new[]{545+63*Roll(seed,4797),578+57*Roll(seed,4798),505+76*Roll(seed,4799)};
                centralDirection=new Vector2[3];
                for(int i=0;i<centralDirection.Length;i++){float a=centralYaw+(i-1)*.84f;centralDirection[i]=new Vector2(Mathf.Sin(a),Mathf.Cos(a));}
            }
            ox=(WorldLayout.Hash(seed,0,0,8791)&65535)*.0019f+75;
            oz=(WorldLayout.Hash(seed,0,0,8792)&65535)*.0017f+31;
            foreach(var route in region.Roads)Index(route,false);
            foreach(var route in region.Boundary)Index(route,false);
            foreach(var river in region.Rivers)Index(river,true);
        }

        static float Roll(int seed,int salt)=>(WorldLayout.Hash(seed,0,0,salt)&0x00ffffffu)/16777216f;
        static Vector2Int Key(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Cell),Mathf.FloorToInt(p.y/Cell));
        void Index(Vector2[] path,bool wet)
        {
            if(path.Length<2)return;
            int start=0;
            for(int i=1;i<path.Length;i++)
            {
                if(i!=path.Length-1 && (path[i]-path[start]).sqrMagnitude<71*71)continue;
                var a=path[start];var b=path[i];var d=b-a;start=i;
                if(d.sqrMagnitude<.001f)continue;
                var lo=Key(Vector2.Min(a,b)-Vector2.one*CorridorRange);var hi=Key(Vector2.Max(a,b)+Vector2.one*CorridorRange);
                var strip=new Line{Start=a,Delta=d,Inverse=1/d.sqrMagnitude,Wet=wet};
                for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                    var k=new Vector2Int(x,z);
                    if(!routes.TryGetValue(k,out var list)){list=new List<Line>();routes[k]=list;}
                    list.Add(strip);
                }
            }
        }
        void Distances(Vector2 p,out float valley,out float corridor)
        {
            float w=CorridorRange*CorridorRange,r=w;
            if(routes.TryGetValue(Key(p),out var list))
                foreach(var line in list){
                    var d=p-line.Start;float t=Mathf.Clamp01(Vector2.Dot(d,line.Delta)*line.Inverse);
                    float sq=(d-line.Delta*t).sqrMagnitude;
                    if(line.Wet){if(sq<w)w=sq;}else if(sq<r)r=sq;
                }
            valley=Mathf.Sqrt(w);corridor=Mathf.Sqrt(r);
        }

        float Noise(Vector2 p,float scale,float salt)=>Mathf.PerlinNoise(p.x*scale+ox+salt,p.y*scale+oz+salt*.721f);
        static float Blend(float a,float b,float x)
        {
            float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);
        }
        static float Ellipse(Vector2 d,float r0,float r1,float skew)
        {
            float x=(d.x+skew*d.y)/r0,z=d.y/r1;
            return 1- x*x-z*z;
        }
        void Range(Vector2 p,out float west,out float north,out float east)
        {
            float shape=(Noise(p,.0013f,57)-.5f)*.38f;
            west=Blend(-.11f,.88f,Ellipse(p-Western,1440,1060,.37f)+shape);
            north=Blend(-.13f,.87f,Ellipse(p-Northern,1750,840,-.7f)+shape*.87f);
            east=Blend(-.08f,.96f,Ellipse(p-EastHills,978,1290,.34f)+shape*.63f)*.38f;
            if(region.WorldLayoutVersion>=4 && region.Island.ReferenceReady){
                // A local spur above the new observation post. Keep the three historical ranges intact.
                var d=p-region.PrototypeAnchor(4)-new Vector2(115,82);
                east=Mathf.Max(east,.76f*Blend(.03f,.95f,Ellipse(d,575,395,.42f)+shape*.18f));
            }
        }
        internal float Mountain(Vector2 p){Range(p,out float a,out float b,out float c);return Mathf.Max(Mathf.Max(a,Mathf.Max(b*.84f,c)),CentralRock(p)/625);}
        internal float CentralRock(Vector2 p)
        {
            if(centralRidges==null || (p-region.CentralMassif).sqrMagnitude>1950*1950)return 0;
            float quality=0,variety=Noise(p,.0030f,169),seams=Noise(p,.0062f,192);
            for(int i=0;i<centralRidges.Length;i++){
                var f=centralDirection[i];var r=new Vector2(-f.y,f.x);
                var d=p-centralRidges[i];float along=Vector2.Dot(d,f)/(690+38*i), across=Vector2.Dot(d,r)/(358+28*i);
                float shell=Mathf.Clamp01(1-along*along-across*across);
                float ridge=Mathf.Pow(shell,1.36f)*centralTops[i]*(.90f+.12f*variety)+37*shell*(seams-.5f);
                quality=Mathf.Max(quality,ridge);
            }
            float saddle=Blend(1280,380,Vector2.Distance(p,region.CentralMassif))*(92+40*variety);
            return Mathf.Max(quality,saddle);
        }
        float Floor(Vector2 p)=>16+(Noise(p,.00042f,16)-.5f)*20+(Noise(p,.00117f,34)-.5f)*12;
        float HeightBeforeCut(Vector2 p,out float ranges)
        {
            Range(p,out float west,out float north,out float east);ranges=Mathf.Max(west,Mathf.Max(north,east));
            float gravel=Noise(p,.0135f,63)-.5f;
            float rough=(Noise(p,.0044f,11)-.5f)*13 + (Noise(p,.0181f,47)-.5f)*3.3f;
            var ridgePoint=new Vector2(p.x*.62f+p.y*.89f,p.y*.52f-p.x*.75f);
            float spine=1-Mathf.Abs(2*Noise(ridgePoint,.0034f,81)-1);
            float cuts=Noise(p,.0076f,99);
            float megapeak=.57f+.38f*Noise(p,.0025f,23)+.22f*cuts;
            float angular=spine*spine*spine;
            float westY=west*(97+219*megapeak*angular+32*cuts);
            float northY=north*(56+144*angular+24*Noise(p,.0093f,65));
            float eastY=east*(18+74*spine);
            if(region.TerrainVersion>=3){
                // Long overlapping peaks, with less high-frequency sawtooth along steep sides.
                float slow=1-Mathf.Abs(2*Noise(ridgePoint,.00179f,145)-1);
                // Unity Perlin may overshoot [0,1] slightly. A negative folded crest
                // raised to a fractional power yields NaN, even on a flat plain where
                // the later multiplier is zero. Keep all previously finite heights intact.
                float layers=Mathf.Pow(Mathf.Max(0f,slow),2.7f);
                westY=west*(93+112*angular*megapeak+175*layers+25*cuts);
                northY=north*(61+108*layers+96*angular);
                eastY=east*(33+104*layers);
            }
            float central=CentralRock(p);ranges=Mathf.Max(ranges,central/625);
            return Floor(p)+rough+Mathf.Max(central,Mathf.Max(westY,Mathf.Max(northY,eastY)))+ranges*gravel*10;
        }

        // Geologic strike changes per seed. Long oblique folds and their weathered toes
        // cross chunk boundaries; the same drainage field cuts the ridge, rather than
        // stacking unrelated octave noise at every scale.
        float WeatheredRelief(Vector2 p,float upland)
        {
            float province=Noise(p,.00063f,226);
            float domainBend=Noise(p,.00117f,257)-.5f;
            float along=Vector2.Dot(p,bedding);
            float across=p.y*bedding.x-p.x*bedding.y+domainBend*251;
            var foldPoint=new Vector2(along*.48f,across);
            float folded=Noise(foldPoint,.00275f,272);
            float strength=Blend(.265f,.665f,province);
            // Asymmetric rock ridges: a long dip slope behind a shorter scarp face.
            float ramp=Blend(.22f,.625f,folded);
            float scarp=1-.80f*Blend(.615f,.755f,folded);
            float spine=ramp*scarp;
            float swaleField=Noise(new Vector2(along*.83f+domainBend*81,across*.47f+folded*42),.0062f,288);
            float hollow=1-Blend(.012f,.177f,Mathf.Abs(swaleField-.51f));
            float benches=Blend(.53f,.7f,folded)*Blend(.43f,.64f,Noise(foldPoint,.0101f,230));
            float rises=8f*Blend(.26f,.64f,province)+(18f+53f*strength)*spine+benches*(2.5f+6f*strength);
            float incision=hollow*(4f+14f*strength)*(.38f+.62f*ramp);
            // On flanks the same swales incise branching gullies; the saddles remain
            // connected and the summit keeps its profile instead of becoming a noise cone.
            float flank=Blend(.23f,.69f,upland)*(1-.68f*Blend(.81f,1f,upland));
            float relief=(rises-incision-4f)*Mathf.Lerp(1,.48f,Mathf.Clamp01(upland))+
                flank*((9f+19f*strength)*benches-(22f+22f*spine)*hollow);
            if(region.WorldLayoutVersion<12 || upland<=.17f)return relief;

            // Offset bedding along strike. Spurs taper into fans at the foot of the
            // same escarpment, while the drainage field opens saddles in the crest.
            float high=Blend(.17f,.72f,upland);
            var strike=new Vector2(along*.62f+53*swaleField,across+32*folded);
            float joint=Noise(strike,.0041f,318);
            float spur=1-Blend(.012f,.28f,Mathf.Abs(joint-.52f));
            float lip=Blend(.47f,.59f,folded)*(1-Blend(.61f,.69f,folded));
            float fan=Blend(.28f,.47f,folded)*(1-Blend(.47f,.58f,folded));
            float talus=(Noise(strike,.032f,335)-.5f)*3.4f;
            float crest=(16+26*strength)*spur*(.32f+.68f*ramp)*(1-.73f*hollow);
            return relief+high*(crest+lip*(6+9*spur)+fan*(talus+7*spur)
                -hollow*(7+11*strength)-5);
        }

        internal float Survey(Vector2 p)
        {
            float y=HeightBeforeCut(p,out float range);
            return region.TerrainVersion>=4?y+WeatheredRelief(p,range):y;
        }

        internal float Surface(Vector2 p)
        {
            float standing=region.Island!=null?region.Island.StandingWater(p):-999;
            float sea=region.WorldLayoutVersion==2?standing:-999;
            if(sea>11.4f)return SketchRegion.WaterLevel-3.51f;
            float natural=HeightBeforeCut(p,out float range);
            region.Sample(p,standing,out float water,out float road,out float rail);
            Distances(p,out float valley,out float corridor);
            var d=p-region.Lake;
            float lakeD=Vector2.Distance(d,Vector2.zero)-Mathf.Lerp(region.LakeRadii.y,region.LakeRadii.x,Mathf.Abs(d.x)/Mathf.Max(.01f,Mathf.Abs(d.x)+Mathf.Abs(d.y)));
            valley=Mathf.Max(0,Mathf.Min(valley,lakeD));
            if(region.WorldLayoutVersion>=3)valley=Mathf.Min(valley,Mathf.Max(0,-standing));
            if(water>-32)valley=Mathf.Min(valley,Mathf.Max(-water,0)+5.0f);
            float wide=Mathf.Lerp(67,202,range);
            // Sinuous tributaries cut into the same mountains and do not become bowls at chunk edges.
            float wet=Blend(9,wide,valley);
            float valleyFloor=4.5f+Mathf.Clamp((Floor(p)-8)*.21f,0,5);
            natural=Mathf.Lerp(valleyFloor,natural,wet);

            // Travel corridors use their own low-frequency grade, smoothly blended into the surrounding hills.
            if(road> -12 || rail> -12) corridor=Mathf.Min(corridor,Mathf.Max(-Mathf.Max(road,rail),0)+3);
            float travelWeight=1-Blend(6,Mathf.Lerp(48,198,range),corridor);
            float pass=region.WorldLayoutVersion>0?56*Blend(1120,285,Vector2.Distance(p,region.CentralMassif)):0;
            float travelLevel=Mathf.Lerp(Floor(p)+pass,valleyFloor,1-Blend(9,region.WorldLayoutVersion>0?88:80,valley)) + (Noise(p,.0023f,74)-.5f)*2.8f;
            natural=Mathf.Lerp(natural,travelLevel,travelWeight);
            if(region.TerrainVersion>=4 && water<-10 && corridor>22 && valley>32){
                // Blend BEFORE the bank cut. The old roadbed, trackbed, bridges, waterline,
                // the starter post and its approach keep their exact elevations.
                float protect=Blend(22,164,corridor)*Blend(32,163,valley)*
                    Blend(72,215,Vector2.Distance(p,new Vector2(24,12)));
                if(protect>0)natural+=protect*WeatheredRelief(p,range);
            }
            if(region.Island!=null && sea>-140f)
                natural=Mathf.Lerp(SketchRegion.WaterLevel+Mathf.Max(0,-sea)*.065f,natural,Blend(7,140,-sea));
            if(region.Island!=null && region.Island.Districts)natural=region.Island.CityGrade(p,natural);
            // The final fine bank and bed are cut from actual seeded channels, under the transport bridges.
            if(water>=0)return SketchRegion.WaterLevel-.11f-Mathf.Min(region.TerrainVersion>=3?3.4f:1.75f,.30f*water);
            if(water> -10f)return Mathf.Lerp(SketchRegion.WaterLevel-.11f,natural,Blend(0,10,-water));
            return Mathf.Max(SketchRegion.WaterLevel+.22f,natural);
        }

        internal Vector4 BiomeWeights(Vector2 p,float forestField)
        {
            float h=HeightBeforeCut(p,out float mountain);
            float humidity=.49f+(Noise(p,.00086f,3)-.5f)*.62f+(Noise(p,.0039f,84)-.5f)*.26f;
            float thermal=.55f+(Noise(p,.00060f,59)-.5f)*.67f-h*.00135f;
            if(region.Island!=null){
                // The windward belt carries wetter woods and marshland; the lee lies in the rain shadow.
                float exposure=region.Island.Exposure(p);
                humidity=Mathf.Clamp01(humidity-.26f*exposure);
                thermal=Mathf.Clamp01(thermal+.19f*exposure);
            }
            float ash=(1-humidity)*thermal;
            // Each biome overlaps the other regimes: the thresholds only shape the relative weights.
            float woods=Blend(.29f,.72f,humidity+.29f*forestField)*(1.12f-.88f*Blend(112,252,h));
            float bog=Blend(.36f,.72f,humidity)*(1-Blend(21,83,h))*(.69f-.34f*forestField);
            float dry=Blend(.18f,.43f,ash)*(1-Blend(70,174,h))*.85f;
            float grass=.24f+.51f*Blend(30,170,h)+.25f*(1-mountain)*(1-Blend(.37f,.73f,humidity));
            return new Vector4(woods,bog,dry,grass)/Mathf.Max(.001f,woods+bog+dry+grass);
        }

        internal Color Soil(Vector2 p,float h,Vector4 weights)
        {
            Color spruce=new Color(.225f,.329f,.202f),mire=new Color(.32f,.351f,.175f),
                dust=new Color(.452f,.302f,.184f),meadow=new Color(.345f,.429f,.225f);
            Color soil=spruce*weights.x+mire*weights.y+dust*weights.z+meadow*weights.w;
            float bedrock=Blend(61,205,h)*( .61f+.39f*Noise(p,.015f,117));
            var shale=Color.Lerp(new Color(.435f,.437f,.386f),new Color(.551f,.538f,.499f),Noise(p,.012f,87));
            soil=Color.Lerp(soil,shale,bedrock);
            soil=Color.Lerp(soil,new Color(.578f,.576f,.537f),Blend(231,323,h)*.47f);
            if(region.WorldLayoutVersion>0)soil=Color.Lerp(soil,new Color(.748f,.760f,.758f),Blend(421,614,h)*(.66f+.23f*Noise(p,.018f,179)));
            if(region.TerrainVersion>=4){
                // Broad soil patches are coherent at walking and panorama scale.
                float mineral=Noise(p,.0041f,241), sod=Noise(p,.0121f,250);
                float low=1-Blend(100,270,h);
                Color loam=new Color(.344f,.284f,.209f),lichen=new Color(.397f,.411f,.296f);
                soil=Color.Lerp(soil,loam,low*Blend(.465f,.728f,mineral)*(.28f+.24f*weights.y));
                soil=Color.Lerp(soil,lichen,low*Blend(.52f,.73f,sod)*.36f);
                return soil*(.94f+.12f*sod);
            }
            float heath=Noise(p,.052f,245)*.64f+Noise(p,.016f,114)*.36f;
            soil=Color.Lerp(soil,new Color(.51f,.41f,.194f),Blend(.48f,.78f,heath)*.64f*(1-bedrock));
            float fleck=.84f+.27f*Noise(p,.096f,45)+.06f*heath;
            return soil*fleck;
        }
    }
}
namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        struct ReliefPad {public Vector2 Center; public float Height,Inner,Outer;}
        readonly Dictionary<Vector2Int,List<ReliefPad>> reliefPads=new Dictionary<Vector2Int,List<ReliefPad>>();
        void InitDetailedPads()
        {
            foreach(var site in Sites.Points){
                bool home=site.Place==SketchPlace.Base;
                if(!home && site.Kind==SiteKind.None && !SketchSites.IsCity(site.Place) && site.Place!=SketchPlace.Village)continue;
                AddPad(site.Cell,home,site.Kind!=SiteKind.None);
            }
            foreach(var extra in ResearchSites) AddPad(extra,false,true);
            if(WorldLayoutVersion>=4)InitPrototypePads();
            void AddPad(Vector2Int cell,bool home,bool facility)
            {
                var p=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                var pad=new ReliefPad{Center=p,Height=Mathf.Max(SketchRegion.WaterLevel+2.6f,Sketch.Surface(p,0,0)),
                    Inner=home?15:facility?14.5f:11,Outer=home?52:facility?67:44};
                int reach=Mathf.CeilToInt(pad.Outer/Size);
                for(int x=-reach;x<=reach;x++)for(int z=-reach;z<=reach;z++){
                    var k=cell+new Vector2Int(x,z);
                    if(!reliefPads.TryGetValue(k,out var l)){l=new List<ReliefPad>();reliefPads[k]=l;}l.Add(pad);
                }
            }
        }
        float DetailedHeight(Vector2 p,Vector2Int cell)
        {
            float y=Sketch.Surface(p,0,0);
            if(!reliefPads.TryGetValue(cell,out var pads) || Sketch.Water(p)>-8)return y;
            float best=0;
            ReliefPad match=default;
            foreach(var a in pads){
                var d=p-a.Center;
                float r=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y));
                float amount=1-Mathf.SmoothStep(0,1,(r-a.Inner)/(a.Outer-a.Inner));
                if(amount>best){best=amount;match=a;}
            }
            return Mathf.Lerp(y,match.Height,best);
        }
    }
}
