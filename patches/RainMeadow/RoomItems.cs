using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RoomItems() : MeadowPatch(76)
{
    private static Type _manager = null!, _story = null!;
    private static MeadowMap _rooms = null!, _objects = null!;
    private static readonly ConditionalWeakTable<object, List<object>> Placed = new();
    private static object? _loading;
    private static HashSet<object> _known = new();
    private static bool _script;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _story = target.GetType("RainMeadow.StoryGameMode", true)!;
        _rooms = new MeadowMap(target, "RainMeadow.RoomSession");
        _objects = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
        var room = Type.GetType("Room, Assembly-CSharp", true)!;
        var script = room.Assembly.GetType("RoomSpecificScript", true)!;
        harmony.Patch(Method(room, "LoadFromDataString"), prefix: Hook(nameof(StartLoad)), finalizer: Hook(nameof(EndLoad)));
        harmony.Patch(Method(script, "AddRoomSpecificScript"), prefix: Hook(nameof(StartScript)), postfix: Hook(nameof(EndScript)));
        harmony.Patch(Method(target.GetType("RainMeadow.WorldSession", true)!, "ApoEnteringWorld"), prefix: Hook(nameof(Register)));
        harmony.Patch(Method(target.GetType("RainMeadow.RoomSession", true)!, "AvailableImpl"), prefix: Hook(nameof(Settle)));
        harmony.Patch(Method(_story, "ShouldSpawnRoomItems"), postfix: Hook(nameof(PlaceAll)));
    }

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(RoomItems), name);

    private static object? Mode => Get(Get(_manager, "lobby"), "gameMode") is { } mode && _story.IsInstanceOfType(mode) ? mode : null;
    private static bool Mine(object session) => Get(session, "owner") == null || Get(session, "isOwner") is true;

    // The room asks for its owner only after this method has placed the items.
    private static void StartLoad(object __instance)
    {
        var room = Get(__instance, "abstractRoom");
        if (Mode == null || Get(room, "firstTimeRealized") is not true ||
            _rooms.Find(room) is not { } session || Get(session, "isActive") is not false) return;
        _loading = session;
        _known = new(Items(Get(room, "entities")));
    }

    private static void EndLoad()
    {
        if (_loading is not { } session) return;
        _loading = null;
        _script = false;
        if (Mode is not { } mode) return;
        var world = Get(session, "worldSession");
        // Pearls on strings, and objects Meadow does not share, belong to each copy. Patch 28 keeps popcorn plants.
        var items = Items(Get(Get(session, "absroom"), "entities")).Where(item => !_known.Contains(item) &&
            Get(item, "realizedObject") == null && Get(item, "destroyOnAbstraction") is false &&
            Call(mode, "ShouldSyncAPOInWorld", world, item) is true && Call(mode, "ShouldSyncAPOInRoom", session, item) is true &&
            Call(mode, "ShouldRegisterAPO", session, item) is true).ToList();
        _known = new();
        if (items.Count == 0) return;
        Placed.GetOrCreateValue(session).AddRange(items);
        if (Get(session, "isAvailable") is true) Settle(session);
    }

    private static void StartScript(object __0, out HashSet<object>? __state)
    {
        __state = _loading == null ? null : new(Items(Get(Get(__0, "abstractRoom"), "entities")));
        _script = __state != null;
    }

    private static void EndScript(object __0, HashSet<object>? __state)
    {
        _script = false;
        if (__state != null)
            _known.UnionWith(Items(Get(Get(__0, "abstractRoom"), "entities")).Where(item => !__state.Contains(item)));
    }

    // Registering an item shows it to the other players at once.
    private static bool Register(object __instance) =>
        _loading == null || _script || !ReferenceEquals(Get(_loading, "worldSession"), __instance);

    // Another player's room becomes available only once that player has shared its items.
    private static void Settle(object __instance)
    {
        if (!Placed.TryGetValue(__instance, out var items)) return;
        Placed.Remove(__instance);
        var room = Get(__instance, "absroom");
        if (Get(room, "entities") is not IList entities || Get(__instance, "worldSession") is not { } world) return;
        bool mine = Mine(__instance);
        foreach (var item in items)
        {
            if (_objects.Find(item) != null || !entities.Contains(item)) continue;
            // This also shares the items of a room the player left before it finished loading.
            if (mine) Call(world, "ApoEnteringWorld", item);
            else
            {
                entities.Remove(item);
                (Get(room, "creatures") as IList)?.Remove(item);
                Set(item, "slatedForDeletion", true);
            }
        }
    }

    // A host that watches a friend can still win the room, and the other player then drops their items.
    private static void PlaceAll(object __1, ref bool __result)
    {
        if (ReferenceEquals(_loading, __1) && Mine(__1)) __result = true;
    }

    protected override void Cleanup()
    {
        _loading = null;
        _known = new();
        _script = false;
    }
}
