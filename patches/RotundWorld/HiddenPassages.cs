using System.Reflection;
using HarmonyLib;
using RainWorldCompanion.LiveProtocol;
using RainWorldCompanion.PatchPack;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.RotundWorld;

public sealed class HiddenPassages : IModPatch, IDisposable
{
    private static readonly string[] Stores =
        ["StoredCorn", "StoredStumps", "P1food", "P2food", "P3food", "P4food", "P5food", "P6food", "P7food", "P8food"];
    private readonly Harmony _harmony = new("rwcompanion.rotundworld.hidden-passages");

    public PatchDefinition Definition { get; } = PatchManifest.Read(typeof(HiddenPassages).Assembly).Single();

    public IDisposable Apply(Assembly target)
    {
        var passages = target.GetType("RotundWorld.patch_Misc+EnumExt_MyMod", true)!;
        if (Stores.FirstOrDefault(name => EnumValue(Get(passages, name)) != name) is { } missing)
            throw new MissingFieldException(passages.FullName, missing);
        var tracker = Type.GetType("WinState+IntegerTracker, Assembly-CSharp", true)!;
        var shown = AccessTools.DeclaredPropertyGetter(tracker, "AnyProgressToShow")
            ?? throw new MissingMethodException(tracker.FullName, "AnyProgressToShow");
        _harmony.Patch(shown, postfix: new HarmonyMethod(typeof(HiddenPassages), nameof(Hide)));
        return this;
    }

    // These passages store food and have no picture. Rotund World hides them by their numbers, which Meadow changes when it copies the host's progress.
    private static void Hide(object __instance, ref bool __result)
    {
        if (__result && Stores.Contains(EnumValue(Get(__instance, "ID")))) __result = false;
    }

    public void Dispose() => _harmony.UnpatchSelf();
}
