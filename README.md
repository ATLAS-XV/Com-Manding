# Com-Manding

**Every app. One command.**

All apps of ATLAS-XV in one window: get them, keep them up to date and open them, without looking for each one on the website. Free and open source, for Windows 10 and 11. **This is a beta.**

[Ελληνικά](README.el.md) · **[Download Com-Manding-Setup.exe](https://github.com/ATLAS-XV/Com-Manding/releases/latest/download/Com-Manding-Setup.exe)** · [Website](https://darkhorizonproject.com/com-manding/) · [All releases](https://github.com/ATLAS-XV/Com-Manding/releases)

![The Com-Manding window: a card for each app with its version and a button, and a large button that updates all of them](pictures/main.png)

*The picture shows sample versions.*

## What it does

- **One button for each app:** Install, Update or Open, whichever makes sense now
- **One button for all:** first it takes the new versions, then what you do not have yet
- **New apps show up by themselves:** the list comes from the website
- **It checks what it downloads:** a file that differs from the checksum on GitHub is deleted and never opened
- **It updates itself:** when a newer Com-Manding is out, the installed copy takes it, after the same check
- **It rests when you do:** no icon next to the clock, nothing that starts with Windows. When you close it, nothing of it runs

The apps today: [Ram-Ming](https://github.com/ATLAS-XV/Ram-Ming), [Sys-Torming](https://github.com/ATLAS-XV/Sys-Torming), [Rec-Koning](https://github.com/ATLAS-XV/Rec-Koning), [Cap-Turing](https://github.com/ATLAS-XV/Cap-Turing) and [Missile-Ing](https://github.com/ATLAS-XV/Missile-Ing).

## Good to know

- One click is enough for each app. If something is in the way of an installation, the installer of the app opens and says what.
- Each app still asks for your yes to its own terms, when it has any.
- A copy that you unzipped yourself somewhere is not found. Only installed apps are.
- When you remove Com-Manding, the apps stay. Remove Rec-Koning, Cap-Turing and Missile-Ing from inside Com-Manding first if you want them gone too: they are not in the list of Windows Settings.

## Download

1. Download [Com-Manding-Setup.exe](https://github.com/ATLAS-XV/Com-Manding/releases/latest/download/Com-Manding-Setup.exe).
2. Double-click it and choose Install.
3. Choose Open Com-Manding. From then on you find it in the Start menu.

You need Windows 11, or Windows 10 version 22H2, on an ordinary 64-bit PC (Intel or AMD). It is installed for you only, in `%LOCALAPPDATA%\Programs\Com-Manding`, and needs no administrator. When a newer version is out, the installed copy updates itself. The file is checked first: only HTTPS, only GitHub, and only if the size and the SHA-256 match.

**To remove it**, open Windows Settings, Apps, Installed apps (Apps & features in Windows 10), and choose Uninstall next to Com-Manding.

**Windows may warn you** that it does not know the app, because it has no paid signature. Do not just click the warning away. First check that you have the file from this page: [the release](https://github.com/ATLAS-XV/Com-Manding/releases/latest) shows its SHA-256, and this PowerShell command shows the one of your file.

```powershell
Get-FileHash "$HOME\Downloads\Com-Manding-Setup.exe"
```

If the two differ, delete the file. If they match and you trust this page, choose More info and Run anyway. On a PC with Smart App Control switched on, Windows may block it completely. Please leave that protection on.

## Privacy

Com-Manding goes online only while it is open: it asks our website, `darkhorizonproject.com`, for the list of apps and GitHub for their versions, downloads what you choose from GitHub, and takes a newer Com-Manding for itself. Both see your internet address, as with any page you open, and [the privacy statement of GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) applies to both. It sends nothing about you, your PC or the apps you have. There is no account and no tracking.

On your PC it keeps the language you chose and the last list of apps, in `%LOCALAPPDATA%\Com-Manding`.

## Build it yourself

You need nothing but Windows 10 or 11: the compiler is already part of it. Download this project, and in its folder run:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

`Com-Manding.exe` appears next to this file. Add `-Setup` for the installer too. To run the tests as well, which use a folder of their own and a small server on your PC instead of GitHub:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1 -NoApp -Tests tests-out
.\tests-out\Tests.exe
```

For trying things out, `--demo` shows made-up versions, `--test <folder>` installs into that folder instead of the real place (an app with an installer of its own still goes to its real place), and `--en` or `--el` chooses the language.

| File | What it holds |
| --- | --- |
| `src/apps.json` | The list of apps, as it is on the website too |
| `src/Core.cs` | Reads the list and the versions, and refuses what makes no sense |
| `src/Net.cs` | The only part that goes online. Checks each download |
| `src/Fleet.cs` | What is installed, and getting, updating, opening and removing |
| `src/Shell.cs`, `src/Window.xaml`, `src/Look.cs` | The window |
| `src/App.cs` | Start |
| `src/Setup.cs`, `src/Setup.xaml`, `src/Install.cs`, `src/Shortcut.cs` | The installer, which also removes it |

## Help

Found a mistake? Open an [issue](https://github.com/ATLAS-XV/Com-Manding/issues). Everything there is public, so leave out anything you do not want others to see. For a security problem, see [SECURITY.md](SECURITY.md). This is a hobby project: an answer or a fix is not promised.

## Licence

[MIT](LICENSE), Copyright (c) 2026 ATLAS-XV. You may use, copy, change and share Com-Manding if the notice stays with it. It comes as is, without warranty.

The licence covers the code, not the name Com-Manding or its logo. If you publish a changed version, give it a name and an icon of its own: see [TRADEMARKS.md](TRADEMARKS.md).

The code was made with the help of AI tools. Com-Manding is not from Microsoft or GitHub and not approved by them. Windows is a trademark of Microsoft.
