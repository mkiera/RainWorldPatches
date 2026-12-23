using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CarriedHostFood() : MeadowPatch(97)
{
    private static Type manager = null!, story = null!;
    private static MethodInfo clamp = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var save = Type.GetType("SaveState, Assembly-CSharp", true)!;
        clamp = AccessTools.DeclaredMethod(save.Assembly.GetType("RWCustom.Custom", true)!, "IntClamp", [typeof(int), typeof(int), typeof(int)])
            ?? throw new MissingMethodException("RWCustom.Custom", "IntClamp");
        var end = AccessTools.DeclaredMethod(save, "SessionEnded") ?? throw new MissingMethodException(save.FullName, "SessionEnded");
        if (end.GetParameters() is not { Length: 3 } args || args[0].ParameterType.Name != "RainWorldGame")
            throw new InvalidOperationException("The game's end of a cycle has changed.");
        harmony.Patch(end, transpiler: new HarmonyMethod(typeof(CarriedHostFood), nameof(CountSharedFood)));
    }

    private static IEnumerable<CodeInstruction> CountSharedFood(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int at = code.FindIndex(i => i.Calls(clamp));
        while (at >= 0 && !(code[at].opcode == OpCodes.Ldfld && code[at].operand is FieldInfo { Name: "food" })) at--;
        if (at < 0 || code.Count(i => i.Calls(clamp)) != 1)
            throw new InvalidOperationException("The game's food at the end of a cycle has changed.");
        code.InsertRange(at + 1,
        [
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(CarriedHostFood), nameof(SharedFood)))
        ]);
        return code;
    }

    // The game counts food on the slugcat's body, which is not loaded off screen. The first player always holds the shared food.
    private static int SharedFood(int counted, object game) =>
        counted == 0 && story.IsInstanceOfType(Get(Get(manager, "lobby"), "gameMode")) &&
        Get(game, "Players") is IList { Count: > 0 } players && Get(Get(players[0], "state"), "foodInStomach") is int food ? food : counted;
}
