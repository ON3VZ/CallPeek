using System.Globalization;
using System.Net.Http.Headers;
using System.Xml;
using System.Xml.Linq;

namespace CallPeek.Core.Qrz;

/// <summary>
/// QRZ.com XML API client. HTTPS only. Credentials are held only for the
/// lifetime of the client and are sent in a POST body, never in a URL.
/// The session key is reused until QRZ reports it expired.
/// </summary>
public sealed class QrzClient : IDisposable
{
    public static readonly Uri Endpoint = new("https://xmldata.qrz.com/xml/current/");

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly string _agent;
    private readonly SemaphoreSlim _loginLock = new(1, 1);
    private string _username = "";
    private string _password = "";
    private string? _sessionKey;

    public QrzAccountStatus? Account { get; private set; }

    public QrzClient(string agent, HttpClient? http = null)
    {
        _agent = agent;
        if (http is null)
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                ConnectTimeout = TimeSpan.FromSeconds(5),
                AutomaticDecompression = System.Net.DecompressionMethods.All,
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
            _ownsHttp = true;
        }
        else
        {
            _http = http;
        }
        _http.DefaultRequestHeaders.UserAgent.Clear();
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CallPeek", AgentVersion(agent)));
    }

    private static string AgentVersion(string agent)
    {
        var parts = agent.Split(' ', 2);
        return parts.Length == 2 && Version.TryParse(parts[1].TrimStart('v'), out _) ? parts[1].TrimStart('v') : "1.0";
    }

    public void SetCredentials(string username, string password)
    {
        _username = username.Trim();
        _password = password;
        _sessionKey = null;
        Account = null;
    }

    public bool HasCredentials => _username.Length > 0 && _password.Length > 0;

    /// <summary>Logs in and returns subscription status. Throws <see cref="QrzException"/>.</summary>
    public async Task<QrzAccountStatus> LoginAsync(CancellationToken ct = default)
    {
        await _loginLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await LoginCoreAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _loginLock.Release();
        }
    }

    private async Task<QrzAccountStatus> LoginCoreAsync(CancellationToken ct)
    {
        if (!HasCredentials)
            throw new QrzException(QrzErrorKind.BadCredentials, "No QRZ username or password set.");

        var doc = await PostAsync(new Dictionary<string, string>
        {
            ["username"] = _username,
            ["password"] = _password,
            ["agent"] = _agent,
        }, ct).ConfigureAwait(false);

        var session = ParseSession(doc);
        if (string.IsNullOrEmpty(session.Key))
        {
            var err = session.Error ?? "Login failed.";
            throw new QrzException(
                err.Contains("password", StringComparison.OrdinalIgnoreCase) || err.Contains("username", StringComparison.OrdinalIgnoreCase)
                    ? QrzErrorKind.BadCredentials : QrzErrorKind.Other, err);
        }

        _sessionKey = session.Key;
        Account = new QrzAccountStatus(
            HasXmlSubscription: !string.IsNullOrEmpty(session.SubExp) && !session.SubExp.Contains("non-subscriber", StringComparison.OrdinalIgnoreCase),
            SubscriptionExpires: session.SubExp ?? "",
            LookupsToday: session.Count);
        return Account;
    }

    /// <summary>Looks up a callsign. Returns null when QRZ has no record. Throws <see cref="QrzException"/> on other errors.</summary>
    public async Task<QrzRecord?> LookupAsync(string call, CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var key = _sessionKey;
            if (key is null)
            {
                await LoginAsync(ct).ConfigureAwait(false);
                key = _sessionKey!;
            }

            var doc = await PostAsync(new Dictionary<string, string>
            {
                ["s"] = key,
                ["callsign"] = call,
            }, ct).ConfigureAwait(false);

            var session = ParseSession(doc);
            var record = ParseCallsign(doc);
            if (record is not null)
            {
                if (Account is not null && session.Count > 0)
                    Account = Account with { LookupsToday = session.Count };
                return record;
            }

            var err = session.Error ?? "";
            if (err.StartsWith("Not found", StringComparison.OrdinalIgnoreCase))
                return null;

            if (err.Contains("Session Timeout", StringComparison.OrdinalIgnoreCase) ||
                err.Contains("Invalid session key", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrEmpty(session.Key))
            {
                _sessionKey = null;
                continue;
            }

            throw new QrzException(QrzErrorKind.Other, string.IsNullOrEmpty(err) ? "Unexpected QRZ response." : err);
        }
        throw new QrzException(QrzErrorKind.SessionExpired, "QRZ session could not be renewed.");
    }

    private async Task<XDocument> PostAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        try
        {
            using var content = new FormUrlEncodedContent(form);
            var response = await _http.PostAsync(Endpoint, content, ct).ConfigureAwait(false);
            if (response.StatusCode is System.Net.HttpStatusCode.MethodNotAllowed or System.Net.HttpStatusCode.NotFound)
            {
                // Fallback for servers that only accept GET. Still HTTPS, so the query is encrypted in transit.
                response.Dispose();
                var query = await new FormUrlEncodedContent(form).ReadAsStringAsync(ct).ConfigureAwait(false);
                response = await _http.GetAsync(new Uri(Endpoint, "?" + query), ct).ConfigureAwait(false);
            }
            using var _ = response;
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            return await LoadSafeAsync(stream, ct).ConfigureAwait(false);
        }
        catch (QrzException) { throw; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            throw new QrzException(QrzErrorKind.Network, "Could not reach QRZ.com.", ex);
        }
        catch (XmlException ex)
        {
            throw new QrzException(QrzErrorKind.Other, "QRZ.com returned an invalid response.", ex);
        }
    }

    internal static async Task<XDocument> LoadSafeAsync(Stream stream, CancellationToken ct)
    {
        var settings = new XmlReaderSettings
        {
            Async = true,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 256 * 1024,
        };
        using var reader = XmlReader.Create(stream, settings);
        return await XDocument.LoadAsync(reader, LoadOptions.None, ct).ConfigureAwait(false);
    }

    internal sealed record SessionInfo(string? Key, int Count, string? SubExp, string? Error, string? Message);

    internal static SessionInfo ParseSession(XDocument doc)
    {
        var s = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Session");
        if (s is null) return new SessionInfo(null, 0, null, "Unexpected QRZ response.", null);
        string? V(string n) => s.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value;
        return new SessionInfo(V("Key"), int.TryParse(V("Count"), out var c) ? c : 0, V("SubExp"), V("Error"), V("Message"));
    }

    internal static QrzRecord? ParseCallsign(XDocument doc)
    {
        var c = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Callsign");
        if (c is null) return null;
        var f = c.Elements().GroupBy(e => e.Name.LocalName, StringComparer.OrdinalIgnoreCase)
                 .ToDictionary(g => g.Key, g => g.First().Value.Trim(), StringComparer.OrdinalIgnoreCase);
        string S(string n) => f.TryGetValue(n, out var v) ? v : "";
        double? D(string n) => double.TryParse(S(n), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
        int? I(string n) => int.TryParse(S(n), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i > 0 ? i : null;
        bool? B(string n) => S(n).ToUpperInvariant() switch { "1" or "Y" => true, "0" or "N" => false, _ => null };

        var call = S("call");
        if (string.IsNullOrEmpty(call)) return null;
        return new QrzRecord
        {
            Call = call.ToUpperInvariant(),
            FirstName = S("fname"),
            LastName = S("name"),
            Nickname = S("nickname"),
            NameFormatted = S("name_fmt"),
            City = S("addr2"),
            State = S("state"),
            County = S("county"),
            Country = !string.IsNullOrEmpty(S("country")) ? S("country") : S("land"),
            Grid = S("grid"),
            Latitude = D("lat"),
            Longitude = D("lon"),
            CqZone = I("cqzone"),
            ItuZone = I("ituzone"),
            Dxcc = I("dxcc"),
            QslManager = S("qslmgr"),
            Lotw = B("lotw"),
            Eqsl = B("eqsl"),
            PaperQsl = B("mqsl"),
            TimeZone = S("TimeZone"),
            GmtOffset = D("GMTOffset"),
            ObservesDst = B("DST"),
            LicenseClass = S("class"),
            ImageUrl = S("image"),
        };
    }

    public void Dispose()
    {
        _password = "";
        _sessionKey = null;
        if (_ownsHttp) _http.Dispose();
        _loginLock.Dispose();
    }
}
