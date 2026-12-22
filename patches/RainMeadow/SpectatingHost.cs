using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SpectatingHost() : MeadowPatch(77)
{
    private static Type _manager = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var story = target.GetType("RainMeadow.StoryGameMode", true)!;
        if (AccessTools.Field(target.GetType("RainMeadow.OnlinePlayer", true)!, "isActuallySpectating")?.FieldType != typeof(bool))
            throw new MissingFieldException("RainMeadow.OnlinePlayer", "isActuallySpectating");
        harmony.Patch(Method(story, "ShouldLoadCreatures"), postfix: new HarmonyMethod(typeof(SpectatingHost), nameof(LoadCreatures)));
        harmony.Patch(Method(story, "ShouldSpawnRoomItems"), postfix: new HarmonyMethod(typeof(SpectatingHost), nameof(SpawnItems)));
    }

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    // Nobody else fills a region that this player owns.
    private static void LoadCreatures(object __1, ref bool __result)
    {
        if (Get(__1, "isOwner") is true) __result = true;
    }

    // Meadow skips these items while watching, because the watched friend's game places them. Other rooms still need them.
    private static void SpawnItems(object __0, object __1, ref bool __result)
    {
        if (__result || Get(Get(_manager, "mePlayer"), "isActuallySpectating") is not true ||
            Get(__1, "owner") != null && Get(__1, "isOwner") is not true) return;
        var room = Get(__1, "absroom");
        __result = !Items(Get(__0, "cameras")).Any(camera => ReferenceEquals(Get(Get(camera, "followAbstractCreature"), "Room"), room));
    }
}
