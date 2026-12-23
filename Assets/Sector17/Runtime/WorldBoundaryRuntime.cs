using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        /// <summary>V5 bounds apply only to exterior coordinates; earlier layouts are unchanged.</summary>
        internal bool AllowsExteriorPoint(Vector3 p,float margin=0) =>
            !WorldBounds.Enabled(WorldLayoutVersion)||WorldBounds.Contains(p,margin);

        internal bool AllowsExteriorCell(Vector2Int cell) =>
            !WorldBounds.Enabled(WorldLayoutVersion)||WorldBounds.ContainsCell(cell);
    }

    internal sealed partial class SectorGame
    {
        const string BoundaryMessage="Граница карты. Дальше проход закрыт.";
        // Allow the whole capsule (not just its centre), with a small skin allowance.
        float PlayerBoundaryMargin=>controller!=null?controller.radius+.12f:.5f;
        const float CarBoundaryMargin=2.65f;
        float nextBoundaryNotice;

        bool ExteriorAllows(Vector3 p,float margin=0)=>world==null||world.AllowsExteriorPoint(p,margin);
        bool PlayerBoundaryAllows(Vector3 p)=>Indoor||ExteriorAllows(p,PlayerBoundaryMargin);

        void BoundaryNotice()
        {
            if(Time.unscaledTime<nextBoundaryNotice)return;
            nextBoundaryNotice=Time.unscaledTime+2.5f;
            Notice(BoundaryMessage);
        }

        /// <summary>Shorten outward travel before the physical controller runs.
        /// Vertical motion and sliding parallel to the edge remain available. No positional warp.</summary>
        Vector3 LimitExteriorMotion(Vector3 from,Vector3 travel,float margin)
        {
            if(Indoor||world==null||!WorldBounds.Enabled(world.WorldLayoutVersion))return travel;
            var target=from+travel;
            if(WorldBounds.Contains(target,margin))return travel;
            var limited=travel;
            // Min/max against zero are deliberate: even a pose touching the edge
            // never gets moved backwards or pushed through a collider by the clamp.
            if(travel.x>0)limited.x=Mathf.Min(travel.x,Mathf.Max(0,WorldBounds.MaxX-margin-from.x));
            else if(travel.x<0)limited.x=Mathf.Max(travel.x,Mathf.Min(0,WorldBounds.MinX+margin-from.x));
            if(travel.z>0)limited.z=Mathf.Min(travel.z,Mathf.Max(0,WorldBounds.MaxZ-margin-from.z));
            else if(travel.z<0)limited.z=Mathf.Max(travel.z,Mathf.Min(0,WorldBounds.MinZ+margin-from.z));
            if(limited.x!=travel.x||limited.z!=travel.z)BoundaryNotice();
            return limited;
        }
    }
}
