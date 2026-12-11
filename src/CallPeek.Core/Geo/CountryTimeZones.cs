namespace CallPeek.Core.Geo;

/// <summary>
/// Time zone per country (by flag code), used when QRZ gives no usable time zone.
/// Single-zone countries map directly; large countries pick a zone by longitude.
/// IANA ids work on Windows 10 1903+ and on Linux (.NET uses ICU).
/// </summary>
public static class CountryTimeZones
{
    private const string Single =
        "be=Europe/Brussels,nl=Europe/Amsterdam,lu=Europe/Luxembourg,de=Europe/Berlin,fr=Europe/Paris,gb=Europe/London,gb-eng=Europe/London," +
        "gb-sct=Europe/London,gb-wls=Europe/London,gb-nir=Europe/London,im=Europe/Isle_of_Man,gg=Europe/Guernsey,je=Europe/Jersey,ie=Europe/Dublin," +
        "ch=Europe/Zurich,li=Europe/Vaduz,at=Europe/Vienna,it=Europe/Rome,sm=Europe/San_Marino,va=Europe/Vatican,mt=Europe/Malta,es=Europe/Madrid," +
        "ic=Atlantic/Canary,pt=Europe/Lisbon,ad=Europe/Andorra,mc=Europe/Monaco,gi=Europe/Gibraltar,dk=Europe/Copenhagen,fo=Atlantic/Faroe," +
        "se=Europe/Stockholm,no=Europe/Oslo,sj=Arctic/Longyearbyen,fi=Europe/Helsinki,ax=Europe/Mariehamn,is=Atlantic/Reykjavik,pl=Europe/Warsaw," +
        "cz=Europe/Prague,sk=Europe/Bratislava,hu=Europe/Budapest,ro=Europe/Bucharest,bg=Europe/Sofia,gr=Europe/Athens,si=Europe/Ljubljana," +
        "hr=Europe/Zagreb,ba=Europe/Sarajevo,rs=Europe/Belgrade,me=Europe/Podgorica,mk=Europe/Skopje,al=Europe/Tirane,xk=Europe/Belgrade," +
        "cy=Asia/Nicosia,tr=Europe/Istanbul,ua=Europe/Kyiv,by=Europe/Minsk,md=Europe/Chisinau,ee=Europe/Tallinn,lv=Europe/Riga,lt=Europe/Vilnius," +
        "ge=Asia/Tbilisi,am=Asia/Yerevan,az=Asia/Baku,il=Asia/Jerusalem,eg=Africa/Cairo,ma=Africa/Casablanca,dz=Africa/Algiers,tn=Africa/Tunis," +
        "za=Africa/Johannesburg,ke=Africa/Nairobi,ng=Africa/Lagos,gh=Africa/Accra,om=Asia/Muscat,ae=Asia/Dubai,sa=Asia/Riyadh,qa=Asia/Qatar," +
        "kw=Asia/Kuwait,bh=Asia/Bahrain,jo=Asia/Amman,lb=Asia/Beirut,ir=Asia/Tehran,iq=Asia/Baghdad,pk=Asia/Karachi,in=Asia/Kolkata,lk=Asia/Colombo," +
        "np=Asia/Kathmandu,bd=Asia/Dhaka,th=Asia/Bangkok,vn=Asia/Ho_Chi_Minh,kh=Asia/Phnom_Penh,la=Asia/Vientiane,mm=Asia/Yangon,my=Asia/Kuala_Lumpur," +
        "sg=Asia/Singapore,ph=Asia/Manila,tw=Asia/Taipei,hk=Asia/Hong_Kong,mo=Asia/Macau,cn=Asia/Shanghai,jp=Asia/Tokyo,kr=Asia/Seoul,kp=Asia/Pyongyang," +
        "nz=Pacific/Auckland,ar=America/Argentina/Buenos_Aires,cl=America/Santiago,uy=America/Montevideo,py=America/Asuncion,pe=America/Lima," +
        "co=America/Bogota,ve=America/Caracas,ec=America/Guayaquil,bo=America/La_Paz,cu=America/Havana,do=America/Santo_Domingo,pr=America/Puerto_Rico," +
        "vi=America/St_Thomas,vg=America/Tortola,jm=America/Jamaica,cr=America/Costa_Rica,pa=America/Panama,gt=America/Guatemala,hn=America/Tegucigalpa," +
        "sv=America/El_Salvador,ni=America/Managua,bz=America/Belize,ht=America/Port-au-Prince,tt=America/Port_of_Spain,bb=America/Barbados," +
        "gl=America/Nuuk,gu=Pacific/Guam,mp=Pacific/Saipan,as=Pacific/Pago_Pago,fj=Pacific/Fiji,aq=Etc/UTC";

    // Longitude bands (upper bound, zone) for countries spanning several zones.
    private static readonly Dictionary<string, (double MaxLon, string Zone)[]> Bands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["us"] = [(-114, "America/Los_Angeles"), (-101, "America/Denver"), (-86, "America/Chicago"), (180, "America/New_York")],
        ["ca"] = [(-120, "America/Vancouver"), (-102, "America/Edmonton"), (-89, "America/Winnipeg"), (-63, "America/Toronto"), (-57, "America/Halifax"), (180, "America/St_Johns")],
        ["mx"] = [(-114, "America/Tijuana"), (-105, "America/Mazatlan"), (180, "America/Mexico_City")],
        ["br"] = [(-66, "America/Rio_Branco"), (-52, "America/Manaus"), (180, "America/Sao_Paulo")],
        ["au"] = [(129, "Australia/Perth"), (138, "Australia/Adelaide"), (180, "Australia/Sydney")],
        ["ru"] = [(22, "Europe/Kaliningrad"), (48, "Europe/Moscow"), (55, "Europe/Samara"), (66, "Asia/Yekaterinburg"), (79, "Asia/Omsk"), (90, "Asia/Novosibirsk"), (105, "Asia/Krasnoyarsk"), (120, "Asia/Irkutsk"), (135, "Asia/Yakutsk"), (150, "Asia/Vladivostok"), (160, "Asia/Magadan"), (180, "Asia/Kamchatka")],
        ["kz"] = [(60, "Asia/Aqtobe"), (180, "Asia/Almaty")],
        ["id"] = [(115, "Asia/Jakarta"), (127, "Asia/Makassar"), (180, "Asia/Jayapura")],
    };

    private static readonly Lazy<Dictionary<string, string>> SingleMap = new(() =>
        Single.Split(',').Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[1], StringComparer.OrdinalIgnoreCase));

    /// <summary>IANA zone for a country flag code, using longitude for multi-zone countries.</summary>
    public static string? ZoneFor(string? flagCode, GeoPoint? point)
    {
        if (string.IsNullOrEmpty(flagCode)) return null;
        if (Bands.TryGetValue(flagCode, out var bands))
        {
            if (point is not { IsValid: true } p) return null;
            var lon = p.Longitude;
            if (flagCode.Equals("us", StringComparison.OrdinalIgnoreCase))
            {
                if (lon < -150 && p.Latitude < 30) return "Pacific/Honolulu";
                if (lon < -141) return "America/Anchorage";
            }
            foreach (var (max, zone) in bands)
                if (lon <= max) return zone;
            return bands[^1].Zone;
        }
        return SingleMap.Value.TryGetValue(flagCode, out var z) ? z : null;
    }
}
