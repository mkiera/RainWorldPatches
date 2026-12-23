using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class BombHits() : MeadowPatch(104)
{
    private sealed class Tally
    {
        internal readonly Dictionary<object, float> Sent = new();
        internal float Taken;
        internal int LastHit, LastOwn;
        internal bool Own;
    }

    // A blast hits for a fifth of a second. A game that freezes for a second sends its share that much later.
    private const int BlastMs = 500, LateMs = 3000;
    private static Type _manager = null!, _extensions = null!, _rpc = null!, _health = null!, _weapon = null!;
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
            _health = args[1].ParameterType.Assembly.GetType("HealthState", true)!;
            _weapon = _health.Assembly.GetType("Weapon", true)!;
            harmony.Patch(hurt, prefix: new HarmonyMethod(typeof(BombHits), nameof(OwnBlast)));
        }
        var receive = AccessTools.DeclaredMethod(target.GetType("RainMeadow.OnlineCreature", true)!, "CreatureViolence");
        if (receive?.GetParameters() is not { Length: 7 } hit || hit[0].ParameterType.Name != "OnlinePhysicalObject" || hit[4].ParameterType.Name != "DamageType" || hit[5].ParameterType != typeof(float))
            throw new InvalidOperationException("Rain Meadow's damage message has changed.");
        harmony.Patch(receive, prefix: new HarmonyMethod(typeof(BombHits), nameof(OtherBlast)));
    }

    protected override void Cleanup()
    {
        _tallies = new();
        _applying = false;
    }

    private static bool Controls(object? creature) => Get(creature, "isMine") is true && Get(creature, "isPending") is false;

    // Every copy of the room reports its own blast, and none of them is sure to go off or to have the bomb in the right place.
    // So the creature loses what the strongest copy reports, not the sum. Returns false when this hit adds nothing to that.
    private static bool Take(object creature, object source, bool own, ref float damage)
    {
        var tally = _tallies.GetOrCreateValue(creature);
        int now = Environment.TickCount;
        if (own && tally.Own && unchecked(now - tally.LastOwn) > BlastMs || unchecked(now - tally.LastHit) > LateMs)
        {
            tally.Own = false;
            tally.Sent.Clear();
            tally.Taken = 0f;
        }
        if (own) (tally.Own, tally.LastOwn) = (true, now);
        tally.LastHit = now;
        tally.Sent.TryGetValue(source, out float sent);
        tally.Sent[source] = sent += damage;
        float more = sent - tally.Taken;
        if (more <= 0f) return false;
        tally.Taken = sent;
        // Creatures without health die from one hit that is strong enough, so theirs stays whole.
        if (more < damage && _health.IsInstanceOfType(Get(Get(creature, "apo"), "state"))) damage = more;
        return true;
    }

    private static bool OwnBlast(Delegate __0, object __1, object? __2, object? __3, object? __4, object? __5, object? __6, float __7, object? __8)
    {
        bool nested = _applying;
        if (!nested)
        {
            if (Get(_manager, "lobby") is not { } lobby || Get(lobby, "gameMode")?.GetType().Name == "MeadowGameMode" ||
                Get(_rpc, "currentRPCEvent") != null || !IsWeaponBlast(Get(__1, "room"))) return true;
            var creature = Call(_extensions, "GetOnlineObject", Get(__1, "abstractPhysicalObject"));
            if (!Controls(creature)) return true;
            if (!Take(creature!, Get(_manager, "mePlayer")!, true, ref __7)) return false;
        }
        // A lizard's own damage method calls the creature one, which is the same hit.
        _applying = true;
        try { __0.DynamicInvoke(__1, __2, __3, __4, __5, __6, __7, __8); }
        finally { _applying = nested; }
        return false;
    }

    private static bool IsWeaponBlast(object? room) =>
        Get(room, "updateList") is System.Collections.IList list && Get(room, "updateIndex") is int index && index >= 0 && index < list.Count &&
        list[index] is { } blast && blast.GetType().Name == "Explosion" && _weapon.IsInstanceOfType(Get(blast, "sourceObject"));

    private static bool OtherBlast(object __instance, object? __0, object __4, ref float __5) =>
        __0 != null || EnumValue(__4) != "Explosion" || !Controls(__instance) ||
        Get(Get(_rpc, "currentRPCEvent"), "from") is not { } from || Get(from, "isMe") is true || Take(__instance, from, false, ref __5);
}
