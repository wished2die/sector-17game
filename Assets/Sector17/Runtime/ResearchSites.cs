using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        readonly HashSet<Vector2Int> researchCells=new HashSet<Vector2Int>();
        internal readonly List<Vector2Int> ResearchSites=new List<Vector2Int>();

        bool ResearchParcel(Vector2Int cell)=>(IsSketch?SketchSite(cell.x,cell.y):WorldLayout.Site(seed,cell.x,cell.y))==SiteKind.Laboratory;
        // The last metres of the approach start in the neighbouring streaming cell.
        // Reserve them for both close scenery and far tree silhouettes.
        bool ResearchApproach(Vector2Int cell,float x,float z)=>
            z>8 && Mathf.Abs(x-24)<13 && ResearchParcel(cell+Vector2Int.up);

        // Keep the original numbered sites and save keys. Use dry, unclaimed parcels along the approach.
        void PlanResearchSites()
        {
            var end=Sites.CellFor(SiteKind.Laboratory);
            int steps=Mathf.Clamp(Mathf.CeilToInt(end.magnitude*Size/680f),2,16);
            for(int n=1;n<steps;n++)
            {
                var ideal=Vector2Int.RoundToInt((Vector2)end*((float)n/steps));
                float best=float.MaxValue;
                Vector2Int selected=default;
                for(int dz=-6;dz<=6;dz++)for(int dx=-6;dx<=6;dx++)
                {
                    var c=ideal+new Vector2Int(dx,dz);
                    if(c.sqrMagnitude<36 || (c-end).sqrMagnitude<36 || Sites.Parcel(c)>=0)continue;
                    if(ResearchSites.Exists(other=>(c-other).sqrMagnitude<49))continue;
                    var p=new Vector2(c.x+.5f,c.y+.5f)*Size;
                    Sketch.Sample(p,out float water,out float road,out float rail);
                    if(road>-20 || rail>-36 || water>-40 || Sketch.Mountain(p)>.55f)continue;
                    if(SketchOccupied(p) || (TerrainVersion>=3 && SketchUrbanObstacle(p,14)))continue;
                    float score=dx*dx+dz*dz+.045f*Mathf.Abs(road+44);
                    if(score>=best)continue;
                    selected=c;best=score;
                }
                if(best==float.MaxValue)continue;
                researchCells.Add(selected);
                ResearchSites.Add(selected);
            }
        }

        // Keep B1 and the surface parcel fixed. The B2 roof is 3.35 m
        // below this datum, clear of the tunnel slabs and shaft footings.
        readonly Dictionary<Vector2Int,float> lowerResearchLevels=new Dictionary<Vector2Int,float>();
        internal Vector3 ResearchLowerDatum(Vector3 parcel)
        {
            if(WorldLayoutVersion<RailConsistGeometry.Layout || Metro==null)return parcel;
            var cell=Coordinate(parcel);
            if(!lowerResearchLevels.TryGetValue(cell,out float lowest))
            {
                lowest=parcel.y;
                // Campus and service rooms occupy x ±63, z -35..156.
                // Include the complete span and room for the rotated station halls.
                var nodes=Metro.Nodes;
                for(int i=1;i<nodes.Length;i++)
                {
                    var a=nodes[i-1];var b=nodes[i];
                    if(Mathf.Max(a.x,b.x)<parcel.x-68 || Mathf.Min(a.x,b.x)>parcel.x+68 ||
                       Mathf.Max(a.z,b.z)<parcel.z-40 || Mathf.Min(a.z,b.z)>parcel.z+161)continue;
                    lowest=Mathf.Min(lowest,Mathf.Min(a.y,b.y));
                }
                foreach(int stop in Metro.Stops)
                {
                    var rail=MetroRailCentre(stop);
                    if(Mathf.Abs(rail.x-parcel.x)<=125 && rail.z>=parcel.z-97 && rail.z<=parcel.z+218)
                        lowest=Mathf.Min(lowest,rail.y);
                }
                lowerResearchLevels[cell]=lowest;
            }
            parcel.y=lowest;
            return parcel;
        }

        void BuildResearchBunker(Transform site,string key,Vector2Int cell)
        {
            var lab=site.gameObject.AddComponent<ResearchBlock>();
            lab.Build(game,art,key,ResearchSites.IndexOf(cell)+2);
        }
    }

    internal sealed partial class IndustrialArt
    {
        internal void FoundationMark(Transform parent,Vector3 center,float radius,Material material)
        {
            Vector3 At(float n,float scale)=>center+new Vector3(Mathf.Sin(n*Mathf.PI/12),Mathf.Cos(n*Mathf.PI/12),0)*radius*scale;
            for(int i=0;i<24;i++) Pipe(parent,At(i,1),At(i+1,1),radius*.105f,material);
            for(int i=0;i<24;i+=8)
            {
                Pipe(parent,At(i,1.17f),At(i,.32f),radius*.115f,material);
                foreach(int s in new[]{-1,1})Pipe(parent,At(i,.29f),At(i+s,.56f),radius*.106f,material);
            }
        }
    }
}
