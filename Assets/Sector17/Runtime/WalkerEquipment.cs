using UnityEngine;

namespace Sector17
{
    internal sealed partial class Creature
    {
        void PressureSuit(IndustrialArt art,float h,float w,Material suit)
        {
            var strap=art.Rubber;
            var trim=art.Paint("#BF943E",.61f);
            var glass=art.Paint("#223C44",.09f,0,Stock.Enamel);
            var steel=art.Paint("#656461");
            var hood=IndustrialArt.Group(shell,"Изолирующий шлем",Vector3.up*(h*.911f));
            art.Round(hood,Vector3.zero,new Vector3(.449f,.403f,.43f),suit);
            art.Facet(hood,"Горловина",Vector3.down*.166f,new Vector3(.41f,.099f,.417f),strap);
            art.Round(hood,new Vector3(0,.01f,.111f),new Vector3(.464f,.324f,.341f),strap);
            art.Round(hood,new Vector3(0,.029f,.159f),new Vector3(.396f,.217f,.275f),glass);
            art.Pipe(hood,new Vector3(-.133f,.067f,.249f),new Vector3(.041f,.097f,.264f),.014f,art.Paint("#91A694"));
            art.Facet(hood,"Клапан",new Vector3(0,-.096f,.247f),new Vector3(.126f,.092f,.126f),steel)
                .transform.localRotation=Quaternion.Euler(90,0,0);
            for(int i=-2;i<=2;i++)
                art.Box(hood,"Решётка",new Vector3(i*.019f,-.096f,.294f),
                        new Vector3(.009f,.084f-.019f*Mathf.Abs(i),.012f),strap);
            art.Box(shell,"Спинка",new Vector3(0,.69f*h,-.16f),new Vector3(.42f,.47f,.125f),strap);
            for(int s=-1;s<=1;s+=2)
            {
                art.Facet(hood,"Фильтр",new Vector3(.144f*s,-.092f,.17f),new Vector3(.11f,.134f,.11f),strap)
                    .transform.localRotation=Quaternion.Euler(71,43*s,0);
                art.Pipe(hood,new Vector3(.169f*s,-.101f,.20f),new Vector3(.181f*s,-.107f,.216f),.117f,trim);
                var valve=new Vector3(.186f*s,-.112f,.222f);
                art.Pipe(hood,valve,valve+new Vector3(.017f*s,-.009f,.018f),.087f,strap);
                art.Pipe(hood,new Vector3(.195f*s,.015f,.071f),new Vector3(.239f*s,.015f,.071f),.117f,steel);
                art.Cable(hood,new Vector3(.17f*s,-.113f,.184f),new Vector3(.19f*s,-.054f,-.106f),.16f,.027f,strap);
                art.Box(shell,"Клапан подсумка",new Vector3(s*w*.361f,h*.538f,.177f),new Vector3(.151f,.049f,.026f),steel);
                art.Box(shell,"Пряжка",new Vector3(s*w*.361f,h*.521f,.189f),new Vector3(.032f,.037f,.014f),trim);
                var tank=IndustrialArt.Group(shell,"Баллон",new Vector3(s*.121f,.709f*h,-.295f));
                art.Facet(tank,"Корпус",Vector3.zero,new Vector3(.206f,h*.31f,.206f),trim);
                art.Facet(tank,"Вентиль",Vector3.up*h*.166f,new Vector3(.073f,.091f,.073f),steel);
                for(int j=-1;j<=1;j+=2)
                    art.Facet(tank,"Стяжка",Vector3.up*h*.088f*j,new Vector3(.216f,.056f,.216f),strap);
                art.Cable(shell,new Vector3(s*.12f,h*.867f,-.292f),new Vector3(s*.205f,h*.87f,0),.09f,.04f,strap);
                var harness=art.Box(shell,"Разгрузка",new Vector3(s*w*.287f,h*.683f,.132f),
                    new Vector3(.069f,h*.281f,.052f),strap).transform;
                harness.localRotation=Quaternion.Euler(-4,0,-s*12);
                art.Box(shell,"Застёжка",new Vector3(s*w*.324f,h*.732f,.164f),new Vector3(.084f,.059f,.026f),steel);
                art.Box(shell,"Подсумок",new Vector3(s*w*.361f,h*.522f,.121f),new Vector3(.143f,.125f,.111f),art.Beam);
                art.Pipe(shell,new Vector3(s*.185f,.805f*h,-.379f),new Vector3(-s*.193f,.57f*h,-.384f),.048f,strap);
            }
            art.Box(shell,"Нагрудный ремень",new Vector3(0,.671f*h,.164f),new Vector3(w*.658f,.046f,.024f),strap);
            art.Rosette(shell,new Vector3(0,.676f*h,.19f),.068f,false).localRotation=Quaternion.Euler(0,180,0);
        }

        void Reinforce(IndustrialArt art,float h,float w)
        {
            var trim=art.Paint("#A6804F",.73f);
            art.Facet(shell,"Горжет",new Vector3(0,h*.835f,0),new Vector3(w*1.073f,.14f,.497f),art.Beam);
            art.Facet(shell,"Кромка",new Vector3(0,h*.866f,0),new Vector3(w*1.092f,.027f,.505f),trim);
            for(int i=-2;i<=2;i++)
            {
                float x=.056f*i;
                art.Box(shell,"Ребро забрала",new Vector3(x,h*.918f,.241f),new Vector3(.019f,.133f,.021f),art.Rubber);
            }
            for(int j=0;j<3;j++)
            {
                var plate=new Vector3(0,h*(.552f+j*.059f),.253f);
                art.Box(shell,"Ламель",plate,new Vector3(w*(.764f+j*.068f),.116f,.05f),j==2?art.Metal:art.Beam)
                    .transform.localRotation=Quaternion.Euler(-11,0,0);
                for(int s=-1;s<=1;s+=2)
                    art.Round(shell,plate+new Vector3(s*w*.33f,0,.033f),Vector3.one*.031f,trim);
            }
            art.Rosette(shell,new Vector3(0,h*.723f,.29f),.098f,true).localRotation=Quaternion.Euler(0,180,0);
        }
    }
}
