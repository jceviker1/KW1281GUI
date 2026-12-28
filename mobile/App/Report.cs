using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Kw1281Mobile.Explain;

namespace Kw1281Mobile.App;

/// <summary>The report as plain text, for sharing.</summary>
internal static class Report
{
    public static string Write(IReadOnlyList<ModuleReport> modules, bool demo, Language language)
    {
        string T(Text text) => text.In(language);
        var culture = CultureInfo.GetCultureInfo(language == Language.German ? "de-DE" : "en-GB");
        var s = new StringBuilder();
        s.AppendLine($"{T(Strings.AppName)}, {DateTime.Now.ToString("g", culture)}");
        if (demo)
        {
            s.AppendLine($"{T(Strings.DemoOn)}: {T(Strings.DemoOnHelp)}");
        }
        foreach (var module in modules.Where(m => m.Status != ModuleStatus.NoAnswer))
        {
            s.AppendLine();
            s.AppendLine($"{T(Modules.Get(module.Address).Name)} ({module.Address:X2}): {T(StatusText(module))}");
            foreach (var part in new[] { module.PartNumber, module.Component }.Where(p => p != null))
            {
                s.AppendLine($"  {part}");
            }
            foreach (var fault in module.Faults.Select(f => FaultCatalog.Explain(f, module.IsKwp2000, language)))
            {
                s.AppendLine($"  - {fault.CodeText}: {fault.Title}");
                s.AppendLine($"    {(fault.Detail == null ? "" : fault.Detail + ". ")}{fault.When}. [{fault.Raw}]");
            }
        }
        var silent = modules.Where(m => m.Status == ModuleStatus.NoAnswer).Select(m => T(Modules.Get(m.Address).Name)).ToList();
        if (silent.Count > 0)
        {
            s.AppendLine().AppendLine($"{T(Strings.NoAnswer)}: {string.Join(", ", silent)}");
        }
        s.AppendLine().AppendLine("KW1281Test by Greg Menounos, github.com/gmenounos/kw1281test");
        return s.ToString();
    }

    /// <summary>What the status means, where it needs a sentence.</summary>
    public static Text? StatusHelp(ModuleReport module) => module switch
    {
        { FaultsBeforeClearing: not null, Status: ModuleStatus.NoFaults } => Strings.Cleared,
        { FaultsBeforeClearing: not null, Status: ModuleStatus.Faults } => Strings.ClearedSome,
        { FaultsBeforeClearing: not null } => Strings.ClearFailed,
        { Status: ModuleStatus.NoFaults } => Strings.NoFaultsHelp,
        { Status: ModuleStatus.NoAnswer } => Strings.NoAnswerHelp,
        { Status: ModuleStatus.Incomplete } => Strings.IncompleteHelp,
        { Status: ModuleStatus.Stopped } => Strings.StoppedHelp,
        _ => (Text?)null
    };

    /// <summary>What the module says about itself. Leaves out what it did not say.</summary>
    public static List<(Text Name, string Value)> Facts(ModuleReport module) =>
        new (Text Name, string? Value)[]
        {
            (Strings.PartNumber, module.PartNumber), (Strings.Component, module.Component),
            (Strings.Coding, module.Coding), (Strings.Workshop, module.WorkshopCode),
            (Strings.Vin, module.Vin), (Strings.Immobilizer, module.ImmobilizerId)
        }.Where(f => !string.IsNullOrEmpty(f.Value)).Select(f => (f.Name, f.Value!)).ToList();

    public static Text StatusText(ModuleReport module) => module.Status switch
    {
        ModuleStatus.NoFaults => Strings.NoFaults,
        ModuleStatus.Faults => Strings.FaultCount(module.Faults.Count),
        ModuleStatus.NoAnswer => Strings.NoAnswer,
        ModuleStatus.Stopped => Strings.Stopped,
        _ => Strings.Incomplete
    };
}
