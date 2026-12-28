using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using BitFab.KW1281Test.Interface;
using Kw1281Mobile.Explain;
using Kw1281Mobile.Simulation;
using Kw1281Mobile.Usb;

namespace Kw1281Mobile.App;

internal enum Page { Home, Scan, Module, Live, About }

/// <summary>What the app is showing and doing. Outlives the view when Android recreates it.</summary>
public sealed class Session
{
    private readonly DiagnosticRunner _runner;
    private readonly Stack<Page> _back = new();
    private Dictionary<int, SimulatedModule>? _demoCar;

    public Session(IPhone phone)
    {
        Phone = phone;
        _runner = new DiagnosticRunner(Open);
        _runner.LineWritten += line => Dispatcher.UIThread.Post(() =>
        {
            CurrentLine = line;
            LiveLines.Add(line);
            Changed?.Invoke();
        });
        phone.CableChanged += () => Dispatcher.UIThread.Post(() => Changed?.Invoke());

        Language = phone.LoadSetting("language") switch
        {
            "de" => Language.German,
            "en" => Language.English,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? Language.German : Language.English
        };
    }

    internal IPhone Phone { get; }

    /// <summary>Raised on the UI thread.</summary>
    internal event Action? Changed;

    internal Language Language { get; private set; }
    internal Page Page { get; private set; } = Page.Home;
    internal bool Demo => _demoCar != null;
    internal bool Busy { get; private set; }
    internal bool CanRun => Demo || Phone.Cable == CableState.Ready;
    internal Text? Problem { get; private set; }

    // The full check
    internal List<ModuleReport> Scan { get; } = [];
    internal int? ScanAt { get; private set; }

    // One module
    internal int ModuleAddress { get; private set; }
    internal ModuleReport? Module { get; private set; }
    internal bool ShowOriginal { get; private set; }
    internal bool ShowProtocol { get; private set; }
    internal bool AskToClear { get; private set; }

    // While something runs
    internal ToolLine? CurrentLine { get; private set; }
    internal List<ToolLine> LiveLines { get; } = [];
    internal LiveReading? Reading { get; private set; }
    internal int Group => _runner.LiveGroup;

    internal string T(Text text) => text.In(Language);

    internal void SetLanguage(Language language)
    {
        Language = language;
        Phone.SaveSetting("language", language == Language.German ? "de" : "en");
        Changed?.Invoke();
    }

    internal void SetDemo(bool on)
    {
        _demoCar = on ? SimulatedCar.DemoCar() : null;
        Problem = null;
        Scan.Clear();
        Module = null;
        Changed?.Invoke();
    }

    internal void Go(Page page)
    {
        _back.Push(Page);
        Page = page;
        Problem = null;
        Changed?.Invoke();
    }

    /// <summary>Returns false when there is nowhere to go back to.</summary>
    internal bool GoBack()
    {
        if (AskToClear)
        {
            Confirm(false);
            return true;
        }
        if (_back.Count == 0)
        {
            return false;
        }
        if (Busy)
        {
            _runner.Stop();
        }
        Page = _back.Pop();
        Problem = null;
        Changed?.Invoke();
        return true;
    }

    internal void Stop() => _runner.Stop();

    internal Task StartScan()
    {
        Scan.Clear();
        ScanAt = null;
        if (Page != Page.Scan)
        {
            Go(Page.Scan);
        }
        return Run(async () =>
        {
            await _runner.ReadModules(Modules.All.Select(m => m.Address).ToList(),
                address => Dispatcher.UIThread.Post(() =>
                {
                    ScanAt = address;
                    Changed?.Invoke();
                }),
                report => Dispatcher.UIThread.Post(() =>
                {
                    Scan.Add(report);
                    Changed?.Invoke();
                }));
        });
    }

    internal void OpenReport(ModuleReport report)
    {
        ModuleAddress = report.Address;
        Module = report;
        ShowProtocol = false;
        Go(Page.Module);
    }

    internal Task StartModule(int address)
    {
        ModuleAddress = address;
        ShowProtocol = false;
        if (Page != Page.Module)
        {
            Go(Page.Module);
        }
        return RunModule(() => _runner.ReadModule(address));
    }

    internal void Confirm(bool ask)
    {
        AskToClear = ask;
        Changed?.Invoke();
    }

    internal Task ClearFaults()
    {
        AskToClear = false;
        var address = ModuleAddress;
        var before = Module?.Faults.Count ?? 0;
        return RunModule(() => _runner.ClearFaults(address, before));
    }

    private Task RunModule(Func<Task<ModuleReport>> work)
    {
        Module = null;
        return Run(async () =>
        {
            var report = await work();
            Module = report;
            var i = Scan.FindIndex(m => m.Address == report.Address);
            if (i >= 0)
            {
                Scan[i] = report;
            }
        });
    }

    internal Task StartLive()
    {
        if (Page != Page.Live)
        {
            _runner.LiveGroup = 1;
            Go(Page.Live);
        }
        Reading = null;
        return Run(() => _runner.ReadLive(ModuleAddress, reading => Dispatcher.UIThread.Post(() =>
        {
            Reading = reading;
            Changed?.Invoke();
        })));
    }

    internal void ChangeGroup(int step)
    {
        _runner.LiveGroup = Math.Clamp(_runner.LiveGroup + step, 1, 255);
        Changed?.Invoke();
    }

    internal void ToggleOriginal()
    {
        ShowOriginal = !ShowOriginal;
        Changed?.Invoke();
    }

    internal void ToggleProtocol()
    {
        ShowProtocol = !ShowProtocol;
        Changed?.Invoke();
    }

    internal void Share(IReadOnlyList<ModuleReport> modules) =>
        Phone.Share(T(Strings.AppName), Report.Write(modules, Demo, Language));

    private async Task Run(Func<Task> work)
    {
        if (Busy)
        {
            return;
        }
        Busy = true;
        Problem = null;
        CurrentLine = null;
        LiveLines.Clear();
        Phone.KeepScreenOn(true);
        Changed?.Invoke();
        try
        {
            await work();
        }
        catch (CableUnpluggedException)
        {
            Problem = Strings.Unplugged;
        }
        catch (Exception ex)
        {
            Problem = Strings.CableError;
            LiveLines.Add(new ToolLine(DateTime.Now, ex.Message));
        }
        finally
        {
            Busy = false;
            ScanAt = null;
            Phone.KeepScreenOn(false);
            // Reports posted by the worker arrive before this one.
            Dispatcher.UIThread.Post(() => Changed?.Invoke());
        }
    }

    private IInterface Open()
    {
        if (_demoCar is { } car)
        {
            return new SimulatedCar(car);
        }
        return Phone.Cable == CableState.Ready ? Phone.OpenCable() : throw new IOException("No cable.");
    }
}
