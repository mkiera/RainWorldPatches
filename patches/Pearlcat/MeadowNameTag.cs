using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RainWorldCompanion.LiveProtocol;
using RainWorldCompanion.PatchPack;
using RWCompanion.Mod;
using UnityEngine;

namespace RWCompanion.Pearlcat;

public sealed class MeadowNameTag : IModPatch, IDisposable
{
    private readonly Harmony _harmony = new("rwcompanion.pearlcat.meadow-name-tag");
    private static MethodInfo? _module;

    public PatchDefinition Definition { get; } = PatchManifest.Read(typeof(MeadowNameTag).Assembly).Single();

    public IDisposable Apply(Assembly target)
    {
        var hud = GameAccess.FindType("RainMeadow.PlayerSpecificOnlineHud");
        if (hud?.Assembly.ManifestModule.ModuleVersionId.ToString() is not
            ("eb0c17cd-0935-4a35-839d-f843120d01cb" or "35eb6b55-7290-466b-bab2-f6f6ec618f10"))
            throw new NotSupportedException("Requires Workshop Rain Meadow 1.17.1 or 1.17.2.");
        var init = target.GetType("Pearlcat.MeadowCompat", true)!.GetMethod("InitCompat");
        _module = target.GetType("Pearlcat.ModuleManager", true)!.GetMethod("TryGetPearlcatModule")
            ?? throw new MissingMethodException("TryGetPearlcatModule");
        try
        {
            _harmony.Patch(init, transpiler: new HarmonyMethod(typeof(MeadowNameTag), nameof(RemoveOldHook)));
            _harmony.Patch(hud.GetMethod("GetTargetDrawPos"), postfix: new HarmonyMethod(typeof(MeadowNameTag), nameof(RaiseTag)));
            return this;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static IEnumerable<CodeInstruction> RemoveOldHook(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var marker = code.FindIndex(i => i.Is(OpCodes.Ldstr, "OnPlayerSpecificOnlineHudUpdate"));
        if (marker >= 0)
        {
            var index = code.FindIndex(marker, i => i.opcode == OpCodes.Newobj);
            if (index >= 0 && code[index].operand is ConstructorInfo ctor
                && ctor.DeclaringType?.FullName == "MonoMod.RuntimeDetour.Hook"
                && ctor.GetParameters().Length == 2 && code[index + 1].opcode == OpCodes.Pop)
            {
                // Consume the two MethodInfos without installing the obsolete Update hook.
                code[index].opcode = OpCodes.Pop;
                code[index].operand = null;
                return code;
            }
        }
        throw new InvalidOperationException("Pearlcat HUD hook changed.");
    }

    private static void RaiseTag(object __instance, ref (Vector2 pos, Vector2 dir)? __result)
    {
        if (__result is not { } draw || _module == null) return;
        var creature = GameAccess.Get(__instance, "abstractPlayer");
        var player = GameAccess.Get(creature, "realizedCreature");
        if (!_module.GetParameters()[0].ParameterType.IsInstanceOfType(player)) return;
        var args = new[] { player, null };
        if (_module.Invoke(null, args) is not true || GameAccess.Get(args[1], "ActivePearl") == null) return;
        var camera = GameAccess.Get(__instance, "camera");
        if (camera == null || GameAccess.Get(creature, "Room") != GameAccess.Get(GameAccess.Get(camera, "room"), "abstractRoom")) return;
        var point = GameAccess.Get(GameAccess.Get(player, "firstChunk"), "pos");
        if (point is Vector2 pos && GameAccess.Call(camera, "PositionCurrentlyVisible", pos, 10f, true) is true)
            __result = (new Vector2(draw.pos.x, draw.pos.y + 50f), draw.dir);
    }

    public void Dispose()
    {
        _harmony.UnpatchSelf();
        _module = null;
    }
}
