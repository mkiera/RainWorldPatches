using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class StoreLanguage() : MeadowPatch(86)
{
    private static FieldInfo itemName = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var button = target.GetType("RainMeadow.BaseStoreButton", true)!;
        itemName = AccessTools.DeclaredField(button, "itemName") ?? throw new MissingFieldException(button.FullName, "itemName");
        harmony.Patch(AccessTools.GetDeclaredConstructors(button, false).Single(),
            transpiler: new HarmonyMethod(typeof(StoreLanguage), nameof(KeepEnglish)));
        foreach (string store in new[] { "DrownStoreOverlay+ArenaItemButton", "HolidayStoreOverlay+HolidayItemButton" })
            harmony.Patch(AccessTools.DeclaredMethod(target.GetType("RainMeadow." + store, true)!, "UpdateText"),
                transpiler: new HarmonyMethod(typeof(StoreLanguage), nameof(TranslateLabel)));
    }

    // Both stores compare this name with the English item names to decide what to sell.
    private static IEnumerable<CodeInstruction> KeepEnglish(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int save = code.FindIndex(i => i.StoresField(itemName));
        if (save < 1 || code[save - 1].operand is not MethodInfo { Name: "Translate" } translate || translate.GetParameters().Length != 1)
            throw new InvalidOperationException("Rain Meadow's store buttons have changed.");
        code[save - 1].opcode = OpCodes.Call;
        code[save - 1].operand = AccessTools.Method(typeof(StoreLanguage), nameof(Name));
        return code;
    }

    private static IEnumerable<CodeInstruction> TranslateLabel(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var names = code.Where(i => i.LoadsField(itemName)).ToList();
        if (names.Count == 0) throw new InvalidOperationException("Rain Meadow's store labels have changed.");
        foreach (var name in names)
        {
            name.opcode = OpCodes.Call;
            name.operand = AccessTools.Method(typeof(StoreLanguage), nameof(Label));
        }
        return code;
    }

    private static string Name(object menu, string name) => name;
    private static string Label(object button) => (string)Call(Get(button, "menu")!, "Translate", itemName.GetValue(button))!;
}
