using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class FrogFeeding() : OwnerPatch(52, "Watcher.Frog", 4)
{
    private static FrogFeeding? current;
    private Func<object, object> state = null!;
    private Func<object, int> feeds = null!, cooldown = null!, targetFood = null!, attachedTicks = null!;
    private Func<object, bool> kick = null!;

    // Any lobby member can become the frog's next owner.
    protected override bool Ready => Everyone;

    protected override void AdditionalHooks(Harmony harmony, Type itemType)
    {
        current = this;
        state = Getter<object>(itemType, "FrogState");
        feeds = Getter<int>(itemType.Assembly.GetType("FrogState", true)!, "feedSize");
        cooldown = Getter<int>(itemType, "feedCD");
        targetFood = Getter<int>(itemType, "currentTargetFood");
        attachedTicks = Getter<int>(itemType, "timeAttached");
        kick = Getter<bool>(itemType, "KickUntilDetached");
        harmony.Patch(AccessTools.DeclaredMethod(itemType, "Attach"),
            prefix: new HarmonyMethod(typeof(FrogFeeding), nameof(AttemptBite)),
            postfix: new HarmonyMethod(typeof(FrogFeeding), nameof(AfterBite)));
        harmony.Patch(AccessTools.DeclaredMethod(itemType, "Attached"),
            prefix: new HarmonyMethod(typeof(FrogFeeding), nameof(FirstContact)));
        harmony.Patch(AccessTools.DeclaredMethod(itemType, "SuckFood"),
            prefix: new HarmonyMethod(typeof(FrogFeeding), nameof(Feed)));
    }

    private bool Participants(object frog, object? player, out object frogEntity, out object target)
    {
        frogEntity = target = null!;
        if (player?.GetType().FullName != "Player" || Get(player, "isNPC") is true ||
            Online(Get(player, "abstractCreature")) is not { } avatar ||
            Online(Get(frog, "abstractCreature")) is not { } entity || Get(entity, "isTransferable") is not true ||
            !Supports(Get(entity, "owner")) || !Supports(Get(avatar, "owner"))) return false;
        frogEntity = entity;
        target = avatar;
        return true;
    }

    private static bool AttemptBite(object __instance, object __0, bool __1, out object? __state)
    {
        __state = null;
        if (!__1 || current is not { Ready: true } patch || Get(__0, "owner") is not { } player ||
            !patch.Participants(__instance, player, out var entity, out _)) return true;
        if (Get(entity, "isMine") is not true) return false;
        __state = player;
        return true;
    }

    private static void AfterBite(object __instance, object? __state)
    {
        if (__state != null && Get(__instance, "attachedObject") == __state)
            Set(__instance, "currentTargetFood", Get(__state, "CurrentFood"));
    }

    private static void FirstContact(object __instance)
    {
        // The replicated grasp can arrive before the thrower's zero cooldown.
        if (current is { Ready: true } patch && patch.cooldown(__instance) > 0 &&
            patch.attachedTicks(__instance) == 0 &&
            patch.Participants(__instance, Get(__instance, "attachedObject"), out var entity, out var target) &&
            Get(target, "isMine") is true && Get(entity, "isMine") is false)
            Set(__instance, "feedCD", 0);
    }

    private static bool Feed(object __instance, ref bool __result)
    {
        if (current is not { Ready: true } patch ||
            !patch.Participants(__instance, Get(__instance, "attachedObject"), out var entity, out var target)) return true;

        // Only the bitten player's game can charge food and apply the stun together.
        if (Get(target, "isMine") is true)
        {
            if (Get(entity, "isMine") is true) return true;
            if (Get(entity, "isPending") is false && Get(Get(entity, "currentlyJoinedResource"), "isAvailable") is true)
                Call(entity, "Request");
        }
        else if (patch.cooldown(__instance) != 0) Set(__instance, "feedCD", 0);
        __result = false;
        return false;
    }

    // Each copy counts down locally between state refreshes.
    protected override bool Changed(ulong previous, ulong current) =>
        (previous & 0x8000ffff) != (current & 0x8000ffff) || Timer(current) > Timer(previous) ||
        (Timer(previous) != 0 && Timer(current) == 0);

    private static int Timer(ulong data) => (int)(data >> 16 & 0x7fff);

    protected override ulong Capture(object item) =>
        (byte)feeds(state(item)) | (ulong)(byte)targetFood(item) << 8 |
        (ulong)(ushort)cooldown(item) << 16 | (kick(item) ? 1UL << 31 : 0);

    protected override void ApplyState(object item, ulong data)
    {
        int meals = (byte)data;
        int timer = Timer(data);
        if (Get(item, "maxFeeds") is not int maximum || meals > maximum || timer > 4800) return;
        Set(state(item), "feedSize", meals);
        Set(item, "currentTargetFood", (int)(byte)(data >> 8));
        Set(item, "feedCD", timer);
        Set(item, "KickUntilDetached", (data & 1UL << 31) != 0);
    }
}
