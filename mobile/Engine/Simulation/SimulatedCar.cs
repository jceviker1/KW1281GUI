using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using BitFab.KW1281Test;
using BitFab.KW1281Test.Interface;

namespace Kw1281Mobile.Simulation;

/// <summary>One simulated control module.</summary>
public sealed class SimulatedModule
{
    public required string[] Ident { get; init; }
    public int Coding { get; init; }
    public int WorkshopCode { get; init; }

    /// <summary>Fault number and status byte, as the module stores them.</summary>
    public List<(int Code, int Status)> Faults { get; init; } = [];

    /// <summary>Faults that come back at once after clearing, because the cause is still there.</summary>
    public HashSet<int> Permanent { get; init; } = [];

    /// <summary>Measuring group number to up to four (formula, a, b) values.</summary>
    public Dictionary<int, Func<int, (byte, byte, byte)[]>> Groups { get; init; } = [];
}

/// <summary>
/// A pretend car that speaks KWP1281 byte by byte. Greg's real code runs against it, both for the
/// app's demo mode and for the tests.
/// </summary>
public sealed class SimulatedCar : IInterface
{
    private readonly IReadOnlyDictionary<int, SimulatedModule> _modules;
    private readonly bool _realTime;
    private readonly Queue<byte> _toTester = new();

    private int _breakCalls;
    private int _addressBits;
    private int _wokenAddress = -1;

    private SimulatedModule? _module;
    private enum State { Idle, AwaitKeywordAnswer, Sending, Receiving }
    private State _state;
    private byte _counter;
    private byte[] _out = [];
    private int _outPos;
    private readonly List<byte> _in = [];
    private readonly Queue<byte[]> _replies = new();
    private int _identsSent;
    private int _reads;

    /// <param name="modules">The modules by address.</param>
    /// <param name="realTime">Wait out timeouts like a real cable. Off in tests.</param>
    public SimulatedCar(IReadOnlyDictionary<int, SimulatedModule> modules, bool realTime = true)
    {
        _modules = modules;
        _realTime = realTime;
    }

    public int ReadTimeout { get; set; } = 8000;
    public int WriteTimeout { get; set; } = 8000;

    public byte ReadByte()
    {
        if (_toTester.TryDequeue(out var b))
        {
            return b;
        }
        if (_realTime)
        {
            Thread.Sleep(Math.Min(ReadTimeout, 2000));
        }
        throw new TimeoutException("Read timed out");
    }

    // The tester sends the address by switching the line by hand: one call to settle the line, then
    // a start bit, eight data bits (lowest first, the top one is parity) and a stop bit.
    public void SetBreak(bool on)
    {
        if (_breakCalls == 0 && on)
        {
            return;
        }
        if (_breakCalls is >= 2 and <= 9 && !on)
        {
            _addressBits |= 1 << (_breakCalls - 2);
        }
        _breakCalls++;
        if (_breakCalls == 11)
        {
            _wokenAddress = _addressBits & 0x7F;
            _breakCalls = 0;
            _addressBits = 0;
        }
    }

    public void ClearReceiveBuffer()
    {
        _toTester.Clear();
        _state = State.Idle;
        if (_wokenAddress >= 0 && _modules.TryGetValue(_wokenAddress, out _module))
        {
            foreach (var b in new byte[] { 0x55, 0x01, 0x8A }) // Sync, then keyword 1281
            {
                _toTester.Enqueue(b);
            }
            _state = State.AwaitKeywordAnswer;
        }
        _wokenAddress = -1;
    }

    public void WriteByteRaw(byte b)
    {
        _toTester.Enqueue(b); // One wire: the tester hears itself.
        switch (_state)
        {
            case State.AwaitKeywordAnswer:
                _counter = 1;
                _identsSent = 0;
                _replies.Clear();
                QueueIdent();
                SendNext();
                break;

            case State.Sending:
                // Every byte is confirmed by the tester, except the last one, which ends the block.
                _toTester.Enqueue(_out[_outPos++]);
                if (_outPos == _out.Length)
                {
                    _in.Clear();
                    _state = State.Receiving;
                }
                break;

            case State.Receiving:
                _in.Add(b);
                if (_in.Count == _in[0] + 1)
                {
                    _counter++;
                    Handle(_in[2], _in.Skip(3).Take(_in.Count - 4).ToArray());
                }
                else
                {
                    _toTester.Enqueue((byte)~b);
                }
                break;
        }
    }

    private void Handle(byte title, byte[] body)
    {
        switch ((BlockTitle)title)
        {
            case BlockTitle.ACK:
                break;
            case BlockTitle.ReadIdent:
                QueueIdent();
                break;
            case BlockTitle.FaultCodesRead:
                QueueFaults();
                break;
            case BlockTitle.FaultCodesDelete:
                _module!.Faults.RemoveAll(f => !_module.Permanent.Contains(f.Code));
                QueueFaults();
                break;
            case BlockTitle.GroupRead when _module!.Groups.TryGetValue(body[0], out var group):
                Thread.Sleep(_realTime ? 150 : 0);
                Queue(BlockTitle.GroupReadResponse,
                    group(_reads++).SelectMany(v => new[] { v.Item1, v.Item2, v.Item3 }).ToArray());
                break;
            case BlockTitle.End:
                _state = State.Idle;
                return;
            default:
                Queue(BlockTitle.NAK, [_counter]);
                break;
        }
        SendNext();
    }

    private void SendNext()
    {
        var next = _replies.Count > 0 ? _replies.Dequeue() : [(byte)BlockTitle.ACK];
        _out = [(byte)(next.Length + 2), _counter++, .. next, 0x03];
        _outPos = 1;
        _toTester.Enqueue(_out[0]);
        _state = State.Sending;
    }

    private void Queue(BlockTitle title, byte[] body) => _replies.Enqueue([(byte)title, .. body]);

    private void QueueIdent()
    {
        var part = _identsSent++;
        if (part >= _module!.Ident.Length)
        {
            return;
        }
        var text = Encoding.ASCII.GetBytes(_module.Ident[part]);
        if (part + 1 < _module.Ident.Length)
        {
            text[0] |= 0x80; // More text available
        }
        Queue(BlockTitle.AsciiData, text);
        if (part == 0)
        {
            var coding = _module.Coding * 2 + (_module.WorkshopCode > 65535 ? 1 : 0);
            Queue(BlockTitle.AsciiData,
            [
                0, (byte)(coding >> 8), (byte)coding, (byte)(_module.WorkshopCode >> 8), (byte)_module.WorkshopCode
            ]);
        }
    }

    private void QueueFaults()
    {
        if (_module!.Faults.Count == 0)
        {
            Queue(BlockTitle.FaultCodesResponse, [0xFF, 0xFF, 0x88]);
            return;
        }
        foreach (var four in _module.Faults.Chunk(4))
        {
            Queue(BlockTitle.FaultCodesResponse,
                four.SelectMany(f => new[] { (byte)(f.Code >> 8), (byte)f.Code, (byte)f.Status }).ToArray());
        }
    }

    public void SetBaudRate(int baudRate) { }
    public void SetParity(Parity parity) { }
    public void SetDtr(bool on) { }
    public void SetRts(bool on) { }
    public void Dispose() { }

    /// <summary>The car behind "Try the demo". The numbers are made up.</summary>
    public static Dictionary<int, SimulatedModule> DemoCar() => new()
    {
        [0x01] = new SimulatedModule
        {
            Ident = ["03D906032XX 1.2l 2V DEMO     0001"],
            Coding = 61,
            WorkshopCode = 1234,
            Faults = [(16684, 35 | 0x80)],
            Groups =
            {
                [1] = n => [(1, 40, (byte)(94 + n % 5)), (5, 10, 188), (2, 100, (byte)(110 + n % 4)), (6, 75, (byte)(184 + n % 3))],
                [3] = n => [(1, 40, (byte)(94 + n % 5)), (18, 60, 170), (3, 25, (byte)(60 + n % 6)), (27, 75, (byte)(134 + n % 4))],
            }
        },
        [0x03] = new SimulatedModule { Ident = ["6Q0907379XX ABS DEMO         V001"], Coding = 1025, WorkshopCode = 1234 },
        [0x15] = new SimulatedModule { Ident = ["6Q0909605XX AIRBAG DEMO      0001"], Coding = 12344, WorkshopCode = 1234 },
        [0x17] = new SimulatedModule
        {
            Ident = ["6Q0920800XX KOMBIINSTRUMENT DEMO", "VWZ7Z0D0000000 WVWZZZ9NZ2Y000000"],
            Coding = 1141,
            WorkshopCode = 1234,
            Faults = [(1128, 35 | 0x80), (1176, 7)],
            Permanent = [1176],
            Groups =
            {
                [1] = n => [(7, 0, 0), (1, 40, (byte)(94 + n % 5)), (17, (byte)'O', (byte)'K'), (44, 10, 37)],
                [22] = n => [(8, 10, 1), (8, 10, 1), (8, 10, (byte)(n % 6 == 4 ? 0 : 1)), (8, 10, 2)],
            }
        },
        [0x46] = new SimulatedModule { Ident = ["6Q0959433XX KOMFORT DEMO     0001"], Coding = 64, WorkshopCode = 1234 },
    };
}
