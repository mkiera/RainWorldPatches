using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class HunterLastCycle() : MeadowPatch(70)
{
    private static Type manager = null!, story = null!, rpc = null!, custom = null!, clientData = null!;
    private static MethodInfo tryData = null!;
    private static WeakReference? fallen;
    private static List<object> living = [];

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        clientData = target.GetType("RainMeadow.StoryClientSettingsData", true)!;
        tryData = target.GetType("RainMeadow.OnlineEntity", true)!.GetMethods()
            .Single(m => m.Name == "TryGetData" && !m.IsGenericMethod && m.GetParameters()[0].ParameterType == typeof(Type));
        var game = Type.GetType("RainWorldGame, Assembly-CSharp", true)!;
        custom = game.Assembly.GetType("RWCustom.Custom", true)!;
        var session = game.Assembly.GetType("StoryGameSession", true)!;
        harmony.Patch(Method(game, "GameOver"), transpiler: Hook(nameof(WaitForOthers)));
        harmony.Patch(Method(session, "PlaceKarmaFlowerOnDeathSpot"), prefix: Hook(nameof(HasBody)));
        harmony.Patch(Method(target.GetType("RainMeadow.StoryRPCs", true)!, "GoToRedsGameOver"), prefix: Hook(nameof(Report)));
        harmony.Patch(Method(story, "LobbyTick"), postfix: Hook(nameof(Check)));
    }

    protected override void Cleanup() => Clear();

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(HunterLastCycle), name);

    private static IEnumerable<CodeInstruction> WaitForOthers(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int check = code.FindIndex(i => i.operand is MethodInfo { Name: "get_RedIsOutOfCycles" });
        int end = code.FindIndex(i => i.operand is MethodInfo { Name: "GoToRedsGameOver" });
        if (check < 0 || end < check || end - check > 4 ||
            code.Count(i => i.operand is MethodInfo { Name: "get_RedIsOutOfCycles" or "GoToRedsGameOver" }) != 2)
            throw new InvalidOperationException("The game's Hunter game over has changed.");
        code[check].opcode = OpCodes.Call;
        code[check].operand = AccessTools.DeclaredMethod(typeof(HunterLastCycle), nameof(EndNow));
        return code;
    }

    // GameOver runs before the player counts as dead. LobbyTick decides once the death is known.
    private static bool EndNow(object session)
    {
        if (Get(session, "RedIsOutOfCycles") is not true) return false;
        if (Mode == null || Get(session, "game") is not { } game) return true;
        Wait(game, []);
        return false;
    }

    // The game reads the position of a body that a pit has already destroyed.
    private static bool HasBody(object __instance) => Mode == null ||
        Get(__instance, "Players") is IList { Count: > 0 } players && Get(players[0], "realizedCreature") != null;

    // Players without this patch report each death to the host as the end of the campaign.
    private static bool Report()
    {
        var sender = Get(Get(rpc, "currentRPCEvent"), "from");
        var game = Get(Get(Get(custom, "rainWorld"), "processManager"), "currentMainLoop");
        if (Mode is not { } mode || Get(Lobby, "isOwner") is not true || sender == null ||
            Get(Get(game, "session"), "RedIsOutOfCycles") is not true) return true;
        var others = Others(sender);
        if (others.Count == 0 && !CanPlay(mode)) return true;
        Wait(game!, others);
        return false;
    }

    private static void Check(object __instance)
    {
        if (fallen == null) return;
        var game = fallen.Target;
        var process = Get(game, "manager");
        if (game == null || !ReferenceEquals(Get(process, "currentMainLoop"), game) || Get(process, "upcomingProcess") != null)
        {
            Clear();
            return;
        }
        if (CanPlay(__instance)) return;
        var others = Others(null);
        if (others.Count > 0)
        {
            living = others;
            return;
        }
        // Someone who lost the connection can still rejoin this cycle.
        bool end = living.Count == 0 || living.Any(IsDead);
        Clear();
        if (end) Call(game, "GoToRedsGameOver");
    }

    private static object? Lobby => Get(manager, "lobby");
    private static object? Mode => Get(Lobby, "gameMode") is { } mode && story.IsInstanceOfType(mode) ? mode : null;

    private static bool CanPlay(object mode) => Items(Get(mode, "avatars")).Any(avatar =>
        Get(avatar, "abstractCreature") is { } creature && Get(Get(creature, "state"), "dead") is false &&
        !(Get(creature, "realizedCreature") is { } body && Get(body, "dangerGrasp") != null && Get(body, "dangerGraspTime") is >= 60));

    private static List<object> Others(object? sender) => Items((Get(Lobby, "clientSettings") as IDictionary)?.Values)
        .Where(client => Get(client, "isMine") is false && !ReferenceEquals(Get(client, "owner"), sender) &&
            Get(client, "inGame") is true && !IsDead(client)).ToList();

    private static bool IsDead(object client)
    {
        object?[] entry = [clientData, null];
        return tryData.Invoke(client, entry) is true && Get(entry[1], "isDead") is true;
    }

    private static void Wait(object game, List<object> others)
    {
        fallen = new WeakReference(game);
        living = others;
    }

    private static void Clear()
    {
        fallen = null;
        living = [];
    }
}
