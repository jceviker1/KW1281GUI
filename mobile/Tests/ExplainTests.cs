using System.Linq;
using BitFab.KW1281Test.Blocks;
using Kw1281Mobile.Explain;
using Xunit;

namespace Kw1281Mobile.Tests;

public class ExplainTests
{
    [Theory]
    [InlineData(16684, "P0300")]
    [InlineData(16804, "P0420")]
    [InlineData(17978, "P1570")]
    [InlineData(18010, "P1602")]
    [InlineData(18434, "P2002")]
    [InlineData(1176, null)]
    [InlineData(65535, null)]
    public void Vag_numbers_turn_into_p_codes(int code, string? expected) => Assert.Equal(expected, FaultCatalog.PCode(code));

    [Fact]
    public void Fault_is_explained_in_both_languages()
    {
        var fault = new FaultEntry(1176, 7, false, "01176 - 07-00");
        var en = FaultCatalog.Explain(fault, false, Language.English);
        var de = FaultCatalog.Explain(fault, false, Language.German);
        Assert.Equal(("Key not accepted", "The signal is too weak", "Present now"), (en.Title, en.Detail, en.When));
        Assert.Equal(("Schlüssel nicht erkannt", "Signal zu klein", "Liegt jetzt vor"), (de.Title, de.Detail, de.When));
    }

    [Fact]
    public void Unknown_fault_says_so()
    {
        var fault = FaultCatalog.Explain(new FaultEntry(1999, 99, false, "01999 - 99-00"), false, Language.German);
        Assert.False(fault.Known);
        Assert.Null(fault.Detail);
        Assert.Contains("01999", fault.Title);
    }

    [Fact]
    public void Kwp2000_status_is_not_guessed()
    {
        var fault = FaultCatalog.Explain(new FaultEntry(16684, 7, true, "16684 - 07-10"), true, Language.English);
        Assert.Null(fault.Detail);
        Assert.Equal("Stored in the module", fault.When);
        Assert.False(fault.Intermittent);
    }

    [Theory]
    [InlineData(1, 40, 94, "Engine speed", "752 rpm", "Drehzahl", "752 U/min")]
    [InlineData(5, 10, 188, "Temperature", "88.0 °C", "Temperatur", "88,0 °C")]
    [InlineData(6, 75, 184, "Voltage", "13.8 V", "Spannung", "13,8 V")]
    [InlineData(10, 1, 1, "Value 1", "Warm", "Wert 1", "Warm")]
    [InlineData(10, 1, 0, "Value 1", "Cold", "Wert 1", "Kalt")]
    [InlineData(27, 75, 134, "Timing angle", "4.5 ° before TDC", "Steuerwinkel", "4,5 ° vor OT")]
    [InlineData(17, 79, 75, "Value 1", "OK", "Wert 1", "OK")]
    [InlineData(26, 10, 90, "Temperature", "80 °C", "Temperatur", "80 °C")]
    [InlineData(3, 25, 60, "Angle", "3.0°", "Winkel", "3,0°")]
    public void Live_values_are_readable(byte id, byte a, byte b, string labelEn, string valueEn, string labelDe, string valueDe)
    {
        var value = new SensorValue(id, a, b);
        var en = LiveValues.Describe(0x01, 1, 1, value, Language.English);
        var de = LiveValues.Describe(0x01, 1, 1, value, Language.German);
        Assert.Equal((labelEn, valueEn), (en.Label, en.Value));
        Assert.Equal((labelDe, valueDe), (de.Label, de.Value));
    }

    [Fact]
    public void Kwp2000_output_is_parsed()
    {
        var report = new ModuleReport { Address = 1 };
        OutputParser.Apply(report,
        [
            "ECU identification: 9B 30",
            "  As text: 03G906016AB  SW 5516  R4 1,9L EDC G000SG",
            "  Coding: 0000072 (0x000048)",
            "  Workshop code (WSC): 1234   Importer: 111   Equipment: 222",
            "Fault codes:",
            "    16785 - 96-00",
        ]);
        Assert.Equal(("03G906016AB", "SW 5516 R4 1,9L EDC G000SG"), (report.PartNumber, report.Component));
        Assert.Equal(("0000072", "1234"), (report.Coding, report.WorkshopCode));
        Assert.Equal(16785, Assert.Single(report.Faults).Code);
        Assert.Equal(ModuleStatus.Faults, report.Status);
    }

    [Fact]
    public void Cleared_without_a_new_list_is_not_reported_as_healthy()
    {
        var report = new ModuleReport { Address = 1, Status = ModuleStatus.Incomplete };
        OutputParser.Apply(report, ["Fault codes cleared."]);
        Assert.Equal(ModuleStatus.Incomplete, report.Status);
    }

    [Fact]
    public void Unknown_tool_line_is_shown_as_it_is()
    {
        var line = ToolLines.Explain("Something Greg adds later", Language.German);
        Assert.Equal(("Something Greg adds later", false), (line.Text, line.Known));
    }

    [Fact]
    public void Every_explained_text_has_both_languages()
    {
        foreach (var module in Modules.All)
        {
            Assert.All(new[] { module.Name.En, module.Name.De, module.Purpose.En, module.Purpose.De }, Assert.NotEmpty);
        }
        for (var code = 0; code < 0x10000; code++)
        {
            foreach (var language in new[] { Language.English, Language.German })
            {
                var fault = FaultCatalog.Explain(new FaultEntry(code, code % 83, false, ""), false, language);
                Assert.True(fault.Title.Length > 0 && fault.Meaning.Length > 0 && fault.NextStep.Length > 0);
            }
        }
        Assert.InRange(FaultCatalog.Count, 200, 5000);
    }
}
