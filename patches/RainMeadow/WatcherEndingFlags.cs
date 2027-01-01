using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatcherEndingFlags() : WatcherFlagsPatch(59)
{
    private static WatcherEndingFlags? active;

    private static void BeforeWorld(object __0) => active?.Load(__0);
    private static void AfterWorld() => active?.Load(null);

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        Register(harmony, ("SpinningTop", 2), ("SentientRot", 3), ("VoidWeaver", 4));
        active = this;
    }

    private static void AfterRead(MethodBase __originalMethod, object __instance, ref bool __result) =>
        active?.ReadFlag(__originalMethod, __instance, ref __result);

    private static void AfterWrite(MethodBase __originalMethod, object __instance, bool __0) =>
        active?.Earn(__originalMethod, __instance, __0);
}

public sealed class WatcherFinalWarp() : WatcherFlagsPatch(60)
{
    private static WatcherFinalWarp? active;

    private static void BeforeWorld(object __0) => active?.Load(__0);
    private static void AfterWorld() => active?.Load(null);

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        Register(harmony, ("Ascension", 9));
        active = this;
    }

    private static void AfterRead(MethodBase __originalMethod, object __instance, ref bool __result) =>
        active?.ReadFlag(__originalMethod, __instance, ref __result);

    private static void AfterWrite(MethodBase __originalMethod, object __instance, bool __0) =>
        active?.Earn(__originalMethod, __instance, __0);

    protected override byte ExtraBits => 0x80;

    protected override byte Capture(object session) =>
        Get(session, "finalWarpSequenceStarted") is true ? ExtraBits : (byte)0;

    protected override void Apply(object session, byte flags)
    {
        // A host snapshot from before the warp must never cancel a local start.
        if ((flags & ExtraBits) != 0) Set(session, "finalWarpSequenceStarted", true);
    }
}

public abstract class WatcherFlagsPatch(int number) : PeerPatch(number)
{
    private readonly Dictionary<MethodBase, byte> methods = new();
    private readonly List<int> slots = new();
    private uint? generation;
    private byte? shared;
    private byte earned;
    private int lastCycle = -1, sharedCycle = -1;
    private object? loading;

    protected override bool Ready => base.Ready && Supports(Host);
    protected virtual byte ExtraBits => 0;
    protected virtual byte Capture(object session) => 0;
    protected virtual void Apply(object session, byte flags) { }

    protected void Register(Harmony harmony, params (string Name, int Slot)[] flags)
    {
        var misc = Type.GetType("PlayerProgression+MiscProgressionData, Assembly-CSharp", true)!;
        // Remix can reapply a patch on the same instance after rebuilding the mod list.
        slots.Clear();
        methods.Clear();
        foreach (var (name, slot) in flags)
        {
            var flag = misc.GetProperty("beaten_Watcher_" + name) ?? throw new MissingMemberException(misc.Name, name);
            byte bit = (byte)(1 << slots.Count);
            slots.Add(slot);
            methods.Add(flag.GetGetMethod()!, bit);
            methods.Add(flag.GetSetMethod()!, bit);
            harmony.Patch(flag.GetGetMethod(), postfix: new HarmonyMethod(GetType(), "AfterRead"));
            harmony.Patch(flag.GetSetMethod(), postfix: new HarmonyMethod(GetType(), "AfterWrite"));
        }
        var world = Type.GetType("OverWorld, Assembly-CSharp", true)!;
        var load = AccessTools.DeclaredConstructor(world, [Type.GetType("RainWorldGame, Assembly-CSharp", true)!])
            ?? throw new MissingMethodException(world.Name, ".ctor");
        harmony.Patch(load, prefix: new HarmonyMethod(GetType(), "BeforeWorld"), finalizer: new HarmonyMethod(GetType(), "AfterWorld"));
    }

    protected override void Reset()
    {
        generation = null;
        shared = null;
        earned = 0;
        lastCycle = sharedCycle = -1;
    }

    // The first region picks its rooms from these flags before the new game becomes the running process.
    protected void Load(object? game)
    {
        loading = game;
        if (game != null && Ready && !IsHost && WatcherRun.Current(Lobby, game) is { } run &&
            generation == run.Generation && sharedCycle == run.Cycle && shared is byte bits) Apply(run.Session, bits);
    }

    private void SelectCampaign(uint current)
    {
        if (generation == current) return;
        Reset();
        generation = current;
    }

    protected override void Tick()
    {
        if (!Ready || !IsHost || WatcherRun.Current(Lobby) is not { } run ||
            Get(run.Data, "integersWatcher") is not int[] { Length: >= 10 } flags) return;
        SelectCampaign(run.Generation);
        byte bits = Capture(run.Session);
        for (int i = 0; i < slots.Count; i++)
            if (flags[slots[i]] == 1) bits |= (byte)(1 << i);
        if (shared == bits && lastCycle == run.Cycle && Clock % 10 != 0) return;
        shared = bits;
        lastCycle = run.Cycle;
        Broadcast(w =>
        {
            w.Write(run.Generation);
            w.Write(run.Cycle);
            w.Write(bits);
        }, reliable: false);
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        if (!Ready || IsHost || !ReferenceEquals(sender, Host) || reader.BaseStream.Length - reader.BaseStream.Position != 9) return;
        uint current = reader.ReadUInt32();
        int cycle = reader.ReadInt32();
        byte bits = reader.ReadByte();
        if ((bits & ~((1 << slots.Count) - 1 | ExtraBits)) != 0 || cycle < 0 ||
            WatcherRun.Campaign(Lobby) is not { } story || Get(story, "campaignGeneration") is not uint id || id != current) return;
        SelectCampaign(current);
        shared = bits;
        sharedCycle = cycle;
        if (WatcherRun.Current(Lobby) is { } run && run.Cycle == cycle) Apply(run.Session, bits);
    }

    private bool Guest(object data)
    {
        if (!Ready || IsHost || WatcherRun.Current(Lobby, loading) is not { } run ||
            !ReferenceEquals(data, run.Data)) return false;
        SelectCampaign(run.Generation);
        return true;
    }

    protected void ReadFlag(MethodBase method, object data, ref bool value)
    {
        // Only the active campaign borrows the host's flags. The guest's own save and menus keep their values.
        if (Guest(data) && shared is byte flags) value = ((flags | earned) & methods[method]) != 0;
    }

    protected void Earn(MethodBase method, object data, bool value)
    {
        if (!Guest(data)) return;
        byte bit = methods[method];
        earned = value ? (byte)(earned | bit) : (byte)(earned & ~bit);
    }
}
