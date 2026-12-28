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
    string? LoadSetting(string name);
    void SaveSetting(string name, string value);
}
