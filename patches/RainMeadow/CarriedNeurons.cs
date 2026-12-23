using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CarriedNeurons() : MeadowPatch(102)
{
    private static Type _manager = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var enter = AccessTools.DeclaredMethod(meadow, "SSOracleSwarmer_NewRoom");
        if (enter?.GetParameters() is not { Length: 3 } args || !typeof(Delegate).IsAssignableFrom(args[0].ParameterType) ||
            args[1].ParameterType.Name != "SSOracleSwarmer" || args[2].ParameterType.Name != "Room" ||
            PatchProcessor.GetOriginalInstructions(enter).Count(i => i.operand is MethodInfo { Name: "Invoke" } call && call.DeclaringType == args[0].ParameterType) != 1)
            throw new InvalidOperationException("Rain Meadow's neuron fly room change has changed.");
        harmony.Patch(enter, postfix: new HarmonyMethod(typeof(CarriedNeurons), nameof(EnterRoom)));
    }

    // Meadow runs the game's own method only outside a lobby. It registers nothing, so running it here cannot add the neuron twice.
    private static void EnterRoom(Delegate __0, object __1, object __2)
    {
        if (Get(_manager, "lobby") != null) __0.DynamicInvoke(__1, __2);
    }
}
