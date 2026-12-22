using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RubiconIterators() : MeadowPatch(69)
{
    private static Type online = null!, moon = null!;
    private static object pebbles = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        online = target.GetType("RainMeadow.OnlineManager", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var realize = AccessTools.DeclaredMethod(meadow, "AbstractPhysicalObject_Realize")
            ?? throw new MissingMethodException(meadow.FullName, "AbstractPhysicalObject_Realize");
        var parameters = realize.GetParameters();
        if (parameters.Length != 2 || !PatchProcessor.GetOriginalInstructions(realize).Any(i =>
            i.operand is ConstructorInfo { DeclaringType.FullName: "Oracle" }))
            throw new InvalidOperationException("Rain Meadow's iterator creation changed.");
        var game = parameters[1].ParameterType.Assembly;
        var room = game.GetType("Room", true)!;
        if (AccessTools.Field(room, "oracleWantToSpawn") == null) throw new MissingFieldException(room.FullName, "oracleWantToSpawn");
        pebbles = Get(game.GetType("Oracle+OracleID", true), "SS") ?? throw new MissingFieldException("OracleID", "SS");
        // The More Slugcats IDs are registered after the patches load.
        moon = game.GetType("MoreSlugcats.MoreSlugcatsEnums+OracleID", true)!;
        harmony.Patch(realize, prefix: new HarmonyMethod(typeof(RubiconIterators), nameof(ChooseIterator)));
    }

    private static void ChooseIterator(object __1)
    {
        if (EnumValue(Get(__1, "type")) != "Oracle" || Get(online, "lobby") == null) return;
        var location = Get(__1, "Room");
        if (Text(location, "name") != "HR_AI" || Get(location, "realizedRoom") is not { } room) return;
        // The game sets this only where it creates the pair itself. Every later copy needs it to know which iterator it is.
        Set(room, "oracleWantToSpawn", IsMoon(__1) ? Get(moon, "DM") : pebbles);
    }

    private static bool IsMoon(object item)
    {
        // The game creates Five Pebbles first, so he has the lower number of the two on the creator's copy.
        var iterators = ((IDictionary)Get(online, "recentEntities")!).Values.Cast<object>()
            .Where(e => EnumValue(Get(Get(e, "apo"), "type")) == "Oracle" &&
                ReferenceEquals(Get(Get(e, "apo"), "world"), Get(item, "world"))).ToList();
        var id = Get(iterators.FirstOrDefault(e => ReferenceEquals(Get(e, "apo"), item)), "id");
        if (id != null && iterators.Select(e => Get(e, "id")).FirstOrDefault(other =>
            !Equals(other, id) && Equals(Get(other, "originalOwner"), Get(id, "originalOwner"))) is { } partner)
            return (int)Get(id, "id")! > (int)Get(partner, "id")!;
        // Only the iterators that were ascended earlier are in this room.
        var save = Get(Get(Get(Get(Get(item, "world"), "game"), "session"), "saveState"), "deathPersistentSaveData");
        return Get(save, "ripPebbles") is not true || Get(save, "ripMoon") is true;
    }
}
