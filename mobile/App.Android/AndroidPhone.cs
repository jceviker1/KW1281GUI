using System;
using System.IO;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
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

    private const string InstallAction = "io.github.jceviker1.kw1281mobile.INSTALL_STATUS";

    private readonly Context _context;
    private readonly UsbManager? _usb;
    private readonly ISharedPreferences? _settings;
    private readonly Receiver _receiver;

    internal static AndroidPhone? Current { get; private set; }

    public AndroidPhone(Context context)
    {
        Current = this;
        _context = context;
        _usb = (UsbManager?)context.GetSystemService(Context.UsbService);
        _settings = context.GetSharedPreferences("settings", FileCreationMode.Private);
        _receiver = new Receiver(this);

        var filter = new IntentFilter(PermissionAction);
        filter.AddAction(InstallAction);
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
        _usb!.RequestPermission(device, AnswerTo(PermissionAction));
    }

    private PendingIntent AnswerTo(string action)
    {
        // Android fills in the answer, so the intent has to be mutable, and then has to name its receiver.
        var intent = new Intent(action).SetPackage(_context.PackageName);
        var flags = OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0;
        return PendingIntent.GetBroadcast(_context, 0, intent, flags | PendingIntentFlags.UpdateCurrent)!;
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

    public void ShowFile(string title, string file, string type, bool share)
    {
        // Other apps cannot see this app's files, so they get a link that lets them read just this one.
        var link = FileProvider.GetUriForFile(_context, _context.PackageName + ".files", new Java.IO.File(file))!;
        var activity = MainActivity.Current ?? throw new InvalidOperationException("No window.");
        var intent = new Intent(share ? Intent.ActionSend : Intent.ActionView);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        intent.ClipData = ClipData.NewRawUri(title, link); // The share sheet needs it for its preview.
        if (!share)
        {
            intent.SetDataAndType(link, type);
            activity.StartActivity(intent); // Throws if there is no app for PDF files.
            return;
        }
        intent.SetType(type);
        intent.PutExtra(Intent.ExtraSubject, title);
        intent.PutExtra(Intent.ExtraStream, link);
        activity.StartActivity(Intent.CreateChooser(intent, title));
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

    public string CacheFolder => _context.CacheDir!.AbsolutePath;

    public event Action<bool>? InstallEnded;

    public void InstallApp(string file)
    {
        var installer = _context.PackageManager!.PackageInstaller;
        var options = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
        options.SetAppPackageName(_context.PackageName); // Nothing but an update of this app.
        var id = installer.CreateSession(options);
        using var session = installer.OpenSession(id);
        try
        {
            using (var from = File.OpenRead(file))
            using (var to = session.OpenWrite("app", 0, from.Length))
            {
                from.CopyTo(to);
                session.Fsync(to);
            }
            session.Commit(AnswerTo(InstallAction).IntentSender);
        }
        catch
        {
            session.Abandon();
            throw;
        }
        File.Delete(file);
    }

    private void InstallStatus(Intent intent)
    {
        var status = (PackageInstallStatus)intent.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure);
        if (status != PackageInstallStatus.PendingUserAction)
        {
            InstallEnded?.Invoke(status == PackageInstallStatus.Success);
            return;
        }
#pragma warning disable CA1422 // The typed replacement only exists from Android 13 on.
        var question = (Intent?)intent.GetParcelableExtra(Intent.ExtraIntent);
#pragma warning restore CA1422
        if (question != null && MainActivity.Current is { } activity)
        {
            activity.StartActivity(question);
        }
        else
        {
            InstallEnded?.Invoke(false);
        }
    }

    public string? LoadSetting(string name) => _settings?.GetString(name, null);

    public void SaveSetting(string name, string value)
    {
        using var edit = _settings?.Edit();
        edit?.PutString(name, value)?.Apply();
    }

    private sealed class Receiver(AndroidPhone phone) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action == InstallAction)
            {
                phone.InstallStatus(intent);
            }
            else
            {
                phone.Refresh();
            }
        }
    }
}
