using System;
using BitFab.KW1281Test.Interface;

namespace Kw1281Mobile.App;

public enum CableState { None, Unsupported, NeedsPermission, Ready }

/// <summary>What the screens need from the device they run on.</summary>
public interface IPhone
{
    CableState Cable { get; }
    /// <summary>Chip name of the plugged-in cable, for example "CH340".</summary>
    string? CableName { get; }
    /// <summary>May be raised on any thread.</summary>
    event Action? CableChanged;
    /// <summary>Shows Android's question whether the app may use the cable.</summary>
    void AskForCable();
    IInterface OpenCable();
    void Share(string title, string text);
    void KeepScreenOn(bool on);
    /// <summary>Opens a file from the reports folder in another app, or shares it. Throws if no app can.</summary>
    void ShowFile(string title, string file, string type, bool share);
    /// <summary>For temporary files. Android may empty it at any time.</summary>
    string CacheFolder { get; }
    /// <summary>Hands an app file to Android, which asks the person before it installs.</summary>
    void InstallApp(string file);
    /// <summary>The installation succeeded, or failed or was declined. May be raised on any thread.</summary>
    event Action<bool>? InstallEnded;
    string? LoadSetting(string name);
    void SaveSetting(string name, string value);
}
