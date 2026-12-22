using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class GoneObjects() : MeadowPatch(83)
{
    private static MethodInfo _add = null!, _remove = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var entity = target.GetType("RainMeadow.OnlineEntity", true)!;
        var resource = target.GetType("RainMeadow.OnlineResource", true)!;
        var manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _add = Method(manager, "AddFeed", resource, entity);
        _remove = Method(manager, "RemoveFeed", resource, entity);
        harmony.Patch(Method(entity, "OnLeftResource", resource), postfix: Hook(nameof(Left)));
        harmony.Patch(Method(entity, "OnJoinedResource", resource, target.GetType("RainMeadow.OnlineEntity+EntityState", true)!),
            prefix: Hook(nameof(Joining)), postfix: Hook(nameof(Joined)));
    }

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);
    private static HarmonyMethod Hook(string name) => new(typeof(GoneObjects), name);

    // Meadow's own checks skip an object that is mine but still waits for its next owner.
    private static bool HandingOver(object entity) => Get(entity, "isTransfering") is true && Get(Get(entity, "owner"), "isMe") is true;
    private static bool In(object entity, object resource) => Get(entity, "joinedResources") is IList joined && joined.Contains(resource);

    private static void Left(object __instance, object __0)
    {
        if (HandingOver(__instance) && !In(__instance, __0)) _remove.Invoke(null, [__0, __instance]);
    }

    private static void Joining(object __instance, object __0, out bool __state) => __state = !In(__instance, __0);

    // The release can still be refused, so an object that comes back needs its stream again.
    private static void Joined(object __instance, object __0, bool __state)
    {
        if (__state && HandingOver(__instance) && In(__instance, __0) && Get(__0, "isOwner") is false) _add.Invoke(null, [__0, __instance]);
    }
}
