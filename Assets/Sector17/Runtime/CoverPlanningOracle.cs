using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // Tests execute the actual production SketchRegion constructor, Sample, station plan,
    // and exact Unity float/vector math. They are CPU-only and need no scene or renderer.
    internal static class CoverPlanningOracle
    {
        internal static bool IntersectsStationRect(SketchStop stop,Vector2 lo,Vector2 hi)=>
            !(hi.x<stop.Platform.x-64f || lo.x>stop.Platform.x+64f ||
              hi.y<stop.Platform.y-64f || lo.y>stop.Platform.y+64f);

        internal static ulong GrassHash(List<Fix14VegetationDraw.Plant> plants)
        {
            ulong hash=14695981039346656037UL;
            void Word(uint bits){unchecked{hash^=bits;hash*=1099511628211UL;}}
            void Float(float value)=>Word(unchecked((uint)BitConverter.SingleToInt32Bits(value)));
            void Text(string s){if(s!=null)foreach(char c in s)Word(c);Word(0xffffffffu);}
            foreach(var p in plants)
            {
                Text(p.Species);Text(p.Key);Float(p.Root.x);Float(p.Root.y);Float(p.Root.z);
                Float(p.Scale);Float(p.Yaw);Word(p.FarTree?1u:0u);
            }
            return hash;
        }
        static readonly int[] Seeds={731923,0,-1842311};
        static readonly int[] Layouts={12,12,12,2,11};
        internal static void Run()
        {
            const int size=WorldLayout.ChunkSize;
            long totalSamples=0,totalStation=0;
            for(int i=0;i<Layouts.Length;i++)
            {
                int seed=Seeds[i%Seeds.Length],layout=Layouts[i];
                var region=new SketchRegion(seed,4,1,layout,true);
                var stations=SketchSites.Stops(region);
                var rng=new System.Random(unchecked(seed^0x18adbc));
                long cert=0,probes=0,stationChecks=0,excluded=0;
                void VerifyCell(int cx,int cz)
                {
                    var lo=new Vector2(cx*size,cz*size);
                    var hi=lo+Vector2.one*size;
                    bool empty=region.EmptyCoverTransport(lo,hi);
                    if(empty)
                    {
                        if(layout<12)throw new InvalidOperationException("Legacy layout certified unexpectedly");
                        cert++;
                    }
                    // Inclusive corners, half-tile, quarter and random sub-metre positions.
                    // Route buckets may meet on exact 32m boundaries inside each 48m tile.
                    for(int j=0;j<16;j++)
                    {
                        float ux=j<9?(j%3)*.5f:(float)rng.NextDouble();
                        float uz=j<9?(j/3)*.5f:(float)rng.NextDouble();
                        var p=new Vector2(Mathf.Lerp(lo.x,hi.x,ux),Mathf.Lerp(lo.y,hi.y,uz));
                        if(empty)
                        {
                            region.Sample(p,out float w,out float r,out float t);
                            int sentinel=BitConverter.SingleToInt32Bits(-999f);
                            if(BitConverter.SingleToInt32Bits(w)!=sentinel ||
                               BitConverter.SingleToInt32Bits(r)!=sentinel ||
                               BitConverter.SingleToInt32Bits(t)!=sentinel)
                                throw new InvalidOperationException($"Sample certificate mismatch seed={seed} layout={layout} tile={cx},{cz} at={p}");
                            probes++;
                        }
                        foreach(var stop in stations)
                        {
                            stationChecks++;
                            if(!IntersectsStationRect(stop,lo,hi))
                            {
                                excluded++;
                                if((p-stop.Platform).sqrMagnitude<=62*62)
                                    throw new InvalidOperationException($"Station certificate mismatch seed={seed} layout={layout} tile={cx},{cz}");
                            }
                        }
                    }
                }
                // Complete bounded V12 rectangle includes all towns, rail, metro site parcels,
                // remote mountains, basins and all seams. Historic layouts must reject the fast path.
                if(layout>=12)
                {
                    for(int z=WorldBounds.MinZ/size;z<WorldBounds.MaxZ/size;z++)
                    for(int x=WorldBounds.MinX/size;x<WorldBounds.MaxX/size;x++)VerifyCell(x,z);
                    // Deliberately test the lake and all actual outlet centres beyond the map if present.
                    void Around(Vector2 p)
                    {
                        int x=Mathf.FloorToInt(p.x/size),z=Mathf.FloorToInt(p.y/size);
                        for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++)VerifyCell(x+dx,z+dz);
                    }
                    Around(region.Lake);
                    foreach(var outlet in region.Island.Outlets)Around(outlet.Center);
                    foreach(var stop in stations)Around(stop.Platform);
                    foreach(var cell in region.Island.Cells)Around(new Vector2(cell.x*size+24,cell.y*size+24));
                    Around(region.CentralMassif);
                    if(cert==0||probes==0)throw new InvalidOperationException("V12 no certificate coverage");
                }
                else for(int z=-8;z<=8;z++)for(int x=-8;x<=8;x++)VerifyCell(x,z);
                totalSamples+=probes;totalStation+=stationChecks;
                Debug.Log($"COVER_PLAN_PASS seed={seed} layout={layout} certified={cert} sampleBits={probes} stationPairs={stationChecks} excluded={excluded}");
            }
            Debug.Log($"COVER_PLAN_DONE sampleBits={totalSamples} stationPairs={totalStation}");
        }
    }
}
