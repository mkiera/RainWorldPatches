using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CalmHives() : MeadowPatch(103)
{
    private static Type _manager = null!, _story = null!, _extensions = null!;
    private static Delegate _calm = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _story = target.GetType("RainMeadow.StoryGameMode", true)!;
        _extensions = target.GetType("RainMeadow.Extensions", true)!;
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var calm = AccessTools.DeclaredMethod(meadow, "SporePlant_Pacify");
        if (calm?.GetParameters() is not { Length: 2 } args || !typeof(Delegate).IsAssignableFrom(args[0].ParameterType) || args[1].ParameterType.Name != "SporePlant")
            throw new InvalidOperationException("Rain Meadow's beehive calming has changed.");
        var item = target.GetType("RainMeadow.OnlinePhysicalObject", true)!;
        var send = AccessTools.DeclaredMethod(target.GetType("RainMeadow.ConsumableRPCs", true)!, "pacifySporePlant", [item])
            ?? throw new MissingMethodException("RainMeadow.ConsumableRPCs", "pacifySporePlant");
        _calm = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(item), send);
        var owner = AccessTools.DeclaredMethod(item, "NewOwner") ?? throw new MissingMethodException(item.FullName, "NewOwner");
        harmony.Patch(calm, prefix: new HarmonyMethod(typeof(CalmHives), nameof(Calm)));
        harmony.Patch(owner, prefix: new HarmonyMethod(typeof(CalmHives), nameof(BeforeHandover)),
            postfix: new HarmonyMethod(typeof(CalmHives), nameof(AfterHandover)));
    }

    private static bool InStory => _story.IsInstanceOfType(Get(Get(_manager, "lobby"), "gameMode"));

    // Meadow shares a hive as a plain object, without its calm state, so each copy has to keep that itself.
    private static bool Calm(Delegate __0, object __1)
    {
        if (!InStory) return true;
        bool wasCalm = Get(__1, "Pacified") is true;
        __0.DynamicInvoke(__1);
        if (wasCalm || Get(Get(__1, "room"), "abstractRoom") is not { } room) return false;
        // Meadow's message goes to the room's owner. It is of use only when that player also controls the hive.
        var hive = Call(_extensions, "GetOnlineObject", Get(__1, "abstractPhysicalObject"));
        var owner = Get(hive, "owner");
        return owner != null && Get(owner, "isMe") is false && ReferenceEquals(owner, Get(Get(hive, "roomSession"), "owner"));
    }

    private static void BeforeHandover(object __instance, out bool __state) => __state = Get(Get(__instance, "owner"), "isMe") is true;

    // A player who was not there when the hive was calmed does not know it yet.
    private static void AfterHandover(object __instance, bool __state)
    {
        if (!__state || !InStory || Get(__instance, "owner") is not { } owner || Get(owner, "isMe") is true) return;
        var hive = Get(__instance, "apo");
        if (Get(hive, "pacified") is true && Get(hive, "used") is false && Get(hive, "realizedObject") != null)
            Call(owner, "InvokeRPC", _calm, new[] { __instance });
    }
}
