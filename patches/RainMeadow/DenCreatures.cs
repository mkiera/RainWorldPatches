using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class DenCreatures() : MeadowPatch(74)
{
    private static Type manager = null!, story = null!, physical = null!, creature = null!;
    private static Func<object, object> item = null!;
    private static Func<object, object?> roomOf = null!;
    private static Func<object, IList> entities = null!, creatures = null!, dens = null!;
    private static Func<object, bool> inDen = null!, inNode = null!;
    private static MethodInfo session = null!;
    private static bool activating;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        physical = target.GetType("RainMeadow.OnlinePhysicalObject", true)!;
        var online = target.GetType("RainMeadow.OnlineEntity", true)!;
        var resource = target.GetType("RainMeadow.OnlineResource", true)!;
        var entity = Type.GetType("AbstractWorldEntity, Assembly-CSharp", true)!;
        var room = entity.Assembly.GetType("AbstractRoom", true)!;
        creature = entity.Assembly.GetType("AbstractCreature", true)!;
        item = Getter<object>(physical, "apo");
        roomOf = Getter<object?>(entity, "Room");
        entities = Getter<IList>(room, "entities");
        creatures = Getter<IList>(room, "creatures");
        dens = Getter<IList>(room, "entitiesInDens");
        inDen = Getter<bool>(entity, "InDen");
        inNode = Getter<bool>(entity, "pos", "NodeDefined");

        session = Method(target.GetType("RainMeadow.Extensions", true)!, "GetResource", room);

        var enter = AccessTools.DeclaredMethod(target.GetType("RainMeadow.RainMeadow", true)!, "AbstractRoom_MoveEntityToDen");
        if (enter?.GetParameters() is not { Length: 3 } args || args[2].ParameterType != entity)
            throw new InvalidOperationException("Rain Meadow's den entry has changed.");
        harmony.Patch(enter, postfix: Hook(nameof(Entered)));
        harmony.Patch(Method(target.GetType("RainMeadow.AbstractPhysicalObjectState", true)!, "ReadTo", online),
            prefix: Hook(nameof(BeforeRead)), postfix: Hook(nameof(AfterRead)));
        harmony.Patch(Method(physical, "JoinImpl", resource, target.GetType("RainMeadow.OnlineEntity+EntityState", true)!),
            postfix: Hook(nameof(Joined)));
        harmony.Patch(Method(physical, "LeaveImpl", resource), postfix: Hook(nameof(Left)));
        harmony.Patch(Method(target.GetType("RainMeadow.RoomSession", true)!, "ActivateImpl"),
            prefix: Hook(nameof(BeginActivate)), finalizer: Hook(nameof(EndActivate)));
        harmony.Patch(Method(online, "Request"), prefix: Hook(nameof(CanRequest)));
    }

    protected override void Cleanup() => activating = false;

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(DenCreatures), name);
    private static Func<object, T> Getter<T>(Type type, params string[] path)
    {
        var instance = Expression.Parameter(typeof(object));
        var value = path.Aggregate((Expression)Expression.Convert(instance, type), Expression.PropertyOrField);
        return Expression.Lambda<Func<object, T>>(value, instance).Compile();
    }

    private static bool Story => story.IsInstanceOfType(Get(Get(manager, "lobby"), "gameMode"));

    // The creature's owner counts down its stay and the host saves it, so every copy needs the entry.
    private static void Entered(object __2) => List(__2);
    private static void Joined(object __instance) => List(item(__instance));
    private static void Left(object __instance)
    {
        if (Get(__instance, "primaryResource") != null) List(item(__instance));
    }

    private static void BeforeRead(object __0, out object? __state) =>
        __state = physical.IsInstanceOfType(__0) && inDen(item(__0)) ? roomOf(item(__0)) : null;

    private static void AfterRead(object __0, object? __state)
    {
        if (!physical.IsInstanceOfType(__0)) return;
        var apo = item(__0);
        if (inDen(apo)) List(apo);
        else if (__state != null && dens(__state).Contains(apo) && Story)
        {
            dens(__state).Remove(apo);
            if (roomOf(apo) is not { } room) return;
            Add(entities(room), apo);
            if (creature.IsInstanceOfType(apo)) Add(creatures(room), apo);
            // Meadow does the same when a creature walks in, so its next owner knows which room to share it in.
            if (session.Invoke(null, [room]) is { } shared) Call(shared, "ApoEnteringRoom", apo, Get(apo, "pos"));
        }
    }

    private static void List(object apo)
    {
        // A swallowed item also counts as in a den, but has no node.
        if (!inDen(apo) || !inNode(apo) || roomOf(apo) is not { } room ||
            dens(room).Contains(apo) && !entities(room).Contains(apo) || !Story || Get(apo, "slatedForDeletion") is true) return;
        entities(room).Remove(apo);
        creatures(room).Remove(apo);
        Add(dens(room), apo);
    }

    private static void Add(IList list, object apo)
    {
        if (!list.Contains(apo)) list.Add(apo);
    }

    // A new owner does not know how long the creature still stays, so it keeps its owner until it comes out.
    private static void BeginActivate() => activating = true;
    private static void EndActivate() => activating = false;
    private static bool CanRequest(object __instance) =>
        !activating || !physical.IsInstanceOfType(__instance) || !inDen(item(__instance)) || !Story;
}
