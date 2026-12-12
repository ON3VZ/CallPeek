# Releasing CallPeek

## How a release happens

1. The version number lives in **one place**: `Directory.Build.props` (`<Version>X.Y.Z</Version>`).
2. Every change that should reach users gets a section in `CHANGELOG.md` with that same number.
3. Push (or merge) to `main`. GitHub Actions then automatically:
   - builds and tests on Windows,
   - packages `CallPeek-win-Setup.exe`, `CallPeek-win-Portable.zip` and the update files with Velopack,
   - creates tag `vX.Y.Z` and a GitHub Release with the changelog section as release notes.
4. If the tag already exists, nothing is released (a normal push without a version bump is just built and tested).

Every version, also `0.x.y`, is published as a normal release and marked **latest**, so this fixed link always downloads the newest installer:

`https://github.com/ON3VZ/CallPeek/releases/latest/download/CallPeek-win-Setup.exe`

The version number itself shows the status: `0.x` is still in development, `1.0.0` is the version approved for OR80WLD.

Claude prepares every delivery with the new version number and changelog already filled in, so the only manual step is pushing to `main`.

## Which number goes up (Semantic Versioning, adapted to CallPeek)

Format: **MAJOR.MINOR.PATCH**, for example `1.4.2`.

### MAJOR (1.x.x to 2.0.0): you have to do something after updating
Raise MAJOR when an update is **not** a drop-in replacement:
- you have to change something in **N1MM** (other port, other packet type, other Broadcast Data setting);
- settings, station profiles or the stored QRZ login are **reset** or must be entered again;
- a feature you rely on is **removed** or works fundamentally differently;
- system requirements change (other Windows version, other .NET runtime, 32/64-bit).

### MINOR (1.2.x to 1.3.0): new, but everything keeps working
Raise MINOR for **new functionality that is backwards compatible**:
- a new field, tile or button (rotor button, QRZ photo, "worked before", Log4OM forwarding);
- a new setting with a default that keeps the current behaviour;
- a new language;
- noticeably changed layout without losing information.

MINOR resets PATCH to 0.

### PATCH (1.2.3 to 1.2.4): fixes only
Raise PATCH when **nothing changes for the user except that it works better**:
- bug fixes;
- translation or text corrections;
- performance improvements;
- security fixes that do not change behaviour;
- dependency updates.

### Before 1.0.0
During development (`0.y.z`) MINOR is used for new features **and** for breaking changes, PATCH for fixes.
`1.0.0` is the version that is fully tested and ready for the OR80WLD special event (May 2027).

## Planned milestones

| Version | Content |
|---|---|
| 0.1.0 | Core: N1MM listener, QRZ lookup with cache, encrypted password, station profiles, main window, settings, EN/NL |
| 0.2.0 | Installer with desktop shortcut, automatic updates (Velopack), country with flag, QRZ photo, N1MM theme |
| 0.3.0 | Automatic background updates, single instance, exclusive port, diagnostics window, local time per country, exact N1MM colours |
| 0.4.0 | First-run wizard with N1MM test button |
| 0.5.0 | Polish after real contest tests |
| 1.0.0 | Release candidate approved for OR80WLD |
| 1.x | Rotor button, QRZ photo, worked before, optional Log4OM forwarding, network mode |
