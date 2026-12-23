using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class CorpseKarma() : MeadowPatch(99)
{
    private static Type mods = null!;

    protected override void Install(Harmony harmony, Assembly target)
    {
        var creature = Type.GetType("AbstractCreature, Assembly-CSharp", true)!;
        mods = creature.Assembly.GetType("ModManager", true)!;
        var online = target.GetType("RainMeadow.OnlineCreature", true)!;
        var copy = AccessTools.DeclaredMethod(online, "AbstractCreatureFromString");
        var load = AccessTools.DeclaredMethod(creature.Assembly.GetType("CreatureState", true)!, "LoadFromString", [typeof(string[])]);
        if (copy?.ReturnType != creature || copy.GetParameters() is not { Length: 3 } args || args[1].ParameterType != typeof(string) ||
            AccessTools.DeclaredField(creature, "RemovedKarma")?.FieldType != typeof(int) || load == null ||
            !PatchProcessor.GetOriginalInstructions(load).Any(i => i.operand is MethodInfo { Name: "extractKarma" }))
            throw new InvalidOperationException("The karma of dead creatures has changed.");
        harmony.Patch(copy, postfix: new HarmonyMethod(typeof(CorpseKarma), nameof(KeepKarma)));
    }

    // The game takes one karma off a dead creature each time it reads one. That is for the night, not for another player's copy.
    private static void KeepKarma(object? __result, string __1)
    {
        if (__result == null || Get(mods, "MSC") is not true || Get(Get(__result, "state"), "dead") is not true) return;
        var removed = Regex.Match(__1, "<c[AB]>ExtractKarma<cC>(\\d+)");
        Set(__result, "RemovedKarma", removed.Success ? int.Parse(removed.Groups[1].Value, CultureInfo.InvariantCulture) : 0);
    }
}
