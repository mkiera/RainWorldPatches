using System.Globalization;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatcherRoomProgress() : WatcherProgressPatch(62)
{
    private const byte Weaver = 4, Sealed = 8, Spread = 9, Shop = 16, Bath = 17, Rot = 18, Warp = 22;
    private static readonly string[] Lists =
    [
        "regionsInfectedBySentientRot", "regionsInfectedBySentientRotSpread",
        "roomsSealedByWeaverAbility", "roomsSealedByVoidWeaver"
    ];
    private static readonly Type? RainWorld = FindType("RainWorld");
    private static WatcherRoomProgress active = null!;

    protected override void InstallFeature(Harmony harmony, Assembly target) => active = this;
    private static void Loaded(object self, object storyGameMode) => active.Load(self, storyGameMode);
    private static void Saving(object self, bool survived) => active.SaveBeforeSleep(self, survived);

    protected override Snapshot Capture(bool initial)
    {
        var state = new Snapshot();
        state.Counter(Weaver, Counters[Weaver]);
        state.Counter(Sealed, Counters[Sealed]);
        state.Counter(Spread, Counters[Spread]);
        if (Get(Misc, "visitedShopRoom") is true) state.Counter(Shop, 1);
        if (Get(Death, "sawVoidBathSlideshow") is true) state.Counter(Bath, 1);
        for (byte id = Rot; id < Warp; id++)
            if (Get(Misc, Lists[id - Rot]) is List<string> items)
                foreach (var item in items) state[(id, item)] = (1, "");
        if (Get(Misc, "discoveredWarpPoints") is Dictionary<string, string> warps)
            foreach (var entry in warps) state[(Warp, entry.Key)] = (1, entry.Value);
        return state;
    }

    protected override bool ApplyChange(byte id, int value, string key, string text)
    {
        if (key.Length == 0 && text.Length == 0)
        {
            switch (id)
            {
                case Weaver or Sealed or Spread:
                    return Advance(id, value, 65535);
                case Shop when value == 1:
                    Set(Misc, "visitedShopRoom", true);
                    return true;
                case Bath when value == 1:
                    Set(Death, "sawVoidBathSlideshow", true);
                    return true;
                default:
                    return false;
            }
        }
        if (value is not (0 or 1) || Get(RainWorld, "roomNameToIndex") is not Dictionary<string, int> rooms) return false;
        if (id == Warp)
        {
            if (Get(Misc, "discoveredWarpPoints") is not Dictionary<string, string> warps) return false;
            var parts = key.Split(':');
            if (parts.Length != 3 || !rooms.ContainsKey(parts[0]) || !Timeline(parts[1])
                || parts[2].Length != 0 && !Guid.TryParseExact(parts[2], "D", out _)) return false;
            if (value == 0) return text.Length == 0 && warps.Remove(key);
            if (!ValidWarp(rooms, parts, text) || warps.Count >= 512 && !warps.ContainsKey(key)) return false;
            warps[key] = text;
            return true;
        }
        if (id is < Rot or >= Warp || text.Length != 0 || key != key.ToLowerInvariant()
            || Get(Misc, Lists[id - Rot]) is not List<string> values) return false;
        var name = key.ToUpperInvariant();
        if (id < Rot + 2)
        {
            if (name.Length is < 2 or > 8 || !name.All(AlphaNumeric)
                || !rooms.Keys.Any(r => r.StartsWith(name + "_", StringComparison.Ordinal))) return false;
        }
        else if (!rooms.ContainsKey(name)) return false;
        if (value == 0) return values.Remove(key);
        if (values.Contains(key) || values.Count >= 512) return false;
        values.Add(key);
        return true;
    }

    private static bool AlphaNumeric(char c) => c is >= 'A' and <= 'Z' or >= '0' and <= '9';
    private static bool Timeline(string value) => value is "Watcher" or "White" or "Yellow" or "Red" or "Spear"
        or "Artificer" or "Inv" or "Gourmand" or "Rivulet" or "Saint";
    private static bool Integer(string value, int min, int max) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max;
    private static bool Coordinate(string value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && Math.Abs(n) <= 100000;

    private bool ValidWarp(Dictionary<string, int> rooms, string[] key, string text)
    {
        // Room loads parse these records directly. Never pass arbitrary placed objects or extension data to the save.
        var obj = text.Split(["><"], StringSplitOptions.None);
        if (obj.Length != 4 || obj[0] != "WarpPoint" || !Coordinate(obj[1]) || !Coordinate(obj[2])) return false;
        var f = obj[3].Split('~');
        if (f.Length is < 32 or > 64 || !Coordinate(f[0]) || !Coordinate(f[1])
            || f[2] != "NULL" && f[2] != key[1] || f[3] != "NULL" && !Timeline(f[3])
            || !rooms.ContainsKey(f[5].ToUpperInvariant()) || !f[5].StartsWith(f[4] + "_", StringComparison.OrdinalIgnoreCase)
            || !(f[6] == "NULL" && f[7] == "NULL" || Coordinate(f[6]) && Coordinate(f[7]))
            || f[8] != key[2] || f[9] is not ("WatcherOnly" or "AnySlugcat")) return false;
        for (int i = 10; i <= 18; i++) if (!Integer(f[i], 0, 100)) return false;
        if (!Integer(f[19], 1, 10000) || !Integer(f[20], 1, 10000) || !Integer(f[21], -2, Cycle)
            || !Integer(f[22], 0, 9999) || f[23] != "0" || !Integer(f[29], 0, 2)
            || !Integer(f[30], -1, Cycle) || f[31] is not ("true" or "false")) return false;
        for (int i = 24; i <= 28; i++) if (f[i] is not ("true" or "false")) return false;
        // Some stock Watcher rooms have unused extra fields in their original settings.
        for (int i = 32; i < f.Length; i++) if (f[i] is not ("-1" or "false" or "False")) return false;
        return true;
    }
}
