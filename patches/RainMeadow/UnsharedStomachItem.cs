using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class UnsharedStomachItem() : MeadowPatch(91)
{
    private static Type online = null!;
    private static MethodInfo resource = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        online = target.GetType("RainMeadow.OnlineManager", true)!;
        var state = target.GetType("RainMeadow.PlayerStateState", true)!;
        var create = AccessTools.Constructor(state, [target.GetType("RainMeadow.OnlineCreature", true)!])
            ?? throw new MissingMethodException(state.FullName, ".ctor");
        resource = target.GetType("RainMeadow.Extensions", true)!.GetMethods(AccessTools.all)
            .SingleOrDefault(method => method.Name == "GetResource" && method.GetParameters() is { Length: 1 } args && args[0].ParameterType.Name == "World")
            ?? throw new MissingMethodException("RainMeadow.Extensions", "GetResource");
        harmony.Patch(create, transpiler: new HarmonyMethod(typeof(UnsharedStomachItem), nameof(LeaveOut)));
    }

    private static IEnumerable<CodeInstruction> LeaveOut(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        int fail = code.FindIndex(i => i.opcode == OpCodes.Ldstr && i.operand is "Stomach item doesn't exist in online space!");
        int item = fail < 0 ? -1 : code.FindLastIndex(fail, i => i.opcode == OpCodes.Callvirt && i.operand is MethodInfo { Name: "ApoEnteringWorld" }) - 1;
        if (item < 0 || fail + 2 >= code.Count || code[item].opcode != OpCodes.Ldloc_2 || code[fail].labels.Count > 0 ||
            code[fail + 1].opcode != OpCodes.Newobj || code[fail + 2].opcode != OpCodes.Throw)
            throw new InvalidOperationException("Rain Meadow's stomach item check has changed.");

        // Returning here leaves objectInStomach empty, as for a player who swallowed nothing.
        var original = generator.DefineLabel();
        code[fail].labels.Add(original);
        code.InsertRange(fail, [
            new CodeInstruction(OpCodes.Ldloc_2),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UnsharedStomachItem), nameof(IsUnshared))),
            new CodeInstruction(OpCodes.Brfalse, original),
            new CodeInstruction(OpCodes.Ret)
        ]);
        return code;
    }

    private static bool IsUnshared(object item) =>
        resource.Invoke(null, [Get(item, "world")]) is { } world && Get(Get(online, "lobby"), "gameMode") is { } mode &&
        (Call(mode, "ShouldSyncAPOInWorld", world, item) is false || Call(mode, "ShouldRegisterAPO", world, item) is false);
}
