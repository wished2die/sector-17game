using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SketchRegion
    {
        // V12 extends the landscape. V11 remains the original rail-consist gate.
        internal const int CurrentLayout=12;
        // New-world plan only. The first and third entries refer to existing, functional sites.
        // 0 city, 1 depot, 2 SCP laboratories, 3 woodland reserve, 4 upland post.
        // Append dry connectors after grading the historical bridge approaches.
        // Never reorder the arterial roads or introduce a new track crossing.
        Vector2[][] JoinRuralRoads(Vector2[][] existing)
        {
            var result=new List<Vector2[]>(existing);
            var endpoints=new List<Vector2>();
            for(int probe=0;probe<192 && endpoints.Count<16;probe++){
                uint roll=WorldLayout.Hash(seed,probe,0,84210);
                int i=(int)(roll%(uint)existing.Length);
                var from=existing[i];
                if(from.Length<3)continue;
                int mid=1+(int)((roll>>10)%(uint)(from.Length-2));
                var a=from[mid];
                if(!Available(a))continue;
                var tangent=(from[mid+1]-from[mid-1]).normalized;
                float best=920;Vector2 b=default;
                for(int j=0;j<existing.Length;j++){
                    if(i==j||existing[j].Length<2)continue;
                    var q=IslandPlan.Closest(a,existing[j]);
                    float length=Vector2.Distance(a,q);
                    if(length<185 || length>=best || Mathf.Abs(Vector2.Dot(tangent,(q-a)/length))>.74f)continue;
                    if(!Available(q))continue;
                    best=length;b=q;
                }
                if(best>=920)continue;
                int count=Mathf.CeilToInt(best/6);
                var link=new Vector2[count+1];
                var bend=new Vector2(a.y-b.y,b.x-a.x)*(((roll&1)==0?1:-1)*.056f);
                bool clear=true;
                for(int k=0;k<=count;k++){
                    float t=k/(float)count;
                    var p=Vector2.Lerp(a,b,t)+bend*(4*t*(1-t));
                    Sample(p,out float water,out float road,out float rail);
                    if(water>-10||rail>-12||!WorldBounds.Contains(p,32)||
                        (Mathf.Min(k,count-k)>3 && road>-6)||!ClearOfSites(p)){
                        clear=false;break;
                    }
                    link[k]=p;
                }
                if(!clear)continue;
                endpoints.Add(a);endpoints.Add(b);
                Index(link,1,RoadHalfWidth(result.Count));
                result.Add(link);
            }
            return result.ToArray();

            bool Available(Vector2 p){
                foreach(var q in endpoints)if((p-q).sqrMagnitude<290*290)return false;
                return ClearOfSites(p);
            }
            bool ClearOfSites(Vector2 p){
                if((p-new Vector2(24,24)).sqrMagnitude<185*185)return false;
                for(int j=0;j<Island.Cells.Length;j++){
                    var c=Island.Cells[j];
                    var center=new Vector2(c.x+.5f,c.y+.5f)*WorldLayout.ChunkSize;
                    float buffer=j>=1&&j<=3?680:164;
                    if((p-center).sqrMagnitude<buffer*buffer)return false;
                }
                foreach(var q in Island.ReferenceSites)if((p-q).sqrMagnitude<176*176)return false;
                return true;
            }
        }

        internal Vector2 PrototypeAnchor(int index)=>Island.ReferenceSites[index];
        internal bool IsPrototypeRoad(int index)=>WorldLayoutVersion>=4 && index>=Island.Roads.Length && index<Island.Roads.Length+3;
    }

    internal sealed partial class IslandPlan
    {
        internal readonly bool ReferenceLayout;
        internal Vector2[] ReferenceSites {get;private set;}
        internal bool ReferenceReady=>ReferenceSites!=null;

        internal Vector2[][] PlanReferenceSites()
        {
            var sites=new Vector2[5];
            sites[0]=CellCenter(Cells[1]);sites[2]=CellCenter(Cells[7]);
            var network=new List<Vector2[]>(Roads);
            // Join the existing road network instead of drawing decorative lines over it.
            // X is east, Z is north. Small seed offsets vary the itinerary within each sector.
            var lab=sites[2]-Center;
            var depot=Center+new Vector2(Mathf.Min(-axes.x*.39f,lab.x-140),lab.y*.40f+170*(Roll(49030)-.5f));
            var wood=Center+new Vector2(axes.x*(.52f+.09f*Roll(49031)),axes.y*(.15f+.12f*Roll(49032)));
            var pass=Center+new Vector2(axes.x*(.43f+.09f*Roll(49033)),-axes.y*(.46f+.10f*Roll(49034)));
            Place(1,depot);Place(3,wood);Place(4,pass);
            ReferenceSites=sites;
            return network.ToArray();

            void Place(int id,Vector2 ideal)
            {
                float best=float.PositiveInfinity;Vector2[] bestRoute=null;Vector2 chosen=default;
                // The broad rescue search stays deterministic when a town, river or station occupies the ideal plot.
                for(int attempt=0;attempt<3 && bestRoute==null;attempt++){
                    int count=attempt==0?81:196;float reach=attempt==0?725:attempt==1?1480:2400;
                    for(int i=0;i<count;i++){
                        float a=i*2.39996323f+Phase(49200+id);
                        var candidate=CellCenter(Cell(ideal+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(reach*Mathf.Sqrt(i/(float)count))));
                        Consider(candidate);
                    }
                }

                // A V5 rescue survey stays inside the same finite plot lattice. Try the
                // intended district first, then any unclaimed dry parcel if its side is full.
                if(bestRoute==null && BoundedLayout){
                    for(int pass=0;pass<2 && bestRoute==null;pass++){
                        int step=pass==0?4:1;
                        for(int z=WorldBounds.MinZ/48;z<WorldBounds.MaxZ/48;z+=step)
                        for(int x=WorldBounds.MinX/48;x<WorldBounds.MaxX/48;x+=step)
                            Consider(CellCenter(new Vector2Int(x,z)),true,pass!=0);
                    }
                }

                // Outside the old footprint the V4 mainland is still playable and generated.
                // This covers exceptional seeds where every surveyed cell had existing infrastructure.
                if(bestRoute==null && !BoundedLayout){
                    var dir=(ideal-Center).normalized;
                    // Last sample is geometrically beyond *all* old basins, rivers, rails and parcels.
                    // This bounds the search and provides dry land even on extreme seeds.
                    float bound=Vector2.Distance(Center,Lake)+Mathf.Max(LakeRadii.x,LakeRadii.y);
                    foreach(var c in Cells)bound=Mathf.Max(bound,Vector2.Distance(Center,CellCenter(c))+720);
                    foreach(var basin in Outlets)bound=Mathf.Max(bound,Vector2.Distance(Center,basin.Center)+720);
                    foreach(var line in Rivers)foreach(var p in line)bound=Mathf.Max(bound,Vector2.Distance(Center,p)+140);
                    foreach(var p in Rail)bound=Mathf.Max(bound,Vector2.Distance(Center,p)+100);
                    foreach(var line in network)foreach(var p in line)bound=Mathf.Max(bound,Vector2.Distance(Center,p)+160);
                    for(int k=0;k<=48;k++){
                        chosen=CellCenter(Cell(ideal+dir*(2600+k*96)+new Vector2(-dir.y,dir.x)*(Mathf.Sin(k*.9f)*320)));
                        if(k==48)chosen=CellCenter(Cell(Center+dir*(bound+1400)));
                        bool reserved=false;
                        for(int j=0;j<Cells.Length;j++)if((CellCenter(Cells[j])-chosen).sqrMagnitude<700*700){reserved=true;break;}
                        if(reserved || Vector2.Distance(chosen,Lake)<130+Mathf.Max(LakeRadii.x,LakeRadii.y) || StandingWater(chosen)>-75 || Vector2.Distance(chosen,Closest(chosen,Rail))<95)continue;
                        float riverDistance=float.PositiveInfinity;
                        foreach(var river in Rivers)riverDistance=Mathf.Min(riverDistance,Vector2.Distance(chosen,Closest(chosen,river)));
                        if(riverDistance<100)continue;
                        var shoulder=chosen-Vector2.up*74;var gate=Closest(shoulder,Roads[0]);
                        bestRoute=new[]{gate,new Vector2(chosen.x+(gate.x>=chosen.x?90:-90),shoulder.y),shoulder,chosen-Vector2.up*20};break;
                    }
                }
                if(bestRoute==null)throw new System.InvalidOperationException("Reference survey failed outside the drainage envelope");
                sites[id]=chosen;
                // Subdivide long road spans so the existing crossing, grading and streaming indices remain local.
                var samples=new List<Vector2>{bestRoute[0]};
                for(int j=1;j<bestRoute.Length;j++){
                    var a=bestRoute[j-1];var b=bestRoute[j];
                    if((a-b).sqrMagnitude<.01f)continue;
                    int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/24));
                    for(int k=1;k<=n;k++)samples.Add(Vector2.Lerp(a,b,k/(float)n));
                }
                network.Add(samples.ToArray());
                void Consider(Vector2 candidate,bool rescue=false,bool anySide=false){
                        var rel=candidate-Center;
                        if(!anySide && (id==1 && rel.x>=-280 || id==3 && (rel.x<=280 || rel.y<=0) || id==4 && (rel.x<=280 || rel.y>=-280)))return;
                        if(BoundedLayout && !WorldBounds.Contains(candidate,384))return;
                        float initial=Vector2.Distance(ideal,candidate);
                        if(initial>=best)return;
                        if((rescue?!MainlandDry(candidate,75):WaterClearance(candidate)<75 || StandingWater(candidate)>-65) || (candidate-Closest(candidate,Rail)).sqrMagnitude<90*90)return;
                        bool free=true;
                        for(int j=0;j<Cells.Length;j++){
                            float avoid=j>=1&&j<=3?650:150;
                            if((candidate-CellCenter(Cells[j])).sqrMagnitude<avoid*avoid){free=false;break;}
                        }
                        if(!free || id>=3 && (candidate-sites[1]).sqrMagnitude<280*280 || id==4 && (candidate-sites[3]).sqrMagnitude<400*400)return;
                        var shoulder=candidate-Vector2.up*74;
                        float nearest=float.PositiveInfinity;Vector2 gate=default;
                        foreach(var road in network){
                            var hit=Closest(shoulder,road);float d=(hit-shoulder).sqrMagnitude;
                            if(d<nearest){nearest=d;gate=hit;}
                            if((candidate-Closest(candidate,road)).sqrMagnitude<53*53){free=false;break;}
                        }
                        if(!free)return;
                        var door=candidate-Vector2.up*20;
                        // When joining from the north, go past one side of the compound before
                        // turning into the southern entrance. The approach never cuts through a building.
                        Vector2[] path;
                        if(gate.y>shoulder.y && Mathf.Abs(gate.x-shoulder.x)<90){
                            float sign=gate.x>=shoulder.x?1:-1;
                            path=new[]{gate,new Vector2(shoulder.x+sign*90,gate.y),shoulder+Vector2.right*(sign*90),shoulder,door};
                        }else if(gate.y>candidate.y-25){
                            float sign=gate.x>=shoulder.x?1:-1;
                            path=new[]{gate,shoulder+Vector2.right*(sign*70),shoulder,door};
                        }else path=new[]{gate,shoulder,door};
                        if(BoundedLayout)foreach(var v in path)if(!WorldBounds.Contains(v,24))return;
                        float score=initial;
                        for(int s=1;s<path.Length;s++){
                            score+=.31f*Vector2.Distance(path[s-1],path[s]);
                            // New roads must go around, not through, established parcels.
                            for(int j=0;j<Cells.Length;j++){
                                var p=CellCenter(Cells[j]);float margin=j>=1&&j<=3?(Districts?370:110):32;
                                if(SegmentDistance(p,path[s-1],path[s])<margin){free=false;break;}
                            }
                            if(!free)break;
                        }
                        if(!free || score>=best)return;
                        chosen=candidate;best=score;bestRoute=path;
                }
            }
        }

        static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b){
            var v=b-a;return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude)));
        }
    }
}
