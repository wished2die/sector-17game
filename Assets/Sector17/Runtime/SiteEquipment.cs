using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        internal void SiteEquipment(Transform site, SiteKind kind, float width, float depth, float height, bool home)
        {
            float front = -depth * .5f;
            float edge = width * .5f;
            var rust = Paint("#91482F", .7f);
            var steel = Paint("#788580", .7f);
            var ivory = Paint("#D0CBB0", .48f);
            if(kind!=SiteKind.Store)
                Gatehouse(site,edge,front,height,home || kind==SiteKind.Laboratory || kind==SiteKind.Outpost);
            if (home || kind == SiteKind.Laboratory)
            {
                var tower = Group(site, "Радиомачта", new Vector3(edge - 1.68f, height, 1.4f));
                for (int i = 0; i < 3; i++)
                {
                    float angle = 120 * i * Mathf.Deg2Rad;
                    Vector3 leg = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    Vector3 next = Quaternion.Euler(0, 120, 0) * leg;
                    Pipe(tower, leg, leg * .23f + Vector3.up * 9, .133f, steel);
                    for (int j = 0; j < 5; j++)
                    {
                        Vector3 bottom = leg * (1 - .153f * j) + Vector3.up * (j * 1.8f);
                        Vector3 top = next * (1 - .153f * (j + 1)) + Vector3.up * ((j + 1) * 1.8f);
                        Pipe(tower, bottom, top, .093f, j % 2 == 0 ? rust : steel);
                        Pipe(tower, bottom, next * (1 - .153f * j) + Vector3.up * (j * 1.8f), .076f, steel);
                    }
                }
                Pipe(tower, Vector3.up * 8.67f, Vector3.up * 11.6f, .086f, Metal);
                Facet(tower, "Красный огонь", Vector3.up * 11.43f, new Vector3(.26f,.39f,.26f), Red);
                Cable(site, new Vector3(edge - 1.68f, height + 5.4f, 1.4f), new Vector3(-edge, height + .6f, 0), 2.26f, .055f, Rubber);
                for(int s=-1;s<=1;s+=2)
                {
                    // Keep the starter car and its saved parking position clear of the pole.
                    var post=new Vector3(s*(edge+4.4f),0,front-(home?2.36f:5f));
                    Pipe(site,post-Vector3.up*.55f,post+Vector3.up*6.86f,.18f,Beam,true);
                    Box(site,"Траверса",post+Vector3.up*6.38f,new Vector3(.16f,.14f,2.1f),Metal,true);
                    for(int i=-1;i<=1;i++)
                    {
                        var top=post+new Vector3(0,6.52f,i*.79f);
                        Facet(site,"Изолятор",top,new Vector3(.14f,.22f,.14f),ivory);
                        Cable(site,top,new Vector3(s*edge,height+.17f,i*.79f),.65f+.27f*i,.041f,Rubber);
                    }
                }
                if (home)
                {
                    Sign(site, "СДАТЬ ОБРАЗЦЫ", new Vector3(0, 1.97f, 1.76f), .053f, new Color(.57f,.98f,.77f));
                    Lamp(site, new Vector3(0,3.01f,-.5f), new Color(.54f,.78f,.75f), 8, 2.4f);
                    Bench(site, new Vector3(-4.74f,.12f,2.77f));
                }
            }
            if (kind == SiteKind.Factory)
            {
                for (int i = 0; i < 3; i++)
                {
                    var vent = new Vector3(-5 + i * 4.26f, 0, depth * .35f);
                    float chimney = 12 + i * 3.2f;
                    Pipe(site, vent, vent + Vector3.up * chimney, 1.58f, rust,true);
                    for (int j = 0; j < 2; j++)
                        Facet(site, "По́яс трубы", vent + Vector3.up * (chimney - j * 2.2f - .92f), new Vector3(1.34f,.78f,1.34f), ivory);
                    Facet(site, "Оголовок", vent + Vector3.up * chimney, new Vector3(1.51f,.54f,1.51f), Beam);
                }
                Pipe(site, new Vector3(-7,1,front - .51f), new Vector3(-7,5.51f,front - .51f), .5f, rust,true);
                Pipe(site, new Vector3(-7,1,front - .51f), new Vector3(-3.48f,1,front - .51f), .48f, rust,true);
                Wheel(site, new Vector3(-4.2f,1,front - .95f), .38f, Amber);
            }
            if (kind == SiteKind.Store)
            {
                Box(site, "Козырёк", new Vector3(0,2.99f,front-1.6f), new Vector3(8.43f,.15f,3.32f), Amber, true);
                for (int side = -1; side <= 1; side += 2)
                {
                    Facet(site, "Опора", new Vector3(3.84f * side,1.48f,front-2.95f), new Vector3(.19f,3,.19f), rust, true);
                    for (int i = 0; i < 3; i++)
                        Box(site, "Парковка", new Vector3((3.45f + 2.92f * i) * side,.037f,front - 6.1f),
                            new Vector3(.125f,.022f,4.78f), ivory);
                }
                return;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var sidePanel = Group(site, "Вентиляция", new Vector3(side * (edge - 2.13f), 2.25f, front - .39f));
                Box(sidePanel, "Корпус", Vector3.zero, new Vector3(2.26f, .95f, .23f), Beam,true);
                for (int i = -2; i <= 2; i++)
                    Box(sidePanel, "Жалюзи", new Vector3(0, .15f * i, -.14f), new Vector3(2,.091f,.16f), steel)
                        .transform.localRotation = Quaternion.Euler(-33,0,0);
                if (kind == SiteKind.Factory && side == -1) continue;
                var bollard = new Vector3(2.05f * side, .39f, front - 2.28f);
                Facet(site, "Ограничитель", bollard, new Vector3(.21f,.80f,.21f), Amber, true);
                Facet(site, "Полоса", bollard + Vector3.up * .17f, new Vector3(.22f,.13f,.22f), Beam);
            }
            if (kind == SiteKind.Pump)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = 4.14f + i * .92f;
                    Pipe(site, new Vector3(x, .12f, -9.83f), new Vector3(x, .12f, -.06f), .58f, rust,true);
                    Wheel(site, new Vector3(x,.53f,-7.12f), .27f, Amber);
                }
            }
            if (home || kind == SiteKind.Outpost)
            {
                // The first tree is harvested from the south. Keep the fence and its
                // concrete footing on the building side of the tree and parking bay.
                float z = front - (home?3.4f:6.24f);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int n = 0; n < 4; n++)
                    {
                        float x = (n * 2.7f + 2.95f) * side;
                        Pipe(site, new Vector3(x, -.28f, z), new Vector3(x, 2.27f, z), .114f, Metal,true);
                        if (n == 0) continue;
                        for (int l = 0; l < 4; l++)
                            Cable(site, new Vector3(x,.69f + .44f * l,z), new Vector3(x - side * 2.7f,.69f + .44f * l,z), .12f,.029f,Beam);
                    }
                    ZoneWorld.FenceBlocker(site,new Vector3(side*7f,.995f,z),new Vector3(8.21f,2.18f,.12f));
                    var barrier = new Vector3(side * 5.23f,.47f,z + .53f);
                    Box(site, "Бетонный отбойник", barrier, new Vector3(4.64f,.94f,.57f), Concrete, true);
                    WarningBand(site, barrier + new Vector3(0,.15f,-.3f), 4.14f, 14);
                }
            }
        }

        internal void Bench(Transform parent, Vector3 basePoint)
        {
            Box(parent, "Столешница", basePoint + Vector3.up * .79f, new Vector3(2.16f,.12f,.94f), Metal, true);
            for (int side = -1; side <= 1; side += 2)
                Box(parent, "Опоры стола", basePoint + new Vector3(side * .91f,.38f,0), new Vector3(.097f,.77f,.76f), Beam, true);
            for (int i = 0; i < 3; i++)
                Box(parent, "Папка", basePoint + new Vector3(.27f,.88f + i * .033f,.05f), new Vector3(.38f,.031f,.31f),
                    i == 1 ? Amber : Concrete).transform.localRotation = Quaternion.Euler(0, 9 * i, 0);
            Pipe(parent, basePoint + new Vector3(-.66f,.84f,.13f), basePoint + new Vector3(-.66f,1.34f,.13f), .069f, Beam);
            Cone(parent, basePoint + new Vector3(-.65f,1.34f,.11f), new Vector3(.38f,.26f,.38f), Metal);
            Lamp(parent, basePoint + new Vector3(-.65f,1.14f,.07f), new Color(1,.75f,.49f), 2.1f, 1.23f);
        }
    }
}
