using System.Net.Sockets;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using CallPeek.Core.Localization;
using CallPeek.Core.Lookup;
using CallPeek.Core.N1mm;
using CallPeek.Core.Qrz;
using CallPeek.Core.Stations;
using CallPeek.Core.Storage;
using CallPeek.Infrastructure;

namespace CallPeek;

public partial class App : Application
{
    public static App Instance => (App)Current;

    public AppSettings Settings { get; private set; } = new();
    public ISecretStore Secrets { get; private set; } = null!;
    public QrzClient Qrz { get; private set; } = null!;
    public LookupCache Cache { get; private set; } = null!;
    public StationProfileStore Profiles { get; private set; } = null!;
    public LookupService Lookup { get; private set; } = null!;
    public N1mmUdpListener? Listener { get; private set; }
    public string ListenerError { get; private set; } = "";
    public PhotoService Photos { get; private set; } = null!;
    public UpdateService Updates { get; private set; } = null!;

    public static string VersionText =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>Raised on the UI thread when listener or QRZ status changes.</summary>
    public event Action? StatusChanged;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;

        AppPaths.Ensure();
        Settings = AppSettings.Load();
        Loc.SetLanguage(Settings.Language);
        ApplyTheme(Settings.Theme);

        Secrets = new DpapiSecretStore(AppPaths.SecretFile);
        Qrz = new QrzClient($"CallPeek {VersionText}");
        var password = Secrets.Load();
        if (!string.IsNullOrEmpty(Settings.QrzUsername) && !string.IsNullOrEmpty(password))
            Qrz.SetCredentials(Settings.QrzUsername, password);

        Cache = new LookupCache(AppPaths.CacheFile, TimeSpan.FromDays(Settings.CacheDays));
        Profiles = new StationProfileStore(AppPaths.ProfilesFile);
        Lookup = new LookupService(Qrz, Cache, Profiles);
        Photos = new PhotoService();
        Updates = new UpdateService(includePrereleases: VersionText.StartsWith("0.", StringComparison.Ordinal));

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        RestartListener();
        _ = LoginInBackgroundAsync();

        if (!Settings.FirstRunDone || !Qrz.HasCredentials || Profiles.All.Count == 0)
            Dispatcher.BeginInvoke(() => window.OpenSettings(firstRun: true), DispatcherPriority.ApplicationIdle);
    }

    public void RestartListener()
    {
        var old = Listener;
        Listener = null;
        if (old is not null)
            _ = old.DisposeAsync().AsTask();

        ListenerError = "";
        try
        {
            var listener = new N1mmUdpListener(Settings.UdpPort, Settings.ListenOnNetwork);
            listener.PacketReceived += p =>
            {
                Lookup.HandlePacket(p);
                Dispatcher.BeginInvoke(() => StatusChanged?.Invoke());
            };
            listener.Start();
            Listener = listener;
        }
        catch (SocketException)
        {
            ListenerError = Loc.Format("PortInUse", Settings.UdpPort);
            if (old is null) Dispatcher.BeginInvoke(() =>
                MessageBox.Show(ListenerError, "CallPeek", MessageBoxButton.OK, MessageBoxImage.Warning));
        }
        StatusChanged?.Invoke();
    }

    public async Task LoginInBackgroundAsync()
    {
        if (!Qrz.HasCredentials) { StatusChanged?.Invoke(); return; }
        try { await Qrz.LoginAsync(); }
        catch (QrzException) { /* shown via status dot */ }
        await Dispatcher.InvokeAsync(() => StatusChanged?.Invoke());
    }

    public void ApplyTheme(string theme)
    {
        var file = theme switch { "light" => "Themes/Light.xaml", "n1mm" => "Themes/N1mm.xaml", _ => "Themes/Dark.xaml" };
        var dict = new ResourceDictionary { Source = new Uri(file, UriKind.Relative) };
        Resources.MergedDictionaries[0] = dict;
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Never crash during a contest: show the problem and keep running.
        MessageBox.Show(e.Exception.Message, "CallPeek", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Settings.Save();
            Cache.Dispose();
            Photos.Dispose();
            Updates.ApplyOnExit();
            Qrz.Dispose();
            Listener?.DisposeAsync().AsTask().Wait(500);
        }
        catch { /* best effort on shutdown */ }
        base.OnExit(e);
    }
}
