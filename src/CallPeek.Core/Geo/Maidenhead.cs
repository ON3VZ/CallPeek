namespace CallPeek.Core.Geo;

/// <summary>Maidenhead locator conversion (2, 4, 6 or 8 characters).</summary>
public static class Maidenhead
{
    public static bool IsValid(string? locator) => TryToPoint(locator, out _);

    /// <summary>Returns the centre of the given square.</summary>
    public static bool TryToPoint(string? locator, out GeoPoint point)
    {
        point = default;
        if (string.IsNullOrWhiteSpace(locator)) return false;
        var l = locator.Trim().ToUpperInvariant();
        if (l.Length is not (2 or 4 or 6 or 8)) return false;

        if (l[0] is < 'A' or > 'R' || l[1] is < 'A' or > 'R') return false;
        double lon = (l[0] - 'A') * 20 - 180;
        double lat = (l[1] - 'A') * 10 - 90;
        double lonSize = 20, latSize = 10;

        if (l.Length >= 4)
        {
            if (!char.IsAsciiDigit(l[2]) || !char.IsAsciiDigit(l[3])) return false;
            lon += (l[2] - '0') * 2;
            lat += l[3] - '0';
            lonSize = 2; latSize = 1;
        }
        if (l.Length >= 6)
        {
            if (l[4] is < 'A' or > 'X' || l[5] is < 'A' or > 'X') return false;
            lon += (l[4] - 'A') * (2.0 / 24);
            lat += (l[5] - 'A') * (1.0 / 24);
            lonSize = 2.0 / 24; latSize = 1.0 / 24;
        }
        if (l.Length == 8)
        {
            if (!char.IsAsciiDigit(l[6]) || !char.IsAsciiDigit(l[7])) return false;
            lon += (l[6] - '0') * (2.0 / 240);
            lat += (l[7] - '0') * (1.0 / 240);
            lonSize = 2.0 / 240; latSize = 1.0 / 240;
        }

        point = new GeoPoint(lat + latSize / 2, lon + lonSize / 2);
        return true;
    }

    /// <summary>6-character locator for a point.</summary>
    public static string FromPoint(GeoPoint p)
    {
        var lon = Math.Clamp(p.Longitude + 180, 0, 359.999999);
        var lat = Math.Clamp(p.Latitude + 90, 0, 179.999999);
        var a = (char)('A' + (int)(lon / 20));
        var b = (char)('A' + (int)(lat / 10));
        var c = (char)('0' + (int)(lon % 20 / 2));
        var d = (char)('0' + (int)(lat % 10));
        var e = (char)('a' + (int)(lon % 2 * 12));
        var f = (char)('a' + (int)(lat % 1 * 24));
        return new string([a, b, c, d, e, f]);
    }

    public static string Format(string locator)
    {
        var l = locator.Trim();
        if (l.Length < 5) return l.ToUpperInvariant();
        return l[..4].ToUpperInvariant() + l[4..6].ToLowerInvariant() + l[6..];
    }
}
