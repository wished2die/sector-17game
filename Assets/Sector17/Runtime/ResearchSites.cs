using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        readonly HashSet<Vector2Int> researchCells=new HashSet<Vector2Int>();
        internal readonly List<Vector2Int> ResearchSites=new List<Vector2Int>();

        // Keep the original numbered sites and save keys. Use dry, unclaimed parcels along the approach.
        void PlanResearchSites()
        {
            var end=Sites.CellFor(SiteKind.Laboratory);
            int steps=Mathf.Clamp(Mathf.CeilToInt(end.magnitude*Size/680f),2,16);
            for(int n=1;n<steps;n++)
            {
                var ideal=Vector2Int.RoundToInt((Vector2)end*((float)n/steps));
                float best=float.MaxValue;
                Vector2Int selected=default;
                for(int dz=-6;dz<=6;dz++)for(int dx=-6;dx<=6;dx++)
                {
                    var c=ideal+new Vector2Int(dx,dz);
                    if(c.sqrMagnitude<36 || (c-end).sqrMagnitude<36 || Sites.Parcel(c)>=0)continue;
                    if(ResearchSites.Exists(other=>(c-other).sqrMagnitude<49))continue;
                    var p=new Vector2(c.x+.5f,c.y+.5f)*Size;
                    Sketch.Sample(p,out float water,out float road,out float rail);
                    if(road>-20 || rail>-36 || water>-40 || Sketch.Mountain(p)>.55f)continue;
                    if(SketchOccupied(p) || (TerrainVersion>=3 && SketchUrbanObstacle(p,14)))continue;
                    float score=dx*dx+dz*dz+.045f*Mathf.Abs(road+44);
                    if(score>=best)continue;
                    selected=c;best=score;
                }
                if(best==float.MaxValue)continue;
                researchCells.Add(selected);
                ResearchSites.Add(selected);
            }
        }

        void BuildResearchBunker(Transform site,string key,Vector2Int cell)
        {
            int number=ResearchSites.IndexOf(cell)+2;
            var shell=art.Paint("#797D79",.94f,0,Stock.Masonry);
            var shutters=art.Paint("#ABB1AA",.73f);
            var ochre=art.Paint("#E2A22B",.39f,0,Stock.Enamel);
            art.Box(site,"Заглублённый блок",new Vector3(0,1.66f,.33f),new Vector3(18,5.48f,9.12f),shell,true);
            art.Box(site,"Парапет",new Vector3(0,4.42f,0),new Vector3(18.64f,.38f,9.76f),art.Beam,true);
            art.Box(site,"Площадка",new Vector3(0,-.22f,-5.24f),new Vector3(6,.65f,3.8f),shell,true);
            for(int i=0;i<3;i++)
                art.Box(site,"Ступень",new Vector3(0,-.12f+i*.05f,-7.94f+i*.32f),new Vector3(5.8f,.25f,.32f),shell,true);
            foreach(int s in new[]{-1,1})
            {
                float x=s*5.9f;
                art.Box(site,"Крыло",new Vector3(x,1.6f,-4.78f),new Vector3(6.6f,4.83f,1.26f),shell,true);
                art.Box(site,"Козырёк",new Vector3(x,3.94f,-5.24f),new Vector3(6.95f,.48f,1.89f),art.Beam,true);
                art.Box(site,"Бронестекло",new Vector3(x,2.1f,-5.435f),new Vector3(5.72f,1.28f,.09f),art.Rubber);
                for(int j=-2;j<=2;j++)
                    art.Box(site,"Ламель",new Vector3(x+j*1.14f,2.1f,-5.54f),new Vector3(.13f,1.34f,.23f),art.Metal);
                art.Box(site,"Ребро",new Vector3(s*2.35f,2.5f,-4.8f),new Vector3(.66f,6.12f,2.16f),shell,true);
                art.Box(site,"Упор",new Vector3(s*1.84f,1.85f,-4.49f),new Vector3(.25f,3.93f,.46f),art.Beam,true);
                art.Box(site,"Створка",new Vector3(s*1.31f,1.71f,-4.36f),new Vector3(.86f,3.26f,.19f),shutters,true);
                art.Box(site,"Светильник",new Vector3(s,3.8f,-4.8f),new Vector3(1.33f,.081f,.23f),art.White);
                art.Pipe(site,new Vector3(x,4.53f,1),new Vector3(x,5.8f,1),.74f,art.Metal);
                art.Facet(site,"Дефлектор",new Vector3(x,5.82f,1),new Vector3(1,.28f,1),art.Beam);
                if(number%2==1 && s==1)
                    art.Pipe(site,new Vector3(x,4.55f,-2),new Vector3(x,8.5f,-2),.086f,art.Beam);
            }
            art.Box(site,"Монолит",new Vector3(0,4.66f,-4.54f),new Vector3(4.08f,2.76f,.86f),shell,true);
            art.FoundationMark(site,new Vector3(0,4.98f,-5.04f),.74f,art.Rubber);
            art.Box(site,"Люк",new Vector3(0,2.84f,-4.36f),new Vector3(1.76f,.99f,.19f),shutters,true);
            var door=art.Box(site,"Входная дверь",new Vector3(0,1.23f,-4.5f),new Vector3(1.76f,2.27f,.20f),ochre,true);
            art.Box(site,"Окно",new Vector3(0,1.68f,-4.618f),new Vector3(.54f,.44f,.03f),art.Rubber);
            IndustrialArt.Sign(site,"B1   /   "+number.ToString("00"),new Vector3(0,2.83f,-4.49f),.112f,Color.black);
            IndustrialArt.Sign(site,"LAB  ACCESS",new Vector3(5.9f,1,-5.43f),.131f,Color.white);
            art.Lamp(site,new Vector3(0,3.45f,-5.24f),new Color(.72f,.87f,1),6,1.8f);
            game.Attach(site,new Vector3(0,1.2f,-4.75f),"Войти в комплекс "+number.ToString("00"),
                ActionKind.Enter,key,"","",(int)SiteKind.Laboratory,door.GetComponent<Collider>());
        }
    }

    internal sealed partial class IndustrialArt
    {
        internal void FoundationMark(Transform parent,Vector3 center,float radius,Material material)
        {
            Vector3 At(float n,float scale)=>center+new Vector3(Mathf.Sin(n*Mathf.PI/12),Mathf.Cos(n*Mathf.PI/12),0)*radius*scale;
            for(int i=0;i<24;i++) Pipe(parent,At(i,1),At(i+1,1),radius*.105f,material);
            for(int i=0;i<24;i+=8)
            {
                Pipe(parent,At(i,1.17f),At(i,.32f),radius*.115f,material);
                foreach(int s in new[]{-1,1})Pipe(parent,At(i,.29f),At(i+s,.56f),radius*.106f,material);
            }
        }
    }
}
