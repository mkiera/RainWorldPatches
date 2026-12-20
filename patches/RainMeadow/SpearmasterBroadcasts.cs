using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SpearmasterBroadcasts() : StoryEncounterPatch(56)
{
    private static SpearmasterBroadcasts? active;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "Player", "ProcessChatLog");
    }

    // A mod can change ExtEnum indices. Keep the wire ID independent of registration order.
    private static int? Code(object id)
    {
        string name = EnumValue(id);
        if (name == "Chatlog_SI9" || !name.StartsWith("Chatlog_", StringComparison.Ordinal)) return null;
        const string prefix = "Chatlog_Broadcast";
        if (name.StartsWith(prefix, StringComparison.Ordinal) &&
            int.TryParse(name.Substring(prefix.Length), out int number) && number is >= 0 and <= 19 &&
            name == prefix + number) return number;
        if (name.Length != 11) return null;
        return name[8] << 16 | name[9] << 8 | name[10];
    }

    private static void Before(object __instance, bool ___chatlog, out (object? Save, int Count) __state)
    {
        __state = default;
        if (!___chatlog || active?.Ready != true ||
            Save(Get(__instance, "room")) is not { } save || Get(Data(save), "chatlogsRead") is not IList list) return;
        __state = (save, list.Count);
    }

    private static void After(object __instance, (object? Save, int Count) __state, bool __runOriginal)
    {
        if (!__runOriginal || __state.Save is not { } save || active is not { } patch ||
            Get(Data(save), "chatlogsRead") is not IList list || list.Count != __state.Count + 1 ||
            list[__state.Count] is not { } id || !id.Equals(Get(__instance, "chatlogID")) || Code(id) is not int code ||
            Get(patch.Online(Get(__instance, "abstractCreature")), "isMine") is not true) return;
        patch.Report(Get(__instance, "room"), save, code);
    }

    private static object? Token(object? game, int change)
    {
        var world = Get(Get(game, "overWorld"), "activeWorld");
        string region = Text(Get(world, "region"), "name").ToLowerInvariant();
        if (region.Length == 0 || Get(Get(game, "rainWorld"), "regionGreyTokens") is not IDictionary regions) return null;
        return Items(regions[region]).FirstOrDefault(id => Code(id) == change);
    }

    protected override bool Valid(string room, int change) => Token(CurrentGame, change) != null;

    protected override void Record(object game, object save, int change)
    {
        var data = Data(save);
        if (Token(game, change) is not { } id || Get(data, "chatlogsRead") is not IList list || list.Contains(id)) return;
        list.Add(id);
        if (Get(WorldData(save), "SSaiConversationsHad") is 0 &&
            Get(data, "prePebChatlogsRead") is IList early && !early.Contains(id)) early.Add(id);
    }
}
