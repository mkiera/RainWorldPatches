using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RotTentacles() : MeadowPatch(101)
{
    private static object _moving = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var state = target.GetType("RainMeadow.DaddyTentacleState", true)!;
        var task = AccessTools.Field(state, "task") ?? throw new MissingFieldException(state.FullName, "task");
        var create = state.GetConstructors().SingleOrDefault(c => c.GetParameters() is { Length: 1 } args && args[0].ParameterType.Name == "DaddyTentacle")
            ?? throw new MissingMethodException(state.FullName, ".ctor");
        _moving = Get(task.FieldType, "Locomotion") ?? throw new MissingFieldException(task.FieldType.FullName, "Locomotion");
        harmony.Patch(create, postfix: new HarmonyMethod(typeof(RotTentacles), nameof(FillTask)));
    }

    // The game gives a tentacle its first task, this one, when the creature enters a room. Meadow cannot send an empty task.
    private static void FillTask(object __instance)
    {
        if (Get(__instance, "task") == null) Set(__instance, "task", _moving);
    }
}
