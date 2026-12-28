using System;
using System.IO.Ports;

namespace Kw1281Mobile.Usb;

/// <summary>
/// CH340/CH341 cables. Register values follow usb-serial-for-android
/// (MIT, see LICENSE-usb-serial-for-android.txt).
/// </summary>
public sealed class Ch340Cable : UsbCable
{
    private const int Out = 0x40, In = 0xC0;
    private const int WriteRegister = 0x9A, ReadRegister = 0x95, SerialInit = 0xA1, ModemControl = 0xA4, Version = 0x5F;
    private const int LineControl = 0x2518, Break = 0x1805;
    private const int EightBitsRxTx = 0x80 | 0x40 | 0x03;
    private const int DtrBit = 0x20, RtsBit = 0x40;

    private bool _dtr = true;
    private bool _rts;

    public Ch340Cable(IUsbTransport usb, int baudRate) : base(usb)
    {
        var answer = new byte[2];
        Usb.ControlIn(In, Version, 0, 0, answer);
        Usb.ControlOut(Out, SerialInit, 0, 0);
        SetBaudRate(baudRate);
        Usb.ControlIn(In, ReadRegister, LineControl, 0, answer);
        Usb.ControlOut(Out, WriteRegister, LineControl, EightBitsRxTx);
        Usb.ControlIn(In, ReadRegister, 0x0706, 0, answer);
        Usb.ControlOut(Out, SerialInit, 0x501F, 0xD90A);
        SetBaudRate(baudRate);
        SetModemLines();
        Usb.ControlOut(Out, WriteRegister, 0x2727, 0); // No flow control
        ClearReceiveBuffer();
    }

    public override void ClearReceiveBuffer() => Drain();

    public override void SetBreak(bool on)
    {
        var state = new byte[2];
        Usb.ControlIn(In, ReadRegister, Break, 0, state);
        if (on)
        {
            state[0] &= 0xFE;
            state[1] &= 0xBF;
        }
        else
        {
            state[0] |= 0x01;
            state[1] |= 0x40;
        }
        Usb.ControlOut(Out, WriteRegister, Break, (state[1] << 8) | state[0]);
    }

    public override void SetBaudRate(int baudRate)
    {
        var (first, second) = BaudRegisters(baudRate);
        Usb.ControlOut(Out, WriteRegister, 0x1312, first);
        Usb.ControlOut(Out, WriteRegister, 0x0F2C, second);
    }

    internal static (int First, int Second) BaudRegisters(int baudRate)
    {
        long factor = 1_532_620_800L / baudRate;
        var divisor = 3;
        while (factor > 0xFFF0 && divisor > 0)
        {
            factor >>= 3;
            divisor--;
        }
        if (factor > 0xFFF0)
        {
            throw new ArgumentOutOfRangeException(nameof(baudRate));
        }
        factor = 0x10000 - factor;
        // 0x80: pass bytes on at once instead of waiting for a full buffer.
        return ((int)(factor & 0xFF00) | divisor | 0x80, (int)(factor & 0xFF));
    }

    public override void SetParity(Parity parity)
    {
        var bits = parity switch
        {
            Parity.None => 0,
            Parity.Odd => 0x08,
            Parity.Even => 0x18,
            Parity.Mark => 0x28,
            Parity.Space => 0x38,
            _ => throw new ArgumentOutOfRangeException(nameof(parity))
        };
        Usb.ControlOut(Out, WriteRegister, LineControl, EightBitsRxTx | bits);
    }

    public override void SetDtr(bool on)
    {
        _dtr = on;
        SetModemLines();
    }

    public override void SetRts(bool on)
    {
        _rts = on;
        SetModemLines();
    }

    private void SetModemLines() =>
        Usb.ControlOut(Out, ModemControl, ~((_dtr ? DtrBit : 0) | (_rts ? RtsBit : 0)) & 0xFFFF, 0);
}
