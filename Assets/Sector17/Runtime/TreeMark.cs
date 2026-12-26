using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // One piece of painted geometry for the current trunk. No overlay, trigger or target collider.
        GameObject markObject;
        Mesh markMesh;
        Vector3 markPoint,markNormal;
        float markHeight;
        int markStep;
        const float MarkRadius=.15f;
        const int MarkStrips=2,MarkSections=6,MarkRows=MarkSections+1;
        readonly Vector3[] markVertices=new Vector3[MarkStrips*MarkRows*2];
        readonly int[] markTriangles=new int[MarkStrips*MarkSections*12];
        readonly Vector3[] markNormals=new Vector3[MarkStrips*MarkRows*2];
        void ClearTreeMark()
        {
            if(markObject!=null && markObject.activeSelf) markObject.SetActive(false);
            aimedTree=null; markStep=0;
        }
        bool IsMarkedHit(FellableTree tree,RaycastHit hit) =>
            aimedTree==tree && markObject!=null && markObject.activeSelf &&
            (hit.point-markPoint).sqrMagnitude<=MarkRadius*MarkRadius && Vector3.Dot(hit.normal,markNormal)>.28f;
        void UpdateTreeMark()
        {
            if(HeldSupply!=Supplies.Hatchet || Indoor || Frozen){ClearTreeMark();return;}
            var tree=AimTree(out _);
            if(tree!=null && !tree.Felled)
            {
                if(tree!=aimedTree || markObject==null || !markObject.activeSelf ||
                   Vector3.Dot(markNormal,(eye.transform.position-markPoint).normalized)<.14f)
                    PlaceTreeMark(tree,false);
                return;
            }
            // Keep the patch while aiming beside a narrow trunk. It still obeys normal depth testing.
            if(aimedTree==null || aimedTree.Felled || !aimedTree.isActiveAndEnabled ||
               (eye.transform.position-markPoint).sqrMagnitude>9.6f ||
               Vector3.Dot((markPoint-eye.transform.position).normalized,eye.transform.forward)<.60f) ClearTreeMark();
        }
        bool PlaceTreeMark(FellableTree tree,bool advance)
        {
            int seq=advance?markStep+1:0;
            float y=advance?(markHeight<1.28f?1.64f:.96f):1.29f;
            float angle=(seq%2==1?-1:1)*(seq==0?0:26);
            Vector3 eyePos=eye.transform.position;
            for(int i=0;i<8;i++)
            {
                // In tight quarters choose another reachable face/height, not a random point on the far side.
                float h=i<3?y:i<6?Mathf.Lerp(y,1.30f,.44f):Mathf.Clamp(eyePos.y-tree.transform.position.y,.88f,1.74f);
                Vector3 axis=tree.Axis(h);
                Vector3 near=Vector3.ProjectOnPlane(eyePos-axis,Vector3.up).normalized;
                if(near.sqrMagnitude<.5f) continue;
                float turn=i%3==0?angle:i%3==1?-angle:0;
                Vector3 outward=Quaternion.AngleAxis(turn,Vector3.up)*near;
                if(!tree.Surface(h,outward,out var face))continue;
                Vector3 ray=face.point-eyePos;
                if(ray.magnitude>ChopReach+.001f ||
                   !Physics.Raycast(eyePos,ray.normalized,out var visible,ray.magnitude+.025f,TreeSight,QueryTriggerInteraction.Ignore) ||
                   visible.collider!=tree.Bark || (visible.point-face.point).sqrMagnitude>.0008f)continue;
                if(advance && (face.point-markPoint).sqrMagnitude<MarkRadius*MarkRadius*1.35f && i<7)continue;
                if(!DrawBarkCross(tree,h,outward,face)) continue;
                aimedTree=tree; markPoint=face.point; markNormal=face.normal; markHeight=h; markStep=seq;
                return true;
            }
            if(tree!=aimedTree)ClearTreeMark();
            return false;
        }
        bool DrawBarkCross(FellableTree tree,float h,Vector3 outward,RaycastHit face)
        {
            // Short strips wrap around the same nine-sided bark triangles used in the render mesh.
            const int strips=MarkStrips, sections=MarkSections, rows=MarkRows;
            var vertices=markVertices; var triangles=markTriangles;
            Vector3 middle=face.point;
            float radius=Mathf.Max(.065f,Vector3.ProjectOnPlane(middle-tree.Axis(h),Vector3.up).magnitude);
            for(int stroke=0;stroke<strips;stroke++)
            {
                float slope=stroke==0?1f:-.91f;
                for(int s=0;s<rows;s++)
                {
                    float t=(float)s/sections, along=Mathf.Lerp(-1,1,t);
                    float width=.022f*(1-.45f*Mathf.Abs(along))*(s==0?.62f:1f);
                    for(int e=0;e<2;e++)
                    {
                        float edge=(e==0?-1:1)*width;
                        float dx=slope*along*.091f+edge;
                        float dy=along*.118f-edge*slope+(stroke==0?0:.008f);
                        var dir=Quaternion.AngleAxis(Mathf.Rad2Deg*dx/radius,Vector3.up)*outward;
                        if(!tree.Surface(h+dy,dir,out var sample))return false;
                        vertices[stroke*rows*2+s*2+e]=sample.point+sample.normal*(stroke==0?.0048f:.0058f)-middle;
                    }
                    if(s==sections)continue;
                    int a=stroke*rows*2+s*2, k=(stroke*sections+s)*12;
                    triangles[k]=a;triangles[k+1]=a+1;triangles[k+2]=a+2;
                    triangles[k+3]=a+2;triangles[k+4]=a+1;triangles[k+5]=a+3;
                    triangles[k+6]=a+2;triangles[k+7]=a+1;triangles[k+8]=a;
                    triangles[k+9]=a+3;triangles[k+10]=a+1;triangles[k+11]=a+2;
                }
            }
            if(markObject==null)
            {
                markObject=new GameObject("Зарубка · киноварь"); markObject.transform.SetParent(transform,false);
                markObject.layer=2;
                markMesh=new Mesh{name="Краска на коре"}; markMesh.MarkDynamic();
                markObject.AddComponent<MeshFilter>().sharedMesh=markMesh;
                var rend=markObject.AddComponent<MeshRenderer>(); rend.sharedMaterial=art.Paint("#FF4727",.06f,.85f);
                rend.shadowCastingMode=ShadowCastingMode.Off; rend.receiveShadows=false;
            }
            markObject.transform.position=middle;
            markMesh.Clear(); markMesh.vertices=vertices; markMesh.triangles=triangles;
            var normals=markNormals; for(int i=0;i<normals.Length;i++)normals[i]=face.normal;
            markMesh.normals=normals; markMesh.RecalculateBounds();
            markObject.SetActive(true);return true;
        }
    }
}
