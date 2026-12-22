using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class NewHostSave() : MeadowPatch(66)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var menu = target.GetType("RainMeadow.StoryOnlineMenu", true)!;
        harmony.Patch(AccessTools.DeclaredMethod(menu, "RefreshPages"),
            transpiler: new HarmonyMethod(typeof(NewHostSave), nameof(SaveAsOwner)));
    }

    private static IEnumerable<CodeInstruction> SaveAsOwner(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        var mode = AccessTools.DeclaredField(original.DeclaringType, "storyGameMode");
        var save = mode == null ? null : AccessTools.DeclaredField(mode.FieldType, "saveToDisk");
        if (save?.FieldType != typeof(bool) || code.Count < 7 ||
            code[0].operand is not FieldInfo { Name: "lobby", DeclaringType.FullName: "RainMeadow.OnlineManager" } ||
            code[1].operand is not MethodInfo { Name: "get_isOwner" } ||
            (code[2].opcode != OpCodes.Brfalse && code[2].opcode != OpCodes.Brfalse_S) ||
            code[3].opcode != OpCodes.Ldarg_0 || code[4].operand is not FieldInfo { Name: "restartCheckbox" } ||
            code[5].operand is not "RESTART" || code[6].operand is not FieldInfo { Name: "IDString" })
            throw new InvalidOperationException("Rain Meadow's Story menu refresh changed.");

        // Setting this while a guest is still in the old host's game could write that game over the guest's own save.
        code.InsertRange(3, [
            new(OpCodes.Ldarg_0), new(OpCodes.Ldfld, mode), new(OpCodes.Ldc_I4_1), new(OpCodes.Stfld, save)
        ]);
        return code;
    }
}
