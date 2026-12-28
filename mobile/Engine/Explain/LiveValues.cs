using System.Globalization;
using System.Text.RegularExpressions;
using BitFab.KW1281Test.Blocks;

namespace Kw1281Mobile.Explain;

public sealed record LiveValueView(string Label, string Value, string Original);

/// <summary>Turns a measuring value from Greg's decoder into a label and a readable number.</summary>
public static partial class LiveValues
{
    [GeneratedRegex(@"(?<=\d)\.(?=\d)")]
    private static partial Regex DecimalPoint();

    [GeneratedRegex(@"-?\d+\.\d{3,}")]
    private static partial Regex LongNumber();

    public static LiveValueView Describe(int address, int group, int position, SensorValue value, Language language)
    {
        var original = Original(value);
        var known = Known(address, group, position, original);
        var label = known?.Label ?? Quantity(original);
        var text = known?.Value?.In(language) ?? Localize(original, language);
        return new LiveValueView(
            label?.In(language) ?? new Text($"Value {position}", $"Wert {position}").In(language), text, original);
    }

    /// <summary>Greg's own text, always with a decimal point.</summary>
    public static string Original(SensorValue value)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            return value.ToString();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    // Only groups whose meaning was seen on a real car are named. Everything else is named by its unit.
    private static (Text Label, Text? Value)? Known(int address, int group, int position, string original)
    {
        if (address != 0x17 || group != 22)
        {
            return null;
        }
        var yes = original.StartsWith('1');
        var yesNo = yes ? new Text("Yes", "Ja") : new Text("No", "Nein");
        return position switch
        {
            1 => (new("Engine start allowed", "Motorstart erlaubt"), yesNo),
            2 => (new("Engine module answers", "Motorsteuergerät antwortet"), yesNo),
            3 => (new("Key recognized", "Schlüssel erkannt"), yesNo),
            4 => (new("Number of learned keys", "Anzahl angelernter Schlüssel"),
                original.Split('.')[0] is var n ? new Text(n, n) : null),
            _ => null
        };
    }

    private static Text? Quantity(string original)
    {
        var unit = original[(original.LastIndexOf(' ') + 1)..];
        return unit switch
        {
            "rpm" => new("Engine speed", "Drehzahl"),
            "km/h" => new("Speed", "Geschwindigkeit"),
            "°C" or "C" => new("Temperature", "Temperatur"),
            "V" or "mV" => new("Voltage", "Spannung"),
            "A" or "mA" => new("Current", "Strom"),
            "\u2126" or "Ohm" or "kOhm" or "mOhm" => new("Resistance", "Widerstand"),
            "mbar" or "bar" => new("Pressure", "Druck"),
            "ms" or "s" or "sec" => new("Time", "Zeit"),
            "%" => new("Percentage", "Anteil"),
            "g/s" => new("Air flow", "Luftmasse"),
            "l/h" => new("Fuel consumption", "Kraftstoffverbrauch"),
            "km" => new("Distance", "Strecke"),
            "l" => new("Volume", "Volumen"),
            "°ATDC" or "°BTDC" => new("Timing angle", "Steuerwinkel"),
            "Deg" or "k/w" => new("Angle", "Winkel"),
            "Nm" => new("Torque", "Drehmoment"),
            _ => null
        };
    }

    internal static string Localize(string original, Language language)
    {
        var german = language == Language.German;
        var text = LongNumber().Replace(original, m =>
            double.Parse(m.Value, CultureInfo.InvariantCulture).ToString("0.##", CultureInfo.InvariantCulture));
        text = text.Trim('"');
        text = text switch
        {
            "Cold" => german ? "Kalt" : "Cold",
            "Warm" => "Warm",
            "Map 1" => german ? "Kennfeld 1" : "Map 1",
            "Map 2" => german ? "Kennfeld 2" : "Map 2",
            _ => text
        };
        text = text.Replace("°ATDC", german ? "° nach OT" : "° after TDC")
                   .Replace("°BTDC", german ? "° vor OT" : "° before TDC")
                   .Replace(" Deg k/w", "° KW".Replace("KW", german ? "KW" : "crank"))
                   .Replace(" Deg", "°")
                   .Replace(" deg/s", "°/s")
                   .Replace(" sec", " s")
                   .Replace("Ohm", "\u2126");
        text = Regex.Replace(text, @"(?<=\d) C$", " °C");
        if (german)
        {
            text = text.Replace(" rpm", " U/min").Replace(" months", " Monate");
            if (!Regex.IsMatch(text, @"^\d{4}\.\d{2}\.\d{2}$")) // Dates keep their dots.
            {
                text = DecimalPoint().Replace(text, ",");
            }
        }
        return text;
    }
}
