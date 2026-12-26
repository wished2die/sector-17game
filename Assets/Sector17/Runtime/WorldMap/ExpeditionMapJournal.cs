using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Sector17
{
    /// <summary>Local exploration is not a gameplay checkpoint. Slots carry their field notes into the archive.</summary>
    internal static partial class SaveDisk
    {
        const int MapJournalVersion = 0x014D3753;
        const int MaxFogBytes = 2048 * 2048 + 128;
        const int MaxMarkerBytes = 64 * 1024;

        internal readonly struct MapJournal
        {
            readonly int slot, seed;
            readonly string identity, guest;
            internal MapJournal(int slot, string identity, int seed, string guest)
            {
                this.slot = slot; this.identity = identity; this.seed = seed; this.guest = guest;
            }

            string PathToJournal(bool create)
            {
                if (slot != 0 && guest == null)
                {
                    if (!ValidSlot(slot) || !Guid.TryParseExact(identity, "N", out _) ||
                        !Directory.Exists(SlotsRoot) || Reparse(SlotsRoot)) return null;
                    string dir = SlotPath(slot), tag = Path.Combine(dir, IdentityName);
                    if (!Directory.Exists(dir) || Reparse(dir) || !File.Exists(tag) || Reparse(tag) ||
                        File.ReadAllText(tag).Trim() != identity) return null;
                    return Path.Combine(dir, "field-map-" + identity + ".bin");
                }
                string folder = Path.Combine(StorageRoot, "field-maps");
                if (!Directory.Exists(folder)) { if (!create) return null; Directory.CreateDirectory(folder); }
                if (Reparse(folder)) return null;
                // Endpoint is untrusted: never use network input as a path component.
                string prefix = guest == null ? "solo-" : "guest-" + WorldLayout.TextSeed(guest).ToString("x8") + "-";
                return Path.Combine(folder, prefix + seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".bin");
            }

            internal bool TryRead(out byte[] fog, out string markers)
            {
                fog = null; markers = null;
                try
                {
                    var path = PathToJournal(false);
                    if (path == null) return false;
                    return ReadFile(path, out fog, out markers) || ReadFile(path + ".bak", out fog, out markers);
                }
                catch (Exception ex) when (FileError(ex)) { Debug.LogWarning("Field map: " + ex.Message); return false; }
            }

            bool ReadFile(string path, out byte[] fog, out string markers)
            {
                fog = null; markers = null;
                if (!File.Exists(path) || Reparse(path)) return false;
                using var f = File.OpenRead(path);
                if (f.Length < 16 || f.Length > 16L + MaxFogBytes + MaxMarkerBytes) return false;
                using var reader = new BinaryReader(f, Encoding.UTF8, false);
                if (reader.ReadInt32() != MapJournalVersion || reader.ReadInt32() != seed) return false;
                int a = reader.ReadInt32(), b = reader.ReadInt32();
                if (a < 24 || a > MaxFogBytes || b < 0 || b > MaxMarkerBytes || f.Length != 16L + a + b) return false;
                fog = reader.ReadBytes(a);
                var utf8 = reader.ReadBytes(b);
                if (fog.Length != a || utf8.Length != b) return false;
                markers = Encoding.UTF8.GetString(utf8);
                return true;
            }

            internal bool TryWrite(byte[] fog, string markers)
            {
                if (fog == null || fog.Length < 24 || fog.Length > MaxFogBytes) return false;
                byte[] text = Encoding.UTF8.GetBytes(markers ?? "");
                if (text.Length > MaxMarkerBytes) return false;
                string temp = null;
                try
                {
                    var path = PathToJournal(true);
                    if (path == null || (File.Exists(path) && Reparse(path)) ||
                        (File.Exists(path + ".bak") && Reparse(path + ".bak"))) return false;
                    temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new BinaryWriter(stream))
                    {
                        writer.Write(MapJournalVersion); writer.Write(seed);
                        writer.Write(fog.Length); writer.Write(text.Length); writer.Write(fog); writer.Write(text);
                    }
                    if (PathToJournal(false) != path) return false;
                    // Recovering from a corrupt current journal must not overwrite the last valid backup.
                    if (File.Exists(path)) File.Replace(temp, path, ReadFile(path, out _, out _) ? path + ".bak" : null);
                    else File.Move(temp, path);
                    temp = null;
                    return true;
                }
                catch (Exception ex) when (FileError(ex)) { Debug.LogWarning("Field map: " + ex.Message); return false; }
                finally
                {
                    if (temp != null) try { if (File.Exists(temp) && !Reparse(temp)) File.Delete(temp); }
                    catch (Exception ex) when (FileError(ex)) { Debug.LogWarning("Field map: " + ex.Message); }
                }
            }
        }
    }
}