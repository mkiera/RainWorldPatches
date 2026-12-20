using System.Reflection;
using HarmonyLib;
using RainWorldCompanion.LiveProtocol;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

public abstract class PeerPatch(int number) : MeadowPatch(number), IPeerModPatch
{
    private readonly List<object> _peers = new();
    protected object? Lobby => PeerNetwork.Lobby;
    protected object? Me => PeerNetwork.Me;
    protected object? Host => PeerNetwork.Host;
    protected bool IsHost => Me != null && Me == Host;
    protected uint Clock => PeerNetwork.Clock;
    protected IReadOnlyList<object> Peers => _peers;
    protected bool Everyone => _peers.Count > 0 && _peers.Count == PeerNetwork.RemoteCount && Supports(Host);
    protected virtual bool Ready => _peers.Count > 0;
    public bool HasCompatiblePeers => Ready;
    protected bool Supports(object? player) => player != null && (player == Me || _peers.Exists(p => p == player));

    protected sealed override void Install(Harmony harmony, Assembly target)
    {
        InstallHooks(harmony, target);
        PeerNetwork.Add(this, target);
    }

    protected sealed override void Cleanup()
    {
        PeerNetwork.Remove(this);
        Clear();
    }

    protected virtual void InstallHooks(Harmony harmony, Assembly target) { }
    protected virtual void Reset() { }
    protected virtual void Tick() { }
    protected virtual void Receive(object sender, BinaryReader reader) { }

    internal void Clear()
    {
        _peers.Clear();
        Reset();
    }

    internal void Refresh(IEnumerable<PeerConnection> connections)
    {
        _peers.Clear();
        foreach (var connection in connections)
            if (connection.Supports(Definition.Number, Definition.Revision)) _peers.Add(connection.Player);
    }

    internal void Update() => Tick();
    internal void Read(object sender, BinaryReader reader) => Receive(sender, reader);
    protected object? Online(object? apo) => PeerNetwork.Objects?.Find(apo);

    protected void WriteEntity(BinaryWriter writer, object onlineEntity)
    {
        var id = Get(onlineEntity, "id");
        if (Get(id, "type") is not (byte)2) throw new InvalidDataException();
        writer.Write((ushort)Get(id, "originalOwner")!);
        writer.Write((int)Get(id, "id")!);
    }

    protected object? ReadEntity(BinaryReader reader) => PeerNetwork.Resolve(reader.ReadUInt16(), reader.ReadInt32());

    protected bool Send(object to, Action<BinaryWriter> write, bool reliable = true) =>
        Ready && PeerNetwork.Send(this, to, write, reliable);

    protected void Broadcast(Action<BinaryWriter> write, bool reliable = true)
    {
        foreach (var peer in _peers) Send(peer, write, reliable);
    }
}
