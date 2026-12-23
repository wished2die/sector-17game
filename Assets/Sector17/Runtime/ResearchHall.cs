using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        internal Material LabGlass(int mode)
        {
            string key="glass/"+mode;
            if(palette.TryGetValue(key,out var glass))return glass;
            glass=new Material(Resources.Load<Shader>("Sector17/ResearchGlass"));
            glass.SetColor("_Color",mode==0?new Color(.25f,.76f,.88f,.16f):mode==1?new Color(.22f,1,.52f,.45f):new Color(.09f,.23f,.25f,.71f));
            glass.SetFloat("_Liquid",mode==2?1:0);
            return palette[key]=glass;
        }
    }

    internal sealed partial class Interior
    {
        void BuildTransferHall()
        {
            var h=IndustrialArt.Group(root,"B1  /  Транспортный зал",Vector3.zero);
            var white=art.Paint("#C2C5BB",.58f,0,Stock.Enamel);
            var basalt=art.Paint("#454A4C",.83f,0,Stock.Masonry);
            var signal=art.Paint("#EFB63D",.32f,.38f);
            var cold=art.Paint("#B5E5FA",.04f,1.25f);
            var color=new Color(.94f,.74f,.25f);
            void Box(string name,float x,float y,float z,float w,float height,float d,Material m,bool solid=false)
                =>art.Box(h,name,new Vector3(x,y,z),new Vector3(w,height,d),m,solid);
            Box("Фундамент",0,-.18f,-10.5f,20,.36f,15,basalt,true);
            Box("Потолок",0,7.27f,-10.5f,20.2f,.54f,15,art.Beam,true);
            if(AttachedLab){
                foreach(int s in new[]{-1,1})
                    Box("Бронестена",s*5.7f,3.5f,-18,8.6f,7,.3f,art.Concrete,true);
                Box("Над входом",0,4.93f,-18,2.8f,4.14f,.3f,art.Concrete,true);
            }
            else Box("Лифтовая стена",0,3.5f,-18,20,7,.3f,art.Concrete,true);
            IndustrialArt.Sign(h,"01    /    ПОВЕРХНОСТЬ",new Vector3(0,3.2f,-17.8f),.16f,Color.black,180);
            Box("Балка",0,5.1f,-3,4.52f,4.22f,.34f,white,true);
            Box("Надвратная ферма",0,3.18f,-3.3f,5.5f,.39f,.48f,art.Beam);
            IndustrialArt.Sign(h,"02",new Vector3(0,5.3f,-3.19f),.61f,Color.black);
            Box("Указатель",0,3.94f,-3.21f,4.17f,.52f,.055f,signal);
            IndustrialArt.Sign(h,"LAB  ACCESS    /    B1",new Vector3(0,3.94f,-3.25f),.086f,Color.black);
            Box("Решётчатый настил",0,.005f,-10.5f,3.5f,.014f,14.9f,art.Rubber);
            for(int i=0;i<66;i++)Box("Ребро",0,.018f,-17.64f+i*.218f,3.47f,.013f,.064f,art.Metal);
            for(int i=0;i<4;i++)
            {
                float z=-15.6f+i*3.48f;
                art.Truss(h,new Vector3(0,6.6f,z),19.7f);
                if(i==0)continue;
                art.Pipe(h,new Vector3(0,6.64f,z),new Vector3(0,5.94f,z),.084f,art.Rubber);
                Vector3 Ring(int j)=>new Vector3(.66f*Mathf.Cos(j*Mathf.PI/10),5.31f+.66f*Mathf.Sin(j*Mathf.PI/10),z);
                for(int j=0;j<20;j++)art.Pipe(h,Ring(j),Ring(j+1),.093f,signal);
            }
            foreach(int s in new[]{-1,1})
            {
                Box("Боковина шлюза",s*2.25f,1.56f,-1.47f,.24f,3.24f,2.95f,art.Metal,true);
                Box("Отведённая створка",s*1.95f,1.46f,-3.18f,.56f,2.92f,.17f,white,true);
                Box("Кромка двери",s*1.69f,1.46f,-3.29f,.08f,2.91f,.08f,signal);
                Box("Боковая стена",s*10,3.5f,-10.5f,.35f,7,15,basalt,true);
                Box("Лицевая панель",s*6.12f,3.5f,-3,7.74f,7,.32f,art.Concrete,true);
                Box("Рельс",s*1.86f,.015f,-10.5f,.076f,.027f,14.9f,signal);
                Box("Гермоопора",s*2.39f,2.88f,-3.32f,.34f,5.76f,.48f,art.Beam,true);
                Box("Маяк",s*2.39f,2.42f,-3.58f,.103f,2.48f,.05f,signal);
                Box("Площадка",s*6.9f,.63f,-7.95f,6.16f,1.26f,9.54f,white,true);
                Box("Плинтус",s*3.8f,1.18f,-7.95f,.065f,.12f,9.46f,signal);
                Box("Полоса",s*9.79f,3.02f,-10.5f,.12f,.4f,14.75f,white);
                for(int n=0;n<8;n++)
                {
                    float top=(n+1)*1.26f/8;
                    Box("Ступень",s*5.25f,top*.5f,-15.55f+n*.377f,2.72f,top,.379f,art.Metal,true);
                    Box("Кромка",s*5.25f,top,-15.71f+n*.377f,2.68f,.015f,.046f,signal);
                }
                for(int n=0;n<7;n++)
                    Box("Стойка ограды",s*3.91f,1.79f,-12.7f+n*1.54f,.074f,1.06f,.074f,art.Beam,true);
                for(int j=0;j<2;j++)
                {
                    float y=2.3f-j*.52f;
                    art.Pipe(h,new Vector3(s*3.91f,y,-12.7f),new Vector3(s*3.91f,y,-3.36f),.074f,art.Beam,true);
                    art.Pipe(h,new Vector3(s*3.91f,y-1.22f,-15.67f),new Vector3(s*3.91f,y,-12.7f),.072f,art.Beam);
                }
                IndustrialArt.Sign(h,s<0?"03":"04",new Vector3(s*5.69f,4.04f,-3.2f),.46f,Color.black);
                for(int j=0;j<3;j++)
                {
                    float z=-14.4f+j*4.52f;
                    Box("Кассета",s*4.68f,6.22f,z,3.43f,.24f,.66f,art.Rubber);
                    Box("Холодный свет",s*4.68f,6.07f,z,3.22f,.074f,.28f,cold);
                    art.Cable(h,new Vector3(s*7.18f,6.9f,z),new Vector3(s*8.74f,6.86f,z+2),1.35f,.07f,art.Rubber);
                }
                bool wet=((interiorSeed&1)==0)==(s<0);
                if(wet)
                {
                    for(int i=0;i<3;i++)
                    {
                        var p=new Vector3(s*7.86f,1.26f,-10.61f+i*2.74f);
                        Specimen(h,p,i==1 && (interiorSeed&2)!=0,1.42f);
                        art.Cable(h,p+Vector3.up*4.24f,p+new Vector3(-s*1.93f,5.72f,.41f),.82f,.12f,art.Rubber);
                    }
                }
                else
                {
                    for(int i=0;i<3;i++)
                    {
                        float y=1.89f+i*1.16f;
                        var p=new Vector3(s*8.22f,y,-11.7f);
                        art.Pipe(h,p,p+Vector3.forward*7.31f,1.1f,white,true);
                        art.Pipe(h,p-Vector3.forward*.07f,p+Vector3.forward*.17f,.89f,art.Beam);
                        art.Pipe(h,p-Vector3.forward*.11f,p,.57f,signal);
                        for(int j=1;j<=3;j++)art.Pipe(h,p+Vector3.forward*(j*2),p+Vector3.forward*(j*2+.19f),1.16f,art.Metal);
                    }
                    Leak(h,new Vector3(s*7.65f,0,-14.41f),6.68f);
                }
                lights.Add(art.Lamp(h,new Vector3(s*4.51f,4.81f,-9.6f),wet?new Color(.31f,1,.63f):Tube,10,2.12f));
                art.Pipe(h,new Vector3(s*2.65f,6.58f,-17.68f),new Vector3(s*2.65f,6.58f,-3.26f),.31f,art.Metal);
            }
            Box("Служебная дверь",-2.47f,1.26f,-17.74f,1.38f,2.52f,.13f,art.Beam,true);
            Box("Жёлтая створка",-2.47f,1.19f,-17.66f,1.16f,2.38f,.06f,art.Amber);
            Box("Рама",-2.47f,1.65f,-17.62f,.6f,.68f,.04f,art.Metal);
            Box("Смотровое стекло",-2.47f,1.65f,-17.59f,.48f,.57f,.033f,art.Rubber);
            Box("Ручка",-2.82f,1.02f,-17.54f,.24f,.051f,.11f,art.Beam);
            IndustrialArt.Sign(h,"SERVICE",new Vector3(-2.47f,.84f,-17.615f),.048f,Color.black,180);
            for(int j=0;j<3;j++)
            {
                art.Pipe(h,new Vector3(-9.8f,4.23f+j*.14f,-17.71f),new Vector3(9.8f,4.23f+j*.14f,-17.71f),.074f,art.Beam);
                art.Pipe(h,new Vector3(3.43f+j*.14f,.22f,-17.73f),new Vector3(3.43f+j*.14f,4.23f,-17.73f),.071f,art.Metal);
            }
            art.Lamp(h,new Vector3(0,3,-5.7f),new Color(.84f,.89f,1),7,1.58f);
            art.Lamp(h,new Vector3(0,2.8f,-15.7f),color,6,1.12f);
        }

        void Specimen(Transform parent,Vector3 position,bool broken,float scale=1)
        {
            var t=IndustrialArt.Group(parent,broken?"Камера разгерметизирована":"Криостат",position);
            t.localScale=Vector3.one*scale;
            foreach(float y in new[]{.22f,2.86f})
            {
                art.Facet(t,"Затвор",new Vector3(0,y,0),new Vector3(1.69f,.44f,1.69f),art.Beam,true);
                art.Facet(t,"Индикатор",new Vector3(0,y,0),new Vector3(1.72f,.08f,1.72f),broken?art.Red:art.Green);
            }
            for(int j=-1;j<=1;j+=2)
            {
                art.Pipe(t,new Vector3(j*.67f,.23f,0),new Vector3(j*.67f,2.83f,0),.1f,art.Metal,true);
                art.Cable(t,new Vector3(j*.76f,2.94f,0),new Vector3(j*.97f,3.28f,.61f),.88f,.061f,art.Rubber);
            }
            if(broken)
            {
                art.Facet(t,"Остаток колбы",new Vector3(0,.61f,0),new Vector3(1.46f,.43f,1.46f),art.LabGlass(0),true);
                for(int j=0;j<5;j++)
                    art.Box(t,"Осколок",new Vector3(.32f*j-.65f,.55f,-.51f),new Vector3(.22f,.25f+j*.106f,.043f),art.LabGlass(0))
                        .transform.localRotation=Quaternion.Euler(12*j,11*j,26*j);
                return;
            }
            art.Facet(t,"Раствор",new Vector3(0,1.53f,0),new Vector3(1.48f,2.42f,1.48f),art.LabGlass(1),true);
            art.Facet(t,"Световой стол",new Vector3(0,.46f,0),new Vector3(1.36f,.063f,1.36f),art.Green);
            // Non-human, suspended, curled specimen with four trailing tendrils.
            art.Round(t,new Vector3(0,1.76f,0),new Vector3(.68f,.92f,.62f),art.Rubber).localRotation=Quaternion.Euler(12,0,-27);
            art.Round(t,new Vector3(.24f,2.19f,0),new Vector3(.45f,.37f,.51f),art.Beam);
            for(int j=0;j<4;j++)
                art.Cable(t,new Vector3((j-1.5f)*.1f,1.57f,0),new Vector3(-.44f+.19f*j,.95f,.25f),.34f,.074f,art.Rubber);
        }
    }
}
