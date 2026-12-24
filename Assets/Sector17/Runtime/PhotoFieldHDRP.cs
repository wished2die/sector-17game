using System;
using UnityEngine;
using UnityEngine.Rendering;
using UObject=UnityEngine.Object;
namespace Sector17
{
    // Geometry is purely visual: poses are fitted to the pre-existing procedural trunk scaffold.
    // No new positions, random samples, colliders, interaction keys, RPCs or saved state.
    internal sealed partial class IndustrialArt
    {
        const string SurveyDir="FieldSurvey/";
        static readonly Mesh[] surveyTreeMesh=new Mesh[TreeVariants*2];
        static readonly Material[][] surveyTreeMats=new Material[4][];
        // The calibrated renderer is GPU-only. Retain O(variants) measured wind envelope summaries, never vertices.
        internal readonly struct SurveyWindEnvelope
        {
            internal readonly int vertices, anchoredVertices, invalidAnchors, upperBends;
            internal readonly byte maximum;
            internal SurveyWindEnvelope(int vertices,int anchoredVertices,int invalidAnchors,int upperBends,byte maximum)
            {this.vertices=vertices;this.anchoredVertices=anchoredVertices;this.invalidAnchors=invalidAnchors;this.upperBends=upperBends;this.maximum=maximum;}
        }
        static readonly System.Collections.Generic.Dictionary<Mesh,SurveyWindEnvelope> surveyWindEnvelopes=new System.Collections.Generic.Dictionary<Mesh,SurveyWindEnvelope>(TreeVariants*2);
        internal static bool TrySurveyWindEnvelope(Mesh mesh,out SurveyWindEnvelope envelope)=>surveyWindEnvelopes.TryGetValue(mesh,out envelope);
        static Material surveyBoulderMat;static Mesh surveyBoulderNear,surveyBoulderMid;
        static T Survey<T>(string id) where T:UObject
        {var v=Resources.Load<T>(SurveyDir+id);if(!v)throw new InvalidOperationException("Missing foliage resource: "+id);return v;}
        static bool SurveyKind(int v)=>v<4||v>=PineTree;
        static Material[] SurveyPalette(int v){
            int k=v==Birch?1:v==Larch?2:v>Birch?3:0;if(surveyTreeMats[k]!=null)return surveyTreeMats[k];
            return surveyTreeMats[k]=k==1?new[]{Survey<Material>("BirchBark"),Survey<Material>("BirchLeaves")}:
                new[]{Survey<Material>("SurveyBark"),Survey<Material>(k==2?"SparseEvergreen":k==3?"BirchLeaves":"SurveyFoliage")};}
        static Vector3 Along(Vector3[] path,float t){
            float q=Mathf.Clamp01(t)*(path.Length-1);int i=Mathf.Min(path.Length-2,(int)q);
            return Vector3.LerpUnclamped(path[i],path[i+1],q-i);
        }
        static float Along(float[] path,float t){
            float q=Mathf.Clamp01(t)*(path.Length-1);int i=Mathf.Min(path.Length-2,(int)q);
            return Mathf.LerpUnclamped(path[i],path[i+1],q-i);
        }
        Mesh SurveyCrown(int v,bool far){
            int cache=v+(far?TreeVariants:0);if(surveyTreeMesh[cache])return surveyTreeMesh[cache];
            bool birch=v>=Birch;int which=v==PineTree?1:v==Larch?2:v%4;
            string source=(birch?"Birch_0":"Conifer_"+which)+(far?"_LOD1":"_LOD0");
            var input=Survey<Mesh>(source);
            var vertices=input.vertices;var normals=input.normals;
            var target=barkAxes[v];var oldShape=trees[v].bounds;
            int segs=birch?5:10,sides=birch?(far?5:8):(far?6:11);
            var path=new Vector3[segs+1];var widths=new float[segs+1];
            // Baked meshes begin with alternating lower/upper rings in each trunk segment.
            for(int j=0;j<=segs;j++){
                int basis=(Mathf.Min(j,segs-1)*2*(sides+1))+(j==segs?1:0);
                for(int k=0;k<sides;k++)path[j]+=vertices[basis+2*k];
                path[j]/=sides;widths[j]=(vertices[basis]-path[j]).magnitude;}
            float srcH=path[segs].y-path[0].y,dstH=target[target.Length-1].y-target[0].y;
            float sy=dstH/Mathf.Max(.01f,srcH);
            // Match crown width to the species' existing medium/far envelope; keep the near bark
            // radius independent of canopy width so highlighted harvesting points stay on the bark.
            float sx=Mathf.Clamp(oldShape.size.x/Mathf.Max(.1f,input.bounds.size.x),.53f,1.15f);
            float sz=Mathf.Clamp(oldShape.size.z/Mathf.Max(.1f,input.bounds.size.z),.53f,1.15f);
            for(int i=0;i<vertices.Length;i++){
                var pos=vertices[i];float t=(pos.y-path[0].y)/Mathf.Max(.01f,srcH);
                var axis=Along(path,t);var dest=Along(target,t);var off=pos-axis;float f=Mathf.Clamp01(t)*12;
                int seg=Mathf.Min(11,(int)f);float r0=seg==0?.36f:.235f*(1-seg/12f)+.014f,r1=.235f*(1-(seg+1)/12f)+.014f;
                float rr=Mathf.Lerp(r0,r1,f-seg)/Mathf.Max(.011f,Along(widths,t));
                float core=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.81f,new Vector2(off.x,off.z).magnitude)))*
                           (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.47f,t)));
                float fx=Mathf.Lerp(sx,rr,core),fz=Mathf.Lerp(sz,rr,core);
                // Deform both LODs in trunk space, keeping branch junctions and the harvest axis fixed.
                float radius=new Vector2(off.x,off.z).magnitude;
                float branch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,2.4f,radius));
                float ripple=branch*(Mathf.PerlinNoise(pos.x*.6f+v,pos.z*.6f+pos.y*.16f)-.5f);
                float width=1+ripple*.29f;
                if(v==Poplar)width*=1-.37f*branch;
                if(v==Oak)width*=1+.19f*branch;
                fx*=width;fz*=width;
                float droop=v==Willow?branch*Mathf.Min(1.9f,radius*.48f):0;
                vertices[i]=new Vector3(dest.x+off.x*fx,target[0].y+srcH*t*sy+ripple*.57f-droop,dest.z+off.z*fz);
                var n=normals[i];normals[i]=new Vector3(n.x/fx,n.y/sy,n.z/fz).normalized;
            }
            var shape=UObject.Instantiate(input);shape.name="Field survey calibrated "+source;
            shape.vertices=vertices;shape.normals=normals;shape.RecalculateBounds();shape.RecalculateTangents();
            // Use identical height/bend semantics to the procedural proxy. Lower struck bark remains zero.
            var colors=input.colors32;
            if(colors==null||colors.Length!=vertices.Length)colors=new Color32[vertices.Length];
            int anchors=0,invalid=0,bends=0;byte max=0;
            float windHeight=Mathf.Max(.01f,target[target.Length-1].y+.48f-3.35f);
            float strength=v==Oak?166:232;
            for(int i=0;i<vertices.Length;i++)
            {
                var c=colors[i];
                float t=Mathf.Clamp01((vertices[i].y-3.35f)/windHeight);
                c.a=(byte)(strength*t*(.49f+.51f*t));
                colors[i]=c;
                if(vertices[i].y<=3.35f){anchors++;if(c.a!=0)invalid++;}
                else if(c.a>80)bends++;
                if(c.a>max)max=c.a;
            }
            shape.colors32=colors;
            var bounds=shape.bounds;bounds.Expand(new Vector3(1.7f,0,1.7f));shape.bounds=bounds;
            surveyWindEnvelopes.Add(shape,new SurveyWindEnvelope(vertices.Length,anchors,invalid,bends,max));
            // The input remains resident for the resource lifetime; calibrated copies never need CPU reads again.
            shape.UploadMeshData(true);return surveyTreeMesh[cache]=shape;
        }
        static Renderer SurveyRenderer(Transform parent,string label,Mesh mesh,Material[] mat,bool cast){
            var go=Group(parent,label,Vector3.zero).gameObject;go.layer=parent.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mat;
            r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=true;
            r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;return r;
        }
        bool MountSurveyLOD(GameObject stem,Renderer proxy,int variant){
            if(!SurveyKind(variant))return false;
            var p=SurveyPalette(variant);var near=SurveyRenderer(stem.transform,variant==Birch?"Field survey | near birch":"Field survey | near conifer",SurveyCrown(variant,false),p,true);
            var mid=SurveyRenderer(stem.transform,variant==Birch?"Field survey | mid birch":"Field survey | mid conifer",SurveyCrown(variant,true),p,true);
            stem.GetComponent<Renderer>().enabled=false; // Retain original root mesh for measuring/felling and a separate original bark MeshCollider.
            var group=CrossFade(stem);group.SetLODs(new[]{new LOD(.245f,new[]{near}),new LOD(.038f,new[]{mid}),new LOD(.018f,new[]{proxy})});group.RecalculateBounds();return true;
        }
        static LODGroup CrossFade(GameObject root){
            var group=root.AddComponent<LODGroup>();
            group.fadeMode=LODFadeMode.CrossFade;
            group.animateCrossFading=true;
            return group;
        }
        static readonly Material[] surveyStonePalette=new Material[1];
        internal static void MountSurveyStone(GameObject body){
            if(!surveyBoulderNear){surveyBoulderNear=Survey<Mesh>("ClosedRock_52");surveyBoulderMid=Survey<Mesh>("ClosedRock_24");surveyBoulderMat=Survey<Material>("SurveyRock");surveyStonePalette[0]=surveyBoulderMat;}
            // Original Facet collider, transform, decorative obstacle and chunk ownership are untouched.
            var rootR=body.GetComponent<Renderer>();
            var near=SurveyRenderer(body.transform,"Field survey | near boulder",surveyBoulderNear,surveyStonePalette,true);
            var mid=SurveyRenderer(body.transform,"Field survey | mid boulder",surveyBoulderMid,surveyStonePalette,true);
            var lod=CrossFade(body);lod.SetLODs(new[]{new LOD(.077f,new[]{near}),new LOD(.022f,new[]{mid}),new LOD(.006f,new[]{rootR})});lod.RecalculateBounds();
        }
    }
}
