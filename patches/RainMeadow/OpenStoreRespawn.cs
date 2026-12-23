using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class OpenStoreRespawn() : MeadowPatch(108)
{
    private static Type manager = null!;
    private static FieldInfo me = null!;
    private static MeadowMap entities = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        entities = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
        var store = target.GetType("RainMeadow.BaseStoreOverlay", true)!;
        me = AccessTools.DeclaredField(store, "me") ?? throw new MissingFieldException(store.FullName, "me");
        harmony.Patch(AccessTools.DeclaredMethod(store, "FindLocalPlayer") ?? throw new MissingMethodException(store.FullName, "FindLocalPlayer"),
            postfix: new HarmonyMethod(typeof(OpenStoreRespawn), nameof(FindLiving)));
    }

    private static void FindLiving(object __instance)
    {
        if (me.GetValue(__instance) is not { } body || Alive(body)) return;
        foreach (object? player in Items(Get(Get(__instance, "game"), "Players")))
        {
            if (player == null || !Alive(player) || !ReferenceEquals(Get(entities.Find(player), "owner"), Get(manager, "mePlayer"))) continue;
            me.SetValue(__instance, player);
            return;
        }
    }

    private static bool Alive(object critter) => Get(Get(critter, "state"), "alive") is true;
}
