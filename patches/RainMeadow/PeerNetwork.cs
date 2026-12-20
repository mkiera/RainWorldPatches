using System.Collections;
using System.Reflection;
using HarmonyLib;
using static RWCompanion.Mod.GameAccess;

namespace RWCompanion.Patches.RainMeadow;

internal static class PeerNetwork
{
    private static readonly Dictionary<int, PeerPatch> Patches = new();
    private static readonly Dictionary<int, int> Versions = new();
    private static readonly Dictionary<object, PeerConnection> Connections = new();
    private static readonly List<object> Present = new();
    private static readonly List<object> Departed = new();
    private static Harmony? _hooks;
    private static Type _manager = null!, _settings = null!, _entityId = null!;
    private static MethodInfo _tryData = null!, _send = null!;
    private static object _reliable = null!, _unreliable = null!;
    private static uint _nonce;
    private static string _key = "";
    private static bool _warned;
    internal static object? Lobby { get; private set; }
    internal static object? Me { get; private set; }
    internal static object? Host { get; private set; }
    internal static uint Clock { get; private set; }
    // During a room load, one player's Meadow ticks can advance much more slowly than another's.
    private static uint NowMs => unchecked((uint)Environment.TickCount);
    internal static int RemoteCount { get; private set; }
    internal static MeadowMap? Objects { get; private set; }

    internal static void Add(PeerPatch patch, Assembly target)
    {
        if (patch.Definition.Number is <= 0 or > ushort.MaxValue || patch.Definition.Revision > ushort.MaxValue ||
            Patches.Count >= PeerConnection.MaxPatches) throw new InvalidDataException();
        if (_hooks == null)
        {
            _manager = target.GetType("RainMeadow.OnlineManager", true)!;
            _settings = target.GetType("RainMeadow.CustomClientSettings", true)!;
            _entityId = target.GetType("RainMeadow.OnlineEntity+EntityId", true)!;
            var entity = target.GetType("RainMeadow.OnlineEntity", true)!;
            _tryData = entity.GetMethods().Single(m => m.Name == "TryGetData" && !m.IsGenericMethod &&
                m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(Type));
            var custom = target.GetType("RainMeadow.CustomManager", true)!;
            _send = custom.GetMethod("SendCustomData") ?? throw new MissingMethodException(custom.Name, "SendCustomData");
            var type = _send.GetParameters()[4].ParameterType;
            _reliable = Enum.Parse(type, "Reliable");
            _unreliable = Enum.Parse(type, "Unreliable");
            Objects = new MeadowMap(target, "RainMeadow.OnlinePhysicalObject");
            _hooks = new Harmony("rwcompanion.rainmeadow.peer-network");
            _hooks.Patch(custom.GetMethod("GetSubscribed"), postfix: new HarmonyMethod(typeof(PeerNetwork), nameof(Advertise)));
            _hooks.Patch(custom.GetMethod("HandlePacket"), postfix: new HarmonyMethod(typeof(PeerNetwork), nameof(Handle)));
            _hooks.Patch(_manager.GetMethod("Update", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(PeerNetwork), nameof(Update)));
            _hooks.Patch(_manager.GetMethod("LeaveLobby"), prefix: new HarmonyMethod(typeof(PeerNetwork), nameof(Leave)));
        }
        Patches.Add(patch.Definition.Number, patch);
        Versions.Add(patch.Definition.Number, patch.Definition.Revision);
    }

    internal static void Remove(PeerPatch patch)
    {
        if (Patches.TryGetValue(patch.Definition.Number, out var installed) && installed == patch)
        {
            Patches.Remove(patch.Definition.Number);
            Versions.Remove(patch.Definition.Number);
        }
        if (Patches.Count != 0) return;
        _hooks?.UnpatchSelf();
        _hooks = null;
        Objects = null;
        Leave();
    }

    private static void Leave()
    {
        Connections.Clear();
        Present.Clear();
        Departed.Clear();
        _key = "";
        Clock = 0;
        RemoteCount = 0;
        Me = Host = Lobby = null;
        _warned = false;
        foreach (var patch in Patches.Values)
            try { patch.Clear(); }
            catch (Exception error) { Warn(error); }
    }

    private static bool InLobby()
    {
        var current = Get(_manager, "lobby");
        if (current != Lobby)
        {
            Leave();
            Lobby = current;
            if (current != null)
            {
                _nonce = BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0);
                _key = PeerConnection.Address(_nonce);
            }
        }
        return Lobby != null;
    }

    private static void Advertise(List<string> __result)
    {
        try
        {
            // Meadow syncs at most 32 subscriptions of 12 characters each.
            if (__result.Count < 32 && InLobby() && !__result.Contains(_key)) __result.Add(_key);
        }
        catch (Exception error) { Warn(error); }
    }

    private static string? Key(IDictionary settings, object player)
    {
        if (settings[player] is not { } client || Get(client, "owner") != player) return null;
        object?[] args = [_settings, null];
        if (_tryData.Invoke(client, args) is not true || Get(args[1], "keys") is not List<string> keys) return null;
        foreach (var key in keys)
            if (key != null && PeerConnection.Valid(key)) return key;
        return null;
    }

    private static void Update()
    {
        try
        {
            if (!InLobby()) return;
            Me = Get(_manager, "mePlayer");
            Host = Get(Lobby, "owner");
            Clock = (uint)(Get(Me, "tick") ?? 0u);
            Present.Clear();
            if (Me != null && Get(Lobby, "participants") is IList participants)
                foreach (object player in participants)
                    if (player != Me && Get(player, "hasLeft") is false) Present.Add(player);
            RemoteCount = Present.Count;
            var settings = Get(Lobby, "clientSettings") as IDictionary;
            if (Me == null || settings == null || Key(settings, Me) != _key) Connections.Clear();
            else
            {
                uint now = NowMs;
                Departed.Clear();
                foreach (var connection in Connections.Values)
                    if (!Present.Exists(p => p == connection.Player)) Departed.Add(connection.Player);
                foreach (var player in Departed) Connections.Remove(player);
                foreach (var player in Present)
                {
                    var key = Key(settings, player);
                    if (key == null) { Connections.Remove(player); continue; }
                    if (!Connections.TryGetValue(player, out var peer) || peer.Key != key)
                        Connections[player] = peer = new PeerConnection(player, key, _nonce);
                    if (peer.Due(now)) Transmit(peer, peer.Hello(now, Versions));
                }
            }
            foreach (var patch in Patches.Values)
            {
                patch.Refresh(Connections.Values);
                try { patch.Update(); }
                catch (Exception error) { Warn(error); }
            }
        }
        catch (Exception error)
        {
            Connections.Clear();
            foreach (var patch in Patches.Values) patch.Refresh(Connections.Values);
            Warn(error);
        }
    }

    private static void Handle(object __0, object __1)
    {
        try
        {
            if (Lobby == null || Get(_manager, "lobby") != Lobby || Get(__1, "key") as string != _key ||
                !Connections.TryGetValue(__0, out var peer) || peer.Player != __0 || Get(__0, "hasLeft") is not false ||
                !Items(Get(Lobby, "participants")).Any(p => p == __0) ||
                Get(Lobby, "clientSettings") is not IDictionary settings || Key(settings, __0) != peer.Key ||
                Get(__1, "data") is not byte[] data || Get(__1, "dataSize") is not ushort size || size != data.Length) return;
            peer.Receive(NowMs, data, Versions, (number, reader) =>
            {
                if (Patches.TryGetValue(number, out var patch) && patch.HasCompatiblePeers)
                    patch.Read(peer.Player, reader);
            });
        }
        catch (EndOfStreamException) { }
        catch (InvalidDataException) { }
        catch (Exception error) { Warn(error); }
    }

    internal static object? Resolve(ushort owner, int id)
    {
        if (Lobby == null || Get(_manager, "recentEntities") is not IDictionary entities) return null;
        var key = Activator.CreateInstance(_entityId)!;
        Set(key, "originalOwner", owner);
        Set(key, "type", (byte)2);
        Set(key, "id", id);
        return entities[key];
    }

    internal static bool Send(PeerPatch patch, object to, Action<BinaryWriter> write, bool reliable)
    {
        try
        {
            var def = patch.Definition;
            if (Lobby == null || Get(_manager, "lobby") != Lobby || !Connections.TryGetValue(to, out var peer) ||
                peer.Player != to || !peer.Supports(def.Number, def.Revision) || Get(to, "hasLeft") is not false) return false;
            Transmit(peer, peer.Write(def.Number, def.Revision, reliable, write));
            return true;
        }
        catch (Exception error) { Warn(error); return false; }
    }

    private static void Transmit(PeerConnection peer, byte[] packet) =>
        _send.Invoke(null, [peer.Player, peer.Key, packet, (ushort)packet.Length, PeerConnection.Reliable(packet) ? _reliable : _unreliable]);

    private static void Warn(Exception error)
    {
        if (_warned) return;
        _warned = true;
        try
        {
            FindType("UnityEngine.Debug")?.GetMethod("LogWarning", [typeof(object)])?.Invoke(null,
                ["Companion Meadow patch sync: " + error.GetBaseException()]);
        }
        catch { }
    }
}
