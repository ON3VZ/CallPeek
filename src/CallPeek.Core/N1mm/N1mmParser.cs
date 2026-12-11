using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace CallPeek.Core.N1mm;

/// <summary>
/// Parses N1MM Logger+ UDP packets. Hardened against hostile input:
/// size limit, no DTD, no external entities, and a tolerant fallback for
/// slightly malformed XML (N1MM's own documentation shows a malformed tag).
/// </summary>
public static partial class N1mmParser
{
    /// <summary>N1MM packets are well under 4 KB; anything larger is rejected.</summary>
    public const int MaxPacketBytes = 16 * 1024;

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxPacketBytes * 2,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        IgnoreWhitespace = true,
        CloseInput = true,
    };

    public static bool TryParse(ReadOnlySpan<byte> data, out N1mmPacket packet)
    {
        packet = new N1mmPacket();
        if (data.IsEmpty || data.Length > MaxPacketBytes)
            return false;

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(data);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        // N1MM never sends a DTD; a packet with one is not from N1MM.
        if (text.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) || text.Contains("<!ENTITY", StringComparison.OrdinalIgnoreCase))
            return false;

        var fields = TryReadXml(text, out var root) ?? TryReadLoose(text, out root);
        if (fields is null)
            return false;

        var kind = root.ToLowerInvariant() switch
        {
            "lookupinfo" => N1mmPacketKind.LookupInfo,
            "contactinfo" => N1mmPacketKind.ContactInfo,
            "contactreplace" => N1mmPacketKind.ContactReplace,
            "contactdelete" => N1mmPacketKind.ContactDelete,
            "appinfo" => N1mmPacketKind.AppInfo,
            _ => N1mmPacketKind.Unknown,
        };
        if (kind == N1mmPacketKind.Unknown)
            return false;

        string F(string key) => fields.TryGetValue(key, out var v) ? v.Trim() : "";

        packet = new N1mmPacket
        {
            Kind = kind,
            Call = Callsign.Normalize(F("call")),
            MyCall = Callsign.Normalize(F("mycall")),
            CountryPrefix = F("countryprefix"),
            Continent = F("continent").ToUpperInvariant(),
            Band = F("band"),
            Mode = F("mode"),
            ContestName = F("contestname"),
            StationName = F("stationname"),
            GridSquare = F("gridsquare"),
            Name = F("name"),
            Qth = F("qth"),
            Zone = int.TryParse(F("zone"), out var z) && z > 0 ? z : null,
            ReceivedUtc = DateTime.UtcNow,
        };
        return true;
    }

    /// <summary>Reads the first level of child elements into a case-insensitive dictionary.</summary>
    private static Dictionary<string, string>? TryReadXml(string text, out string root)
    {
        root = "";
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), ReaderSettings);
            var doc = System.Xml.Linq.XDocument.Load(reader);
            if (doc.Root is null)
                return null;
            root = doc.Root.Name.LocalName;
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var el in doc.Root.Elements())
                fields.TryAdd(el.Name.LocalName, el.Value);
            return fields;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>
    /// Fallback for malformed packets: extracts simple &lt;tag&gt;value&lt;/tag&gt; pairs.
    /// Values never contain markup in N1MM packets, so this is safe and bounded.
    /// </summary>
    private static Dictionary<string, string>? TryReadLoose(string text, out string root)
    {
        root = "";
        var rootMatch = RootRegex().Match(text);
        if (!rootMatch.Success)
            return null;
        root = rootMatch.Groups[1].Value;

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in FieldRegex().Matches(text))
        {
            fields.TryAdd(m.Groups[1].Value, System.Net.WebUtility.HtmlDecode(m.Groups[2].Value));
        }
        return fields.Count > 0 ? fields : null;
    }

    [GeneratedRegex(@"<(?!\?)([A-Za-z]+)\s*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex RootRegex();

    [GeneratedRegex(@"<([A-Za-z0-9_]+)>([^<]{0,256})</\1>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex FieldRegex();
}
