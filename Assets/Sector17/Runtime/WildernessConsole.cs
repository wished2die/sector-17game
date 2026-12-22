
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Test aid: only chooses the nearest existing deterministic ruin, never creates one.
        string WildernessCommand(string[] args)
        {
            if (world == null || world.Sketch == null || world.TerrainVersion < 4)
                return "Развалины нового мира доступны в новой экспедиции.";
            if (Indoor) return "Выйдите на поверхность.";
            string type = args.Length == 1 ? "camp" : args[1];
            if (args.Length > 2) return "ruins [camp|house|farm|shelter|substation|car]";
            if(type=="car" || type=="wreck"){
                RoadWreckSite nearest=null;float best=float.PositiveInfinity;
                foreach(var candidate in world.RoadWreckSites){
                    if(candidate.Record!=null)continue;
                    var delta=candidate.Position-PlayerPosition;float distance=delta.x*delta.x+delta.z*delta.z;
                    if(distance<best){best=distance;nearest=candidate;}
                }
                if(nearest==null)return "В этом мире не осталось неисправных машин.";
                return PinWildernessTarget("Сломанная машина",nearest.Position);
            }
            WildernessKind kind; string label;
            switch (type)
            {
                case "camp": kind = WildernessKind.Firepit; label = "Погасший костёр"; break;
                case "house": kind = WildernessKind.Cottage; label = "Разрушенный дом"; break;
                case "farm": kind = WildernessKind.Farmstead; label = "Разрушенная ферма"; break;
                case "shelter": kind = WildernessKind.Shelter; label = "Заброшенное укрытие"; break;
                case "substation": kind = WildernessKind.Substation; label = "Развалины подстанции"; break;
                default: return "ruins [camp|house|farm|shelter|substation|car]";
            }
            if (!world.TryNearestWildernessRuin(PlayerPosition, kind, out var site, 24))
                return "Поблизости развалин такого типа нет. Попробуйте другой район.";
            var position = new Vector3(site.Center.x, world.Height(site.Center.x, site.Center.y), site.Center.y);
            return PinWildernessTarget(label,position);
        }

        string PinWildernessTarget(string label,Vector3 position)
        {
            atlasLast = world.Sketch;
            atlasPinLabel = label;
            atlasPinPosition = landmark = position;
            tracked = SiteKind.None;
            pinned = true;
            return "На визор закреплена цель: " + label + ". До неё " +
                Mathf.RoundToInt(Vector2.Distance(new Vector2(PlayerPosition.x, PlayerPosition.z),new Vector2(position.x,position.z))) +
                " м. Идите по стрелке. X " + Mathf.RoundToInt(position.x) + " Z " + Mathf.RoundToInt(position.z) + ".";
        }
    }
}
