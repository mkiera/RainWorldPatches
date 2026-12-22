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

    protected override void Install(Harmony harmony, Assembly target)
    {
        var entity = target.GetType("RainMeadow.OnlineEntity", true)!;
        _known = AccessTools.DeclaredField(target.GetType("RainMeadow.OnlineManager", true)!, "recentEntities")
            ?? throw new MissingFieldException("RainMeadow.OnlineManager", "recentEntities");
        var code = PatchProcessor.GetOriginalInstructions(AccessTools.DeclaredMethod(entity, "OnLeftResource"));
        int later = code.FindIndex(i => i.operand is MethodInfo { Name: "RunDeferred" });
        if (later < 2 || code[later - 2].opcode != OpCodes.Ldftn || code[later - 2].operand is not MethodInfo forget ||
            forget.DeclaringType!.GetField(Entity)?.FieldType != entity ||
            !PatchProcessor.GetOriginalInstructions(forget).Any(i => i.operand is MethodInfo { Name: "Deregister" }))
            throw new InvalidOperationException("The way Rain Meadow forgets objects has changed.");
        harmony.Patch(forget, prefix: new HarmonyMethod(typeof(RegionFriends), nameof(StillGone)));
    }

    // The object can join its next region before this delayed call runs.
    private static bool StillGone(object __instance)
    {
        var entity = Get(__instance, Entity);
        return Get(entity, "primaryResource") == null && Get(entity, "isPending") is false &&
            _known.GetValue(null) is IDictionary known && ReferenceEquals(known[Get(entity, "id")!], entity);
    }
}
