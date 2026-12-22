using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class ItemRegrowth() : MeadowPatch(72)
{
    private static readonly Random Roll = new();
    private static Type _manager = null!, _names = null!, _mods = null!;
    private static ConstructorInfo _settings = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var save = Type.GetType("SaveState, Assembly-CSharp", true)!;
        Type Game(string name) => save.Assembly.GetType(name, true)!;
        _names = Game("RainWorld");
        _mods = Game("ModManager");
        _settings = Game("RoomSettings").GetConstructor(
            [typeof(string), Game("Region"), typeof(bool), typeof(bool), Game("SlugcatStats+Timeline"), Game("RainWorldGame")])
            ?? throw new MissingMethodException("RoomSettings", ".ctor");
        var report = AccessTools.DeclaredMethod(meadow, "SaveState_ReportConsumedItem");
        var types = report?.GetParameters().Select(p => p.ParameterType).ToArray();
        if (types is not { Length: 7 } || !report!.IsStatic || types[2] != Game("World") || types[4] != typeof(int) ||
            types[5] != typeof(int) || types[6] != typeof(int))
            throw new MissingMethodException(meadow.FullName, "SaveState_ReportConsumedItem");
        var tick = AccessTools.DeclaredMethod(save, "RainCycleTick", [Game("RainWorldGame"), typeof(bool)])
            ?? throw new MissingMethodException(save.FullName, "RainCycleTick");
        harmony.Patch(report, prefix: new HarmonyMethod(typeof(ItemRegrowth), nameof(Report)));
        harmony.Patch(tick, prefix: new HarmonyMethod(typeof(ItemRegrowth), nameof(Repair)));
    }

    private static bool Online => Get(_manager, "lobby") != null;

    // Meadow creates other players' copies of an item without its regrow range, so those copies report "never".
    private static void Report(object __2, int __4, int __5, ref int __6)
    {
        if (__6 == -1 && Online) __6 = Wait(__2, __4, __5);
    }

    // An item with a regrow range never stores -1 in the base game, so such an entry comes from this bug.
    private static void Repair(object __instance, object __0)
    {
        if (!Online || Get(__0, "world") is not { } world) return;
        var picked = Items(Get(__instance, "regionStates")).Where(r => r != null)
            .SelectMany(r => Items(Get(r, "consumedItems")))
            .Concat(Items(Get(Get(__instance, "deathPersistentSaveData"), "consumedFlowers")));
        foreach (var item in picked)
            if (Get(item, "waitCycles") is -1 && Get(item, "originRoom") is int room && Get(item, "placedObjectIndex") is int index)
                Set(item, "waitCycles", Wait(world, room, index));
    }

    private static int Wait(object world, int room, int index)
    {
        if (room < 0 || index < 0) return -1;
        var placed = Items(Get(Settings(world, room), "placedObjects")).ElementAtOrDefault(index);
        return Get(Get(placed, "data"), "minRegen") is int min && min > 0 && Get(Get(placed, "data"), "maxRegen") is int max
            ? Roll.Next(min, Math.Max(min, max) + 1) : -1;
    }

    private static object? Settings(object world, int index)
    {
        var room = Call(world, "GetAbstractRoom", index);
        if (Get(Get(room, "realizedRoom"), "roomSettings") is { } loaded) return loaded;
        if (Get(_names, "roomIndexToName") is not Dictionary<int, string> names || !names.TryGetValue(index, out var name) ||
            Get(world, "game") is not { } game) return null;
        if (room != null) name = Text(room, "FileName");
        // The game loads other settings for these rooms once Pebbles' cell is gone.
        if (name.StartsWith("RM_", StringComparison.OrdinalIgnoreCase) && Get(_mods, "MSC") is true &&
            Get(Get(Get(Get(game, "session"), "saveState"), "miscWorldSaveData"), "pebblesEnergyTaken") is true) name += "-2";
        return _settings.Invoke([name, null, false, false, Get(game, "TimelinePoint"), game]);
    }
}
