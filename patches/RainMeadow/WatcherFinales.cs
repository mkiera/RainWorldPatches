using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WatcherEndingSlides() : WatcherFinalePatch(57)
{
    private static WatcherEndingSlides? active;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        Prepare(target);
        harmony.Patch(Switch, prefix: new HarmonyMethod(typeof(WatcherEndingSlides), nameof(Request)));
        active = this;
    }

    private static void Request(object __instance, object __0)
    {
        if (EnumValue(__0) == "SlideShow") active?.Announce(__instance);
    }
}

public sealed class WatcherAscensionCredits() : WatcherFinalePatch(58)
{
    private static WatcherAscensionCredits? active;

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        Prepare(target);
        harmony.Patch(Beat, postfix: new HarmonyMethod(typeof(WatcherAscensionCredits), nameof(Completed)));
        active = this;
    }

    private static void Completed(object __0, bool __1, bool __runOriginal)
    {
        if (__runOriginal && !__1 && Get(__0, "creditsRoll") != null) active?.Announce(__0);
    }
}

public abstract class WatcherFinalePatch(int number) : PeerPatch(number)
{
    private Type rpc = null!, slides = null!, processes = null!;
    private WeakReference? finished;
    protected MethodInfo Beat = null!, Switch = null!;

    protected override bool Ready => Everyone;
    protected override void Reset() => finished = null;

    protected void Prepare(Assembly target)
    {
        var game = Type.GetType("RainWorldGame, Assembly-CSharp", true)!;
        rpc = target.GetType("RainMeadow.RPCEvent", true)!;
        slides = game.Assembly.GetType("Watcher.WatcherEnums+SlideShowID", true)!;
        processes = game.Assembly.GetType("ProcessManager+ProcessID", true)!;
        var manager = game.Assembly.GetType("ProcessManager", true)!;
        Beat = game.GetMethod("BeatGameMode", [game, typeof(bool)]) ?? throw new MissingMethodException(game.Name, "BeatGameMode");
        Switch = manager.GetMethod("RequestMainProcessSwitch", [processes])
            ?? throw new MissingMethodException(manager.Name, "RequestMainProcessSwitch");
    }

    private object? Slide(int ending) => ending switch
    {
        1 => Get(slides, "EndingSpinningTop"),
        2 => Get(slides, "EndingRot"),
        3 => Get(slides, "EndingVoidWeaver"),
        _ => null
    };

    private bool Valid(int ending) => Definition.Number == 57 ? ending is >= 1 and <= 3 : ending == 4;

    private WatcherRun? Current()
    {
        if (!Ready || WatcherRun.Current(Lobby) is not { } run || ReferenceEquals(run.Game, finished?.Target) ||
            Get(run.Manager, "upcomingProcess") != null || Get(run.Data, "integersWatcher") is not int[] { Length: >= 10 })
            return null;
        return run;
    }

    protected void Announce(object source)
    {
        if (Current() is not { } run || Get(rpc, "currentRPCEvent") != null ||
            Get(run.Data, "watcherEndingID") is not int ending || !Valid(ending) ||
            !ReferenceEquals(source, ending == 4 ? run.Game : run.Manager) ||
            ending != 4 && (Slide(ending) is not { } slide || !Equals(Get(run.Manager, "nextSlideshow"), slide))) return;
        finished = new WeakReference(run.Game);
        Forward(run, ending, null);
    }

    private void Forward(WatcherRun run, int ending, object? origin)
    {
        foreach (var peer in Peers)
        {
            if (ReferenceEquals(peer, origin) || !IsHost && !ReferenceEquals(peer, Host)) continue;
            Send(peer, w =>
            {
                w.Write(run.Generation);
                w.Write(run.Cycle);
                w.Write((byte)ending);
            });
        }
    }

    private bool InFinalRoom(object sender, int ending, WatcherRun run)
    {
        if (Get(Lobby, "clientSettings") is not IDictionary settings ||
            settings[sender] is not { } client || !ReferenceEquals(Get(client, "owner"), sender) ||
            Get(client, "inGame") is not true) return false;
        if (ending == 1 && Get(Get(run.Save, "deathPersistentSaveData"), "sawVoidBathSlideshow") is not true ||
            ending == 2 && Get(Get(run.Save, "miscWorldSaveData"), "SentientRotEndingConditionsMet") is not true ||
            ending == 3 && Get(run.Session, "finalWarpSequenceStarted") is not false)
            return false;
        foreach (var id in Items(Get(client, "avatars")))
        {
            var entity = Call(id, "FindEntity", true);
            if (!ReferenceEquals(Get(entity, "owner"), sender) ||
                Get(Get(entity, "abstractCreature"), "Room") is not { } room) continue;
            // The Void Weaver sequence plays in WRSA_WEAVER. WRSA_WEAVER02 is the den after the win.
            if ((ending, Text(room, "name")) is (1, "WAUA_TOYS" or "WAUA_TOYSB") or
                (2, "WORA_AI") or (3, "WRSA_WEAVER") or (4, "SB_L01")) return true;
        }
        return false;
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        if (!IsHost && !ReferenceEquals(sender, Host) || Current() is not { } run ||
            reader.ReadUInt32() != run.Generation || reader.ReadInt32() != run.Cycle) return;
        int ending = reader.ReadByte();
        if (reader.BaseStream.Position != reader.BaseStream.Length || !Valid(ending) ||
            Get(run.Game, "creditsRoll") != null || IsHost && !InFinalRoom(sender, ending, run) ||
            Get(run.Story, "applyingRemoteDenLocation") is not bool previous || !CanFinish(run) ||
            Get(processes, ending == 4 ? "Credits" : "SlideShow") is not { } next) return;
        var slide = Slide(ending);
        if (ending != 4 && slide == null) return;
        finished = new WeakReference(run.Game);
        Set(run.Manager, "statsAfterCredits", ending == 4);
        Set(run.Data, "watcherEndingID", ending);
        if (ending == 2 && Items(Get(run.Game, "cameras")).FirstOrDefault() is { } camera)
            Call(camera, "ExitCutsceneMode");
        // Meadow already shares the winner's den. Do not echo the relocation during BeatGameMode.
        Set(run.Story, "applyingRemoteDenLocation", true);
        try { Beat.Invoke(null, [run.Game, false]); }
        finally { Set(run.Story, "applyingRemoteDenLocation", previous); }
        if (IsHost) Forward(run, ending, sender);
        if (slide != null) Set(run.Manager, "nextSlideshow", slide);
        Switch.Invoke(run.Manager, [next]);
    }

    private static bool CanFinish(WatcherRun run)
    {
        var player = Get(run.Game, "FirstAlivePlayer") ?? Get(run.Game, "FirstAnyPlayer");
        if (Get(player, "Room") == null || Get(player, "realizedCreature") == null ||
            Get(run.Save, "progression") is not { } progression || Get(progression, "loadInProgress") is not false ||
            !ReferenceEquals(Get(progression, "currentSaveState"), run.Save) || Get(run.Story, "saveToDisk") is not bool disk ||
            Get(run.Session, "playerSessionRecords") is not Array { Length: > 0 } records || records.GetValue(0) == null ||
            Get(Get(run.Game, "overWorld"), "activeWorld") is not { } world || Get(world, "regionState") == null ||
            !ReferenceEquals(Get(player, "world"), world)) return false;
        return !disk || Get(progression, "CanSave") is true &&
            Get(progression, "saveFileDataInMemory") is { } file && OnlineSlot.FileType.IsInstanceOfType(file) &&
            OnlineSlot.FileName(file) != null && !OnlineSlot.ReadFailed(file);
    }
}
