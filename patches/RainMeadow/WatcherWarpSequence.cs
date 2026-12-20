using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatcherWarpSequence() : WatcherProgressPatch(61)
{
    private const byte Seed = 1, StableWarps = 3;
    private static WatcherWarpSequence active = null!;
    private int hostSeed;

    protected override void InstallFeature(Harmony harmony, Assembly target)
    {
        active = this;
        var profile = FindType("PlayerProgression+MiscProgressionData") ?? throw new TypeLoadException("MiscProgressionData");
        harmony.Patch(AccessTools.PropertyGetter(profile, "watcherCampaignSeed"),
            postfix: new HarmonyMethod(typeof(WatcherWarpSequence), nameof(UseHostSeed)));
    }

    private static void Loaded(object self, object storyGameMode) => active.Load(self, storyGameMode);
    private static void Saving(object self, bool survived) => active.SaveBeforeSleep(self, survived);
    protected override void ClearFeature() => hostSeed = 0;

    private static void UseHostSeed(object __instance, ref int __result)
    {
        // The guest's own campaign must retain its seed on disk and outside this game.
        if (active.hostSeed != 0 && !active.IsHost && ReferenceEquals(__instance, active.Profile) && active.Playing())
            __result = active.hostSeed;
    }

    protected override Snapshot Capture(bool initial)
    {
        var state = new Snapshot();
        state.Counter(StableWarps, Counters[StableWarps]);
        if (!initial && IsHost && Get(Profile, "watcherCampaignSeed") is int seed and > 0 and <= 99999)
            state.Counter(Seed, seed);
        return state;
    }

    protected override bool ApplyChange(byte id, int value, string key, string text)
    {
        if (key.Length != 0 || text.Length != 0) return false;
        if (id == StableWarps) return Advance(StableWarps, value, 65535);
        if (id != Seed || IsHost || value is < 1 or > 99999) return false;
        hostSeed = value;
        return true;
    }
}
