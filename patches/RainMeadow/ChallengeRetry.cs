using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class ChallengeRetry() : MeadowPatch(92)
{
    private static Type manager = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        var state = target.GetType("RainMeadow.ExpeditionLobbyData+ExpeditionState", true)!;
        var read = AccessTools.DeclaredMethod(state, "ReadTo");
        if (read?.GetParameters() is not { Length: 2 } || AccessTools.Field(state, "currentChallengeList") == null ||
            AccessTools.Field(target.GetType("RainMeadow.ExpeditionGameMode", true)!, "isChallengeCompleted")?.FieldType != typeof(bool[]) ||
            AccessTools.Field(target.GetType("RainMeadow.ChallengeState", true)!, "completed")?.FieldType != typeof(bool))
            throw new InvalidOperationException("Rain Meadow's Expedition challenges have changed.");
        harmony.Patch(read, postfix: new HarmonyMethod(typeof(ChallengeRetry), nameof(Reopen)));
    }

    // Meadow's guest asks the host to complete a challenge only while the challenge is not marked as confirmed by the host.
    // While a lost cycle fades out, the guest can still stand at the goal and the host would count it for the next cycle.
    private static void Reopen(object __instance, object __1)
    {
        if (Get(Get(Get(manager, "instance"), "manager"), "currentMainLoop") is not { } current || current.GetType().Name == "RainWorldGame" ||
            Get(Get(__1, "gameMode"), "isChallengeCompleted") is not bool[] confirmed) return;
        int i = 0;
        foreach (var challenge in Items(Get(Get(__instance, "currentChallengeList"), "list")))
        {
            if (i >= confirmed.Length) return;
            if (Get(challenge, "completed") is false) confirmed[i] = false;
            i++;
        }
    }
}
