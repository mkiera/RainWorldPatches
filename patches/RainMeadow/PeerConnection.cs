using System.Globalization;

namespace RWCompanion.Patches.RainMeadow;

internal sealed class PeerConnection(object player, string key, uint nonce)
{
    private const string Prefix = "rwp1";
    private const int Header = 13;
    private const int MaxBody = 900;
    private const uint RetryMs = 750, HeartbeatMs = 5000, TimeoutMs = 18000;
    private const int TimeoutUpdates = (int)TimeoutMs / 50;
    internal const int MaxPatches = (MaxBody - 1) / 4;
    internal readonly object Player = player;
    internal readonly string Key = key;
    private readonly Dictionary<int, int> _supported = new();
    private readonly Dictionary<int, uint> _sequences = new();
    private uint _sent, _received, _sequence, _window;
    private int _messages, _updatesSinceHello;
    private bool _seen, _confirmed, _replied;

    internal static string Address(uint session) => Prefix + session.ToString("x8", CultureInfo.InvariantCulture);
    internal static bool Valid(string key) => key.Length == 12 && key.StartsWith(Prefix, StringComparison.Ordinal)
        && uint.TryParse(key.Substring(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n) && key == Address(n);

    internal bool Supports(int number, int revision) => _confirmed && _replied &&
        _supported.TryGetValue(number, out var version) && version == revision;

    internal bool Due(uint now)
    {
        // LAN reads four packets per frame, so one slow room load can delay incoming heartbeats.
        if (_seen && ++_updatesSinceHello > TimeoutUpdates && unchecked(now - _received) > TimeoutMs)
            _confirmed = _replied = _seen = false;
        return _sequence == 0 || (_seen && !_replied) || unchecked(now - _sent) >= (_confirmed ? HeartbeatMs : RetryMs);
    }

    internal static bool Reliable(byte[] packet) => packet[Header - 1] == 1;

    internal byte[] Hello(uint now, IReadOnlyDictionary<int, int> versions)
    {
        // Repeated hellos must not queue ahead of a one-time story event awaiting delivery.
        var packet = Write(0, 0, false, writer =>
        {
            writer.Write(_seen);
            foreach (var patch in versions)
            {
                writer.Write(checked((ushort)patch.Key));
                writer.Write(checked((ushort)patch.Value));
            }
        });
        _sent = now;
        _replied = _seen;
        return packet;
    }

    internal byte[] Write(int number, int revision, bool reliable, Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(nonce);
        writer.Write(++_sequence);
        writer.Write(checked((ushort)number));
        writer.Write(checked((ushort)revision));
        writer.Write(reliable);
        write(writer);
        if (stream.Length > Header + MaxBody) throw new InvalidDataException();
        return stream.ToArray();
    }

    internal void Receive(uint now, byte[] packet, IReadOnlyDictionary<int, int> versions, Action<int, BinaryReader> read)
    {
        if (packet.Length < Header || packet.Length > Header + MaxBody) return;
        if (unchecked(now - _window) >= 1000) { _window = now; _messages = 0; }
        if (++_messages > 512) return;

        using var stream = new MemoryStream(packet, false);
        using var reader = new BinaryReader(stream);
        if (Address(reader.ReadUInt32()) != Key) return;
        var sequence = reader.ReadUInt32();
        var number = reader.ReadUInt16();
        var revision = reader.ReadUInt16();
        var reliable = reader.ReadByte();
        if (reliable > 1) return;
        // A newer snapshot must never suppress a reliable event that is still in flight.
        int channel = number * 2 + reliable;
        if (_sequences.TryGetValue(channel, out var prior) && unchecked((int)(sequence - prior)) <= 0) return;
        if (number == 0)
        {
            if (reliable != 0 || revision != 0 || (packet.Length - Header) % 4 != 1) return;
            byte acknowledgment = reader.ReadByte();
            if (acknowledgment > 1) return;
            _supported.Clear();
            while (stream.Position < stream.Length)
            {
                int id = reader.ReadUInt16();
                int version = reader.ReadUInt16();
                if (versions.TryGetValue(id, out var ours) && ours == version) _supported[id] = version;
            }
            _sequences[channel] = sequence;
            _received = now;
            _updatesSinceHello = 0;
            _seen = true;
            _confirmed = acknowledgment != 0;
            if (!_confirmed) _replied = false;
        }
        else if (Supports(number, revision) && versions.TryGetValue(number, out var ours) && ours == revision)
        {
            _sequences[channel] = sequence;
            read(number, reader);
        }
    }
}
