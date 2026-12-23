using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MeadowModePits() : MeadowPatch(114)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var mod = target.GetType("RainMeadow.RainMeadow", true)!;
        harmony.Patch(AccessTools.DeclaredMethod(mod, "CreatureOnUpdate") ?? throw new MissingMethodException(mod.Name, "CreatureOnUpdate"),
            transpiler: new HarmonyMethod(typeof(MeadowModePits), nameof(RequireExit)));
    }

    // Exits are numbered from 0 to exits - 1, and the first den follows them.
    private static bool IsExit(int node, int exits) => node >= 0 && node < exits;

    private static IEnumerable<CodeInstruction> RequireExit(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var checks = Enumerable.Range(1, Math.Max(0, code.Count - 1))
            .Where(i => (code[i].opcode == OpCodes.Ble || code[i].opcode == OpCodes.Ble_S) && IsExits(code[i - 1])).ToList();
        if (checks.Count != 1 || checks[0] < 6 || !code[checks[0] - 4].IsLdloc() || !code[checks[0] - 5].IsStloc() ||
            code[checks[0] - 6].operand is not FieldInfo { Name: "abstractNode" })
            throw new InvalidOperationException("Rain Meadow's rescue from a pit has changed.");
        code[checks[0]].opcode = OpCodes.Brtrue;
        code.Insert(checks[0], CodeInstruction.Call(typeof(MeadowModePits), nameof(IsExit)));
        return code;
    }

    private static bool IsExits(CodeInstruction code) => code.operand is FieldInfo { Name: "exits", DeclaringType.Name: "AbstractRoom" };
}
