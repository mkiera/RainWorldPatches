using System.Reflection;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class ArenaListLength() : MeadowPatch(90)
{
    // Rain Meadow writes the length of these lists as one byte, then all entries.
    private const int Longest = byte.MaxValue;
    private static FieldInfo roundKills = null!, allKills = null!, levels = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var state = target.GetType("RainMeadow.ArenaLobbyData+State", true)!;
        roundKills = Field(state, "roundKillsByInLobbyId", typeof(Dictionary<int, List<string>>));
        allKills = Field(state, "allKillsByInLobbyId", typeof(Dictionary<int, List<string>>));
        levels = Field(state, "playList", typeof(List<string>));
        var create = AccessTools.Constructor(state, [target.GetType("RainMeadow.ArenaLobbyData", true)!, target.GetType("RainMeadow.OnlineResource", true)!])
            ?? throw new MissingMethodException(state.FullName, ".ctor");
        harmony.Patch(create, postfix: new HarmonyMethod(typeof(ArenaListLength), nameof(Shorten)));
    }

    private static FieldInfo Field(Type type, string name, Type expected) =>
        AccessTools.Field(type, name) is { } field && field.FieldType == expected ? field : throw new MissingFieldException(type.FullName, name);

    // The constructor copies each list, so the host's own kills and levels stay complete.
    private static void Shorten(object __instance)
    {
        foreach (var kills in ((Dictionary<int, List<string>>)roundKills.GetValue(__instance)).Values) Cut(kills);
        foreach (var kills in ((Dictionary<int, List<string>>)allKills.GetValue(__instance)).Values) Cut(kills);
        Cut((List<string>)levels.GetValue(__instance));
    }

    private static void Cut(List<string> list)
    {
        if (list.Count > Longest) list.RemoveRange(Longest, list.Count - Longest);
    }
}
