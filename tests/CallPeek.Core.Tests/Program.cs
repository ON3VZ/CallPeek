using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;
using CallPeek.Core.Geo;
using CallPeek.Core.Localization;
using CallPeek.Core.Lookup;
using CallPeek.Core.N1mm;
using CallPeek.Core.Qrz;
using CallPeek.Core.Stations;
using CallPeek.Core.Storage;

// Minimal test runner without external packages, so it also runs offline.
var failures = 0;
var passed = 0;

async Task Test(string name, Func<Task> body)
{
    try { await body(); passed++; Console.WriteLine($"PASS  {name}"); }
    catch (Exception ex) { failures++; Console.WriteLine($"FAIL  {name}: {ex.Message}"); }
}
Task TestSync(string name, Action body) => Test(name, () => { body(); return Task.CompletedTask; });
void Assert(bool cond, string msg) { if (!cond) throw new Exception(msg); }
void Near(double actual, double expected, double tol, string what) =>
    Assert(Math.Abs(actual - expected) <= tol, $"{what}: expected {expected}±{tol}, got {actual:F3}");

const string LookupXml = """
<?xml version="1.0" encoding="utf-8"?>
<lookupinfo>
<app>N1MM</app>
<contestname>DXCC</contestname>
<contestnr>73</contestnr>
<timestamp>2027-05-01 10:00:00</timestamp>
<mycall>OR80WLD</mycall>
<band>14</band>
<mode>SSB</mode>
<call>w1aw</call>
<countryprefix>K</countryprefix>
<continent>NA</continent>
<gridsquare></gridsquare>
<zone>5</zone>
<StationName>CONTEST-PC</StationName>
</lookupinfo>
""";

// ---------- N1MM parser ----------
await TestSync("Parse lookupinfo", () =>
{
    Assert(N1mmParser.TryParse(Encoding.UTF8.GetBytes(LookupXml), out var p), "parse failed");
    Assert(p.Kind == N1mmPacketKind.LookupInfo, "kind");
    Assert(p.Call == "W1AW", $"call {p.Call}");
    Assert(p.MyCall == "OR80WLD", "mycall");
    Assert(p.CountryPrefix == "K" && p.Continent == "NA" && p.Zone == 5, "prefix/continent/zone");
});

await TestSync("Parse malformed contactinfo (as in N1MM docs)", () =>
{
    var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><contactinfo><mycall>ON3VZ</mycall><call>DL1ABC</call><run1run2>1<run1run2><IsRunQSO>0</IsRunQSO></contactinfo>";
    Assert(N1mmParser.TryParse(Encoding.UTF8.GetBytes(xml), out var p), "parse failed");
    Assert(p.Kind == N1mmPacketKind.ContactInfo && p.Call == "DL1ABC" && p.MyCall == "ON3VZ", "fields");
});

await TestSync("Reject DTD / entity packets", () =>
{
    var xml = "<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY e SYSTEM \"file:///c:/windows/win.ini\">]><lookupinfo><call>&e;</call></lookupinfo>";
    Assert(!N1mmParser.TryParse(Encoding.UTF8.GetBytes(xml), out _), "must reject");
});

await TestSync("Reject oversized, empty and non-N1MM packets", () =>
{
    Assert(!N1mmParser.TryParse(new byte[N1mmParser.MaxPacketBytes + 1], out _), "oversized");
    Assert(!N1mmParser.TryParse(ReadOnlySpan<byte>.Empty, out _), "empty");
    Assert(!N1mmParser.TryParse(Encoding.UTF8.GetBytes("<RadioInfo><Freq>1400000</Freq></RadioInfo>"), out _), "radioinfo ignored");
    Assert(!N1mmParser.TryParse(new byte[] { 0xff, 0xfe, 0x00 }, out _), "binary");
});

await TestSync("Callsign helpers", () =>
{
    Assert(Callsign.Normalize(" on3vz/p ") == "ON3VZ/P", "normalize");
    Assert(Callsign.BaseCall("PA/ON3VZ/P") == "ON3VZ", "base with prefix");
    Assert(Callsign.BaseCall("OR80WLD") == "OR80WLD", "plain");
    Assert(Callsign.LooksValid("W1AW") && !Callsign.LooksValid("CQ") && !Callsign.LooksValid("12"), "validity");
});

// ---------- Geo ----------
await TestSync("Maidenhead JO21ee centre", () =>
{
    Assert(Maidenhead.TryToPoint("jo21ee", out var p), "parse");
    Near(p.Latitude, 51.1875, 0.0001, "lat");
    Near(p.Longitude, 4.375, 0.0001, "lon");
    Assert(Maidenhead.FromPoint(p) == "JO21ee", $"roundtrip {Maidenhead.FromPoint(p)}");
    Assert(!Maidenhead.IsValid("ZZ99") && !Maidenhead.IsValid("JO2") && Maidenhead.IsValid("JO20"), "validation");
    Assert(Maidenhead.Format("jo20EE") == "JO20ee", "format");
});

await TestSync("Great circle Antwerp to New York", () =>
{
    var path = GreatCircle.Compute(new GeoPoint(51.22, 4.40), new GeoPoint(40.71, -74.01));
    Near(path.DistanceKm, 5880, 40, "distance");
    Near(path.BearingShortPath, 289, 3, "short path");
    Near(path.BearingLongPath, (path.BearingShortPath + 180) % 360, 0.001, "long path");
    Near(path.DistanceKm + path.DistanceLongPathKm, 40030, 20, "circumference");
});

await TestSync("Remote clock via country time zone", () =>
{
    var winter = new DateTime(2026, 12, 11, 23, 39, 0, DateTimeKind.Utc);
    var be = RemoteClock.For(new QrzRecord { TimeZone = "nonsense" }, new GeoPoint(51.1, 4.2), winter, "be");
    Assert(be is { IsApproximate: false } && be.Value.LocalTime.Hour == 0 && be.Value.LocalTime.Minute == 39, $"BE winter {be?.LocalTime}");
    var summer = new DateTime(2027, 5, 1, 12, 0, 0, DateTimeKind.Utc);
    Assert(RemoteClock.For(null, new GeoPoint(51.1, 4.2), summer, "be")?.LocalTime.Hour == 14, "BE summer CEST");
    Assert(RemoteClock.For(null, new GeoPoint(34.05, -118.25), summer, "us")?.LocalTime.Hour == 5, "LA");
    Assert(RemoteClock.For(null, new GeoPoint(21.3, -157.8), summer, "us")?.LocalTime.Hour == 2, "Honolulu");
    Assert(RemoteClock.For(null, new GeoPoint(55.75, 37.6), summer, "ru")?.LocalTime.Hour == 15, "Moscow");
    Assert(CountryTimeZones.ZoneFor("us", null) is null, "multi-zone needs position");
});

await TestSync("Remote clock via time zone id and fallbacks", () =>
{
    var utc = new DateTime(2027, 5, 1, 12, 0, 0, DateTimeKind.Utc);
    var ny = RemoteClock.For(new QrzRecord { TimeZone = "America/New_York" }, null, utc);
    Assert(ny is { IsApproximate: false } && ny.Value.LocalTime.Hour == 8, $"NY EDT, got {ny?.LocalTime}");
    var off = RemoteClock.For(new QrzRecord { GmtOffset = -5, ObservesDst = true }, new GeoPoint(41, -72), utc);
    Assert(off is not null && off.Value.LocalTime.Hour == 8, "offset+dst");
    var solar = RemoteClock.For(null, new GeoPoint(35, 139.7), utc);
    Assert(solar is { IsApproximate: true } && solar.Value.LocalTime.Hour == 21, "solar estimate");
});

// ---------- QRZ XML ----------
const string QrzXml = """
<?xml version="1.0" encoding="utf-8" ?>
<QRZDatabase version="1.34" xmlns="http://xmldata.qrz.com">
  <Callsign>
    <call>W1AW</call><fname>Hiram</fname><name>Maxim</name><addr2>Newington</addr2><state>CT</state>
    <country>United States</country><lat>41.714775</lat><lon>-72.727260</lon><grid>FN31pr</grid>
    <cqzone>5</cqzone><ituzone>8</ituzone><dxcc>291</dxcc><lotw>1</lotw><eqsl>0</eqsl><mqsl>1</mqsl>
    <TimeZone>America/New_York</TimeZone><GMTOffset>-5</GMTOffset><DST>Y</DST>
  </Callsign>
  <Session><Key>abc123</Key><Count>12</Count><SubExp>Wed Jan 13 13:59:00 2028</SubExp><GMTime>Fri Dec 11 22:00:00 2026</GMTime></Session>
</QRZDatabase>
""";

await TestSync("Parse QRZ callsign record", () =>
{
    var doc = XDocument.Parse(QrzXml);
    var r = QrzClient.ParseCallsign(doc)!;
    Assert(r.Call == "W1AW" && r.CallName == "Hiram" && r.City == "Newington", "name/city");
    Assert(r.Grid == "FN31pr" && r.CqZone == 5 && r.ItuZone == 8, "grid/zones");
    Assert(r.Lotw == true && r.Eqsl == false && r.PaperQsl == true, "qsl flags");
    Near(r.Latitude!.Value, 41.714775, 1e-6, "lat");
    var s = QrzClient.ParseSession(doc);
    Assert(s.Key == "abc123" && s.Count == 12 && s.SubExp!.Contains("2028"), "session");
});

await TestSync("Parse QRZ not found + non-subscriber", () =>
{
    var doc = XDocument.Parse("""<QRZDatabase xmlns="http://xmldata.qrz.com"><Session><Key>k</Key><Error>Not found: XX9XX</Error><SubExp>non-subscriber</SubExp></Session></QRZDatabase>""");
    Assert(QrzClient.ParseCallsign(doc) is null, "no record");
    Assert(QrzClient.ParseSession(doc).Error!.StartsWith("Not found"), "error");
});

await Test("QRZ XML with DTD is refused", async () =>
{
    var evil = "<?xml version=\"1.0\"?><!DOCTYPE q [<!ENTITY x \"y\">]><QRZDatabase/>";
    try
    {
        await QrzClient.LoadSafeAsync(new MemoryStream(Encoding.UTF8.GetBytes(evil)), CancellationToken.None);
        throw new Exception("should have thrown");
    }
    catch (System.Xml.XmlException) { }
});

// ---------- Stations, cache, localization ----------
var tmp = Path.Combine(Path.GetTempPath(), "callpeek-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tmp);

await TestSync("Station profiles: exact, base call, persistence", () =>
{
    var file = Path.Combine(tmp, "profiles.json");
    var store = new StationProfileStore(file);
    store.Upsert(new StationProfile { Call = "on3vz", Locator = "jo21ee", Label = "Home" });
    Assert(store.Find("ON3VZ")?.Locator == "JO21ee", "exact");
    Assert(store.Find("ON3VZ/P")?.Call == "ON3VZ", "base call");
    Assert(store.Find("OR80WLD") is null, "unknown");
    Assert(new StationProfileStore(file).Find("ON3VZ") is not null, "persisted");
    try { store.Upsert(new StationProfile { Call = "X1X", Locator = "nonsense" }); throw new Exception("no validation"); }
    catch (ArgumentException) { }
});

await TestSync("Cache: hit, expiry, persistence", () =>
{
    var file = Path.Combine(tmp, "cache.json");
    using (var c = new LookupCache(file, TimeSpan.FromDays(7)))
    {
        c.Put("W1AW", new QrzRecord { Call = "W1AW", FirstName = "Hiram" });
        c.Put("XX9XX", null);
        Assert(c.TryGet("w1aw", out var r) && r!.FirstName == "Hiram", "hit");
        Assert(c.TryGet("XX9XX", out var nf) && nf is null, "not-found cached");
    }
    using var reloaded = new LookupCache(file, TimeSpan.FromDays(7));
    Assert(reloaded.TryGet("W1AW", out _), "persisted");
    reloaded.Ttl = TimeSpan.Zero;
    Assert(!reloaded.TryGet("W1AW", out _), "disabled cache");
});

await TestSync("Localization EN and NL", () =>
{
    Loc.SetLanguage("en");
    Assert(Loc.Get("Distance") == "Distance", "en");
    Loc.SetLanguage("nl");
    Assert(Loc.Get("Distance") == "Afstand", "nl");
    Assert(Loc.Format("HelpText", 12062).Contains("127.0.0.1:12062"), "format");
    Loc.SetLanguage("en");
});

await TestSync("Countries and flags", () =>
{
    Assert(Countries.Resolve("Belgium")?.FlagCode == "be", "be");
    Assert(Countries.Resolve("United States")?.FlagCode == "us", "us");
    Assert(Countries.Resolve("England")?.FlagCode == "gb-eng", "england");
    Assert(Countries.Resolve("Sardinia")?.FlagCode == "it", "sardinia");
    Assert(Countries.Resolve("Canary Islands")?.FlagCode == "ic", "canary");
    Assert(Countries.Resolve("Germany")?.FlagCode == "de", "germany via ISO name");
    Assert(Countries.Resolve("Japan")?.FlagCode == "jp", "japan via ISO name");
    var fromPrefix = Countries.Resolve("", "DL");
    Assert(fromPrefix?.Name == "Germany" && fromPrefix.FlagCode == "de", "prefix fallback");
    var unknown = Countries.Resolve("Atlantis");
    Assert(unknown?.Name == "Atlantis" && unknown.FlagCode is null, "unknown keeps name, no flag");
    Assert(Countries.Resolve("", "") is null, "nothing");
});

// ---------- Lookup service ----------
await Test("Lookup flow: N1MM data first, then QRZ, with geometry", async () =>
{
    var profiles = new StationProfileStore(null);
    profiles.Upsert(new StationProfile { Call = "ON3VZ", Locator = "JO21ee" });
    var qrz = new FakeQrz(TimeSpan.FromMilliseconds(50));
    using var cache = new LookupCache(null, TimeSpan.FromDays(7));
    var svc = new LookupService(qrz, cache, profiles, () => new DateTime(2027, 5, 1, 12, 0, 0, DateTimeKind.Utc));
    var results = new List<LookupResult>();
    var done = new TaskCompletionSource();
    svc.ResultChanged += r => { lock (results) results.Add(r); if (r.Stage == LookupStage.Live) done.TrySetResult(); };

    N1mmParser.TryParse(Encoding.UTF8.GetBytes(LookupXml.Replace("OR80WLD", "ON3VZ")), out var p);
    svc.HandlePacket(p);
    await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
    Assert(results[0].Stage == LookupStage.N1mmOnly && results[0].CountryInfo?.FlagCode == "us", "first result from N1MM");
    var live = results.Last();
    Assert(live.Record?.CallName == "Hiram" && live.Path is not null, "live with path");
    Near(live.Path!.Value.BearingShortPath, 290, 4, "beam W1AW");
    Assert(live.RemoteTime?.LocalTime.Hour == 8, "local time");

    // Second time: from cache, no extra QRZ call.
    var cachedDone = new TaskCompletionSource();
    svc.ResultChanged += r => { if (r.Stage == LookupStage.Cached) cachedDone.TrySetResult(); };
    svc.HandlePacket(p);
    await cachedDone.Task.WaitAsync(TimeSpan.FromSeconds(1));
    Assert(qrz.Calls == 1, $"qrz calls {qrz.Calls}");
});

await Test("Newer call cancels older lookup; unknown station asked once", async () =>
{
    var profiles = new StationProfileStore(null);
    var qrz = new FakeQrz(TimeSpan.FromMilliseconds(300));
    using var cache = new LookupCache(null, TimeSpan.FromDays(7));
    var svc = new LookupService(qrz, cache, profiles, () => DateTime.UtcNow);
    var asked = new List<string>();
    svc.UnknownStation += c => asked.Add(c);
    var finals = new List<string>();
    var done = new TaskCompletionSource();
    svc.ResultChanged += r => { if (r.Stage is LookupStage.Live or LookupStage.NotFound) { lock (finals) finals.Add(r.Call); if (r.Call == "DL1ABC") done.TrySetResult(); } };

    svc.HandlePacket(new N1mmPacket { Kind = N1mmPacketKind.LookupInfo, Call = "W1AW", MyCall = "OR80WLD" });
    svc.HandlePacket(new N1mmPacket { Kind = N1mmPacketKind.LookupInfo, Call = "DL1ABC", MyCall = "OR80WLD" });
    await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
    await Task.Delay(400);
    Assert(finals.SequenceEqual(["DL1ABC"]), $"finals: {string.Join(",", finals)}");
    Assert(asked.SequenceEqual(["OR80WLD"]), $"asked: {string.Join(",", asked)}");
    Assert(svc.Last?.Path is null, "no path without profile");

    profiles.Upsert(new StationProfile { Call = "OR80WLD", Locator = "JO21ee" });
    svc.RefreshGeometry();
    Assert(svc.Last?.Path is not null, "path after profile added");

    svc.HandlePacket(new N1mmPacket { Kind = N1mmPacketKind.ContactInfo, Call = "DL1ABC", MyCall = "OR80WLD" });
    Assert(svc.Last?.IsLogged == true, "logged");
});

// ---------- UDP end to end ----------
await Test("UDP listener receives an N1MM packet on loopback", async () =>
{
    var port = GetFreeUdpPort();
    await using var listener = new N1mmUdpListener(port);
    var got = new TaskCompletionSource<N1mmPacket>();
    listener.PacketReceived += p => got.TrySetResult(p);
    listener.Start();

    // A second listener on the same port must FAIL (exclusive port), never silently steal packets.
    await using var second = new N1mmUdpListener(port);
    try { second.Start(); throw new Exception("second bind should fail"); }
    catch (SocketException) { }

    using var sender = new UdpClient();
    var bytes = Encoding.UTF8.GetBytes(LookupXml);
    await sender.SendAsync(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, port));
    var packet = await got.Task.WaitAsync(TimeSpan.FromSeconds(3));
    Assert(packet.Call == "W1AW", "call");
    Assert(listener.LastPacketUtc is not null, "timestamp");
    Assert(listener.DatagramCount == 1 && listener.ValidCount == 1, "counters");
    Assert(listener.RecentDatagrams[0].Kind.StartsWith("LookupInfo"), "log");

    // Self-test packet used by the diagnostics window.
    var got2 = new TaskCompletionSource<N1mmPacket>();
    listener.PacketReceived += p => { if (p.Call == "W1AW") got2.TrySetResult(p); };
    await listener.SendTestPacketAsync();
    await got2.Task.WaitAsync(TimeSpan.FromSeconds(3));
});

try { Directory.Delete(tmp, true); } catch { }
Console.WriteLine($"\n{passed} passed, {failures} failed");
return failures == 0 ? 0 : 1;

static int GetFreeUdpPort()
{
    using var s = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
    return ((IPEndPoint)s.Client.LocalEndPoint!).Port;
}

sealed class FakeQrz(TimeSpan delay) : LookupService.IQrzLookup
{
    private int _calls;
    public int Calls => _calls;
    public bool HasCredentials => true;
    public async Task<QrzRecord?> LookupAsync(string call, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        await Task.Delay(delay, ct);
        return call switch
        {
            "W1AW" => new QrzRecord { Call = "W1AW", FirstName = "Hiram", Latitude = 41.714775, Longitude = -72.72726, TimeZone = "America/New_York", Country = "United States" },
            "DL1ABC" => new QrzRecord { Call = "DL1ABC", FirstName = "Hans", Grid = "JO62qm", Country = "Germany" },
            _ => null,
        };
    }
}
