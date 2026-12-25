using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        static readonly Color[] Paper =
        {
            new Color(.132f,.108f,.084f), new Color(.094f,.148f,.157f),
            new Color(.261f,.142f,.088f), new Color(.174f,.145f,.111f)
        };

        // This is a sample of the same continuous height field, including leveled sites.
        internal void Survey(Texture2D target, Vector3 focus, int meters, bool drawGrid = true)
        {
            int w=target.width, h=target.height;
            var previousRow = new int[w];
            var pixels = new Color32[w*h];
            float previousHeight=0;
            for (int j=0;j<h;j++)
            for (int i=0;i<w;i++)
            {
                float x=focus.x+(i-w*.5f)*meters, z=focus.z+(j-h*.5f)*meters;
                float elevation=Height(x,z);
                int contour=Mathf.FloorToInt(elevation / 1.65f);
                int previous=Mathf.FloorToInt(previousHeight / 1.65f);
                bool ridge=(i>0 && contour!=previous) || (j>0 && contour!=previousRow[i]);
                float slope=i==0?0:Mathf.Clamp((elevation-previousHeight)/meters,-.45f,.45f);
                float speckle=(WorldLayout.Hash(seed,i,j,811)%16)*.005f;
                Color surface=Paper[BiomeIndex(x,z)] * (1.03f + elevation*.037f + slope*.63f + speckle);
                if (ridge) surface=Color.Lerp(surface,new Color(.92f,.51f,.21f),.32f);
                if (drawGrid && (Mathf.Repeat(x,48*meters)<meters || Mathf.Repeat(z,48*meters)<meters))
                    surface=Color.Lerp(surface,new Color(.93f,.58f,.29f),.18f);
                surface.a=1;
                pixels[i+w*j]=surface;
                previousRow[i]=contour;
                previousHeight=elevation;
            }
            target.SetPixels32(pixels);
            target.Apply();
        }
    }

    internal sealed partial class SectorGame
    {
        struct ChartMark
        {
            internal SiteKind Kind;
            internal Vector3 World;
            internal Vector2 Point;
        }

        static readonly string[] SiteLabels =
            { "Пост", "Лаборатория", "Магазин", "Химический цех", "Блокпост", "Термальное поле", "Насосная" };
        static readonly string[] Symbols = { "17", "Л", "М", "Х", "Б", "Т", "Н" };
        static readonly Color[] Marks = { Moss,Signal,new Color(.48f,.78f,.98f),new Color(.97f,.58f,.39f),
            new Color(.87f,.82f,.62f),new Color(.94f,.50f,.46f),new Color(.69f,.70f,.94f) };
        readonly List<ChartMark> chartMarks = new List<ChartMark>();
        static readonly Rect MapBox = new Rect(119,163,680,452);
        Texture2D mapImage;
        int mapMeters=1;
        bool pinned;
        Vector3 ExteriorPoint => metroRiding?MetroMapPosition:previous.Count==0?PlayerPosition:previous[0].Position;

        Vector2 Plot(Vector3 point)
        {
            var delta=point-ExteriorPoint;
            return MapBox.center + new Vector2(delta.x,-delta.z)*(2f/mapMeters);
        }

        void Chart()
        {
            if(world.Sketch!=null){SketchChart();return;}
            if (mapImage==null) mapImage=new Texture2D(340,226,TextureFormat.RGBA32,false)
                { name="Карта Сектора 17",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
            world.Survey(mapImage,ExteriorPoint,mapMeters);
            chartMarks.Clear();
            Vector2Int center=world.Coordinate(ExteriorPoint);
            int radius=mapMeters*4+1;
            for (int x=center.x-radius;x<=center.x+radius;x++)
            for (int z=center.y-radius;z<=center.y+radius;z++)
            {
                SiteKind kind=WorldLayout.Site(state.seed,x,z);
                if (kind==SiteKind.None && (!world.HasStarterBase||x!=0||z!=0)) continue;
                Vector3 p=kind==SiteKind.None ? world.Post : world.SiteCenter(x,z);
                Vector2 pixel=Plot(p);
                if (!MapBox.Contains(pixel)) continue;
                pixel.x=Mathf.Clamp(pixel.x,MapBox.x+14,MapBox.xMax-14);
                pixel.y=Mathf.Clamp(pixel.y,MapBox.y+14,MapBox.yMax-14);
                chartMarks.Add(new ChartMark{Kind=kind,World=p,Point=pixel});
            }
        }

        void TerrainMapScreen()
        {
            if(location==Location.Laboratory && interior!=null)
            {
                if(labPlan){LaboratoryMap();return;}
                if(Button(502,14,276,36,"Показать план этажа B1"))labPlan=true;
            }
            if(world.Sketch!=null){SketchMapScreen();return;}
            Frame("Карта Зоны","МАСШТАБ   /   "+340*mapMeters+" × "+226*mapMeters+" м");
            GUI.DrawTexture(MapBox,mapImage);
            var me=ExteriorPoint;
            var dest=NavigationPoint;
            Vector2 line=Plot(dest)-MapBox.center;
            if (line.magnitude>7)
            {
                float fraction=Mathf.Min(1,Mathf.Min(333/(.01f+Mathf.Abs(line.x)),219/(.01f+Mathf.Abs(line.y))));
                Vector2 end=MapBox.center+line*fraction;
                Segment(MapBox.center,end,1.8f,Signal);
                if (fraction < 1) Fill(new Rect(end.x-4,end.y-4,9,9),Signal);
            }
            int hover=-1;
            for (int i=0;i<chartMarks.Count;i++)
            {
                var mark=chartMarks[i];
                Vector2 p=mark.Point;
                int index=(int)mark.Kind;
                float radius=mapMeters==4?11:13;
                var area=new Rect(p.x-radius,p.y-radius,2*radius,2*radius);
                bool selected=(dest-mark.World).sqrMagnitude<1;
                if (area.Contains(Event.current.mousePosition)) hover=i;
                Fill(area,hover==i?Color.white:Marks[index]);
                if (!selected) Fill(new Rect(area.x+2,area.y+2,area.width-4,area.height-4),Dark);
                Label(p.x-14,p.y-14,27,26,Symbols[index],centered,selected?Dark:Marks[index]);
                if (GUI.Button(area,GUIContent.none,GUIStyle.none))
                {
                    pinnedWarBase=-1;pinned=true;
                    tracked=mark.Kind;
                    landmark=mark.World;
                    Sound("relay",.27f);
                }
            }
            DrawWarBaseMarkers(false);
            float angle=(previous.Count==0 ? yaw : previous[0].Yaw)*Mathf.Deg2Rad;
            Vector2 nose = new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
            Vector2 side = new Vector2(-nose.y,nose.x);
            var c=MapBox.center;
            for(int i=-1;i<=1;i+=2)
                Segment(c+nose*12,c-nose*6+i*side*7,3,Ink);
            Fill(new Rect(c.x-2,c.y-2,4,4),Ink);
            Label(127,168,28,32,"С",centered);
            Fill(new Rect(138,580,96,3),Ink);
            Label(136,585,109,23,48*mapMeters+" м",small,Ink);
            Label(827,161,320,31,"Цель    "+NavigationText,text,Signal);
            Label(827,199,320,27,"X "+Mathf.RoundToInt(me.x)+"   Z "+Mathf.RoundToInt(me.z)+
                "    /    "+Mathf.RoundToInt(line.magnitude*.5f*mapMeters)+" м",small);
            Label(827,236,328,52,"Нажмите на метку, чтобы закрепить её на визоре.",body);
            for (int i=0;i<Symbols.Length;i++)
            {
                float y=306+i*29;
                Label(825,y,30,27,Symbols[i],centered,Marks[i]);
                Label(865,y+1,275,26,SiteLabels[i],text,hover>=0 && chartMarks[hover].Kind==(SiteKind)i?Signal:Ink);
            }
            for(int i=0;i<3;i++)
            {
                int scale=1<<i;
                if (Button(826+i*110,523,102,34,340*scale+" м",mapMeters==scale))
                {
                    mapMeters=scale;
                    Chart();
                }
            }
            if (Button(826,569,154,46,$"Планшет [{GameKeys.Label(KeyCode.K)}]")) Open(Panel.Tablet);
            if (Button(990,569,158,46,$"Закрыть [{GameKeys.Label(KeyCode.N)}]")) Open(null);
        }
    }
}
