using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kw1281Mobile.Explain;
using Kw1281Mobile.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace Kw1281Mobile.Tests;

/// <summary>Greg's real protocol code, talking byte by byte to a simulated car.</summary>
public class CarTests(ITestOutputHelper output)
{
    private static DiagnosticRunner Runner(bool realTime = false)
    {
        var car = SimulatedCar.DemoCar();
        return new DiagnosticRunner(() => new SimulatedCar(car, realTime));
    }

    [Fact]
    public async Task Cluster_is_identified_and_its_faults_are_read()
    {
        var report = await Runner().ReadModule(0x17);
        foreach (var line in report.Lines)
        {
            output.WriteLine($"{line.Text}\n      -> {ToolLines.Explain(line.Text, Language.German).Text}");
        }

        Assert.Equal(ModuleStatus.Faults, report.Status);
        Assert.Equal("6Q0920800XX", report.PartNumber);
        Assert.Equal("KOMBIINSTRUMENT DEMO", report.Component);
        Assert.Equal("01141", report.Coding);
        Assert.Equal("WVWZZZ9NZ2Y000000", report.Vin);
        Assert.Equal("VWZ7Z0D0000000", report.ImmobilizerId);
        Assert.Equal(["01128 - 35-10", "01176 - 07-00"], report.Faults.Select(f => f.Raw));
        Assert.True(report.Faults[0].Intermittent);
        Assert.False(report.Faults[1].Intermittent);
        Assert.All(report.Lines, l => Assert.True(ToolLines.Explain(l.Text, Language.English).Known, l.Text));
    }

    [Fact]
    public async Task Clearing_reads_again_and_shows_what_came_back()
    {
        var report = await Runner().ClearFaults(0x17, 2);
        Assert.Equal(ModuleStatus.Faults, report.Status);
        Assert.Equal("01176 - 07-00", Assert.Single(report.Faults).Raw);
        Assert.Equal(2, report.FaultsBeforeClearing);

        report = await Runner().ClearFaults(0x01, 1);
        Assert.Equal(ModuleStatus.NoFaults, report.Status);
    }

    [Fact]
    public async Task Silent_module_is_not_reported_as_healthy()
    {
        var report = await Runner().ReadModule(0x56);
        Assert.Equal(ModuleStatus.NoAnswer, report.Status);
        Assert.All(report.Lines, l => Assert.True(ToolLines.Explain(l.Text, Language.German).Known, l.Text));
    }

    [Fact]
    public async Task Full_check_skips_missing_modules_quickly()
    {
        var seen = new List<int>();
        var reports = await Runner().ReadModules([0x01, 0x02, 0x03], seen.Add, null);
        Assert.Equal([0x01, 0x02, 0x03], seen);
        Assert.Equal([ModuleStatus.Faults, ModuleStatus.NoAnswer, ModuleStatus.NoFaults], reports.Select(r => r.Status));
        Assert.Equal("P0300 (16684)", FaultCatalog.Explain(reports[0].Faults[0], false, Language.English).CodeText);
    }

    [Fact]
    public async Task Connection_lost_after_waking_up_is_incomplete_not_healthy()
    {
        var car = SimulatedCar.DemoCar();
        var runner = new DiagnosticRunner(() => new DyingCar(new SimulatedCar(car, false), bytes: 60));
        var report = await runner.ReadModule(0x03);
        Assert.Equal(ModuleStatus.Incomplete, report.Status);
        Assert.Empty(report.Faults);
        Assert.NotNull(report.Problem);
    }

    [Fact]
    public async Task Unplugging_the_cable_is_reported()
    {
        var car = SimulatedCar.DemoCar();
        var runner = new DiagnosticRunner(() => new DyingCar(new SimulatedCar(car, false), 60, unplug: true));
        await Assert.ThrowsAsync<Usb.CableUnpluggedException>(() => runner.ReadModule(0x03));
        Assert.False(runner.IsBusy);
    }

    [Fact]
    public async Task Live_values_change_group_and_end_politely()
    {
        var runner = Runner(realTime: true);
        runner.LiveGroup = 22;
        var readings = new List<LiveReading>();
        var report = await runner.ReadLive(0x17, r =>
        {
            readings.Add(r);
            if (readings.Count == 2) runner.LiveGroup = 99;
            if (readings.Count == 4) runner.Stop();
        });

        Assert.Equal([22, 22, 99, 99], readings.Select(r => r.Group));
        Assert.Null(readings[3].Values);
        Assert.Contains(report.Lines, l => l.Text == "Sending EndCommunication block");

        var german = readings[0].Values!.Select((v, i) => LiveValues.Describe(0x17, 22, i + 1, v, Language.German)).ToList();
        Assert.Equal("Motorstart erlaubt: Ja", $"{german[0].Label}: {german[0].Value}");
        Assert.Equal("Anzahl angelernter Schlüssel: 2", $"{german[3].Label}: {german[3].Value}");
    }

    [Fact]
    public async Task Stop_ends_a_running_check()
    {
        var runner = Runner();
        var task = runner.ReadModule(0x56);
        await Task.Delay(800);
        runner.Stop();
        var report = await task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(ModuleStatus.Stopped, report.Status);
    }
}
