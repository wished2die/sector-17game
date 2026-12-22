using UnityEngine;
using Random = System.Random;

namespace Sector17
{
    internal sealed partial class Interior
    {
        void PocketChamber(Transform block,Vector2Int cell)
        {
            var random=new Random((int)WorldLayout.Hash(interiorSeed,cell.x,cell.y,106));
            var tar=art.Paint("#201A19",.93f);
            var oxide=art.Paint("#6C392D",.75f);
            var salt=art.Paint("#967963",.93f);
            var seam=art.Paint("#BC431F",.28f, .92f);
            for (int i=0;i<4;i++)
            {
                Transform rib=IndustrialArt.Group(block,"Складка пространства",Vector3.zero);
                rib.localRotation=Quaternion.Euler(0,90*i,0);
                Vector3 p=new Vector3(3.47f,0,3.54f);
                art.Facet(rib,"Конкреция",p+Vector3.up*1.71f,new Vector3(2.84f,4.24f,2.38f),tar,true);
                for (int j=0;j<4;j++)
                {
                    float d=.37f*j;
                    var basePoint=p+new Vector3(-1.38f+d,0,-1.09f-d*.34f);
                    var elbow=p+new Vector3(-1.94f+d,1.66f,-1.51f-d*.28f);
                    var crown=p+new Vector3(-1.33f+d,3.48f,-1.04f-d*.59f);
                    art.Pipe(rib,basePoint,elbow,.30f,j==2?oxide:tar);
                    art.Pipe(rib,elbow,crown,.24f,j==3?salt:tar);
                    art.Facet(rib,"Разлом",elbow,new Vector3(.37f,.16f,.36f),j==0?seam:oxide);
                }
                for(int j=0;j<6;j++)
                {
                    float x=1.37f+(float)random.NextDouble()*4.1f;
                    float z=1.56f+(float)random.NextDouble()*4.14f;
                    float length=.59f+(float)random.NextDouble()*2.13f;
                    art.Cone(rib,new Vector3(x,3.53f-length*.5f,z),new Vector3(.38f,length,.48f),j%2==0?oxide:tar)
                        .localRotation=Quaternion.Euler(180,random.Next(180),random.Next(-7,8));
                    art.Facet(rib,"Налёт",new Vector3(x,.007f,z),new Vector3(1.34f,.023f,1.67f),tar);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    var leg=new Vector3(side*1.36f,.04f,5.87f);
                    var bend=new Vector3(side*1.08f,2.49f,6.17f);
                    var join=new Vector3(0,3.07f,6.35f);
                    art.Pipe(rib,leg,bend,.29f,oxide);
                    art.Pipe(rib,bend,join,.26f,oxide);
                    art.Chain(rib,bend+Vector3.up*.71f,side>0?1.39f:1.75f);
                    art.Cone(rib,bend+new Vector3(-side*.087f,-.34f,0),new Vector3(.24f,.78f,.21f),salt)
                        .localRotation=Quaternion.Euler(180,0,side*-16);
                    art.Round(rib,bend,new Vector3(.33f,.21f,.31f),seam);
                }
                art.Rosette(rib,new Vector3(0,3.06f,6.17f),.302f,true);
                art.Cable(rib,new Vector3(-1.35f,3.41f,4.5f),new Vector3(1.35f,3.49f,4.74f),.54f,.087f,tar);
            }
            art.Facet(block,"Рубец",new Vector3(0,3.52f,0),new Vector3(2.44f,.56f,2.52f),tar);
            art.Round(block,new Vector3(0,3.31f,0),new Vector3(1.21f,.45f,.71f),seam);
            art.Lamp(block,new Vector3(0,2.79f,0),new Color(.97f,.28f,.135f),10,3.52f);
        }
    }
}
