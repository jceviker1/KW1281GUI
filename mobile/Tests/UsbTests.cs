using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using Kw1281Mobile.Usb;
using Xunit;

namespace Kw1281Mobile.Tests;

public class UsbTests
{
    private sealed class FakeUsb : IUsbTransport
    {
        public readonly List<(int Request, int Value, int Index)> Sent = [];
        public readonly Queue<byte[]> Incoming = new();
        public readonly List<byte> Written = [];
        public bool Empty = false;
        public bool IsConnected { get; set; } = true;
        public int ReadPacketSize => 64;

        public void ControlOut(int type, int request, int value, int index) => Sent.Add((request, value, index));
        public int ControlIn(int type, int request, int value, int index, byte[] buffer)
        {
            buffer[0] = 0x9F;
            buffer[1] = 0xEE;
            return buffer.Length;
        }
        public int BulkRead(byte[] buffer, int timeoutMs)
        {
            if (!Incoming.TryDequeue(out var packet)) return Empty ? 0 : -1;
            packet.CopyTo(buffer, 0);
            return packet.Length;
        }
        public void BulkWrite(byte[] data, int timeoutMs) => Written.AddRange(data);
        public void Dispose() { }
    }

    [Theory] // Checked against the divisor formula in FTDI application note AN232B-05.
    [InlineData(9600, 0x4138, 0)]    // 312.5
    [InlineData(10400, 0x4120, 0)]   // 288.5
    [InlineData(19200, 0x809C, 0)]   // 156.25
    [InlineData(38400, 0xC04E, 0)]   // 78.125
    public void Ftdi_baud_rate(int baud, int value, int index) => Assert.Equal((value, index), FtdiCable.BaudRegisters(baud));

    [Theory]
    [InlineData(9600)]
    [InlineData(10400)]
    public void Ch340_baud_rate_is_close(int baud)
    {
        var (first, second) = Ch340Cable.BaudRegisters(baud);
        var factor = 0x10000 - ((first & 0xFF00) | second);
        var actual = 1532620800.0 / Math.Pow(8, 3 - (first & 7)) / factor;
        Assert.InRange(actual / baud, 0.99, 1.01);
        Assert.Equal(0x80, first & 0x80);
    }

    [Fact]
    public void Ftdi_status_bytes_are_removed_and_empty_packets_skipped()
    {
        var usb = new FakeUsb();
        var cable = new FtdiCable(usb, 0x0600, 10400);
        usb.Incoming.Enqueue([1, 96]);
        usb.Incoming.Enqueue([1, 96, 0x55, 0x01]);
        usb.Incoming.Enqueue([1, 96, 0x8A]);
        Assert.Equal([0x55, 0x01, 0x8A], new[] { cable.ReadByte(), cable.ReadByte(), cable.ReadByte() });
    }

    [Fact]
    public void Ftdi_break_keeps_the_line_settings()
    {
        var usb = new FakeUsb();
        var cable = new FtdiCable(usb, 0x0600, 10400);
        cable.SetParity(Parity.Even);
        usb.Sent.Clear();
        cable.SetBreak(true);
        cable.SetBreak(false);
        Assert.Equal([(4, 0x4208, 1), (4, 0x0208, 1)], usb.Sent);
    }

    [Fact]
    public void Ch340_break_switches_the_transmitter()
    {
        var usb = new FakeUsb();
        var cable = new Ch340Cable(usb, 10400);
        usb.Sent.Clear();
        cable.SetBreak(true);
        cable.SetBreak(false);
        Assert.Equal([(0x9A, 0x1805, 0xAE9E), (0x9A, 0x1805, 0xEE9F)], usb.Sent);
    }

    [Fact]
    public void Silence_times_out_and_unplugging_is_told_apart()
    {
        var usb = new FakeUsb();
        var cable = new Ch340Cable(usb, 10400) { ReadTimeout = 30 };
        Assert.Throws<TimeoutException>(() => cable.ReadByte());
        usb.IsConnected = false;
        Assert.Throws<CableUnpluggedException>(() => cable.ReadByte());
    }

    [Theory]
    [InlineData(0x0403, 0x6001, typeof(FtdiCable))]
    [InlineData(0x1A86, 0x7523, typeof(Ch340Cable))]
    [InlineData(0x1234, 0x5678, null)]
    public void Cable_is_recognized(int vendor, int product, Type? expected) =>
        Assert.Equal(expected, UsbCable.Create(vendor, product, 0x0600, new FakeUsb(), 10400)?.GetType());
}
