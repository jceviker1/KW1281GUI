using System;

namespace Kw1281Mobile.Usb;

/// <summary>
/// The few USB operations a cable driver needs. Android provides the real one; tests provide a fake.
/// </summary>
public interface IUsbTransport : IDisposable
{
    /// <summary>Control transfer to the device. Throws if the device refuses or is gone.</summary>
    void ControlOut(int requestType, int request, int value, int index);

    /// <summary>Control transfer from the device. Returns the number of bytes received.</summary>
    int ControlIn(int requestType, int request, int value, int index, byte[] buffer);

    /// <summary>Returns the number of bytes read, or 0 or less if nothing arrived in time.</summary>
    int BulkRead(byte[] buffer, int timeoutMs);

    void BulkWrite(byte[] data, int timeoutMs);

    /// <summary>Largest packet of the read endpoint, normally 64.</summary>
    int ReadPacketSize { get; }

    /// <summary>False once the cable has been unplugged.</summary>
    bool IsConnected { get; }
}

public class CableUnpluggedException : Exception
{
    public CableUnpluggedException() : base("The USB cable was unplugged.") { }
}
