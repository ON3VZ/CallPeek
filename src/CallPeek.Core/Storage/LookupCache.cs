using System.Collections.Concurrent;
using CallPeek.Core.Qrz;

namespace CallPeek.Core.Storage;

/// <summary>
/// In-memory cache of QRZ records, persisted to a JSON file in the background.
/// A contest log of a few thousand calls stays well under a few MB and loads in milliseconds.
/// "Not found" results are cached for a short time only.
/// </summary>
public sealed class LookupCache : IDisposable
{
    public sealed class Entry
    {
        public QrzRecord? Record { get; set; }
        public DateTime FetchedUtc { get; set; }
    }

    private static readonly TimeSpan NotFoundTtl = TimeSpan.FromHours(6);
    private readonly ConcurrentDictionary<string, Entry> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _file;
    private readonly Timer _saveTimer;
    private int _dirty;

    public TimeSpan Ttl { get; set; }
    public int Count => _items.Count;

    public LookupCache(string? file, TimeSpan ttl)
    {
        _file = file;
        Ttl = ttl;
        _saveTimer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
        Load();
    }

    public bool TryGet(string call, out QrzRecord? record)
    {
        record = null;
        if (Ttl <= TimeSpan.Zero || !_items.TryGetValue(call, out var e)) return false;
        var age = DateTime.UtcNow - e.FetchedUtc;
        if (age > (e.Record is null ? NotFoundTtl : Ttl))
        {
            _items.TryRemove(call, out _);
            return false;
        }
        record = e.Record;
        return true;
    }

    public void Put(string call, QrzRecord? record)
    {
        if (Ttl <= TimeSpan.Zero) return;
        _items[call] = new Entry { Record = record, FetchedUtc = DateTime.UtcNow };
        if (Interlocked.Exchange(ref _dirty, 1) == 0)
            _saveTimer.Change(TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
    }

    public void Clear()
    {
        _items.Clear();
        Interlocked.Exchange(ref _dirty, 1);
        Flush();
    }

    private void Load()
    {
        if (_file is null) return;
        var data = JsonFile.Read<Dictionary<string, Entry>>(_file);
        if (data is null) return;
        var now = DateTime.UtcNow;
        foreach (var (k, v) in data)
        {
            if (now - v.FetchedUtc <= (v.Record is null ? NotFoundTtl : Ttl))
                _items[k] = v;
        }
    }

    public void Flush()
    {
        if (_file is null || Interlocked.Exchange(ref _dirty, 0) == 0) return;
        try
        {
            JsonFile.Write(_file, new Dictionary<string, Entry>(_items, StringComparer.OrdinalIgnoreCase));
        }
        catch (IOException)
        {
            Interlocked.Exchange(ref _dirty, 1);
        }
    }

    public void Dispose()
    {
        _saveTimer.Dispose();
        Flush();
    }
}
