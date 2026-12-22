using System;

namespace Sector17
{
    internal enum SiteKind { None, Laboratory, Store, Factory, Outpost, Thermal, Pump }

    internal static class WorldLayout
    {
        internal const int ChunkSize = 48;
        internal const int RegionSize = 4;
        internal const int StoreTileSize = 14;

        internal static uint Hash(int seed, int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)seed ^ ((uint)x * 0x9E3779B1u) ^ ((uint)z * 0x85EBCA77u) ^ ((uint)salt * 0xC2B2AE3Du);
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                return h ^ (h >> 16);
            }
        }

        internal static int Region(int chunk) => chunk >= 0 ? chunk / RegionSize : (chunk + 1) / RegionSize - 1;
        internal static string Key(int x, int z) => x + "/" + z;

        internal static SiteKind Site(int seed, int x, int z)
        {
            if (x == 0 && z == 0) return SiteKind.None;
            if (x == 1 && z == 1) return SiteKind.Laboratory;
            if (x == -2 && z == 0) return SiteKind.Store;
            if (x == 0 && z == 2) return SiteKind.Factory;
            if (x == -1 && z == 1) return SiteKind.Outpost;
            int regionX = Region(x);
            int regionZ = Region(z);
            if (regionX == 0 && regionZ == 0) return SiteKind.None;
            uint h = Hash(seed, regionX, regionZ, 5);
            if (x - regionX * RegionSize != (h & 3) || z - regionZ * RegionSize != ((h >> 4) & 3))
                return SiteKind.None;
            return (SiteKind)(1 + ((h >> 12) % 6));
        }

        internal static int TextSeed(string value)
        {
            if (int.TryParse(value, out int seed)) return seed;
            unchecked
            {
                uint hash = 2166136261;
                foreach (char character in value) hash = (hash ^ character) * 16777619;
                return (int)hash;
            }
        }

        static bool ChoosesParent(int seed, int x, int z, int toX, int toZ)
        {
            if (x == 0 && z == 0) return false;
            ParentStep(seed, x, z, out int stepX, out int stepZ);
            return toX == x + stepX && toZ == z + stepZ;
        }

        internal static void ParentStep(int seed, int x, int z, out int stepX, out int stepZ)
        {
            bool useX = x != 0 && (z == 0 || (Hash(seed, x, z, 17) & 1u) != 0);
            stepX = useX ? -Math.Sign(x) : 0;
            stepZ = useX ? 0 : -Math.Sign(z);
        }

        internal static bool Passage(int seed, int x, int z, int toX, int toZ)
        {
            if (Math.Abs(x - toX) + Math.Abs(z - toZ) != 1) return false;
            if (ChoosesParent(seed, x, z, toX, toZ) || ChoosesParent(seed, toX, toZ, x, z)) return true;
            int axis = x == toX ? 0 : 1;
            return Hash(seed, Math.Min(x, toX), Math.Min(z, toZ), 51 + axis) % 4 == 0;
        }

        internal static void Shuffle<T>(T[] data, Random random)
        {
            for (int i = data.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T first = data[i];
                data[i] = data[j];
                data[j] = first;
            }
        }
    }
}
