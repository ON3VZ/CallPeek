using Velopack;
using Velopack.Sources;

namespace CallPeek.Infrastructure;

/// <summary>
/// Fully automatic updates from GitHub Releases: checks at start and every 6 hours,
/// downloads in the background, installs when CallPeek is closed (never during a QSO).
/// "Restart now" applies it immediately. Only active for an installed CallPeek (Setup), not a zip.
/// </summary>
public sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/ON3VZ/CallPeek";

    private readonly UpdateManager _manager;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private UpdateInfo? _ready;

    public UpdateService(bool includePrereleases)
    {
        _manager = new UpdateManager(new GithubSource(RepoUrl, null, includePrereleases));
    }

    public bool IsInstalled => _manager.IsInstalled;
    public string? ReadyVersion => _ready?.TargetFullRelease.Version.ToString();

    /// <summary>Checks and downloads. Returns the version that is ready to install, or null.</summary>
    public async Task<string?> CheckAndDownloadAsync()
    {
        if (!_manager.IsInstalled) return null;
        if (!await _gate.WaitAsync(0)) return ReadyVersion;
        try
        {
            var info = await _manager.CheckForUpdatesAsync();
            if (info is null) return ReadyVersion;
            if (_ready is not null && _ready.TargetFullRelease.Version == info.TargetFullRelease.Version) return ReadyVersion;
            await _manager.DownloadUpdatesAsync(info);
            _ready = info;
            return ReadyVersion;
        }
        catch (Exception)
        {
            // Offline or GitHub unreachable: try again at the next check.
            return ReadyVersion;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void RestartNow()
    {
        if (_ready is not null) _manager.ApplyUpdatesAndRestart(_ready.TargetFullRelease);
    }

    /// <summary>Call when CallPeek closes: installs a downloaded update silently after exit.</summary>
    public void ApplyOnExit()
    {
        if (_ready is null) return;
        try { _manager.WaitExitThenApplyUpdates(_ready.TargetFullRelease, silent: true, restart: false); }
        catch (Exception) { /* next start will offer it again */ }
    }
}
