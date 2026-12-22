using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class VoidSeaEnding() : PeerPatch(73)
{
    private static VoidSeaEnding? active;
    private Type custom = null!, story = null!;
    private MethodInfo finish = null!;
    private (uint Generation, int Cycle, string Campaign)? pending;
    private bool following;

    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    protected override void Reset() => pending = null;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var game = Type.GetType("RainWorldGame, Assembly-CSharp", true)!;
        custom = game.Assembly.GetType("RWCustom.Custom", true)!;
        finish = AccessTools.DeclaredMethod(game, "ExitToVoidSeaSlideShow", Type.EmptyTypes)
            ?? throw new MissingMethodException(game.Name, "ExitToVoidSeaSlideShow");
        var save = game.Assembly.GetType("SaveState", true)!;
        var statistics = AccessTools.DeclaredMethod(save, "AppendCycleToStatistics",
            [game.Assembly.GetType("Player", true)!, game.Assembly.GetType("StoryGameSession", true)!, typeof(bool), typeof(int)])
            ?? throw new MissingMethodException(save.Name, "AppendCycleToStatistics");
        active = this;
        harmony.Patch(finish, prefix: new HarmonyMethod(typeof(VoidSeaEnding), nameof(Before)),
            postfix: new HarmonyMethod(typeof(VoidSeaEnding), nameof(After)));
        harmony.Patch(statistics, prefix: new HarmonyMethod(typeof(VoidSeaEnding), nameof(Count)));
    }

    private object? Manager => Get(Get(custom, "rainWorld"), "processManager");

    private (object Game, uint Generation, int Cycle, string Campaign)? Current()
    {
        var mode = Get(Lobby, "gameMode");
        var game = Get(Manager, "currentMainLoop");
        var save = Get(Get(game, "session"), "saveState");
        string campaign = EnumValue(Get(mode, "currentCampaign"));
        if (mode?.GetType() != story || Get(game, "IsStorySession") is not true || campaign is "" or "Saint" or "Watcher" ||
            EnumValue(Get(game, "StoryCharacter")) != campaign || EnumValue(Get(save, "saveStateNumber")) != campaign ||
            Get(mode, "campaignGeneration") is not uint generation || Get(save, "cycleNumber") is not int cycle ||
            Get(save, "progression") is not { } progression || Get(progression, "loadInProgress") is not false ||
            !ReferenceEquals(Get(progression, "currentSaveState"), save) || Get(game, "FirstAnyPlayer") == null ||
            Get(Get(game, "session"), "playerSessionRecords") is not Array { Length: > 0 } records || records.GetValue(0) == null)
            return null;
        return (game!, generation, cycle, campaign);
    }

    private static void Before(object __instance, out bool __state) =>
        __state = Get(Get(__instance, "manager"), "upcomingProcess") == null;

    private static void After(object __instance, bool __state, bool __runOriginal)
    {
        if (__state && __runOriginal && active is { } patch &&
            EnumValue(Get(Get(__instance, "manager"), "upcomingProcess")) == "SlideShow") patch.Announce(__instance);
    }

    private void Announce(object game)
    {
        pending = null;
        if (!Ready || !IsHost && following || Current() is not { } run || !ReferenceEquals(run.Game, game)) return;
        void Write(BinaryWriter writer)
        {
            writer.Write(run.Generation);
            writer.Write(run.Cycle);
            writer.Write(run.Campaign);
        }
        if (IsHost) Broadcast(Write);
        else Send(Host!, Write);
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        // The host follows a guest only when no unpatched player would stay behind without the host.
        if (IsHost ? !Everyone || !InVoidSea(sender) : !ReferenceEquals(sender, Host)) return;
        var ending = (reader.ReadUInt32(), reader.ReadInt32(), reader.ReadString());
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
        if (Current() is not { } run) return;
        pending = null;
        if (ending != (run.Generation, run.Cycle, run.Campaign)) return;
        following = true;
        try { finish.Invoke(run.Game, null); }
        finally { following = false; }
    }

    private bool InVoidSea(object sender)
    {
        if (Get(Lobby, "clientSettings") is not IDictionary clients || clients[sender] is not { } client ||
            !ReferenceEquals(Get(client, "owner"), sender) || Get(client, "inGame") is not true) return false;
        foreach (var id in Items(Get(client, "avatars")))
        {
            var avatar = Call(id, "FindEntity", true);
            if (ReferenceEquals(Get(avatar, "owner"), sender) &&
                Text(Get(Get(avatar, "abstractCreature"), "Room"), "name") == "SB_L01") return true;
        }
        return false;
    }

    // A dead player's body can be gone. The game reads the player number from it, so count that player here.
    private static bool Count(object __instance, object? __0, object __1, bool __2, int __3)
    {
        if (__0 != null || active?.following != true) return true;
        var records = (Array)Get(__1, "playerSessionRecords")!;
        Call(__instance, "AppendKills", Get(records.GetValue(0), "kills"));
        if (__3 != 0) return false;
        Call(__1, "AppendTimeOnCycleEnd", __2);
        if (__2 && Get(__instance, "deathPersistentSaveData") is { } data)
            Set(data, "deaths", (int)Get(data, "deaths")! + 1);
        return false;
    }
}
