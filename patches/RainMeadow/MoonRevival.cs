using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MoonRevival() : StoryEncounterPatch(82)
{
    private const string Chamber = "SL_AI";
    private const int Revived = 1 << 16;
    private static MoonRevival? active;
    private WeakReference? visited;
    private int? known;

    // Only the visitor and the host take part. Other guests load the host's save after the sleep.
    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    protected override bool NeedsDownpour => false;
    protected override string Campaign => "Red";

    protected override void Reset() => visited = null;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "Oracle", "Update");
    }

    private static object Moon(object save) => Get(WorldData(save), "SLOracleState")!;
    private static int Count(object save, string field) => Get(Moon(save), field) as int? ?? 0;

    private static int State(object save) => Get(WorldData(save), "moonRevived") is not true ? 0 :
        Revived | Math.Min(Count(save, "playerEncounters"), 255) << 8 | Math.Min(Count(save, "neuronsLeft"), 255);

    private static void Before(object __instance, out object? __state)
    {
        __state = null;
        if (active is not { Ready: true, IsHost: false } patch || EnumValue(Get(__instance, "ID")) != "SL" ||
            Save(Get(__instance, "room")) is not { } save || EnumValue(Get(save, "saveStateNumber")) != "Red") return;
        if (!ReferenceEquals(patch.visited?.Target, save))
        {
            patch.visited = new WeakReference(save);
            patch.known = Count(save, "neuronsLeft") < 1 ? State(save) : null;
        }
        if (patch.known != null) __state = save;
    }

    // The flag comes first. Moon only gets her neurons and wakes later in the scene.
    private static void After(object __instance, object? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state == null || active is not { Ready: true } patch) return;
        int state = State(__state);
        if (state == patch.known) return;
        patch.known = state;
        if (state != 0) patch.Report(Get(__instance, "room"), __state, state);
    }

    protected override bool Valid(string room, int change) => room == Chamber && change is >= Revived and < Revived << 1;

    protected override void Record(object game, object save, int change)
    {
        if (!IsHost) return;
        if (Get(WorldData(save), "moonRevived") is not true)
        {
            Set(WorldData(save)!, "moonRevived", true);
            Forget(game, save);
        }
        var moon = Moon(save);
        int neurons = change & 255, encounters = change >> 8 & 255;
        // The same values as SLOracleWakeUpProcedure.Update.
        if (neurons > 0 && Count(save, "neuronsLeft") < 1)
        {
            Set(moon, "neuronsLeft", neurons);
            Set(moon, "likesPlayer", 0.6f);
            Set(moon, "playerEncounters", 0);
            Set(moon, "playerEncountersWithMark", 0);
        }
        if (neurons < 1) return;
        foreach (var field in new[] { "playerEncounters", "playerEncountersWithMark" })
            Set(moon, field, Math.Max(Count(save, field), encounters));
    }

    // Key item tracking would bring the used neuron back.
    private static void Forget(object game, object save)
    {
        if (Items(Get(save, "objectTrackers")).FirstOrDefault(t => EnumValue(Get(t, "repType")) == "NSHSwarmer") is not { } tracker) return;
        Call(Get(save, "objectTrackers")!, "Remove", tracker);
        if (Get(Get(Items(Get(game, "cameras")).FirstOrDefault(), "hud"), "map") is { } map) Call(map, "removeTracker", tracker);
    }
}
