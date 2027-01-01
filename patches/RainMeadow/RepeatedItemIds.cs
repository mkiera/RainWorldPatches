using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RepeatedItemIds() : MeadowPatch(122)
{
    private static Type _manager = null!;
    private static ConstructorInfo _id = null!;
    private static object _kind = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var id = target.GetType("RainMeadow.OnlineEntity+EntityId", true)!;
        var kind = target.GetType("RainMeadow.OnlineEntity+EntityId+IdType", true)!;
        _kind = Enum.Parse(kind, "apo");
        _id = id.GetConstructor([typeof(ushort), kind, typeof(int)]) ?? throw new MissingMethodException(id.FullName, ".ctor");
        if (!typeof(IDictionary).IsAssignableFrom(AccessTools.Field(_manager, "recentEntities")?.FieldType) ||
            AccessTools.Field(Type.GetType("RainWorldGame, Assembly-CSharp", true), "nextIssuedId")?.FieldType != typeof(int))
            throw new InvalidOperationException("The list of online items has changed.");
        var create = AccessTools.DeclaredMethod(target.GetType("RainMeadow.OnlinePhysicalObject", true)!, "NewFromApo");
        harmony.Patch(create, prefix: new HarmonyMethod(typeof(RepeatedItemIds), nameof(SkipUsed)));
    }

    // Meadow replaces an ID that is still in use with the next one, without a check that this one is free.
    private static void SkipUsed(object __0)
    {
        if (Get(_manager, "recentEntities") is not IDictionary used || Get(Get(__0, "ID"), "number") is not int number ||
            Get(Get(_manager, "mePlayer"), "inLobbyId") is not ushort owner || !used.Contains(Id(owner, number)) ||
            Get(Get(__0, "world"), "game") is not { } game || Get(game, "nextIssuedId") is not int last) return;
        int next = last;
        while (used.Contains(Id(owner, next + 1))) next++;
        if (next != last) Set(game, "nextIssuedId", next);
    }

    private static object Id(ushort owner, int number) => _id.Invoke([owner, _kind, number]);
}
