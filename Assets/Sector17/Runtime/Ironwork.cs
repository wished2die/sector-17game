using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        Mesh pennant, rose, gantry, drain;

        static void SunCross(DetailMesh m,Vector3 centre,float radius)
        {
            var gilt=new Color(.91f,.62f,.26f);
            var bone=new Color(.97f,.85f,.61f);
            Vector3 Dir(int i) => new Vector3(Mathf.Cos(i*Mathf.PI/12),Mathf.Sin(i*Mathf.PI/12),0);
            for(int i=0;i<24;i++)
            {
                var a=Dir(i); var b=Dir(i+1);
                m.Stem(centre+a*radius*.63f,centre+b*radius*.63f,.056f*radius,.056f*radius,gilt);
                float r=i%6==0?1.38f:i%3==0?1:.81f;
                m.Stem(centre+a*radius*.64f,centre+a*radius*r,.067f*radius,0,i%3==0?bone:gilt);
                if(i%6==0) m.Stem(centre,centre+a*radius*.52f,.09f*radius,0,bone);
            }
        }

        static Mesh MakeBanner()
        {
            var m=new DetailMesh();
            var fabric=new Color(.49f,.066f,.045f);
            for(int i=0;i<12;i++)
            {
                float x=(i-6)*.072f;
                float z=Mathf.Sin(i*2.39f)*.023f;
                Vector3 a=new Vector3(x,0,z),b=new Vector3(x+.072f,0,Mathf.Sin((i+1)*2.39f)*.023f);
                Vector3 c=a+Vector3.down*(2.18f-Mathf.Abs(x)*1.1f),d=b+Vector3.down*(2.18f-Mathf.Abs(b.x)*1.1f);
                var tint=(i==1 || i==10)?new Color(.67f,.356f,.147f):fabric*(.75f+z*9);
                m.Leaf(a,c,b,tint); m.Leaf(b,c,d,tint);
                m.Leaf(c,c+Vector3.down*(.17f+z*5),d,tint);
            }
            SunCross(m,new Vector3(0,-.8f,-.048f),.267f);
            m.Stem(new Vector3(0,-1.12f,-.051f),new Vector3(0,-1.88f,-.051f),.026f,0,new Color(.89f,.60f,.31f));
            return m.Finish("Штандарт затмения");
        }

        internal void Standard(Transform root,Vector3 p,float scale,float yaw=0)
        {
            if(pennant==null) pennant=MakeBanner();
            var flag=Facet(root,pennant.name,p,Vector3.one*scale,Soil,false,pennant).transform;
            flag.localRotation=Quaternion.Euler(0,yaw,0);
            Pipe(flag,Vector3.left*.61f,Vector3.right*.61f,.063f,Amber);
        }

        internal Transform Rosette(Transform root,Vector3 p,float radius,bool lit)
        {
            if(rose==null)
            {
                var m=new DetailMesh();
                SunCross(m,Vector3.zero,1);
                rose=m.Finish("Знак затмения");
            }
            var crest=Facet(root,rose.name,p,Vector3.one*radius,Soil,false,rose).transform;
            Round(crest,Vector3.back*.05f,new Vector3(.39f,.39f,.24f),lit?Red:Amber);
            return crest;
        }

        internal void Gatehouse(Transform site,float edge,float front,float h,bool chapel)
        {
            var steel=Paint("#665E52",.82f);
            var lamp=Paint("#FF9A2B",.12f,1.3f);
            var stage=Group(site,"Фасад",Vector3.forward*front);
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*(edge-.29f);
                var pier=Group(stage,"Контрфорс",new Vector3(x,0,-.485f));
                Box(pier,"Ребро",new Vector3(0,h*.5f,0),new Vector3(.47f,h,.61f),Beam,true);
                Box(pier,"Распорка",new Vector3(0,.855f,-.795f),new Vector3(.43f,1.61f,.38f),steel,true)
                    .transform.localRotation=Quaternion.Euler(19,0,0);
                for(int i=0;i<4;i++)
                    Box(pier,"Стяжка",Vector3.up*(.44f+i*.91f),new Vector3(.55f,.13f,.705f),Metal,true);
                Pipe(pier,new Vector3(-.315f*s,.15f,0),new Vector3(-.315f*s,h+.23f,0),.162f,steel,true);
                Box(pier,"Карниз",Vector3.up*h,new Vector3(.69f,.22f,.81f),steel);
                if(chapel)
                {
                    Cone(pier,Vector3.up*(h+.76f),new Vector3(.60f,1.51f,.64f),Beam);
                    Standard(stage,new Vector3(s*2.42f,3.04f,-.54f),1.04f);
                }
                var eave=new Vector3(x,h+.1f,-.45f);
                var peak=new Vector3(0,h+.47f+edge*.172f,-.45f);
                Pipe(stage,eave,peak,.197f,steel);
                for(int n=1;n<5;n++)
                {
                    var end=Vector3.Lerp(eave,peak,n*.19f);
                    Pipe(stage,end,new Vector3(end.x-.36f*s,h+.13f,-.45f),.078f,Beam);
                }
                Cable(stage,eave,new Vector3(s*1.22f,h+.33f,-.46f),.56f,.039f,Rubber);
                Cable(stage,eave,new Vector3(s*2.41f,h+.26f,-.5f),.89f,.063f,Rubber);
                var gas=Group(stage,"Сигнальный фонарь",new Vector3(s*1.49f,2.1f,-.58f));
                Box(gas,"Кронштейн",new Vector3(0,.03f,.12f),new Vector3(.34f,.78f,.24f),Beam);
                Facet(gas,"Янтарное стекло",Vector3.zero,new Vector3(.225f,.54f,.225f),lamp);
                for(int n=-1;n<=1;n+=2)
                {
                    Facet(gas,"Латунь",Vector3.up*(.24f*n),new Vector3(.31f,.14f,.31f),steel);
                    Pipe(gas,new Vector3(n*.071f,-.24f,-.11f),new Vector3(n*.071f,.24f,-.11f),.041f,Beam);
                }
                Cone(gas,new Vector3(0,.356f,0),new Vector3(.32f,.22f,.32f),Beam);
                Lamp(gas,new Vector3(0,0,-.235f),new Color(1,.402f,.129f),2.27f,1.35f);
                Pipe(stage,new Vector3(s*3.2f,.47f,-.44f),new Vector3(x-s*.39f,.47f,-.44f),.215f,steel,true);
                Pipe(stage,new Vector3(s*3.2f,.78f,-.39f),new Vector3(x-s*.39f,.78f,-.39f),.104f,Amber,true);
                for(int i=0;i<3;i++)
                    Box(stage,"Скоба",new Vector3(s*(3.52f+i*1.04f),.65f,-.43f),new Vector3(.11f,.66f,.32f),Beam,true);
            }
            if(!chapel)return;
            Rosette(stage,new Vector3(0,h+.70f,-.53f),.40f,true);
            for(int i=-2;i<=2;i++)
            {
                var point=new Vector3(i*.54f,h+1.15f,-.19f);
                float length=1.36f-.38f*Mathf.Abs(i);
                Pipe(stage,point,point+Vector3.up*length,.092f,Beam);
                Cone(stage,point+Vector3.up*length,new Vector3(.167f,.49f,.167f),steel);
            }
        }

        internal void Truss(Transform parent,Vector3 p,float width,float yaw=0)
        {
            if(gantry==null)
            {
                var m=new DetailMesh();
                var iron=new Color(.21f,.226f,.239f);
                for(int k=0;k<2;k++)
                    m.Stem(new Vector3(-3,k*.33f,0),new Vector3(3,k*.33f,0),.044f,.044f,iron,6);
                for(int j=0;j<20;j++)
                {
                    float x=j*.3f-3;
                    m.Stem(new Vector3(x,(j%2)*.33f,0),new Vector3(x+.3f,((j+1)%2)*.33f,0),.031f,.031f,iron);
                }
                gantry=m.Finish("Стальная ферма");
            }
            Facet(parent,gantry.name,p,new Vector3(width/6,1,1),Soil,false,gantry)
                .transform.localRotation=Quaternion.Euler(0,yaw,0);
        }

        internal void Drain(Transform root,Vector3 p)
        {
            if(drain==null)
            {
                var m=new DetailMesh();
                var color=new Color(.37f,.35f,.32f);
                for(int i=0;i<60;i++)
                {
                    float z=i*.115f-3.39f;
                    m.Stem(new Vector3(-.105f,0,z),new Vector3(.105f,0,z),.023f,.023f,color,4);
                }
                drain=m.Finish("Дренаж");
            }
            Facet(root,drain.name,p,Vector3.one,Soil,false,drain);
        }
    }
}
