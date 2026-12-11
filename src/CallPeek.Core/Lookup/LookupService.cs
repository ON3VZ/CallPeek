using System.Diagnostics;
using CallPeek.Core.Geo;
using CallPeek.Core.N1mm;
using CallPeek.Core.Qrz;
using CallPeek.Core.Stations;
using CallPeek.Core.Storage;

namespace CallPeek.Core.Lookup;

/// <summary>
/// Turns N1MM packets into results for the screen. Shows N1MM data at once,
/// then fills in cached or live QRZ data. A newer call always cancels an older lookup.
/// </summary>
public sealed class LookupService
{
    public interface IQrzLookup
    {
        bool HasCredentials { get; }
        Task<QrzRecord?> LookupAsync(string call, CancellationToken ct);
    }

    private sealed class QrzAdapter(QrzClient client) : IQrzLookup
    {
        public bool HasCredentials => client.HasCredentials;
        public Task<QrzRecord?> LookupAsync(string call, CancellationToken ct) => client.LookupAsync(call, ct);
    }

    private readonly IQrzLookup _qrz;
    private readonly LookupCache _cache;
    private readonly StationProfileStore _profiles;
    private readonly Func<DateTime> _utcNow;
    private readonly object _gate = new();
    private readonly HashSet<string> _askedStations = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _current;
    private long _sequence;
    private LookupResult? _last;

    /// <summary>Raised on any thread; the UI must marshal to its dispatcher.</summary>
    public event Action<LookupResult>? ResultChanged;
    /// <summary>Raised once per unknown operating call so the UI can ask for its locator.</summary>
    public event Action<string>? UnknownStation;
    public event Action<string>? MyCallChanged;

    public string CurrentMyCall { get; private set; } = "";
    public LookupResult? Last { get { lock (_gate) return _last; } }

    public LookupService(QrzClient qrz, LookupCache cache, StationProfileStore profiles)
        : this(new QrzAdapter(qrz), cache, profiles, () => DateTime.UtcNow) { }

    public LookupService(IQrzLookup qrz, LookupCache cache, StationProfileStore profiles, Func<DateTime> utcNow)
    {
        _qrz = qrz;
        _cache = cache;
        _profiles = profiles;
        _utcNow = utcNow;
    }

    public void HandlePacket(N1mmPacket packet)
    {
        if (packet.MyCall.Length > 0 && !string.Equals(packet.MyCall, CurrentMyCall, StringComparison.OrdinalIgnoreCase))
        {
            CurrentMyCall = packet.MyCall;
            MyCallChanged?.Invoke(CurrentMyCall);
            CheckStation(CurrentMyCall);
        }

        switch (packet.Kind)
        {
            case N1mmPacketKind.LookupInfo:
                if (Callsign.LooksValid(packet.Call))
                    _ = LookupAsync(packet);
                break;
            case N1mmPacketKind.ContactInfo:
            case N1mmPacketKind.ContactReplace:
                MarkLogged(packet.Call);
                break;
        }
    }

    /// <summary>Manual lookup (typed in CallPeek itself).</summary>
    public Task LookupAsync(string call) =>
        LookupAsync(new N1mmPacket { Kind = N1mmPacketKind.LookupInfo, Call = Callsign.Normalize(call), MyCall = CurrentMyCall });

    /// <summary>Re-run geo for the last result, e.g. after a station profile was added.</summary>
    public void RefreshGeometry()
    {
        LookupResult? last;
        lock (_gate) last = _last;
        if (last is null) return;
        Publish(WithGeometry(last with { Station = _profiles.Find(last.MyCall) }, null));
    }

    private void CheckStation(string myCall)
    {
        if (_profiles.Find(myCall) is not null) return;
        bool ask;
        lock (_gate) ask = _askedStations.Add(myCall);
        if (ask) UnknownStation?.Invoke(myCall);
    }

    private async Task LookupAsync(N1mmPacket packet)
    {
        var sw = Stopwatch.StartNew();
        CancellationTokenSource cts;
        long seq;
        lock (_gate)
        {
            _current?.Cancel();
            _current?.Dispose();
            _current = cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            seq = ++_sequence;
        }

        var myCall = packet.MyCall.Length > 0 ? packet.MyCall : CurrentMyCall;
        var station = _profiles.Find(myCall);
        var baseResult = new LookupResult
        {
            Sequence = seq,
            Call = packet.Call,
            MyCall = myCall,
            Station = station,
            Stage = LookupStage.N1mmOnly,
            CountryPrefix = packet.CountryPrefix,
            Continent = packet.Continent,
            CqZone = packet.Zone,
            Grid = packet.GridSquare,
        };
        Publish(WithGeometry(baseResult, null), sw);

        var key = Callsign.BaseCall(packet.Call);
        if (_cache.TryGet(key, out var cached))
        {
            Publish(WithGeometry(Merge(baseResult, cached, cached is null ? LookupStage.NotFound : LookupStage.Cached), cached), sw);
            return;
        }

        if (!_qrz.HasCredentials)
        {
            Publish(baseResult with { Stage = LookupStage.NoQrzLogin }, sw);
            return;
        }

        try
        {
            var record = await _qrz.LookupAsync(key, cts.Token).ConfigureAwait(false);
            _cache.Put(key, record);
            if (cts.IsCancellationRequested) return;
            Publish(WithGeometry(Merge(baseResult, record, record is null ? LookupStage.NotFound : LookupStage.Live), record), sw);
        }
        catch (OperationCanceledException)
        {
            // A newer call replaced this one, or the lookup timed out.
            if (IsCurrent(seq))
                Publish(WithGeometry(baseResult with { Stage = LookupStage.Error, ErrorKind = QrzErrorKind.Network, ErrorMessage = "Timeout" }, null), sw);
        }
        catch (QrzException ex)
        {
            if (IsCurrent(seq))
                Publish(WithGeometry(baseResult with { Stage = LookupStage.Error, ErrorKind = ex.Kind, ErrorMessage = ex.Message }, null), sw);
        }
    }

    private bool IsCurrent(long seq)
    {
        lock (_gate) return seq == _sequence;
    }

    private static LookupResult Merge(LookupResult r, QrzRecord? rec, LookupStage stage)
    {
        if (rec is null) return r with { Stage = stage };
        return r with
        {
            Stage = stage,
            Record = rec,
            Country = string.IsNullOrEmpty(rec.Country) ? r.Country : rec.Country,
            Grid = string.IsNullOrEmpty(rec.Grid) ? r.Grid : rec.Grid,
            CqZone = rec.CqZone ?? r.CqZone,
            ItuZone = rec.ItuZone ?? r.ItuZone,
        };
    }

    private LookupResult WithGeometry(LookupResult r, QrzRecord? rec)
    {
        rec ??= r.Record;
        GeoPoint? target = null;
        var approx = false;
        if (rec?.Latitude is { } lat && rec.Longitude is { } lon && new GeoPoint(lat, lon).IsValid)
        {
            target = new GeoPoint(lat, lon);
        }
        else if (Maidenhead.TryToPoint(r.Grid, out var g))
        {
            target = g;
            approx = r.Grid.Trim().Length <= 4;
        }

        var country = Countries.Resolve(r.Country, r.CountryPrefix);
        PathInfo? path = null;
        if (target is { } t && r.Station is { } st && st.TryGetPoint(out var origin))
            path = GreatCircle.Compute(origin, t);

        return r with
        {
            Path = path,
            PathIsApproximate = approx,
            RemoteTime = RemoteClock.For(rec, target, _utcNow(), country?.FlagCode),
            CountryInfo = country,
        };
    }

    private void MarkLogged(string call)
    {
        LookupResult? updated = null;
        lock (_gate)
        {
            if (_last is not null && string.Equals(_last.Call, call, StringComparison.OrdinalIgnoreCase) && !_last.IsLogged)
                updated = _last = _last with { IsLogged = true };
        }
        if (updated is not null) ResultChanged?.Invoke(updated);
    }

    private void Publish(LookupResult r, Stopwatch? sw = null)
    {
        if (sw is not null) r = r with { ElapsedMs = sw.ElapsedMilliseconds };
        lock (_gate)
        {
            if (r.Sequence != _sequence) return;
            _last = r;
        }
        ResultChanged?.Invoke(r);
    }
}
