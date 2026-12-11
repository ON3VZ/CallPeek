namespace CallPeek.Core.Storage;

/// <summary>User settings. Never contains the QRZ password (that is stored encrypted, separately).</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public string QrzUsername { get; set; } = "";
    public int UdpPort { get; set; } = 12062;
    public bool ListenOnNetwork { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool CompactMode { get; set; }
    public bool DarkTheme { get; set; } = true;
    /// <summary>"dark", "light" or "n1mm" (Windows system colours, same as N1MM Logger+).</summary>
    public string Theme { get; set; } = "";
    public bool ShowPhoto { get; set; } = true;
    public bool UseMiles { get; set; }
    public double FontScale { get; set; } = 1.0;
    public int CacheDays { get; set; } = 7;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public bool FirstRunDone { get; set; }

    public static AppSettings Load() => (JsonFile.Read<AppSettings>(AppPaths.SettingsFile) ?? new AppSettings()).Sanitize();

    public void Save() => JsonFile.Write(AppPaths.SettingsFile, this);

    private AppSettings Sanitize()
    {
        if (UdpPort is < 1024 or > 65535) UdpPort = 12062;
        if (CacheDays is < 0 or > 365) CacheDays = 7;
        if (FontScale is < 0.7 or > 2.0) FontScale = 1.0;
        if (Language is not ("en" or "nl")) Language = "en";
        if (Theme is not ("dark" or "light" or "n1mm")) Theme = DarkTheme ? "dark" : "light";
        return this;
    }
}

/// <summary>Abstraction so the core can be tested without Windows DPAPI.</summary>
public interface ISecretStore
{
    void Save(string secret);
    string? Load();
    void Delete();
}
