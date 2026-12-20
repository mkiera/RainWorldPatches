using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public abstract class WatcherProgressPatch(int number) : PeerPatch(number)
{
    private const byte Request = 0, Welcome = 1, Change = 2;
    private const int HeaderSize = 1 + sizeof(uint) + sizeof(int) + 16 + 16;
    private static readonly Type? Custom = FindType("RWCustom.Custom");
    private readonly Dictionary<object, (Guid Token, uint Joined)> clients = new();
    private readonly HashSet<(byte Id, string Key)> sharedKeys = new();
    private object? mode;
    private object? progression;
    private object? save;
    private uint generation;
    private Guid token;
    private Snapshot? baseline;
    private Snapshot? last;
    protected object Misc { get; private set; } = null!;
    protected object Death { get; private set; } = null!;
    protected object Profile { get; private set; } = null!;
    protected int[] Counters { get; private set; } = null!;
    protected int Cycle { get; private set; }
    protected override bool Ready => Everyone;

    protected sealed class Snapshot : Dictionary<(byte Id, string Key), (int Value, string Text)>
    {
        internal void Counter(byte id, int value) => this[(id, "")] = (value, "");
    }

    protected abstract Snapshot Capture(bool initial);
    protected abstract bool ApplyChange(byte id, int value, string key, string text);
    protected abstract void InstallFeature(Harmony harmony, Assembly target);
    protected virtual void ClearFeature() { }

    protected sealed override void InstallHooks(Harmony harmony, Assembly target)
    {
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        harmony.Patch(AccessTools.DeclaredMethod(meadow, "SaveStateHandler"), postfix: new HarmonyMethod(GetType(), "Loaded"));
        harmony.Patch(AccessTools.DeclaredMethod(meadow, "SaveState_SessionEnded"), prefix: new HarmonyMethod(GetType(), "Saving"));
        InstallFeature(harmony, target);
    }

    protected sealed override void Reset()
    {
        mode = progression = save = null;
        baseline = last = null;
        Misc = Death = Profile = null!;
        Counters = null!;
        clients.Clear();
        sharedKeys.Clear();
        ClearFeature();
    }

    protected void Load(object playerProgression, object story)
    {
        Reset();
        if (story.GetType().FullName != "RainMeadow.StoryGameMode" || EnumValue(Get(story, "currentCampaign")) != "Watcher"
            || Get(story, "campaignGeneration") is not uint currentGeneration
            || Get(playerProgression, "currentSaveState") is not { } current || EnumValue(Get(current, "saveStateNumber")) != "Watcher"
            || Get(current, "cycleNumber") is not int cycle || cycle < 0 || Get(current, "miscWorldSaveData") is not { } misc
            || Get(misc, "integersWatcher") is not int[] { Length: >= 15 } counters
            || Get(current, "deathPersistentSaveData") is not { } death || Get(playerProgression, "miscProgressionData") is not { } profile)
            return;

        mode = story;
        progression = playerProgression;
        save = current;
        generation = currentGeneration;
        Cycle = cycle;
        Misc = misc;
        Death = death;
        Profile = profile;
        Counters = counters;
        // A retry after death can have the same campaign generation and cycle as the discarded attempt.
        token = Guid.NewGuid();
        baseline = last = Capture(true);
    }

    protected bool Playing()
    {
        if (save == null || !Ready || !ReferenceEquals(mode, Get(Lobby, "gameMode"))
            || Get(progression, "loadInProgress") is not false || !ReferenceEquals(Profile, Get(progression, "miscProgressionData"))
            || EnumValue(Get(mode, "currentCampaign")) != "Watcher" || !Equals(Get(mode, "campaignGeneration"), generation)
            || !Equals(Get(save, "cycleNumber"), Cycle) || !ReferenceEquals(save, Get(progression, "currentSaveState"))
            || !ReferenceEquals(Misc, Get(save, "miscWorldSaveData")) || !ReferenceEquals(Death, Get(save, "deathPersistentSaveData"))
            || !ReferenceEquals(Counters, Get(Misc, "integersWatcher"))) return false;
        var world = Get(Custom, "rainWorld");
        var game = Get(Get(world, "processManager"), "currentMainLoop");
        return Get(game, "IsStorySession") is true && EnumValue(Get(game, "StoryCharacter")) == "Watcher"
            && ReferenceEquals(progression, Get(world, "progression")) && ReferenceEquals(save, Get(Get(game, "session"), "saveState"));
    }

    protected void SaveBeforeSleep(object current, bool survived)
    {
        if (survived && ReferenceEquals(save, current) && Playing()) Flush();
    }

    protected sealed override void Tick()
    {
        if (save == null || Clock % 5 != 0) return;
        if (!Ready)
        {
            if (clients.Count > 0)
            {
                clients.Clear();
                token = Guid.NewGuid();
                ClearFeature();
                last = null;
            }
            return;
        }
        if (!Playing()) return;
        if (Clock % 100 == 0)
            foreach (var player in clients.Keys.Where(p => !Supports(p)).ToArray()) clients.Remove(player);
        if (!IsHost && Host is { } host)
        {
            // A brief membership change can reset only the host's side of the connection.
            bool linked = clients.TryGetValue(host, out var link);
            if (Clock % (linked ? 100u : 20u) == 0) Send(host, w => Header(w, Request, link.Token));
            if (!linked) return;
        }
        Flush();
    }

    private void Header(BinaryWriter writer, byte kind, Guid recipient)
    {
        writer.Write(kind);
        writer.Write(generation);
        writer.Write(Cycle);
        writer.Write(token.ToByteArray());
        writer.Write(recipient.ToByteArray());
    }

    protected sealed override void Receive(object sender, BinaryReader reader)
    {
        if (reader.BaseStream.Length - reader.BaseStream.Position < HeaderSize || !Playing()
            || !IsHost && !ReferenceEquals(sender, Host) || Get(Lobby, "clientSettings") is not IDictionary settings
            || settings[sender] is not { } client || !ReferenceEquals(Get(client, "owner"), sender)
            || Get(client, "inGame") is not true) return;
        var kind = reader.ReadByte();
        if (reader.ReadUInt32() != generation || reader.ReadInt32() != Cycle) return;
        var source = new Guid(reader.ReadBytes(16));
        if (source == Guid.Empty) return;
        var destination = new Guid(reader.ReadBytes(16));
        bool known = clients.TryGetValue(sender, out var prior);
        if (kind == Request)
        {
            if (!IsHost || reader.BaseStream.Position != reader.BaseStream.Length || baseline == null
                || known && (source == prior.Token && destination == token || unchecked(Clock - prior.Joined) < 20)) return;
            Flush();
            if (!Send(sender, w => Header(w, Welcome, source))) return;
            clients.Remove(sender);
            clients.Add(sender, (source, Clock));
            // Meadow loads the host's save from the start of the cycle, even for a late joiner.
            last = Capture(false);
            // A reconnecting guest may have missed a change back to the save's original value.
            foreach (var field in sharedKeys) baseline[field] = (-1, "");
            sharedKeys.Clear();
            SendChanges(sender, source, baseline, last);
            return;
        }
        if (destination != token) return;
        if (kind == Welcome)
        {
            if (!IsHost && reader.BaseStream.Position == reader.BaseStream.Length)
            {
                // Only the first handshake may flush local changes from before the link was established.
                if (last == null || known && prior.Token != source) last = Capture(false);
                clients.Remove(sender);
                clients.Add(sender, (source, Clock));
                Flush();
            }
            return;
        }
        if (kind != Change || !known || source != prior.Token) return;
        var id = reader.ReadByte();
        var value = reader.ReadInt32();
        var key = ReadAscii(reader, 100);
        var text = ReadAscii(reader, 720);
        if (reader.BaseStream.Position != reader.BaseStream.Length) return;

        // Preserve changes made in the same frame before updating the local comparison point.
        Flush();
        if (!ApplyChange(id, value, key, text)) return;
        if (IsHost && key.Length != 0) sharedKeys.Add((id, key));
        Flush(sender);
    }

    private static string ReadAscii(BinaryReader reader, int limit)
    {
        int length = reader.ReadUInt16();
        if (length > limit) throw new InvalidDataException();
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length || bytes.Any(b => b is < 33 or > 126)) throw new InvalidDataException();
        return Encoding.ASCII.GetString(bytes);
    }

    private void Flush(object? except = null)
    {
        if (last == null || clients.Count == 0) return;
        var now = Capture(false);
        foreach (var client in clients)
            if (!ReferenceEquals(client.Key, except) && Supports(client.Key)) SendChanges(client.Key, client.Value.Token, last, now);
        last = now;
    }

    private void SendChanges(object player, Guid destination, Snapshot from, Snapshot to)
    {
        foreach (var item in to)
            if (!from.TryGetValue(item.Key, out var old) || item.Value != old)
                SendOne(item.Key.Id, item.Value.Value, item.Key.Key, item.Value.Text);
        foreach (var item in from)
            if (item.Key.Key.Length != 0 && !to.ContainsKey(item.Key))
                SendOne(item.Key.Id, 0, item.Key.Key, "");

        void SendOne(byte id, int value, string key, string text)
        {
            if (key.Length > 100 || text.Length > 720 || key.Any(c => c is < '!' or > '~') || text.Any(c => c is < '!' or > '~')) return;
            if (IsHost && key.Length != 0) sharedKeys.Add((id, key));
            Send(player, writer =>
            {
                Header(writer, Change, destination);
                writer.Write(id);
                writer.Write(value);
                writer.Write((ushort)key.Length);
                writer.Write(Encoding.ASCII.GetBytes(key));
                writer.Write((ushort)text.Length);
                writer.Write(Encoding.ASCII.GetBytes(text));
            });
        }
    }

    protected bool Advance(byte id, int value, int max)
    {
        if (value < 0 || value <= Counters[id] || value > max || IsHost && (long)value - Counters[id] > 4) return false;
        Counters[id] = value;
        return true;
    }
}
