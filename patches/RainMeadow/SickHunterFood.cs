using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SickHunterFood() : PeerPatch(94)
{
    private static SickHunterFood? active;
    private readonly List<object> partners = new();
    private Type story = null!, rpc = null!;

    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    protected override void Reset() => partners.Clear();

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        var change = AccessTools.DeclaredMethod(target.GetType("RainMeadow.StoryRPCs", true)!, "ChangeFood");
        var illness = Type.GetType("RedsIllness, Assembly-CSharp", true)!;
        var eat = AccessTools.DeclaredMethod(illness, "AddFood", [typeof(int)]);
        var nibble = AccessTools.DeclaredMethod(illness, "AddQuarterFood", Type.EmptyTypes);
        if (change?.GetParameters() is not { Length: 1 } args || args[0].ParameterType != typeof(short) || eat == null || nibble == null ||
            AccessTools.DeclaredField(illness, "floatFood")?.FieldType != typeof(float))
            throw new InvalidOperationException("The food of a sick Hunter has changed.");
        active = this;
        harmony.Patch(eat, prefix: new HarmonyMethod(typeof(SickHunterFood), nameof(UseSharedFood)));
        harmony.Patch(nibble, prefix: new HarmonyMethod(typeof(SickHunterFood), nameof(UseSharedFood)));
    }

    // A long load can end the connection between two patched games for a moment. Both still share their food.
    protected override void Tick()
    {
        foreach (var peer in Peers)
            if (!partners.Contains(peer)) partners.Add(peer);
    }

    // Without this fix, a sick guest keeps asking the host to undo every change of the shared food.
    private bool Trusts(object player) => partners.Contains(player);

    // Meadow writes the shared food and then calls AddFood(0), where the illness would put its own count back.
    private static void UseSharedFood(object __instance)
    {
        if (active is not { } patch || patch.Lobby is not { } lobby || !patch.story.IsInstanceOfType(Get(lobby, "gameMode"))) return;
        if (patch.IsHost)
        {
            if (Get(Get(patch.rpc, "currentRPCEvent"), "from") is { } sender && !patch.Trusts(sender)) return;
        }
        else if (patch.Host == null || !patch.Trusts(patch.Host)) return;
        var state = Get(Get(__instance, "player"), "playerState");
        if (Get(state, "foodInStomach") is not int food || Get(state, "quarterFoodPoints") is not int quarters) return;
        // The part below a quarter is not shared. It stays with the player who ate.
        float own = (float)Get(__instance, "floatFood")! * 4f;
        Set(__instance, "floatFood", (food * 4 + quarters + own - (float)Math.Floor(own)) / 4f);
    }
}
