using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MeadowModePebbles() : MeadowPatch(113)
{
    private static Type _manager = null!, _mode = null!;
    private static MethodInfo _newAction = null!;
    private static object _kill = null!, _throwOut = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _mode = target.GetType("RainMeadow.MeadowGameMode", true)!;
        var pebbles = FindType("SSOracleBehavior") ?? throw new TypeLoadException("SSOracleBehavior");
        var action = pebbles.GetNestedType("Action") ?? throw new TypeLoadException("SSOracleBehavior.Action");
        _kill = Get(action, "ThrowOut_KillOnSight") ?? throw new MissingFieldException(action.Name, "ThrowOut_KillOnSight");
        _throwOut = Get(action, "ThrowOut_ThrowOut") ?? throw new MissingFieldException(action.Name, "ThrowOut_ThrowOut");
        _newAction = AccessTools.DeclaredMethod(pebbles, "NewAction", [action]) ?? throw new MissingMethodException(pebbles.Name, "NewAction");
        harmony.Patch(_newAction, prefix: new HarmonyMethod(typeof(MeadowModePebbles), nameof(Choose)));
    }

    // The game makes the same choice in Expedition mode. The attack ends only when the player is dead.
    private static bool Choose(object __instance, object __0)
    {
        if (!Equals(__0, _kill) || !_mode.IsInstanceOfType(Get(Get(_manager, "lobby"), "gameMode"))) return true;
        if (!Equals(Get(__instance, "action"), _throwOut)) _newAction.Invoke(__instance, [_throwOut]);
        return false;
    }
}
