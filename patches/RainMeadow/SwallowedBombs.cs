using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SwallowedBombs() : MeadowPatch(118)
{
    private static Type manager = null!, arena = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        arena = target.GetType("RainMeadow.ArenaOnlineGameMode", true)!;
        if (AccessTools.Field(arena, "enableBombs")?.FieldType != typeof(bool)) throw new MissingFieldException(arena.FullName, "enableBombs");
        var player = Type.GetType("Player, Assembly-CSharp", true)!;
        var swallow = AccessTools.DeclaredMethod(player, "SwallowObject") ?? throw new MissingMethodException(player.FullName, "SwallowObject");
        harmony.Patch(swallow, transpiler: new HarmonyMethod(typeof(SwallowedBombs), nameof(KeepRock)));
    }

    private static IEnumerable<CodeInstruction> KeepRock(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int bomb = code.FindIndex(i => i.opcode == OpCodes.Ldsfld && i.operand is FieldInfo { Name: "ScavengerBomb" });
        int rock = bomb < 0 ? -1 : code.FindLastIndex(bomb, i => i.opcode == OpCodes.Ldsfld && i.operand is FieldInfo { Name: "Rock" });
        if (rock < 0 || code[rock + 1].operand is not MethodInfo { Name: "op_Equality" } || code[rock + 2].opcode != OpCodes.Brfalse && code[rock + 2].opcode != OpCodes.Brfalse_S)
            throw new InvalidOperationException("Artificer's bomb making has changed.");
        code.Insert(rock + 2, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SwallowedBombs), nameof(MayBecomeBomb))));
        return code;
    }

    private static bool MayBecomeBomb(bool rock) =>
        rock && (Get(Get(manager, "lobby"), "gameMode") is not { } mode || !arena.IsInstanceOfType(mode) || Get(mode, "enableBombs") is not false);
}
