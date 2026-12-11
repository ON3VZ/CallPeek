using CallPeek.Core.Qrz;

namespace CallPeek.Core.Geo;

public readonly record struct RemoteTime(DateTime LocalTime, double UtcOffsetHours, bool IsApproximate);

/// <summary>Works out the local time at the other station.</summary>
public static class RemoteClock
{
    public static RemoteTime? For(QrzRecord? record, GeoPoint? point, DateTime utcNow, string? flagCode = null)
    {
        // 1. IANA / Windows time zone id from QRZ, if the OS knows it (exact, handles DST).
        if (record is not null && !string.IsNullOrWhiteSpace(record.TimeZone))
        {
            if (TryFindZone(record.TimeZone, out var tz))
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
                return new RemoteTime(local, tz.GetUtcOffset(utcNow).TotalHours, false);
            }
        }

        // 2. Time zone of the country (exact incl. DST; longitude picks the zone in large countries).
        if (CountryTimeZones.ZoneFor(flagCode, point) is { } zoneId && TryFindZone(zoneId, out var ctz))
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), ctz);
            return new RemoteTime(local, ctz.GetUtcOffset(utcNow).TotalHours, false);
        }

        // 3. GMT offset from QRZ, plus one hour in summer if the region observes DST.
        if (record?.GmtOffset is { } offset && Math.Abs(offset) <= 14)
        {
            var dst = record.ObservesDst == true && IsSummer(utcNow, point?.Latitude ?? 45) ? 1 : 0;
            var total = offset + dst;
            return new RemoteTime(utcNow.AddHours(total), total, record.ObservesDst == true);
        }

        // 4. Solar estimate from longitude (clearly marked as approximate).
        if (point is { IsValid: true } p)
        {
            var est = Math.Round(p.Longitude / 15.0);
            return new RemoteTime(utcNow.AddHours(est), est, true);
        }
        return null;
    }

    private static bool TryFindZone(string id, out TimeZoneInfo tz)
    {
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            tz = TimeZoneInfo.Utc;
            return false;
        }
    }

    /// <summary>Rough DST season: April to October north, October to March south.</summary>
    private static bool IsSummer(DateTime utc, double latitude)
    {
        var north = utc.Month is >= 4 and <= 10;
        return latitude >= 0 ? north : !north;
    }
}
