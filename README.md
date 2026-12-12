# CallPeek

A small always-on-top window for Windows that runs next to **N1MM Logger+**.
Type a call in the N1MM Entry Window and press **Space**: CallPeek instantly shows who you are working, using the QRZ.com XML API.

- Call, first name (for "GE JOHN"), full name, country with flag, city
- QRZ photo (optional, loaded in the background)
- Distance, beam heading short path / long path
- Local time at the other station
- Locator, CQ zone, ITU zone, LoTW, eQSL, QSL manager
- "Logged" marker once the QSO is in the N1MM log

CallPeek only **listens**. It never sends anything to N1MM, Log4OM or any other program.

## Requirements

- Windows 10 or 11 (64-bit)
- N1MM Logger+
- A QRZ.com account. A **QRZ XML Logbook Data subscription** is needed for full data; without it QRZ only returns limited fields.

## Install

1. Download the installer: **[CallPeek-win-Setup.exe](https://github.com/ON3VZ/CallPeek/releases/latest/download/CallPeek-win-Setup.exe)** (always the newest version). Release notes of every version: [Releases](https://github.com/ON3VZ/CallPeek/releases).
2. Run it. Windows SmartScreen may warn because the program is not code-signed: click **More info**, then **Run anyway**.
3. CallPeek installs for your Windows user (no administrator rights needed) and puts a shortcut on the desktop and in the Start menu.

No .NET installation is needed; everything is included. A portable zip (`CallPeek-win-Portable.zip`) is also attached to each release.

### Updates
Fully automatic: CallPeek checks GitHub at start and every 6 hours, downloads a new version in the background and installs it when you close CallPeek. A banner tells you a new version is ready; click **Restart now** to install at once, or **Later**. Your settings, stations and QRZ login are kept.

## Troubleshooting

Help (question mark) > **Diagnostics** shows the port CallPeek listens on and every packet that arrives. Click **Send test packet**: if that arrives, CallPeek works and the problem is in the N1MM settings. If the N1MM dot is red, another program uses the port: close it or choose another port in Settings.

## First start

Settings open automatically:

1. **QRZ.com account**: enter your QRZ username and password, click **Test login**. The password is stored encrypted (Windows DPAPI) and can only be read by your Windows account on this PC.
2. **My stations**: add every call you operate with in N1MM and its locator, for example `ON3VZ` with your home locator. When N1MM reports a call that is not in the list (for example a special event call), CallPeek asks once for its locator.
3. **N1MM connection**: shows the exact N1MM settings (see below). Default port is **12062**.

## N1MM settings

1. In the N1MM **Entry Window**, open menu **Config** and choose **Configure Ports, Mode Control, Winkey, etc...**
2. Open the tab **Broadcast Data**.
3. Tick **External Callsign Lookup** and enter `127.0.0.1:12062` in its address field.
4. Optional, to see "Logged" in CallPeek: tick **Contacts** and add `127.0.0.1:12062` to its address field, separated by a space from what is already there. Example:
   `127.0.0.1:12060 127.0.0.1:12062`
   Keep `127.0.0.1:12060` if the WLD Field Day Tracker (or another tool) uses it.
5. Click **OK**. Type a call and press **Space**.

Why a separate port: when two programs share one UDP port, each packet reaches only one of them. Using 12062 for CallPeek keeps every other tool working.

## Status bar

| Dot | Green | Orange | Red |
|---|---|---|---|
| N1MM | packets received | listening, nothing received yet | port in use (choose another in Settings) |
| QRZ XML | logged in, subscription active | logged in, no XML subscription | no login or login refused |

## Themes

Settings > Display > Theme: **Dark**, **Light** or **N1MM**. N1MM uses the Windows system colours, the same as N1MM Logger+, so both windows look like one program.

## Privacy and security

- QRZ traffic uses HTTPS only; the password is sent in the request body, never in a URL.
- The password is never written to a plain file or log.
- By default CallPeek only accepts packets from this PC (127.0.0.1).
- Incoming packets are size-limited and parsed without DTD or external entities.
- QRZ photos: HTTPS and qrz.com only, max 2 MB, cached for 30 days.
- No telemetry. Data is stored in `%LocalAppData%\CallPeek`.

## Credits

Flag images: [flag-icons](https://github.com/lipis/flag-icons) by Panayiotis Lipiridis, MIT license (see `docs/flag-icons-LICENSE.txt`).

## Build from source

```
dotnet build CallPeek.sln -c Release
dotnet run --project tests/CallPeek.Core.Tests
```

Releases are automatic: see [RELEASING.md](RELEASING.md).
