using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

internal sealed class WatcherRun
{
    private static readonly Type Custom = Type.GetType("RWCustom.Custom, Assembly-CSharp", true)!;
    private static readonly Type Mods = Type.GetType("ModManager, Assembly-CSharp", true)!;

    internal static object? Campaign(object? lobby) =>
        Get(Mods, "Watcher") is true && Get(lobby, "gameMode") is { } story &&
        story.GetType().FullName == "RainMeadow.StoryGameMode" && EnumValue(Get(story, "currentCampaign")) == "Watcher"
            ? story : null;

    internal static WatcherRun? Current(object? lobby, object? loading = null)
    {
        if (Campaign(lobby) is not { } story || Get(story, "campaignGeneration") is not uint generation ||
            Get(Get(Custom, "rainWorld"), "processManager") is not { } manager ||
            (loading ?? Get(manager, "currentMainLoop")) is not { } game || Get(game, "IsStorySession") is not true ||
            EnumValue(Get(game, "StoryCharacter")) != "Watcher" || Get(game, "session") is not { } session ||
            Get(session, "saveState") is not { } save || EnumValue(Get(save, "saveStateNumber")) != "Watcher" ||
            Get(save, "cycleNumber") is not int cycle || Get(Get(game, "rainWorld"), "progression") is not { } progression ||
            !ReferenceEquals(Get(save, "progression"), progression) || Get(progression, "miscProgressionData") is not { } data)
            return null;
        return new WatcherRun
        {
            Story = story, Manager = manager, Game = game, Session = session, Save = save, Data = data,
            Generation = generation, Cycle = cycle
        };
    }

    internal object Story = null!, Manager = null!, Game = null!, Session = null!, Save = null!, Data = null!;
    internal uint Generation;
    internal int Cycle;
}
