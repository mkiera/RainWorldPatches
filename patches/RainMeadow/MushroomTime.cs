using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class MushroomTime() : MeadowPatch(85)
{
    private static Type manager = null!, story = null!;
    private static MethodInfo blend = null!;
    private static WeakReference? game;
    private static int sent, left;

    protected override void Install(Harmony harmony, Assembly target)
    {
        manager = target.GetType("RainMeadow.OnlineManager", true)!;
        story = target.GetType("RainMeadow.StoryGameMode", true)!;
        var update = AccessTools.DeclaredMethod(target.GetType("RainMeadow.RainMeadow", true)!, "RainWorldGame_Update1");
        var state = target.GetType("RainMeadow.StoryLobbyData+State", true)!;
        var read = AccessTools.DeclaredMethod(state, "ReadTo");
        if (update?.GetParameters() is not { Length: 2 } args || args[1].ParameterType.Name != "RainWorldGame" || read == null ||
            AccessTools.Field(state, "mushroomCounter")?.FieldType != typeof(int) || AccessTools.Field(state, "isInGame")?.FieldType != typeof(bool))
            throw new InvalidOperationException("Rain Meadow's shared mushroom time has changed.");
        var player = args[1].ParameterType.Assembly.GetType("Player", true)!;
        if (AccessTools.Field(player, "mushroomCounter")?.FieldType != typeof(int) || AccessTools.Field(player, "mushroomEffect")?.FieldType != typeof(float))
            throw new MissingFieldException(player.FullName, "mushroomCounter");
        blend = AccessTools.Method(player.Assembly.GetType("RWCustom.Custom", true)!, "LerpAndTick",
            [typeof(float), typeof(float), typeof(float), typeof(float)]) ?? throw new MissingMethodException("RWCustom.Custom", "LerpAndTick");
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(MushroomTime), nameof(Tick)));
        harmony.Patch(read, postfix: new HarmonyMethod(typeof(MushroomTime), nameof(ReadHost)));
    }

    protected override void Cleanup()
    {
        game = null;
        sent = left = 0;
    }

    private static object? Lobby => Get(manager, "lobby");

    // A slugcat's own update counts the mushroom down, and the game stops running that once the body is gone.
    private static void Tick(object __1)
    {
        if (!story.IsInstanceOfType(Get(Lobby, "gameMode"))) return;
        if (left > 0) left--;
        foreach (var body in Items(Get(__1, "Players")).Select(p => Get(p, "realizedCreature")))
        {
            if (body == null || Get(body, "slatedForDeletetion") is not true) continue;
            int time = (int)Get(body, "mushroomCounter")!;
            float effect = (float)Get(body, "mushroomEffect")!;
            if (time > 0) Set(body, "mushroomCounter", time - 1);
            Set(body, "mushroomEffect", blend.Invoke(null, time > 0 ? [effect, 1f, 0.05f, 0.025f] : [effect, 0f, 0.025f, 1f / 70f]));
        }
    }

    // A host without this fix keeps sending the same time, so the guest counts it down and adds only what is new.
    private static void ReadHost(object __instance)
    {
        if (Get(__instance, "isInGame") is not true || Lobby is not { } lobby ||
            Get(Get(Get(manager, "instance"), "manager"), "currentMainLoop") is not { } current || current.GetType().Name != "RainWorldGame") return;
        int time = (int)Get(__instance, "mushroomCounter")!;
        bool gone = HostGone(lobby);
        if (!ReferenceEquals(game?.Target, current))
        {
            game = new WeakReference(current);
            left = gone ? 0 : time;
        }
        else if (!gone || time < sent) left = time;
        else left += time - sent;
        sent = time;
        if (!gone) return;
        foreach (var body in Items(Get(current, "Players")).Select(p => Get(p, "realizedCreature")))
            if (body != null) Set(body, "mushroomCounter", left);
    }

    private static bool HostGone(object lobby)
    {
        foreach (System.Collections.DictionaryEntry client in (System.Collections.IDictionary)Get(lobby, "clientSettings")!)
            if (ReferenceEquals(client.Key, Get(lobby, "owner")))
                return Items(Get(client.Value, "avatars")).FirstOrDefault() is not { } id ||
                    Get(Call(id, "FindEntity", true), "abstractCreature") is not { } creature || Get(Get(creature, "state"), "dead") is true;
        return true;
    }
}
