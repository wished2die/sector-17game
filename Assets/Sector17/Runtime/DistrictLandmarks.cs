using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        static Vector3 ParkTree(int i)=>Quaternion.Euler(0,22.5f+45*i,0)*Vector3.forward*16.8f;

        // A single painted mesh per civic island. Colliders stream with the square.
        void CivicTower(Transform parent,UrbanSquare square)
        {
            var obj=IndustrialArt.Group(parent,"Городская площадь",
                new Vector3(square.Center.x,square.Level+.02f,square.Center.y)).gameObject;
            var m=new DetailMesh();
            var stone=new Color(.485f,.455f,.383f);
            var iron=new Color(.159f,.166f,.146f);
            var copper=new Color(.243f,.348f,.304f);
            var rust=new Color(.452f,.253f,.157f);
            var ivory=new Color(.826f,.735f,.489f);
            var up=Vector3.up;
            void Drum(float a,float b,float lower,float upper,Color dye,int n=16)=>
                m.Stem(up*a,up*b,lower,upper,dye,n);
            void Box(float height,float width,float depth,Color dye)=>
                m.Block(up*height,new Vector3(width,depth,width),dye,Quaternion.identity);
            Drum(-.2f,.21f,2.38f,2.38f,iron);
            Drum(.21f,.54f,2.38f,1.98f,stone);
            Drum(.54f,1.16f,1.98f,1.82f,iron);
            if(square.City==1){
                Box(6.11f,2.78f,10.36f,stone);
                Box(10.98f,3.98f,.54f,iron);Box(13.13f,3.73f,3.91f,stone);Box(15.15f,4.35f,.38f,iron);
                for(int s=0;s<4;s++){
                    Quaternion turn=Quaternion.Euler(0,s*90,0);
                    var f=turn*Vector3.forward;var x=turn*Vector3.right;
                    var dial=up*13.12f+f*1.89f;
                    m.Block(f*1.414f+up*6.31f,new Vector3(.84f,7.46f,.09f),iron,turn);
                    m.Block(f*1.48f+up*6.72f,new Vector3(.11f,6.42f,.06f),copper,turn);
                    for(int j=0;j<24;j++){
                        Vector3 Ray(int k)=>x*Mathf.Sin(k*Mathf.PI/12)+up*Mathf.Cos(k*Mathf.PI/12);
                        var a=Ray(j);var b=Ray(j+1);
                        m.Tri(dial,dial+b*1.49f,dial+a*1.49f,ivory);
                        m.Stem(dial+a*1.52f,dial+b*1.52f,.097f,.097f,iron,6);
                        if(j%2==0)m.Stem(dial+f*.045f+a*1.12f,dial+f*.045f+a*1.36f,.044f,.054f,iron);
                    }
                    m.Stem(dial+f*.065f,dial+f*.065f-x*.84f+up*.48f,.093f,.057f,iron);
                    m.Stem(dial+f*.072f,dial+f*.072f+x*.63f+up*.98f,.072f,.033f,iron);
                }
                Drum(15.34f,16.9f,3.09f,1.37f,copper,8);
                Drum(16.9f,20.56f,1.37f,.14f,copper,8);
                Drum(20.56f,21.98f,.12f,0,iron);
            }else if(square.City==2){
                Drum(1,12,1.97f,1.34f,stone);
                Drum(11.6f,13.87f,1.45f,4.39f,iron,24);
                Drum(13.87f,18.42f,4.39f,4.39f,rust,24);
                for(int i=0;i<4;i++)Drum(13.8f+1.49f*i,14.06f+1.49f*i,4.52f,4.52f,iron,24);
                Drum(18.5f,19.5f,4.66f,0,iron,24);
                for(int i=0;i<8;i++){
                    var r=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                    m.Stem(r*1.9f+up,r*1.48f+up*11.94f,.18f,.19f,iron);
                    m.Stem(r*1.53f+up*9,r*3.86f+up*13.8f,.17f,.19f,iron);
                }
            }else{
                Drum(1,11,2,1.07f,stone,8);Drum(11,14,1.07f,.42f,iron,8);
                Drum(14,22,.55f,0,copper,8);
                for(int i=0;i<6;i++){
                    var r=Quaternion.Euler(0,i*60,0)*Vector3.forward;
                    m.Stem(r*1.8f+up,r*1.49f+up*9,.38f,.28f,iron,8);
                    m.Stem(r*1.49f+up*9,r*2.39f+up*14,.28f,0,copper,8);
                }
                for(int i=0;i<3;i++)Drum(8+i*.56f,8.19f+i*.56f,1.72f,1.72f,rust);
            }
            for(int i=0;i<8;i++){
                int species=IndustrialArt.ParkSpecies((i+square.City)%3);
                art.Woodland(obj.transform,ParkTree(i)-up*.14f,.73f+(i%3)*.07f,i*137,species,false);
            }
            var mesh=m.Finish("Центр города");
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=art.Soil;
            obj.AddComponent<SketchUrbanMeshLifetime>().Mesh=mesh;
        }
    }
}
