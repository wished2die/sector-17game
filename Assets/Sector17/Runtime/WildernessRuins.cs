using System;
using UnityEngine;

namespace Sector17
{
    internal enum WildernessKind { Firepit, Cottage, Farmstead, Shelter, Substation }

    internal struct WildernessSite
    {
        internal Vector2 Center;
        internal float Radius,Yaw;
        internal uint Style;
        internal WildernessKind Kind;
    }

    // Chunk lifetime owns these two unique meshes. No individual prop renderers or update callbacks.
    internal sealed class WildernessRuinMarker : MonoBehaviour
    {
        internal WildernessSite Site;
        internal Mesh Visual, Collision;
        // Test-only descriptor snapshot; null in normal play.
        internal System.Collections.Generic.List<WildernessRoofSpan> RoofProof;
        internal System.Collections.Generic.List<WildernessMasonrySpan> MasonryProof;
        void OnDestroy() { if(Visual!=null) Destroy(Visual); if(Collision!=null) Destroy(Collision); }
    }

    internal sealed partial class ZoneWorld
    {
        bool campPlanned,campAvailable;
        Vector2Int campCell;
        WildernessSite starterCamp;

        // A seed-jittered 144 metre grid limits clustering, while failed placements leave pristine
        // wilderness. Keys and all art rolls are independent of tree, pickup and road streams.
        static int RuralDistrict(int c)=>c>=0?c/3:(c+1)/3-1;
        static float RuralRoll(uint n)=> (n & 0x00ffffffu)/16777216f;

        internal bool TryWildernessRuin(Vector2Int cell,out WildernessSite site)
        {
            site=default;
            if(TerrainVersion<4 || cell==Vector2Int.zero || (WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.ContainsCell(cell)))return false;
            if(Mathf.Abs(cell.x)<=3 && Mathf.Abs(cell.y)<=3){
                // A survey can cache the camp before the new-world sidings finish planning.
                if(campAvailable&&RailRoadsideReserved(starterCamp.Center,starterCamp.Radius+5f))campPlanned=campAvailable=false;
                PlanStarterCamp();if(campAvailable && cell==campCell){site=starterCamp;return true;}
            }
            int dx=RuralDistrict(cell.x),dz=RuralDistrict(cell.y);
            uint anchor=WorldLayout.Hash(seed,dx,dz,43071);
            if(cell.x!=3*dx+(int)(anchor%3) || cell.y!=3*dz+(int)((anchor>>12)%3)) return false;
            uint h=WorldLayout.Hash(seed,cell.x,cell.y,43072);
            int k=(int)(h%100);
            var kind=k<29?WildernessKind.Firepit : k<57?WildernessKind.Cottage : k<73?WildernessKind.Farmstead : k<87?WildernessKind.Shelter : WildernessKind.Substation;
            return TryRuralPlot(cell,kind,out site);
        }

        void PlanStarterCamp()
        {
            if(campPlanned)return;
            campPlanned=true;
            uint start=WorldLayout.Hash(seed,0,0,43074);
            // Spawn is in tile 0/0 facing north. Prefer the pasture on the left or right, never the post.
            for(int ring=1;ring<=3;ring++){
                int edge=ring*8;int offset=(int)(start%(uint)(ring*2+1));
                for(int i=0;i<edge;i++){
                    int t=(i+offset)%edge,k=ring*2;
                    var c=t<k?new Vector2Int(t-ring,ring): t<2*k?new Vector2Int(ring,3*ring-t):
                        t<3*k?new Vector2Int(5*ring-t,-ring):new Vector2Int(-ring,t-7*ring);
                    if(!TryRuralPlot(c,WildernessKind.Firepit,out var s)) continue;
                    campCell=c; starterCamp=s;campAvailable=true;return;
                }
            }
        }

        bool TryRuralPlot(Vector2Int cell,WildernessKind kind,out WildernessSite site)
        {
            site=default;
            if(Sites.Parcel(cell)>=0 || SketchSite(cell.x,cell.y)!=SiteKind.None)return false;
            float radius=kind==WildernessKind.Firepit?3.9f:kind==WildernessKind.Farmstead?9.8f:kind==WildernessKind.Cottage?7.2f:kind==WildernessKind.Shelter?5.5f:6.7f;
            for(int probe=0;probe<4;probe++){
                uint ax=WorldLayout.Hash(seed,cell.x,cell.y,43111+probe*3), az=WorldLayout.Hash(seed,cell.x,cell.y,43112+probe*3);
                var center=new Vector2((cell.x+.5f)*Size+(RuralRoll(ax)-.5f)*23,(cell.y+.5f)*Size+(RuralRoll(az)-.5f)*23);
                // A v2 estate can flatten a formerly unsuitable rural site. Do not populate its paved lot.
                if(WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.Contains(center,radius+2f))continue;
                // Match TestOutpostParcel's 12 m verge plus its 1 m clearance.
                // Grading can make a previously unsuitable ruin plot buildable.
                if(ReservedByLargeOutpost(center,radius+13f)||RailRoadsideReserved(center,radius+5f))continue;
                Sketch.Sample(center,out float water,out float road,out float rail);
                if(water>-(radius+4)||road>-(radius+10)||rail>-(radius+5)||SketchOccupied(center)||
                    SketchUrbanObstacle(center,radius+1.6f)||(MetroAvailable&&MetroEntranceReserved(center,radius+1.6f)))continue;
                float high=Ground(center.x,center.y),low=high;
                if(high<SketchRegion.WaterLevel+.40f)continue;
                bool clear=true;
                for(int j=0;j<8;j++){
                    float a=j*Mathf.PI*.25f;
                    var q=center+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius;
                    float g=Ground(q.x,q.y);
                    Sketch.Sample(q,out float w,out float r,out float railEdge);
                    if(g<SketchRegion.WaterLevel+.35f||w> -2||r> -8||railEdge> -3||SketchOccupied(q)){clear=false;break;}
                    high=Mathf.Max(high,g);low=Mathf.Min(low,g);
                }
                float tolerance=kind==WildernessKind.Firepit?1.06f:radius*.20f;
                if(!clear||high-low>tolerance) continue;
                uint st=WorldLayout.Hash(seed,cell.x,cell.y,43204+(int)kind);
                site=new WildernessSite {Center=center,Kind=kind,Yaw=360f*RuralRoll(WorldLayout.Hash(seed,cell.x,cell.y,43150)),Radius=radius,Style=st};
                return true;
            }
            return false;
        }

        internal bool TryNearestWildernessRuin(Vector3 origin,WildernessKind kind,out WildernessSite site,int maxRings=12)
        {
            site=default;
            if(TerrainVersion<4)return false;
            float best=float.PositiveInfinity;var center=Coordinate(origin);var p=new Vector2(origin.x,origin.z);
            for(int ring=0;ring<=Mathf.Clamp(maxRings,0,48);ring++){
                for(int z=-ring;z<=ring;z++)for(int x=-ring;x<=ring;x++){
                    if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                    var c=center+new Vector2Int(x,z);
                    if(!TryWildernessRuin(c,out var s)||s.Kind!=kind)continue;
                    float d=(s.Center-p).sqrMagnitude;if(d<best){best=d;site=s;}
                }
                // Outside the scanned square every point in another chunk is at least ring*Size away.
                if(best<=ring*ring*Size*Size)return true;
            }
            return !float.IsPositiveInfinity(best);
        }

        bool LoadedWildernessReserved(Vector2 p,float margin)
        {
            if(TerrainVersion<4)return false;
            var cell=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            if(!chunks.TryGetValue(cell,out var chunk)||!chunk.Wilderness.HasValue)return false;
            var s=chunk.Wilderness.Value;
            float reach=s.Radius+margin;return (p-s.Center).sqrMagnitude<reach*reach;
        }

        internal WildernessRuinMarker WildernessRoofAuditReference(WildernessRuinMarker actual,Transform fixture)
        {
            if(!SaveDisk.TestMode||!actual||!fixture||actual.Site.Kind!=WildernessKind.Shelter)return null;
            var s=actual.Site;var pos=new Vector3(s.Center.x,Ground(s.Center.x,s.Center.y),s.Center.y);
            var rot=Quaternion.Euler(0,s.Yaw,0);
            var g=IndustrialArt.Group(fixture,WildernessArt.Title(s.Kind),Vector3.zero);
            g.position=pos+Vector3.up*160;g.rotation=rot;
            float Floor(float x,float z){var q=rot*new Vector3(x,0,z);return Ground(pos.x+q.x,pos.z+q.z)-pos.y;}
            var mark=g.gameObject.AddComponent<WildernessRuinMarker>();mark.Site=s;
            WildernessArt.Build(mark,art.Soil,Floor,true);return mark;
        }

        internal WildernessRuinMarker WildernessMasonryAuditReference(WildernessRuinMarker actual,Transform fixture)
        {
            if(!SaveDisk.TestMode||!actual||!fixture||
                (actual.Site.Kind!=WildernessKind.Cottage&&actual.Site.Kind!=WildernessKind.Farmstead))return null;
            var s=actual.Site;var pos=new Vector3(s.Center.x,Ground(s.Center.x,s.Center.y),s.Center.y);
            var rot=actual.transform.localRotation; // exact stored production rotation used by the original floor sampler
            var g=IndustrialArt.Group(fixture,WildernessArt.Title(s.Kind),Vector3.zero);
            g.position=pos+Vector3.up*160;g.rotation=rot;
            float Floor(float x,float z){var q=rot*new Vector3(x,0,z);return Ground(pos.x+q.x,pos.z+q.z)-pos.y;}
            var mark=g.gameObject.AddComponent<WildernessRuinMarker>();mark.Site=s;
            WildernessArt.Build(mark,art.Soil,Floor,false,true);return mark;
        }

        void BuildWildernessRuin(Transform holder,Vector2Int cell,Vector3 origin)
        {
            if(!TryWildernessRuin(cell,out var s))return;
            var pos=new Vector3(s.Center.x,Ground(s.Center.x,s.Center.y),s.Center.y);
            var g=IndustrialArt.Group(holder,WildernessArt.Title(s.Kind),pos-origin);
            g.localRotation=Quaternion.Euler(0,s.Yaw,0);
            float Floor(float x,float z){
                var q=g.localRotation*new Vector3(x,0,z);
                return Ground(pos.x+q.x,pos.z+q.z)-pos.y;
            }
            var marker=g.gameObject.AddComponent<WildernessRuinMarker>();marker.Site=s;
            if(s.Kind==WildernessKind.Firepit)BuildNaturalHearth(g,cell,s);
            else WildernessArt.Build(marker,art.Soil,Floor);
            chunks[cell].Wilderness=s;
        }
    }
}