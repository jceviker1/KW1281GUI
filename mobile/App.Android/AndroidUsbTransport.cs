using System;
using System.IO;
using System.Linq;
using Android.Hardware.Usb;
using Kw1281Mobile.Usb;

namespace Kw1281Mobile.Droid;

/// <summary>Moves bytes to and from the cable through Android's USB host API.</summary>
internal sealed class AndroidUsbTransport : IUsbTransport
{
    private const int ControlTimeoutMs = 2000;

    private readonly UsbManager _manager;
    private readonly string _name;
    private readonly UsbDeviceConnection _connection;
    private readonly UsbInterface _interface;
    private readonly UsbEndpoint _in;
    private readonly UsbEndpoint _out;

    public AndroidUsbTransport(UsbManager manager, UsbDevice device)
    {
        _manager = manager;
        _name = device.DeviceName;
        _interface = device.GetInterface(0);
        var bulk = Enumerable.Range(0, _interface.EndpointCount).Select(i => _interface.GetEndpoint(i)!)
            .Where(e => e.Type == UsbAddressing.XferBulk).ToList();
        _in = bulk.First(e => e.Direction == UsbAddressing.In);
        _out = bulk.First(e => e.Direction == UsbAddressing.Out);

        _connection = manager.OpenDevice(device) ?? throw new IOException("Android could not open the cable.");
        if (!_connection.ClaimInterface(_interface, true))
        {
            _connection.Close();
            throw new IOException("Another app is using the cable.");
        }
        // Byte 13 of the device descriptor is the high byte of the chip's version number.
        var descriptors = _connection.GetRawDescriptors();
        DeviceVersion = descriptors is { Length: > 13 } ? descriptors[13] << 8 : 0;
    }

    public int DeviceVersion { get; }

    public int ReadPacketSize => _in.MaxPacketSize;

    public bool IsConnected => _manager.DeviceList?.ContainsKey(_name) == true;

    public void ControlOut(int requestType, int request, int value, int index)
    {
        if (_connection.ControlTransfer((UsbAddressing)requestType, request, value, index, null, 0, ControlTimeoutMs) < 0)
        {
            throw Failed();
        }
    }

    public int ControlIn(int requestType, int request, int value, int index, byte[] buffer)
    {
        var count = _connection.ControlTransfer(
            (UsbAddressing)requestType, request, value, index, buffer, buffer.Length, ControlTimeoutMs);
        return count >= 0 ? count : throw Failed();
    }

    public int BulkRead(byte[] buffer, int timeoutMs) =>
        // Android treats 0 as "wait forever".
        _connection.BulkTransfer(_in, buffer, buffer.Length, Math.Max(timeoutMs, 1));

    public void BulkWrite(byte[] data, int timeoutMs)
    {
        if (_connection.BulkTransfer(_out, data, data.Length, Math.Max(timeoutMs, 1)) != data.Length)
        {
            throw Failed();
        }
    }

    private Exception Failed() =>
        IsConnected ? new IOException("The USB cable did not answer.") : new CableUnpluggedException();

    public void Dispose()
    {
        _connection.ReleaseInterface(_interface);
        _connection.Close();
    }
}
