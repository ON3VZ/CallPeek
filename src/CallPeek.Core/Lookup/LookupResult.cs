using CallPeek.Core.Geo;
using CallPeek.Core.Qrz;
using CallPeek.Core.Stations;

namespace CallPeek.Core.Lookup;

public enum LookupStage
{
    /// <summary>Only what N1MM sent (country prefix, continent, zone). QRZ data still coming.</summary>
    N1mmOnly,
    Cached,
    Live,
    NotFound,
    NoQrzLogin,
    Error,
}

public sealed record LookupResult
{
    public long Sequence { get; init; }
    public string Call { get; init; } = "";
    public string MyCall { get; init; } = "";
    public StationProfile? Station { get; init; }
    public LookupStage Stage { get; init; }
    public QrzRecord? Record { get; init; }

    /// <summary>Country name from QRZ (empty until QRZ answered).</summary>
    public string Country { get; init; } = "";
    /// <summary>Country prefix as N1MM reports it ("K", "DL", "ON").</summary>
    public string CountryPrefix { get; init; } = "";
    /// <summary>Resolved display name and flag (QRZ name first, N1MM prefix as fallback).</summary>
    public CountryInfo? CountryInfo { get; init; }
    public string Continent { get; init; } = "";
    public string Grid { get; init; } = "";
    public int? CqZone { get; init; }
    public int? ItuZone { get; init; }

    public PathInfo? Path { get; init; }
    /// <summary>True when the target position comes from a coarse locator (4 chars or less).</summary>
    public bool PathIsApproximate { get; init; }
    public RemoteTime? RemoteTime { get; init; }

    public bool IsLogged { get; init; }
    public long ElapsedMs { get; init; }
    public QrzErrorKind ErrorKind { get; init; }
    public string ErrorMessage { get; init; } = "";
}
