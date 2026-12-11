using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CallPeek.Core.Localization;
using CallPeek.Core.Lookup;
using CallPeek.Core.Qrz;
using CallPeek.Infrastructure;

namespace CallPeek;

public enum ChipKind { Neutral, Good, Muted }

public sealed record Chip(string Text, ChipKind Kind);

public enum Health { Unknown, Ok, Warning, Error }

/// <summary>Everything the main window shows, as ready-to-display text.</summary>
public sealed class MainViewModel : ObservableObject
{
    private string _call = "";
    private string _countryName = "";
    private string _continent = "";
    private ImageSource? _flag;
    private ImageSource? _photo;
    private static readonly Dictionary<string, ImageSource?> FlagCache = new();
    private string _callName = "";
    private string _fullName = "";
    private string _location = "";
    private string _distance = "-";
    private string _beamSp = "-";
    private string _beamLp = "";
    private string _localTime = "-";
    private string _utcOffset = "";
    private string _message = "";
    private string _operatingAs = "";
    private string _timing = "";
    private bool _hasResult;
    private bool _isLogged;
    private bool _isApprox;
    private Health _n1mm;
    private Health _qrz;
    private string _n1mmTip = "";
    private string _qrzTip = "";

    public ObservableCollection<Chip> Chips { get; } = [];

    public string Call { get => _call; private set => Set(ref _call, value); }
    public string CountryName { get => _countryName; private set => Set(ref _countryName, value); }
    public string Continent { get => _continent; private set => Set(ref _continent, value); }
    public ImageSource? Flag { get => _flag; private set => Set(ref _flag, value); }
    public ImageSource? Photo { get => _photo; set { if (Set(ref _photo, value)) Raise(nameof(ShowPhoto)); } }
    public bool ShowPhoto => Photo is not null && !IsCompact;
    public long Sequence { get; private set; }

    private string _updateText = "";
    private bool _updateIdle = true;
    public string UpdateText { get => _updateText; set => Set(ref _updateText, value); }
    public bool UpdateIdle { get => _updateIdle; set => Set(ref _updateIdle, value); }
    public string CallName { get => _callName; private set => Set(ref _callName, value); }
    public string FullName { get => _fullName; private set { if (Set(ref _fullName, value)) Raise(nameof(FullNameShown)); } }
    public string Location { get => _location; private set { if (Set(ref _location, value)) Raise(nameof(ShowLocation)); } }
    public string Distance { get => _distance; private set => Set(ref _distance, value); }
    public string BeamSp { get => _beamSp; private set => Set(ref _beamSp, value); }
    public string BeamLp { get => _beamLp; private set => Set(ref _beamLp, value); }
    public string LocalTime { get => _localTime; private set => Set(ref _localTime, value); }
    public string UtcOffset { get => _utcOffset; private set => Set(ref _utcOffset, value); }
    public string Message { get => _message; private set => Set(ref _message, value); }
    public string OperatingAs { get => _operatingAs; private set => Set(ref _operatingAs, value); }
    public string Timing { get => _timing; private set => Set(ref _timing, value); }
    public bool HasResult { get => _hasResult; private set => Set(ref _hasResult, value); }
    public bool IsLogged { get => _isLogged; private set => Set(ref _isLogged, value); }
    public bool IsApprox { get => _isApprox; private set { if (Set(ref _isApprox, value)) Raise(nameof(ApproxLabel)); } }
    public Health N1mmHealth { get => _n1mm; private set => Set(ref _n1mm, value); }
    public Health QrzHealth { get => _qrz; private set => Set(ref _qrz, value); }
    public string N1mmTip { get => _n1mmTip; private set => Set(ref _n1mmTip, value); }
    public string QrzTip { get => _qrzTip; private set => Set(ref _qrzTip, value); }

    public string WaitingText => Loc.Get("WaitingForN1mm");
    public string ApproxLabel => IsApprox ? Loc.Get("Approx") : "";
    public string FullNameShown => IsCompact ? "" : FullName;
    public bool ShowLocation => !IsCompact && !string.IsNullOrWhiteSpace(Location);
    public bool ShowChips => !IsCompact && HasResult && Chips.Count > 0;

    private bool _isCompact;
    public bool IsCompact
    {
        get => _isCompact;
        set { if (Set(ref _isCompact, value)) { Raise(nameof(FullNameShown)); Raise(nameof(ShowLocation)); Raise(nameof(ShowChips)); Raise(nameof(ShowPhoto)); } }
    }
    public string LoggedText => Loc.Get("Logged");

    private LookupResult? _last;

    public void ShowResult(LookupResult r)
    {
        _last = r;
        var app = App.Instance;
        var miles = app.Settings.UseMiles;
        var rec = r.Record;

        HasResult = true;
        IsLogged = r.IsLogged;
        if (r.Sequence != Sequence || r.Call != Call) Photo = null;
        Sequence = r.Sequence;
        CountryName = r.CountryInfo?.Name ?? "";
        Continent = string.IsNullOrWhiteSpace(r.Continent) ? "" : "· " + r.Continent;
        Flag = LoadFlag(r.CountryInfo?.FlagCode);
        Call = r.Call;

        CallName = rec?.CallName ?? "";
        var full = rec is null ? "" : (!string.IsNullOrWhiteSpace(rec.NameFormatted) ? rec.NameFormatted : $"{rec.FirstName} {rec.LastName}".Trim());
        FullName = full.Equals(CallName, StringComparison.OrdinalIgnoreCase) ? "" : full;
        Location = rec is null ? "" : string.Join(", ", new[] { rec.City, rec.State }.Where(s => !string.IsNullOrWhiteSpace(s)));

        if (r.Path is { } p)
        {
            var d = miles ? p.DistanceKm * 0.621371 : p.DistanceKm;
            Distance = d.ToString("N0", Loc.Culture) + (miles ? " mi" : " km");
            BeamSp = $"{Math.Round(p.BearingShortPath) % 360:0}°";
            BeamLp = $"/ {Math.Round(p.BearingLongPath) % 360:0}°";
        }
        else
        {
            Distance = "-"; BeamSp = "-"; BeamLp = "";
        }
        IsApprox = r.Path is not null && r.PathIsApproximate;

        if (r.RemoteTime is { } t)
        {
            LocalTime = (t.IsApproximate ? "~" : "") + t.LocalTime.ToString("HH:mm", CultureInfo.InvariantCulture);
            var off = t.UtcOffsetHours;
            UtcOffset = off == 0 ? "UTC" : "UTC" + (off > 0 ? "+" : "−") + Math.Abs(off).ToString("0.##", CultureInfo.InvariantCulture);
        }
        else
        {
            LocalTime = "-"; UtcOffset = "";
        }

        Chips.Clear();
        if (!string.IsNullOrWhiteSpace(r.Grid)) Chips.Add(new Chip(Core.Geo.Maidenhead.Format(r.Grid), ChipKind.Neutral));
        if (r.CqZone is { } cq) Chips.Add(new Chip($"CQ {cq}", ChipKind.Neutral));
        if (r.ItuZone is { } itu) Chips.Add(new Chip($"ITU {itu}", ChipKind.Neutral));
        if (rec?.Lotw == true) Chips.Add(new Chip("✓ LoTW", ChipKind.Good));
        if (rec?.Eqsl == true) Chips.Add(new Chip("✓ eQSL", ChipKind.Good));
        var mgr = rec?.QslManager?.Trim() ?? "";
        var mgrIsSelf = mgr.Length == 0 || Core.N1mm.Callsign.BaseCall(mgr) == Core.N1mm.Callsign.BaseCall(rec?.Call ?? "");
        if (!mgrIsSelf) Chips.Add(new Chip(Loc.Format("Manager", rec!.QslManager), ChipKind.Muted));
        else if (rec?.PaperQsl == true) Chips.Add(new Chip(Loc.Get("Direct"), ChipKind.Muted));
        Raise(nameof(ShowChips));

        Message = r.Stage switch
        {
            LookupStage.NotFound => Loc.Get("NotFound"),
            LookupStage.NoQrzLogin => Loc.Get("NoQrzLogin"),
            LookupStage.Error => r.ErrorKind switch
            {
                QrzErrorKind.Network => Loc.Get("ErrorNetwork"),
                QrzErrorKind.BadCredentials => Loc.Get("ErrorBadCredentials"),
                _ => Loc.Format("ErrorOther", r.ErrorMessage),
            },
            _ when r.Station is null && !string.IsNullOrEmpty(r.MyCall) => Loc.Format("NoStationProfile", r.MyCall),
            _ => "",
        };

        Timing = r.Stage switch
        {
            LookupStage.Cached => $"{Loc.Get("Cached")} {r.ElapsedMs} ms",
            LookupStage.Live => $"{Loc.Get("Live")} {r.ElapsedMs} ms",
            _ => "",
        };
        UpdateOperatingAs(r.MyCall);
    }

    public void UpdateOperatingAs(string myCall)
    {
        if (string.IsNullOrEmpty(myCall)) { OperatingAs = ""; return; }
        var st = App.Instance.Profiles.Find(myCall);
        OperatingAs = $"{Loc.Get("OperatingAs")} {myCall}" + (st is null ? "" : $" · {st.Locator}");
    }

    /// <summary>Re-render the last result (after unit or profile changes).</summary>
    public void Refresh()
    {
        if (_last is not null) ShowResult(_last);
    }

    public void UpdateHealth()
    {
        var app = App.Instance;
        if (!string.IsNullOrEmpty(app.ListenerError))
        {
            N1mmHealth = Health.Error; N1mmTip = app.ListenerError;
        }
        else if (app.Listener?.LastPacketUtc is { } last)
        {
            N1mmHealth = Health.Ok;
            N1mmTip = $"UDP {app.Settings.UdpPort} · {last.ToLocalTime():HH:mm:ss}";
        }
        else
        {
            N1mmHealth = Health.Warning; N1mmTip = $"UDP {app.Settings.UdpPort} · {Loc.Get("WaitingForN1mm")}";
        }

        var acc = app.Qrz.Account;
        if (!app.Qrz.HasCredentials) { QrzHealth = Health.Error; QrzTip = Loc.Get("NoQrzLogin"); }
        else if (acc is null) { QrzHealth = Health.Unknown; QrzTip = "QRZ.com"; }
        else if (acc.HasXmlSubscription) { QrzHealth = Health.Ok; QrzTip = Loc.Format("LoginOk", acc.SubscriptionExpires); }
        else { QrzHealth = Health.Warning; QrzTip = Loc.Get("LoginOkNoSub"); }
    }

    private static ImageSource? LoadFlag(string? code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        if (FlagCache.TryGetValue(code, out var cached)) return cached;
        ImageSource? img = null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri($"pack://application:,,,/Assets/Flags/{code}.png", UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            img = bmp;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException)
        {
            img = null;
        }
        FlagCache[code] = img;
        return img;
    }
}
