using System;
using System.Diagnostics;
using System.IO.Ports;
using BitFab.KW1281Test.Interface;

namespace Kw1281Mobile.Usb;

/// <summary>Common part of the USB cable drivers: buffering, timeouts and line settings.</summary>
public abstract class UsbCable : IInterface
{
    protected readonly IUsbTransport Usb;
    private readonly byte[] _packet;
    private int _pos;
    private int _end;

    protected UsbCable(IUsbTransport usb)
    {
        Usb = usb;
        _packet = new byte[usb.ReadPacketSize];
        ReadTimeout = WriteTimeout = ((IInterface)this).DefaultTimeoutMilliseconds;
    }

    public static UsbCable? Create(int vendorId, int productId, int deviceVersion, IUsbTransport usb, int baudRate) =>
        CableModel.Find(vendorId, productId)?.Chip switch
        {
            CableChip.Ftdi => new FtdiCable(usb, deviceVersion, baudRate),
            CableChip.Ch340 => new Ch340Cable(usb, baudRate),
            _ => null
        };

    public int ReadTimeout { get; set; }
    public int WriteTimeout { get; set; }

    public byte ReadByte()
    {
        var clock = Stopwatch.StartNew();
        while (_pos >= _end)
        {
            var left = ReadTimeout - (int)clock.ElapsedMilliseconds;
            if (left <= 0)
            {
                throw new TimeoutException("Read timed out");
            }
            Fill(left);
        }
        return _packet[_pos++];
    }

    private void Fill(int timeoutMs)
    {
        var count = Usb.BulkRead(_packet, timeoutMs);
        if (count <= 0 && !Usb.IsConnected)
        {
            throw new CableUnpluggedException();
        }
        (_pos, _end) = Payload(Math.Max(count, 0));
    }

    /// <summary>Where the serial data starts and ends in a packet of <paramref name="count"/> bytes.</summary>
    protected virtual (int Start, int End) Payload(int count) => (0, count);

    public void WriteByteRaw(byte b) => WriteBytesRaw([b]);

    public void WriteBytesRaw(byte[] bytes)
    {
        if (!Usb.IsConnected)
        {
            throw new CableUnpluggedException();
        }
        Usb.BulkWrite(bytes, WriteTimeout);
    }

    public virtual void ClearReceiveBuffer() => _pos = _end = 0;

    /// <summary>Reads and throws away whatever the chip still holds.</summary>
    protected void Drain()
    {
        for (var i = 0; i < 16; i++)
        {
            var (start, end) = Payload(Math.Max(Usb.BulkRead(_packet, 5), 0));
            if (end <= start)
            {
                break;
            }
        }
        _pos = _end = 0;
    }

    public abstract void SetBreak(bool on);
    public abstract void SetBaudRate(int baudRate);
    public abstract void SetParity(Parity parity);
    public abstract void SetDtr(bool on);
    public abstract void SetRts(bool on);

    public void Dispose()
    {
        try
        {
            SetDtr(false);
            SetRts(false);
        }
        catch (Exception)
        {
            // The cable may already be gone.
        }
        Usb.Dispose();
    }
}

public enum CableChip { Ftdi, Ch340 }

public sealed record CableModel(int VendorId, int ProductId, CableChip Chip, string Name)
{
    // Keep in step with App.Android/Resources/xml/usb_cables.xml.
    public static readonly CableModel[] All =
    [
        new(0x0403, 0x6001, CableChip.Ftdi, "FTDI FT232R"),
        new(0x0403, 0x6015, CableChip.Ftdi, "FTDI FT-X"),
        new(0x1A86, 0x7523, CableChip.Ch340, "CH340"),
        new(0x1A86, 0x5523, CableChip.Ch340, "CH341"),
    ];

    public static CableModel? Find(int vendorId, int productId) =>
        Array.Find(All, m => m.VendorId == vendorId && m.ProductId == productId);
}
