using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyWildRelief()
        {
            var now=world.Sketch;
            var old=new SketchRegion(state.seed,3,state.bridgeStyleVersion,state.worldLayoutVersion);
            float maxWet=0,maxRoad=0,maxRail=0,maxSpawn=0,maxChange=0,maxColor=0;
            int samples=0,wet=0,road=0,rail=0,changed=0;
            void Paths(Vector2[][] paths,int type,ref float max,ref int count)
            {
                foreach(var line in paths)
                    for(int i=1;i<line.Length;i+=Mathf.Max(1,line.Length/16))
                    {
                        var p=(line[i]+line[i-1])*.5f;
                        now.Sample(p,out var w,out var r,out var j);
                        if((type==0?w:type==1?r:j)<0)continue;
                        max=Mathf.Max(max,Mathf.Abs(now.Surface(p,0,0)-old.Surface(p,0,0)));count++;
                    }
            }
            Paths(now.Rivers,0,ref maxWet,ref wet);
            Paths(now.Roads,1,ref maxRoad,ref road);
            Paths(now.Boundary,2,ref maxRail,ref rail);
            var baseP=FlatPoint(world.Base);
            for(int i=0;i<32;i++)
            {
                var off=new Vector2(Mathf.Sin(i*.62f),Mathf.Cos(i*.62f))*(i*1.9f);
                var p=baseP+off;maxSpawn=Mathf.Max(maxSpawn,Mathf.Abs(now.Surface(p,0,0)-old.Surface(p,0,0)));
            }
            Check(wet>5 && road>5 && rail>5 && maxWet<.025f && maxRoad<.025f && maxRail<.025f && maxSpawn<.025f,
                WildProof+"roads, rail heads, water beds and the spawn retain prior grades");
            int invalid=0;Vector2 firstInvalid=default;float bestView=-99999f;
            Vector2 vista=baseP,targetPos=now.CentralMassif;
            // Sample the actual drawing's footprint rather than infinite empty land outside the region.
            for(int z=3;z<=72;z+=2)for(int x=5;x<=96;x+=2)
            {
                var p=SketchRegion.FromPixel(x*10+2,z*10+.5f);
                now.Sample(p,out var w,out var r,out var j);
                if(w>-8||r>-12||j>-12)continue;
                float z0=old.Surface(p,0,0),z1=now.Surface(p,0,0),dz=Mathf.Abs(z1-z0);
                if(float.IsNaN(z1)||float.IsInfinity(z1)||float.IsNaN(z0)||float.IsInfinity(z0))
                {
                    if(invalid++==0)firstInvalid=p;
                    continue;
                }
                samples++;
                if(dz>8)changed++;
                if(dz>maxChange)maxChange=dz;
                var c=now.ReliefSoil(p,z1,now.BiomeWeights(p));var c0=old.ReliefSoil(p,z0,old.BiomeWeights(p));
                maxColor=Mathf.Max(maxColor,Mathf.Abs(c.r-c0.r)+Mathf.Abs(c.g-c0.g)+Mathf.Abs(c.b-c0.b));
                if(dz<6 || z1<24 || z1>235 || now.Forest(p)>.4f)continue;
                var direction=(now.CentralMassif-p).normalized;float range=Vector2.Distance(p,now.CentralMassif);
                if(range<450||range>1900)continue;
                float ahead=now.Surface(p+direction*75,0,0);
                float bestSide=Mathf.Abs(now.Surface(p+new Vector2(4,0),0,0)-z1)+Mathf.Abs(now.Surface(p+new Vector2(0,4),0,0)-z1);
                float quality=(z1-ahead)*1.3f-Mathf.Abs(range-820)*.03f-bestSide*2+Mathf.Min(dz,28)*.1f;
                if(quality>bestView){bestView=quality;vista=p;}
            }
            Debug.Log($"Sector 17 wilderness terrain telemetry: samples={samples}; invalid v3/v4={invalid}; first invalid={firstInvalid}; >8m={changed}; max relief change={maxChange:F1}m; tint={maxColor:F3}; legacy deviations: river={maxWet:F3}, road={maxRoad:F3}, rail={maxRail:F3}, spawn={maxSpawn:F3}");
            Check(invalid==0 && samples>150 && changed>=8 && maxChange>8 && maxColor>.012f,
                WildProof+"dry natural ground has measurably varied elevations and exposed-soil colour");
            var point=new Vector3(vista.x,world.Height(vista.x,vista.y),vista.y);
            TransportAt(point+Vector3.up*.12f);
            var hits=Physics.RaycastAll(point+Vector3.up*13,Vector3.down,23,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Check(Array.Exists(hits,h=>h.collider.GetComponent<BenchGround>() && Mathf.Abs(h.point.y-point.y)<1.2f),
                WildProof+"sampled hill is present in the actual streamed collision mesh");
            ViewV3Scene(vista,targetPos,.19f,-5);
            yield return null;
            yield return CaptureFrame("wilderness-landscape");
        }
    }
}