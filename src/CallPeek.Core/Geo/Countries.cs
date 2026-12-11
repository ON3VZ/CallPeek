using System.Globalization;

namespace CallPeek.Core.Geo;

/// <summary>Country of a station: display name and the code of its flag image (null when unknown).</summary>
public sealed record CountryInfo(string Name, string? FlagCode);

/// <summary>
/// Resolves QRZ country names (incl. DXCC entities such as "England" or "Sardinia")
/// and N1MM country prefixes ("K", "DL", "ON") to a flag. Never guesses: no match means no flag.
/// </summary>
public static class Countries
{
    // DXCC entities and name variants that do not match an ISO country name.
    private static readonly Dictionary<string, string> NameOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["United States"] = "us", ["USA"] = "us", ["Alaska"] = "us", ["Hawaii"] = "us",
        ["England"] = "gb-eng", ["Scotland"] = "gb-sct", ["Wales"] = "gb-wls", ["Northern Ireland"] = "gb-nir",
        ["United Kingdom"] = "gb", ["Great Britain"] = "gb", ["Shetland Islands"] = "gb-sct",
        ["Isle of Man"] = "im", ["Guernsey"] = "gg", ["Jersey"] = "je",
        ["Federal Republic of Germany"] = "de", ["Fed. Rep. of Germany"] = "de",
        ["Sardinia"] = "it", ["Sicily"] = "it", ["African Italy"] = "it",
        ["Balearic Islands"] = "es", ["Ceuta & Melilla"] = "es", ["Ceuta and Melilla"] = "es",
        ["Canary Islands"] = "ic",
        ["Corsica"] = "fr", ["Crete"] = "gr", ["Dodecanese"] = "gr", ["Mount Athos"] = "gr",
        ["Madeira Islands"] = "pt", ["Madeira"] = "pt", ["Azores"] = "pt",
        ["Svalbard"] = "sj", ["Jan Mayen"] = "sj", ["Bear Island"] = "sj",
        ["European Russia"] = "ru", ["Asiatic Russia"] = "ru", ["Kaliningrad"] = "ru", ["Russian Federation"] = "ru", ["Russia"] = "ru",
        ["European Turkey"] = "tr", ["Asiatic Turkey"] = "tr", ["Turkey"] = "tr", ["Türkiye"] = "tr",
        ["Czech Republic"] = "cz", ["Czechia"] = "cz", ["Slovak Republic"] = "sk", ["Slovakia"] = "sk",
        ["Republic of Korea"] = "kr", ["South Korea"] = "kr", ["Korea"] = "kr", ["DPR of Korea"] = "kp",
        ["Bosnia-Herzegovina"] = "ba", ["Bosnia and Herzegovina"] = "ba",
        ["North Macedonia"] = "mk", ["Macedonia"] = "mk",
        ["Vatican City"] = "va", ["Vatican"] = "va", ["United Nations HQ"] = "un",
        ["Moldova"] = "md", ["Belarus"] = "by", ["Ukraine"] = "ua", ["Kosovo"] = "xk", ["Republic of Kosovo"] = "xk",
        ["Netherlands"] = "nl", ["The Netherlands"] = "nl", ["Holland"] = "nl",
        ["Belgium"] = "be", ["Luxembourg"] = "lu", ["Ireland"] = "ie", ["Republic of Ireland"] = "ie",
        ["Puerto Rico"] = "pr", ["US Virgin Islands"] = "vi", ["Virgin Islands"] = "vi", ["British Virgin Islands"] = "vg",
        ["Guam"] = "gu", ["American Samoa"] = "as", ["Northern Mariana Islands"] = "mp",
        ["Antarctica"] = "aq", ["Taiwan"] = "tw", ["Hong Kong"] = "hk", ["Macao"] = "mo", ["Macau"] = "mo",
        ["People's Republic of China"] = "cn", ["China"] = "cn",
        ["Iran"] = "ir", ["Syria"] = "sy", ["Laos"] = "la", ["Vietnam"] = "vn", ["Viet Nam"] = "vn",
        ["Tanzania"] = "tz", ["Bolivia"] = "bo", ["Venezuela"] = "ve", ["Brunei Darussalam"] = "bn", ["Brunei"] = "bn",
        ["Ivory Coast"] = "ci", ["Cote d'Ivoire"] = "ci", ["Cape Verde"] = "cv", ["Eswatini"] = "sz", ["Swaziland"] = "sz",
        ["Dem. Rep. of the Congo"] = "cd", ["Democratic Republic of the Congo"] = "cd", ["Republic of the Congo"] = "cg", ["Congo"] = "cg",
        ["Faroe Islands"] = "fo", ["Greenland"] = "gl", ["Aland Islands"] = "ax", ["Market Reef"] = "ax",
        ["Gibraltar"] = "gi", ["Malta"] = "mt", ["Cyprus"] = "cy", ["Monaco"] = "mc", ["San Marino"] = "sm",
        ["Liechtenstein"] = "li", ["Andorra"] = "ad", ["Iceland"] = "is",
    };

    // Primary prefixes as N1MM reports them in <countryprefix> (cty.dat style).
    private static readonly Dictionary<string, (string Name, string Flag)> Prefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["K"] = ("United States", "us"), ["KL"] = ("Alaska", "us"), ["KH6"] = ("Hawaii", "us"), ["KP4"] = ("Puerto Rico", "pr"),
        ["VE"] = ("Canada", "ca"), ["XE"] = ("Mexico", "mx"),
        ["G"] = ("England", "gb-eng"), ["GM"] = ("Scotland", "gb-sct"), ["GW"] = ("Wales", "gb-wls"), ["GI"] = ("Northern Ireland", "gb-nir"),
        ["GD"] = ("Isle of Man", "im"), ["GU"] = ("Guernsey", "gg"), ["GJ"] = ("Jersey", "je"), ["EI"] = ("Ireland", "ie"),
        ["ON"] = ("Belgium", "be"), ["PA"] = ("Netherlands", "nl"), ["LX"] = ("Luxembourg", "lu"),
        ["DL"] = ("Germany", "de"), ["F"] = ("France", "fr"), ["TK"] = ("Corsica", "fr"), ["HB"] = ("Switzerland", "ch"),
        ["HB0"] = ("Liechtenstein", "li"), ["OE"] = ("Austria", "at"),
        ["I"] = ("Italy", "it"), ["IS"] = ("Sardinia", "it"), ["9H"] = ("Malta", "mt"), ["T7"] = ("San Marino", "sm"), ["HV"] = ("Vatican", "va"),
        ["EA"] = ("Spain", "es"), ["EA6"] = ("Balearic Islands", "es"), ["EA8"] = ("Canary Islands", "ic"), ["EA9"] = ("Ceuta and Melilla", "es"),
        ["CT"] = ("Portugal", "pt"), ["CT3"] = ("Madeira", "pt"), ["CU"] = ("Azores", "pt"), ["C3"] = ("Andorra", "ad"), ["3A"] = ("Monaco", "mc"),
        ["ZB"] = ("Gibraltar", "gi"),
        ["OZ"] = ("Denmark", "dk"), ["OY"] = ("Faroe Islands", "fo"), ["OX"] = ("Greenland", "gl"),
        ["SM"] = ("Sweden", "se"), ["LA"] = ("Norway", "no"), ["JW"] = ("Svalbard", "sj"), ["OH"] = ("Finland", "fi"), ["OH0"] = ("Aland Islands", "ax"),
        ["TF"] = ("Iceland", "is"),
        ["SP"] = ("Poland", "pl"), ["OK"] = ("Czech Republic", "cz"), ["OM"] = ("Slovakia", "sk"), ["HA"] = ("Hungary", "hu"),
        ["YO"] = ("Romania", "ro"), ["LZ"] = ("Bulgaria", "bg"), ["SV"] = ("Greece", "gr"), ["SV9"] = ("Crete", "gr"), ["SV5"] = ("Dodecanese", "gr"),
        ["S5"] = ("Slovenia", "si"), ["9A"] = ("Croatia", "hr"), ["E7"] = ("Bosnia and Herzegovina", "ba"), ["YU"] = ("Serbia", "rs"),
        ["4O"] = ("Montenegro", "me"), ["Z3"] = ("North Macedonia", "mk"), ["ZA"] = ("Albania", "al"), ["Z6"] = ("Kosovo", "xk"),
        ["5B"] = ("Cyprus", "cy"), ["TA"] = ("Turkey", "tr"), ["TA1"] = ("European Turkey", "tr"),
        ["UA"] = ("European Russia", "ru"), ["UA2"] = ("Kaliningrad", "ru"), ["UA9"] = ("Asiatic Russia", "ru"),
        ["UR"] = ("Ukraine", "ua"), ["EU"] = ("Belarus", "by"), ["ER"] = ("Moldova", "md"),
        ["ES"] = ("Estonia", "ee"), ["YL"] = ("Latvia", "lv"), ["LY"] = ("Lithuania", "lt"),
        ["4L"] = ("Georgia", "ge"), ["EK"] = ("Armenia", "am"), ["4J"] = ("Azerbaijan", "az"), ["UN"] = ("Kazakhstan", "kz"),
        ["4X"] = ("Israel", "il"), ["SU"] = ("Egypt", "eg"), ["CN"] = ("Morocco", "ma"), ["7X"] = ("Algeria", "dz"), ["3V"] = ("Tunisia", "tn"),
        ["ZS"] = ("South Africa", "za"), ["5Z"] = ("Kenya", "ke"), ["A4"] = ("Oman", "om"), ["A6"] = ("United Arab Emirates", "ae"),
        ["HZ"] = ("Saudi Arabia", "sa"), ["A7"] = ("Qatar", "qa"), ["9K"] = ("Kuwait", "kw"), ["EP"] = ("Iran", "ir"),
        ["JA"] = ("Japan", "jp"), ["BY"] = ("China", "cn"), ["BV"] = ("Taiwan", "tw"), ["VR"] = ("Hong Kong", "hk"),
        ["HL"] = ("South Korea", "kr"), ["VU"] = ("India", "in"), ["HS"] = ("Thailand", "th"), ["9V"] = ("Singapore", "sg"),
        ["9M2"] = ("West Malaysia", "my"), ["9M6"] = ("East Malaysia", "my"), ["YB"] = ("Indonesia", "id"), ["DU"] = ("Philippines", "ph"),
        ["XV"] = ("Vietnam", "vn"),
        ["VK"] = ("Australia", "au"), ["ZL"] = ("New Zealand", "nz"),
        ["PY"] = ("Brazil", "br"), ["LU"] = ("Argentina", "ar"), ["CE"] = ("Chile", "cl"), ["CX"] = ("Uruguay", "uy"),
        ["OA"] = ("Peru", "pe"), ["HK"] = ("Colombia", "co"), ["YV"] = ("Venezuela", "ve"), ["HC"] = ("Ecuador", "ec"),
        ["CP"] = ("Bolivia", "bo"), ["ZP"] = ("Paraguay", "py"), ["CO"] = ("Cuba", "cu"), ["HI"] = ("Dominican Republic", "do"),
        ["TI"] = ("Costa Rica", "cr"), ["HP"] = ("Panama", "pa"), ["6Y"] = ("Jamaica", "jm"),
        ["CE0Y"] = ("Easter Island", "cl"), ["KG4"] = ("Guantanamo Bay", "us"),
    };

    private static readonly Lazy<Dictionary<string, string>> IsoNames = new(BuildIsoNames);

    private static Dictionary<string, string> BuildIsoNames()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in FlagCodes.All.Where(c => c.Length == 2))
        {
            try
            {
                var region = new RegionInfo(code);
                map.TryAdd(region.EnglishName, code);
                map.TryAdd(region.Name, code);
            }
            catch (ArgumentException)
            {
                // Not an ISO region known to the OS (e.g. "eu", "un"): only reachable via overrides.
            }
        }
        return map;
    }

    /// <summary>From a QRZ country name. Falls back to the N1MM prefix when the name is empty or unknown.</summary>
    public static CountryInfo? Resolve(string? qrzCountry, string? n1mmPrefix = null)
    {
        var name = qrzCountry?.Trim() ?? "";
        if (name.Length > 0)
        {
            var flag = FlagForName(name);
            if (flag is not null || string.IsNullOrWhiteSpace(n1mmPrefix))
                return new CountryInfo(name, flag);
        }
        if (!string.IsNullOrWhiteSpace(n1mmPrefix) && Prefixes.TryGetValue(n1mmPrefix.Trim(), out var p))
            return new CountryInfo(name.Length > 0 ? name : p.Name, Available(p.Flag));
        return name.Length > 0 ? new CountryInfo(name, null) : null;
    }

    public static string? FlagForName(string name)
    {
        name = name.Trim();
        if (NameOverrides.TryGetValue(name, out var code)) return Available(code);
        if (IsoNames.Value.TryGetValue(name, out code)) return Available(code);
        return null;
    }

    private static string? Available(string code) => FlagCodes.All.Contains(code) ? code.ToLowerInvariant() : null;
}
