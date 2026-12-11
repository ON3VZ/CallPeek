using System.ComponentModel;
using System.Windows;
using CallPeek.Core.Localization;
using CallPeek.Core.Lookup;

namespace CallPeek;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private bool _promptOpen;
    private CancellationTokenSource? _photoCts;
    private string _photoUrl = "";

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        var app = App.Instance;
        app.Lookup.ResultChanged += r => Dispatcher.BeginInvoke(() => OnResult(r));
        app.Lookup.MyCallChanged += c => Dispatcher.BeginInvoke(() => _vm.UpdateOperatingAs(c));
        app.Lookup.UnknownStation += c => Dispatcher.BeginInvoke(() => AskStation(c));
        app.StatusChanged += () => _vm.UpdateHealth();

        RestorePlacement();
        ApplyDisplaySettings();
        _vm.UpdateHealth();
        Loaded += async (_, _) => await CheckForUpdateAsync();
    }

    private void OnResult(LookupResult r)
    {
        var newLookup = r.Sequence != _vm.Sequence;
        _vm.ShowResult(r);
        if (newLookup)
        {
            _photoCts?.Cancel();
            _photoUrl = "";
        }
        _ = LoadPhotoAsync(r);
    }

    /// <summary>Photo arrives after the text; a newer call cancels it.</summary>
    private async Task LoadPhotoAsync(LookupResult r)
    {
        var url = r.Record?.ImageUrl ?? "";
        if (!App.Instance.Settings.ShowPhoto || url.Length == 0 || url == _photoUrl) return;
        _photoUrl = url;
        _photoCts?.Cancel();
        var cts = _photoCts = new CancellationTokenSource();
        var photo = await App.Instance.Photos.GetAsync(url, cts.Token);
        if (!cts.IsCancellationRequested && _vm.Sequence == r.Sequence)
            _vm.Photo = photo;
    }

    private readonly System.Windows.Threading.DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(6) };
    private bool _updateDismissed;

    private async Task CheckForUpdateAsync()
    {
        if (!_updateTimer.IsEnabled)
        {
            _updateTimer.Tick += async (_, _) => await CheckForUpdateAsync();
            _updateTimer.Start();
        }
        var version = await App.Instance.Updates.CheckAndDownloadAsync();
        if (version is not null && !_updateDismissed)
            _vm.UpdateText = Loc.Format("UpdateReady", version);
    }

    private void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        _vm.UpdateIdle = false;
        try
        {
            App.Instance.Settings.Save();
            App.Instance.Cache.Flush();
            App.Instance.Updates.RestartNow();
        }
        catch (Exception ex)
        {
            _vm.UpdateText = Loc.Format("UpdateFailed", ex.Message);
            _vm.UpdateIdle = true;
        }
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        var top = Topmost;
        Topmost = true;
        Topmost = top;
    }

    private void LaterUpdate_Click(object sender, RoutedEventArgs e)
    {
        // Hides the banner; the update is still installed when CallPeek is closed.
        _updateDismissed = true;
        _vm.UpdateText = "";
    }

    public void ApplyDisplaySettings()
    {
        var s = App.Instance.Settings;
        Topmost = s.AlwaysOnTop;
        PinButton.Opacity = s.AlwaysOnTop ? 1.0 : 0.45;
        Scale.ScaleX = Scale.ScaleY = s.FontScale;

        _vm.IsCompact = s.CompactMode;
        if (!s.ShowPhoto) { _vm.Photo = null; _photoUrl = ""; }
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
