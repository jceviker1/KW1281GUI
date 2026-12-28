using Kw1281Mobile.Explain;

namespace Kw1281Mobile.App;

/// <summary>Everything the screens say, in both languages.</summary>
internal static class Strings
{
    public static readonly Text AppName = new("KW1281 Car Check", "KW1281 Auto-Check");

    public static readonly Text CableNone = new("No cable connected", "Kein Kabel angeschlossen");
    public static readonly Text CableNoneHelp = new(
        "Plug the KKL cable into the car's diagnostic socket and, with a USB-C adapter, into the phone. Then switch the ignition on.",
        "KKL-Kabel in die Diagnosebuchse des Autos und mit einem USB-C-Adapter ins Handy stecken. Dann die Zündung einschalten.");
    public static readonly Text CableUnsupported = new("This USB device is not a known cable", "Dieses USB-Gerät ist kein bekanntes Kabel");
    public static readonly Text CableUnsupportedHelp = new(
        "The app works with KKL cables that have an FTDI or CH340 chip.",
        "Die App unterstützt KKL-Kabel mit FTDI- oder CH340-Chip.");
    public static readonly Text CablePermission = new("Cable found", "Kabel gefunden");
    public static readonly Text CablePermissionHelp = new(
        "Android wants to know whether the app may use it.", "Android möchte wissen, ob die App es benutzen darf.");
    public static readonly Text CableAllow = new("Allow the cable", "Kabel erlauben");
    public static readonly Text CableReady = new("Cable ready", "Kabel bereit");
    public static readonly Text CableReadyHelp = new(
        "Plug it into the car and switch the ignition on. The engine can stay off.",
        "Ins Auto stecken und die Zündung einschalten. Der Motor kann aus bleiben.");
    public static readonly Text DemoOn = new("Demo car", "Demo-Auto");
    public static readonly Text DemoOnHelp = new(
        "You are looking at a made-up car. Nothing here comes from a real vehicle.",
        "Das ist ein erfundenes Auto. Nichts davon stammt aus einem echten Fahrzeug.");
    public static readonly Text DemoStart = new("Try it with a demo car", "Mit einem Demo-Auto ausprobieren");
    public static readonly Text DemoStop = new("Leave the demo", "Demo beenden");

    public static readonly Text CheckAll = new("Check the whole car", "Ganzes Auto prüfen");
    public static readonly Text CheckAllHelp = new(
        "Only reads, changes nothing. Takes a few minutes.", "Liest nur, ändert nichts. Dauert ein paar Minuten.");
    public static readonly Text PickOne = new("Or check one part", "Oder einen Teil prüfen");
    public static readonly Text About = new("About and licenses", "Über die App und Lizenzen");

    public static readonly Text Checking = new("Checking your car", "Auto wird geprüft");
    public static readonly Text CheckDone = new("Your car", "Dein Auto");
    public static readonly Text Stop = new("Stop", "Stopp");
    public static readonly Text Share = new("Share report", "Bericht teilen");
    public static readonly Text Waiting = new("Waiting", "Wartet");
    public static readonly Text Reading = new("Reading", "Wird gelesen");
    public static readonly Text NoFaults = new("No faults stored", "Keine Fehler gespeichert");
    public static readonly Text NoAnswer = new("No answer", "Keine Antwort");
    public static readonly Text NoAnswerHelp = new(
        "Either the car does not have this part, or it cannot be reached. Check that the ignition is on and the cable sits firmly.",
        "Entweder hat das Auto diesen Teil nicht, oder er ist nicht erreichbar. Prüfe, ob die Zündung an ist und das Kabel fest sitzt.");
    public static readonly Text NothingAnswered = new("Nothing answered", "Nichts hat geantwortet");
    public static readonly Text NothingAnsweredHelp = new(
        "Switch the ignition on and push the cable firmly into the diagnostic socket, then try again. Cars from about 2006 on often need a different kind of cable.",
        "Zündung einschalten, Kabel fest in die Diagnosebuchse drücken und noch einmal versuchen. Autos ab etwa 2006 brauchen oft ein anderes Kabel.");
    public static readonly Text Incomplete = new("Could not be read completely", "Konnte nicht ganz gelesen werden");
    public static readonly Text IncompleteHelp = new(
        "The part answered, but the connection broke off before the faults were read. This does not mean that it has no faults. Please try again.",
        "Der Teil hat geantwortet, aber die Verbindung brach ab, bevor die Fehler gelesen waren. Das heißt nicht, dass er keine Fehler hat. Bitte noch einmal versuchen.");
    public static readonly Text Stopped = new("Stopped", "Gestoppt");
    public static readonly Text StoppedHelp = new(
        "You stopped before the faults were read.", "Du hast gestoppt, bevor die Fehler gelesen waren.");
    public static readonly Text NotFound = new("These did not answer. Many cars do not have all of them:",
        "Diese haben nicht geantwortet. Viele Autos haben nicht alle davon:");
    public static readonly Text NoFaultsHelp = new(
        "This part has no complaints.", "Dieser Teil hat nichts zu beanstanden.");

    public static readonly Text WhatItMeans = new("What it means", "Was es bedeutet");
    public static readonly Text WhatToDo = new("What you can do", "Was du tun kannst");
    public static readonly Text Safety = new("Safety", "Sicherheit");
    public static readonly Text Identity = new("About this part", "Über diesen Teil");
    public static readonly Text PartNumber = new("Part number", "Teilenummer");
    public static readonly Text Component = new("Name in the module", "Name im Steuergerät");
    public static readonly Text Coding = new("Setup number (coding)", "Einstellnummer (Codierung)");
    public static readonly Text Workshop = new("Last workshop number", "Letzte Werkstattnummer");
    public static readonly Text Vin = new("Vehicle number (VIN)", "Fahrgestellnummer (FIN)");
    public static readonly Text Immobilizer = new("Immobilizer number", "Nummer der Wegfahrsperre");

    public static readonly Text ReadAgain = new("Read again", "Neu lesen");
    public static readonly Text Live = new("Live values", "Live-Werte");
    public static readonly Text Clear = new("Clear faults", "Fehler löschen");
    public static readonly Text ClearTitle = new("Clear the stored faults?", "Gespeicherte Fehler löschen?");
    public static readonly Text ClearHelp = new(
        "This empties the fault list of this part. It does not repair anything. If the cause is still there, the fault comes back.\n\nShare the report first if you may still need the codes. Leave the ignition on and the engine off.",
        "Das leert die Fehlerliste dieses Teils. Repariert wird dadurch nichts. Besteht die Ursache noch, kommt der Fehler wieder.\n\nTeile vorher den Bericht, falls du die Nummern noch brauchst. Zündung an und Motor aus lassen.");
    public static readonly Text Cancel = new("Cancel", "Abbrechen");
    public static readonly Text Cleared = new("Cleared. The list is empty now.", "Gelöscht. Die Liste ist jetzt leer.");
    public static readonly Text ClearedSome = new(
        "Cleared, but these faults came back at once. Their cause is still there.",
        "Gelöscht, aber diese Fehler kamen sofort wieder. Ihre Ursache besteht noch.");
    public static readonly Text ClearFailed = new(
        "It is not certain that the faults were cleared. Please read again.",
        "Es ist nicht sicher, ob die Fehler gelöscht wurden. Bitte neu lesen.");

    public static readonly Text Protocol = new("What the app did", "Was die App gemacht hat");
    public static readonly Text ShowOriginal = new("Show original text", "Originaltext zeigen");
    public static readonly Text OriginalHelp = new(
        "Original text of Greg's KW1281Test", "Originaltext von Gregs KW1281Test");

    public static readonly Text Group = new("Group", "Gruppe");
    public static readonly Text GroupHelp = new(
        "The car shows its values in numbered groups of up to four. What a group contains differs from car to car.",
        "Das Auto zeigt seine Werte in nummerierten Gruppen mit bis zu vier Werten. Was eine Gruppe enthält, ist je nach Auto verschieden.");
    public static readonly Text GroupEmpty = new("This car has no values in this group.", "Dieses Auto hat in dieser Gruppe keine Werte.");
    public static readonly Text Connecting = new("Connecting", "Verbinde");
    public static readonly Text LiveEnded = new("The connection has ended.", "Die Verbindung ist beendet.");
    public static readonly Text Start = new("Start again", "Neu starten");

    public static readonly Text Unplugged = new("The cable was unplugged. Plug it in again and repeat.",
        "Das Kabel wurde abgezogen. Bitte wieder einstecken und wiederholen.");
    public static readonly Text CableError = new("The cable could not be opened. Unplug it, plug it in again and repeat.",
        "Das Kabel konnte nicht geöffnet werden. Bitte abziehen, wieder einstecken und wiederholen.");

    public static readonly Text AboutBody = new(
        "This app reads VW, Audi, Seat and Skoda cars that speak KWP1281 or KWP2000 over a KKL cable. All communication with the car is done by KW1281Test by Greg Menounos, which runs inside this app unchanged.\n\nThe explanations are written for this app. They are a help, not a diagnosis, and can be wrong for your car. The original text is always available under \"What the app did\".\n\nThe app stores no car data and sends nothing over the internet. This is an independent project, not made or endorsed by Greg Menounos or Volkswagen.",
        "Diese App liest Autos von VW, Audi, Seat und Skoda, die über ein KKL-Kabel KWP1281 oder KWP2000 sprechen. Die gesamte Kommunikation mit dem Auto übernimmt KW1281Test von Greg Menounos, das unverändert in dieser App läuft.\n\nDie Erklärungen wurden für diese App geschrieben. Sie sind eine Hilfe, keine Diagnose, und können für dein Auto falsch sein. Der Originaltext steht immer unter \"Was die App gemacht hat\".\n\nDie App speichert keine Fahrzeugdaten und sendet nichts ins Internet. Sie ist ein unabhängiges Projekt und stammt nicht von Greg Menounos oder Volkswagen.");
    public static readonly Text Version = new("Version", "Version");

    public static Text FaultCount(int n) => n == 1
        ? new("1 fault stored", "1 Fehler gespeichert")
        : new($"{n} faults stored", $"{n} Fehler gespeichert");

    public static Text Summary(int faults, int parts) => faults == 0
        ? new("No faults found", "Keine Fehler gefunden")
        : new($"{faults} {(faults == 1 ? "fault" : "faults")} in {parts} {(parts == 1 ? "part" : "parts")}",
              $"{faults} Fehler in {parts} {(parts == 1 ? "Teil" : "Teilen")}");

    public static Text SummaryDetail(int fine, int incomplete) =>
        new($"{fine} {(fine == 1 ? "part has" : "parts have")} no faults." +
            (incomplete == 0 ? "" : $" {incomplete} could not be read completely."),
            $"{fine} {(fine == 1 ? "Teil hat" : "Teile haben")} keine Fehler." +
            (incomplete == 0 ? "" : $" {incomplete} {(incomplete == 1 ? "konnte" : "konnten")} nicht ganz gelesen werden."));

    public static Text Progress(int done, int total) => new($"{done} of {total} parts", $"{done} von {total} Teilen");
}
