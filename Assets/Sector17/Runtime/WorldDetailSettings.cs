using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const float FullTerrainRange=57500, FullStructureRange=26250;
        internal static float ViewRange=>Mathf.Clamp(PlayerPrefs.GetFloat("s17.world.terrain",FullTerrainRange),800,FullTerrainRange);
        internal static int GrassRange=>Mathf.Clamp(PlayerPrefs.GetInt("s17.world.grass",2),0,2);
        internal static int TreeRange=>Mathf.Clamp(PlayerPrefs.GetInt("s17.world.trees",6),3,9);
        internal static float StructureRange=>Mathf.Clamp(PlayerPrefs.GetFloat("s17.world.structures",FullStructureRange),400,FullStructureRange);

        internal void RefreshWorldDetail()
        {
            canopyOrigin=urbanFarCell=new Vector2Int(int.MinValue,int.MinValue);
            SetGrassVisibility();
        }
    }

    internal sealed partial class SectorGame
    {
        bool worldDetailSettings;

        void WorldDetailSettings()
        {
            Frame("Дальность прорисовки","НАСТРОЙКИ ЗОНЫ");
            void Quality(string title,string key,float value,float min,float max,int snap,bool tiles=false)
            {
                int row=title=="Рельеф"?0:title=="Трава"?1:title=="Деревья"?2:3;
                int y=176+row*69;
                Label(122,y,301,34,title);
                float current=tiles?value:Mathf.Log(value);
                float selected=GUI.HorizontalSlider(new Rect(426,y+8,488,23),current,tiles?min:Mathf.Log(min),tiles?max:Mathf.Log(max));
                int next=Mathf.RoundToInt(value);
                if(!Mathf.Approximately(selected,current))
                {
                    float distance=tiles?selected:Mathf.Exp(selected);
                    next=Mathf.Clamp(Mathf.RoundToInt(distance/snap)*snap,(int)min,(int)max);
                    if(!Mathf.Approximately(value,next)){
                        if(tiles)PlayerPrefs.SetInt(key,next);
                        else PlayerPrefs.SetFloat(key,next);
                        if(world!=null)world.RefreshWorldDetail();
                        if(started && !Indoor && world!=null)eye.farClipPlane=world.DrawDistance(noclipActive);
                    }
                }
                Label(949,y,166,32,(tiles?next*48:next)+" м"+(title=="Трава"&&next==0?" + своя зона":""),small);
            }
            Quality("Рельеф","s17.world.terrain",ZoneWorld.ViewRange,800,ZoneWorld.FullTerrainRange,100);
            Quality("Трава","s17.world.grass",ZoneWorld.GrassRange,0,2,1,true);
            Quality("Деревья","s17.world.trees",ZoneWorld.TreeRange,3,9,1,true);
            Quality("Постройки","s17.world.structures",ZoneWorld.StructureRange,400,ZoneWorld.FullStructureRange,50);
            DrawCompactHudSetting();
            if(Button(122,567,206,48,"Назад",true)){worldDetailSettings=false;PlayerPrefs.Save();}
        }
    }
}
