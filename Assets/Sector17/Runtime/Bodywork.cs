using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    [Serializable]
    internal struct BodyContact
    {
        public Vector3 point;
        public float force;
        public bool side,dent;
    }

    internal static class Bodywork
    {
        internal static void Add(IndustrialArt art,SketchDriveCar car,BodyContact hit)
        {
            if(car.Marks.Count>=16)return;
            car.Marks.Add(hit);
            var p=hit.point;
            var axis=hit.side?Vector3.right*Mathf.Sign(p.x):Vector3.forward*Mathf.Sign(p.z);
            var across=Vector3.Cross(Vector3.up,axis);
            if(hit.side){
                p.x=axis.x*(p.z>.55f?.917f:p.z<-.5f?(car.Style==1?.871f:.841f):.834f);
                p.z=Mathf.Clamp(p.z,-1.7f,1.66f);
                p.y=p.z>.55f?1.012f:Mathf.Clamp(p.y,.76f,.91f);
            }else{
                p.x=Mathf.Clamp(p.x,-.62f,.62f);
                p.z=axis.z>0?(Mathf.Abs(p.x)<.43f?2.076f:2.132f):car.Style==1?-2.02f:-2.075f;
                p.y=Mathf.Clamp(p.y,.77f,.94f);
            }
            if(hit.dent){
                var root=car.Seat.parent;
                for(int i=0;i<root.childCount;i++){
                    var t=root.GetChild(i);
                    if(!t.TryGetComponent<BoxCollider>(out _) || !t.TryGetComponent<MeshFilter>(out var filter))continue;
                    if(t.GetComponent<Renderer>().bounds.SqrDistance(car.transform.TransformPoint(p))>.36f)continue;
                    Dent(t,filter,p,axis,hit.force);
                }
            }
            var scratch=art.Paint("#ADABA0",.43f,0,Stock.Steel);
            var cut=art.Paint("#352F2B",.77f);
            float span=hit.dent?.09f:.15f+.095f*hit.force;
            for(int i=-1;i<=1;i++){
                Vector3 v=p+Vector3.up*(i*.013f)+axis*.004f;
                if(hit.dent)v-=axis*(.041f+.094f*hit.force);
                Vector3 d=across*span*(1-.23f*Mathf.Abs(i))+Vector3.up*(.009f+i*.006f);
                art.Pipe(car.transform,v-d,v+d,i==0?.015f:.007f,i==0?cut:scratch);
            }
        }

        // Subdivide each nearby cast panel once. All subsequent contacts edit only
        // this car's private mesh, never the shared vehicle template.
        static void Dent(Transform panel,MeshFilter filter,Vector3 centre,Vector3 axis,float force)
        {
            if(!panel.TryGetComponent<SketchCarDisposableMesh>(out var owner)){
                owner=panel.gameObject.AddComponent<SketchCarDisposableMesh>();
                owner.Resource=Grid(panel.localScale);
                filter.sharedMesh=owner.Resource;
            }
            var mesh=owner.Resource;
            var points=mesh.vertices;
            for(int i=0;i<points.Length;i++){
                var v=panel.localPosition+panel.localRotation*Vector3.Scale(points[i],panel.localScale);
                float r=(v-centre).magnitude;
                float dent=(1-Mathf.SmoothStep(0,1,r/.48f))*(.045f+.10f*force);
                var offset=Quaternion.Inverse(panel.localRotation)*(axis*dent);
                points[i]-=new Vector3(offset.x/panel.localScale.x,offset.y/panel.localScale.y,offset.z/panel.localScale.z);
            }
            mesh.vertices=points;mesh.RecalculateBounds();mesh.RecalculateNormals();
        }

        static Mesh Grid(Vector3 size)
        {
            var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
            void Face(Vector3 u,Vector3 v)
            {
                var n=Vector3.Cross(u,v);
                int cols=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(Vector3.Dot(u,size))*8));
                int rows=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(Vector3.Dot(v,size))*8));
                for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++){
                    float a=(float)x/cols,b=(float)y/rows;
                    int k=vertices.Count;
                    vertices.Add(n*.5f+u*(a-.5f)+v*(b-.5f));uv.Add(new Vector2(a,b));
                    if(x==0 || y==0)continue;
                    indices.Add(k-cols-2);indices.Add(k-cols-1);indices.Add(k);
                    indices.Add(k-cols-2);indices.Add(k);indices.Add(k-1);
                }
            }
            for(int s=-1;s<=1;s+=2){
                Face(Vector3.right*s,Vector3.up);Face(Vector3.up*s,Vector3.forward);Face(Vector3.forward*s,Vector3.right);
            }
            var mesh=new Mesh{name="Деформация кузова"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            return mesh;
        }
    }
}
