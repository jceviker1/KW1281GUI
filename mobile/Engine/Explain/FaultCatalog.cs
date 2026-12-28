using System;
using System.Collections.Generic;
using System.IO;

namespace Kw1281Mobile.Explain;

/// <param name="CodeText">The number to search for, such as "01176" or "P0300 (16684)".</param>
/// <param name="Known">False when the app has no description for this code.</param>
/// <param name="Safety">True for brakes, airbags, steering and oil pressure.</param>
public sealed record ExplainedFault(
    string CodeText, string Title, string? Detail, string When, string Meaning, string NextStep,
    bool Known, bool Safety, bool Intermittent, string Raw);

/// <summary>Plain-language descriptions of fault codes. The texts live in faults.tsv and advice.tsv.</summary>
public static class FaultCatalog
{
    private sealed record Advice(bool Safety, Text Meaning, Text NextStep);
    private sealed record Entry(Text Title, Advice Advice);

    private static readonly Dictionary<string, Advice> AdviceByKey = LoadAdvice();
    private static readonly Dictionary<string, Entry> Entries = LoadEntries();

    public static int Count => Entries.Count;

    /// <summary>
    /// VAG numbers from 16384 up are ordinary P-codes in disguise: 16384 is P0000, 17408 is P1000,
    /// 18432 is P2000 and 19456 is P3000.
    /// </summary>
    public static string? PCode(int code)
    {
        if (code is < 16384 or > 20479)
        {
            return null;
        }
        var number = code - 16384;
        return number % 1024 > 999 ? null : $"P{number / 1024}{number % 1024:D3}";
    }

    public static ExplainedFault Explain(FaultEntry fault, bool isKwp2000, Language language)
    {
        var pCode = PCode(fault.Code);
        var codeText = pCode == null ? $"{fault.Code:D5}" : $"{pCode} ({fault.Code:D5})";
        // KWP2000 modules use this number differently, so it is not explained for them.
        var detail = isKwp2000 ? null : FaultDetails.Get(fault.Detail)?.In(language);
        var when = isKwp2000
            ? new Text("Stored in the module", "Im Steuergerät gespeichert")
            : fault.Intermittent
                ? new Text("Comes and goes", "Tritt zeitweise auf")
                : new Text("Present now", "Liegt jetzt vor");

        var known = Entries.TryGetValue(pCode ?? $"{fault.Code}", out var entry);
        var title = entry?.Title ?? new Text($"Fault {codeText}", $"Fehler {codeText}");
        var meaning = entry?.Advice.Meaning ?? new Text(
            "The app has no description for this number yet.",
            "Für diese Nummer hat die App noch keine Beschreibung.");
        var next = entry?.Advice.NextStep ?? new Text(
            $"Search the internet for \"VAG {pCode ?? $"{fault.Code:D5}"}\".",
            $"Im Internet nach \"VAG {pCode ?? $"{fault.Code:D5}"}\" suchen.");

        return new ExplainedFault(codeText, title.In(language), detail, when.In(language), meaning.In(language),
            next.In(language), known, entry?.Advice.Safety ?? false, !isKwp2000 && fault.Intermittent, fault.Raw);
    }

    private static Dictionary<string, Advice> LoadAdvice()
    {
        var result = new Dictionary<string, Advice>();
        foreach (var c in Rows("advice.tsv"))
        {
            result.Add(c[0], new Advice(c[1] == "!", new Text(c[2], c[3]), new Text(c[4], c[5])));
        }
        return result;
    }

    private static Dictionary<string, Entry> LoadEntries()
    {
        var result = new Dictionary<string, Entry>();
        foreach (var c in Rows("faults.tsv"))
        {
            result.Add(c[0], new Entry(new Text(c[1], c[2]), AdviceByKey[c[3]]));
        }
        return result;
    }

    private static IEnumerable<string[]> Rows(string resource)
    {
        using var reader = new StreamReader(
            typeof(FaultCatalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is missing."));
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0 && line[0] != '#')
            {
                yield return line.Split('\t');
            }
        }
    }
}
