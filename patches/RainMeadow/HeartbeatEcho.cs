using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class HeartbeatEcho() : MeadowPatch(110)
{
    private static int _heartbeat, _acknowledgement;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var manager = target.GetType("RainMeadow.UDPPeerManager", true)!;
        var types = target.GetType("RainMeadow.UDPPeerManager+PacketType", true)!;
        _heartbeat = Convert.ToInt32(Enum.Parse(types, "HeartBeat"));
        _acknowledgement = Convert.ToInt32(Enum.Parse(types, "Acknowledgement"));
        var receive = AccessTools.DeclaredMethod(manager, "Recieve") ?? throw new MissingMethodException(manager.FullName, "Recieve");
        harmony.Patch(receive, transpiler: new HarmonyMethod(typeof(HeartbeatEcho), nameof(Acknowledge)));
    }

    // An unpatched game answers every heartbeat with another one. An acknowledgement also shows that this game is alive,
    // gets no answer, and repeats the number of the last packet received, so it confirms nothing new.
    private static IEnumerable<CodeInstruction> Acknowledge(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var replies = Enumerable.Range(2, code.Count - 2).Where(i => code[i].operand is MethodInfo { Name: "SendRaw" }).ToList();
        var echo = replies.Where(i => code[i - 1].LoadsConstant(0) && code[i - 2].LoadsConstant(_heartbeat)).ToList();
        if (echo.Count != 1 || replies.Count != 2 || !replies.Any(i => code[i - 2].LoadsConstant(_acknowledgement)))
            throw new InvalidOperationException("Rain Meadow's answer to a heartbeat has changed.");
        var answer = code[echo[0] - 2];
        answer.opcode = OpCodes.Ldc_I4;
        answer.operand = _acknowledgement;
        return code;
    }
}
