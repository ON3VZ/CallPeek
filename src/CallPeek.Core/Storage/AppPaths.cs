namespace CallPeek.Core.Storage;

public static class AppPaths
{
    /// <summary>%LocalAppData%\CallPeek (or ~/.local/share/CallPeek on Linux for tests).</summary>
    public static string DataFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CallPeek");

    public static string SettingsFile => Path.Combine(DataFolder, "settings.json");
    public static string ProfilesFile => Path.Combine(DataFolder, "profiles.json");
    public static string CacheFile => Path.Combine(DataFolder, "cache.json");
    public static string SecretFile => Path.Combine(DataFolder, "qrz.secret");

    public static void Ensure() => Directory.CreateDirectory(DataFolder);
}

public static class JsonFile
{
    private static readonly System.Text.Json.JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
    };

    public static T? Read<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var s = File.OpenRead(path);
            return System.Text.Json.JsonSerializer.Deserialize<T>(s, Options);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Atomic write: temp file then replace, so a crash never leaves a half file.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        using (var s = File.Create(tmp))
            System.Text.Json.JsonSerializer.Serialize(s, value, Options);
        File.Move(tmp, path, overwrite: true);
    }
}
