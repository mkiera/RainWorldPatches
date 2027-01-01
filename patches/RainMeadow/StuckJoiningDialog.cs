using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class StuckJoiningDialog() : MeadowPatch(120)
{
    protected override void Install(Harmony harmony, Assembly target)
    {
        var menu = target.GetType("RainMeadow.UI.Menus.LobbySelectMenu", true)!;
        var manager = Type.GetType("ProcessManager, Assembly-CSharp", true)!;
        var joined = AccessTools.DeclaredMethod(menu, "OnLobbyJoined", [typeof(bool), typeof(string)]);
        var request = AccessTools.Field(manager, "_showDialogQueue")?.FieldType.GetGenericArguments().SingleOrDefault();
        if (joined == null || AccessTools.Field(menu, "joiningDialog") == null || AccessTools.Field(request, "Dialog") == null ||
            AccessTools.Field(manager, "dialogStack") == null)
            throw new InvalidOperationException("Rain Meadow's join dialog has changed.");
        harmony.Patch(joined, prefix: new HarmonyMethod(typeof(StuckJoiningDialog), nameof(Forget)));
    }

    // Meadow closes the dialog here, but the game would still open a closed dialog that waits for the menu to fade in.
    private static void Forget(object __instance)
    {
        if (Get(__instance, "joiningDialog") is not { } dialog || Get(__instance, "manager") is not { } manager) return;
        (Get(manager, "dialogStack") as IList)?.Remove(dialog);
        var queue = Get(manager, "_showDialogQueue")!;
        var waiting = Items(queue).ToList();
        if (waiting.RemoveAll(request => ReferenceEquals(Get(request, "Dialog"), dialog)) == 0) return;
        Call(queue, "Clear");
        foreach (var request in waiting) Call(queue, "Enqueue", request);
    }
}
