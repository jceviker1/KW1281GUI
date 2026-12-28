using System.Collections.Generic;
using System.Linq;

namespace Kw1281Mobile.Explain;

public sealed record ModuleInfo(int Address, Text Name, Text Purpose);

public static class Modules
{
    public static readonly IReadOnlyList<ModuleInfo> All =
    [
        new(0x01, new("Engine", "Motor"),
            new("Controls injection, ignition and emissions", "Steuert Einspritzung, Zündung und Abgas")),
        new(0x02, new("Automatic gearbox", "Automatikgetriebe"),
            new("Controls gear changes", "Steuert die Gangwechsel")),
        new(0x03, new("Brakes (ABS)", "Bremsen (ABS)"),
            new("Keeps the wheels from locking", "Verhindert das Blockieren der Räder")),
        new(0x08, new("Air conditioning", "Klimaanlage"),
            new("Controls heating and cooling", "Steuert Heizung und Kühlung")),
        new(0x09, new("Central electrics", "Zentralelektrik"),
            new("Lights, wipers and power supply", "Licht, Wischer und Stromversorgung")),
        new(0x15, new("Airbags", "Airbags"),
            new("Airbags and belt tensioners", "Airbags und Gurtstraffer")),
        new(0x17, new("Instrument cluster", "Kombiinstrument"),
            new("Gauges, warning lights and usually the immobilizer", "Anzeigen, Warnleuchten und meist die Wegfahrsperre")),
        new(0x19, new("Data bus gateway", "Datenbus-Gateway"),
            new("Connects the modules with each other", "Verbindet die Steuergeräte miteinander")),
        new(0x25, new("Immobilizer", "Wegfahrsperre"),
            new("Checks the key, if it is a separate box", "Prüft den Schlüssel, falls als eigenes Gerät verbaut")),
        new(0x35, new("Central locking", "Zentralverriegelung"),
            new("Locks the doors", "Verriegelt die Türen")),
        new(0x44, new("Power steering", "Servolenkung"),
            new("Assists the steering", "Unterstützt die Lenkung")),
        new(0x46, new("Comfort system", "Komfortsystem"),
            new("Windows, mirrors and locks", "Fensterheber, Spiegel und Schlösser")),
        new(0x56, new("Radio", "Radio"),
            new("Radio and speakers", "Radio und Lautsprecher")),
    ];

    public static ModuleInfo Get(int address) =>
        All.FirstOrDefault(m => m.Address == address)
        ?? new ModuleInfo(address, new($"Module {address:X2}", $"Steuergerät {address:X2}"), new("", ""));
}
