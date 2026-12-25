using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class GuestDifficulty() : MeadowPatch(115)
{
    private static Type manager = null!, story = null!, custom = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var session = Type.GetType("StoryGameSession, Assembly-CSharp", true)!;
        custom = session.Assembly.GetType("RWCustom.Custom", true)!;
        var save = session.Assembly.GetType("SaveState", true)!;
        var create = session.GetConstructors().Single();
        var used = PatchProcessor.GetOriginalInstructions(create).Select(i => (i.operand as MemberInfo)?.Name).ToList();
        if (!new[] { "creatureCommunitiesString", "howWellIsPlayerDoing", "difficulty" }.All(used.Contains) ||
            AccessTools.Field(save, "regionLoadStrings")?.FieldType != typeof(string[]))
            throw new InvalidOperationException("The difficulty of a campaign has changed.");
        harmony.Patch(create, postfix: new HarmonyMethod(typeof(GuestDifficulty), nameof(Created)));
    }

    // The game reads the difficulty only from a save that holds the reputation, and Meadow leaves that out of a guest's copy.
    private static void Created(object __instance)
    {
        var lobby = Get(manager, "lobby");
        var save = Get(__instance, "saveState");
        if (lobby == null || Get(lobby, "isOwner") is not false || !story.IsInstanceOfType(Get(lobby, "gameMode")) ||
            Get(save, "creatureCommunitiesString") != null) return;
        // The host has no reputation in the save either before the first night. Regions are saved from the same moment on.
        if (Get(save, "regionLoadStrings") is not string[] regions || regions.All(r => r == null)) return;
        Set(__instance, "difficulty", Call(custom, "LerpMap", Get(Get(save, "deathPersistentSaveData"), "howWellIsPlayerDoing"), -1f, 1f, -1f, 1f, 2f));
    }
}
