namespace CallPeek.Core.N1mm;

public static class Callsign
{
    /// <summary>Uppercase, trimmed, only A-Z 0-9 and '/'. Max 20 chars.</summary>
    public static string Normalize(string? call)
    {
        if (string.IsNullOrWhiteSpace(call))
            return "";
        Span<char> buf = stackalloc char[20];
        var n = 0;
        foreach (var c in call.Trim().ToUpperInvariant())
        {
            if ((c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9') || c == '/')
            {
                if (n == buf.Length) break;
                buf[n++] = c;
            }
        }
        return new string(buf[..n]);
    }

    /// <summary>
    /// The part to look up at QRZ: for "PA/ON3VZ/P" or "ON3VZ/P" this is "ON3VZ".
    /// Picks the longest segment that contains both a letter and a digit.
    /// </summary>
    public static string BaseCall(string call)
    {
        call = Normalize(call);
        if (!call.Contains('/'))
            return call;
        var best = "";
        foreach (var part in call.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var hasDigit = part.Any(char.IsDigit);
            var hasLetter = part.Any(char.IsLetter);
            if (hasDigit && hasLetter && part.Length > best.Length)
                best = part;
        }
        return best.Length > 0 ? best : call.Replace("/", "");
    }

    public static bool LooksValid(string call)
    {
        call = Normalize(call);
        return call.Length is >= 3 and <= 20 && call.Any(char.IsDigit) && call.Any(char.IsLetter);
    }
}
