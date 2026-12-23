using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RespawnFoodPoints() : MeadowPatch(106)
{
    private const string Counted = "PreviousFoodInStomach";
    private static Type manager = null!, room = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        room = target.GetType("RainMeadow.RoomSession", true)!;
        var drown = target.GetType("RainMeadow.DrownMode", true)!;
        if (AccessTools.Property(drown, Counted)?.CanWrite != true) throw new MissingMemberException(drown.FullName, Counted);
        var store = target.GetType("RainMeadow.DrownStoreOverlay", true)!;
        var revive = AccessTools.DeclaredMethod(store, "RevivePlayer");
        if (revive?.GetParameters() is not { Length: 3 } args || args[2].ParameterType != drown)
            throw new MissingMethodException(store.FullName, "RevivePlayer");
        harmony.Patch(revive, postfix: new HarmonyMethod(typeof(RespawnFoodPoints), nameof(EmptyStomach)));
        harmony.Patch(AccessTools.DeclaredMethod(store, "HandlePurchase") ?? throw new MissingMethodException(store.FullName, "HandlePurchase"),
            transpiler: new HarmonyMethod(typeof(RespawnFoodPoints), nameof(ShareCost)));
    }

    // Meadow scores the change in food since its last look, and the new slugcat starts with none.
    private static void EmptyStomach(object __2) => Set(__2, Counted, 0);

    private static IEnumerable<CodeInstruction> ShareCost(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var sends = code.Where(i => i.operand is MethodInfo { Name: "BroadcastRPCInRoom" }).ToList();
        if (sends.Count != 1) throw new InvalidOperationException("Rain Meadow's Drown purchase has changed.");
        sends[0].opcode = OpCodes.Call;
        sends[0].operand = AccessTools.Method(typeof(RespawnFoodPoints), nameof(Send));
        return code;
    }

    // A guest's new slugcat joins the room only after the host answers. Until then the room call reaches nobody.
    private static void Send(object body, Delegate rpc, object[] args)
    {
        if (room.IsInstanceOfType(Get(body, "currentlyJoinedResource")))
        {
            Call(body, "BroadcastRPCInRoom", rpc, args);
            return;
        }
        foreach (object player in Items(Get(manager, "players")).ToList())
            if (Get(player, "isMe") is false) Call(player, "InvokeRPC", rpc, args);
    }
}
