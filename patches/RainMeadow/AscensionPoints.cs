using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class AscensionPoints() : MeadowPatch(107)
{
    private sealed class Claim
    {
        public object Session = null!, Body = null!;
        public int Seat, Points, Wait = 120;
        public string? Trophy;
    }

    private static Type manager = null!, rpc = null!, symbols = null!;
    private static MethodInfo isLocal = null!, killScore = null!;
    private static Action<int, int> addScore = null!;
    private static Action<int, List<string>> addKills = null!;
    private static MeadowMap entities = null!;
    private static readonly List<Claim> claims = [];

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        if (AccessTools.Field(rpc, "currentRPCEvent") == null) throw new MissingFieldException(rpc.FullName, "currentRPCEvent");
        symbols = Type.GetType("CreatureSymbol, Assembly-CSharp", true)!;
        killScore = Method(target.GetType("GameTypeSetupExtensions", true)!, "get_KillScore");
        entities = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
        var calls = target.GetType("RainMeadow.ArenaRPCs", true)!;
        var score = Method(calls, "ModifyArenaPlayerScore");
        var kills = Method(calls, "AddArenaPlayerRoundKills");
        addScore = (Action<int, int>)Delegate.CreateDelegate(typeof(Action<int, int>), score);
        addKills = (Action<int, List<string>>)Delegate.CreateDelegate(typeof(Action<int, List<string>>), kills);

        var hooks = target.GetType("RainMeadow.RainMeadow+<>c", true)!;
        var ascend = AccessTools.GetDeclaredMethods(hooks).Where(m => m.Name.StartsWith("<Player_ClassMechanicsSaint>", StringComparison.Ordinal)
            && m.ReturnType == typeof(void) && m.GetParameters().Length == 2).ToList();
        if (ascend.Count != 1) throw new MissingMethodException(hooks.FullName, "Player_ClassMechanicsSaint");
        harmony.Patch(ascend[0], transpiler: Hook(nameof(LeaveScore)));
        harmony.Patch(score, prefix: Hook(nameof(ScoreCame)));
        harmony.Patch(kills, prefix: Hook(nameof(KillCame)));
        harmony.Patch(Method(target.GetType("RainMeadow.DrownMode", true)!, "On_ArenaGameSession_Update"), postfix: Hook(nameof(Settle)));
    }

    protected override void Cleanup() => claims.Clear();

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(AscensionPoints), name);

    // The kill tag set here already makes the creature's owner give the points to everyone.
    private static IEnumerable<CodeInstruction> LeaveScore(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var scores = code.Where(i => i.operand is MethodInfo { Name: "AddSandboxScore" }).ToList();
        var local = code.Where(i => i.operand is MethodInfo { Name: "IsLocal" }).ToList();
        if (scores.Count != 2 || local.Count != 1 || !code.Any(i => i.operand is MethodInfo { Name: "SetKillTag" }))
            throw new InvalidOperationException("Rain Meadow's Drown ascension has changed.");
        isLocal = (MethodInfo)local[0].operand;
        local[0].operand = AccessTools.Method(typeof(AscensionPoints), nameof(Concerns));
        code.Insert(code.IndexOf(local[0]), new(OpCodes.Ldarg_2));
        foreach (var score in scores)
        {
            score.opcode = OpCodes.Call;
            score.operand = AccessTools.Method(typeof(AscensionPoints), nameof(Expect));
            code.InsertRange(code.IndexOf(score), [new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2)]);
        }
        return code;
    }

    // The copy of Saint in the owner's game can kill the creature before Saint's own game reports it.
    private static bool Concerns(object saint, object target) => IsLocal(saint) || IsLocal(target);
    private static bool IsLocal(object thing) => (bool)isLocal.Invoke(null, [thing]);

    // An owner without this fix then gives no points at all, so Saint's game checks that they come.
    private static void Expect(object seat, int points, object saint, object target)
    {
        if (!IsLocal(saint) || IsLocal(target) || Get(target, "dead") is true || claims.Any(c => ReferenceEquals(c.Body, target))) return;
        var body = Get(target, "abstractCreature")!;
        var session = Get(Get(Get(saint, "room"), "game"), "GetArenaGameSession")!;
        var setup = Get(session, "GameTypeSetup");
        if (Get(entities.Find(body), "isAvatar") is true) points = (int)killScore.Invoke(null, [setup]);
        else if (EnumValue(Get(setup, "wildLifeSetting")) == "Off") return;
        claims.Add(new Claim
        {
            Session = session, Body = target, Seat = (int)Get(seat, "playerNumber")!, Points = points,
            Trophy = Call(symbols, "DoesCreatureEarnATrophy", Get(Get(body, "creatureTemplate"), "type")) is true
                ? Call(symbols, "SymbolDataFromCreature", body)!.ToString() : null
        });
    }

    private static void ScoreCame(int __1)
    {
        if (__1 != 0 && Came(c => c.Points == __1) is { } claim) claim.Points = 0;
    }

    private static void KillCame(List<string> __1)
    {
        if (Came(c => c.Trophy != null && __1.Contains(c.Trophy)) is { } claim) claim.Trophy = null;
    }

    private static Claim? Came(Predicate<Claim> match) => claims.Count > 0 && Get(rpc, "currentRPCEvent") != null ? claims.Find(match) : null;

    private static void Settle(object __2)
    {
        claims.RemoveAll(c => !ReferenceEquals(c.Session, __2));
        foreach (var claim in claims.Where(c => --c.Wait <= 0).ToList())
        {
            claims.Remove(claim);
            if (Get(claim.Body, "dead") is not true) continue;
            if (claim.Points != 0) Share(addScore, claim.Seat, claim.Points);
            if (claim.Trophy != null) Share(addKills, claim.Seat, new List<string> { claim.Trophy });
        }
    }

    private static void Share(Delegate call, params object[] args)
    {
        call.DynamicInvoke(args);
        foreach (object player in Items(Get(manager, "players")).ToList())
            if (Get(player, "isMe") is false) Call(player, "InvokeRPC", call, args);
    }
}
