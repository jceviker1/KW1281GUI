using System;
using System.IO.Ports;
using BitFab.KW1281Test.Interface;
using Kw1281Mobile.Usb;

namespace Kw1281Mobile.Tests;

/// <summary>Goes silent, or is unplugged, after a number of bytes.</summary>
internal sealed class DyingCar(IInterface inner, int bytes, bool unplug = false) : IInterface
{
    private int _left = bytes;

    public byte ReadByte()
    {
        if (_left-- <= 0)
        {
            throw unplug ? new CableUnpluggedException() : new TimeoutException("Read timed out");
        }
        return inner.ReadByte();
    }

    public void WriteByteRaw(byte b) => inner.WriteByteRaw(b);
    public void SetBreak(bool on) => inner.SetBreak(on);
    public void ClearReceiveBuffer() => inner.ClearReceiveBuffer();
    public void SetBaudRate(int baudRate) { }
    public void SetParity(Parity parity) { }
    public void SetDtr(bool on) { }
    public void SetRts(bool on) { }
    public int ReadTimeout { get; set; }
    public int WriteTimeout { get; set; }
    public void Dispose() { }
}
