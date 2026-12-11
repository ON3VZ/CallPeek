using CallPeek.Core.Geo;
using CallPeek.Core.N1mm;
using CallPeek.Core.Storage;

namespace CallPeek.Core.Stations;

/// <summary>The place you operate from with a given call (e.g. ON3VZ at home, OR80WLD at the club).</summary>
public sealed class StationProfile
{
    public string Call { get; set; } = "";
    public string Locator { get; set; } = "";
    public string Label { get; set; } = "";

    public bool TryGetPoint(out GeoPoint point) => Maidenhead.TryToPoint(Locator, out point);
}

public sealed class StationProfileStore
{
    private readonly string? _file;
    private readonly object _gate = new();
    private List<StationProfile> _profiles;

    public StationProfileStore(string? file)
    {
        _file = file;
        _profiles = (file is null ? null : JsonFile.Read<List<StationProfile>>(file)) ?? [];
        _profiles.RemoveAll(p => string.IsNullOrWhiteSpace(p.Call));
    }

    public IReadOnlyList<StationProfile> All
    {
        get { lock (_gate) return _profiles.ToList(); }
    }

    /// <summary>
    /// Finds the profile for the call N1MM reports as mycall.
    /// Exact match first ("OR80WLD"), then the base call ("ON3VZ/P" uses "ON3VZ").
    /// </summary>
    public StationProfile? Find(string myCall)
    {
        var call = Callsign.Normalize(myCall);
        if (call.Length == 0) return null;
        lock (_gate)
        {
            return _profiles.FirstOrDefault(p => string.Equals(p.Call, call, StringComparison.OrdinalIgnoreCase))
                ?? _profiles.FirstOrDefault(p => string.Equals(p.Call, Callsign.BaseCall(call), StringComparison.OrdinalIgnoreCase));
        }
    }

    public void Upsert(StationProfile profile)
    {
        profile.Call = Callsign.Normalize(profile.Call);
        profile.Locator = Maidenhead.Format(profile.Locator);
        if (profile.Call.Length == 0) throw new ArgumentException("Call is required.", nameof(profile));
        if (!Maidenhead.IsValid(profile.Locator)) throw new ArgumentException("Invalid locator.", nameof(profile));
        lock (_gate)
        {
            _profiles.RemoveAll(p => string.Equals(p.Call, profile.Call, StringComparison.OrdinalIgnoreCase));
            _profiles.Add(profile);
            _profiles.Sort((a, b) => string.CompareOrdinal(a.Call, b.Call));
            Save();
        }
    }

    public void ReplaceAll(IEnumerable<StationProfile> profiles)
    {
        lock (_gate)
        {
            _profiles = profiles
                .Where(p => !string.IsNullOrWhiteSpace(p.Call) && Maidenhead.IsValid(p.Locator))
                .Select(p => new StationProfile { Call = Callsign.Normalize(p.Call), Locator = Maidenhead.Format(p.Locator), Label = p.Label.Trim() })
                .GroupBy(p => p.Call).Select(g => g.Last())
                .OrderBy(p => p.Call, StringComparer.Ordinal).ToList();
            Save();
        }
    }

    private void Save()
    {
        if (_file is not null) JsonFile.Write(_file, _profiles);
    }
}
