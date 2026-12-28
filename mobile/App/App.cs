using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Kw1281Mobile.App;

public class App : Application
{
    /// <summary>Set by the Android or preview project before the app starts.</summary>
    public static Func<IPhone>? Phone { get; set; }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Default;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var phone = (Phone ?? throw new InvalidOperationException("No phone set."))();
        switch (ApplicationLifetime)
        {
            case IActivityApplicationLifetime activity:
                // Android may recreate the activity, for example on rotation. The state lives on.
                var state = new Session(phone);
                _ = state.Updates.Check(quiet: true);
                activity.MainViewFactory = () => new MainView(state);
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = new MainView(new Session(phone));
                break;
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new Window { Width = 412, Height = 915, Content = new MainView(new Session(phone)) };
                break;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
