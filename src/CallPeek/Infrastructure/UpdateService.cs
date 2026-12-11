using Velopack;
using Velopack.Sources;

namespace CallPeek.Infrastructure;

/// <summary>
/// Checks GitHub Releases for a newer CallPeek. Never installs on its own:
/// the operator decides when (never in the middle of a pile-up).
/// Only active when CallPeek was installed with the Setup (not when run from a zip).
/// </summary>
public sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/ON3VZ/CallPeek";

    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;

    public UpdateService(bool includePrereleases)
    {
        _manager = new UpdateManager(new GithubSource(RepoUrl, null, includePrereleases));
    }

    public bool IsInstalled => _manager.IsInstalled;

    /// <summary>Returns the new version number, or null when up to date / not installed / offline.</summary>
    public async Task<string?> CheckAsync()
    {
        if (!_manager.IsInstalled) return null;
        try
        {
            _pending = await _manager.CheckForUpdatesAsync();
            return _pending?.TargetFullRelease.Version.ToString();
        }
        catch (Exception)
        {
            // Offline or GitHub unreachable: try again next start.
            return null;
        }
    }

    public async Task DownloadAndRestartAsync()
    {
        if (_pending is null) return;
        await _manager.DownloadUpdatesAsync(_pending);
        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
    }
}
