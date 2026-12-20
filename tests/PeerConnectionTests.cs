using RWCompanion.Patches.RainMeadow;

namespace RainWorldPatches.Tests;

public sealed class PeerConnectionTests
{
    private readonly PeerConnection _host = new(new object(), PeerConnection.Address(22), 11);
    private readonly PeerConnection _guest = new(new object(), PeerConnection.Address(11), 22);
    private readonly Dictionary<int, int> _hostOptIns = new() { [46] = 1, [47] = 1, [53] = 2 };
    private readonly Dictionary<int, int> _guestOptIns = new() { [46] = 1, [49] = 1, [53] = 1 };
    private readonly List<(int Patch, int Value)> _received = new();

    private void Read(int number, BinaryReader reader) => _received.Add((number, reader.ReadInt32()));

    private void Connect()
    {
        _guest.Receive(1, _host.Hello(1, _hostOptIns), _guestOptIns, Read);
        Assert.False(_guest.Supports(46, 1));
        _host.Receive(2, _guest.Hello(2, _guestOptIns), _hostOptIns, Read);
        Assert.False(_host.Supports(46, 1));
        Assert.True(_host.Due(3));
        _guest.Receive(3, _host.Hello(3, _hostOptIns), _guestOptIns, Read);
        Assert.True(_host.Supports(46, 1));
        Assert.True(_guest.Supports(46, 1));
    }

    [Fact]
    public void BothPlayersMustEnableTheSameRevisionInTheCurrentLobby()
    {
        _host.Receive(0, _guest.Write(46, 1, true, w => w.Write(5)), _hostOptIns, Read);
        Connect();
        Assert.False(_host.Supports(49, 1));
        Assert.False(_guest.Supports(47, 1));
        Assert.False(_host.Supports(53, 1));
        Assert.False(_host.Supports(53, 2));
        var prior = new PeerConnection(new object(), PeerConnection.Address(11), 33);
        _host.Receive(4, prior.Write(46, 1, true, w => w.Write(1)), _hostOptIns, Read);
        _host.Receive(5, _guest.Write(46, 2, true, w => w.Write(2)), _hostOptIns, Read);
        _host.Receive(6, _guest.Write(47, 1, true, w => w.Write(3)), _hostOptIns, Read);
        _host.Receive(7, _guest.Write(53, 1, true, w => w.Write(4)), _hostOptIns, Read);
        Assert.Empty(_received);
        for (uint ms = 50; ms < 19000; ms += 50) _host.Due(ms);
        Assert.True(_host.Due(19000));
        Assert.False(_host.Supports(46, 1));
        _host.Receive(19000, _guest.Write(46, 1, true, w => w.Write(5)), _hostOptIns, Read);
        Assert.Empty(_received);
    }

    [Fact]
    public void AnIntermittentFrameDuringARoomLoadDoesNotDropTheNextStoryEvent()
    {
        Connect();
        for (uint ms = 4; ms < 120000; ms += 100)
        {
            if (_host.Due(ms)) _guest.Receive(ms, _host.Hello(ms, _hostOptIns), _guestOptIns, Read);
            if (ms % 4000 == 4 && _guest.Due(ms))
                _host.Receive(ms, _guest.Hello(ms, _guestOptIns), _hostOptIns, Read);
            Assert.True(_host.Supports(46, 1));
            Assert.True(_guest.Supports(46, 1));
        }
        _host.Receive(120001, _guest.Write(46, 1, true, w => w.Write(7)), _hostOptIns, Read);
        Assert.Equal([(46, 7)], _received);
        for (uint ms = 120050; ms < 150000; ms += 50) _host.Due(ms);
        Assert.True(_host.Due(150000));
        Assert.False(_host.Supports(46, 1));
    }

    [Fact]
    public void AGuestCanReportAnAscensionWhileStillReadingAnEarlierRoomLoad()
    {
        _hostOptIns[53] = 1;
        Connect();
        for (uint ms = 4; ms < 120000; ms += 50)
        {
            if (_host.Due(ms)) _host.Hello(ms, _hostOptIns);
            if (ms % 4000 == 4 && _guest.Due(ms))
            {
                byte[] hello = _guest.Hello(ms, _guestOptIns);
                Assert.False(PeerConnection.Reliable(hello));
                _host.Receive(ms, hello, _hostOptIns, Read);
            }
            Assert.True(_host.Supports(53, 1));
            Assert.True(_guest.Supports(53, 1));
        }
        _host.Receive(120001, _guest.Write(53, 1, true, w => w.Write(1)), _hostOptIns, Read);
        Assert.Equal([(53, 1)], _received);
    }

    [Fact]
    public void ReorderedSnapshotsCannotRepeatOrDisplaceAnEvent()
    {
        Connect();
        var first = _guest.Write(46, 1, false, w => w.Write(7));
        var second = _guest.Write(46, 1, true, w => w.Write(8));
        var third = _guest.Write(46, 1, false, w => w.Write(9));
        foreach (var data in new[] { third, first, second, third, second })
            _host.Receive(5, data, _hostOptIns, Read);
        Assert.Equal([(46, 9), (46, 8)], _received);
    }

    [Fact]
    public void IncompleteOrOversizedPacketsCannotActivatePatchesOrChangeState()
    {
        var hello = _guest.Hello(1, _guestOptIns);
        _host.Receive(1, hello[..^1], _hostOptIns, Read);
        _host.Receive(1, hello[..10], _hostOptIns, Read);
        Assert.False(_host.Supports(46, 1));
        Connect();
        var packet = _guest.Write(46, 1, true, w => w.Write(1));
        Array.Resize(ref packet, 914);
        _host.Receive(5, packet, _hostOptIns, Read);
        Assert.Empty(_received);
        Assert.Throws<InvalidDataException>(() => _guest.Write(46, 1, true, w => w.Write(new byte[901])));
        _host.Receive(6, _guest.Hello(6, new Dictionary<int, int>()), _hostOptIns, Read);
        Assert.False(_host.Supports(46, 1));
    }
}
