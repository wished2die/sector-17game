using System;
using System.Collections.Generic;
using System.Text;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static readonly string[] ArsenalGroups={"pistols","smgs","shotguns","rifles","snipers","machineguns","bows","tools","heavy","ammo"};

        static string ArsenalGroup(RangedItem item)
        {
            switch(item.Family)
            {
                case RangedFamily.Pistol: case RangedFamily.Revolver: return "pistols";
                case RangedFamily.Smg: return "smgs";
                case RangedFamily.Shotgun: return "shotguns";
                case RangedFamily.Rifle: return "rifles";
                case RangedFamily.Sniper: return "snipers";
                case RangedFamily.MachineGun: return "machineguns";
                case RangedFamily.Bow: case RangedFamily.Crossbow: return "bows";
                case RangedFamily.Launcher: case RangedFamily.FireProjector: return "heavy";
                default: return "tools";
            }
        }

        string ArsenalCommand(string[] args)
        {
            if(args.Length==1 || args.Length==2&&args[1]=="help")
                return "Арсенал Зоны · "+RangedCatalog.All.Count+" моделей\n"+
                       "arsenal pistols / smgs / shotguns / rifles / snipers\n"+
                       "arsenal machineguns / bows / tools / heavy / ammo\n"+
                       "Tab дописывает категорию. Для теста: creative on, затем give <код>.";
            if(args.Length!=2||Array.IndexOf(ArsenalGroups,args[1])<0)
                return "Неизвестный раздел. Введите arsenal для списка.";
            var rows=new List<string>();
            if(args[1]=="ammo"){
                var known=new HashSet<int>();
                foreach(var item in RangedCatalog.All)
                    if(RangedCatalog.IsAmmo(item.Ammo)&&known.Add(item.Ammo))
                        rows.Add(Supplies.Id[item.Ammo]);
            } else {
                foreach(var item in RangedCatalog.All)
                    if(ArsenalGroup(item)==args[1])rows.Add(item.Label+" ["+item.Code+"]");
            }
            var output=new StringBuilder("Арсенал · "+args[1]+(args[1]=="ammo"?"   /   Коды для give":"   /   Код для give в квадратных скобках"));
            int cols=args[1]=="ammo"?4:2;
            for(int i=0;i<rows.Count;i++)
                output.Append(i%cols==0?"\n":"   ·   ").Append(rows[i]);
            return output.ToString();
        }
    }
}