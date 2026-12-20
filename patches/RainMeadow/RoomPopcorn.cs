using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RWCompanion.Mod;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RoomPopcorn() : MeadowPatch(28)
{
    private static Type _manager = null!;
    private static MeadowMap _rooms = null!;
    private static MeadowMap _objects = null!;
    private static readonly ConditionalWeakTable<object, List<object>> Pending = new();
    private static readonly List<WeakReference<object>> WaitingRooms = new();

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _rooms = new MeadowMap(target, "RainMeadow.RoomSession");
        _objects = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
        var room = target.GetType("RainMeadow.RoomSession", true)!;
        var activate = AccessTools.DeclaredMethod(room, "ActivateImpl", Type.EmptyTypes)
            ?? throw new MissingMethodException(room.FullName, "ActivateImpl");
        var gameRoom = Type.GetType("Room, Assembly-CSharp", true)!;
        var loaded = AccessTools.DeclaredMethod(gameRoom, "Loaded", Type.EmptyTypes)
            ?? throw new MissingMethodException(gameRoom.FullName, "Loaded");
        harmony.Patch(activate, prefix: new HarmonyMethod(typeof(RoomPopcorn), nameof(Activate)));
        harmony.Patch(loaded, transpiler: new HarmonyMethod(typeof(RoomPopcorn), nameof(DelayPlants)));
    }

    private static IEnumerable<CodeInstruction> DelayPlants(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        // Meadow adds the plant at the end of PlaceInRoom even when a prefix skips its initialization.
        var code = instructions.ToList();
        int sites = 0;
        for (int i = code.Count - 6; i >= 1; i--)
        {
            if (code[i].operand is not MethodInfo { Name: "Realize", DeclaringType.Name: "AbstractPhysicalObject" } ||
                !code[i - 1].IsLdloc() || !code[i + 1].IsLdloc() || !Equals(code[i - 1].operand, code[i + 1].operand) ||
                code[i + 2].operand is not FieldInfo { Name: "realizedObject" } || code[i + 3].opcode != OpCodes.Ldarg_0 ||
                code[i + 4].operand is not MethodInfo { Name: "PlaceInRoom", DeclaringType.Name: "PhysicalObject" }) continue;

            var skip = generator.DefineLabel();
            code[i + 5].labels.Add(skip);
            code.InsertRange(i, [
                new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[i]),
                CodeInstruction.Call(typeof(RoomPopcorn), nameof(Defer)),
                new(OpCodes.Brtrue, skip),
                code[i - 1].Clone()
            ]);
            sites++;
        }
        if (sites != 2) throw new InvalidOperationException("The room's popcorn plant placement has changed.");
        return code;
    }

    private static bool Defer(object cob, object gameRoom)
    {
        if (GameAccess.Get(_manager, "lobby") == null || cob.GetType().FullName != "SeedCob+AbstractSeedCob") return false;
        var room = GameAccess.Get(gameRoom, "abstractRoom");
        if (GameAccess.Get(room, "firstTimeRealized") is not true ||
            ReferenceEquals(GameAccess.Get(room, "realizedRoom"), gameRoom) ||
            !Equals(GameAccess.Get(cob, "originRoom"), GameAccess.Get(room, "index")) ||
            _rooms.Find(room) is not { } session || GameAccess.Get(session, "isActive") is not false ||
            _objects.Find(cob) != null || GameAccess.Get(room, "entities") is not IList entities)
            return false;

        // Room.Loaded creates the local plant before Meadow assigns a room owner.
        int index = entities.IndexOf(cob);
        if (index < 0) return false;
        if (!Pending.TryGetValue(session, out var plants))
        {
            plants = new List<object>();
            Pending.Add(session, plants);
            WaitingRooms.RemoveAll(r => !r.TryGetTarget(out _));
            WaitingRooms.Add(new WeakReference<object>(session));
        }
        plants.Add(cob);
        entities.RemoveAt(index);
        return true;
    }

    private static void Activate(object __instance)
    {
        if (!Pending.TryGetValue(__instance, out var plants)) return;
        WaitingRooms.RemoveAll(r => !r.TryGetTarget(out var room) || ReferenceEquals(room, __instance));
        Pending.Remove(__instance);
        Restore(__instance, plants);
    }

    private static void Restore(object session, List<object> plants)
    {
        var room = GameAccess.Get(session, "absroom");
        if (!ReferenceEquals(_rooms.Find(room), session) || GameAccess.Get(room, "entities") is not IList entities) return;
        var mode = GameAccess.Get(GameAccess.Get(_manager, "lobby"), "gameMode");
        var world = GameAccess.Get(GameAccess.Get(session, "worldSession"), "world");
        if (mode == null || GameAccess.Get(world, "game") is not { } game ||
            GameAccess.Call(mode, "ShouldSpawnRoomItems", game, session) is not true) return;
        foreach (var plant in plants)
            if (_objects.Find(plant) == null && !entities.Contains(plant))
                entities.Add(plant);
    }

    protected override void Cleanup()
    {
        foreach (var reference in WaitingRooms)
        {
            if (!reference.TryGetTarget(out var session) || !Pending.TryGetValue(session, out var plants)) continue;
            Pending.Remove(session);
            Restore(session, plants);
        }
        WaitingRooms.Clear();
    }
}
