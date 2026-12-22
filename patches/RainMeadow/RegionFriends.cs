using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class RegionFriends() : MeadowPatch(80)
{
    private const string Entity = "<>4__this";
    private static FieldInfo _known = null!;
    private static MethodInfo _newer = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var entity = target.GetType("RainMeadow.OnlineEntity", true)!;
        var resource = target.GetType("RainMeadow.OnlineResource", true)!;
        _known = AccessTools.DeclaredField(target.GetType("RainMeadow.OnlineManager", true)!, "recentEntities")
            ?? throw new MissingFieldException("RainMeadow.OnlineManager", "recentEntities");
        _newer = Method(target.GetType("RainMeadow.EventMath", true)!, "IsNewer", typeof(ushort), typeof(ushort));
        var code = PatchProcessor.GetOriginalInstructions(Method(entity, "OnLeftResource", resource));
        int later = code.FindIndex(i => i.operand is MethodInfo { Name: "RunDeferred" });
        if (later < 2 || code[later - 2].opcode != OpCodes.Ldftn || code[later - 2].operand is not MethodInfo forget ||
            forget.DeclaringType!.GetField(Entity)?.FieldType != entity ||
            !PatchProcessor.GetOriginalInstructions(forget).Any(i => i.operand is MethodInfo { Name: "Deregister" }))
            throw new InvalidOperationException("The way Rain Meadow forgets objects has changed.");
        var arrive = Method(resource, "OnNewRemoteEntity", target.GetType("RainMeadow.OnlineEntity+EntityDefinition", true)!,
            target.GetType("RainMeadow.OnlineEntity+EntityState", true)!);
        harmony.Patch(forget, prefix: new HarmonyMethod(typeof(RegionFriends), nameof(StillGone)));
        harmony.Patch(arrive, prefix: new HarmonyMethod(typeof(RegionFriends), nameof(StartOver)));
    }

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);

    private static object? Known(object? id) => _known.GetValue(null) is IDictionary known && id != null ? known[id] : null;

    // The object can be back, or replaced by a new copy with its ID, before this delayed call runs.
    private static bool StillGone(object __instance)
    {
        var entity = Get(__instance, Entity);
        return Get(entity, "primaryResource") == null && Get(entity, "isPending") is false &&
            ReferenceEquals(Known(Get(entity, "id")), entity);
    }

    // A creature that is reused in the next region keeps an AI for the old one, so it starts over as a new copy.
    private static void StartOver(object __instance, object __0)
    {
        if (Known(Get(__0, "entityId")) is not { } entity || Get(entity, "isPending") is true || Get(Get(entity, "owner"), "isMe") is true) return;
        var last = Get(entity, "primaryResource");
        if (last != null)
        {
            if (ReferenceEquals(last, __instance) || !ReferenceEquals(Get(entity, "currentlyJoinedResource"), last) ||
                Call(last, "IsSibling", __instance) is not true || Call(Get(_known.DeclaringType!, "lobby")!, "PlayerFromId", Get(__0, "owner")) == null ||
                Get(last, "registeredEntities") is not IDictionary registered || registered[Get(entity, "id")!] is not { } old ||
                _newer.Invoke(null, [Get(old, "version"), Get(__0, "version")]) is true) return;
            Call(last, "EntityLeftResource", entity);
        }
        Call(entity, "Deregister");
    }
}
