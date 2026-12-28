using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;
using Kw1281Mobile.App;

namespace Kw1281Mobile.Droid;

[Application]
public class MainApplication : AvaloniaAndroidApplication<App.App>
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership)
    {
    }

    public override void OnCreate()
    {
        // The timing towards the car is tight, so the thread that talks to it goes first.
        DiagnosticRunner.PrepareThread = () =>
            Android.OS.Process.SetThreadPriority(Android.OS.ThreadPriority.UrgentAudio);
        App.App.Phone = () => new AndroidPhone(this);
        base.OnCreate();
    }
}
