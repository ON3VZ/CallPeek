using System.Globalization;
using System.Resources;

namespace CallPeek.Core.Localization;

/// <summary>English by default, Dutch on request. Falls back to English, then to the key.</summary>
public static class Loc
{
    private static readonly ResourceManager Resources =
        new("CallPeek.Core.Localization.Strings", typeof(Loc).Assembly);

    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en");

    public static void SetLanguage(string language) =>
        Culture = CultureInfo.GetCultureInfo(language == "nl" ? "nl" : "en");

    public static string Get(string key) => Resources.GetString(key, Culture) ?? key;

    public static string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);
}
