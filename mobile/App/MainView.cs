using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Kw1281Mobile.Explain;

namespace Kw1281Mobile.App;

/// <summary>All screens. They are rebuilt from the <see cref="Session"/> whenever it changes.</summary>
public sealed class MainView : UserControl
{
    private readonly Session _s;
    private readonly Dictionary<Page, Vector> _scroll = [];
    private readonly DockPanel _root = new();
    private readonly Decorator _header = new();
    private readonly Decorator _dialog = new();
    private readonly ScrollViewer _scroller = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private Page _shown = Page.Home;
    private bool _fingerDown;
    private bool _renderLater;
    private Colors _c = Colors.Light;

    private sealed record Colors(
        IBrush Back, IBrush Card, IBrush Ink, IBrush Muted, IBrush Line, IBrush Accent, IBrush OnAccent,
        IBrush Good, IBrush Warn, IBrush Bad, IBrush WarnSoft, IBrush BadSoft, IBrush GoodSoft, IBrush Soft)
    {
        private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();

        public static readonly Colors Light = new(
            B("#F3F5F7"), B("#FFFFFF"), B("#14202B"), B("#566574"), B("#D8DEE4"), B("#0B5C8A"), B("#FFFFFF"),
            B("#1B7A43"), B("#9A5B00"), B("#B3261E"), B("#FFF1D9"), B("#FCE4E2"), B("#DFF3E6"), B("#E7EDF2"));

        public static readonly Colors Dark = new(
            B("#0F151A"), B("#1A232B"), B("#E9EEF2"), B("#A3B1BD"), B("#2E3A44"), B("#7CC4EE"), B("#06283D"),
            B("#74D39A"), B("#F2BC62"), B("#FF9C93"), B("#3A2C12"), B("#43201D"), B("#173524"), B("#25313B"));
    }

    public MainView(Session session)
    {
        _s = session;
        DockPanel.SetDock(_header, Dock.Top);
        _root.Children.Add(_header);
        _root.Children.Add(_scroller);
        Content = new Panel { Children = { _root, _dialog } };

        // Lines and live values arrive many times a second. Rebuilding the screen under a finger
        // would swallow the tap, so wait until it is lifted.
        AddHandler(PointerPressedEvent, (_, _) => _fingerDown = true, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, (_, _) => FingerUp(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        AddHandler(PointerCaptureLostEvent, (_, _) => FingerUp(), RoutingStrategies.Direct | RoutingStrategies.Bubble, true);

        ActualThemeVariantChanged += (_, _) => Render();
        Render();
    }

    private void FingerUp()
    {
        _fingerDown = false;
        if (_renderLater)
        {
            Dispatcher.UIThread.Post(Changed);
        }
    }

    private void Changed()
    {
        if (_fingerDown && _shown == _s.Page)
        {
            _renderLater = true;
            return;
        }
        Render();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _s.Changed += Changed;
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.BackRequested += OnBack;
        }
        Render();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _s.Changed -= Changed;
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.BackRequested -= OnBack;
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e) => e.Handled = _s.GoBack();

    private string T(Text text) => _s.T(text);

    private void Render()
    {
        _renderLater = false;
        _c = ActualThemeVariant == ThemeVariant.Dark ? Colors.Dark : Colors.Light;
        Background = _c.Back;
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.Background = _c.Back; // Also shows behind the phone's status bar.
        }

        var body = _s.Page switch
        {
            Page.Scan => ScanPage(),
            Page.Module => ModulePage(),
            Page.Live => LivePage(),
            Page.About => AboutPage(),
            Page.License => LicensePage(),
            _ => HomePage()
        };
        body.Margin = new Thickness(16, 4, 16, 28);
        body.MaxWidth = 640;

        var newPage = _shown != _s.Page;
        if (newPage)
        {
            _fingerDown = false;
            _scroll[_shown] = _scroller.Offset;
            _shown = _s.Page;
        }
        _header.Child = Header();
        // Lists come back where they were left. Every other page starts at the top. A page that only
        // changes stays where it is.
        var offset = !newPage ? _scroller.Offset
            : _shown is Page.Home or Page.Scan or Page.About ? _scroll.GetValueOrDefault(_shown) : default;
        _scroller.Content = body;
        if (newPage || offset != default)
        {
            Dispatcher.UIThread.Post(() => _scroller.Offset = offset, DispatcherPriority.Loaded);
        }
        _dialog.Child = _s.AskToClear ? ClearDialog() : null;
    }

    // ---------------------------------------------------------------- Screens

    private Control Header()
    {
        var title = _s.Page switch
        {
            Page.Scan => _s.Busy ? Strings.Checking : Strings.CheckDone,
            Page.Module or Page.Live => Modules.Get(_s.ModuleAddress).Name,
            Page.About => Strings.About,
            Page.License => new Text(_s.License!.Name, _s.License.Name),
            _ => Strings.AppName
        };
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            Margin = new Thickness(_s.Page == Page.Home ? 16 : 4, 8, 16, 8),
            MinHeight = 52
        };
        if (_s.Page != Page.Home)
        {
            var back = Press(new Path
            {
                Data = Geometry.Parse("M 10,2 L 2,10 L 10,18"),
                Stroke = _c.Ink, StrokeThickness = 2.4, StrokeLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }, () => _s.GoBack());
            back.Width = back.Height = 48;
            AutomationProperties.SetName(back, T(new Text("Back", "Zurück")));
            grid.Children.Add(back);
        }
        var heading = Label(T(title), 21, FontWeight.SemiBold);
        heading.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(heading, 1);
        grid.Children.Add(heading);

        var languages = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (language, name) in new[] { (Language.English, "EN"), (Language.German, "DE") })
        {
            var on = _s.Language == language;
            var button = Press(new TextBlock
            {
                Text = name, FontSize = 14, FontWeight = FontWeight.SemiBold,
                Foreground = on ? _c.OnAccent : _c.Muted,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }, () => _s.SetLanguage(language), on ? _c.Accent : Brushes.Transparent, 20);
            button.Width = 48;
            button.Height = 40;
            AutomationProperties.SetName(button, language == Language.German ? "Deutsch" : "English");
            languages.Children.Add(button);
        }
        var pill = new Border { Child = languages, Background = _c.Soft, CornerRadius = new CornerRadius(20) };
        pill.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(pill, 2);
        grid.Children.Add(pill);
        return grid;
    }

    private StackPanel HomePage()
    {
        var page = Column(16);
        if (_s.Updates.NewVersion != null)
        {
            page.Children.Add(UpdateCard());
        }
        page.Children.Add(CableCard());

        var check = Column(4);
        check.Children.Add(Primary(T(Strings.CheckAll), () => _ = _s.StartScan(), _s.CanRun));
        var hint = Small(T(Strings.CheckAllHelp));
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        check.Children.Add(hint);
        page.Children.Add(check);

        page.Children.Add(Section(T(Strings.PickOne)));
        page.Children.Add(Rows(Modules.All.Select(m =>
            Row(T(m.Name), T(m.Purpose), null, null, _s.CanRun ? () => _ = _s.StartModule(m.Address) : null))));

        page.Children.Add(Quiet(T(Strings.About), () => _s.Go(Page.About)));
        return page;
    }

    private Control UpdateCard()
    {
        var updates = _s.Updates;
        var content = Column(8);
        content.Children.Add(Status(_c.Accent, T(Strings.UpdateAvailable(updates.NewVersion!))));
        switch (updates.State)
        {
            case UpdateState.Downloading:
                content.Children.Add(Body(T(Strings.UpdateDownloading(updates.Percent))));
                content.Children.Add(Bar(updates.Percent, 100));
                break;
            case UpdateState.Installing:
                content.Children.Add(Body(T(Strings.UpdateInstalling)));
                break;
            default:
                content.Children.Add(Body(T(updates.State == UpdateState.InstallFailed ? Strings.UpdateFailed : Strings.UpdateHelp)));
                content.Children.Add(Primary(T(Strings.UpdateInstall), () => _ = updates.Install(), !_s.Busy));
                break;
        }
        return Card(content);
    }

    private Control CableCard()
    {
        var content = Column(8);
        if (_s.Demo)
        {
            content.Children.Add(Status(_c.Warn, T(Strings.DemoOn)));
            content.Children.Add(Body(T(Strings.DemoOnHelp)));
            content.Children.Add(Secondary(T(Strings.DemoStop), () => _s.SetDemo(false)));
            return Card(content, _c.WarnSoft);
        }
        var phone = _s.Phone;
        var (color, title, help) = phone.Cable switch
        {
            CableState.Ready => (_c.Good, Strings.CableReady, Strings.CableReadyHelp),
            CableState.NeedsPermission => (_c.Warn, Strings.CablePermission, Strings.CablePermissionHelp),
            CableState.Unsupported => (_c.Bad, Strings.CableUnsupported, Strings.CableUnsupportedHelp),
            _ => (_c.Muted, Strings.CableNone, Strings.CableNoneHelp)
        };
        content.Children.Add(Status(color, T(title) + (phone.CableName is { } name ? $" ({name})" : "")));
        content.Children.Add(Body(T(help)));
        if (phone.Cable == CableState.NeedsPermission)
        {
            content.Children.Add(Primary(T(Strings.CableAllow), phone.AskForCable));
        }
        else if (phone.Cable != CableState.Ready)
        {
            content.Children.Add(Secondary(T(Strings.DemoStart), () => _s.SetDemo(true)));
        }
        return Card(content);
    }

    private StackPanel ScanPage()
    {
        var page = Column(16);
        AddDemoNote(page);
        AddProblem(page);

        var answered = _s.Scan.Where(m => m.Status != ModuleStatus.NoAnswer).ToList();
        var faults = _s.Scan.Sum(m => m.Faults.Count);

        if (_s.Busy)
        {
            var card = Column(10);
            card.Children.Add(Label(T(Strings.Progress(_s.Scan.Count, Modules.All.Count)), 17, FontWeight.SemiBold));
            card.Children.Add(Bar(_s.Scan.Count, Modules.All.Count));
            card.Children.Add(NowLine());
            card.Children.Add(Secondary(T(Strings.Stop), _s.Stop));
            page.Children.Add(Card(card));
        }
        else if (_s.Problem == null)
        {
            var parts = _s.Scan.Count(m => m.Faults.Count > 0);
            var fine = _s.Scan.Count(m => m.Status == ModuleStatus.NoFaults);
            var incomplete = _s.Scan.Count(m => m.Status is ModuleStatus.Incomplete or ModuleStatus.Stopped);
            var card = Column(6);
            if (answered.Count == 0)
            {
                card.Children.Add(Label(T(Strings.NothingAnswered), 24, FontWeight.Bold));
                card.Children.Add(Body(T(Strings.NothingAnsweredHelp)));
                card.Children.Add(Secondary(T(Strings.ReadAgain), () => _ = _s.StartScan()));
                page.Children.Add(Card(card));
            }
            else
            {
                // "No faults" is only claimed for parts that were actually read.
                card.Children.Add(Label(T(Strings.Summary(faults, parts)), 24, FontWeight.Bold));
                card.Children.Add(Body(T(Strings.SummaryDetail(fine, incomplete))));
                page.Children.Add(Card(card, faults > 0 || incomplete > 0 ? _c.WarnSoft : _c.GoodSoft));
            }
        }

        var rows = new List<Control>();
        foreach (var module in _s.Busy ? answered : answered.OrderByDescending(m => m.Faults.Count).ToList())
        {
            rows.Add(Row(T(Modules.Get(module.Address).Name), T(Report.StatusText(module)), StatusColor(module), null,
                () => _s.OpenReport(module)));
        }
        if (_s.ScanAt is { } at && _s.Scan.All(m => m.Address != at))
        {
            rows.Add(Row(T(Modules.Get(at).Name), T(Strings.Reading), _c.Accent, null, null));
        }
        if (rows.Count > 0)
        {
            page.Children.Add(Rows(rows));
        }

        var silent = _s.Scan.Where(m => m.Status == ModuleStatus.NoAnswer).ToList();
        if (!_s.Busy && silent.Count > 0 && answered.Count > 0)
        {
            page.Children.Add(Small(T(Strings.NotFound) + " " +
                string.Join(", ", silent.Select(m => T(Modules.Get(m.Address).Name))) + "."));
        }
        if (!_s.Busy && _s.Scan.Count > 0 && answered.Count > 0)
        {
            page.Children.Add(ReportCard(_s.Scan));
            page.Children.Add(Secondary(T(Strings.ReadAgain), () => _ = _s.StartScan(), _s.CanRun));
        }
        else if (!_s.Busy && _s.Problem != null)
        {
            page.Children.Add(Secondary(T(Strings.ReadAgain), () => _ = _s.StartScan(), _s.CanRun));
        }
        return page;
    }

    private StackPanel ModulePage()
    {
        var page = Column(16);
        AddDemoNote(page);
        AddProblem(page);

        if (_s.Module is not { } module)
        {
            if (_s.Busy)
            {
                var card = Column(10);
                card.Children.Add(Label(T(Strings.Reading), 20, FontWeight.SemiBold));
                card.Children.Add(Bar(null, 1));
                card.Children.Add(NowLine());
                card.Children.Add(Secondary(T(Strings.Stop), _s.Stop));
                page.Children.Add(Card(card));
            }
            else
            {
                page.Children.Add(Secondary(T(Strings.ReadAgain), () => _ = _s.StartModule(_s.ModuleAddress), _s.CanRun));
            }
            page.Children.Add(ProtocolCard(_s.LiveLines));
            return page;
        }

        var head = Column(6);
        head.Children.Add(Label(T(Report.StatusText(module)), 24, FontWeight.Bold));
        if (Report.StatusHelp(module) is { } text)
        {
            head.Children.Add(Body(T(text)));
        }
        page.Children.Add(Card(head, module.Status switch
        {
            ModuleStatus.NoFaults => _c.GoodSoft,
            ModuleStatus.NoAnswer or ModuleStatus.Stopped => _c.Card,
            _ => _c.WarnSoft
        }));

        foreach (var fault in module.Faults)
        {
            page.Children.Add(FaultCard(FaultCatalog.Explain(fault, module.IsKwp2000, _s.Language)));
        }

        var reachable = module.Status is ModuleStatus.Faults or ModuleStatus.NoFaults;
        var actions = Column(10);
        if (reachable)
        {
            actions.Children.Add(Primary(T(Strings.Live), () => _ = _s.StartLive(), _s.CanRun && !_s.Busy));
        }
        actions.Children.Add(Secondary(T(Strings.ReadAgain), () => _ = _s.StartModule(module.Address), _s.CanRun && !_s.Busy));
        if (module.Faults.Count > 0)
        {
            actions.Children.Add(Secondary(T(Strings.Clear), () => _s.Confirm(true), _s.CanRun && !_s.Busy, _c.Bad));
        }
        page.Children.Add(actions);
        if (module.Status != ModuleStatus.NoAnswer)
        {
            page.Children.Add(ReportCard([module]));
        }

        var facts = Report.Facts(module);
        if (facts.Count > 0)
        {
            var card = Column(12);
            card.Children.Add(Label(T(Strings.Identity), 17, FontWeight.SemiBold));
            foreach (var (name, value) in facts)
            {
                var fact = Column(1);
                fact.Children.Add(Small(T(name)));
                fact.Children.Add(new SelectableTextBlock
                {
                    Text = value, FontSize = 16, Foreground = _c.Ink, TextWrapping = TextWrapping.Wrap
                });
                card.Children.Add(fact);
            }
            page.Children.Add(Card(card));
        }

        page.Children.Add(ProtocolCard(module.Lines));
        return page;
    }

    private Control ReportCard(IReadOnlyList<ModuleReport> modules)
    {
        var card = Column(10);
        card.Children.Add(Label(T(Strings.FullReport), 17, FontWeight.SemiBold));
        card.Children.Add(Body(T(modules.Count > 1 ? Strings.FullReportCarHelp : Strings.FullReportPartHelp)));
        if (_s.ReportFailed)
        {
            card.Children.Add(Card(Body(T(Strings.ReportFailed)), _c.BadSoft));
        }
        card.Children.Add(Primary(T(Strings.OpenPdf), () => _s.FullReport(modules, share: false)));
        card.Children.Add(Secondary(T(Strings.SharePdf), () => _s.FullReport(modules, share: true)));
        card.Children.Add(Secondary(T(Strings.Share), () => _s.Share(modules)));
        return Card(card);
    }

    private Control FaultCard(ExplainedFault fault)
    {
        var card = Column(10);
        var tags = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        tags.Children.Add(Badge(fault.When, fault.Intermittent ? _c.Muted : _c.Warn, fault.Intermittent ? _c.Soft : _c.WarnSoft));
        if (fault.Safety)
        {
            tags.Children.Add(Badge(T(Strings.Safety), _c.Bad, _c.BadSoft));
        }
        card.Children.Add(tags);
        var title = Column(2);
        title.Children.Add(Label(fault.Title, 20, FontWeight.SemiBold));
        if (fault.Detail != null)
        {
            title.Children.Add(Label(fault.Detail, 16, FontWeight.Normal));
        }
        card.Children.Add(title);
        card.Children.Add(Paragraph(Strings.WhatItMeans, fault.Meaning));
        card.Children.Add(Paragraph(Strings.WhatToDo, fault.NextStep));
        card.Children.Add(Small($"Code {fault.CodeText}   Original: {fault.Raw}"));
        return Card(card);
    }

    private Control ProtocolCard(IReadOnlyList<ToolLine> lines)
    {
        var card = Column(10);
        var open = _s.ShowProtocol || _s.Module == null;
        var title = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 48 };
        var name = Label(T(Strings.Protocol), 17, FontWeight.SemiBold);
        name.VerticalAlignment = VerticalAlignment.Center;
        title.Children.Add(name);
        if (_s.Module != null)
        {
            var arrow = Chevron(open ? "M 2,10 L 9,3 L 16,10" : "M 2,3 L 9,10 L 16,3");
            Grid.SetColumn(arrow, 1);
            title.Children.Add(arrow);
            card.Children.Add(Press(title, _s.ToggleProtocol));
        }
        else
        {
            card.Children.Add(title);
        }
        if (!open)
        {
            return Card(card);
        }

        var toggle = new ToggleSwitch
        {
            IsChecked = _s.ShowOriginal, OnContent = null, OffContent = null, MinHeight = 48, Foreground = _c.Ink
        };
        AutomationProperties.SetName(toggle, T(Strings.ShowOriginal));
        toggle.IsCheckedChanged += (_, _) => _s.ToggleOriginal();
        var toggleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var toggleName = Body(T(Strings.ShowOriginal));
        toggleName.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(toggle, 1);
        toggleRow.Children.Add(toggleName);
        toggleRow.Children.Add(toggle);
        card.Children.Add(toggleRow);

        if (_s.ShowOriginal)
        {
            card.Children.Add(Small(T(Strings.OriginalHelp)));
            card.Children.Add(new SelectableTextBlock
            {
                Text = string.Join("\n", lines.Select(l => l.Text)),
                FontFamily = new FontFamily("monospace"), FontSize = 13, Foreground = _c.Ink, TextWrapping = TextWrapping.Wrap
            });
            return Card(card);
        }

        foreach (var line in lines)
        {
            var explained = ToolLines.Explain(line.Text, _s.Language);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("18,*") };
            row.Children.Add(new Ellipse
            {
                Width = 8, Height = 8, Margin = new Thickness(0, 7, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Fill = explained.Kind switch
                {
                    LineKind.Good => _c.Good,
                    LineKind.Warning => _c.Warn,
                    LineKind.Problem => _c.Bad,
                    LineKind.Step => _c.Accent,
                    _ => _c.Line
                }
            });
            var words = Label(explained.Text, 15, FontWeight.Normal);
            if (explained.Kind == LineKind.Detail)
            {
                words.Foreground = _c.Muted;
            }
            Grid.SetColumn(words, 1);
            row.Children.Add(words);
            card.Children.Add(row);
        }
        return Card(card);
    }

    private StackPanel LivePage()
    {
        var page = Column(16);
        AddDemoNote(page);
        AddProblem(page);

        var stepper = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var minus = Step("M 2,9 L 16,9", -1, new Text("Previous group", "Vorige Gruppe"));
        var plus = Step("M 2,9 L 16,9 M 9,2 L 9,16", 1, new Text("Next group", "Nächste Gruppe"));
        var number = Label($"{T(Strings.Group)} {_s.Group}", 22, FontWeight.Bold);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(number, 1);
        Grid.SetColumn(plus, 2);
        stepper.Children.Add(minus);
        stepper.Children.Add(number);
        stepper.Children.Add(plus);
        page.Children.Add(stepper);

        if (!_s.Busy)
        {
            if (_s.Problem == null)
            {
                page.Children.Add(Body(T(Strings.LiveEnded)));
            }
            page.Children.Add(Primary(T(Strings.Start), () => _ = _s.StartLive(), _s.CanRun));
        }
        if (_s.Reading is { } reading && reading.Group == _s.Group)
        {
            if (reading.Values is { Count: > 0 } values)
            {
                for (var i = 0; i < values.Count; i++)
                {
                    var view = LiveValues.Describe(_s.ModuleAddress, reading.Group, i + 1, values[i], _s.Language);
                    var card = Column(2);
                    card.Children.Add(Body(view.Label));
                    card.Children.Add(Label(view.Value, 32, FontWeight.SemiBold));
                    card.Children.Add(Small($"Original: {view.Original}"));
                    page.Children.Add(Card(card));
                }
            }
            else
            {
                page.Children.Add(Card(Body(T(Strings.GroupEmpty))));
            }
        }
        else if (_s.Busy)
        {
            var card = Column(10);
            card.Children.Add(Label(T(Strings.Connecting), 17, FontWeight.SemiBold));
            card.Children.Add(Bar(null, 1));
            card.Children.Add(NowLine());
            page.Children.Add(Card(card));
        }
        page.Children.Add(Small(T(Strings.GroupHelp)));
        return page;
    }

    private Button Step(string shape, int step, Text name)
    {
        var button = Press(new Path
        {
            Data = Geometry.Parse(shape), Stroke = _c.Accent, StrokeThickness = 2.6, StrokeLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        }, () => _s.ChangeGroup(step), _c.Soft, 28);
        button.Width = button.Height = 56;
        AutomationProperties.SetName(button, T(name));
        return button;
    }

    private StackPanel AboutPage()
    {
        var page = Column(16);
        page.Children.Add(VersionCard());
        page.Children.Add(Card(Body(T(Strings.AboutBody))));
        var greg = Column(8);
        greg.Children.Add(Label(License.Greg.Name, 17, FontWeight.SemiBold));
        greg.Children.Add(Small(License.Greg.Read()));
        page.Children.Add(Card(greg));
        page.Children.Add(Section(T(Strings.OtherLicenses)));
        page.Children.Add(Rows(License.Libraries.Select(l =>
            Row(l.Name, T(Strings.ShowLicense), null, null, () => _s.OpenLicense(l)))));
        return page;
    }

    private StackPanel LicensePage()
    {
        // Some of these have thousands of lines, so only the pieces on the screen are drawn.
        var page = Column(16);
        page.Children.Add(new ItemsControl
        {
            ItemsSource = _s.License!.Pieces(),
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<string>((text, _) => Small(text ?? ""))
        });
        return page;
    }

    private Control VersionCard()
    {
        var updates = _s.Updates;
        if (updates.NewVersion != null)
        {
            return UpdateCard();
        }
        var content = Column(8);
        content.Children.Add(Label($"{T(Strings.Version)} {Updater.Current}", 17, FontWeight.SemiBold));
        if (updates.State is UpdateState.UpToDate or UpdateState.CheckFailed)
        {
            content.Children.Add(Body(T(updates.State == UpdateState.UpToDate ? Strings.UpToDate : Strings.UpdateCheckFailed)));
        }
        var checking = updates.State == UpdateState.Checking;
        content.Children.Add(Secondary(T(checking ? Strings.UpdateChecking : Strings.UpdateCheck),
            () => _ = updates.Check(quiet: false), !checking));
        return Card(content);
    }

    private Control ClearDialog()
    {
        var card = Column(14);
        card.Children.Add(Label(T(Strings.ClearTitle), 21, FontWeight.Bold));
        card.Children.Add(Body(T(Strings.ClearHelp)));
        card.Children.Add(Primary(T(Strings.Clear), () => _ = _s.ClearFaults(), true, _c.Bad));
        card.Children.Add(Secondary(T(Strings.Cancel), () => _s.Confirm(false)));
        var box = Card(card);
        box.Margin = new Thickness(20);
        box.MaxWidth = 480;
        box.VerticalAlignment = VerticalAlignment.Center;
        return new Panel { Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), Children = { box } };
    }

    // ---------------------------------------------------------------- Pieces

    private void AddDemoNote(StackPanel page)
    {
        if (_s.Demo)
        {
            var note = Badge(T(Strings.DemoOn), _c.Warn, _c.WarnSoft);
            note.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(note);
        }
    }

    private void AddProblem(StackPanel page)
    {
        if (_s.Problem is { } problem)
        {
            page.Children.Add(Card(Body(T(problem)), _c.BadSoft));
        }
    }

    private Control NowLine() =>
        Body(_s.CurrentLine is { } line ? ToolLines.Explain(line.Text, _s.Language).Text : T(Strings.Waiting));

    private IBrush StatusColor(ModuleReport module) => module.Status switch
    {
        ModuleStatus.NoFaults => _c.Good,
        ModuleStatus.Faults => module.Faults.Any(f => FaultCatalog.Explain(f, module.IsKwp2000, _s.Language).Safety) ? _c.Bad : _c.Warn,
        ModuleStatus.Incomplete => _c.Warn,
        _ => _c.Muted
    };

    private static StackPanel Column(double spacing) => new() { Spacing = spacing };

    private TextBlock Label(string text, double size, FontWeight weight) => new()
    {
        Text = text, FontSize = size, FontWeight = weight, Foreground = _c.Ink, TextWrapping = TextWrapping.Wrap
    };

    private TextBlock Body(string text) => Label(text, 16, FontWeight.Normal);

    private TextBlock Small(string text)
    {
        var label = Label(text, 14, FontWeight.Normal);
        label.Foreground = _c.Muted;
        return label;
    }

    private TextBlock Section(string text)
    {
        var label = Label(text, 17, FontWeight.SemiBold);
        label.Margin = new Thickness(0, 8, 0, -6);
        return label;
    }

    private Control Paragraph(Text heading, string text)
    {
        var block = Column(2);
        var name = Small(T(heading));
        name.FontWeight = FontWeight.SemiBold;
        block.Children.Add(name);
        block.Children.Add(Body(text));
        return block;
    }

    private Border Card(Control content, IBrush? background = null) => new()
    {
        Child = content, Background = background ?? _c.Card, CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 16)
    };

    private Control Status(IBrush color, string text)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*") };
        row.Children.Add(new Ellipse
        {
            Width = 12, Height = 12, Fill = color,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
        });
        var label = Label(text, 18, FontWeight.SemiBold);
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        return row;
    }

    private Border Badge(string text, IBrush color, IBrush background) => new()
    {
        Background = background, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4),
        Child = new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = color }
    };

    private Control Bar(int? value, int maximum) => new ProgressBar
    {
        Maximum = maximum, Value = value ?? 0, IsIndeterminate = value == null, Height = 6, MinHeight = 6,
        CornerRadius = new CornerRadius(3), Foreground = _c.Accent, Background = _c.Soft
    };

    private Path Chevron(string shape = "M 3,2 L 10,9 L 3,16") => new()
    {
        Data = Geometry.Parse(shape), Stroke = _c.Muted, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0)
    };

    private Border Rows(IEnumerable<Control> rows)
    {
        var list = new StackPanel();
        foreach (var row in rows)
        {
            if (list.Children.Count > 0)
            {
                list.Children.Add(new Border { Height = 1, Background = _c.Line, Margin = new Thickness(18, 0, 0, 0) });
            }
            list.Children.Add(row);
        }
        return new Border { Child = list, Background = _c.Card, CornerRadius = new CornerRadius(16), ClipToBounds = true };
    }

    private Control Row(string title, string detail, IBrush? dot, string? note, Action? open)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(18, 12) };
        if (dot != null)
        {
            row.Children.Add(new Ellipse
            {
                Width = 12, Height = 12, Fill = dot, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center
            });
        }
        var words = Column(1);
        words.Children.Add(Label(title, 17, FontWeight.Medium));
        words.Children.Add(Small(note ?? detail));
        Grid.SetColumn(words, 1);
        row.Children.Add(words);
        if (open == null)
        {
            if (dot == null)
            {
                words.Opacity = 0.55;
            }
            return row;
        }
        var arrow = Chevron();
        Grid.SetColumn(arrow, 2);
        row.Children.Add(arrow);
        return Press(row, open);
    }

    private Button Press(Control content, Action action, IBrush? background = null, double radius = 0)
    {
        var button = new Button
        {
            Content = content, Background = background ?? Brushes.Transparent, BorderThickness = default, Padding = default,
            CornerRadius = new CornerRadius(radius),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        // The theme would swap in its own colors while the button is pressed.
        foreach (var state in new[] { "PointerOver", "Pressed" })
        {
            button.Resources[$"ButtonBackground{state}"] = background ?? _c.Soft;
        }
        button.Click += (_, _) => action();
        return button;
    }

    private Button Wide(string text, Action action, IBrush background, IBrush ink, bool enabled)
    {
        var button = Press(new TextBlock
        {
            Text = text, FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = ink, TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 14)
        }, action, background, 28);
        button.MinHeight = 56;
        button.IsEnabled = enabled;
        button.Resources["ButtonBackgroundDisabled"] = background;
        button.Opacity = enabled ? 1 : 0.4;
        return button;
    }

    private Button Primary(string text, Action action, bool enabled = true, IBrush? background = null) =>
        Wide(text, action, background ?? _c.Accent, _c.OnAccent, enabled);

    private Button Secondary(string text, Action action, bool enabled = true, IBrush? ink = null) =>
        Wide(text, action, _c.Soft, ink ?? _c.Accent, enabled);

    private Button Quiet(string text, Action action) => Wide(text, action, Brushes.Transparent, _c.Muted, true);
}
