using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        internal readonly string[] RoomFunctions=new string[16];
        internal readonly bool[] RoomDamage=new bool[16];
        internal readonly int[] RoomAccess=new int[8];
        internal Vector3 FloorPoint(Vector3 worldPoint)=>root.InverseTransformPoint(worldPoint);
    }

    internal sealed partial class SectorGame
    {
        bool labPlan;

        void LaboratoryMap()
        {
            Frame("План лаборатории","B1   /   ИССЛЕДОВАНИЯ");
            var point=interior.FloorPoint(PlayerPosition);
            int level=interior.Storey(PlayerPosition);
            bool stair=interior.AttachedLab&&point.z>=14;
            if(interior.AttachedLab){
                if(point.z<0&&level==3)point.z=57;
                else if(point.z>=14)point.z=13.95f+14*level;
                else if(point.z>=0)point.z+=14*level;
            }
            int current=stair || point.z<0 || point.z>=56 || Mathf.Abs(point.x)<2.24f?-1:
                2*Mathf.FloorToInt(point.z/7)+(point.x>0?1:0);
            Color danger=new Color(1,.39f,.21f);
            Fill(MapBox,new Color(.048f,.036f,.029f));
            var grid=new Color(.91f,.46f,.15f,.09f);
            for(int i=0;i<34;i++)Fill(new Rect(120+i*20,164,1,449),grid);
            for(int i=0;i<23;i++)Fill(new Rect(120,164+i*20,676,1),grid);
            Fill(new Rect(441,202,37,324),Signal);
            Fill(new Rect(443,204,33,320),Dark);
            Fill(new Rect(293,525,333,70),Signal);
            Fill(new Rect(295,527,329,66),Dark);
            Label(266,168,386,31,"АРХИВ ПРОТОКОЛОВ    /    ЛИФТ  B2",centered,Signal);
            int focus=current;
            if(interior.AttachedLab)for(int floor=0;floor<4;floor++){
                float y=440-floor*78;
                var tint=floor==level?Ink:Moss;
                Fill(new Rect(143,y,3,73),tint);
                Fill(new Rect(772,y,3,73),tint);
                if(floor==level)Fill(new Rect(147,y,624,73),new Color(.44f,.83f,.7f,.08f));
            }
            for(int i=0;i<16;i++)
            {
                int row=i/2;
                bool west=i%2==0;
                var r=new Rect(west?151:506,479-row*39,261,34);
                bool warn=interior.RoomDamage[i];
                Color c=current==i?Color.white:warn?danger:Signal;
                bool hover=r.Contains(Event.current.mousePosition);
                if(hover)focus=i;
                Fill(r,c);
                Fill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),hover || current==i?Edge:Dark);
                Fill(new Rect(west?r.xMax:478,r.center.y-1,29,2),c);
                bool locked=i%4==3 && !state.clearance[interior.RoomAccess[row]];
                string flag=i%4==0?"CAM":i%4==1?"PC":locked?"KEY":"";
                Label(r.x+9,r.y+2,208,29,(i+1).ToString("00")+"  "+interior.RoomFunctions[i],small,c);
                Label(r.x+214,r.y+2,46,29,flag,small,locked?danger:Moss);
            }
            Label(214,530,485,32,"ТРАНСПОРТНЫЙ ЗАЛ   /   ВЫХОД",centered,Moss);
            if(current<0)
            {
                float y=point.z<0?575:point.z>=56?209:515-point.z*39/7;
                Fill(new Rect(455,y-4,9,9),Color.white);
            }
            Label(828,164,322,37,interior.AttachedLab?"B1    /    ЭТАЖ  0"+(level+1)+"  ИЗ  04":"B1    /    16 КОМНАТ",text,Signal);
            string here=stair?"Лестница":point.z<0?"Транспортный зал":point.z>=56?"Архив протоколов":"Общий проход";
            Label(828,208,328,31,focus<0?here:(focus+1).ToString("00")+"   "+interior.RoomFunctions[focus],text,Ink);
            if(focus>=0)
            {
                Label(828,248,316,28,Interior.Departments[interior.RoomAccess[focus/2]],text,Moss);
                bool warn=interior.RoomDamage[focus];
                Label(828,283,318,32,warn?"ПОВРЕЖДЕНИЕ СЕКЦИИ":"ШТАТНЫЙ КОНТУР",small,warn?danger:Moss);
            }
            Label(828,345,325,146,"CAM   Камера с записью\nPC    Терминал архива\nKEY   Требуется допуск\n\n"+
                (interior.AttachedLab?"По четыре комнаты на этаже.\nЛестница за второй парой.":"Белый    Ваше положение\nКрасный  Авария"),small,Ink);
            if(Button(826,506,320,45,"Карта Зоны"))labPlan=false;
            if(Button(826,568,320,45,$"Закрыть [{GameKeys.Label(KeyCode.N)}]"))Open(null);
        }
    }
}
