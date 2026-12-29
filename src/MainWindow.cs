using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Velopack;
using Velopack.Sources;

namespace KW1281Gui
{
    // One KW1281Test command: name, syntax hint, kind, suggested address.
    internal class CmdInfo
    {
        public string Name, Syntax, Addr;
        public int Kind; // 0 normal (captured), 1 write (confirm), 2 interactive (terminal)
        public CmdInfo(string n, string s, int k, string a) { Name = n; Syntax = s; Kind = k; Addr = a; }
    }

    public class MainWindow : Window
    {
        // CHANGE to your repo, e.g. https://github.com/jonas/KW1281Gui
        private const string RepoUrl = "https://github.com/jceviker1/KW1281GUI";

        private TextBox exeBox, portBox, skcBox, addrBox, argsBox, outputBox;
        private ComboBox baudBox, langBox, cmdBox;
        private NumericUpDown keysBox;
        private Button browseBtn, identClusterBtn, identEngineBtn, readFaultsBtn, getSkcBtn,
                       adaptBtn, runCmdBtn, stopBtn, clearBtn, updateBtn, licensesBtn;
        private TextBlock exeLbl, portLbl, baudLbl, langLbl, skcLbl, keysLbl,
                          cmdLbl, addrLbl, argsLbl, hintLbl, statusLbl;

        private readonly ConcurrentQueue<string> q = new ConcurrentQueue<string>();
        private Process proc;
        private bool running;
        private string lang = "en";
        private readonly DispatcherTimer timer;
        private readonly string settingsPath;

        public MainWindow()
        {
            // Not next to the exe: updates replace that folder, and an AppImage is read-only.
            string settingsDir = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "KW1281Gui");
            try { Directory.CreateDirectory(settingsDir); } catch { }
            settingsPath = Path.Combine(settingsDir, "kw1281gui.settings");
            Width = 820; Height = 700; MinWidth = 700; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            BuildUi();

            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += (s, e) => DrainQueue();
            timer.Start();
            Closing += (s, e) => { SaveSettings(); StopCurrent(); timer.Stop(); };

            LoadSettings();
            langBox.SelectedIndex = lang == "de" ? 1 : 0;
            ApplyLanguage();
            SetRunning(false);

            Opened += async (s, e) => await CheckForUpdates(false);
        }

        // ============ commands (all 38) ============
        private static readonly CmdInfo[] Commands =
        {
            new CmdInfo("AutoScan", "AutoScan   (address ignored)", 0, ""),
            new CmdInfo("ReadIdent", "ReadIdent", 0, ""),
            new CmdInfo("GetClusterId", "GetClusterId   (cluster 17)", 0, "17"),
            new CmdInfo("GetSKC", "GetSKC   (17 / 25 / 01)", 0, "17"),
            new CmdInfo("ReadSoftwareVersion", "ReadSoftwareVersion   (cluster 17)", 0, "17"),
            new CmdInfo("ReadFaultCodes", "ReadFaultCodes", 0, ""),
            new CmdInfo("ClearFaultCodes", "ClearFaultCodes", 1, ""),
            new CmdInfo("ActuatorTest", "ActuatorTest   (interactive: N=next, Q=quit)", 2, ""),
            new CmdInfo("GroupRead", "GroupRead GROUP   (interactive: arrows, Q=quit)", 2, ""),
            new CmdInfo("BasicSetting", "BasicSetting GROUP   (interactive)", 2, ""),
            new CmdInfo("AdaptationRead", "AdaptationRead CHANNEL [LOGIN]", 0, ""),
            new CmdInfo("AdaptationTest", "AdaptationTest CHANNEL VALUE [LOGIN]", 1, ""),
            new CmdInfo("AdaptationSave", "AdaptationSave CHANNEL VALUE [LOGIN]", 1, ""),
            new CmdInfo("FindLogins", "FindLogins LOGIN   (tries 0..65535, slow)", 0, ""),
            new CmdInfo("SetSoftwareCoding", "SetSoftwareCoding CODING WORKSHOP", 1, ""),
            new CmdInfo("ClarionVWPremium4SafeCode", "ClarionVWPremium4SafeCode   (radio 56)", 0, "56"),
            new CmdInfo("DelcoVWPremium5SafeCode", "DelcoVWPremium5SafeCode   (radio 7C)", 0, "7C"),
            new CmdInfo("ReadEeprom", "ReadEeprom ADDRESS", 0, ""),
            new CmdInfo("ReadROM", "ReadROM ADDRESS", 0, ""),
            new CmdInfo("ReadRAM", "ReadRAM ADDRESS", 0, ""),
            new CmdInfo("DumpEeprom", "DumpEeprom START LENGTH [FILE]", 0, ""),
            new CmdInfo("DumpRom", "DumpRom START LENGTH [FILE]", 0, ""),
            new CmdInfo("DumpRam", "DumpRam START LENGTH [FILE]", 0, ""),
            new CmdInfo("DumpMarelliMem", "DumpMarelliMem START LENGTH [FILE]   (cluster 17)", 0, "17"),
            new CmdInfo("DumpRBxMem", "DumpRBxMem START LENGTH [FILE]   (cluster 17)", 0, "17"),
            new CmdInfo("DumpRBxMemOdd", "DumpRBxMemOdd START LENGTH [FILE]   (cluster 17)", 0, "17"),
            new CmdInfo("DumpCcmRom", "DumpCcmRom   (46 / 35)", 0, "46"),
            new CmdInfo("DumpClusterNecRom", "DumpClusterNecRom   (cluster 17)", 0, "17"),
            new CmdInfo("DumpMem", "DumpMem START LENGTH [FILE]   (cluster 17)", 0, "17"),
            new CmdInfo("MapEeprom", "MapEeprom   (writes a map file)", 0, ""),
            new CmdInfo("WriteEeprom", "WriteEeprom ADDRESS VALUE", 1, ""),
            new CmdInfo("WriteRAM", "WriteRAM ADDRESS VALUE   (cluster 17)", 1, "17"),
            new CmdInfo("LoadEeprom", "LoadEeprom START FILE", 1, ""),
            new CmdInfo("DumpEdc15Eeprom", "DumpEdc15Eeprom [FILE]   (engine 01)", 0, "1"),
            new CmdInfo("WriteEdc15Eeprom", "WriteEdc15Eeprom ADDR1 VAL1 [ADDR2 VAL2 ...]   (engine 01)", 1, "1"),
            new CmdInfo("Reset", "Reset   (cluster 17)", 1, "17"),
            new CmdInfo("ToggleRB4Mode", "ToggleRB4Mode   (cluster 17)", 1, "17"),
        };

        private CmdInfo SelectedCmd() =>
            cmdBox.SelectedIndex < 0 ? null : Commands[cmdBox.SelectedIndex];

        // ============ localisation ============
        private static readonly Dictionary<string, Dictionary<string, string>> L10n =
            new Dictionary<string, Dictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["title"] = "KW1281Test GUI",
                ["exe"] = "KW1281Test:",
                ["port"] = "Device / Port:",
                ["baud"] = "Baud:",
                ["language"] = "Language:",
                ["skc"] = "SKC:",
                ["keys"] = "Keys:",
                ["command"] = "Command:",
                ["address"] = "Address:",
                ["args"] = "Arguments:",
                ["browse"] = "Browse…",
                ["identCluster"] = "Identify Cluster (17)",
                ["identEngine"] = "Identify Engine (01)",
                ["readFaults"] = "Read Faults",
                ["getSkc"] = "Get SKC",
                ["adapt"] = "Adapt Keys (write)",
                ["run"] = "Run Command",
                ["stop"] = "Stop",
                ["clear"] = "Clear Output",
                ["licenses"] = "Licenses",
                ["update"] = "Check for updates",
                ["ready"] = "Ready.",
                ["running"] = "Running…  (watch the console below)",
                ["writeNote"] = "WRITES / changes the module",
                ["interactiveNote"] = "interactive - opens a terminal window",
                ["notFoundT"] = "KW1281Test not found",
                ["notFoundB"] = "Set the path to the KW1281Test executable (or .dll) first — Browse.",
                ["busyB"] = "A command is already running. Stop it first.",
                ["missingB"] = "Set a device/port and baud rate.",
                ["skcReqB"] = "Enter the SKC first (the 4/5-digit immobiliser code).",
                ["noCmdB"] = "Pick a command from the list first.",
                ["confirmT"] = "Confirm write",
                ["writeConfirm"] = "This command WRITES to / changes a module:\n\n{0}\n\nMake sure the charger is on and voltage is steady.\nIf it touches EEPROM, back up first.\n\nProceed?",
                ["interactiveLaunched"] = "[interactive command opened in a terminal window - use the keyboard there]",
                ["interactiveManual"] = "[no terminal found - run this command yourself in a terminal:]",
                ["browseTitle"] = "Locate the KW1281Test executable or .dll",
                ["adaptWarn"] = "KEY ADAPTATION — this WRITES to the cluster.\n\nConfirm before continuing:\n  • ALL {0} keys you want to work are physically at the car\n  • Charger connected, engine OFF, ignition ON, voltage steady\n  • You can cycle each key through the ignition within ~60 seconds\n\nAny key NOT present will be de-authorised and will stop the car.\n\nCommand:  {1} {2} 17 AdaptationSave 21 {0} {3}\n\nProceed?",
                ["stopped"] = "[stopped by user]",
                ["checkingUpdates"] = "Checking for updates…",
                ["noUpdates"] = "You're on the latest version.",
                ["updateFound"] = "Update {0} is available. Download and install now?",
                ["updateError"] = "Update check failed.",
                ["updateDevB"] = "Auto-update only works in an installed build (published via Velopack), not when run from the build folder.",
                ["ok"] = "OK",
                ["cancel"] = "Cancel"
            },
            ["de"] = new Dictionary<string, string>
            {
                ["title"] = "KW1281Test GUI",
                ["exe"] = "KW1281Test:",
                ["port"] = "Gerät / Port:",
                ["baud"] = "Baudrate:",
                ["language"] = "Sprache:",
                ["skc"] = "SKC:",
                ["keys"] = "Schlüssel:",
                ["command"] = "Befehl:",
                ["address"] = "Adresse:",
                ["args"] = "Argumente:",
                ["browse"] = "Durchsuchen…",
                ["identCluster"] = "Kombi auslesen (17)",
                ["identEngine"] = "Motor auslesen (01)",
                ["readFaults"] = "Fehler lesen",
                ["getSkc"] = "SKC lesen",
                ["adapt"] = "Schlüssel anlernen",
                ["run"] = "Befehl ausführen",
                ["stop"] = "Stopp",
                ["clear"] = "Ausgabe löschen",
                ["licenses"] = "Lizenzen",
                ["update"] = "Nach Updates suchen",
                ["ready"] = "Bereit.",
                ["running"] = "Läuft…  (Ausgabe unten beachten)",
                ["writeNote"] = "SCHREIBT / ändert das Steuergerät",
                ["interactiveNote"] = "interaktiv - öffnet ein Terminalfenster",
                ["notFoundT"] = "KW1281Test nicht gefunden",
                ["notFoundB"] = "Zuerst den Pfad zur KW1281Test-Datei (oder .dll) angeben — Durchsuchen.",
                ["busyB"] = "Es läuft bereits ein Befehl. Zuerst stoppen.",
                ["missingB"] = "Gerät/Port und Baudrate angeben.",
                ["skcReqB"] = "Zuerst den SKC eingeben (den 4/5-stelligen Wegfahrsperren-Code).",
                ["noCmdB"] = "Zuerst einen Befehl aus der Liste wählen.",
                ["confirmT"] = "Schreibvorgang bestätigen",
                ["writeConfirm"] = "Dieser Befehl SCHREIBT in ein Steuergerät / ändert es:\n\n{0}\n\nLadegerät an und Spannung stabil.\nBei EEPROM-Zugriff vorher sichern.\n\nFortfahren?",
                ["interactiveLaunched"] = "[interaktiver Befehl in einem Terminalfenster geöffnet - dort die Tastatur verwenden]",
                ["interactiveManual"] = "[kein Terminal gefunden - diesen Befehl selbst in einem Terminal ausführen:]",
                ["browseTitle"] = "KW1281Test-Datei oder .dll suchen",
                ["adaptWarn"] = "SCHLÜSSEL ANLERNEN — dies SCHREIBT ins Kombiinstrument.\n\nVor dem Fortfahren bestätigen:\n  • ALLE {0} Schlüssel, die funktionieren sollen, sind am Fahrzeug\n  • Ladegerät angeschlossen, Motor AUS, Zündung EIN, Spannung stabil\n  • Jeder Schlüssel kann in ~60 Sekunden durchs Zündschloss gedreht werden\n\nJeder NICHT anwesende Schlüssel wird deautorisiert und startet das Auto nicht mehr.\n\nBefehl:  {1} {2} 17 AdaptationSave 21 {0} {3}\n\nFortfahren?",
                ["stopped"] = "[gestoppt]",
                ["checkingUpdates"] = "Suche nach Updates…",
                ["noUpdates"] = "Sie haben die neueste Version.",
                ["updateFound"] = "Update {0} verfügbar. Jetzt herunterladen und installieren?",
                ["updateError"] = "Update-Prüfung fehlgeschlagen.",
                ["updateDevB"] = "Automatische Updates funktionieren nur in einer installierten (per Velopack veröffentlichten) Version, nicht aus dem Build-Ordner.",
                ["ok"] = "OK",
                ["cancel"] = "Abbrechen"
            }
        };

        private string T(string key)
        {
            if (L10n[lang].TryGetValue(key, out var v)) return v;
            return L10n["en"].TryGetValue(key, out var e) ? e : key;
        }

        // ============ UI ============
        private void BuildUi()
        {
            // Row 1: exe path (fills)
            exeLbl = Lbl(110);
            exeBox = new TextBox();
            browseBtn = new Button { MinWidth = 100 };
            browseBtn.Click += async (s, e) => await BrowseExe();
            var row1 = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(exeLbl, Dock.Left);
            DockPanel.SetDock(browseBtn, Dock.Right);
            row1.Children.Add(exeLbl); row1.Children.Add(browseBtn); row1.Children.Add(exeBox);

            // Row 2: port / baud / language
            portLbl = Lbl(110);
            portBox = new TextBox { Width = 220, Text = OperatingSystem.IsWindows() ? "COM1" : "/dev/ttyUSB0" };
            baudLbl = Lbl(72);
            baudBox = new ComboBox { Width = 90, ItemsSource = new[] { "10400", "9600" }, SelectedIndex = 0 };
            langLbl = Lbl(70);
            langBox = new ComboBox { Width = 120, ItemsSource = new[] { "English", "Deutsch" }, SelectedIndex = 0 };
            langBox.SelectionChanged += (s, e) =>
            {
                lang = langBox.SelectedIndex == 1 ? "de" : "en";
                ApplyLanguage(); SaveSettings();
            };
            var row2 = HStack(portLbl, portBox, baudLbl, baudBox, langLbl, langBox);

            // Row 3: SKC / keys
            skcLbl = Lbl(110);
            skcBox = new TextBox { Width = 120 };
            keysLbl = Lbl(72);
            keysBox = new NumericUpDown { Width = 130, FormatString = "0", Minimum = 1, Maximum = 8, Value = 2, Increment = 1 };
            var row3 = HStack(skcLbl, skcBox, keysLbl, keysBox);

            // Row 4: quick buttons (wrap)
            identClusterBtn = QBtn(); identClusterBtn.Click += (s, e) => StartCommand("17 ReadIdent", 0);
            identEngineBtn = QBtn(); identEngineBtn.Click += (s, e) => StartCommand("1 ReadIdent", 0);
            readFaultsBtn = QBtn(); readFaultsBtn.Click += (s, e) => StartCommand($"{Addr()} ReadFaultCodes", 0);
            getSkcBtn = QBtn(); getSkcBtn.Click += (s, e) => StartCommand("17 GetSKC", 0);
            adaptBtn = QBtn(); adaptBtn.Click += async (s, e) => await AdaptKeys();
            var row4 = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var b in new[] { identClusterBtn, identEngineBtn, readFaultsBtn, getSkcBtn, adaptBtn })
            { b.Margin = new Thickness(0, 0, 6, 6); row4.Children.Add(b); }

            // Row 5: command picker
            cmdLbl = Lbl(110);
            cmdBox = new ComboBox { Width = 240, ItemsSource = Commands.Select(c => c.Name).ToList() };
            cmdBox.SelectionChanged += (s, e) => OnCmdSelected();
            addrLbl = Lbl(70);
            addrBox = new TextBox { Width = 60, Text = "17" };
            runCmdBtn = new Button { MinWidth = 150 };
            runCmdBtn.Click += async (s, e) => await RunPickedCommand();
            var row5 = HStack(cmdLbl, cmdBox, addrLbl, addrBox, runCmdBtn);

            // Row 6: arguments (fills)
            argsLbl = Lbl(110);
            argsBox = new TextBox();
            var row6 = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(argsLbl, Dock.Left);
            row6.Children.Add(argsLbl); row6.Children.Add(argsBox);

            // Row 7: hint
            hintLbl = new TextBlock { Foreground = Brushes.Gray, Margin = new Thickness(110, 0, 0, 0) };

            // Row 8: stop / clear / update (wrap)
            stopBtn = new Button { MinWidth = 100, Margin = new Thickness(0, 0, 6, 0) };
            stopBtn.Click += (s, e) => StopCurrent();
            clearBtn = new Button { MinWidth = 130, Margin = new Thickness(0, 0, 6, 0) };
            clearBtn.Click += (s, e) => { outputBox.Text = ""; };
            updateBtn = new Button { MinWidth = 160, Margin = new Thickness(0, 0, 6, 0) };
            updateBtn.Click += async (s, e) => await CheckForUpdates(true);
            licensesBtn = new Button { MinWidth = 100 };
            licensesBtn.Click += async (s, e) => await ShowLicenses();
            var row8 = new WrapPanel { Orientation = Orientation.Horizontal };
            row8.Children.Add(stopBtn); row8.Children.Add(clearBtn); row8.Children.Add(updateBtn); row8.Children.Add(licensesBtn);

            var top = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8, Margin = new Thickness(10) };
            foreach (var c in new Control[] { row1, row2, row3, row4, row5, row6, hintLbl, row8 })
                top.Children.Add(c);

            outputBox = new TextBox
            {
                AcceptsReturn = true, IsReadOnly = true, TextWrapping = TextWrapping.NoWrap,
                Background = Brushes.Black, Foreground = new SolidColorBrush(Color.FromRgb(120, 230, 120)),
                FontFamily = new FontFamily("monospace"), FontSize = 13,
                Margin = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Top
            };
            // The theme swaps in a white background on hover/focus, which hides the green text.
            foreach (var key in new[] { "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
                outputBox.Resources[key] = Brushes.Black;
            foreach (var key in new[] { "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
                outputBox.Resources[key] = outputBox.Foreground;
            ScrollViewer.SetHorizontalScrollBarVisibility(outputBox, ScrollBarVisibility.Auto);
            ScrollViewer.SetVerticalScrollBarVisibility(outputBox, ScrollBarVisibility.Auto);

            statusLbl = new TextBlock { Margin = new Thickness(12, 6, 12, 8) };

            var root = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(statusLbl, Dock.Bottom);
            root.Children.Add(top); root.Children.Add(statusLbl); root.Children.Add(outputBox);
            Content = root;
        }

        // KW1281Test's license and the licenses of the libraries, which are all installed next to the app.
        private async Task ShowLicenses()
        {
            var files = Directory.GetFiles(AppContext.BaseDirectory, "LICENSE-*.txt")
                .Concat(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "licenses"), "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                .ToList();
            var list = new ListBox
            {
                Width = 230,
                ItemsSource = files.Select(f => Path.GetFileNameWithoutExtension(f).Replace("LICENSE-", "")).ToList()
            };
            var text = new TextBox
            {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("monospace"), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Top
            };
            list.SelectionChanged += (s, e) =>
            {
                if (list.SelectedIndex < 0) return;
                text.Text = File.ReadAllText(files[list.SelectedIndex]);
                text.CaretIndex = 0;
            };
            var root = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(list, Dock.Left);
            root.Children.Add(list); root.Children.Add(text);
            list.SelectedIndex = 0;
            await new Window
            {
                Title = T("licenses"), Width = 860, Height = 600, Content = root,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            }.ShowDialog(this);
        }

        private static TextBlock Lbl(double w) =>
            new TextBlock { Width = w, VerticalAlignment = VerticalAlignment.Center };
        private static Button QBtn() => new Button { MinWidth = 140 };

        private static StackPanel HStack(params Control[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var c in items) { if (c is TextBlock t) t.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(c); }
            return p;
        }

        private string Addr()
        {
            var a = (addrBox.Text ?? "").Trim();
            return a.Length == 0 ? "17" : a;
        }

        private void OnCmdSelected()
        {
            var c = SelectedCmd();
            if (c == null) { hintLbl.Text = ""; return; }
            string note = c.Kind == 1 ? "   -  " + T("writeNote")
                        : c.Kind == 2 ? "   -  " + T("interactiveNote") : "";
            hintLbl.Text = c.Syntax + note;
            if (!string.IsNullOrEmpty(c.Addr)) addrBox.Text = c.Addr;
        }

        private void ApplyLanguage()
        {
            Title = T("title");
            exeLbl.Text = T("exe"); portLbl.Text = T("port"); baudLbl.Text = T("baud");
            langLbl.Text = T("language"); skcLbl.Text = T("skc"); keysLbl.Text = T("keys");
            cmdLbl.Text = T("command"); addrLbl.Text = T("address"); argsLbl.Text = T("args");
            browseBtn.Content = T("browse");
            identClusterBtn.Content = T("identCluster"); identEngineBtn.Content = T("identEngine");
            readFaultsBtn.Content = T("readFaults"); getSkcBtn.Content = T("getSkc");
            adaptBtn.Content = T("adapt"); runCmdBtn.Content = T("run");
            stopBtn.Content = T("stop"); clearBtn.Content = T("clear"); updateBtn.Content = T("update"); licensesBtn.Content = T("licenses");
            OnCmdSelected();
            SetRunning(running);
        }

        // ============ actions ============
        private async Task BrowseExe()
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            { Title = T("browseTitle"), AllowMultiple = false });
            if (files != null && files.Count > 0)
            {
                var p = files[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(p)) exeBox.Text = p;
            }
        }

        private string NormalizedSkc()
        {
            var d = new string((skcBox.Text ?? "").Where(char.IsDigit).ToArray());
            if (d.Length == 0) return null;
            if (d.Length > 5) d = d.Substring(d.Length - 5);
            return d.PadLeft(5, '0');
        }

        private async Task AdaptKeys()
        {
            var skc = NormalizedSkc();
            if (skc == null) { ShowInfo(T("skcReqB")); return; }
            int keys = (int)(keysBox.Value ?? 2);
            string port = (portBox.Text ?? "").Trim();
            string baud = (baudBox.SelectedItem as string) ?? "10400";
            string warn = string.Format(T("adaptWarn"), keys, port, baud, skc);
            if (await ConfirmAsync(T("confirmT"), warn))
                StartCommand($"17 AdaptationSave 21 {keys} {skc}", 0);
        }

        private async Task RunPickedCommand()
        {
            var c = SelectedCmd();
            if (c == null) { ShowInfo(T("noCmdB")); return; }
            string extra = (argsBox.Text ?? "").Trim();
            string tail = (c.Name + " " + extra).Trim();
            if (c.Kind == 1)
            {
                string full = $"{(portBox.Text ?? "").Trim()} {(baudBox.SelectedItem as string) ?? "10400"} {Addr()} {tail}";
                if (!await ConfirmAsync(T("confirmT"), string.Format(T("writeConfirm"), full))) return;
            }
            StartCommand($"{Addr()} {tail}", c.Kind == 2 ? 2 : 0);
        }

        // ============ process ============
        private void StartCommand(string tail, int kind)
        {
            string exe = (exeBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { ShowInfo(T("notFoundB")); return; }
            if (running) { ShowInfo(T("busyB")); return; }
            string port = (portBox.Text ?? "").Trim();
            string baud = (baudBox.SelectedItem as string) ?? "10400";
            if (port.Length == 0) { ShowInfo(T("missingB")); return; }

            string arguments = $"{port} {baud} {tail}";
            bool isDll = exe.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
            string workDir = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory;

            AppendDirect("");
            AppendDirect("> KW1281Test " + arguments);
            SaveSettings();

            if (kind == 2) { LaunchInteractive(exe, isDll, arguments, workDir); return; }

            var psi = new ProcessStartInfo
            {
                FileName = isDll ? "dotnet" : exe,
                Arguments = isDll ? $"\"{exe}\" {arguments}" : arguments,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = workDir,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.OutputDataReceived += (s, e) => { if (e.Data != null) q.Enqueue(e.Data); };
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) q.Enqueue(e.Data); };
            proc.Exited += (s, e) => q.Enqueue("[finished]");
            try
            {
                running = true; SetRunning(true);
                proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
            }
            catch (Exception ex) { q.Enqueue("ERROR: " + ex.Message); running = false; SetRunning(false); proc = null; }
        }

        // Open an interactive command in a real terminal so keyboard input works.
        private void LaunchInteractive(string exe, bool isDll, string arguments, string workDir)
        {
            string inner = (isDll ? $"dotnet \"{exe}\"" : $"\"{exe}\"") + " " + arguments;
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    StartTerminal(new ProcessStartInfo
                    { FileName = "cmd.exe", Arguments = "/k " + inner, UseShellExecute = true, WorkingDirectory = workDir });
                    AppendDirect(T("interactiveLaunched"));
                    return;
                }
                string bashCmd = inner + "; echo; read -p 'Press Enter to close…'";
                string esc = bashCmd.Replace("\"", "\\\"");
                foreach (var term in new[] { "x-terminal-emulator", "gnome-terminal", "konsole", "xfce4-terminal", "xterm" })
                {
                    try
                    {
                        string arg = term == "gnome-terminal"
                            ? $"-- bash -lc \"{esc}\""
                            : $"-e bash -lc \"{esc}\"";
                        StartTerminal(new ProcessStartInfo
                        { FileName = term, Arguments = arg, UseShellExecute = false, WorkingDirectory = workDir });
                        AppendDirect(T("interactiveLaunched"));
                        return;
                    }
                    catch { /* try next terminal */ }
                }
                // nothing worked — tell the user to run it manually
                running = false; SetRunning(false);
                AppendDirect(T("interactiveManual"));
                AppendDirect(inner);
            }
            catch (Exception ex) { AppendDirect("ERROR: " + ex.Message); running = false; SetRunning(false); }
        }

        private void StartTerminal(ProcessStartInfo psi)
        {
            proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.Exited += (s, e) => q.Enqueue("[finished]");
            running = true; SetRunning(true);
            proc.Start();
        }

        private void StopCurrent()
        {
            try { if (proc != null && !proc.HasExited) { proc.Kill(true); q.Enqueue(T("stopped")); } }
            catch (Exception ex) { q.Enqueue("Stop error: " + ex.Message); }
        }

        // ============ auto-update ============
        private async Task CheckForUpdates(bool interactive)
        {
            try
            {
                var mgr = new UpdateManager(new GithubSource(RepoUrl, null, false));
                if (!mgr.IsInstalled) { if (interactive) ShowInfo(T("updateDevB")); return; }
                if (interactive) statusLbl.Text = T("checkingUpdates");
                var info = await mgr.CheckForUpdatesAsync();
                if (info == null) { if (interactive) ShowInfo(T("noUpdates")); else SetRunning(running); return; }
                if (!await ConfirmAsync(T("title"), string.Format(T("updateFound"), info.TargetFullRelease.Version)))
                { SetRunning(running); return; }
                await mgr.DownloadUpdatesAsync(info);
                mgr.ApplyUpdatesAndRestart(info);
            }
            catch (Exception ex) { if (interactive) ShowInfo(T("updateError") + "\n\n" + ex.Message); }
        }

        // ============ plumbing ============
        private void DrainQueue()
        {
            bool any = false;
            while (q.TryDequeue(out var line)) { AppendDirect(line); any = true; }
            if (any) outputBox.CaretIndex = (outputBox.Text ?? "").Length;
            if (running && proc != null && proc.HasExited && q.IsEmpty) { running = false; SetRunning(false); }
        }

        private void AppendDirect(string line) => outputBox.Text = (outputBox.Text ?? "") + line + "\n";

        private void SetRunning(bool r)
        {
            identClusterBtn.IsEnabled = !r; identEngineBtn.IsEnabled = !r; readFaultsBtn.IsEnabled = !r;
            getSkcBtn.IsEnabled = !r; adaptBtn.IsEnabled = !r; runCmdBtn.IsEnabled = !r;
            stopBtn.IsEnabled = r;
            statusLbl.Text = r ? T("running") : T("ready");
        }

        // ---- dialogs ----
        private void ShowInfo(string message)
        {
            var dlg = new Window { Title = T("title"), Width = 440, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var ok = new Button { Content = T("ok"), HorizontalAlignment = HorizontalAlignment.Right, Width = 90 };
            ok.Click += (s, e) => dlg.Close();
            var panel = new StackPanel { Margin = new Thickness(16), Spacing = 14 };
            panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(ok);
            dlg.Content = panel;
            dlg.ShowDialog(this);
        }

        private Task<bool> ConfirmAsync(string title, string message)
        {
            var tcs = new TaskCompletionSource<bool>();
            var dlg = new Window { Title = title, Width = 540, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var okBtn = new Button { Content = T("ok"), Width = 110 };
            var cancelBtn = new Button { Content = T("cancel"), Width = 110 };
            okBtn.Click += (s, e) => { tcs.TrySetResult(true); dlg.Close(); };
            cancelBtn.Click += (s, e) => { tcs.TrySetResult(false); dlg.Close(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(cancelBtn); buttons.Children.Add(okBtn);
            var panel = new StackPanel { Margin = new Thickness(16), Spacing = 14 };
            panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(buttons);
            dlg.Content = panel;
            dlg.Closed += (s, e) => tcs.TrySetResult(false);
            dlg.ShowDialog(this);
            return tcs.Task;
        }

        // ============ settings ============
        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(settingsPath)) return;
                foreach (var raw in File.ReadAllLines(settingsPath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "exe": exeBox.Text = v; break;
                        case "port": portBox.Text = v; break;
                        case "baud": baudBox.SelectedItem = v; break;
                        case "skc": skcBox.Text = v; break;
                        case "keys": if (int.TryParse(v, out int n) && n >= 1 && n <= 8) keysBox.Value = n; break;
                        case "lang": if (v == "de" || v == "en") lang = v; break;
                    }
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                File.WriteAllLines(settingsPath, new[]
                {
                    "exe=" + (exeBox.Text ?? "").Trim(),
                    "port=" + (portBox.Text ?? "").Trim(),
                    "baud=" + ((baudBox.SelectedItem as string) ?? "10400"),
                    "skc=" + (skcBox.Text ?? "").Trim(),
                    "keys=" + ((int)(keysBox.Value ?? 2)),
                    "lang=" + lang
                });
            }
            catch { }
        }
    }
}
