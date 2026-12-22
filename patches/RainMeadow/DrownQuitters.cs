using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class DrownQuitters() : MeadowPatch(87)
{
    private static MethodInfo findOwner = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        findOwner = AccessTools.DeclaredMethod(target.GetType("RainMeadow.ArenaHelpers", true)!, "FindOnlinePlayerByFakePlayerNumber")
            ?? throw new MissingMethodException("FindOnlinePlayerByFakePlayerNumber");
        var arena = target.GetType("RainMeadow.ArenaOnlineGameMode", true)!;
        if (AccessTools.Field(arena, "playersQuitMidRound")?.FieldType != typeof(List<ushort>))
            throw new MissingFieldException(arena.FullName, "playersQuitMidRound");
        harmony.Patch(AccessTools.DeclaredMethod(target.GetType("RainMeadow.RainMeadow", true)!, "ArenaGameSession_PlayersStillActiveDrown"),
            transpiler: new HarmonyMethod(typeof(DrownQuitters), nameof(SkipQuitters)));
    }

    private static IEnumerable<CodeInstruction> SkipQuitters(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int score = code.FindIndex(i => i.operand is FieldInfo { Name: "score" });
        int team = code.FindIndex(i => i.operand is MethodInfo { Name: "CalculateTeamScore" });
        int cost = code.FindIndex(i => i.operand is FieldInfo { Name: "respCost" });
        if (score < 2 || team < 3 || cost < 0 || cost + 1 >= code.Count || code[cost + 1].operand is not Label next ||
            !code[score - 2].IsLdloc() || !code[team - 3].IsLdloc())
            throw new InvalidOperationException("Rain Meadow's Drown respawn count has changed.");
        // Harmony can give each jump its own label, so compare where the jumps land.
        int end = Target(code, next);
        int active = code.FindLastIndex(cost, i => i.Branches(out var to) && Target(code, to!.Value) == end);
        if (end < 0 || active < 0 || (code[active].opcode != OpCodes.Brtrue && code[active].opcode != OpCodes.Brtrue_S))
            throw new InvalidOperationException("Rain Meadow's Drown respawn count has changed.");

        code.InsertRange(active + 1, [
            new(code[team - 3].opcode, code[team - 3].operand), new(OpCodes.Ldarg_2), new(code[score - 2].opcode, code[score - 2].operand),
            new(OpCodes.Call, AccessTools.Method(typeof(DrownQuitters), nameof(Left))), new(OpCodes.Brtrue, next)
        ]);
        return code;
    }

    private static int Target(List<CodeInstruction> code, Label label) => code.FindIndex(i => i.labels.Contains(label));

    // Meadow keeps a quitter's seat and points until the next level, and does not let them back into the round.
    private static bool Left(object arena, object session, int index)
    {
        var seat = ((IList)Get(Get(session, "arenaSitting"), "players")!)[index];
        var owner = findOwner.Invoke(null, [arena, Get(seat, "playerNumber")]);
        return owner == null || ((List<ushort>)Get(arena, "playersQuitMidRound")!).Contains((ushort)Get(owner, "inLobbyId")!);
    }
}
