using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MoonGifts() : PeerPatch(117)
{
    private const byte Neurons = 0, Hurt = 1, Shown = 2;
    private static readonly string[] Counters = ["totalItemsBrought", "totalPearlsBrought", "miscPearlCounter"];
    private static MoonGifts? active;
    private static int taken;
    private static object? busy;
    private readonly List<(uint Generation, int Cycle, Action<BinaryWriter> Write)> outbox = new();
    private readonly List<(uint Due, object Save, Action Apply)> shown = new();
    private uint seen;
    private Type story = null!, custom = null!, pearl = null!, thing = null!;

    protected override bool Ready => IsHost ? Peers.Count > 0 : Supports(Host);
    private static uint Now => unchecked((uint)Environment.TickCount);

    protected override void Reset()
    {
        outbox.Clear();
        shown.Clear();
        seen = 0;
        taken = 0;
        busy = null;
    }

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var moon = Type.GetType("SLOracleBehavior, Assembly-CSharp", true)!;
        var game = moon.Assembly;
        var marked = game.GetType("SLOracleBehaviorHasMark", true)!;
        var state = game.GetType("SLOrcacleState", true)!;
        custom = game.GetType("RWCustom.Custom", true)!;
        pearl = game.GetType("DataPearl+AbstractDataPearl+DataPearlType", true)!;
        thing = game.GetType("SLOracleBehaviorHasMark+MiscItemType", true)!;
        foreach (var name in Counters.Concat(["neuronsLeft", "totNeuronsGiven"]))
            if (AccessTools.DeclaredProperty(state, name)?.PropertyType != typeof(int)) throw new MissingMemberException(state.FullName, name);
        if (AccessTools.DeclaredField(moon, "convertSwarmerCounter")?.FieldType != typeof(int)) throw new MissingFieldException(moon.FullName, "convertSwarmerCounter");
        var shared = target.GetType("RainMeadow.RealizedSLOracleState", true)!;
        if (AccessTools.DeclaredField(shared, "holdingObject") == null) throw new MissingFieldException(shared.FullName, "holdingObject");
        active = this;

        harmony.Patch(Method(game.GetType("Oracle", true)!, "Update"), prefix: Hook(nameof(BeforeUpdate)), postfix: Hook(nameof(AfterUpdate)));
        harmony.Patch(Method(moon, "ConvertingSSSwarmer"), postfix: Hook(nameof(Taken)));
        harmony.Patch(Method(moon, "GrabObject"), postfix: Hook(nameof(TookFly)));
        harmony.Patch(Method(shared, "ReadTo"), postfix: Hook(nameof(ReadMoon)));
        harmony.Patch(Method(marked, "NoLongerOnSpeakingTerms"), postfix: Hook(nameof(Angered)));
        harmony.Patch(Method(marked, "GrabObject"), prefix: Hook(nameof(BeforeGrab)), postfix: Hook(nameof(AfterGrab)));
    }

    private static MethodInfo Method(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(MoonGifts), name);

    private static object? Save(object? room) => Get(Get(Get(room, "game"), "session"), "saveState");
    private static object World(object save) => Get(save, "miscWorldSaveData")!;
    private static object Moon(object save) => Get(World(save), "SLOracleState")!;
    private static int Count(object moon, string field) => (int)Get(moon, field)!;

    private static void BeforeUpdate(object __instance, out (object Moon, int Neurons, int Given, object? Likes)? __state)
    {
        __state = null;
        if (active?.Lobby == null || EnumValue(Get(__instance, "ID")) != "SL" || Save(Get(__instance, "room")) is not { } save) return;
        var moon = Moon(save);
        __state = (moon, Count(moon, "neuronsLeft"), Count(moon, "totNeuronsGiven"), Get(moon, "likesPlayer"));
        taken = 0;
    }

    private static void Taken() => taken++;

    // Only its owner's game is sure to have a neuron fly. That game must control Moon before she makes the fly her own.
    private static void TookFly(object __instance, object __0)
    {
        if (active is not { Lobby: not null } patch || __0.GetType().Name != "SSOracleSwarmer" ||
            patch.Online(Get(__0, "abstractPhysicalObject")) is { } fly && Get(fly, "isMine") is not true ||
            patch.Online(Get(Get(__instance, "oracle"), "abstractPhysicalObject")) is not { } moon || Get(moon, "isMine") is true) return;
        Set(__instance, "convertSwarmerCounter", 0);
        if (!ReferenceEquals(busy, __instance) && Get(moon, "isPending") is false && Get(moon, "isTransferable") is true &&
            Get(Get(moon, "currentlyJoinedResource"), "isAvailable") is true) Call(moon, "Request");
    }

    private static void ReadMoon(object __instance, object __0) =>
        busy = Get(__instance, "holdingObject") == null ? null : Get(Get(Get(__0, "apo"), "realizedObject"), "oracleBehavior");

    private static void AfterUpdate(object __instance, (object Moon, int Neurons, int Given, object? Likes)? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state is not { } before || active is not { Lobby: not null } patch) return;
        patch.seen = Now;
        int gained = taken, lost = before.Neurons + gained - Count(before.Moon, "neuronsLeft");
        if (gained == 0 && lost <= 0) return;
        var owner = Get(patch.Online(Get(__instance, "abstractPhysicalObject")), "owner") ?? patch.Me;
        if (owner == patch.Me)
        {
            bool marked = Count(before.Moon, "totNeuronsGiven") != before.Given;
            if (!patch.IsHost) patch.Tell(Get(__instance, "room"), Neurons, writer =>
            {
                writer.Write((byte)gained);
                writer.Write((byte)Math.Max(lost, 0));
                writer.Write(marked);
            });
            return;
        }
        // A watching copy sees the same gift, sometimes on several ticks. The game that controls Moon reports it.
        if (!patch.IsHost || !patch.Supports(owner)) return;
        Set(before.Moon, "neuronsLeft", before.Neurons);
        if (gained == 0) return;
        Set(before.Moon, "totNeuronsGiven", before.Given);
        Set(before.Moon, "likesPlayer", before.Likes);
    }

    private static void Angered(object __instance)
    {
        if (active is { Lobby: not null, IsHost: false } patch) patch.Tell(Get(Get(__instance, "oracle"), "room"), Hurt, _ => { });
    }

    private static void BeforeGrab(object __instance, out (object Moon, int[] Counts, int Pearls, int Things)? __state)
    {
        __state = null;
        if (active is not { Lobby: not null, IsHost: false } || Save(Get(Get(__instance, "oracle"), "room")) is not { } save) return;
        var moon = Moon(save);
        __state = (moon, Counters.Select(c => Count(moon, c)).ToArray(), Known(moon, "significantPearls").Count, Known(moon, "miscItemsDescribed").Count);
    }

    private static void AfterGrab(object __instance, object __0, (object Moon, int[] Counts, int Pearls, int Things)? __state, bool __runOriginal)
    {
        if (!__runOriginal || __state is not { } before || active is not { Lobby: not null } patch) return;
        var added = Counters.Select((c, i) => Count(before.Moon, c) - before.Counts[i]).ToArray();
        string New(string list, int count) => Known(before.Moon, list) is { } known && known.Count > count ? EnumValue(known[known.Count - 1]) : "";
        string read = New("significantPearls", before.Pearls), described = New("miscItemsDescribed", before.Things);
        if (added.All(a => a == 0) && read == "" && described == "") return;
        var item = patch.Online(Get(__0, "abstractPhysicalObject"));
        patch.Tell(Get(Get(__instance, "oracle"), "room"), Shown, writer =>
        {
            foreach (int count in added) writer.Write((byte)count);
            writer.Write(read);
            writer.Write(described);
            writer.Write(item != null);
            if (item != null) patch.WriteEntity(writer, item);
        });
    }

    private static IList Known(object moon, string list) => (IList)Get(moon, list)!;

    private void Tell(object? room, byte kind, Action<BinaryWriter> write)
    {
        if (!Current(out var save, out uint generation, out int cycle) || !ReferenceEquals(save, Save(room))) return;
        outbox.Add((generation, cycle, writer =>
        {
            writer.Write(kind);
            writer.Write(generation);
            writer.Write(cycle);
            write(writer);
        }));
    }

    protected override void Tick()
    {
        if (outbox.Count == 0 && shown.Count == 0) return;
        if (!Current(out var save, out uint generation, out int cycle)) return;
        outbox.RemoveAll(m => m.Generation != generation || m.Cycle != cycle);
        while (outbox.Count > 0 && Host is { } host && Send(host, outbox[0].Write)) outbox.RemoveAt(0);
        shown.RemoveAll(s =>
        {
            if (!ReferenceEquals(s.Save, save)) return true;
            if (unchecked((int)(Now - s.Due)) < 0) return false;
            s.Apply();
            return true;
        });
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        byte kind = reader.ReadByte();
        if (!IsHost || !Current(out var save, out uint generation, out int cycle) || reader.ReadUInt32() != generation || reader.ReadInt32() != cycle ||
            Get(Lobby, "clientSettings") is not IDictionary clients || Get(clients[sender], "inGame") is not true) return;
        var moon = Moon(save);
        if (kind == Neurons) Neuron(save, moon, reader.ReadByte(), reader.ReadByte(), reader.ReadBoolean());
        else if (kind == Hurt)
        {
            Set(moon, "likesPlayer", -1f);
            Set(moon, "increaseLikeOnSave", false);
        }
        else if (kind == Shown)
        {
            var added = new[] { reader.ReadByte(), reader.ReadByte(), reader.ReadByte() };
            string read = reader.ReadString(), described = reader.ReadString();
            var item = reader.ReadBoolean() ? Get(ReadEntity(reader), "apo") : null;
            if (added.Any(a => a > 1)) return;
            // The host's own copy of Moon may still pick up this item. She would call it an old one if it were on the list already.
            bool watching = seen != 0 && unchecked(Now - seen) < 1000;
            shown.Add((watching ? Now + 3000 : Now, save, () => Item(moon, added, read, described, item)));
        }
    }

    // The same values as ConvertingSSSwarmer and Oracle.Update.
    private static void Neuron(object save, object moon, int gained, int lost, bool marked)
    {
        if (gained > 1 || lost > 1) return;
        var guide = Get(World(save), "playerGuideState")!;
        if (gained > 0)
        {
            Set(moon, "neuronsLeft", Count(moon, "neuronsLeft") + 1);
            Call(moon, "InfluenceLike", 0.65f);
            Set(guide, "angryWithPlayer", false);
            if (marked)
            {
                Set(moon, "totNeuronsGiven", Count(moon, "totNeuronsGiven") + 1);
                Set(moon, "increaseLikeOnSave", true);
            }
        }
        if (lost < 1) return;
        Set(moon, "neuronsLeft", Math.Max(Count(moon, "neuronsLeft") - 1, 0));
        Set(guide, "likesPlayer", -1f);
        Set(guide, "angryWithPlayer", true);
    }

    private void Item(object moon, byte[] added, string read, string described, object? item)
    {
        var id = Get(item, "ID");
        if (id != null && Call(moon, "HaveIAlreadyDescribedThisItem", id) is true || read != "" && !Learn(moon, "significantPearls", pearl, read)) return;
        if (described != "") Learn(moon, "miscItemsDescribed", thing, described);
        for (int i = 0; i < added.Length; i++) Set(moon, Counters[i], Count(moon, Counters[i]) + added[i]);
        if (id != null && added[0] > 0) Call(moon, "AddItemToAlreadyTalkedAbout", id);
    }

    private static bool Learn(object moon, string list, Type type, string name)
    {
        var known = Known(moon, list);
        if (known.Cast<object>().Any(k => EnumValue(k) == name)) return false;
        known.Add(Activator.CreateInstance(type, name, false)!);
        return true;
    }

    private bool Current(out object save, out uint generation, out int cycle)
    {
        generation = 0;
        cycle = 0;
        var game = Get(Get(Get(custom, "rainWorld"), "processManager"), "currentMainLoop");
        save = Get(Get(game, "session"), "saveState")!;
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
}
