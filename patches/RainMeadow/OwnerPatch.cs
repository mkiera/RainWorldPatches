using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace RWCompanion.Patches.RainMeadow;

public abstract class OwnerPatch(int number, string className, int bytes) : PeerPatch(number)
{
    private sealed class Snapshot
    {
        public uint Tick;
        public ulong Value;
        public ushort Version;
        public int Participants;
    }

    private static readonly Dictionary<Type, WeakReference<OwnerPatch>> Installed = new();
    private readonly Dictionary<object, List<(object Entity, ushort Version, ulong Value)>> _outgoing = new();
    private readonly HashSet<object> _updated = new();
    private ConditionalWeakTable<object, Snapshot> _sent = new();
    private Type _itemType = null!, _sessionType = null!, _entityType = null!;
    private Func<object, object?> _lookup = null!, _abstractItem = null!, _entityItem = null!, _item = null!;
    private Func<object, object?> _owner = null!, _session = null!, _sessionRoom = null!, _room = null!, _abstractRoom = null!;
    private Func<object, bool> _pending = null!, _deleted = null!;
    private Func<object, ushort> _version = null!;
    private Func<object, IList> _participants = null!;

    protected abstract ulong Capture(object item);
    protected abstract void ApplyState(object item, ulong state);
    protected virtual void Configure(Type itemType) { }
    protected virtual void AdditionalHooks(Harmony harmony, Type itemType) { }
    protected virtual bool Matches(object item) => true;
    protected virtual bool Changed(ulong previous, ulong current) => previous != current;

    protected static Func<object, T> Getter<T>(Type type, string member)
    {
        var instance = Expression.Parameter(typeof(object));
        var value = Expression.PropertyOrField(Expression.Convert(instance, type), member);
        return Expression.Lambda<Func<object, T>>(value, instance).Compile();
    }

    protected sealed override void InstallHooks(Harmony harmony, Assembly target)
    {
        if (bytes is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(bytes));
        _itemType = Type.GetType(className + ", Assembly-CSharp", true)!;
        var update = _itemType.GetMethod("Update", [typeof(bool)]);
        if (update?.DeclaringType != _itemType) throw new MissingMethodException(className, "Update");
        var apo = _itemType.Assembly.GetType("AbstractPhysicalObject", true)!;
        var extensions = target.GetType("RainMeadow.Extensions", true)!;
        var find = extensions.GetMethod("GetOnlineObject", [apo])
            ?? throw new MissingMethodException(extensions.FullName, "GetOnlineObject");
        var instance = Expression.Parameter(typeof(object));
        _lookup = Expression.Lambda<Func<object, object?>>(
            Expression.Call(find, Expression.Convert(instance, apo)), instance).Compile();

        _entityType = target.GetType("RainMeadow.OnlinePhysicalObject", true)!;
        _sessionType = target.GetType("RainMeadow.RoomSession", true)!;
        _abstractItem = Getter<object?>(_itemType, "abstractPhysicalObject");
        _entityItem = Getter<object?>(_entityType, "apo");
        _owner = Getter<object?>(_entityType, "owner");
        _pending = Getter<bool>(_entityType, "isPending");
        _session = Getter<object?>(_entityType, "currentlyJoinedResource");
        _version = Getter<ushort>(_entityType, "version");
        _participants = Getter<IList>(_sessionType, "participants");
        _sessionRoom = Getter<object?>(_sessionType, "absroom");
        _item = Getter<object?>(apo, "realizedObject");
        _deleted = Getter<bool>(_itemType, "slatedForDeletetion");
        _room = Getter<object?>(_itemType, "room");
        _abstractRoom = Getter<object?>(_itemType.Assembly.GetType("Room", true)!, "abstractRoom");
        Configure(_itemType);
        AdditionalHooks(harmony, _itemType);
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(OwnerPatch), nameof(Updated)));
        Installed[_itemType] = new(this);
    }

    private static void Updated(object __instance)
    {
        if (Installed.TryGetValue(__instance.GetType(), out var handler) && handler.TryGetTarget(out var patch) && patch.Ready)
            patch._updated.Add(__instance);
    }

    protected override void Reset()
    {
        _updated.Clear();
        _outgoing.Clear();
        _sent = new();
    }

    private IList? Audience(object entity, object item, object owner)
    {
        // Room ownership and object ownership can belong to different players.
        if (_owner(entity) != owner || _pending(entity) || _session(entity) is not { } session ||
            !_sessionType.IsInstanceOfType(session) || _room(item) is not { } room ||
            _sessionRoom(session) != _abstractRoom(room)) return null;
        var participants = _participants(session);
        return participants.Contains(owner) && participants.Contains(Me) ? participants : null;
    }

    protected sealed override void Tick()
    {
        try
        {
            if (!Ready || Me == null) return;
            foreach (var item in _updated)
            {
                if (_deleted(item) || !Matches(item) || _abstractItem(item) is not { } apo || _item(apo) != item ||
                    _lookup(apo) is not { } entity || Audience(entity, item, Me) is not { Count: > 1 } participants) continue;
                var version = _version(entity);
                var value = Capture(item);
                var last = _sent.GetOrCreateValue(item);
                // A periodic snapshot catches room re-entry and lost unreliable packets.
                if (last.Participants == participants.Count && last.Version == version &&
                    !Changed(last.Value, value) && unchecked(Clock - last.Tick) < 10) continue;
                last.Tick = Clock;
                last.Version = version;
                last.Value = value;
                last.Participants = participants.Count;
                foreach (var peer in Peers)
                {
                    if (!participants.Contains(peer)) continue;
                    if (!_outgoing.TryGetValue(peer, out var packet)) _outgoing.Add(peer, packet = new());
                    packet.Add((entity, version, value));
                    if (packet.Count == 900 / (8 + bytes)) Flush(peer, packet);
                }
            }
            foreach (var peer in Peers)
                if (_outgoing.TryGetValue(peer, out var packet) && packet.Count != 0) Flush(peer, packet);
        }
        finally
        {
            _updated.Clear();
            foreach (var packet in _outgoing.Values) packet.Clear();
        }
    }

    private void Flush(object peer, List<(object Entity, ushort Version, ulong Value)> packet)
    {
        Send(peer, writer =>
        {
            foreach (var row in packet)
            {
                WriteEntity(writer, row.Entity);
                writer.Write(row.Version);
                for (var i = 0; i < bytes; i++) writer.Write((byte)(row.Value >> (i * 8)));
            }
        }, reliable: false);
        packet.Clear();
    }

    protected sealed override void Receive(object sender, BinaryReader reader)
    {
        var remaining = reader.BaseStream.Length - reader.BaseStream.Position;
        if (!Ready || remaining % (8 + bytes) != 0) return;
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            var entity = ReadEntity(reader);
            var version = reader.ReadUInt16();
            ulong state = 0;
            for (var i = 0; i < bytes; i++) state |= (ulong)reader.ReadByte() << (i * 8);
            if (entity == null || !_entityType.IsInstanceOfType(entity) || version != _version(entity) ||
                _entityItem(entity) is not { } apo || _lookup(apo) != entity || _item(apo) is not { } item ||
                item.GetType() != _itemType || _deleted(item) || !Matches(item) || Audience(entity, item, sender) == null) continue;
            ApplyState(item, state);
        }
    }
}
