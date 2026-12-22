using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CampaignFoodLimits() : MeadowPatch(71)
{
    private static Type manager = null!, story = null!;
    private static object table = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var update = AccessTools.DeclaredMethod(meadow, "Player_SetMalnourished");
        table = Get(meadow, "slugcatStatsPerPlayer")!;
        if (update?.GetParameters() is not { Length: 4 } args || args[1].ParameterType.Name != "Player" || table == null)
            throw new InvalidOperationException("Rain Meadow's player stats update has changed.");
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(CampaignFoodLimits), nameof(UseCampaign)));
    }

    // Meadow applies the campaign's limits when a player spawns, then rebuilds the stats from the slugcat's own.
    private static void UseCampaign(object __1)
    {
        var mode = Get(Get(manager, "lobby"), "gameMode");
        if (!story.IsInstanceOfType(mode) || Get(__1, "isNPC") is true) return;
        object?[] entry = [__1, null];
        if (table.GetType().GetMethod("TryGetValue")!.Invoke(table, entry) is not true || entry[1] is not { } stats) return;
        var meter = Call(stats.GetType(), "SlugcatFoodMeter", Get(mode, "currentCampaign"));
        Set(stats, "maxFood", Get(meter, "x"));
        Set(stats, "foodToHibernate", Get(meter, Get(stats, "malnourished") is true ? "x" : "y"));
    }
}
