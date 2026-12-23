using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One owner per combined patch mesh. Resource meshes/materials are shared and
    // are never destroyed when the existing streamed tile unloads.
    internal sealed class S17GroundSurveyLease : MonoBehaviour
    {
        internal Mesh surface;
        void OnDestroy(){if(surface) Destroy(surface);}
    }
    internal sealed partial class ZoneWorld
    {
        sealed class FieldSurveyPatch
        {
            const string Source="Sector17/GroundSurvey/";
            static Mesh grass,sedge;
            static Material grassMat,sedgeMat;
            readonly List<CombineInstance> meadow=new List<CombineInstance>(84);
            readonly List<CombineInstance> wet=new List<CombineInstance>(16);
            int acceptedMeadow,acceptedWet;
            readonly uint tileSeed;
            public FieldSurveyPatch(uint seed)
            {
                tileSeed=seed;
                if(!grass)grass=Resources.Load<Mesh>(Source+"Scan_grass");
                if(!sedge)sedge=Resources.Load<Mesh>(Source+"Sedge_0_Low");
                if(!grassMat)grassMat=Resources.Load<Material>(Source+"FieldMeadow");
                if(!sedgeMat)sedgeMat=Resources.Load<Material>(Source+"DuneSedge");
            }
            static uint Mix(uint x){unchecked{x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu;return x^(x>>16);}}
            static float Unit(uint h)=>(h&0xffffffu)/16777216f;
            // Do not advance the old Thicket RNG: all existing plants, drops and markers remain stable.
            public void Offer(int cell,Vector3 foot,float size,float vigour,float woods,float damp,bool verge,bool force=false)
            {
                uint h=Mix(tileSeed^unchecked((uint)cell)*0x9e3779b9u);
                bool isWet=!force&&damp>.52f&&Unit(Mix(h^3121u))<Mathf.Lerp(.29f,.66f,damp);
                float rate=isWet?.24f:Mathf.Lerp(.15f,.34f,Mathf.Clamp01(vigour+woods*.18f));
                if(!force&&Unit(h)>rate*(verge?.77f:1f))return;
                var mesh=isWet?sedge:grass; var m=isWet?sedgeMat:grassMat;
                if(!mesh||!m)return;
                float scale=isWet?Mathf.Lerp(.43f,.86f,Unit(Mix(h^532u))):Mathf.Lerp(2.85f,4.7f,Mathf.Clamp01(size*.42f+Unit(Mix(h^821u))*.46f));
                if(verge)scale*=.83f;
                var shapes=isWet?wet:meadow; int cap=isWet?16:84;
                float yaw=Unit(Mix(h^211u))*360f;
                var c=new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(foot+Vector3.up*.016f,
                       Quaternion.Euler(0,yaw,0),new Vector3(scale*1.08f,scale,scale))};
                int seen=isWet?++acceptedWet:++acceptedMeadow;
                if(shapes.Count<cap)shapes.Add(c);
                else
                {
                    // Stable reservoir avoids crowding just the first grid rows.
                    uint pick=Mix(h^0x64fc015u)%(uint)seen;
                    if(pick<(uint)cap)shapes[(int)pick]=c;
                }
            }
            public void Bake(Transform holder)
            {
                BuildBatch(holder,meadow,grassMat,"Field margin | photo tufts","Scan grass | real terrain tile",.54f);
                BuildBatch(holder,wet,sedgeMat,"Wet margin | sedge beds","Sedge blades | real terrain tile",.53f);
            }
            static void BuildBatch(Transform parent,List<CombineInstance> shapes,Material mat,string name,string meshName,float cutoff)
            {
                if(shapes.Count==0||!mat)return;
                var go=new GameObject(name); go.transform.SetParent(parent,false); go.layer=UnderstoryLayer;
                var mesh=new Mesh{name=meshName}; mesh.CombineMeshes(shapes.ToArray(),true,true);
                mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var rd=go.AddComponent<MeshRenderer>(); rd.sharedMaterial=mat;
                rd.shadowCastingMode=ShadowCastingMode.Off; rd.receiveShadows=true;
                rd.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                go.AddComponent<S17GroundSurveyLease>().surface=mesh;
                var lod=go.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(cutoff,new Renderer[]{rd})});
                lod.localReferencePoint=mesh.bounds.center; lod.size=46f;
            }
        }
    }
}
