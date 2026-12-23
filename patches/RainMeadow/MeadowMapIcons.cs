using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MeadowMapIcons() : MeadowPatch(111)
{
    private static ConstructorInfo _icon = null!;
    private static FieldInfo _icons = null!, _map = null!, _avatar = null!, _objects = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var hud = target.GetType("RainMeadow.MeadowHud", true)!;
        var icon = target.GetType("RainMeadow.MeadowHud+MeadowMapIndicator", true)!;
        _icons = Field(hud, "mapIndicators");
        _map = Field(icon, "map");
        _avatar = Field(icon, "avatar");
        _objects = Field(_map.FieldType, "mapObjects");
        _icon = AccessTools.DeclaredConstructor(icon, [_map.FieldType, _avatar.FieldType, hud])
            ?? throw new MissingMethodException(icon.FullName, ".ctor");
        var update = AccessTools.DeclaredMethod(hud, "UpdateAvatars", []) ?? throw new MissingMethodException(hud.FullName, "UpdateAvatars");
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(MeadowMapIcons), nameof(FollowMap)));
    }

    private static FieldInfo Field(Type type, string name) =>
        AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);

    // The game makes a new map in each region and destroys the icons with the old one.
    private static void FollowMap(object __instance)
    {
        var map = Get(Get(__instance, "hud"), "map");
        if (map == null) return;
        var icons = (IList)_icons.GetValue(__instance);
        for (int i = 0; i < icons.Count; i++)
        {
            if (ReferenceEquals(_map.GetValue(icons[i]), map)) continue;
            icons[i] = _icon.Invoke([map, _avatar.GetValue(icons[i]), __instance]);
            ((IList)_objects.GetValue(map)).Add(icons[i]);
        }
    }
}
