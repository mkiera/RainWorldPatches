using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class PebblesVisit() : StoryEncounterPatch(79)
{
    private const string Chamber = "SS_AI";
    private const int Gift = 1 << 16;
    private static readonly string[] Campaigns = ["White", "Yellow", "Red", "Gourmand", "Artificer"];
    private static PebblesVisit? active;
    private WeakReference? visited;
    private int known;
    private (object Save, int Visit)? pending;

    // Only the visitor and the host take part. Other guests load the host's save after the sleep.
    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    protected override bool NeedsDownpour => false;
    protected override string Campaign =>
        EnumValue(Get(Get(Lobby, "gameMode"), "currentCampaign")) is var name && Campaigns.Contains(name) ? name : "none";

    protected override void Reset()
    {
        visited = null;
        pending = null;
    }

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        active = this;
        Observe(harmony, target, "SSOracleBehavior", "Update");
    }

    private static int Meetings(object save) => Get(WorldData(save), "SSaiConversationsHad") as int? ?? 0;
    private static int ThrowOuts(object save) => Get(WorldData(save), "SSaiThrowOuts") as int? ?? 0;

    // Hunter starts the campaign with the mark, so only the extra cycles show that Pebbles has helped.
    private static bool HasGift(object save) => EnumValue(Get(save, "saveStateNumber")) switch
    {
        "Red" => Get(save, "RedExtraCycles") is true,
        "Gourmand" => Get(Data(save), "pebblesHasIncreasedRedsKarmaCap") is true,
        _ => Get(Data(save), "theMark") is true
    };

    private static int State(object save) =>
        (HasGift(save) ? Gift : 0) | Math.Min(ThrowOuts(save), 255) << 8 | Math.Min(Meetings(save), 255);

    private static void Before(object __instance, out object? __state)
    {
        __state = null;
        if (active is not { Ready: true, IsHost: false } patch || Get(__instance, "oracle") is not { } oracle ||
            EnumValue(Get(oracle, "ID")) != "SS" || Save(Get(oracle, "room")) is not { } save) return;
        __state = save;
        if (ReferenceEquals(patch.visited?.Target, save)) return;
        patch.visited = new WeakReference(save);
        patch.known = State(save);
    }

    private static void After(object __instance, object? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state == null || active is not { Ready: true } patch) return;
        int state = State(__state);
        // The game counts a meeting when it starts. Telling the host then would cost a host who walks in the meeting.
        if (state == patch.known || (state & Gift) == 0 &&
            EnumValue(Get(Get(__instance, "currSubBehavior"), "ID")) != "ThrowOut") return;
        patch.known = state;
        patch.Report(Get(Get(__instance, "oracle"), "room"), __state, state);
    }

    protected override bool Valid(string room, int change) =>
        room == Chamber && change is > 0 and < Gift << 1 && (change & 255) != 0;

    protected override void Record(object game, object save, int change)
    {
        if (!IsHost) return;
        int prior = pending is { } visit && ReferenceEquals(visit.Save, save) ? visit.Visit : 0;
        pending = (save, (change | prior) & Gift | Math.Max(change & 0xFF00, prior & 0xFF00) | Math.Max(change & 255, prior & 255));
    }

    protected override void Tick()
    {
        if (pending is not { } visit) return;
        var game = CurrentGame;
        if (!IsHost || !ReferenceEquals(Get(Get(game, "session"), "saveState"), visit.Save) || Get(Get(game, "manager"), "upcomingProcess") != null)
        {
            pending = null;
            return;
        }
        // A mark that appears during the host's own meeting would break it off.
        if (Items(Get(game, "Players")).Any(p => Text(Get(p, "Room"), "name") == Chamber && Get(Get(p, "state"), "dead") is false)) return;
        pending = null;
        var world = WorldData(visit.Save)!;
        Set(world, "SSaiConversationsHad", Math.Max(Meetings(visit.Save), visit.Visit & 255));
        Set(world, "SSaiThrowOuts", Math.Max(ThrowOuts(visit.Save), visit.Visit >> 8 & 255));
        if ((visit.Visit & Gift) != 0 && !HasGift(visit.Save)) Give(game!, visit.Save);
    }

    // The same gifts as SSOracleBehavior.Update.
    private static void Give(object game, object save)
    {
        var data = Data(save)!;
        var hud = Get(Items(Get(game, "cameras")).FirstOrDefault(), "hud");
        string slugcat = EnumValue(Get(save, "saveStateNumber"));
        Set(data, "theMark", true);
        if (slugcat == "Red")
        {
            Set(save, "RedExtraCycles", true);
            if (Get(Get(hud, "map"), "cycleLabel") is { } label) Call(label, "UpdateCycleText");
        }
        if (slugcat is "Red" or "Gourmand")
        {
            if (Get(data, "pebblesHasIncreasedRedsKarmaCap") is not true) Call(save, "IncreaseKarmaCapOneStep");
            Set(data, "pebblesHasIncreasedRedsKarmaCap", true);
        }
        else if (slugcat is "White" or "Yellow") Set(data, "karmaCap", 9);
        Set(data, "karma", Get(data, "karmaCap"));
        if (Get(hud, "karmaMeter") is { } meter) Call(meter, "UpdateGraphic");
    }
}
