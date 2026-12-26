using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Cache actual underside points once per existing mesh. Every rock reuses
        // imported geometry; the fit creates no mesh, material or random state.
        readonly Dictionary<Mesh,Vector3[]> slopeRockUndersides=new();
        Vector3[] RockUnderside(Mesh mesh)
        {
            if(slopeRockUndersides.TryGetValue(mesh,out var points))return points;
            var bounds=mesh.bounds;
            float limit=bounds.min.y+.26f*bounds.size.y;
            var unique=new HashSet<Vector3>();
            var ordered=new List<Vector3>();
            foreach(var p in mesh.vertices)
                if(p.y<=limit&&unique.Add(p))ordered.Add(p);
            points=ordered.ToArray();
            slopeRockUndersides[mesh]=points;
            return points;
        }

        // Called for the five rare, static slope rocks only, after their existing
        // LODs are attached. Ground is the exact chunk collision-triangle height,
        // not smooth Height(), a physics ray against unrelated props, or a guessed pivot.
        void SeatSlopeRock(GameObject rock,Vector3 origin,uint bits)
        {
            var t=rock.transform;
            var oldPosition=t.localPosition;
            var scale=t.localScale;
            float x=origin.x+oldPosition.x,z=origin.z+oldPosition.z;
            float r=Mathf.Clamp(.35f*Mathf.Max(scale.x,scale.z),.35f,.9f);
            float dx=(Ground(x+r,z)-Ground(x-r,z))/(2*r);
            float dz=(Ground(x,z+r)-Ground(x,z-r))/(2*r);
            var normal=new Vector3(-dx,1,-dz).normalized;
            t.localRotation=Quaternion.FromToRotation(Vector3.up,normal)*
                Quaternion.AngleAxis(bits%360,Vector3.up);
            t.localPosition=new Vector3(oldPosition.x,0,oldPosition.z);

            // Compute contact from the actual lower vertices of each visual LOD.
            // Using the smallest of their contact heights guarantees that no LOD
            // rises off the surface when a slightly different bottom silhouette is drawn.
            float seat=float.PositiveInfinity;
            foreach(var filter in rock.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                if(!mesh)continue;
                var toTile=t.parent.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var renderer=filter.GetComponent<Renderer>();
                if(renderer){renderer.receiveShadows=true;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;}
                if(!mesh.isReadable){
                    // Imported LOD without CPU vertex access. Use an inset support
                    // point on its own local axis, never the rotated world AABB.
                    var box=mesh.bounds;
                    var foot=toTile.MultiplyPoint3x4(box.center-Vector3.up*(box.extents.y*.74f));
                    seat=Mathf.Min(seat,Ground(origin.x+foot.x,origin.z+foot.z)-foot.y);
                    continue;
                }
                float contact=float.NegativeInfinity,second=contact,third=contact;
                foreach(var local in RockUnderside(mesh))
                {
                    var p=toTile.MultiplyPoint3x4(local);
                    float h=Ground(origin.x+p.x,origin.z+p.z)-p.y;
                    if(h>contact){third=second;second=contact;contact=h;}
                    else if(h>second){third=second;second=h;}
                    else if(h>third)third=h;
                }
                // A single tip on a triangle edge can leave a visible gap under the rest.
                if(!float.IsInfinity(third))contact=Mathf.Max(third,contact-.24f*scale.y);
                if(!float.IsInfinity(contact))seat=Mathf.Min(seat,contact);
            }
            if(float.IsInfinity(seat)||float.IsNaN(seat)){
                t.localPosition=new Vector3(oldPosition.x,Ground(x,z)-.1f*scale.y,oldPosition.z);
                return;
            }
            // A small fixed fraction of thickness seats the base across seams;
            // it is tied to geometry, not an arbitrary randomized height or terrain edit.
            float embed=.08f*scale.y;
            t.localPosition=new Vector3(oldPosition.x,seat-embed,oldPosition.z);
        }
    }
}