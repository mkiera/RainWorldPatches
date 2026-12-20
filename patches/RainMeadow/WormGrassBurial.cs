using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public sealed class WormGrassBurial() : PeerPatch(51)
{
    private static WormGrassBurial? current;
    private readonly Dictionary<object, (object Sender, object Player, int Room, uint Start)> pending = new();

    protected override void InstallHooks(Harmony harmony, Assembly target)
    {
        current = this;
        harmony.Patch(AccessTools.DeclaredMethod(target.GetType("RainMeadow.RainMeadow", true), "WormGrassPatch_InteractWithCreature"),
            prefix: new HarmonyMethod(typeof(WormGrassBurial), nameof(Before)),
            postfix: new HarmonyMethod(typeof(WormGrassBurial), nameof(After)));
    }

    protected override void Reset() => pending.Clear();

    private static void Before(object __2, out bool __state) =>
        __state = current is { Ready: true } && Get(__2, "creature") is { } player &&
            player.GetType().FullName == "Player" && Get(player, "slatedForDeletetion") is false;

    private static void After(object __1, object __2, bool __state)
    {
        if (!__state || current is not { Ready: true } patch ||
            Get(__2, "creature") is not { } player || Get(player, "slatedForDeletetion") is not true ||
            Get(player, "dead") is not true || patch.Online(Get(player, "abstractCreature")) is not { } avatar ||
            Get(avatar, "isAvatar") is not true || Get(avatar, "isMine") is not true ||
            Get(Get(Get(__1, "wormGrass"), "room"), "abstractRoom") is not { } room ||
            Get(room, "index") is not int index || Get(avatar, "currentlyJoinedResource") is not { } session ||
            Get(session, "absroom") != room) return;

        foreach (var peer in Items(Get(session, "participants")))
            if (peer != patch.Me && patch.Supports(peer))
                patch.Send(peer, writer =>
                {
                    patch.WriteEntity(writer, avatar);
                    writer.Write(index);
                });
    }

    protected override void Receive(object sender, BinaryReader reader)
    {
        var avatar = ReadEntity(reader);
        int index = reader.ReadInt32();
        if (avatar == null || reader.BaseStream.Position != reader.BaseStream.Length ||
            Get(avatar, "owner") != sender || Get(avatar, "isAvatar") is not true ||
            Get(avatar, "realizedCreature") is not { } player || player.GetType().FullName != "Player" ||
            Get(Get(Get(player, "room"), "abstractRoom"), "index") as int? != index) return;

        // Meadow's death update can arrive after the burial notice.
        pending[avatar] = (sender, player, index, Clock);
    }

    protected override void Tick()
    {
        if (pending.Count == 0) return;
        foreach (var avatar in pending.Keys.ToArray())
        {
            var (sender, player, room, start) = pending[avatar];
            bool same = Supports(sender) && Get(avatar, "owner") == sender && Get(avatar, "isMine") is false &&
                Get(avatar, "realizedCreature") == player && Get(player, "slatedForDeletetion") is false &&
                Get(Get(Get(player, "room"), "abstractRoom"), "index") as int? == room;
            if (same && Get(player, "dead") is not true && Clock - start < 40) continue;
            pending.Remove(avatar);
            if (same && Get(player, "dead") is true) Call(player, "Destroy");
        }
    }
}
