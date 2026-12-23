using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class PlayerListInput() : MeadowPatch(95)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var hud = target.GetType("RainMeadow.SpectatorHud", true)!;
        var update = AccessTools.DeclaredMethod(hud, "Update", Type.EmptyTypes) ?? throw new MissingMethodException(hud.FullName, "Update");
        if (AccessTools.DeclaredField(hud, "isActive")?.FieldType != typeof(bool) || AccessTools.DeclaredField(hud, "spectatorOverlay") == null)
            throw new MissingFieldException(hud.FullName, "isActive");
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(PlayerListInput), nameof(Release)));
    }

    // The pause menu, the map and the next screen close the list here, but Meadow keeps treating it as open.
    private static void Release(object __instance)
    {
        if (Get(__instance, "isActive") is true && Get(__instance, "spectatorOverlay") == null) Set(__instance, "isActive", false);
    }
}
