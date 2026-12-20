using System.Reflection;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class StaleShortcutRoom() : MeadowPatch(64)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var creature = target.GetType("RainMeadow.OnlineCreature", true)!;
        var lookup = AccessTools.DeclaredMethod(manager, "ResourceFromIdentifier", [typeof(string)]);
        var check = AccessTools.DeclaredMethod(typeof(StaleShortcutRoom), nameof(CheckRoom))
            .MakeGenericMethod(lookup.ReturnType, target.GetType("RainMeadow.WorldSession", true)!);
        harmony.Patch(lookup, postfix: new HarmonyMethod(check));
        harmony.Patch(AccessTools.DeclaredMethod(creature, "SpitOutOfShortCut"),
            prefix: new HarmonyMethod(typeof(StaleShortcutRoom), nameof(HasRoom)));
    }

    private static void CheckRoom<TResource, TWorld>(string __0, ref TResource? __result) where TResource : class
    {
        // A missing room falls back to its world, which aborts the entire packet on the RoomSession cast.
        if (__result is TWorld && __0.IndexOf('.') >= 0) __result = null;
    }

    private static bool HasRoom(object? __1) => __1 != null;
}
