using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class LateStoryStart() : MeadowPatch(68)
{
    private const int TicksPerSecond = 20;
    private static Type online = null!, story = null!, game = null!, ladder = null!, select = null!, travel = null!, tips = null!;
    private static Action wait = null!;
    private static Delegate exitToMenu = null!;
    private static object? lobby;
    private static bool joining, cycleEnded, hosting;
    private static int ticks;
    private static readonly HashSet<object> inGame = new(), late = new();

    protected override void Install(Harmony harmony, Assembly target)
    {
        online = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var state = target.GetType("RainMeadow.StoryLobbyData+State", true)!;
        var rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        var change = Method(meadow, "ProcessManager_PostSwitchMainProcess");
        var parameters = change.GetParameters();
        if (parameters.Length != 3 || change.IsStatic) throw new InvalidOperationException("Rain Meadow's process switch changed.");
        var process = parameters[2].ParameterType;
        var assembly = parameters[1].ParameterType.Assembly;
        game = assembly.GetType("RainWorldGame", true)!;
        ladder = assembly.GetType("Menu.KarmaLadderScreen", true)!;
        select = assembly.GetType("Menu.SlugcatSelectMenu", true)!;
        travel = assembly.GetType("Menu.FastTravelScreen", true)!;
        tips = assembly.GetType("MoreSlugcats.TipScreen", true)!;
        if (AccessTools.Field(state, "isInGame")?.FieldType != typeof(bool))
            throw new MissingFieldException(state.FullName, "isInGame");
        wait = (Action)Method(online, "ForceLoadUpdate").CreateDelegate(typeof(Action));
        exitToMenu = Method(target.GetType("RainMeadow.RPCs", true)!, "ExitToGameModeMenu").CreateDelegate(typeof(Action<>).MakeGenericType(rpc));
        harmony.Patch(change, prefix: new HarmonyMethod(Method(typeof(LateStoryStart), nameof(BeforeSwitch)).MakeGenericMethod(process)));
        harmony.Patch(Method(state, "ReadTo"), postfix: new HarmonyMethod(typeof(LateStoryStart), nameof(ReadHost)));
        harmony.Patch(Method(story, "LobbyTick"), postfix: new HarmonyMethod(typeof(LateStoryStart), nameof(Tick)));
    }

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);

    protected override void Cleanup()
    {
        lobby = null;
        joining = cycleEnded = hosting = false;
        ticks = 0;
        inGame.Clear();
        late.Clear();
    }

    private static object? Mode => Get(Get(online, "lobby"), "gameMode");

    // Both players can also switch to a new cycle together, from a dream or a warp. A guest must wait for the host there.
    private static bool JoinsHost(object? process) => ladder.IsInstanceOfType(process) || select.IsInstanceOfType(process) ||
        tips.IsInstanceOfType(process) || travel.IsInstanceOfType(process) && Get(process, "IsWarpFastTravelScreen") is false;

    private static void BeforeSwitch<TId>(object __1, ref TId __2) where TId : class
    {
        joining = false;
        var current = Get(online, "lobby");
        if (EnumValue(__2) != "Game" || current == null || Get(current, "isOwner") is not false ||
            !story.IsInstanceOfType(Mode) || !JoinsHost(Get(__1, "oldProcess")) || Get(current, "overworld") is not { } overworld) return;

        lobby = current;
        joining = true;
        ticks = 0;
        cycleEnded = Get(Mode, "isInGame") is false;
        // The game constructor repeats this wait and cannot leave it when the host has gone.
        if (Get(overworld, "isActive") is true) Call(overworld, "Deactivate");
        if (!cycleEnded) Call(overworld, "Needed");
        while (!cycleEnded && IsGuest && Get(overworld, "isAvailable") is false) wait();
        if (!cycleEnded && IsGuest) return;

        joining = false;
        if (InLobby) Call(overworld, "NotNeeded");
        while (InLobby && Get(overworld, "isAvailable") is true) wait();
        // The switch to the game drops this reference, although the microphone still runs.
        if (Get(__1, "menuMic") == null &&
            Items(Get(__1, "sideProcesses")).LastOrDefault(side => side.GetType().FullName == "MenuMicrophone") is { } microphone)
            Set(__1, "menuMic", microphone);
        __2 = (TId)(InLobby ? Call(Mode!, "MenuProcessId") : Get(typeof(TId), "MainMenu"))!;
    }

    private static bool InLobby => ReferenceEquals(Get(online, "lobby"), lobby);
    private static bool IsGuest => InLobby && Get(lobby, "isOwner") is false;

    // A long load reads many states in one frame, so the host can leave and start again between two ticks.
    private static void ReadHost(object __instance)
    {
        if (joining && Get(__instance, "isInGame") is false) cycleEnded = true;
    }

    private static void Tick(object __instance)
    {
        var current = Get(online, "lobby");
        if (current == null || !ReferenceEquals(Get(current, "gameMode"), __instance)) return;
        var manager = Get(Get(online, "instance"), "manager");
        var process = Get(manager, "currentMainLoop");
        if (!ReferenceEquals(lobby, current))
        {
            lobby = current;
            joining = hosting = false;
        }
        if (Get(current, "isOwner") is true) SendLateGuestsBack(current, process != null && !InCycle(manager, process));
        else
        {
            hosting = false;
            if (joining && game.IsInstanceOfType(process)) CheckCycle(manager!, __instance);
        }
    }

    // A host that left waits in its game for the guests to let go of it, and a guest can finish loading in that time.
    private static bool InCycle(object? manager, object process) =>
        game.IsInstanceOfType(process) && Get(manager, "upcomingProcess") == null;

    private static void CheckCycle(object manager, object mode)
    {
        // The host's own message, such as its death, comes in the same packets and goes first.
        bool leaving = Get(manager, "upcomingProcess") != null;
        if (!leaving && ++ticks < TicksPerSecond) return;
        joining = false;
        if (!leaving && cycleEnded) Call(manager, "RequestMainProcessSwitch", Call(mode, "MenuProcessId"));
    }

    private static void SendLateGuestsBack(object current, bool hostLeft)
    {
        if (Get(current, "clientSettings") is not IDictionary clients) return;
        // Guests that were in the cycle may finish their own ending after the host left it.
        hostLeft &= hosting;
        if (!hosting)
        {
            inGame.Clear();
            late.Clear();
            ticks = 0;
        }
        hosting = true;
        foreach (DictionaryEntry client in clients)
        {
            if (Get(client.Key, "isMe") is true) continue;
            if (Get(client.Value, "inGame") is not true)
            {
                inGame.Remove(client.Key);
                late.Remove(client.Key);
            }
            else if (inGame.Add(client.Key) && hostLeft) late.Add(client.Key);
        }
        late.RemoveWhere(player => !clients.Contains(player));
        inGame.RemoveWhere(player => !clients.Contains(player));
        if (late.Count == 0 || ticks++ % TicksPerSecond != 0) return;
        foreach (var player in late) Call(player, "InvokeOnceRPC", exitToMenu, Array.Empty<object>());
    }
}
