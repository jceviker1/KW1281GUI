using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BitFab.KW1281Test.Interface;
using Kw1281Mobile.App;

var folder = Directory.CreateDirectory(args.Length > 0 ? args[0] : "screens").FullName;
var phone = new PreviewPhone();
App.Phone = () => phone;
AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .With(new FontManagerOptions { DefaultFamilyName = "Roboto" })
    .SetupWithoutStarting();

var session = new Session(phone);
var window = new Window { Width = 412, Height = 915, Content = new MainView(session) };
window.Show();

Shot("01-home-no-cable");
Tap("Try it with a demo car");
Shot("02-home-demo");
Tap("Check the whole car");
Wait(() => HasText("Instrument cluster"), 90);
Shot("03-checking");
Wait(() => HasText("Open PDF"), 150);
Shot("04-result");
Tap("Open PDF");
File.Copy(phone.File, Path.Combine(folder, "report-car-en.pdf"), true);
Scroll(400);
Shot("04-result-report");
Tap("Instrument cluster");
Shot("05-cluster");
Tap("Deutsch");
Shot("06-cluster-de");
Scroll(700);
Shot("07-cluster-de-scrolled");
Tap("PDF teilen");
File.Copy(phone.File, Path.Combine(folder, "report-part-de.pdf"), true);
Tap("Was die App gemacht hat");
Scroll(1500);
Shot("08-protocol-de");
Tap("Live-Werte");
Wait(() => HasText("Drehzahl"), 30);
Shot("09-live-de");
for (var i = 0; i < 21; i++) Tap("Nächste Gruppe");
Wait(() => HasText("Schlüssel erkannt"), 30);
Shot("10-live-immo-de");
Tap("Zurück");
Pump(3500);
Tap("Fehler löschen");
Shot("11-clear-de");
Tap("Fehler löschen", last: true);
Wait(() => HasText("Ihre Ursache besteht noch"), 60);
Shot("12-cleared-de");
Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
Shot("13-cleared-dark");
Tap("Zurück");
Shot("14-result-dark-de");
Tap("Als kurzen Text teilen");
File.WriteAllText(Path.Combine(folder, "report-de.txt"), phone.Shared);
Tap("Zurück");
Tap("Über die App und Lizenzen");
Shot("15-about-dark-de");
Tap("Microsoft .NET");
Shot("16-license-dark-de");
Scroll(20000);
Shot("17-license-scrolled-dark-de");
Tap("Zurück");
Shot("18-about-again-dark-de");
Console.WriteLine("Done.");
Environment.Exit(0);

void Pump(int ms)
{
    var clock = Stopwatch.StartNew();
    do
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Thread.Sleep(10);
    } while (clock.ElapsedMilliseconds < ms);
}

void Wait(Func<bool> until, int seconds)
{
    var clock = Stopwatch.StartNew();
    while (!until())
    {
        if (clock.Elapsed.TotalSeconds > seconds)
        {
            Shot("99-stuck");
            throw new TimeoutException("The screen did not get there. See 99-stuck.png.");
        }
        Pump(100);
    }
    Pump(200);
}

bool HasText(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.Contains(text) == true);

void Tap(string name, bool last = false)
{
    Pump(100);
    Find().BringIntoView();
    Pump(60);
    var button = Find(); // The screen may have been rebuilt since.
    var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
    window.MouseDown(point, MouseButton.Left);
    Pump(120); // A finger stays down for a moment, while new values keep arriving.
    window.MouseUp(point, MouseButton.Left);
    Pump(120);

    Button Find()
    {
        var buttons = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible &&
            (AutomationProperties.GetName(b) == name || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == name))).ToList();
        return (last ? buttons.LastOrDefault() : buttons.FirstOrDefault()) ?? throw new InvalidOperationException($"No button \"{name}\".");
    }
}

void Scroll(double y)
{
    window.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, y);
    Pump(100);
}

void Shot(string name)
{
    Pump(400);
    window.CaptureRenderedFrame()!.Save(Path.Combine(folder, name + ".png"));
}

internal sealed class PreviewPhone : IPhone
{
    public string Shared = "";
    public CableState Cable => CableState.None;
    public string? CableName => null;
    public event Action? CableChanged { add { } remove { } }
    public void AskForCable() { }
    public IInterface OpenCable() => throw new NotSupportedException();
    public void Share(string title, string text) => Shared = text;
    public string CacheFolder => Path.GetTempPath();
    public void InstallApp(string file) { }
    public event Action<bool>? InstallEnded { add { } remove { } }
    public string File = "";
    public void ShowFile(string title, string file, string type, bool share) => File = file;
    public void KeepScreenOn(bool on) { }
    public string? LoadSetting(string name) => "en";
    public void SaveSetting(string name, string value) { }
}
