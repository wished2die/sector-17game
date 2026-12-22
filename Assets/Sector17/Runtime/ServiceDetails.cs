using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        Mesh cage,chain,rib;
        static readonly Color Wrought = new Color(.255f,.217f,.198f);

        internal void LightCage(Transform root,Vector3 position)
        {
            if(cage==null)
            {
                var m=new DetailMesh();
                for(int k=-4;k<=4;k++)
                {
                    float x=.144f*k;
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 bottom=new Vector3(x,-.063f,.084f*s);
                        m.Stem(bottom,new Vector3(x,.049f,.14f*s),.013f,.013f,Wrought);
                        m.Stem(bottom,new Vector3(x,-.063f,0),.012f,.012f,Wrought);
                    }
                }
                for(int s=-1;s<=1;s+=2)
                    m.Stem(new Vector3(-.6f,-.062f,.08f*s),new Vector3(.6f,-.062f,.08f*s),.016f,.016f,Wrought);
                cage=m.Finish("Решётка плафона");
            }
            Facet(root,cage.name,position,Vector3.one,Soil,false,cage);
        }

        internal void Chain(Transform root,Vector3 position,float length)
        {
            if(chain==null)
            {
                var m=new DetailMesh();
                for(int n=0;n<12;n++)
                {
                    var p=Vector3.down*(n+.6f)/12;
                    var right=n%2==0?Vector3.right:Vector3.forward;
                    Vector3 last=p+Vector3.up*.056f;
                    for(int k=1;k<=10;k++)
                    {
                        float a=k*Mathf.PI/5;
                        var v=p+Vector3.up*(Mathf.Cos(a)*.056f)+right*(Mathf.Sin(a)*.053f);
                        m.Stem(last,v,.012f,.012f,Wrought*1.3f,4);
                        last=v;
                    }
                }
                chain=m.Finish("Кованая цепь");
            }
            Facet(root,chain.name,position,new Vector3(.74f,length,.74f),Soil,false,chain);
        }

        internal void ServiceBay(Transform root,float z,int row,Material accent)
        {
            if(rib==null)
            {
                var m=new DetailMesh();
                var rust=new Color(.53f,.31f,.152f);
                for(int s=-1;s<=1;s+=2)
                {
                    for(int j=0;j<3;j++)
                    {
                        float x=(1.87f+j*.059f)*s;
                        var a=new Vector3(x,0,-.17f);
                        var b=new Vector3(x,1.58f,-.17f);
                        var c=new Vector3(x-.17f*s,2.13f,-.17f);
                        var d=new Vector3(1.09f*s,2.78f,-.17f);
                        var e=new Vector3(0,2.98f,-.17f);
                        var tint=j==1?rust:Wrought;
                        m.Stem(a,b,.058f,.044f,tint); m.Stem(b,c,.044f,.058f,tint);
                        m.Stem(c,d,.058f,.06f,tint); m.Stem(d,e,.06f,.041f,tint);
                    }
                    for(int n=0;n<5;n++)
                    {
                        float h=.12f+n*.279f;
                        m.Stem(new Vector3(1.81f*s,h,-.21f),new Vector3(2.07f*s,h+.075f,-.21f),
                            .034f,.034f,n%2==0?rust:Wrought);
                    }
                }
                rib=m.Finish("Стрельчатая опора");
            }
            var bay=Group(root,"Техническая секция",new Vector3(0,0,z));
            Facet(bay,rib.name,new Vector3(0,0,-2.52f),Vector3.one,Soil,false,rib);
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*2.04f;
                Pipe(bay,new Vector3(x,.24f,1.21f),new Vector3(x,.24f,3.41f),.121f,Metal);
                Pipe(bay,new Vector3(x,.24f,-3.41f),new Vector3(x,.24f,-1.21f),.121f,Metal);
                Box(bay,"Порог",new Vector3(x,.012f,0),new Vector3(.27f,.026f,2.1f),Rubber);
                Box(bay,"Верхний кожух",new Vector3(x,2.78f,0),new Vector3(.22f,.13f,2.16f),accent);
                var dial=new Vector3(1.99f*s,1.58f,1.61f);
                Rosette(bay,dial,.225f,row%2==0).localRotation=Quaternion.Euler(0,90*s,0);
                if((row+s)%3==0)
                    Chain(bay,new Vector3(s*1.74f,2.96f,2.84f),1.25f);
                for(int k=-1;k<=1;k++)
                {
                    var collar=new Vector3(s<0?-1.64f:1.67f,s<0?2.81f:2.78f,k*2.23f);
                    Pipe(bay,collar-Vector3.forward*.07f,collar+Vector3.forward*.07f,.365f,Beam);
                }
            }
            Cable(bay,new Vector3(-1.85f,2.95f,1.9f),new Vector3(.88f,2.96f,2.15f),.49f,.048f,Rubber);
            Cable(bay,new Vector3(-1.85f,2.95f,2.01f),new Vector3(.62f,2.97f,2.38f),.29f,.026f,Amber);
            if(row%2==0) WarningBand(bay,new Vector3(0,2.384f,-2.57f),2.28f,15);
        }

        internal void TankCage(Transform parent,Vector3 position,int side,int end)
        {
            var vessel=Group(parent,"Обвязка резервуара",position);
            for(int i=0;i<2;i++)
            {
                Facet(vessel,"Стяжка",Vector3.up*(.38f+i*2.38f),new Vector3(1.55f,.134f,1.55f),Beam);
                Pipe(vessel,new Vector3(-side*.48f,.1f,-end*(.63f+i*.105f)),
                    new Vector3(-side*.48f,3.04f,-end*(.63f+i*.105f)),.092f,i==0?Beam:Amber);
            }
            Pipe(vessel,Vector3.up*3,Vector3.up*3.25f,.42f,Metal);
            Pipe(vessel,Vector3.up*3.18f,new Vector3(0,3.18f,end*.47f),.223f,Metal);
        }
    }
}
