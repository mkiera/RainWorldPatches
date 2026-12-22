using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class LateArenaPlayer() : MeadowPatch(89)
{
    private static Type online = null!, arena = null!;
    private static MethodInfo settings = null!;
    private static ConstructorInfo createSeat = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        online = target.GetType("RainMeadow.OnlineManager", true)!;
        arena = target.GetType("RainMeadow.ArenaOnlineGameMode", true)!;
        var menu = target.GetType("RainMeadow.UI.ArenaOnlineLobbyMenu", true)!;
        settings = Method(target.GetType("RainMeadow.ArenaHelpers", true)!, "GetArenaClientSettings");
        var copy = Method(arena, "CopyStatsFromLobbyData");
        if (copy.GetParameters() is not { Length: 2 } args || AccessTools.Constructor(args[0].ParameterType, [typeof(int)]) is not { } seat ||
            AccessTools.Field(menu, "initiateStartGameAfterCountDown")?.FieldType != typeof(bool) ||
            AccessTools.Field(arena, "arenaSittingOnlineOrder")?.FieldType != typeof(List<ushort>))
            throw new InvalidOperationException("Rain Meadow's Arena seats have changed.");
        createSeat = seat;
        var session = Method(target.GetType("RainMeadow.RainMeadow", true)!, "ArenaGameSession_ctor");
        if (session.GetParameters().Length != 3) throw new InvalidOperationException("Rain Meadow's Arena round start has changed.");
        harmony.Patch(session, prefix: new HarmonyMethod(typeof(LateArenaPlayer), nameof(SeatLatePlayers)));
        harmony.Patch(Method(menu, "StartGame"), prefix: new HarmonyMethod(typeof(LateArenaPlayer), nameof(StartWithSeat)));
    }

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    // The session constructor also lets ready guests in. A seat added after that is missing from the list of a guest already loading.
    private static void SeatLatePlayers(object __2)
    {
        var lobby = Get(online, "lobby");
        if (Get(lobby, "isOwner") is not true || Get(lobby, "gameMode") is not { } mode || !arena.IsInstanceOfType(mode) ||
            Get(mode, "allowJoiningMidRound") is not true && Get(mode, "currentLevel") is not 0 ||
            Get(mode, "arenaSittingOnlineOrder") is not List<ushort> order ||
            Get(Get(Get(__2, "manager"), "arenaSitting"), "players") is not IList seats) return;
        foreach (var player in Items(Get(online, "players")).OrderBy(player => (ushort)Get(player, "inLobbyId")!))
        {
            var id = (ushort)Get(player, "inLobbyId")!;
            var client = settings.Invoke(null, [player]);
            if (Get(player, "isMe") is true || order.Contains(id) || Get(client, "ready") is not true) continue;
            var seat = createSeat.Invoke([order.Count]);
            Set(seat, "playerClass", Get(client, "playingAs"));
            Set(seat, "hasEnteredGameArea", true);
            Call(mode, "CopyStatsFromLobbyData", seat, player);
            order.Add(id);
            seats.Add(seat);
        }
    }

    private static bool StartWithSeat(object __instance)
    {
        var lobby = Get(online, "lobby");
        if (Get(lobby, "isOwner") is not false || Get(Get(lobby, "gameMode"), "arenaSittingOnlineOrder") is not List<ushort> order ||
            Get(Get(online, "mePlayer"), "inLobbyId") is not ushort me || order.Contains(me)) return true;
        // The menu sets this before it calls StartGame and would not try again.
        Set(__instance, "initiateStartGameAfterCountDown", false);
        return false;
    }
}
