namespace CallPeek.Core.N1mm;

/// <summary>Kind of UDP packet broadcast by N1MM Logger+.</summary>
public enum N1mmPacketKind
{
    Unknown,
    LookupInfo,
    ContactInfo,
    ContactReplace,
    ContactDelete,
    AppInfo,
}

/// <summary>
/// The fields CallPeek needs from an N1MM packet. Everything is optional because
/// N1MM leaves many fields empty depending on the contest.
/// </summary>
public sealed record N1mmPacket
{
    public N1mmPacketKind Kind { get; init; }
    public string Call { get; init; } = "";
    public string MyCall { get; init; } = "";
    public string CountryPrefix { get; init; } = "";
    public string Continent { get; init; } = "";
    public string Band { get; init; } = "";
    public string Mode { get; init; } = "";
    public string ContestName { get; init; } = "";
    public string StationName { get; init; } = "";
    public string GridSquare { get; init; } = "";
    public string Name { get; init; } = "";
    public string Qth { get; init; } = "";
    public int? Zone { get; init; }
    public DateTime ReceivedUtc { get; init; } = DateTime.UtcNow;
}
