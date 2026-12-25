using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal bool AuthoredRailRequested=>state!=null&&state.worldLayoutVersion>=RailConsistGeometry.Layout;
        bool MetroAuthoredRouteFits()
        {
            if(!AuthoredRailRequested||world?.Metro==null)return false;
            var line=world.Metro;var stops=line.Stops;
            if(stops.Length<2||!line.V11GeometryValid||line.Length<1f)return false;
            if(line.V11AuthoredClearance.HasValue)return line.V11AuthoredClearance.Value;
            // Immutable actual 3D ring. Adjacent shortest-ticket routes can omit
            // a long ring leg, so traverse the full chainage in one direction.
            // One metre test spacing is stricter than the existing 3m diagnostic.
            line.V11AuthoredClearance=false;
            int from=stops[0];
            for(float s=0;s<line.Length;s+=1f)
            {
                Vector3 a=line.Point3(from,s-6.25f,1),b=line.Point3(from,s+6.25f,1);
                var centre=(a+b)*.5f;var along=(b-a).normalized;
                if(along.sqrMagnitude<.9f)return false;
                for(int e=-1;e<=1;e++){
                    float z=e*9.86f;Vector3 path=line.Point3(from,s+z,1),body=centre+along*z;
                    float horizontal=Vector3.ProjectOnPlane(path-body,Vector3.up).magnitude,vertical=Mathf.Abs(path.y-body.y);
                    if(horizontal>.67f||vertical>.13f){Debug.LogWarning($"Rail stock clearance rejected full metro ring arc={s:F2}, end={e}: horizontal={horizontal:F3}m vertical={vertical:F3}m");return false;}
                }
            }
            line.V11AuthoredClearance=true;
            return true;
        }
        AuthoredRailVisual activeMetroArt;
    }
}
