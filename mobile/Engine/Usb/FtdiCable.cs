using System;
using System.IO.Ports;

namespace Kw1281Mobile.Usb;

/// <summary>
/// FTDI FT232 cables. Register values follow usb-serial-for-android
/// (MIT, see LICENSE-usb-serial-for-android.txt).
/// </summary>
public sealed class FtdiCable : UsbCable
{
    private const int Out = 0x40;
    private const int Reset = 0, ModemControl = 1, FlowControl = 2, SetBaud = 3, SetData = 4, SetLatency = 9;
    private const int Port = 1;
    private const int BreakBit = 0x4000;
    private const int HeaderLength = 2; // Every packet starts with two status bytes.

    private readonly bool _baudNeedsPort;
    private int _dataConfig = 8;

    public FtdiCable(IUsbTransport usb, int deviceVersion, int baudRate) : base(usb)
    {
        // FT2232H, FT4232H and FT232H number their ports in the baud rate request.
        _baudNeedsPort = (deviceVersion >> 8) is 7 or 8 or 9;

        Usb.ControlOut(Out, Reset, 0, Port);
        SetBaudRate(baudRate);
        SetParity(Parity.None);
        Usb.ControlOut(Out, FlowControl, 0, Port);
        SetRts(false);
        SetDtr(true);
        // Send received bytes on after 2 ms instead of 16 ms. Greg's desktop driver does the same.
        Usb.ControlOut(Out, SetLatency, 2, Port);
        ClearReceiveBuffer();
    }

    protected override (int Start, int End) Payload(int count) =>
        count > HeaderLength ? (HeaderLength, count) : (0, 0);

    public override void ClearReceiveBuffer()
    {
        // Empty both chip buffers. Drivers disagree on which value is which direction, and nothing
        // is ever being sent when this is called.
        Usb.ControlOut(Out, Reset, 1, Port);
        Usb.ControlOut(Out, Reset, 2, Port);
        Drain();
    }

    public override void SetBreak(bool on) =>
        Usb.ControlOut(Out, SetData, on ? _dataConfig | BreakBit : _dataConfig, Port);

    public override void SetBaudRate(int baudRate)
    {
        var (value, index) = BaudRegisters(baudRate);
        Usb.ControlOut(Out, SetBaud, value, _baudNeedsPort ? (index << 8) | Port : index);
    }

    internal static (int Value, int Index) BaudRegisters(int baudRate)
    {
        // 3 MHz clock divided in steps of 1/8.
        var eighths = (24_000_000 * 2 / baudRate + 1) >> 1;
        var divisor = eighths >> 3;
        return (eighths & 7) switch
        {
            0 => (divisor, 0),
            4 => (divisor | 0x4000, 0),
            2 => (divisor | 0x8000, 0),
            1 => (divisor | 0xC000, 0),
            3 => (divisor, 1),
            5 => (divisor | 0x4000, 1),
            6 => (divisor | 0x8000, 1),
            _ => (divisor | 0xC000, 1),
        };
    }

    public override void SetParity(Parity parity)
    {
        _dataConfig = 8 | parity switch
        {
            Parity.None => 0,
            Parity.Odd => 0x100,
            Parity.Even => 0x200,
            Parity.Mark => 0x300,
            Parity.Space => 0x400,
            _ => throw new ArgumentOutOfRangeException(nameof(parity))
        };
        Usb.ControlOut(Out, SetData, _dataConfig, Port);
    }

    public override void SetDtr(bool on) => Usb.ControlOut(Out, ModemControl, on ? 0x101 : 0x100, Port);

    public override void SetRts(bool on) => Usb.ControlOut(Out, ModemControl, on ? 0x202 : 0x200, Port);
}
