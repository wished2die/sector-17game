using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly string[] FaunaTokens={"roe","deer","boar","wolf","fox","hare","sheep","pig","cow","goat","chicken","ram","rooster","hen"};
        static readonly string[] FaunaNames={"Косуля","Благородный олень","Кабан","Волк","Лисица","Заяц","Овцы и бараны","Домашняя свинья","Корова","Коза","Куры"};
        internal string WildlifeCommand(string[] args)
        {
            if(world==null||Indoor)return "Нужна открытая поверхность.";
            Vector3 p=PlayerPosition;
            if(world.InMetroBore(p)||p.y<world.Height(p.x,p.z)-5)return "В метро нет наземной фауны. Поднимись на поверхность.";
            if(args.Length>2)return "wildlife [roe|deer|boar|wolf|fox|hare|sheep|ram|pig|cow|goat|chicken|rooster|hen]";
            int wanted=args.Length<2?-1:System.Array.IndexOf(FaunaTokens,args[1]);
            int sex=-1;string specific=null;
            if(args.Length==2){
                if(args[1]=="ram"){wanted=(int)WildlifeSpecies.Sheep;sex=0;specific="Баран";}
                else if(args[1]=="rooster"){wanted=(int)WildlifeSpecies.Chicken;sex=0;specific="Петух";}
                else if(args[1]=="hen"){wanted=(int)WildlifeSpecies.Chicken;sex=1;specific="Курица";}
            }
            if(args.Length==2&&wanted<0)return "wildlife [roe|deer|boar|wolf|fox|hare|sheep|ram|pig|cow|goat|chicken|rooster|hen]";
            world.TickLandFauna(p,.012f);
            WildlifeAnimal nearest=null;float best=float.PositiveInfinity;
            foreach(var a in world.LandFauna){
                if((wanted>=0&&(int)a.Species!=wanted)||(sex==0&&a.Morph!=0)||(sex==1&&a.Morph==0))continue;
                float sq=(a.Root.position-p).sqrMagnitude;if(sq<best){best=sq;nearest=a;}
            }
            if(nearest!=null)return PinWildernessTarget((specific??FaunaNames[(int)nearest.Species])+" (последняя позиция)",nearest.Root.position);
            var here=new Vector2(p.x,p.z);
            var centre=new Vector2Int(Mathf.FloorToInt(p.x/ZoneWorld.FaunaDistrictSize),Mathf.FloorToInt(p.z/ZoneWorld.FaunaDistrictSize));
            WildlifeHome selected=default;
            for(int ring=0;ring<=10;ring++){
                for(int z=-ring;z<=ring;z++)for(int x=-ring;x<=ring;x++){
                    if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                    if(!world.TryFaunaHome(centre+new Vector2Int(x,z),out var h)||(wanted>=0&&(int)h.Species!=wanted))continue;
                    float d=(h.Center-here).sqrMagnitude;if(d<best){best=d;selected=h;}
                }
                if(best<ring*ring*ZoneWorld.FaunaDistrictSize*ZoneWorld.FaunaDistrictSize)break;
            }
            // If this animal lives on a farm, also check named villages when there is no
            // suitable nearby herd. This marks a real habitat; it never creates an animal.
            if(selected.Count<1&&wanted>=(int)WildlifeSpecies.Sheep&&world.IsSketch){
                foreach(var pt in world.Sites.Points){
                    if(pt.Place!=SketchPlace.Village&&pt.Place!=SketchPlace.Hamlet&&pt.Place!=SketchPlace.Refuge)continue;
                    var village=new Vector2((pt.Cell.x+.5f)*WorldLayout.ChunkSize,(pt.Cell.y+.5f)*WorldLayout.ChunkSize);
                    var district=new Vector2Int(Mathf.FloorToInt(village.x/ZoneWorld.FaunaDistrictSize),Mathf.FloorToInt(village.y/ZoneWorld.FaunaDistrictSize));
                    for(int z=-5;z<=5;z++)for(int x=-5;x<=5;x++){
                        if(!world.TryFarmFaunaHome(district+new Vector2Int(x,z),out var h)||(int)h.Species!=wanted)continue;
                        float d=(h.Center-here).sqrMagnitude;if(d<best){best=d;selected=h;}
                    }
                }
            }
            if(selected.Count<1)return "Подходящего места обитания поблизости нет.";
            Vector2 v=selected.Center;
            return PinWildernessTarget((specific??FaunaNames[(int)selected.Species])+(selected.Domestic?" (ферма)":" (место обитания)"),new Vector3(v.x,world.Height(v.x,v.y),v.y));
        }
    }
}