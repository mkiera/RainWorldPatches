using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SaintIterators() : StoryEncounterPatch(53)
{
    private static SaintIterators? active;
    protected override string Campaign => "Saint";

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "Player", "ClassMechanicsSaint");
    }

    private static string? Flag(string room) => room switch
    {
        "CL_AI" => "ripPebbles",
        "SL_AI" => "ripMoon",
        _ => null
    };

    private static void Before(object __instance, bool ___monkAscension, out object? __state)
    {
        __state = null;
        if (!___monkAscension || active?.Ready != true || Get(__instance, "room") is not { } room ||
            Flag(Text(Get(room, "abstractRoom"), "name")) is not { } flag || Save(room) is not { } save ||
            Get(Data(save), flag) is not false) return;
        __state = save;
    }

    private static void After(object __instance, object? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state == null || active is not { } patch || Get(__instance, "room") is not { } room ||
            Flag(Text(Get(room, "abstractRoom"), "name")) is not { } flag || Get(Data(__state), flag) is not true ||
            Get(patch.Online(Get(__instance, "abstractCreature")), "isMine") is not true) return;
        patch.Report(room, __state, flag == "ripPebbles" ? 1 : 2);
    }

    protected override bool Valid(string room, int change) => (room, change) is ("CL_AI", 1) or ("SL_AI", 2);
    protected override void Record(object game, object save, int change) =>
        Set(Data(save)!, change == 1 ? "ripPebbles" : "ripMoon", true);
}
