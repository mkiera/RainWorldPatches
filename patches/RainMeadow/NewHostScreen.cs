using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class NewHostScreen() : MeadowPatch(84)
{
    private static Type manager = null!, menu = null!;
    private static WeakReference? takenOver;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        menu = target.GetType("RainMeadow.StoryOnlineMenu", true)!;
        var story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var owner = Method(story, "NewResourceOwner");
        var update = Method(target.GetType("RainMeadow.RainMeadow", true)!, "KarmaLadderScreen_Update");
        if (owner.GetParameters().Length != 3 || update.GetParameters() is not { Length: 2 } args ||
            args[1].ParameterType.Name != "KarmaLadderScreen" || AccessTools.Field(args[1].ParameterType, "continueButton") == null)
            throw new InvalidOperationException("Rain Meadow's sleep screen has changed.");
        harmony.Patch(owner, postfix: new HarmonyMethod(typeof(NewHostScreen), nameof(TakeOver)));
        harmony.Patch(Method(story, "Sanitize"), postfix: new HarmonyMethod(typeof(NewHostScreen), nameof(OpenLobbyMenu)));
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(NewHostScreen), nameof(LeaveScreen)));
    }

    protected override void Cleanup() => takenOver = null;

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    private static void TakeOver(object __0)
    {
        var lobby = Get(manager, "lobby");
        if (lobby != null && ReferenceEquals(lobby, __0) && Get(lobby, "isOwner") is true &&
            !menu.IsInstanceOfType(Get(Processes, "currentMainLoop"))) takenOver = new WeakReference(lobby);
    }

    // The lobby menu calls this as it opens. A player who starts from there hosts their own campaign.
    private static void OpenLobbyMenu() => takenOver = null;

    // CONTINUE would load this player's own campaign in place of the shared one, and with Sync Save off it would never save.
    private static void LeaveScreen(object __1)
    {
        if (takenOver?.Target is not { } lobby || !ReferenceEquals(Get(manager, "lobby"), lobby) || Get(lobby, "isOwner") is not true ||
            Get(__1, "continueButton") == null || EnumValue(Get(__1, "ID")) is "Statistics" or "KarmaToMinScreen") return;
        var processes = Processes!;
        if (Get(processes, "upcomingProcess") != null) return;
        takenOver = null;
        Call(processes, "RequestMainProcessSwitch", Call(Get(lobby, "gameMode")!, "MenuProcessId"));
    }

    private static object? Processes => Get(Get(manager, "instance"), "manager");
}
