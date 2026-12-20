using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatcherPrince() : WatcherProgressPatch(63)
{
    private const byte Stage = 6, LastCycle = 11, Conversation = 12, Dialogue = 13, Growth = 14;
    private const string Locked = "lockedOuterRimProgressionFlag";
    private static WatcherPrince active = null!;

    protected override void InstallFeature(Harmony harmony, Assembly target)
    {
        active = this;
        var rpc = target.GetType("RainMeadow.StoryRPCs", true)!;
        harmony.Patch(AccessTools.DeclaredMethod(rpc, "PrinceSetHighestConversation"),
            prefix: new HarmonyMethod(typeof(WatcherPrince), nameof(KeepLatestConversation)));
    }

    private static void Loaded(object self, object storyGameMode) => active.Load(self, storyGameMode);
    private static void Saving(object self, bool survived) => active.SaveBeforeSleep(self, survived);

    private static bool KnownConversation(int value) => value is >= 214 and <= 228 or 233 or 234 or 235 or 242;

    private static void KeepLatestConversation(ref int __1)
    {
        if (active.Playing() && (!KnownConversation(__1) || __1 < active.Counters[Conversation]))
            __1 = active.Counters[Conversation];
    }

    private int CurrentStage => 2 * Counters[Stage] + (Get(Misc, Locked) is true ? 1 : 0);

    protected override Snapshot Capture(bool initial)
    {
        var state = new Snapshot();
        state.Counter(Stage, CurrentStage);
        for (byte i = LastCycle; i <= Growth; i++) state.Counter(i, Counters[i]);
        return state;
    }

    protected override bool ApplyChange(byte id, int value, string key, string text)
    {
        if (key.Length != 0 || text.Length != 0) return false;
        switch (id)
        {
            case Stage:
                // The lock belongs to that encounter. A delayed lock must not close the next stage.
                int stage = CurrentStage;
                if (value is < 0 or > 9 || IsHost && value - stage > 4) return false;
                // After three encounters the game can release the lock without incrementing the count.
                if (value <= stage && !(stage >= 7 && stage % 2 == 1 && value == stage - 1)) return false;
                Counters[Stage] = value / 2;
                Set(Misc, Locked, value % 2 == 1);
                return true;
            case LastCycle when value == Cycle && value > Counters[LastCycle]:
            case Conversation when KnownConversation(value) && value > Counters[Conversation]:
                Counters[id] = value;
                return true;
            case Dialogue:
                return Advance(id, value, 65535);
            case Growth:
                return Advance(id, value, 1);
            default:
                return false;
        }
    }
}
