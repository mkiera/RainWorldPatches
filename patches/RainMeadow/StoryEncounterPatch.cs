using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public abstract class StoryEncounterPatch(int number) : PeerPatch(number)
{
    private Type story = null!, custom = null!, mods = null!;
    protected override bool Ready => Everyone;
    protected virtual string Campaign => "Spear";
    protected virtual bool NeedsDownpour => true;
    protected abstract bool Valid(string room, int change);
    protected abstract void Record(object game, object save, int change);

    protected void Observe(Harmony harmony, Assembly meadow, string type, string method)
    {
        story = meadow.GetType("RainMeadow.StoryGameMode", true)!;
        var actor = Type.GetType(type + ", Assembly-CSharp", true)!;
        custom = actor.Assembly.GetType("RWCustom.Custom", true)!;
        mods = actor.Assembly.GetType("ModManager", true)!;
        var action = AccessTools.DeclaredMethod(actor, method) ?? throw new MissingMethodException(type, method);
        harmony.Patch(action, prefix: new HarmonyMethod(GetType(), "Before"), postfix: new HarmonyMethod(GetType(), "After"));
    }

    protected static object? Save(object? room) => Get(Get(Get(room, "game"), "session"), "saveState");
    protected static object? Data(object? save) => Get(save, "deathPersistentSaveData");
    protected static object? WorldData(object? save) => Get(save, "miscWorldSaveData");

    protected object? CurrentGame => Get(Get(Get(custom, "rainWorld"), "processManager"), "currentMainLoop");

    private bool Current(out object game, out object save, out uint generation, out int cycle)
    {
        game = CurrentGame!;
        save = Get(Get(game, "session"), "saveState")!;
        generation = 0;
        cycle = 0;
        var mode = Get(Lobby, "gameMode");
        if (!Ready || mode?.GetType() != story || NeedsDownpour && Get(mods, "MSC") is not true ||
            Get(game, "IsStorySession") is not true || Get(Get(game, "manager"), "upcomingProcess") != null ||
            EnumValue(Get(mode, "currentCampaign")) != Campaign || EnumValue(Get(game, "StoryCharacter")) != Campaign ||
            EnumValue(Get(save, "saveStateNumber")) != Campaign || Get(mode, "campaignGeneration") is not uint current ||
            Get(save, "cycleNumber") is not int turn || Data(save) == null || WorldData(save) == null ||
            Get(Get(game, "rainWorld"), "progression") is not { } progression ||
            !ReferenceEquals(Get(progression, "currentSaveState"), save) || Get(progression, "loadInProgress") is not false)
            return false;
        generation = current;
        cycle = turn;
        return true;
    }

    private bool InRoom(object? player, object room)
    {
        if (player == null || Get(Lobby, "clientSettings") is not IDictionary clients ||
            clients[player] is not { } settings || Get(settings, "inGame") is not true ||
            !ReferenceEquals(Get(settings, "owner"), player)) return false;
        foreach (var id in Items(Get(settings, "avatars")))
        {
            var avatar = Call(id, "FindEntity", true);
            if (ReferenceEquals(Get(avatar, "owner"), player) &&
                ReferenceEquals(Get(Get(avatar, "abstractCreature"), "Room"), room)) return true;
        }
        return false;
    }

    protected void Report(object? room, object observed, int change)
    {
        if (!Current(out var game, out var save, out uint generation, out int cycle) ||
            !ReferenceEquals(save, observed) || !ReferenceEquals(Get(room, "game"), game) ||
            Get(room, "abstractRoom") is not { } location || Get(location, "index") is not int index ||
            !Valid(Text(location, "name"), change) || !InRoom(Me, location)) return;
        Forward(generation, cycle, index, change);
    }

    private void Forward(uint generation, int cycle, int room, int change)
    {
        void Write(BinaryWriter writer)
        {
            writer.Write(generation);
            writer.Write(cycle);
            writer.Write(room);
            writer.Write(change);
        }
        if (IsHost) Broadcast(Write);
        else if (Host is { } host) Send(host, Write);
    }

    protected sealed override void Receive(object sender, BinaryReader reader)
    {
        if (!IsHost && !ReferenceEquals(sender, Host) ||
            !Current(out var game, out var save, out uint generation, out int cycle) ||
            reader.ReadUInt32() != generation || reader.ReadInt32() != cycle) return;
        int index = reader.ReadInt32(), change = reader.ReadInt32();
        if (reader.BaseStream.Position != reader.BaseStream.Length || Get(Get(game, "overWorld"), "activeWorld") is not { } world ||
            Call(world, "GetAbstractRoom", index) is not { } room || !Valid(Text(room, "name"), change) ||
            IsHost && !InRoom(sender, room)) return;
        Record(game, save, change);
        if (IsHost) Forward(generation, cycle, index, change);
    }
}
