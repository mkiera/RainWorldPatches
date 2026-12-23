using System.Reflection;
using System.Text;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MeadowModeProgress() : MeadowPatch(112)
{
    private static Type _manager = null!, _mode = null!, _progression = null!;
    private static MethodInfo _serialize = null!, _error = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var mod = target.GetType("RainMeadow.RainMeadow", true)!;
        _manager = target.GetType("RainMeadow.OnlineManager", true)!;
        _mode = target.GetType("RainMeadow.MeadowGameMode", true)!;
        _progression = target.GetType("RainMeadow.MeadowProgression", true)!;
        var data = AccessTools.DeclaredField(_progression, "progressionData") ?? throw new MissingFieldException(_progression.Name, "progressionData");
        if (AccessTools.DeclaredProperty(_progression, "SaveLocation") == null)
            throw new MissingMemberException(_progression.Name, "SaveLocation");
        // The attribute names the copy of Newtonsoft.Json that Rain Meadow loaded.
        var json = data.FieldType.GetCustomAttributesData().Single(a => a.AttributeType.Name == "JsonObjectAttribute").AttributeType.Assembly;
        _serialize = Method(json.GetType("Newtonsoft.Json.JsonConvert", true)!, "SerializeObject", typeof(object));
        _error = Method(mod, "Error", typeof(object), typeof(string), typeof(string));
        var save = new HarmonyMethod(typeof(MeadowModeProgress), nameof(Save));
        harmony.Patch(AccessTools.DeclaredMethod(mod, "Futile_OnApplicationQuit") ??
            throw new MissingMethodException(mod.Name, "Futile_OnApplicationQuit"), prefix: save);
        harmony.Patch(Method(_manager, "LeaveLobby"), prefix: save);
    }

    private static MethodInfo Method(Type type, string name, params Type[] args) =>
        AccessTools.DeclaredMethod(type, name, args) ?? throw new MissingMethodException(type.FullName, name);

    private static void Save()
    {
        try
        {
            // A normal exit has saved and emptied the avatar list before the lobby is left.
            var mode = Get(Get(_manager, "lobby"), "gameMode");
            if (!_mode.IsInstanceOfType(mode) || Get(Items(Get(mode, "avatars")).FirstOrDefault(), "apo") is not { } avatar ||
                Get(_progression, "progressionData") is not { } progress) return;
            Set(Get(progress, "currentCharacterProgress")!, "saveLocation", Get(avatar, "pos"));
            var text = (string)_serialize.Invoke(null, [progress]);
            var path = (string)Get(_progression, "SaveLocation")!;
            OnlineSlotWriter.Write(Path.GetDirectoryName(path)!, Path.GetFileName(path), Encoding.UTF8.GetBytes(text), false);
        }
        catch (Exception error) { _error.Invoke(null, [error, nameof(MeadowModeProgress), nameof(Save)]); }
    }
}
