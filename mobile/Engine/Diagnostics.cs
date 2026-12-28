using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kw1281Mobile;

/// <summary>One line exactly as Greg's tool wrote it.</summary>
public sealed record ToolLine(DateTime Time, string Text);

public enum ModuleStatus
{
    /// <summary>The fault memory was read and is empty.</summary>
    NoFaults,
    /// <summary>The fault memory was read and holds entries.</summary>
    Faults,
    /// <summary>Nothing answered at this address.</summary>
    NoAnswer,
    /// <summary>The module answered, but the fault memory could not be read.</summary>
    Incomplete,
    Stopped
}

/// <summary>A stored fault as the tool prints it, for example "01176 - 07-10".</summary>
public sealed record FaultEntry(int Code, int Detail, bool Intermittent, string Raw);

public sealed class ModuleReport
{
    public required int Address { get; init; }
    public ModuleStatus Status { get; set; }
    public bool IsKwp2000 { get; set; }
    public string? PartNumber { get; set; }
    public string? Component { get; set; }
    public string? Coding { get; set; }
    public string? WorkshopCode { get; set; }
    public string? Vin { get; set; }
    public string? ImmobilizerId { get; set; }
    public List<FaultEntry> Faults { get; set; } = [];
    /// <summary>Set after "clear faults": how many were stored before.</summary>
    public int? FaultsBeforeClearing { get; set; }
    public List<ToolLine> Lines { get; } = [];
    /// <summary>What went wrong, if the module was not read completely.</summary>
    public string? Problem { get; set; }
}

/// <summary>Turns the text output of Greg's tool into a report.</summary>
public static partial class OutputParser
{
    [GeneratedRegex(@"^\s*(\d{5}) - (\d{2,3})-(\d{2})\s*$")]
    private static partial Regex FaultLine();

    [GeneratedRegex(@"^\s*([0-9A-Z]{3}[ -]?\d{3}[ -]?\d{3}(?:[ -]?[A-Z]{1,2}(?=\s|$))?)\s*(.*)$", RegexOptions.Singleline)]
    private static partial Regex PartNumber();

    [GeneratedRegex(@"Software Coding (\d+), Workshop Code: (\d+)")]
    private static partial Regex Kwp1281Coding();

    [GeneratedRegex(@"Coding: (\d+) \(0x")]
    private static partial Regex Kwp2000Coding();

    [GeneratedRegex(@"Workshop code \(WSC\): (\d+)")]
    private static partial Regex Kwp2000Workshop();

    [GeneratedRegex(@"(?<![A-Z0-9])[A-HJ-NPR-Z]{3}[A-HJ-NPR-Z0-9]{8}\d{6}(?![A-Z0-9])")]
    private static partial Regex Vin();

    [GeneratedRegex(@"(?<![A-Z0-9])[A-Z]{3}\dZ\d[A-Z]\d{7}(?![A-Z0-9])")]
    private static partial Regex ImmobilizerId();

    public static void Apply(ModuleReport report, IEnumerable<string> lines)
    {
        List<FaultEntry>? faults = null;
        foreach (var line in lines)
        {
            if (line.StartsWith("ECU: ", StringComparison.Ordinal))
            {
                ReadIdentity(report, line[5..]);
            }
            else if (line.StartsWith("  As text: ", StringComparison.Ordinal))
            {
                report.IsKwp2000 = true;
                ReadIdentity(report, line[11..]);
            }
            else if (line == "Fault codes:")
            {
                faults = []; // A later list replaces an earlier one, as after clearing.
            }
            else if (faults != null && FaultLine().Match(line) is { Success: true } m)
            {
                faults.Add(new FaultEntry(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                    m.Groups[3].Value == "10", line.Trim()));
            }
            else if (Kwp2000Coding().Match(line) is { Success: true } coding)
            {
                report.Coding = coding.Groups[1].Value;
            }
            else if (Kwp2000Workshop().Match(line) is { Success: true } workshop)
            {
                report.WorkshopCode = workshop.Groups[1].Value;
            }
        }

        if (faults != null)
        {
            report.Faults = faults.Distinct().ToList();
            report.Status = faults.Count == 0 ? ModuleStatus.NoFaults : ModuleStatus.Faults;
        }
    }

    private static void ReadIdentity(ModuleReport report, string text)
    {
        if (Kwp1281Coding().Match(text) is { Success: true } coding)
        {
            report.Coding = coding.Groups[1].Value;
            report.WorkshopCode = coding.Groups[2].Value;
        }
        if (Vin().Match(text) is { Success: true } vin)
        {
            report.Vin = vin.Value;
        }
        if (ImmobilizerId().Match(text) is { Success: true } immo)
        {
            report.ImmobilizerId = immo.Value;
        }

        var name = Kwp1281Coding().Replace(text, " ");
        name = ImmobilizerId().Replace(Vin().Replace(name, " "), " ");
        name = Regex.Replace(name, @"[^\x20-\x7E]+", " ");
        if (PartNumber().Match(name) is { Success: true } part)
        {
            report.PartNumber = part.Groups[1].Value.Trim();
            name = part.Groups[2].Value;
        }
        name = Regex.Replace(name, @"\s+", " ").Trim();
        report.Component = name.Length > 0 ? name : null;
    }
}
