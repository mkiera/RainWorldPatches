using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MeadowModeRemoved() : MeadowPatch(123)
{
    private static Type _manager = null!, _mode = null!;
    private static WeakReference? _game;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _mode = target.GetType("RainMeadow.MeadowGameMode", true)!;
        var mod = target.GetType("RainMeadow.RainMeadow", true)!;
        var update = AccessTools.DeclaredMethod(mod, "RainWorldGame_Update1") ?? throw new MissingMethodException(mod.FullName, "RainWorldGame_Update1");
        if (update.GetParameters() is not { Length: 2 } args || args[1].ParameterType.Name != "RainWorldGame")
            throw new InvalidOperationException("Rain Meadow's game update hook changed.");
        harmony.Patch(update, prefix: new HarmonyMethod(typeof(MeadowModeRemoved), nameof(StopWithoutLobby)));
    }

    protected override void Cleanup() => _game = null;

    // Meadow mode reads the lobby in every update. An error there also stops the game from opening the requested menu.
    private static bool StopWithoutLobby(object __1)
    {
        if (Get(_manager, "lobby") is { } lobby)
        {
            if (!ReferenceEquals(_game?.Target, __1)) _game = _mode.IsInstanceOfType(Get(lobby, "gameMode")) ? new WeakReference(__1) : null;
            return true;
        }
        return !ReferenceEquals(_game?.Target, __1) || Get(Get(__1, "manager"), "upcomingProcess") == null;
    }
}
