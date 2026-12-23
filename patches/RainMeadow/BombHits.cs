using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class BombHits() : MeadowPatch(104)
{
    private sealed class Tally
    {
        internal readonly Dictionary<object, int> Sent = new();
        internal int Taken, LastHit;
    }

    private const int BlastMs = 1000;
    private static Type _manager = null!, _extensions = null!, _rpc = null!;
    private static ConditionalWeakTable<object, Tally> _tallies = new();
    private static bool _applying;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _extensions = target.GetType("RainMeadow.Extensions", true)!;
        _rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        if (AccessTools.Field(_rpc, "currentRPCEvent") == null) throw new MissingFieldException(_rpc.FullName, "currentRPCEvent");
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        foreach (string name in new[] { "CreatureOnViolence", "Lizard_Violence" })
        {
            var hurt = AccessTools.DeclaredMethod(meadow, name);
            if (hurt?.GetParameters() is not { Length: 9 } args || !typeof(Delegate).IsAssignableFrom(args[0].ParameterType) ||
                !PatchProcessor.GetOriginalInstructions(hurt).Any(i => i.operand is FieldInfo { Name: "ScavengerBomb" }))
                throw new InvalidOperationException("Rain Meadow's bomb damage has changed.");
            harmony.Patch(hurt, prefix: new HarmonyMethod(typeof(BombHits), nameof(OwnBlast)));
        }
        var receive = AccessTools.DeclaredMethod(target.GetType("RainMeadow.OnlineCreature", true)!, "CreatureViolence");
        if (receive?.GetParameters() is not { Length: 7 } hit || hit[0].ParameterType.Name != "OnlinePhysicalObject" || hit[4].ParameterType.Name != "DamageType")
            throw new InvalidOperationException("Rain Meadow's damage message has changed.");
        harmony.Patch(receive, prefix: new HarmonyMethod(typeof(BombHits), nameof(OtherBlast)));
    }

    protected override void Cleanup()
    {
        _tallies = new();
        _applying = false;
    }

    private static bool Controls(object? creature) => Get(creature, "isMine") is true && Get(creature, "isPending") is false;

    // Every copy of the room reports its own blast, and none of them is sure to go off. So the hits of the copy with the most count.
    private static bool Count(object creature, object source)
    {
        var tally = _tallies.GetOrCreateValue(creature);
        if (unchecked(Environment.TickCount - tally.LastHit) > BlastMs)
        {
            tally.Sent.Clear();
            tally.Taken = 0;
        }
        tally.LastHit = Environment.TickCount;
        tally.Sent.TryGetValue(source, out int sent);
        tally.Sent[source] = ++sent;
        if (sent <= tally.Taken) return false;
        tally.Taken = sent;
        return true;
    }

    private static bool OwnBlast(Delegate __0, object __1, object? __2, object? __3, object? __4, object? __5, object? __6, object? __7, object? __8)
    {
        bool nested = _applying;
        if (!nested)
        {
            if (Get(_manager, "lobby") is not { } lobby || Get(lobby, "gameMode")?.GetType().Name == "MeadowGameMode" ||
                Get(_rpc, "currentRPCEvent") != null || !IsBombBlast(Get(__1, "room"))) return true;
            var creature = Call(_extensions, "GetOnlineObject", Get(__1, "abstractPhysicalObject"));
            if (!Controls(creature)) return true;
            if (!Count(creature!, Get(_manager, "mePlayer")!)) return false;
        }
        // A lizard's own damage method calls the creature one, which is the same hit.
        _applying = true;
        try { __0.DynamicInvoke(__1, __2, __3, __4, __5, __6, __7, __8); }
        finally { _applying = nested; }
        return false;
    }

    private static bool IsBombBlast(object? room) =>
        Get(room, "updateList") is System.Collections.IList list && Get(room, "updateIndex") is int index && index >= 0 && index < list.Count &&
        list[index] is { } blast && blast.GetType().Name == "Explosion" &&
        EnumValue(Get(Get(Get(blast, "sourceObject"), "abstractPhysicalObject"), "type")) is "ScavengerBomb" or "SingularityBomb";

    private static bool OtherBlast(object __instance, object? __0, object __4) =>
        __0 != null || EnumValue(__4) != "Explosion" || !Controls(__instance) ||
        Get(Get(_rpc, "currentRPCEvent"), "from") is not { } from || Get(from, "isMe") is true || Count(__instance, from);
}
