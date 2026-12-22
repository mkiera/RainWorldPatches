using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RemovedGuestMenu() : MeadowPatch(67)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        foreach (var name in new[] { "SlugcatPageContinue_SaveDataFlag", "SlugcatPageContinue_SaveDataInt" })
            harmony.Patch(AccessTools.DeclaredMethod(meadow, name) ?? throw new MissingMethodException(meadow.FullName, name),
                transpiler: new HarmonyMethod(typeof(RemovedGuestMenu), nameof(GuardWithoutLobby)));
    }

    private static IEnumerable<CodeInstruction> GuardWithoutLobby(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        if (code.Count != 11 ||
            code[0].operand is not FieldInfo { Name: "lobby", DeclaringType.FullName: "RainMeadow.OnlineManager" } ||
            (code[1].opcode != OpCodes.Brfalse && code[1].opcode != OpCodes.Brfalse_S) ||
            code[2].opcode != OpCodes.Ldarg_2 || code[3].operand is not MethodInfo { Name: "get_saveGameData" } ||
            (code[4].opcode != OpCodes.Brtrue && code[4].opcode != OpCodes.Brtrue_S) ||
            code[5].opcode != OpCodes.Ldc_I4_0 || code[6].opcode != OpCodes.Ret)
            throw new InvalidOperationException("Rain Meadow's campaign page guard changed.");

        // The page keeps drawing for a few frames after the lobby is gone.
        code.RemoveRange(0, 2);
        return code;
    }
}
