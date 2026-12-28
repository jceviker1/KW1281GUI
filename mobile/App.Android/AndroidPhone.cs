using System;
using System.IO;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.Views;
using AndroidX.Core.Content;
using BitFab.KW1281Test.Interface;
using Kw1281Mobile.App;
using Kw1281Mobile.Usb;

namespace Kw1281Mobile.Droid;

/// <summary>Everything the app needs from Android.</summary>
internal sealed class AndroidPhone : IPhone
{
    // Same as the desktop app: the speed Greg's tool opens the port with.
    private const int BaudRate = 10400;
    private const string PermissionAction = "io.github.jceviker1.kw1281mobile.USB_PERMISSION";

    private readonly Context _context;
    private readonly UsbManager? _usb;
    private readonly ISharedPreferences? _settings;
    private readonly CableReceiver _receiver;

    internal static AndroidPhone? Current { get; private set; }

    public AndroidPhone(Context context)
    {
        Current = this;
        _context = context;
        _usb = (UsbManager?)context.GetSystemService(Context.UsbService);
        _settings = context.GetSharedPreferences("settings", FileCreationMode.Private);
        _receiver = new CableReceiver(Refresh);

        var filter = new IntentFilter(PermissionAction);
        filter.AddAction(UsbManager.ActionUsbDeviceAttached);
        filter.AddAction(UsbManager.ActionUsbDeviceDetached);
        ContextCompat.RegisterReceiver(context, _receiver, filter, ContextCompat.ReceiverNotExported);
        Refresh();
    }

    public CableState Cable { get; private set; }
    public string? CableName { get; private set; }
    public event Action? CableChanged;

    internal void Refresh()
    {
        var (state, name) = Look();
        if (state == Cable && name == CableName)
        {
            return;
        }
        (Cable, CableName) = (state, name);
        CableChanged?.Invoke();
    }

    private (CableState, string?) Look()
    {
        if (FindCable() is { } device)
        {
            var name = CableModel.Find(device.VendorId, device.ProductId)!.Name;
            return (_usb!.HasPermission(device) ? CableState.Ready : CableState.NeedsPermission, name);
        }
        // Hubs, headphones and the like are not worth a warning. Other serial chips are.
        var serial = Devices().Any(d => SerialChipVendors.Contains(d.VendorId) || d.DeviceClass == UsbClass.Comm);
        return (serial ? CableState.Unsupported : CableState.None, null);
    }

    // FTDI, QinHeng (CH340), Silicon Labs (CP210x), Prolific (PL2303)
    private static readonly int[] SerialChipVendors = [0x0403, 0x1A86, 0x10C4, 0x067B];

    private UsbDevice[] Devices() => _usb?.DeviceList?.Values.ToArray() ?? [];

    private UsbDevice? FindCable() =>
        Devices().FirstOrDefault(d => CableModel.Find(d.VendorId, d.ProductId) != null);

    public void AskForCable()
    {
        if (FindCable() is not { } device)
        {
            Refresh();
            return;
        }
        // Android fills in the answer, so the intent has to be mutable, and then has to name its receiver.
        var intent = new Intent(PermissionAction).SetPackage(_context.PackageName);
        var flags = OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0;
        _usb!.RequestPermission(device, PendingIntent.GetBroadcast(_context, 0, intent, flags));
    }

    public IInterface OpenCable()
    {
        var device = FindCable() ?? throw new CableUnpluggedException();
        var transport = new AndroidUsbTransport(_usb!, device);
        try
        {
            return UsbCable.Create(device.VendorId, device.ProductId, transport.DeviceVersion, transport, BaudRate)
                ?? throw new IOException("This cable is not supported.");
        }
        catch
        {
            transport.Dispose();
            throw;
        }
    }

    public void Share(string title, string text)
    {
        var send = new Intent(Intent.ActionSend);
        send.SetType("text/plain");
        send.PutExtra(Intent.ExtraSubject, title);
        send.PutExtra(Intent.ExtraText, text);
        MainActivity.Current?.StartActivity(Intent.CreateChooser(send, title));
    }

    public void KeepScreenOn(bool on)
    {
        var window = MainActivity.Current?.Window;
        if (on)
        {
            window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        }
        else
        {
            window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        }
    }

    public string? LoadSetting(string name) => _settings?.GetString(name, null);

    public void SaveSetting(string name, string value)
    {
        using var edit = _settings?.Edit();
        edit?.PutString(name, value)?.Apply();
    }

    private sealed class CableReceiver(Action changed) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent) => changed();
    }
}
