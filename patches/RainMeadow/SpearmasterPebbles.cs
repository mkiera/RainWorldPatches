using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class SpearmasterPebbles() : StoryEncounterPatch(54)
{
    private static SpearmasterPebbles? active;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "SSOracleBehavior+SSOracleMeetPurple", "Update");
    }

    private static void Before(object __instance, out object? __state)
    {
        __state = null;
        if (active?.Ready != true || Get(__instance, "oracle") is not { } oracle || EnumValue(Get(oracle, "ID")) != "SS" ||
            Save(Get(oracle, "room")) is not { } save || Get(WorldData(save), "SSaiConversationsHad") is not 0) return;
        __state = save;
    }

    private static void After(object __instance, object? __state, bool __runOriginal)
    {
        if (__runOriginal && __state != null && Get(WorldData(__state), "SSaiConversationsHad") is 1)
            active?.Report(Get(Get(__instance, "oracle"), "room"), __state, 1);
    }

    protected override bool Valid(string room, int change) => room == "SS_AI" && change == 1;

    protected override void Record(object game, object save, int change)
    {
        var misc = WorldData(save)!;
        if (Get(misc, "SSaiConversationsHad") is not 0 || Get(misc, "playerGuideState") is not { } guide) return;
        Call(guide, "InfluenceLike", -6000f, false);
        Set(guide, "increaseLikeOnSave", false);
        Set(misc, "SSaiConversationsHad", 1);
    }
}
