using System.ComponentModel;
using System.Windows;
using CallPeek.Core.Lookup;

namespace CallPeek;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private bool _promptOpen;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        var app = App.Instance;
        app.Lookup.ResultChanged += r => Dispatcher.BeginInvoke(() => _vm.ShowResult(r));
        app.Lookup.MyCallChanged += c => Dispatcher.BeginInvoke(() => _vm.UpdateOperatingAs(c));
        app.Lookup.UnknownStation += c => Dispatcher.BeginInvoke(() => AskStation(c));
        app.StatusChanged += () => _vm.UpdateHealth();

        RestorePlacement();
        ApplyDisplaySettings();
        _vm.UpdateHealth();
    }

    public void ApplyDisplaySettings()
    {
        var s = App.Instance.Settings;
        Topmost = s.AlwaysOnTop;
        PinButton.Opacity = s.AlwaysOnTop ? 1.0 : 0.45;
        Scale.ScaleX = Scale.ScaleY = s.FontScale;

        _vm.IsCompact = s.CompactMode;
        var full = s.CompactMode ? Visibility.Collapsed : Visibility.Visible;
        TimeTile.Visibility = full;
        TimeCol.Width = s.CompactMode ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        TimeGap.Width = s.CompactMode ? new GridLength(0) : new GridLength(8);
        _vm.Refresh();
    }

    private void AskStation(string myCall)
    {
        if (_promptOpen || App.Instance.Profiles.Find(myCall) is not null) return;
        _promptOpen = true;
        try
        {
            var dlg = new LocatorPromptWindow(myCall) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                App.Instance.Lookup.RefreshGeometry();
                _vm.UpdateOperatingAs(myCall);
            }
        }
        finally
        {
            _promptOpen = false;
        }
    }

    public void OpenSettings(bool firstRun = false)
    {
        var dlg = new SettingsWindow(firstRun) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            ApplyDisplaySettings();
            App.Instance.Lookup.RefreshGeometry();
            _vm.UpdateHealth();
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void Help_Click(object sender, RoutedEventArgs e) => new HelpWindow { Owner = this }.Show();

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        var s = App.Instance.Settings;
        s.AlwaysOnTop = !s.AlwaysOnTop;
        s.Save();
        ApplyDisplaySettings();
    }

    private void RestorePlacement()
    {
        var s = App.Instance.Settings;
        if (s.WindowWidth is { } w && w >= MinWidth) Width = w;
        if (s.WindowLeft is { } left && s.WindowTop is { } top)
        {
            // Only restore if the position is still on a visible screen (e.g. laptop without second monitor).
            var inside = left >= SystemParameters.VirtualScreenLeft - 50 &&
                         top >= SystemParameters.VirtualScreenTop - 10 &&
                         left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
                         top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60;
            if (inside)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var s = App.Instance.Settings;
        if (WindowState == WindowState.Normal)
        {
            s.WindowLeft = Left;
            s.WindowTop = Top;
            s.WindowWidth = Width;
        }
        base.OnClosing(e);
    }
}
