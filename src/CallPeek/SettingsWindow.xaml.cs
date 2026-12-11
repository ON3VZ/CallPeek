using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CallPeek.Core.Geo;
using CallPeek.Core.Localization;
using CallPeek.Core.N1mm;
using CallPeek.Core.Qrz;
using CallPeek.Core.Stations;

namespace CallPeek;

public sealed class StationRow
{
    public string Call { get; set; } = "";
    public string Locator { get; set; } = "";
    public string Label { get; set; } = "";
}

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<StationRow> _stations = [];

    public SettingsWindow(bool firstRun)
    {
        InitializeComponent();
        var app = App.Instance;
        var s = app.Settings;

        UsernameBox.Text = s.QrzUsername;
        // The stored password is never shown; leaving the box empty keeps it.
        foreach (var p in app.Profiles.All)
            _stations.Add(new StationRow { Call = p.Call, Locator = p.Locator, Label = p.Label });
        StationsGrid.ItemsSource = _stations;

        PortBox.Text = s.UdpPort.ToString();
        NetworkBox.IsChecked = s.ListenOnNetwork;
        HelpBox.Text = Loc.Format("HelpText", s.UdpPort);

        TopBox.IsChecked = s.AlwaysOnTop;
        CompactBox.IsChecked = s.CompactMode;
        PhotoBox.IsChecked = s.ShowPhoto;
        ThemeBox.SelectedIndex = s.Theme switch { "light" => 1, "n1mm" => 2, _ => 0 };
        MilesBox.IsChecked = s.UseMiles;
        ScaleSlider.Value = s.FontScale;
        LanguageBox.SelectedIndex = s.Language == "nl" ? 1 : 0;
        CacheDaysBox.Text = s.CacheDays.ToString();
        CacheInfo.Text = Loc.Format("CacheEntries", app.Cache.Count);
        ShowAccountStatus(app.Qrz.Account);

        if (firstRun)
            Tabs.SelectedIndex = !app.Qrz.HasCredentials ? 0 : app.Profiles.All.Count == 0 ? 1 : 2;
    }

    private void ShowAccountStatus(QrzAccountStatus? acc)
    {
        if (acc is null) { LoginResult.Text = ""; return; }
        LoginResult.Text = acc.HasXmlSubscription ? Loc.Format("LoginOk", acc.SubscriptionExpires) : Loc.Get("LoginOkNoSub");
    }

    private async void TestLogin_Click(object sender, RoutedEventArgs e)
    {
        var app = App.Instance;
        var user = UsernameBox.Text.Trim();
        var pass = PasswordBox.Password.Length > 0 ? PasswordBox.Password : app.Secrets.Load() ?? "";
        TestButton.IsEnabled = false;
        LoginResult.Text = Loc.Get("Testing");
        try
        {
            using var probe = new QrzClient($"CallPeek {App.VersionText}");
            probe.SetCredentials(user, pass);
            ShowAccountStatus(await probe.LoginAsync());
        }
        catch (QrzException ex)
        {
            LoginResult.Text = Loc.Format("LoginFailed", ex.Message);
        }
        finally
        {
            TestButton.IsEnabled = true;
        }
    }

    private void ClearCache_Click(object sender, RoutedEventArgs e)
    {
        App.Instance.Cache.Clear();
        CacheInfo.Text = Loc.Format("CacheEntries", 0);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        StationsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        ValidationText.Text = "";

        if (!int.TryParse(PortBox.Text.Trim(), out var port) || port is < 1024 or > 65535)
        {
            Fail(2, Loc.Get("InvalidPort"));
            return;
        }

        var rows = _stations.Where(r => !string.IsNullOrWhiteSpace(r.Call) || !string.IsNullOrWhiteSpace(r.Locator)).ToList();
        foreach (var r in rows)
        {
            if (!Callsign.LooksValid(r.Call)) { Fail(1, $"{Loc.Get("InvalidCall")} ({r.Call})"); return; }
            if (!Maidenhead.IsValid(r.Locator)) { Fail(1, $"{Loc.Get("InvalidLocator")} ({r.Call})"); return; }
        }

        var app = App.Instance;
        var s = app.Settings;
        var oldPort = s.UdpPort;
        var oldNetwork = s.ListenOnNetwork;
        var oldLanguage = s.Language;

        // QRZ credentials: password only replaced when a new one is typed.
        var user = UsernameBox.Text.Trim();
        var newPassword = PasswordBox.Password;
        if (newPassword.Length > 0) app.Secrets.Save(newPassword);
        if (user.Length == 0) app.Secrets.Delete();
        var credentialsChanged = user != s.QrzUsername || newPassword.Length > 0;
        s.QrzUsername = user;
        if (credentialsChanged)
        {
            var pw = app.Secrets.Load() ?? "";
            app.Qrz.SetCredentials(user, pw);
            _ = app.LoginInBackgroundAsync();
        }

        app.Profiles.ReplaceAll(rows.Select(r => new StationProfile { Call = r.Call, Locator = r.Locator, Label = r.Label ?? "" }));

        s.UdpPort = port;
        s.ListenOnNetwork = NetworkBox.IsChecked == true;
        s.AlwaysOnTop = TopBox.IsChecked == true;
        s.CompactMode = CompactBox.IsChecked == true;
        s.ShowPhoto = PhotoBox.IsChecked == true;
        s.Theme = (ThemeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "dark";
        s.DarkTheme = s.Theme == "dark";
        s.UseMiles = MilesBox.IsChecked == true;
        s.FontScale = Math.Round(ScaleSlider.Value, 1);
        s.Language = (LanguageBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "en";
        if (int.TryParse(CacheDaysBox.Text.Trim(), out var days) && days is >= 0 and <= 365)
        {
            s.CacheDays = days;
            app.Cache.Ttl = TimeSpan.FromDays(days);
        }
        s.FirstRunDone = true;
        s.Save();

        app.ApplyTheme(s.Theme);
        if (port != oldPort || s.ListenOnNetwork != oldNetwork) app.RestartListener();
        if (s.Language != oldLanguage)
            MessageBox.Show(this, Loc.Get("RestartToApply"), "CallPeek", MessageBoxButton.OK, MessageBoxImage.Information);

        DialogResult = true;
    }

    private void Fail(int tab, string message)
    {
        Tabs.SelectedIndex = tab;
        ValidationText.Text = message;
    }
}
