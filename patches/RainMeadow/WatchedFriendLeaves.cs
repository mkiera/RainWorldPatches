using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatchedFriendLeaves() : MeadowPatch(96)
{
    private static FieldInfo watching = null!;
    private static MethodInfo transfer = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var resource = target.GetType("RainMeadow.OnlineResource", true)!;
        var entity = target.GetType("RainMeadow.OnlineEntity", true)!;
        var player = target.GetType("RainMeadow.OnlinePlayer", true)!;
        watching = AccessTools.DeclaredField(player, "isActuallySpectating") ?? throw new MissingFieldException(player.FullName, "isActuallySpectating");
        transfer = AccessTools.DeclaredMethod(resource, "EntityTransfered", [entity, player]) ?? throw new MissingMethodException(resource.FullName, "EntityTransfered");
        var sanitize = AccessTools.DeclaredMethod(resource, "SanitizeSubresources", Type.EmptyTypes) ?? throw new MissingMethodException(resource.FullName, "SanitizeSubresources");
        harmony.Patch(sanitize, transpiler: new HarmonyMethod(typeof(WatchedFriendLeaves), nameof(KeepObjects)));
    }

    private static IEnumerable<CodeInstruction> KeepObjects(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        if (code.Count(i => i.LoadsField(watching)) != 1 || code.Count(i => i.Calls(transfer)) != 1)
            throw new InvalidOperationException("Rain Meadow's handling of abandoned objects has changed.");
        foreach (var instruction in code)
        {
            if (instruction.LoadsField(watching))
            {
                yield return new CodeInstruction(instruction) { opcode = OpCodes.Pop, operand = null };
                yield return new CodeInstruction(OpCodes.Ldc_I4_0);
            }
            else if (instruction.Calls(transfer))
                yield return new CodeInstruction(instruction) { opcode = OpCodes.Call, operand = AccessTools.DeclaredMethod(typeof(WatchedFriendLeaves), nameof(Transfer)) };
            else yield return instruction;
        }
    }

    // Meadow does not want a watching player to run a room, so a player who stands in it comes first.
    private static void Transfer(object resource, object entity, object me)
    {
        var next = Get(me, watching.Name) is true ? Get(Get(entity, "currentlyJoinedResource"), "owner") : null;
        if (next == null || Get(next, "hasLeft") is true || ReferenceEquals(next, Get(entity, "owner"))) next = me;
        transfer.Invoke(resource, [entity, next]);
    }
}
