using System.Reflection;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public sealed class UnlockNotice() : MeadowPatch(124)
{
    private static object[] _menus = [];
    private static Func<bool> _dlc = null!;
    private static FieldInfo _text = null!, _destination = null!, _notice = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var meadow = target.GetType("RainMeadow.RainMeadow", true)!;
        var change = AccessTools.DeclaredMethod(meadow, "ProcessManager_PostSwitchMainProcess")
            ?? throw new MissingMethodException(meadow.FullName, "ProcessManager_PostSwitchMainProcess");
        if (change.GetParameters() is not { Length: 3 } args || change.IsStatic)
            throw new InvalidOperationException("Rain Meadow's process switch changed.");
        var manager = args[1].ParameterType;
        var process = args[2].ParameterType;
        var game = manager.Assembly;
        _dlc = (Func<bool>)(AccessTools.PropertyGetter(game.GetType("ModManager", true), "DLCShared")
            ?? throw new MissingMethodException("ModManager", "get_DLCShared")).CreateDelegate(typeof(Func<bool>));
        _text = Field(manager, "specialUnlockText", typeof(string));
        _destination = Field(manager, "specialUnlockDestination", process);
        _menus = target.GetType("RainMeadow.RainMeadow+Ext_ProcessID", true)!
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == process).Select(field => field.GetValue(null)).ToArray();
        // This stays null until a DLC that uses it is on.
        _notice = Field(game.GetType("DLCSharedEnums+ProcessID", true)!, "SpecialUnlock", process);
        if (_menus.Length == 0) throw new InvalidOperationException("Rain Meadow's menus changed.");
        // Late Story start can turn a switch to the game into one to the Story menu.
        harmony.Patch(change, prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(UnlockNotice), nameof(ShowFirst)).MakeGenericMethod(process))
            { priority = Priority.Last });
    }

    private static FieldInfo Field(Type type, string name, Type value) =>
        AccessTools.DeclaredField(type, name) is { } field && field.FieldType == value ? field : throw new MissingFieldException(type.FullName, name);

    protected override void Cleanup() => _menus = [];

    // The game replaces the requested menu with the notice, but only after Rain Meadow has built that menu.
    private static void ShowFirst<TId>(object __1, ref TId __2) where TId : class
    {
        if (!_dlc() || _text.GetValue(__1) is not string { Length: > 0 } ||
            _notice.GetValue(null) is not TId notice || !_menus.Contains(__2)) return;
        _destination.SetValue(__1, __2);
        __2 = notice;
    }
}
