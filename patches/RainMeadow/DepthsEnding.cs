using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class DepthsEnding() : PeerPatch(93)
{
    private static DepthsEnding? active;
    private Type custom = null!, expedition = null!, data = null!, run = null!;
    private (int Cycle, string Campaign)? pending;

    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    protected override void Reset() => pending = null;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        expedition = target.GetType("RainMeadow.ExpeditionGameMode", true)!;
        var script = Type.GetType("Expedition.DepthsFinishScript, Assembly-CSharp", true)!;
        custom = script.Assembly.GetType("RWCustom.Custom", true)!;
        data = script.Assembly.GetType("Expedition.ExpeditionData", true)!;
        run = script.Assembly.GetType("Expedition.ExpeditionGame", true)!;
        var update = AccessTools.DeclaredMethod(script, "Update", [typeof(bool)]);
        if (update == null || AccessTools.DeclaredField(script, "triggered")?.FieldType != typeof(bool) ||
            AccessTools.DeclaredField(run, "voidSeaFinish")?.FieldType != typeof(bool) ||
            AccessTools.DeclaredField(run, "expeditionComplete")?.FieldType != typeof(bool))
            throw new InvalidOperationException("The game's Expedition ending in the Depths has changed.");
        active = this;
        harmony.Patch(update, prefix: new HarmonyMethod(typeof(DepthsEnding), nameof(Before)),
            postfix: new HarmonyMethod(typeof(DepthsEnding), nameof(After)));
    }

    private object? Manager => Get(Get(custom, "rainWorld"), "processManager");

    private (object Game, int Cycle, string Campaign)? Current()
    {
        var mode = Get(Lobby, "gameMode");
        var game = Get(Manager, "currentMainLoop");
        var save = Get(Get(game, "session"), "saveState");
        string campaign = EnumValue(Get(mode, "currentCampaign"));
        if (!expedition.IsInstanceOfType(mode) || Get(game, "IsStorySession") is not true || campaign == "" ||
            EnumValue(Get(data, "slugcatPlayer")) != campaign || EnumValue(Get(save, "saveStateNumber")) != campaign ||
            Get(save, "cycleNumber") is not int cycle || Get(Get(save, "progression"), "loadInProgress") is not false) return null;
        return (game!, cycle, campaign);
    }

    private static void Before(object __instance, out bool __state) => __state = Get(__instance, "triggered") is true;

    private static void After(object __instance, bool __state)
    {
        if (!__state && Get(__instance, "triggered") is true) active?.Announce(Get(Get(__instance, "room"), "game"));
    }

    private void Announce(object? game)
    {
        if (!Ready || Get(Manager, "upcomingProcess") != null || Current() is not { } now || !ReferenceEquals(now.Game, game)) return;
        if (IsHost) Tell(now.Cycle, now.Campaign);
        else Send(Host!, writer => Write(writer, now.Cycle, now.Campaign));
    }

    private void Tell(int cycle, string campaign) => Broadcast(writer => Write(writer, cycle, campaign));

    private static void Write(BinaryWriter writer, int cycle, string campaign)
    {
        writer.Write(cycle);
        writer.Write(campaign);
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        // The host follows a guest only when no unpatched player would stay behind without the host.
        if (IsHost ? !Everyone || !InDepths(sender) : !ReferenceEquals(sender, Host)) return;
        var ending = (reader.ReadInt32(), reader.ReadString());
        if (reader.BaseStream.Position != reader.BaseStream.Length) return;
        pending = ending;
        Tick();
    }

    protected override void Tick()
    {
        if (pending is not { } ending) return;
        var next = Get(Manager, "upcomingProcess");
        if (Get(Get(Manager, "currentMainLoop"), "IsStorySession") is not true)
        {
            // Players in a menu stay there. A player already loading into the game follows once it has loaded.
            if (EnumValue(next) != "Game") pending = null;
            return;
        }
        if (next != null) { pending = null; return; }
        if (Current() is not { } now) return;
        pending = null;
        if (ending != (now.Cycle, now.Campaign) || Get(data, "activeMission") is not "") return;
        // The game's next update saves the challenges and opens the win screen, as for the player in the Depths.
        Set(run, "voidSeaFinish", true);
        Set(run, "expeditionComplete", true);
        if (IsHost) Tell(now.Cycle, now.Campaign);
    }

    private bool InDepths(object sender)
    {
        if (Get(Lobby, "clientSettings") is not IDictionary clients || clients[sender] is not { } client ||
            !ReferenceEquals(Get(client, "owner"), sender) || Get(client, "inGame") is not true) return false;
        foreach (var id in Items(Get(client, "avatars")))
        {
            var avatar = Call(id, "FindEntity", true);
            if (ReferenceEquals(Get(avatar, "owner"), sender) &&
                Text(Get(Get(avatar, "abstractCreature"), "Room"), "name") is "SB_A14" or "SB_E05SAINT") return true;
        }
        return false;
    }
}
