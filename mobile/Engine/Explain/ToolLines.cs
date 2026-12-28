using System;
using System.Text.RegularExpressions;

namespace Kw1281Mobile.Explain;

public enum LineKind { Step, Good, Warning, Problem, Detail }

/// <param name="Text">The explanation, or the original when the line is not known.</param>
/// <param name="Known">False when <paramref name="Text"/> is just the original line.</param>
public sealed record ExplainedLine(string Text, LineKind Kind, bool Known);

/// <summary>Explains each line that Greg's tool writes, in either language.</summary>
public static class ToolLines
{
    private sealed record Rule(Regex Pattern, LineKind Kind, Func<Match, Text> Say);

    private static Rule R(string pattern, LineKind kind, string en, string de) =>
        new(new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant), kind,
            m => new Text(m.Result(en), m.Result(de)));

    private static Rule R(string pattern, LineKind kind, Func<Match, Text> say) =>
        new(new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant), kind, say);

    public static ExplainedLine Explain(string line, Language language)
    {
        foreach (var rule in Rules)
        {
            if (rule.Pattern.Match(line) is { Success: true } m)
            {
                return new ExplainedLine(rule.Say(m).In(language), rule.Kind, true);
            }
        }
        return new ExplainedLine(line.Trim(), LineKind.Detail, false);
    }

    private static Text Fault(Match m)
    {
        var entry = new FaultEntry(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Value == "10", m.Value.Trim());
        var en = FaultCatalog.Explain(entry, false, Language.English);
        var de = FaultCatalog.Explain(entry, false, Language.German);
        return new Text($"Fault {en.CodeText}: {en.Title}", $"Fehler {de.CodeText}: {de.Title}");
    }

    // "$1" and friends insert parts of the original line. A literal dollar sign is written "$$".
    private static readonly Rule[] Rules =
    [
        // Waking up
        R(@"^Sending wakeup message \(even parity\)$", LineKind.Step,
            "Knocking on the module's door again, in a second way", "Klopfe auf eine zweite Art beim Steuergerät an"),
        R(@"^Sending wakeup message", LineKind.Step,
            "Knocking on the module's door", "Klopfe beim Steuergerät an"),
        R(@"^Reading sync byte$", LineKind.Step, "Waiting for an answer", "Warte auf eine Antwort"),
        R(@"^Keyword Lsb \$(\w+)$", LineKind.Detail,
            "It answered. First part of its language code: $1", "Es hat geantwortet. Erster Teil des Sprachcodes: $1"),
        R(@"^Keyword Msb \$(\w+)$", LineKind.Detail,
            "Second part of its language code: $1", "Zweiter Teil des Sprachcodes: $1"),
        R(@"^Protocol is KW (\d+)", LineKind.Good,
            "Connected. The module speaks KWP$1", "Verbunden. Das Steuergerät spricht KWP$1"),
        R(@"^Read timed out$", LineKind.Warning, "No answer in time", "Keine Antwort innerhalb der Wartezeit"),
        R(@"^Unexpected sync byte: Expected \$55, Actual \$(\w+)$", LineKind.Warning,
            "Got an answer that could not be understood ($1 instead of 55). This can be a speed mismatch or a disturbed line",
            "Unverständliche Antwort erhalten ($1 statt 55). Ursache kann eine falsche Geschwindigkeit oder eine gestörte Leitung sein"),
        R(@"^Received complement", LineKind.Warning,
            "The module confirmed something different from what was sent", "Das Steuergerät hat etwas anderes bestätigt als gesendet wurde"),
        R(@"^Retrying wakeup message", LineKind.Step, "Trying again", "Neuer Versuch"),
        R(@"^Controller did not wake up\.$", LineKind.Problem,
            "The module did not answer. Things to check:", "Das Steuergerät hat nicht geantwortet. Bitte prüfen:"),
        R(@"^\s+- Are you using a supported cable\?$", LineKind.Detail,
            "Is it a KKL cable (VAG 409.1)?", "Ist es ein KKL-Kabel (VAG 409.1)?"),
        R(@"^\s+- Is the cable plugged in", LineKind.Detail,
            "Is the cable plugged in firmly at the car and the phone?", "Steckt das Kabel fest am Auto und am Handy?"),
        R(@"^\s+- Is the ignition on\?$", LineKind.Detail, "Is the ignition on?", "Ist die Zündung an?"),
        R(@"^\s+- Is the controller address correct\?$", LineKind.Detail,
            "Does this car have this module at all?", "Hat dieses Auto dieses Steuergerät überhaupt?"),
        R(@"^\s+- Is the baud rate correct", LineKind.Detail,
            "A few modules talk at another speed than the app uses", "Einige wenige Steuergeräte sprechen mit einer anderen Geschwindigkeit als die App"),
        R(@"^You can try other software", LineKind.Detail,
            "Another program such as VCDS-Lite can show whether the cable itself works",
            "Ein anderes Programm wie VCDS-Lite kann zeigen, ob das Kabel selbst funktioniert"),
        R(@"^Stopped during wakeup retry\.$|^Stopped\.$", LineKind.Detail,
            "No further attempts", "Keine weiteren Versuche"),
        R(@"^Warning: Unable to disable GC", LineKind.Detail,
            "The phone could not reserve memory in advance. This rarely matters", "Das Handy konnte keinen Speicher vorab reservieren. Das ist selten wichtig"),
        R(@"^Warning\. Sync repeated\.$", LineKind.Detail,
            "The module repeated its greeting", "Das Steuergerät hat seine Begrüßung wiederholt"),
        R(@"^KW (\d+) at wakeup address \$(\w+): using header address \$(\w+)$", LineKind.Detail,
            "This module is addressed as $3 from here on", "Dieses Steuergerät wird ab hier als $3 angesprochen"),
        R(@"^No answer at header address \$(\w+)$", LineKind.Detail,
            "No answer under the number $1", "Keine Antwort unter der Nummer $1"),
        R(@"^Answer at header address \$(\w+)$", LineKind.Good,
            "Answer under the number $1", "Antwort unter der Nummer $1"),

        // Identification
        R(@"^Sending ReadIdent block$", LineKind.Step,
            "Asking the module who it is", "Frage das Steuergerät, wer es ist"),
        R(@"^ECU: (.*)$", LineKind.Good, m => Identity(m.Groups[1].Value)),
        R(@"^  As text: (.*)$", LineKind.Good, m => Identity(m.Groups[1].Value)),
        R(@"^ECU identification: ", LineKind.Detail,
            "Received the module's identification", "Kennung des Steuergeräts erhalten"),
        R(@"^  Coding: (\d+) \(0x", LineKind.Detail, "Setup number (coding): $1", "Einstellnummer (Codierung): $1"),
        R(@"^  Workshop code \(WSC\): (\d+)", LineKind.Detail,
            "Last coded by workshop number $1", "Zuletzt codiert von Werkstattnummer $1"),

        // Faults
        R(@"^Sending ReadFaultCodes block$", LineKind.Step,
            "Asking for the stored faults", "Frage die gespeicherten Fehler ab"),
        R(@"^Fault codes:$", LineKind.Good, "Fault memory received", "Fehlerspeicher empfangen"),
        R(@"^\s*(\d{5}) - (\d{2,3})-(\d{2})$", LineKind.Warning, Fault),
        R(@"^Sending ClearFaultCodes block$", LineKind.Step,
            "Clearing the fault memory", "Lösche den Fehlerspeicher"),
        R(@"^Fault codes cleared\.$", LineKind.Good, "Fault memory cleared", "Fehlerspeicher gelöscht"),
        R(@"^Failed to clear fault codes\.$", LineKind.Problem,
            "The fault memory could not be cleared", "Der Fehlerspeicher konnte nicht gelöscht werden"),
        R(@"^Expected FaultCodesBlock but got", LineKind.Problem,
            "The module answered with something other than a fault list", "Das Steuergerät hat keine Fehlerliste geschickt"),

        // Ending and trouble
        R(@"^Sending EndCommunication block$", LineKind.Step,
            "Saying goodbye to the module", "Beende das Gespräch mit dem Steuergerät"),
        R(@"^Error receiving blocks?: (.*)$", LineKind.Problem,
            "The connection was interrupted", "Die Verbindung wurde unterbrochen"),
        R(@"^Partial block: ?(.*)$", LineKind.Detail,
            "Received up to that point: $1", "Bis dahin empfangen: $1"),
        R(@"^Read timeout: (\d+)$", LineKind.Detail,
            "Longest wait when reading: $1 ms", "Längste Wartezeit beim Lesen: $1 ms"),
        R(@"^Write timeout: (\d+)$", LineKind.Detail,
            "Longest wait when sending: $1 ms", "Längste Wartezeit beim Senden: $1 ms"),
        R(@"^Blocks received:$", LineKind.Detail, "Messages received before that:", "Davor empfangene Nachrichten:"),
        R(@"^Block: (.*)$", LineKind.Detail, "Message: $1", "Nachricht: $1"),
        R(@"^No response to startDiagnosticSession", LineKind.Warning,
            "No answer to the greeting, trying another one", "Keine Antwort auf die Begrüßung, versuche eine andere"),
        R(@"^No response to (\w+); resending \(attempt (\d+)/(\d+)\)", LineKind.Warning,
            "No answer, asking again ($2 of $3)", "Keine Antwort, frage erneut ($2 von $3)"),
        R(@"^Received block counter", LineKind.Problem,
            "A message from the module got lost", "Eine Nachricht des Steuergeräts ging verloren"),
        R(@"^Received block end", LineKind.Problem,
            "A message from the module was damaged", "Eine Nachricht des Steuergeräts war beschädigt"),
        R(@"^Expected KWP(\d+) protocol\.$", LineKind.Problem,
            "The module speaks a different language than expected", "Das Steuergerät spricht eine andere Sprache als erwartet"),
    ];

    private static Text Identity(string text)
    {
        var report = new ModuleReport { Address = 0 };
        OutputParser.Apply(report, ["ECU: " + text]);
        var name = $"{report.PartNumber} {report.Component}".Trim();
        return new Text($"The module introduced itself: {name}", $"Das Steuergerät hat sich vorgestellt: {name}");
    }
}
