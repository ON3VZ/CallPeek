namespace CallPeek.Core.Qrz;

/// <summary>Subset of the QRZ.com XML callsign record that CallPeek shows.</summary>
public sealed record QrzRecord
{
    public string Call { get; init; } = "";
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public string Nickname { get; init; } = "";
    public string NameFormatted { get; init; } = "";
    public string City { get; init; } = "";
    public string State { get; init; } = "";
    public string County { get; init; } = "";
    public string Country { get; init; } = "";
    public string Grid { get; init; } = "";
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public int? CqZone { get; init; }
    public int? ItuZone { get; init; }
    public int? Dxcc { get; init; }
    public string QslManager { get; init; } = "";
    public bool? Lotw { get; init; }
    public bool? Eqsl { get; init; }
    public bool? PaperQsl { get; init; }
    public string TimeZone { get; init; } = "";
    public double? GmtOffset { get; init; }
    public bool? ObservesDst { get; init; }
    public string LicenseClass { get; init; } = "";
    public string ImageUrl { get; init; } = "";

    /// <summary>The name operators use on air: nickname if set, else first name.</summary>
    public string CallName
    {
        get
        {
            var n = !string.IsNullOrWhiteSpace(Nickname) ? Nickname : FirstName;
            n = n.Trim();
            var space = n.IndexOf(' ');
            return space > 0 ? n[..space] : n;
        }
    }
}

public enum QrzErrorKind
{
    None,
    NotFound,
    BadCredentials,
    SessionExpired,
    NoSubscription,
    Network,
    Other,
}

public sealed class QrzException(QrzErrorKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public QrzErrorKind Kind { get; } = kind;
}

/// <summary>State of the QRZ account after a successful login.</summary>
public sealed record QrzAccountStatus(bool HasXmlSubscription, string SubscriptionExpires, int LookupsToday);
