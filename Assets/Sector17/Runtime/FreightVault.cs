using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        Door shutter;
        Light siren;
        float openUntil, alarmUntil;
        internal bool Alarm => Time.time < alarmUntil;
        internal float DoorSeconds => Mathf.Max(0, openUntil - Time.time);

        void FieldNote(Transform room, Vector3 pos, int number)
        {
            bool tape = number == 10;
            var holder = IndustrialArt.Group(room, game.NoteName(number), pos);
            var sheet = art.Paint("#DBC89F", .31f, .20f);
            if (tape)
            {
                art.Box(holder,"Кассета",Vector3.zero,new Vector3(.35f,.078f,.24f),art.Beam);
                for (int i = -1; i <= 1; i+=2)
                    art.Facet(holder, "Катушка", new Vector3(i*.077f,.044f,.017f), new Vector3(.101f,.017f,.101f),sheet);
                art.Box(holder,"Метка",new Vector3(0,.044f,-.084f),new Vector3(.265f,.015f,.041f),art.Red);
            }
            else
            {
                art.Box(holder, "Лист", Vector3.zero, new Vector3(.338f,.014f,.26f),sheet);
                for (int i = -2; i < 3; i++)
                    art.Box(holder, "Строка", new Vector3(-.018f,.009f,.038f*i),new Vector3(.211f,.003f,.009f),art.Rubber);
                art.Box(holder,"Вкладка",new Vector3(.141f,.009f,.081f),new Vector3(.066f,.007f,.092f),art.Amber);
            }
            game.Attach(holder,Vector3.up*.123f,game.NoteName(number),ActionKind.Note,key+"/note/"+number,"","",number);
        }

        void BuildVault()
        {
            var pale = art.Paint("#9FA69E",.68f);
            var oxidised = art.Paint("#79402D",.46f);
            var orange = new Color(1,.41f,.19f);
            art.Box(root,"Стяжка",new Vector3(0,-.16f,10),new Vector3(13,.32f,26),art.Metal,true);
            // A raised, enclosed bay over 096 and its viewing lens. The opposite isolation
            // room, the rest of the freight deck, the doorways and player-scale props stay unchanged.
            const float bayLow=3.38f,bayLid=5.68f,bayX=1.35f;
            void Slab(float x0,float x1,float z0,float z1,float y)=>art.Box(root,"Перекрытие",
                new Vector3((x0+x1)*.5f,y,(z0+z1)*.5f),new Vector3(x1-x0,.32f,z1-z0),art.Concrete,true);
            Slab(-6.5f,bayX,-3,23,3.54f);Slab(bayX,6.5f,-3,3.20f,3.54f);
            Slab(bayX,6.5f,9.78f,23,3.54f);Slab(bayX,6.5f,3.20f,9.78f,bayLid);
            float top=bayLid+.16f,mid=(top+bayLow)*.5f,wallH=top-bayLow;
            foreach(float x in new[]{bayX,6.48f})
                art.Box(root,"Стена верхнего света",new Vector3(x,mid,6.49f),new Vector3(.13f,wallH,6.64f),art.Concrete,true);
            foreach(float z in new[]{3.21f,9.77f})
                art.Box(root,"Стена верхнего света",new Vector3(3.92f,mid,z),new Vector3(5.2f,wallH,.13f),art.Concrete,true);
            art.Box(root,"Стена входа",new Vector3(0,1.67f,-2.91f),new Vector3(13,3.44f,.24f),art.Metal,true);
            art.Box(root,"Транзитная камера",new Vector3(0,1.67f,22.94f),new Vector3(13,3.44f,.24f),pale,true);
            art.Portal(root,new Vector3(0,0,-2.54f),art.Green);
            IndustrialArt.Sign(root,"B2",new Vector3(0,1.54f,-2.56f),.15f,Color.white,180);
            game.Attach(root,new Vector3(0,1.21f,-2.40f),"Подняться на B2",ActionKind.Exit,key).Hold=1;
            for (int side = -1; side <= 1; side+=2)
            {
                art.Box(root,"Боковая стена",new Vector3(side*6.43f,1.71f,10),new Vector3(.25f,3.56f,26),art.Metal,true);
                art.Box(root,"Изолятор",new Vector3(side*3.94f,1.69f,12),
                    new Vector3(5.41f,3.47f,.46f),art.Concrete,true);
                art.Box(root,"Боковая створка",new Vector3(side*4.28f,1.65f,3.38f),
                    new Vector3(4.35f,3.47f,.24f),art.Metal,true);
                art.Box(root,"Разделитель",new Vector3(side*4.28f,1.65f,9.52f),
                    new Vector3(4.35f,3.47f,.24f),art.Metal,true);
                art.Pipe(root,new Vector3(side*1.78f,2.88f,-2.98f),new Vector3(side*1.78f,2.88f,22.96f),.21f,oxidised);
                art.Box(root,"Направляющая",new Vector3(side*1.03f,.006f,9.96f),
                    new Vector3(.084f,.014f,24.45f),art.Amber);
                for (int i = 0; i < 12; i++)
                {
                    float z = 3.68f + i*.50f;
                    art.Box(root, "Прутья", new Vector3(side * 2.15f, side==1?2.75f:1.7f, z), new Vector3(.085f,side==1?5.53f:3.43f,.085f), art.Beam, true);
                }
                art.Box(root,"Поручень",new Vector3(side*2.15f,1.03f,6.45f),new Vector3(.14f,.104f,6.22f),art.Beam);
                TubeLight(root,new Vector3(side*4,side==1?5.26f:3.16f,6.41f),orange,5);
                var inmate = Creature.Create(art,root,new Vector3(side*4.3f,.04f,6.15f),side == 1 ? "096" : "049");
                inmate.transform.localRotation = Quaternion.Euler(0,side * -90,0);
                Creatures.Add(inmate);
                IndustrialArt.Sign(root, side == 1 ? "SCP-096" : "SCP-049", new Vector3(side*3.8f,1.89f,3.24f),.092f,Color.white);
                art.Crate(root,new Vector3(side*4.85f,0,20.21f),true);
                game.Attach(root,new Vector3(side*4.85f,.48f,20.21f),"Резерв отдела",ActionKind.Supply,
                    key+"/supply/"+side,"",side==1?"sample":"serum");
            }
            for (int i = 0; i < 4; i++) TubeLight(root,new Vector3(0,3.25f,1.8f+i*6.12f),i>=2 ? Tube : orange,9);
            art.Arch(root,new Vector3(0,0,11.72f),1.37f,3.21f,art.Beam);
            for(int i=0;i<4;i++)
            {
                if(i==1){art.Truss(root,new Vector3(-2.58f,3.01f,6.2f),7.68f);art.Truss(root,new Vector3(3.92f,5.22f,6.2f),5.08f);}
                else art.Truss(root,new Vector3(0,3.01f,.4f+i*5.8f),12.8f);
                foreach(int side in new[]{-1,1})
                    art.Chain(root,new Vector3(side*1.84f,3.1f,.4f+i*5.8f),1.3f+i*.21f);
            }
            art.Box(root,"Верх шлюза",new Vector3(0,2.98f,12),new Vector3(2.77f,.94f,.48f),art.Metal,true);
            IndustrialArt.Sign(root,"B3    /    ШЛЮЗ",new Vector3(0,2.84f,11.7f),.061f,Color.white);
            var leaf = art.Box(root,"Гермодверь",new Vector3(0,1.27f,12),new Vector3(2.51f,2.56f,.31f),oxidised,true);
            shutter = new Door(leaf.transform,leaf.GetComponent<Collider>());
            doors.Add(shutter);
            art.WarningBand(root,new Vector3(0,2.56f,11.68f),2.16f,12);
            art.Box(root,"Пульт ввода",new Vector3(1.71f,1.19f,11.66f),new Vector3(.48f,.65f,.27f),art.Beam,true);
            for (int i = 0; i < 9; i++)
                art.Box(root,"Цифра",new Vector3(1.59f+i%3*.114f,1.064f+i/3*.106f,11.50f),new Vector3(.077f,.074f,.046f),pale);
            art.Box(root,"Лампа доступа",new Vector3(1.71f,1.396f,11.49f),new Vector3(.32f,.068f,.063f),art.Red);
            game.Attach(root,new Vector3(1.66f,1.22f,11.39f),"Считыватель B3",ActionKind.Keypad,key);
            art.Box(root,"Аварийный выпуск",new Vector3(-1.61f,1.36f,12.33f),new Vector3(.31f,.42f,.11f),art.Green);
            game.Attach(root,new Vector3(-1.56f,1.34f,12.46f),"Аварийный выпуск",ActionKind.Release,key);
            siren = art.Lamp(root,new Vector3(0,2.83f,10.95f),new Color(1,.09f,.025f),9,0);
            art.Bench(root,new Vector3(-2.87f,0,2.31f));
            FieldNote(root,new Vector3(-2.8f,.888f,2.04f),9);
            art.Bench(root,new Vector3(0,0,19));
            FieldNote(root,new Vector3(0,.92f,18.86f),10);
            art.Box(root,"Транзит",new Vector3(0,.019f,18.98f),new Vector3(7,.027f,6.41f),pale);
            IndustrialArt.Sign(root,"D-617",new Vector3(0,2.03f,22.78f),.28f,Color.white);
            var lens = IndustrialArt.Group(root,"Камера 04",new Vector3(2.1f,2.8f,16.33f));
            lens.LookAt(root.TransformPoint(new Vector3(0,.91f,19)));
            Feeds.Add(new SecurityFeed("Камера 04",lens));
            // 04 still opens on the freight door. After the breach the operator can
            // select the corridor camera; its sight line crosses a gap in the bars.
            var shy=Creatures.Find(c=>c && c.Code=="096");
            if(shy){
                Vector3 face=root.InverseTransformPoint(shy.Face);
                var cellCamera=IndustrialArt.Group(root,"Камера изолятора 02",
                    new Vector3(1.82f,Mathf.Clamp(face.y-.20f,1.34f,5.06f),6.44f));
                cellCamera.LookAt(shy.Face);
                art.Box(cellCamera,"Корпус",new Vector3(0,0,-.06f),new Vector3(.21f,.16f,.19f),art.Beam);
                var cellLens=IndustrialArt.Group(cellCamera,"Объектив",new Vector3(0,0,.065f));
                Feeds.Add(new SecurityFeed("Галерея · изолятор 02",cellLens));
            }
        }

        internal void UnlockVault(bool accepted)
        {
            if (accepted)
            {
                openUntil = Time.time + 12;
                alarmUntil = 0;
                shutter.Open = true;
            }
            else alarmUntil = Time.time + 8;
        }

        void UpdateVault(Vector3 player)
        {
            Vector3 local = player - root.position;
            bool occupied = Mathf.Abs(local.z-12) < .91f && Mathf.Abs(local.x) < 1.64f;
            foreach (var creature in Creatures)
                if (creature != null && Mathf.Abs(creature.Position.z-root.position.z-12) < .83f &&
                    Mathf.Abs(creature.Position.x-root.position.x)<1.64f) occupied = true;
            if (DoorSeconds == 0 && !occupied) shutter.Open = false;
            siren.intensity = Alarm ? 2 + 1.45f*Mathf.Sin(Time.time*11) : 0;
        }
    }
}
