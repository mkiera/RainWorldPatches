using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SpearmasterMoon() : StoryEncounterPatch(55)
{
    private static SpearmasterMoon? active;
    private const int Mark = 1, Pearl = 2, Encounter = 4;
    private (WeakReference<object> Save, int Cycle, int Previous)? pendingVisit;

    protected override void Reset() => pendingVisit = null;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "SSOracleBehavior", "Update");
    }

    private static int Flags(object save) =>
        (Get(Data(save), "theMark") is true ? Mark : 0) |
        (Get(WorldData(save), "smPearlTagged") is true ? Pearl : 0);

    private static int Visits(object save) =>
        Get(Get(WorldData(save), "SLOracleState"), "playerEncounters") as int? ?? -1;

    private static void Before(object __instance, out (object? Save, int Flags, int Visits) __state)
    {
        __state = default;
        if (active?.Ready != true || Get(__instance, "oracle") is not { } oracle || EnumValue(Get(oracle, "ID")) != "DM" ||
            Save(Get(oracle, "room")) is not { } save || EnumValue(Get(save, "saveStateNumber")) != "Spear") return;
        __state = (save, Flags(save), Visits(save));
    }

    private static void After(object __instance, (object? Save, int Flags, int Visits) __state, bool __runOriginal)
    {
        if (!__runOriginal || __state.Save is not { } save) return;
        int changes = Flags(save) & ~__state.Flags;
        if (__state.Visits is >= 0 and < int.MaxValue && Visits(save) == __state.Visits + 1) changes |= Encounter;
        if (changes != 0) active?.Report(Get(Get(__instance, "oracle"), "room"), save, changes);
    }

    protected override bool Valid(string room, int change) => room == "DM_AI" && change is > 0 and <= (Mark | Pearl | Encounter);

    protected override void Record(object game, object save, int change)
    {
        var misc = WorldData(save)!;
        var data = Data(save)!;
        bool newMark = (change & Mark) != 0 && Get(data, "theMark") is false;
        // Moon counts the visit later in her dialogue. Accept one step from the local count for this mark.
        if (newMark && Get(save, "cycleNumber") is int cycle)
            pendingVisit = (new WeakReference<object>(save), cycle, Visits(save));
        if ((change & Encounter) != 0 && pendingVisit is { } visit && visit.Save.TryGetTarget(out var owner) &&
            ReferenceEquals(owner, save) && Equals(Get(save, "cycleNumber"), visit.Cycle))
        {
            pendingVisit = null;
            if (visit.Previous is >= 0 and < int.MaxValue && Visits(save) == visit.Previous)
                Set(Get(misc, "SLOracleState")!, "playerEncounters", visit.Previous + 1);
        }
        if ((change & Pearl) != 0) Set(misc, "smPearlTagged", true);
        if (!newMark) return;
        Set(data, "theMark", true);
        Set(data, "karma", Get(data, "karmaCap"));
        var camera = Items(Get(game, "cameras")).FirstOrDefault();
        if (Get(Get(camera, "hud"), "karmaMeter") is { } meter) Call(meter, "UpdateGraphic");
    }
}
