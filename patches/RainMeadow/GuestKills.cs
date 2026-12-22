using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class GuestKills() : MeadowPatch(81)
{
    private sealed class Death
    {
        public bool ByPlayer;
        public string? List;
    }

    private const string Soon = "respawnCreatures", Later = "waitRespawnCreatures";
    private static Type manager = null!, story = null!, creature = null!, lineage = null!, rpc = null!, world = null!;
    private static Func<object, bool> alive = null!;
    private static MethodInfo leave = null!;
    private static MeadowMap entities = null!;
    private static ConditionalWeakTable<object, Death> deaths = new();

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        if (AccessTools.Field(rpc, "currentRPCEvent") == null) throw new MissingFieldException(rpc.FullName, "currentRPCEvent");
        creature = Type.GetType("AbstractCreature, Assembly-CSharp", true)!;
        lineage = creature.Assembly.GetType("World+Lineage", true)!;
        world = target.GetType("RainMeadow.WorldSession", true)!;
        leave = Method(target.GetType("RainMeadow.OnlineResource", true)!, "OnEntityLeaveRequest", rpc, target.GetType("RainMeadow.OnlineEntity", true)!);
        entities = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
        var critter = Expression.Parameter(typeof(object));
        alive = Expression.Lambda<Func<object, bool>>(Expression.PropertyOrField(
            Expression.PropertyOrField(Expression.Convert(critter, creature), "state"), "alive"), critter).Compile();

        harmony.Patch(Method(target.GetType("RainMeadow.CreatureStateState", true)!, "ReadTo", creature),
            prefix: Hook(nameof(BeforeRead)), postfix: Hook(nameof(AfterRead)));
        harmony.Patch(Method(target.GetType("RainMeadow.RPCs", true)!, "KillFeedPvP", target.GetType("RainMeadow.OnlinePlayer", true)!,
            target.GetType("RainMeadow.OnlinePhysicalObject", true)!, typeof(int)), prefix: Hook(nameof(Killed)));
        harmony.Patch(Method(creature.Assembly.GetType("SaveState", true)!, "AddCreatureToRespawn", creature),
            prefix: Hook(nameof(BeforeList)), postfix: Hook(nameof(AfterList)));
        harmony.Patch(AccessTools.DeclaredPropertyGetter(rpc, "runDeferred") ?? throw new MissingMethodException(rpc.FullName, "runDeferred"),
            postfix: Hook(nameof(LeavesLate)));
    }

    protected override void Cleanup() => deaths = new();

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(GuestKills), name);

    private static bool Hosting => Get(manager, "lobby") is { } lobby && Get(lobby, "isOwner") is true && story.IsInstanceOfType(Get(lobby, "gameMode"));
    private static object? Save(object critter) => Get(Get(Get(Get(critter, "world"), "game"), "session"), "saveState");
    // Only creatures from this player's own world have a den number. Copies of a guest's creatures have -1.
    private static int Den(object critter) => Get(Get(critter, "ID"), "spawner") as int? ?? -1;

    private static void BeforeRead(object __0, out bool __state) => __state = alive(__0);

    private static void AfterRead(object __0, bool __state)
    {
        if (alive(__0) == __state || !Hosting || Den(__0) < 0 || Save(__0) is not { } save) return;
        var death = deaths.GetOrCreateValue(__0);
        if (__state)
        {
            // Meadow marks the creature dead before the game can list it.
            if (death.List == null) Call(save, "AddCreatureToRespawn", __0);
            if (death.ByPlayer) Delay(save, __0, death);
            return;
        }
        if (death.List != null) Numbers(save, death.List).Remove(Den(__0));
        deaths.Remove(__0);
    }

    // The owner's game tells everyone when a slugcat made the kill, and stock games do so too.
    private static void Killed(object? __1)
    {
        if (Get(__1, "apo") is not { } critter || !creature.IsInstanceOfType(critter) || Get(__1, "isMine") is not false || !Hosting ||
            !ReferenceEquals(Get(Get(rpc, "currentRPCEvent"), "from"), Get(__1, "owner")) || Den(critter) < 0 || Save(critter) is not { } save) return;
        var death = deaths.GetOrCreateValue(critter);
        death.ByPlayer = true;
        Delay(save, critter, death);
    }

    // A creature that falls out of the room dies and leaves at once. Its last state is in the same packet, but Meadow handles requests first.
    private static void LeavesLate(object __instance, ref bool __result)
    {
        if (__result || !Equals(Get(Get(__instance, "handler"), "method"), leave) || !world.IsInstanceOfType(Get(__instance, "target")) ||
            Items(Get(__instance, "args")).FirstOrDefault() is not { } entity || Get(entity, "apo") is not { } critter ||
            !creature.IsInstanceOfType(critter) || Get(entity, "isMine") is not false || !alive(critter) || Den(critter) < 0) return;
        __result = Hosting;
    }

    // The host's copy of a guest's creature can also die by itself, just before the guest's game says so.
    private static void BeforeList(object __instance, out int __state) => __state = Numbers(__instance, Later).Count;

    private static void AfterList(object __instance, object __0, int __state)
    {
        if (Den(__0) < 0 || !Hosting || Get(entities.Find(__0), "isMine") is not false) return;
        deaths.GetOrCreateValue(__0).List = Numbers(__instance, Later).Count > __state ? Later : Soon;
    }

    // As the game does for a slugcat's kill.
    private static void Delay(object save, object critter, Death death)
    {
        int den = Den(critter);
        if (death.List != Soon || !Numbers(save, Soon).Contains(den)) return;
        Numbers(save, Soon).Remove(den);
        Numbers(save, Later).Add(den);
        death.List = Later;
        var region = Get(critter, "world")!;
        if (Call(region, "GetSpawner", Get(critter, "ID")) is { } spawner && lineage.IsInstanceOfType(spawner)) Call(spawner, "ChanceToProgress", region);
    }

    private static IList Numbers(object save, string list) => (IList)Get(save, list)!;
}
