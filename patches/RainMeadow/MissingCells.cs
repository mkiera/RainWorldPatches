using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MissingCells() : MeadowPatch(121)
{
    private const int Settle = 80;
    private static Type _manager = null!, _story = null!, _item = null!;
    private static MethodInfo _world = null!;
    private static ConditionalWeakTable<object, Cycle> _cycles = new();

    private sealed class Cycle
    {
        internal bool Taken;
        internal int Ticks;
    }

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var game = Type.GetType("RainWorldGame, Assembly-CSharp", true)!;
        _item = game.Assembly.GetType("AbstractPhysicalObject", true)!;
        var world = game.Assembly.GetType("World", true)!;
        _world = AccessTools.Method(target.GetType("RainMeadow.Extensions", true)!, "GetResource", [world])
            ?? throw new MissingMethodException("RainMeadow.Extensions", "GetResource");
        var save = game.Assembly.GetType("SaveState", true)!;
        if (new[] { "regionStates", "regionLoadStrings", "objectTrackers" }.Any(name => AccessTools.Field(save, name) == null) ||
            AccessTools.Field(game, "spawnedPendingObjects") == null)
            throw new InvalidOperationException("The saved items of a campaign have changed.");
        harmony.Patch(AccessTools.DeclaredMethod(game, "Update"), postfix: new HarmonyMethod(typeof(MissingCells), nameof(Updated)));
    }

    protected override void Cleanup() => _cycles = new();

    private static void Updated(object __instance)
    {
        if (Get(_manager, "lobby") is not { } lobby || !_story.IsInstanceOfType(Get(lobby, "gameMode")) ||
            Get(Get(__instance, "session"), "saveState") is not { } save || Get(save, "miscWorldSaveData") is not { } misc) return;
        // Until the cycle after the core went dark, every player can still take a cell there.
        var cycle = _cycles.GetValue(__instance, _ => new Cycle { Taken = Get(misc, "pebblesEnergyTaken") is true });
        if (!cycle.Taken) return;
        if (Get(lobby, "isOwner") is not true || Get(misc, "moonHeartRestored") is true || Get(__instance, "spawnedPendingObjects") is not true ||
            Get(Get(__instance, "manager"), "upcomingProcess") != null || Receiver(__instance, lobby, save) is not { } player)
        {
            cycle.Ticks = 0;
            return;
        }
        if (++cycle.Ticks < Settle) return;
        cycle.Ticks = 0;
        var room = Get(player, "Room")!;
        var cell = Activator.CreateInstance(_item, Get(__instance, "world"), CellType, null, Get(player, "pos"), Call(__instance, "GetNewID"))!;
        Call(room, "AddEntity", cell);
        Call(cell, "RealizeInRoom");
    }

    private static object CellType => Get(FindType("MoreSlugcats.MoreSlugcatsEnums+AbstractObjectType"), "EnergyCell")!;

    private static object? Receiver(object game, object lobby, object save)
    {
        if (Get(game, "world") is not { } world || _world.Invoke(null, [world]) is not { } session ||
            Get(session, "isActive") is not true || Get(session, "isOwner") is not true) return null;
        var players = new HashSet<object>();
        object? receiver = null;
        foreach (var pair in Items(Get(lobby, "playerAvatars")))
        {
            // The host cannot see what a player in another region carries.
            if (Get(pair, "Key") is not { } owner || Get(pair, "Value") is not { } id || Call(id, "FindEntity", true) is not { } avatar ||
                Get(avatar, "apo") is not { } body || !ReferenceEquals(Get(body, "world"), world)) return null;
            players.Add(owner);
            if (Get(body, "Room") is not { } room || Get(room, "shelter") is not true || Get(room, "realizedRoom") is not { } real ||
                Get(real, "readyForAI") is not true || Get(body, "realizedObject") is not { } slugcat || !ReferenceEquals(Get(slugcat, "room"), real) ||
                Get(Get(real, "shelterDoor"), "IsClosing") is true) continue;
            if (receiver == null || Get(owner, "isMe") is not true) receiver = body;
        }
        return receiver != null && Cells(world, session, save) < players.Count ? receiver : null;
    }

    private static int Cells(object world, object session, object save)
    {
        // An item in a pipe is in no room, but the online world still lists it.
        var here = new HashSet<object>(Items(Get(session, "activeEntities")).Select(e => Get(e, "apo")).Where(IsCell)!);
        foreach (var room in Items(Get(world, "abstractRooms")))
            here.UnionWith(Items(Get(room, "entities")).Where(IsCell));
        int count = here.Count;
        var region = Get(world, "region");
        var loaded = Slots(Get(save, "regionStates"));
        var stored = Slots(Get(save, "regionLoadStrings"));
        var names = Slots(Get(Get(save, "progression"), "regionNames"));
        for (int i = 0; i < names.Length; i++)
        {
            if (Get(region, "regionNumber") is int current && current == i) continue;
            int left = loaded.ElementAtOrDefault(i) is { } state
                ? Items(Get(state, "savedObjects")).Count(o => IsSavedCell((string)o))
                : ((stored.ElementAtOrDefault(i) as string) ?? "").Split(["<rgC>"], StringSplitOptions.None).Count(IsSavedCell);
            // The game brings a tracked cell back in the region where it was last seen.
            if (left == 0 && Items(Get(save, "objectTrackers")).Any(t => EnumValue(Get(t, "repType")) == "EnergyCell" && Text(t, "lastSeenRegion") == (string?)names[i])) left = 1;
            count += left;
        }
        return count;
    }

    private static object?[] Slots(object? value) => value is System.Collections.IEnumerable items ? items.Cast<object?>().ToArray() : [];
    private static bool IsSavedCell(string item) => item.Contains("<oA>EnergyCell<oA>");

    private static bool IsCell(object? item) =>
        EnumValue(Get(item, "type")) == "EnergyCell" && Get(item, "destroyOnAbstraction") is not true && Get(item, "slatedForDeletion") is not true;
}
