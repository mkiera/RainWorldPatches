using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class StaleStoryMenu() : MeadowPatch(65)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var method = AccessTools.DeclaredMethod(meadow, "ProcessManager_PostSwitchMainProcess")
            ?? throw new MissingMethodException(meadow.FullName, "ProcessManager_PostSwitchMainProcess");
        harmony.Patch(method, transpiler: new HarmonyMethod(typeof(StaleStoryMenu), nameof(Redirect)));
    }

    private static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions,
        MethodBase original, ILGenerator generator)
    {
        var target = original.DeclaringType!.Assembly;
        var story = AccessTools.Field(target.GetType("RainMeadow.RainMeadow+Ext_ProcessID", true), "StoryMenu");
        var lobby = AccessTools.Field(target.GetType("RainMeadow.OnlineManager", true), "lobby");
        if (story == null || lobby == null || original.IsStatic || original.GetParameters().Length != 3 ||
            original.GetParameters()[2].ParameterType != story.FieldType ||
            AccessTools.Field(story.FieldType, "MainMenu") is not { } main)
            throw new InvalidOperationException("Rain Meadow's Story menu switch changed.");

        // A disconnect can clear the lobby between the request and menu construction.
        var code = instructions.ToList();
        var resume = generator.DefineLabel();
        code[0].labels.Add(resume);
        code.InsertRange(0, [
            new(OpCodes.Ldarg_3), new(OpCodes.Ldsfld, story), new(OpCodes.Bne_Un, resume),
            new(OpCodes.Ldsfld, lobby), new(OpCodes.Brtrue, resume),
            new(OpCodes.Ldsfld, main), new(OpCodes.Starg_S, (byte)3)
        ]);
        return code;
    }
}
