using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        Material districtView;
        Mesh[] districtMeshes;
        GameObject[] distantCities;
        static readonly int DistrictRowsId=Shader.PropertyToID("_Rows"), DistrictOriginId=Shader.PropertyToID("_Origin");
        readonly float[] loadedRows=new float[5];
        Vector4 loadedOrigin;
        bool districtUniformsReady;
        readonly Bounds[] districtBounds=new Bounds[4];

        // Reject entire district meshes before baking. Bounds include all lots and approach streets.
        void MeasureDistricts(SketchUrbanPlan plan)
        {
            for(int i=1;i<=3;i++)
            {
                var cell=Sites.Points[i].Cell;
                districtBounds[i]=new Bounds(new Vector3((cell.x+.5f)*Size,60,(cell.y+.5f)*Size),
                    new Vector3(Size,200,Size));
            }
            foreach(var b in plan.Buildings)if(b.City>=1&&b.City<=3)
                districtBounds[b.City].Encapsulate(LotBounds(b));
            foreach(var s in plan.Streets)if(s.City>=1&&s.City<=3)
            {
                districtBounds[s.City].Encapsulate(new Vector3(s.A.x,s.LevelA,s.A.y));
                districtBounds[s.City].Encapsulate(new Vector3(s.B.x,s.LevelB,s.B.y));
            }
            for(int i=1;i<=3;i++)districtBounds[i].Expand(36);
        }

        static Bounds LotBounds(UrbanLot b)
        {
            float width=b.Size.magnitude+4, height=b.Floors*4.4f+8;
            return new Bounds(new Vector3(b.Center.x,b.Base+height*.5f-2,b.Center.y),new Vector3(width,height,width));
        }

        void RetireDistricts()
        {
            if(distantCities==null)return;
            float range=StructureRange;
            for(int i=1;i<=3;i++)
            {
                var cell=Sites.Points[i].Cell;
                float dx=(cell.x-current.x)*Size,dz=(cell.y-current.y)*Size;
                bool wanted=root.gameObject.activeSelf && dx*dx+dz*dz<(range+360f)*(range+360f);
                if(wanted== (distantCities[i]!=null))continue;
                visualPasses|=CityPass;
                urbanFarLoaded=-1;
                if(wanted)continue;
                distantCities[i].SetActive(false);
                Object.Destroy(distantCities[i]);
                Object.Destroy(districtMeshes[i]);
                distantCities[i]=null;districtMeshes[i]=null;
            }
        }

        // Fixed geometry, one draw per visible district. Only the 5x5 loaded-tile mask
        // changes as the player walks. Facades are masked by lot, streets by pixel.
        void UpdateDistrictView(SketchUrbanPlan plan,Vector2Int cell,Vector2 center)
        {
            urbanFarCell=cell;urbanFarLoaded=chunks.Count;
            if(districtView==null){
                districtView=new Material(Resources.Load<Shader>("Sector17/DistrictVista"));
                districtUniformsReady=false;
                districtView.SetTexture("_Earth",art.Soil.GetTexture("_StockMap"));
                distantCities=new GameObject[4];districtMeshes=new Mesh[4];
                MeasureDistricts(plan);
            }
            bool rowsChanged=!districtUniformsReady;
            for(int z=0;z<5;z++){
                int row=0;
                for(int x=0;x<5;x++)if(chunks.ContainsKey(cell+new Vector2Int(x-2,z-2)))row|=1<<x;
                rowsChanged|=loadedRows[z]!=row;
                loadedRows[z]=row;
            }
            // Only our private runtime material uses these uniforms. Exact component
            // equality (not Vector4's approximate operator) avoids dropping any changes.
            if(rowsChanged)districtView.SetFloatArray(DistrictRowsId,loadedRows);
            var origin=new Vector4(cell.x-2,cell.y-2,Size,StructureRange);
            if(!districtUniformsReady||!origin.Equals(loadedOrigin)){
                districtView.SetVector(DistrictOriginId,origin);
                loadedOrigin=origin;
            }
            districtUniformsReady=true;
            UrbanFarCount=0;
            bool built=false;
            for(int i=1;i<=3;i++){
                var districtCell=Sites.Points[i].Cell;var districtPoint=new Vector2((districtCell.x+.5f)*Size,(districtCell.y+.5f)*Size);
                bool inView=Vector2.Distance(center,districtPoint)<StructureRange+360f;
                if(inView && distantCities[i]==null){
                    if(built)continue;
                    built=true;
                    var obj=distantCities[i]=IndustrialArt.Group(root,"Панорама · "+Sites.Points[i].Name,Vector3.zero).gameObject;
                    var mesh=districtMeshes[i]=new DistrictGeometry().Bake(plan,i);
                    foreach(var plaza in plan.Squares)
                        if(plaza.City==i && plaza.Size.x==29)CivicTower(obj.transform,plaza);
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=districtView;
                    renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                }
            }
            float range=StructureRange;
            foreach(var b in plan.Buildings)if((b.Center-center).sqrMagnitude<range*range && !chunks.ContainsKey(b.Parcel))UrbanFarCount++;
        }

        sealed class DistrictGeometry
        {
            readonly List<Vector3> pos=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<Vector4> pattern=new List<Vector4>();
            readonly List<Vector2> parcel=new List<Vector2>();
            readonly List<int> indices=new List<int>();
            Vector2 tile;
            float variant;

            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color dye,float type=0,float u=1,float v=1)
            {
                int k=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
                for(int i=0;i<4;i++){colors.Add(dye);parcel.Add(tile);}
                pattern.Add(new Vector4(0,0,type,variant));pattern.Add(new Vector4(0,v,type,variant));
                pattern.Add(new Vector4(u,v,type,variant));pattern.Add(new Vector4(u,0,type,variant));
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);indices.Add(k);indices.Add(k+2);indices.Add(k+3);
            }

            void House(UrbanLot b)
            {
                tile=b.Parcel;variant=(b.Style%613)*.013f;
                bool works=b.Kind==UrbanBuildingKind.Workshop||b.Kind==UrbanBuildingKind.Service;
                bool home=b.Kind==UrbanBuildingKind.RowHouse;
                bool office=b.Kind==UrbanBuildingKind.Office;
                bool panel=b.Kind==UrbanBuildingKind.PanelTower;
                float r=(float)new System.Random(b.Style).NextDouble();
                float story=works?Mathf.Lerp(3.55f,4.35f,r):b.Kind==UrbanBuildingKind.School?3.38f:office?3.11f:Mathf.Lerp(2.83f,3.04f,r);
                float w=b.Size.x*.5f,d=b.Size.y*.5f,h=story*b.Floors+.115f;
                Vector3 P(float x,float y,float z)=>new Vector3(b.Center.x+b.Side.x*x+b.Forward.x*z,b.Base+y,b.Center.y+b.Side.y*x+b.Forward.y*z);
                float tone=.84f+.22f*((b.Style>>5)&255)/255f;
                var wall=(home?new Color(.56f,.44f,.35f):works?new Color(.44f,.43f,.38f):
                    office?new Color(.49f,.52f,.49f):panel?new Color(.57f,.57f,.53f):new Color(.59f,.55f,.47f))*tone;
                Color top=wall*.66f;
                int bays=Mathf.Clamp(Mathf.RoundToInt(b.Size.x/(works?4.7f:3.18f)),3,10);
                int ends=Mathf.Clamp(Mathf.RoundToInt(b.Size.y/3.8f),2,7);
                Face(P(-w,0,-d),P(-w,h,-d),P(w,h,-d),P(w,0,-d),wall,panel||b.Kind==UrbanBuildingKind.Apartment?3:1,bays,b.Floors);
                Face(P(w,0,d),P(w,h,d),P(-w,h,d),P(-w,0,d),wall*.94f,1,bays,b.Floors);
                for(int side=-1;side<=1;side+=2){
                    float x=side*w,edge=side*d;
                    Face(P(x,0,-edge),P(x,h,-edge),P(x,h,edge),P(x,0,edge),wall*.93f,office?1:2,ends,b.Floors);
                }
                // A dark plinth masks the foundation down to the coarser terrain grid.
                void Box(float x,float z,float a,float t,float rx,float rz,Color tint){
                    for(int s=-1;s<=1;s+=2){
                        float l=x-s*rx,m=x+s*rx,n=z-s*rz,q=z+s*rz;
                        Face(P(l,a,n),P(l,t,n),P(m,t,n),P(m,a,n),tint);
                        Face(P(m,a,n),P(m,t,n),P(m,t,q),P(m,a,q),tint);
                    }
                    Face(P(x-rx,t,z-rz),P(x-rx,t,z+rz),P(x+rx,t,z+rz),P(x+rx,t,z-rz),tint*.82f);
                }
                Box(0,0,-1.7f,.28f,w+.06f,d+.06f,top);
                if(home||works){
                    float peak=h+(works?.89f:1.88f);
                    for(int s=-1;s<=1;s+=2){
                        float edge=(d+.27f)*s,x=(w+.19f)*s;
                        Face(P(-x,h,-edge),P(-x,peak,0),P(x,peak,0),P(x,h,-edge),home?new Color(.38f,.25f,.18f):top);
                        Face(P(x,h,-edge),P(x,peak,0),P(x,peak,0),P(x,h,edge),wall);
                    }
                    Box(w*.58f,d*.4f,h,h+2.94f,.43f,.4f,top);
                }else{
                    Box(0,0,h-.23f,h+.24f,w+.21f,d+.21f,top);
                    if(b.Floors>4)Box(w*.5f,d*.26f,h,h+(b.Style%3==0?2.9f:1.49f),1.69f,1.48f,wall*.79f);
                    if(office)Box(0,-d-.48f,story,h+.4f,1.51f,.64f,wall*.5f);
                }
            }

            void Street(UrbanStreet street)
            {
                var a=street.A;var b=street.B;var f=(b-a).normalized;var side=new Vector2(f.y,-f.x);
                float half=street.Width*.5f,extent=half+street.Sidewalk;
                float len=Vector2.Distance(a,b);
                Vector3 P(Vector2 at,float y,float shift){
                    var p=at+side*shift;
                    return new Vector3(p.x,y,p.y);
                }
                void Strip(float l,float r,float y,Color color,int type){
                    Face(P(a,street.LevelA+y,l),P(b,street.LevelB+y,l),P(b,street.LevelB+y,r),P(a,street.LevelA+y,r),
                        color,type,1,len);
                }
                // Asphalt covers curb ends where a second cross street intersects.
                variant=street.Main?1:0;
                Strip(-half,half,.29f,new Color(.205f,.215f,.21f),4);
                if(street.Sidewalk>.1f){
                    var pavement=new Color(.405f,.399f,.365f);
                    Strip(-extent,-half,.244f,pavement,5);Strip(half,extent,.244f,pavement,5);
                }
            }

            internal Mesh Bake(SketchUrbanPlan plan,int city)
            {
                foreach(var b in plan.Buildings)if(b.City==city)House(b);
                foreach(var street in plan.Streets)if(street.City==city)Street(street);
                var mesh=new Mesh{name="Кварталы и проспекты",indexFormat=IndexFormat.UInt32};
                mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetUVs(0,pattern);mesh.SetUVs(1,parcel); mesh.SetUVs(2,pattern.ConvertAll(v=>new Vector2(v.z,v.w)));
                mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
