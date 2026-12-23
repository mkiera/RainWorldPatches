using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class DirectConnectWarning() : MeadowPatch(109)
{
    private const string Dialog = "<>4__this";

    protected override void Install(Harmony harmony, Assembly target)
    {
        var dialog = target.GetType("RainMeadow.UI.Dialogs.NotLocalDialog", true)!;
        var buttons = PatchProcessor.GetOriginalInstructions(dialog.GetConstructors().Single())
            .Where(i => i.opcode == OpCodes.Ldftn).Select(i => (MethodInfo)i.operand).ToList();
        var yes = buttons.Where(b => Uses(b, "OnConfirm")).ToList();
        if (buttons.Count != 2 || yes.Count != 1 || buttons.Count(b => Uses(b, "StopSideProcess")) != 1 || Uses(yes[0], "StopSideProcess") ||
            yes[0].DeclaringType!.GetField(Dialog)?.FieldType != dialog)
            throw new InvalidOperationException("Rain Meadow's Direct Connect warning has changed.");
        harmony.Patch(yes[0], prefix: new HarmonyMethod(typeof(DirectConnectWarning), nameof(Close)));
    }

    private static bool Uses(MethodInfo button, string member) =>
        PatchProcessor.GetOriginalInstructions(button).Any(i => i.operand is MemberInfo used && used.Name == member);

    private static void Close(object __instance)
    {
        var dialog = Get(__instance, Dialog)!;
        Call(Get(dialog, "manager")!, "StopSideProcess", dialog);
    }
}
