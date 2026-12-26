using System;
namespace Sector17
{
    internal enum FactionNpcRole : byte { Legacy, Scientist, Heavy, Mtf }
    /// <summary>Stable role derivation from authoritative existing squad/member IDs. No saved or networked identity change.</summary>
    internal static class FactionNpcRoles
    {
        internal static FactionNpcRole For(int side,int squad,int member)
        {
            if(side!=0 || squad<0 || squad>1 || member<0 || member>1)return FactionNpcRole.Legacy;
            return member==1?FactionNpcRole.Heavy:squad==0?FactionNpcRole.Scientist:FactionNpcRole.Mtf;
        }
        internal static string Resource(FactionNpcRole role)=>role switch{
            FactionNpcRole.Scientist=>"Sector17/Factions/Scientist",
            FactionNpcRole.Heavy=>"Sector17/Factions/Heavy",
            FactionNpcRole.Mtf=>"Sector17/Factions/Mtf",_=>null};
        internal static string Label(FactionNpcRole role)=>role switch{
            FactionNpcRole.Scientist=>"Научный сотрудник",
            FactionNpcRole.Heavy=>"Тяжёлый сотрудник",
            FactionNpcRole.Mtf=>"Мобильная оперативная группа",_=>""};
        // The shared squad pool remains 0–100. The second member stays present longer in heavy kit.
        internal static float AliveThreshold(FactionNpcRole role,int member)=>member==0?0:role==FactionNpcRole.Heavy?22:38;
        internal static float PatrolRadius(FactionNpcRole lead,float random01)
        {
            float t=Math.Max(0,Math.Min(1,random01));
            return lead==FactionNpcRole.Scientist?22+32*t:lead==FactionNpcRole.Mtf?36+54*t:23+55*t;
        }
        internal static float ResearchScore(FactionNpcRole lead,bool dangerous)=>lead switch{
            FactionNpcRole.Scientist=>dangerous?1.18f:.79f,
            FactionNpcRole.Mtf=>dangerous?.79f:1.18f,_=>1f};
        internal static string Loot(FactionNpcRole role)=>role switch{
            FactionNpcRole.Scientist=>"bandage",FactionNpcRole.Heavy=>"scrap",FactionNpcRole.Mtf=>"cell",_=>null};
        internal static int LootCount(FactionNpcRole role)=>role==FactionNpcRole.Heavy?3:1;
    }
}
