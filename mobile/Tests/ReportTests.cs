using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Kw1281Mobile.App;
using Kw1281Mobile.Explain;
using Xunit;

namespace Kw1281Mobile.Tests;

public class ReportTests
{
    private static ModuleReport Module(int address, ModuleStatus status, params string[] lines)
    {
        var report = new ModuleReport { Address = address, Status = status };
        report.Lines.AddRange(lines.Select(l => new ToolLine(DateTime.Now, l)));
        return report;
    }

    private static int Pages(IReadOnlyList<ModuleReport> modules, Language language)
    {
        using var stream = new MemoryStream();
        PdfReport.Write(stream, modules, false, language);
        var text = Encoding.Latin1.GetString(stream.ToArray());
        Assert.StartsWith("%PDF", text);
        Assert.Contains("%%EOF", text);
        return text.Split("/Type /Page\n").Length - 1;
    }

    [Theory]
    [InlineData(Language.English)]
    [InlineData(Language.German)]
    public void Every_status_can_be_written(Language language)
    {
        var modules = Enum.GetValues<ModuleStatus>().Select((s, i) => Module(i + 1, s, "Sending wakeup message", "")).ToList();
        modules.Add(Module(0x99, ModuleStatus.Faults, "ECU: \0\u0001 \uFFFD"));
        modules[^1].Faults.Add(new FaultEntry(65000, 99, false, "65000 - 99-00"));
        Assert.True(Pages(modules, language) >= 1);
        foreach (var module in modules)
        {
            Assert.True(Pages([module], language) >= 1);
        }
        Assert.True(Pages([Module(1, ModuleStatus.NoAnswer), Module(2, ModuleStatus.NoAnswer)], language) >= 1);
    }

    [Fact]
    public void Long_original_text_runs_over_several_pages()
    {
        var lines = Enumerable.Range(0, 300).Select(i => $"Line {i}").Append(new string('F', 5000)).ToArray();
        Assert.True(Pages([Module(1, ModuleStatus.NoFaults, lines)], Language.English) > 3);
    }
}
