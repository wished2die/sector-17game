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
                if(float.IsPositiveInfinity(best))throw new System.InvalidOperationException("No dry district site");
                var axis=CityOut[city]=(gate-cityOrigins[city]).normalized;
                var end=cityOrigins[city]+axis*352;
                Roads[city+1]=Curve(Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(gate,end)/26)),
                    t=>Vector2.Lerp(gate,end,t));
            }
            Districts=true;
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
