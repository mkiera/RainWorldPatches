using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class GuestReputation() : PeerPatch(98)
{
    private const byte Change = 0, Ask = 1, Table = 2;
    private const int CellsPerPacket = 100;
    private static readonly object Here = new();
    private static GuestReputation? active;
    // Whose game decides about the event that runs now. Every copy in the room can see the same event.
    private static object? source;
    private static bool applying;
    private readonly List<object> partners = new();
    private Type story = null!, custom = null!, community = null!;
    private WeakReference? session;
    private float[,,]? sent;
    private float shyness;
    private bool received;
    private uint next;

    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);

    protected override void Reset()
    {
        partners.Clear();
        session = null;
        sent = null;
        received = false;
        source = null;
    }

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var communities = Type.GetType("CreatureCommunities, Assembly-CSharp", true)!;
        var game = communities.Assembly;
        community = communities.GetNestedType("CommunityID") ?? throw new MissingMemberException(communities.FullName, "CommunityID");
        custom = game.GetType("RWCustom.Custom", true)!;
        if (AccessTools.DeclaredField(communities, "playerOpinions")?.FieldType != typeof(float[,,]) ||
            AccessTools.DeclaredField(communities, "loadedPlayerOpinions")?.FieldType != typeof(float[,,]) ||
            AccessTools.DeclaredField(communities, "scavengerShyness")?.FieldType != typeof(float) || Get(community.BaseType, "values") == null)
            throw new InvalidOperationException("The reputation table has changed.");
        active = this;

        harmony.Patch(Method(communities, "InfluenceLikeOfPlayer", community, typeof(int), typeof(int), typeof(float), typeof(float), typeof(float)),
            prefix: Hook(nameof(Influence)));
        void Watch(string type, string method, string from) => harmony.Patch(Method(game.GetType(type, true)!, method),
            prefix: Hook(from), finalizer: Hook(nameof(Done)));
        Watch("LizardAI", "LizardPlayerRelationChange", nameof(FromMind));
        Watch("LizardAI", "GiftRecieved", nameof(FromMind));
        Watch("CicadaAI", "CicadaPlayerRelationChange", nameof(FromMind));
        Watch("JetFishAI", "Update", nameof(FromMind));
        Watch("ScavengerAI", "ScavPlayerRelationChange", nameof(FromMind));
        Watch("ScavengerAI", "RecognizeCreatureAcceptingGift", nameof(FromMind));
        Watch("Watcher.BoxWormAI", "ModifyPlayerRelationship", nameof(FromMind));
        Watch("SocialEventRecognizer", "Killing", nameof(FromVictim));
        Watch("ScavengerOutpost", "FeeRecieved", nameof(FromFee));
        // Only the game that placed the treasure watches it, and each game's toll only watches its own slugcat.
        Watch("ScavengerTreasury", "Update", nameof(FromHere));
        Watch("ScavengerOutpost+PlayerTracker", "TransGression", nameof(FromHere));
    }

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        (args.Length == 0 ? AccessTools.DeclaredMethod(type, name) : AccessTools.DeclaredMethod(type, name, args))
        ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(GuestReputation), name);

    private static void FromMind(object __instance, out object? __state) => Begin(Get(__instance, "creature"), out __state);
    private static void FromVictim(object __1, out object? __state) => Begin(Get(__1, "abstractCreature"), out __state);
    private static void FromHere(out object? __state) => Begin(Here, out __state);
    private static void FromFee(object? __0, object __1, out object? __state) =>
        Begin(Get(Get(Items(Get(Get(__1, "realizedObject"), "grabbedBy")).FirstOrDefault(), "grabber") ?? __0, "abstractCreature"), out __state);

    private static void Begin(object? from, out object? previous)
    {
        previous = source;
        source = from;
    }

    private static void Done(object? __state) => source = __state;

    private static bool Influence(object __instance, object? __0, int __1, float __3, float __4, float __5)
    {
        if (applying || source == null || active is not { Ready: true } patch ||
            !patch.Current(out var running, out uint generation, out int cycle) || !ReferenceEquals(running, Get(__instance, "session"))) return true;
        var owner = source == Here ? patch.Me : Get(patch.Online(source), "owner") ?? patch.Me;
        // A player without this fix cannot tell the host, who then counts what their own game sees.
        if (patch.IsHost) return owner == patch.Me || !patch.Supports(owner);
        if (owner != patch.Me || Regions(running) is not { } regions || __1 >= regions.Length) return false;
        patch.Send(patch.Host!, writer =>
        {
            Head(writer, Change, generation, cycle);
            writer.Write(EnumValue(__0));
            writer.Write(__1 < 0 ? "" : regions[__1]);
            writer.Write(__3);
            writer.Write(__4);
            writer.Write(__5);
        });
        return false;
    }

    private bool Current(out object running, out uint generation, out int cycle)
    {
        generation = 0;
        cycle = 0;
        var game = Get(Get(Get(custom, "rainWorld"), "processManager"), "currentMainLoop");
        running = Get(game, "session")!;
        var save = Get(running, "saveState");
        var mode = Get(Lobby, "gameMode");
        if (mode?.GetType() != story || Get(game, "IsStorySession") is not true || Get(Get(game, "manager"), "upcomingProcess") != null ||
            EnumValue(Get(mode, "currentCampaign")) != EnumValue(Get(save, "saveStateNumber")) ||
            Get(mode, "campaignGeneration") is not uint current || Get(save, "cycleNumber") is not int turn ||
            Get(Get(game, "rainWorld"), "progression") is not { } progression || Get(progression, "loadInProgress") is not false ||
            !ReferenceEquals(Get(progression, "currentSaveState"), save)) return false;
        generation = current;
        cycle = turn;
        return true;
    }

    private static object Communities(object running) => Get(running, "creatureCommunities")!;
    private static float[,,] Opinions(object running) => (float[,,])Get(Communities(running), "playerOpinions")!;
    private static string[]? Regions(object running) =>
        Get(Get(Get(Get(running, "game"), "rainWorld"), "progression"), "regionNames") as string[];
    private string Community(int index) => (string)Call(Get(community.BaseType, "values")!, "GetEntry", index + 1)!;

    private static uint Layout(object running)
    {
        uint hash = 2166136261;
        foreach (char letter in string.Join("|", Regions(running) ?? [])) hash = unchecked((hash ^ letter) * 16777619);
        return hash;
    }

    private static void Head(BinaryWriter writer, byte kind, uint generation, int cycle)
    {
        writer.Write(kind);
        writer.Write(generation);
        writer.Write(cycle);
    }

    protected override void Tick()
    {
        uint now = unchecked((uint)Environment.TickCount);
        if (!Ready) received = false;
        if (unchecked((int)(now - next)) < 0) return;
        next = now + 100;
        if (!Ready || !Current(out var running, out uint generation, out int cycle)) return;
        if (!ReferenceEquals(session?.Target, running))
        {
            session = new WeakReference(running);
            sent = null;
            received = false;
        }
        if (!IsHost)
        {
            if (received) return;
            Send(Host!, writer => Head(writer, Ask, generation, cycle));
            next = now + 1000;
            return;
        }
        // A long load can end the connection for a moment, and changes made meanwhile did not arrive.
        partners.RemoveAll(p => !Supports(p));
        bool all = sent == null;
        foreach (var peer in Peers)
        {
            if (!all && partners.Contains(peer)) continue;
            if (!partners.Contains(peer)) partners.Add(peer);
            SendTable(peer, running, generation, cycle, null);
        }
        if (!all)
        {
            var before = sent!;
            float shy = (float)Get(Communities(running), "scavengerShyness")!;
            if (shy != shyness || !Opinions(running).Cast<float>().SequenceEqual(before.Cast<float>()))
                foreach (var peer in Peers) SendTable(peer, running, generation, cycle, before);
        }
        sent = (float[,,])Opinions(running).Clone();
        shyness = (float)Get(Communities(running), "scavengerShyness")!;
    }

    // The whole table without `before`, else what changed since. The last packet of each carries the end mark.
    private void SendTable(object peer, object running, uint generation, int cycle, float[,,]? before)
    {
        var table = Opinions(running);
        var packets = new List<(string Name, List<int> Cells)>();
        for (int i = 0; i < table.GetLength(0); i++)
        {
            var cells = Enumerable.Range(0, table.GetLength(1)).Where(j => before == null || table[i, j, 0] != before[i, j, 0]).ToList();
            for (int at = 0; at < cells.Count; at += CellsPerPacket)
                packets.Add((Community(i), cells.Skip(at).Take(CellsPerPacket).ToList()));
        }
        if (packets.Count == 0) packets.Add(("", []));
        for (int p = 0; p < packets.Count; p++)
        {
            var (name, cells) = packets[p];
            int row = IndexOf(table, name);
            bool last = p == packets.Count - 1;
            Send(peer, writer =>
            {
                Head(writer, Table, generation, cycle);
                writer.Write(Layout(running));
                writer.Write((float)Get(Communities(running), "scavengerShyness")!);
                writer.Write(before == null);
                writer.Write(last);
                writer.Write(name);
                writer.Write((byte)cells.Count);
                foreach (int cell in cells)
                {
                    writer.Write((ushort)cell);
                    writer.Write(table[row, cell, 0]);
                }
            });
        }
    }

    private int IndexOf(float[,,] table, string name)
    {
        for (int i = 0; i < table.GetLength(0); i++)
            if (Community(i) == name) return i;
        return -1;
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        byte kind = reader.ReadByte();
        if (!Current(out var running, out uint generation, out int cycle) ||
            reader.ReadUInt32() != generation || reader.ReadInt32() != cycle) return;
        if (kind == Table)
        {
            if (!IsHost && ReferenceEquals(sender, Host) && reader.ReadUInt32() == Layout(running)) ReadTable(running, reader);
            return;
        }
        if (!IsHost || !InGame(sender)) return;
        if (kind == Ask) SendTable(sender, running, generation, cycle, null);
        else if (kind == Change) ReadChange(running, reader);
    }

    private bool InGame(object player) =>
        Get(Lobby, "clientSettings") is IDictionary clients && Get(clients[player], "inGame") is true;

    private void ReadChange(object running, BinaryReader reader)
    {
        string name = reader.ReadString(), place = reader.ReadString();
        float influence = reader.ReadSingle(), regions = reader.ReadSingle(), others = reader.ReadSingle();
        int region = place == "" ? -1 : Array.IndexOf(Regions(running) ?? [], place);
        if (IndexOf(Opinions(running), name) < 0 || place != "" && region < 0 ||
            !(Math.Abs(influence) <= 2f) || !(regions is >= 0f and <= 1f) || !(others is >= 0f and <= 1f)) return;
        applying = true;
        try
        {
            Call(Communities(running), "InfluenceLikeOfPlayer", Activator.CreateInstance(community, name, false), region, 0, influence, regions, others);
        }
        finally { applying = false; }
    }

    private void ReadTable(object running, BinaryReader reader)
    {
        var table = Opinions(running);
        var loaded = (float[,,])Get(Communities(running), "loadedPlayerOpinions")!;
        float shy = reader.ReadSingle();
        bool whole = reader.ReadBoolean(), last = reader.ReadBoolean();
        int row = IndexOf(table, reader.ReadString()), count = reader.ReadByte();
        if (!ReferenceEquals(session?.Target, running) || row < 0 && count > 0) return;
        for (int i = 0; i < count; i++)
        {
            int cell = reader.ReadUInt16();
            float value = reader.ReadSingle();
            if (cell >= table.GetLength(1) || !(Math.Abs(value) <= 1f)) return;
            table[row, cell, 0] = value;
            if (whole) loaded[row, cell, 0] = value;
        }
        Set(Communities(running), "scavengerShyness", shy);
        if (whole && last) received = true;
    }
}
