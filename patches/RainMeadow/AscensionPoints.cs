using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class AscensionPoints() : MeadowPatch(107)
{
    private static MethodInfo isLocal = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var hooks = target.GetType("RainMeadow.RainMeadow+<>c", true)!;
        var ascend = AccessTools.GetDeclaredMethods(hooks).Where(m => m.Name.StartsWith("<Player_ClassMechanicsSaint>", StringComparison.Ordinal)
            && m.ReturnType == typeof(void) && m.GetParameters().Length == 2).ToList();
        if (ascend.Count != 1) throw new MissingMethodException(hooks.FullName, "Player_ClassMechanicsSaint");
        harmony.Patch(ascend[0], transpiler: new HarmonyMethod(typeof(AscensionPoints), nameof(KeepKillTag)));
    }

    // The kill tag set here already makes the creature's owner give the points to everyone.
    private static IEnumerable<CodeInstruction> KeepKillTag(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var scores = code.Where(i => i.operand is MethodInfo { Name: "AddSandboxScore" }).ToList();
        var local = code.Where(i => i.operand is MethodInfo { Name: "IsLocal" }).ToList();
        if (scores.Count != 2 || local.Count != 1 || !code.Any(i => i.operand is MethodInfo { Name: "SetKillTag" }))
            throw new InvalidOperationException("Rain Meadow's Drown ascension has changed.");
        isLocal = (MethodInfo)local[0].operand;
        local[0].operand = AccessTools.Method(typeof(AscensionPoints), nameof(Concerns));
        code.Insert(code.IndexOf(local[0]), new(OpCodes.Ldarg_2));
        foreach (var score in scores)
        {
            score.opcode = OpCodes.Pop;
            score.operand = null;
            code.Insert(code.IndexOf(score) + 1, new(OpCodes.Pop));
        }
        return code;
    }

    // The copy of Saint in the owner's game can kill the creature before Saint's own game reports it.
    private static bool Concerns(object saint, object target) => IsLocal(saint) || IsLocal(target);
    private static bool IsLocal(object thing) => (bool)isLocal.Invoke(null, [thing]);
}
