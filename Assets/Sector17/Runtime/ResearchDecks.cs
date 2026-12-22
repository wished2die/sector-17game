using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        internal const float DeckRise=4.2f;
        readonly Transform[] decks=new Transform[4];
        internal int Storey(Vector3 at)=>Mathf.Clamp(Mathf.RoundToInt((at.y-root.position.y)/DeckRise),0,3);

        void BuildResearchFloors(Material floor)
        {
            BuildTransferHall();
            var amber=art.Paint("#DC9B41",.62f,.14f);
            var wall=art.Paint("#777D78",.84f,0,Stock.Masonry);
            for(int i=0;i<4;i++){
                var d=decks[i]=IndustrialArt.Group(root,"B1 · этаж "+(i+1),Vector3.up*(i*DeckRise));
                float from=i==0?-3:0;
                void Box(string name,float x,float y,float z,float w,float h,float l,Material m,bool solid=true)
                    =>art.Box(d,name,new Vector3(x,y,z),new Vector3(w,h,l),m,solid);
                Box("Коридор",0,-.17f,(14+from)*.5f,4.5f,.34f,14-from,floor);
                Box("Потолок коридора",0,3.18f,(14+from)*.5f,4.5f,.26f,14-from,art.Concrete);
                if(i==1||i==2)Box("Межэтажная стена",0,1.58f,0,4.52f,3.4f,.24f,wall);
                for(int s=-1;s<=1;s+=2){
                    art.Pipe(d,new Vector3(s*1.63f,2.77f,from),new Vector3(s*1.63f,2.77f,14),s<0?.29f:.22f,s<0?art.Amber:art.Metal);
                    Box("Торец лестницы",s*7.62f,2,16.42f,.21f,4.38f,4.92f,wall);
                }
                Box("Площадка",-.06f,-.15f,16.38f,3.22f,.30f,4.79f,floor);
                Box("Задняя стенка",0,2,18.79f,15.46f,4.4f,.23f,art.Concrete);
                Box("Номер пролёта",0,1.73f,18.62f,2.62f,2.8f,.08f,art.Beam,false);
                IndustrialArt.Sign(d,"0"+(i+1),new Vector3(0,2.03f,18.56f),.39f,Color.white);
                IndustrialArt.Sign(d,i==3?"АРХИВ  /  B2":"ВВЕРХ  >",new Vector3(0,1.1f,18.55f),.083f,new Color(1,.75f,.36f));
                if(i==3)IndustrialArt.Sign(d,"АРХИВ     /     ЛИФТ  B2",new Vector3(0,2.63f,.22f),.083f,Color.white,180);
                TubeLight(d,new Vector3(0,3.29f,16.45f),Tube,8);
                Box("Шахта", -4.64f,-.14f,16.37f,6,.28f,4.78f,floor);
                Box("Шкаф вытяжки",-4.72f,1.57f,16.48f,3.56f,3.14f,4.06f,art.Metal);
                for(int n=0;n<11;n++)Box("Жалюзи",-2.91f,.6f+.17f*n,16.4f,.12f,.082f,3.24f,art.Beam,false);
                if(i==0)Box("Под маршем",4.56f,-.14f,16.37f,6.04f,.28f,4.78f,floor);
                if(i==3){
                    Box("Верхний экран",4.52f,1.13f,15.24f,5.94f,2.26f,2.44f,wall);
                    Box("Ограждение",1.58f,.52f,15.24f,.15f,1.04f,2.44f,art.Beam);
                    Box("Крыша",0,3.72f,16.37f,15.38f,.25f,4.84f,wall);
                    continue;
                }
                if(i>0)Box("Перила пролёта",1.54f,.56f,16.4f,.12f,1.12f,.25f,amber);
                Box("Поворот",6.73f,DeckRise*.5f-.14f,16.37f,1.58f,.28f,4.78f,floor);
                for(int s=-1;s<=1;s+=2){
                    float z=s==1?15.19f:17.56f;
                    Vector3 On(float t)=>new Vector3(Mathf.Lerp(s==1?1.54f:5.95f,s==1?5.95f:1.54f,t),
                        (s==1?0:DeckRise*.5f)+DeckRise*.5f*t,z);
                    var ramp=art.Box(d,"Несущий марш",On(.5f)-Vector3.up*.121f,
                        new Vector3(Vector3.Distance(On(0),On(1))+.02f,.217f,2.32f),art.Beam,true);
                    ramp.transform.localRotation=Quaternion.Euler(0,0,s*Mathf.Atan2(DeckRise*.5f,4.41f)*Mathf.Rad2Deg);
                    for(int j=0;j<14;j++){
                        var p=On((j+.5f)/14);
                        art.Box(d,"Ступень",p,new Vector3(.316f,.111f,2.31f),floor);
                        art.Box(d,"Кромка",p+new Vector3(-s*.131f,.062f,0),new Vector3(.047f,.012f,2.3f),j%7==0?amber:art.Metal);
                    }
                    var side=Vector3.forward*(s*1.07f);
                    for(int j=0;j<6;j++)art.Box(d,"Стойка",On(j*.2f)+side+Vector3.up*.48f,new Vector3(.065f,1,.065f),art.Beam);
                    side+=Vector3.up;
                    art.Pipe(d,On(0)+side,On(1)+side,.074f,amber,true);
                }
                Box("Защита проёма",3.77f,1.56f,16.38f,4.38f,3.13f,.094f,art.Beam);
                Box("Фонарь",7.44f,4.34f,16.4f,.1f,.19f,1.48f,art.White,false);
                lights.Add(art.Lamp(d,new Vector3(6.71f,4.45f,16.37f),new Color(.83f,.71f,.53f),5.5f,1.6f));
            }
        }
    }
}
