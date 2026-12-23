using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    // A runtime marker for the actual streamed generation path, not an independent scene.
    internal sealed class RadtownWorldMarker : MonoBehaviour
    {
        internal string StableKey;
        internal bool HasStairView;
        internal Vector3 StairFeet, StairLook;
    }

    internal sealed partial class ZoneWorld
    {
        readonly Dictionary<Vector2Int,SketchPoint> radtownProposals = new Dictionary<Vector2Int,SketchPoint>();
        readonly Dictionary<Vector2Int,RadtownAnnexPlan> radtownPlans = new Dictionary<Vector2Int,RadtownAnnexPlan>();
        bool radtownIndexed;

        void PrepareRadtownProposals()
        {
            if(radtownIndexed || UrbanStyleVersion<4 || !IsSketch)return;
            radtownIndexed=true;
            // Accept at most one actual annex per site, not one per survey cell. Resolve each
            // deterministic candidate list in order, never by renderer/asset load order.
            foreach(var site in Sites.Points){
                int examined=0;bool accepted=false;
                foreach(var cell in RadtownComplexGenerator.AnnexCandidates(site,seed,Sites.Points)){
                    examined++;
                    if(Sites.Parcel(cell)>=0 || radtownPlans.ContainsKey(cell))continue;
                    if(!SurveyRadtownAnnex(cell,site,out var chosen))continue;
                    radtownProposals.Add(cell,site);radtownPlans.Add(cell,chosen);accepted=true;
                    if(Debug.isDebugBuild || Application.isBatchMode)Debug.Log("Radtown survey: "+site.Name+" -> "+chosen.Kind+" in "+cell+" after "+examined+" candidates");
                    break;
                }
                if(!accepted && examined>0 && (Debug.isDebugBuild || Application.isBatchMode))Debug.Log("Radtown survey: "+site.Name+" no safe parcel among "+examined);
            }
        }
        bool FindRadtownAnnex(Vector2Int cell,out RadtownAnnexPlan plan)
        {
            plan=default;if(UrbanStyleVersion<4 || !IsSketch)return false;
            PrepareRadtownProposals();return radtownPlans.TryGetValue(cell,out plan);
        }
        bool SurveyRadtownAnnex(Vector2Int cell,SketchPoint site,out RadtownAnnexPlan plan)
        {
            plan=default;
            if(ResearchParcel(cell) || ResearchParcel(cell+Vector2Int.up) || TryWildernessRuin(cell,out _))return false;
            Vector2 origin=new Vector2(cell.x*Size,cell.y*Size);
            bool Allowed(Vector2 local)
            {
                var p=origin+local;
                Sketch.Sample(p,out float water,out float road,out float rail);
                return water < -2.5f && road < -2.25f && rail < -3.2f &&
                    !SketchOccupied(p) && !SketchUrbanObstacle(p,1.8f) &&
                    !FactionGroundReserved(p.x,p.y,2) && !RoadWreckReserved(p,1.5f) &&
                    (!MetroAvailable || !MetroEntranceReserved(p,2));
            }
            float GroundAt(Vector2 p)=>Height(origin.x+p.x,origin.y+p.y);
            return RadtownComplexGenerator.TryPlanAnnex(site,cell,seed,Allowed,GroundAt,out plan);
        }

        bool RadtownReserved(Vector2 p,float margin)
        {
            if(UrbanStyleVersion<4)return false;
            var cell=SketchUrbanPlan.Cell(p);
            return FindRadtownAnnex(cell,out var plan) && plan.Contains(p-new Vector2(cell.x*Size,cell.y*Size),margin);
        }

        internal int RadtownThemeCount {
            get { PrepareRadtownProposals();var kinds=new HashSet<RadtownComplexKind>();foreach(var plan in radtownPlans.Values)kinds.Add(plan.Kind);return kinds.Count; }
        }

        void BuildRadtownAnnex(Transform holder,Vector2Int cell,Vector3 origin)
        {
            if(!FindRadtownAnnex(cell,out var plan))return;
            float LocalGround(Vector2 v)=>Height(origin.x+v.x,origin.z+v.y)-origin.y;
            // Inventory and network interactions are spawned by the existing game service.
            var result=RadtownComplexGenerator.BuildPlannedAnnex(holder,plan,LocalGround,
                (parent,pos,key,salt)=>game.PlaceHouseCrate(parent,pos,key,salt));
            if(result!=null && result.Root){
                var marker=result.Root.gameObject.AddComponent<RadtownWorldMarker>();
                marker.StableKey=plan.Key;
                // Expose an actual stair route for targeted navigation/visual inspection;
                // no mockup geometry or extra scene cameras are created at runtime.
                foreach(var b in result.Buildings){
                    if(b.FloorCount<2 || !b.Root || b.StairRoute.Count<4)continue;
                    var first=b.StairRoute[0];var turn=b.StairRoute[3];
                    marker.StairFeet=b.Root.TransformPoint(first+Vector3.up*.035f);
                    marker.StairLook=b.Root.TransformPoint(turn+Vector3.up*1.12f);
                    marker.HasStairView=true;break;
                }
            }
        }

        void AddRadtownAnnexDestinations(RtCatalog catalog)
        {
            if(UrbanStyleVersion<4)return;
            PrepareRadtownProposals();
            foreach(var pair in radtownProposals)
            {
                if(!FindRadtownAnnex(pair.Key,out var plan))continue;
                var origin=new Vector2(pair.Key.x*Size,pair.Key.y*Size);
                var p=origin+plan.Center;var gate=origin+plan.Gate;
                string label=RadtownComplexGenerator.Label(plan.Kind)+" · "+pair.Value.Name;
                catalog.Add("rt_annex_"+CellId(pair.Key),label+" ["+pair.Key.x+", "+pair.Key.y+"]",
                    new Vector3(p.x,plan.BaseY,p.y),new Vector3(gate.x,Height(gate.x,gate.y),gate.y),label);
            }
        }
    }
}
