using UnityEngine;

namespace Sector17
{
    internal sealed partial class IslandPlan
    {
        internal bool Districts {get;private set;}
        internal readonly Vector2[] CityOut=new Vector2[4];
        readonly Vector2[] cityOrigins=new Vector2[4];
        readonly float[] cityLevels=new float[4];

        // Survey the uncut relief. Travel corridors can otherwise disguise a mountain pass
        // as a flat building site. The three obsolete city approaches are replaced in place.
        internal void PlanLowlandCities(SketchRelief relief)
        {
            for(int city=1;city<=3;city++){
                float best=float.PositiveInfinity;
                var old=CellCenter(Cells[city]);
                Vector2 gate=default;
                for(int pass=0;pass<3 && float.IsPositiveInfinity(best);pass++){
                    for(int k=0;k<256;k++){
                        float angle=Phase(41+city)+k*2.39996323f;
                        if(ReferenceLayout && city==1)angle=Mathf.Lerp(1.69f,3.00f,Mathf.Repeat(k*.618033989f+Roll(79213),1f));
                        float t=Roll(72000+city*1000+k);
                        float r=pass==0?.28f+.64f*t:pass==1?.84f+.27f*t:1.62f+.25f*t;
                        var candidate=Cell(At(angle,r));var p=CellCenter(candidate);
                        if((p-Massif).sqrMagnitude<1580*1580 || relief.Mountain(p)>.045f)continue;
                        var junction=Closest(p,Roads[0]);
                        float reach=Vector2.Distance(p,junction);
                        if(reach<432 || (pass==0 && reach>1640))continue;
                        if(Vector2.Distance(p,Closest(p,Rail))<445 || !ClearParcel(p,junction,city))continue;
                        if(!SurveyParcel(p,relief,out float level,out float span,pass==2))continue;
                        float cost=span*29+reach*.49f+Vector2.Distance(p,old)*.13f;
                        // Prefer a short dry feeder on the same side of the tracks.
                        if(r>.72f)cost+=330;
                        for(int j=1;j<12;j++)cost+=relief.Mountain(Vector2.Lerp(p,junction,j/12f))*115;
                        if(cost>=best)continue;
                        best=cost;Cells[city]=candidate;gate=junction;
                        cityOrigins[city]=p;cityLevels[city]=level;
                    }
                }
                if(float.IsPositiveInfinity(best)){
                    if(!BoundedLayout)throw new System.InvalidOperationException("No dry district site");
                    RehomeBoundedCity(city,old,relief);continue;
                }
                SetCityRoute(city,gate);
            }
            if(BoundedLayout)for(int city=1;city<=3;city++)
                if(!WorldBounds.Contains(cityOrigins[city],BoundedCityMargin))
                    RehomeBoundedCity(city,cityOrigins[city],relief);
            Districts=true;
        }

        // Parcel shading and generated lots reach 564 m, and a full tile and approach must fit as well.
        const float BoundedCityMargin=672;
        void SetCityRoute(int city,Vector2 gate){
            var axis=CityOut[city]=(gate-cityOrigins[city]).normalized;
            var end=cityOrigins[city]+axis*352;
            Roads[city+1]=Curve(Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(gate,end)/26)),
                t=>Vector2.Lerp(gate,end,t));
        }

        // Re-home only a city whose old generation does not fit the playable rectangle.
        // Keep the already surveyed City 2 and City 3 when only City 1 is off-sheet.
        // Use the nearest available dry mainland grid parcel. The actual street plan is then
        // derived from the new origin and route exactly as in V4, never clipped or teleported.
        void RehomeBoundedCity(int city,Vector2 previous,SketchRelief relief)
        {
            float best=float.PositiveInfinity,level=0;
            Vector2 chosen=default,junction=default;
            for(int stage=0;stage<3 && float.IsPositiveInfinity(best);stage++){
                int step=stage==0?4:stage==1?2:1;
                for(int z=WorldBounds.MinZ/48;z<WorldBounds.MaxZ/48;z+=step)
                for(int x=WorldBounds.MinX/48;x<WorldBounds.MaxX/48;x+=step){
                    var at=CellCenter(new Vector2Int(x,z));
                    if(!WorldBounds.Contains(at,BoundedCityMargin))continue;
                    float dist=Vector2.Distance(previous,at);
                    if(dist>=best)continue;
                    if(!MainlandDry(at,455) || (at-Closest(at,Rail)).sqrMagnitude<445*445)continue;
                    var gate=Closest(at,Roads[0]);
                    float reach=Vector2.Distance(at,gate);
                    if(reach<432)continue;
                    bool allowed=true;
                    for(int i=0;i<Cells.Length;i++){
                        if(i==city)continue;
                        var center=CellCenter(Cells[i]);bool town=i>=1&&i<=3;
                        float near=town?1300:680;
                        if(Vector2.Distance(at,center)<near ||
                           SegmentDistance(center,at,gate)<(town?500f:72f) ||
                           (at-Closest(at,Roads[i+1])).sqrMagnitude<423*423){
                            allowed=false;break;
                        }
                    }
                    if(!allowed)continue;
                    // Search natural valley plots first. A sufficiently clear highland plateau
                    // remains a viable fallback because the district already owns its grade pad.
                    float y,span;
                    if(!SurveyParcel(at,relief,out y,out span,stage>=1)){
                        if(stage<2)continue;
                        y=Mathf.Max(SketchRegion.WaterLevel+6,relief.Survey(at));
                        span=0;
                        if(relief.Mountain(at)>.2f)continue;
                        for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                            span=Mathf.Max(span,Mathf.Abs(relief.Survey(at+new Vector2(dx*290,dz*290))-y));
                    }
                    float score=dist+span*12+reach*.28f;
                    if(score>=best)continue;
                    chosen=at;junction=gate;level=y;best=score;
                }
            }
            if(float.IsPositiveInfinity(best))
                throw new System.InvalidOperationException("V5: no unoccupied dry inbounds district for city "+city);
            Cells[city]=Cell(chosen);cityOrigins[city]=chosen;cityLevels[city]=level;SetCityRoute(city,junction);
        }

        bool ClearParcel(Vector2 p,Vector2 junction,int city)
        {
            if(Vector2.Distance(p,Lake)<455+Mathf.Max(LakeRadii.x,LakeRadii.y))return false;
            foreach(var basin in Outlets)if(Vector2.Distance(p,basin.Center)<810)return false;
            foreach(var river in Rivers)if((p-Closest(p,river)).sqrMagnitude<470*470)return false;
            for(int j=0;j<Cells.Length;j++){
                if(j>=city && j<=3)continue;
                var other=CellCenter(Cells[j]);
                if(j>=1 && j<=3){
                    if(Vector2.Distance(p,other)<1300)return false;
                    var route=junction-p;
                    var q=p+route*Mathf.Clamp01(Vector2.Dot(other-p,route)/route.sqrMagnitude);
                    if(Vector2.Distance(q,other)<425)return false;
                }else if(Vector2.Distance(p,other)<565)return false;
                if((p-Closest(p,Roads[j+1])).sqrMagnitude<423*423)return false;
            }
            return true;
        }

        static bool SurveyParcel(Vector2 p,SketchRelief relief,out float level,out float span,bool outer)
        {
            float sum=0,lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            int samples=0;level=span=0;
            for(int z=-5;z<=5;z++)for(int x=-5;x<=5;x++){
                if(x*x+z*z>30)continue;
                var q=p+new Vector2(x*76,z*76);
                if(relief.Mountain(q)>.065f)return false;
                float y=relief.Survey(q);
                lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
                // Beyond the river sources and all ranges, rank the remaining dry plains
                // by relief even if the seed has continuous low, weathered folds.
                if(!outer && (hi-lo>26 || hi>42))return false;
                sum+=y;samples++;
            }
            level=Mathf.Max(SketchRegion.WaterLevel+6,sum/samples);
            span=hi-lo;
            return true;
        }

        internal Color UrbanGround(Vector2 p,Color soil)
        {
            for(int i=1;i<=3;i++){
                var d=p-cityOrigins[i];
                if(d.sqrMagnitude>372*372)continue;
                return Color.Lerp(soil,new Color(.266f,.278f,.233f),.86f*Mathf.SmoothStep(0,1,(373-d.magnitude)/92));
            }
            return soil;
        }

        internal float CityGrade(Vector2 p,float h)
        {
            for(int i=1;i<=3;i++){
                var d=p-cityOrigins[i];
                if(d.sqrMagnitude>425*425)continue;
                float y=cityLevels[i]+Vector2.Dot(d,CityOut[i])*.006f+.48f*Mathf.Sin(d.x*.014f+d.y*.009f);
                return Mathf.Lerp(y,h,Mathf.SmoothStep(0,1,(d.magnitude-327)/98));
            }
            return h;
        }
    }
}
