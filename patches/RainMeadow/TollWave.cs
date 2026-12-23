using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class TollWave() : MeadowPatch(105)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var state = target.GetType("RainMeadow.RealizedScavengerState+PlayerMayPassAnimationState", true)!;
        var build = AccessTools.DeclaredMethod(state, "ConstructAnimation");
        if (build?.GetParameters() is not { Length: 1 } args || args[0].ParameterType.Name != "Scavenger" ||
            args[0].ParameterType.GetNestedType("PlayerMayPassAnimation") is not { } wave || AccessTools.Field(wave, "outPost") == null)
            throw new InvalidOperationException("Rain Meadow's toll wave has changed.");
        harmony.Patch(build, postfix: new HarmonyMethod(typeof(TollWave), nameof(AddToll)));
    }

    // The player's toll record stays empty, because the scavenger's own game decides when the wave ends.
    private static void AddToll(object __0, ref object? __result)
    {
        var toll = Items(Get(Get(__0, "room"), "updateList")).FirstOrDefault(item => item.GetType().Name == "ScavengerOutpost");
        if (toll == null || Get(__result, "creatureRep") == null) __result = null;
        else Set(__result!, "outPost", toll);
    }
}
