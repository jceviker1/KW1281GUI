using System;
using Avalonia;
using Velopack;

namespace KW1281Gui
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Velopack must run before anything else (install/update/uninstall hooks).
            VelopackApp.Build().Run();

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>()
                      .UsePlatformDetect()
                      .WithInterFont()
                      .LogToTrace();
    }
}
