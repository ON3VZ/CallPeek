# Changelog

All notable changes to CallPeek. Version rules: see RELEASING.md.

## [0.2.0] - 2026-12-12

### Added
- Installer `CallPeek-win-Setup.exe` with shortcuts on the desktop and in the Start menu.
- Automatic updates from GitHub Releases: CallPeek shows a banner when a new version is available and installs it only when you click "Install and restart".
- Country on its own line in large text, with the national flag (DXCC entities such as England, Scotland, Sardinia or Canary Islands get their own or the matching flag; no match means no flag, never a wrong one).
- QRZ photo next to the name. Loaded in the background after the text, cached on disk for 30 days, HTTPS and qrz.com only, max 2 MB. Can be switched off in Settings.
- Third theme "N1MM" using the Windows system colours, so CallPeek looks like part of N1MM Logger+.

### Changed
- City and state are shown below the country instead of in one line with it.
- Build pipeline updated to current GitHub Actions versions.

### Upgrading from 0.1.0
- Install once with `CallPeek-win-Setup.exe`. Settings, stations, cache and QRZ login are kept. The folder with the 0.1.0 zip can be deleted afterwards.

## [0.1.0] - 2026-12-11

First test version (core).

### Added
- Listens for N1MM Logger+ `lookupinfo` packets on its own UDP port (default 12062, loopback only), so the WLD Field Day Tracker on 12060 is never disturbed.
- Optional `contactinfo` handling: shows "Logged" once the QSO is in the N1MM log.
- QRZ.com XML lookup over HTTPS, session key reuse, automatic re-login.
- Shows N1MM data (country prefix, continent, zone) at once, then fills in QRZ data.
- Local cache (default 7 days): repeated calls appear instantly.
- Distance, beam heading short and long path, local time at the other station, locator, CQ and ITU zone, LoTW, eQSL, QSL manager.
- Station profiles per operating call (for example ON3VZ at home, OR80WLD at the club): the call N1MM reports selects the location; unknown calls are asked once.
- QRZ password stored encrypted with Windows DPAPI for the current Windows user.
- Compact mode, dark and light theme, text size, always on top, remembers window position.
- English (default) and Dutch.
- Hardened packet parsing: size limit, no DTD or external entities, tolerant of the malformed tag shown in the N1MM documentation.
- Nothing is ever sent to Log4OM or other programs.
