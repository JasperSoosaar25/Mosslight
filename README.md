<p align="center">
  <img src="src/Mosslight/Assets/Sprout.png" width="72" alt="Mosslight sprout">
</p>
<h1 align="center">Mosslight</h1>
<p align="center">A native Windows launcher for Minecraft Java Edition, built around your Prism library.</p>
<p align="center">
  <a href="https://github.com/JasperSoosaar25/Mosslight/releases/tag/v0.1.0"><strong>Download the Windows preview</strong></a>
  · <a href="#first-launch">Setup</a>
  · <a href="#build-and-test">Build</a>
  · <a href="https://github.com/JasperSoosaar25/Mosslight/issues">Feedback</a>
</p>
<p align="center">
  <a href="https://github.com/JasperSoosaar25/Mosslight/actions/workflows/build.yml"><img alt="Windows build" src="https://github.com/JasperSoosaar25/Mosslight/actions/workflows/build.yml/badge.svg"></a>
</p>

![Mosslight in dark mode with a moonlit pixel landscape and a demo Prism library](docs/Home.png)

Mosslight gives your instances a WinUI 3 home. Pick a modpack, back up a world, or join a saved server. [Prism Launcher](https://prismlauncher.org/) handles Microsoft sign-in, game downloads, Java and the game process. Your library stays in place.

**Unofficial Minecraft launcher. Not approved by or associated with Mojang or Microsoft.** This project is independent of Prism Launcher and Modrinth.

## First launch

1. Install [Prism Launcher for Windows](https://prismlauncher.org/download/windows/) and sign in with a Microsoft account that has access to Java Edition. If Prism already works on this PC, keep your current setup.
2. Get the [x64 ZIP](https://github.com/JasperSoosaar25/Mosslight/releases/download/v0.1.0/Mosslight-win-x64.zip) for Intel or AMD PCs, or the [ARM64 ZIP](https://github.com/JasperSoosaar25/Mosslight/releases/download/v0.1.0/Mosslight-win-arm64.zip) for Windows on Arm. Extract the whole folder and open **Mosslight.exe**. The app needs the files beside it.
3. Pick an instance with the arrow next to **Play**. To start fresh, open **Instances → New instance**. If you use portable Prism, point **Settings → Prism connection** to its executable and data folder.

The preview targets 64-bit Windows 10 version 1809 or later and Windows 11. The .NET and Windows App SDK runtimes ship with the app. If a clean machine reports a missing Visual C++ runtime, use the [Microsoft redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist). Windows 11 can use Mica. Windows 10 gets a theme-matched solid background. Individual Java versions, packs and graphics drivers can impose additional requirements.

The ZIPs are unsigned. Compare the output of `Get-FileHash .\Mosslight-win-x64.zip` with [SHA256SUMS.txt](https://github.com/JasperSoosaar25/Mosslight/releases/download/v0.1.0/SHA256SUMS.txt) for the corresponding release.

## Around the launcher

| Page | What you can do |
| --- | --- |
| Home | Play the active instance, inspect playtime, switch profiles or turn on cozy mode. |
| Instances | Search and pin instances. Create Vanilla, Fabric, NeoForge, Forge or Quilt profiles. Pick a memory limit and import trusted ZIP or MRPACK archives through Prism. |
| Discover | Search Modrinth by project type. Review a release and install a mod, resource pack or shader, or send a pack to Prism. |
| Mods | Enable or disable installed JARs without deleting them. Open pack folders. |
| Worlds | Back up individual saves or every world. Restore an archive to a separate folder. |
| Servers | Bookmark a host and optional port, then join with the selected instance. |
| Screenshots | Browse local captures in batches and open the original files. |
| Diagnostics | Check Prism detection and view the last 64 KB of the active instance's game log. |
| Settings | Choose theme, motion, launch preferences, Prism paths and an optional Prism account name. |

### Three views of the same valley

The default theme follows Windows. Cozy mode adds an amber sunset, warmer surfaces and a floating sprout. Turn off extra movement with **Reduce motion**. The [pixel art source](tools/Artwork/Program.cs) draws the scenery and icons on a fixed grid.

<details>
<summary>Light mode</summary>

![Daylight scene in the light Windows theme](docs/Light.png)
</details>

<details>
<summary>Cozy mode  :3</summary>

![Amber sky and sprout in cozy mode](docs/Cozy.png)
</details>

**Shortcuts** · Ctrl + N creates an instance · Ctrl + F opens Discover · Ctrl + Enter plays · F5 refreshes the library.

## Before you play

- Close Minecraft before toggling mods, installing files, or working with saves. Make a separate copy of important worlds. Automatic backups are optional and have no retention limit.
- Downloads from the Modrinth CDN are checked against SHA-512. Only install projects you trust. Required dependencies are listed for separate installation. Check the project's requirements, including shader loaders, before launching.
- If Prism was already running when you created an instance, refresh its library or restart Prism. After a Prism import, return to Mosslight and press F5.
- Use Prism to edit an existing instance's memory, Java runtime or account settings. Mosslight sends launch requests using the [documented command line](https://prismlauncher.org/wiki/getting-started/command-line-interface/). A successful handoff does not guarantee Minecraft finished starting.

### Data and privacy

Preferences, bookmarks, imported packs and backups live under `%LOCALAPPDATA%\Mosslight`. Backups are grouped by instance path. The diagnostics page opens that folder. Existing Prism files stay in the [Prism data directory](https://prismlauncher.org/wiki/getting-started/data-location/). New instances, downloads, mod toggles and restored saves write into the chosen library.

Mosslight does not read Prism's account store. No telemetry or automatic log uploads. Discover sends searches and relevant game and loader filters to Modrinth. Instance creation queries Prism metadata. Screenshots above use temporary test data. Review [security notes](SECURITY.md) before sharing logs.

## Build and test

Use Windows and a [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) with NuGet access. Run from the repository root in PowerShell.

```powershell
dotnet test tests/Mosslight.Tests -c Release --filter "Category!=Integration"
./tools/Publish.ps1 -VerifyUI
```

The script publishes x64 and ARM64 folders, ZIPs and SHA-256 checksums under `artifacts`. The optional UI test renders a sample library in a cloaked x64 window. For local builds of just one architecture, pass `-Platform x64` or `-Platform ARM64`. See [contributing](CONTRIBUTING.md) for live checks and the test workflow.

### Preview coverage

Windows 11 x64 is the local test environment. Windows 10 and ARM64 need hardware testing. This preview does not include Minecraft, Java, Prism, or game assets. A live signed-in game launch still needs manual verification.

[Changes](CHANGELOG.md) · [Report a bug](https://github.com/JasperSoosaar25/Mosslight/issues/new/choose) · [Security](SECURITY.md)
