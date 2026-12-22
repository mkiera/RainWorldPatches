using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class LateArenaSettings() : MeadowPatch(88)
{
    private static Type online = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        online = target.GetType("RainMeadow.OnlineManager", true)!;
        var settings = target.GetType("RainMeadow.UI.Components.OnlineArenaSettingsInferface", true)!;
        foreach (string control in new[] { "wildlifeArray", "rainTimerArray", "evilAICheckBox" })
            if (AccessTools.DeclaredField(settings, control) == null) throw new MissingFieldException(settings.FullName, control);
        harmony.Patch(AccessTools.DeclaredMethod(target.GetType("RainMeadow.UI.ArenaOnlineLobbyMenu", true)!, "InitializeNewOnlineSitting"),
            prefix: new HarmonyMethod(typeof(LateArenaSettings), nameof(CopyHostSettings)));
    }

    // The menu copies these once, as it opens. They stay in memory: Meadow leaves the match settings out of a guest's save.
    private static void CopyHostSettings(object __instance)
    {
        if (Get(Get(online, "lobby"), "isOwner") is not false) return;
        var settings = Get(Get(__instance, "arenaMainLobbyPage"), "arenaSettingsInterface")!;
        foreach (string name in new[] { "wildlifeArray", "rainTimerArray" })
        {
            var choice = Get(settings, name)!;
            Call(settings, "SetSelected", choice, Call(settings, "GetSelected", choice));
        }
        var box = Get(settings, "evilAICheckBox")!;
        Call(settings, "SetChecked", box, Call(settings, "GetChecked", box));
    }
}
