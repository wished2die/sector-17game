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

        void BuildVault()=>BuildContainmentVault();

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
            siren.intensity = HdrpWorldLighting.Candela(Alarm ? 2 + 1.45f*Mathf.Sin(Time.time*11) : 0);
        }
    }
}
