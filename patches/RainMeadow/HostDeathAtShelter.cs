using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class HostDeathAtShelter() : MeadowPatch(78)
{
    private const int MaxWait = 800;
    private static Type manager = null!, story = null!, clientData = null!;
    private static MethodInfo tryData = null!;
    private static WeakReference? closed;
    private static int waited;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        clientData = target.GetType("RainMeadow.StoryClientSettingsData", true)!;
        tryData = target.GetType("RainMeadow.OnlineEntity", true)!.GetMethods()
            .Single(m => m.Name == "TryGetData" && !m.IsGenericMethod && m.GetParameters()[0].ParameterType == typeof(Type));
        var door = AccessTools.DeclaredMethod(target.GetType("RainMeadow.RainMeadow", true)!, "ShelterDoor_DoorClosed");
        var sleep = AccessTools.DeclaredMethod(target.GetType("RainMeadow.StoryRPCs", true)!, "GoToWinScreen");
        if (door?.GetParameters() is not { Length: 2 } args || args[1].ParameterType.Name != "ShelterDoor" ||
            sleep?.GetParameters() is not { Length: 4 } || AccessTools.DeclaredField(story, "hasSheltered")?.FieldType != typeof(bool))
            throw new InvalidOperationException("Rain Meadow's shelter door has changed.");
        harmony.Patch(door, prefix: new HarmonyMethod(typeof(HostDeathAtShelter), nameof(WaitForGuest)));
        harmony.Patch(sleep, prefix: new HarmonyMethod(typeof(HostDeathAtShelter), nameof(UseGuestShelter)));
    }

    protected override void Cleanup() => closed = null;

    // The game calls this every tick once the door is shut. A living guest's copy then asks the host to end the
    // cycle, with that guest's food and shelter, as it does when the host died earlier.
    private static bool WaitForGuest(object __1)
    {
        if (HostMode is not { } mode || Get(mode, "hasSheltered") is not true || !IsDead(mode) || !GuestSheltered()) return true;
        if (!ReferenceEquals(closed?.Target, __1))
        {
            closed = new WeakReference(__1);
            waited = 0;
        }
        return ++waited > MaxWait;
    }

    // Meadow keeps the host's own shelter while this is set, but a dead host did not sleep there.
    private static void UseGuestShelter()
    {
        if (HostMode is { } mode && IsDead(mode)) Set(mode, "hasSheltered", false);
    }

    private static object? Lobby => Get(manager, "lobby");
    private static object? HostMode => Get(Lobby, "isOwner") is true && Get(Lobby, "gameMode") is { } mode &&
        story.IsInstanceOfType(mode) ? mode : null;

    private static bool IsDead(object mode)
    {
        var avatars = Items(Get(mode, "avatars")).ToList();
        return avatars.Count > 0 && avatars.TrueForAll(a => Get(Get(Get(a, "abstractCreature"), "state"), "dead") is true);
    }

    private static bool GuestSheltered() => Items((Get(Lobby, "clientSettings") as IDictionary)?.Values).Any(client =>
    {
        object?[] entry = [clientData, null];
        return Get(client, "isMine") is false && Get(client, "inGame") is true &&
            tryData.Invoke(client, entry) is true && Get(entry[1], "isDead") is false &&
            Items(Get(client, "avatars")).Any(id => Get(Call(id, "FindEntity", true), "abstractCreature") is { } creature &&
                Get(Get(creature, "state"), "dead") is false && Get(Get(creature, "Room"), "shelter") is true);
    });
}
