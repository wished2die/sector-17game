using System;

namespace Sector17
{
    // rt_ is an INTERNAL hierarchy convention, never a site ID, save key or map/GUI label.
    // Called only for Group roots, not individual meshes, collision boxes or signs.
    internal static class StructureNames
    {
        internal const string Prefix = "rt_";
        internal const string UrbanShell = "Дом V3 · ";

        internal static string ForGroup(string name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith(Prefix, StringComparison.Ordinal)) return name;
            switch (name)
            {
                // Surface site shells, major facility interiors and their large annex.
                case "Пост Сектора 17": case "Laboratory": case "Store": case "Factory":
                case "Outpost": case "Pump": case "Retail": case "Dungeon": case "Metro":
                case "Vault": case "Wing": case "Maze": case "Хранилище протоколов":
                case "Торговый павильон": case "Силовой узел": case "Мачта связи": case "Радиомачта":
                case "Разрушенный дом": case "Заброшенная усадьба": case "Разорённая подстанция":
                // Road/rail bridge roots (including their streamed segments), terminals and station buildings.
                case "Мост": case "Железнодорожный мост": case "Разрушенный мост":
                case "Узловой вокзал": case "Железнодорожный зал ожидания":
                    return Prefix + name;
                case "Район · Термальный склон": return name; // Natural feature, not a building.
            }

            // Stable group stems used by the streamed city, station and metro builders.
            if (name.StartsWith("Район · ", StringComparison.Ordinal) ||
                name.StartsWith("Квартал V3 · ", StringComparison.Ordinal) ||
                name.StartsWith("Застройка ", StringComparison.Ordinal) ||
                name.StartsWith("Платформа · ", StringComparison.Ordinal) ||
                name.StartsWith("Метро · ", StringComparison.Ordinal) ||
                name.StartsWith("МЕТРО • ", StringComparison.Ordinal) ||
                name.StartsWith("Перегон метро · ", StringComparison.Ordinal))
                return Prefix + name;

            if (name.StartsWith(UrbanShell, StringComparison.Ordinal) &&
                !name.StartsWith(UrbanShell + "Rubble · ", StringComparison.Ordinal))
                return Prefix + name;
            return name;
        }

        // Diagnostics also enumerate unmarked debris lots. This never changes their names.
        internal static bool IsUrbanLot(string name) =>
            name.StartsWith(Prefix + UrbanShell, StringComparison.Ordinal) ||
            name.StartsWith(UrbanShell, StringComparison.Ordinal);
    }
}
