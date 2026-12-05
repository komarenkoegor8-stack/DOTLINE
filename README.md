# DOTLINE

DOTLINE is a modular Windows desktop application built with WPF and .NET 10.

## Screenshots

### Dashboard

![DOTLINE dashboard (live readings hidden)](docs/screenshots/dashboard.jpg)

### Settings

![DOTLINE settings](docs/screenshots/settings.jpg)

## Download and install

1. Open [Releases](https://github.com/komarenkoegor8-stack/DOTLINE/releases).
2. Download `DOTLINE-1.0.0-win-x64.zip` from the latest release.
3. Extract the ZIP file to a folder.
4. Run `DOTLINE.exe`.

The Windows x64 package includes the .NET runtime. You do not need to install .NET separately.

## Using DOTLINE

- **Overview:** View CPU, GPU, memory, storage, network, and system information together.
- **Sidebar:** Select a hardware section to focus on its metrics.
- **Widget:** Use the WIDGET button to show or hide the compact desktop widget.
- **Settings:** Adjust polling and refresh intervals, graph history, temperature units, visible metrics, widget options, startup behavior, and alerts.
- **System tray:** Use the tray icon to reopen the dashboard or exit. Whether closing the dashboard minimizes it to the tray is configurable in Settings.
- **Unavailable readings:** A dash means the hardware or driver did not provide that sensor reading.

## Project layout

- `src/Dotline.App` — WPF application and composition root.
- `src/Dotline.Core` — framework-independent application and domain code.
- `src/Dotline.Hardware` — LibreHardwareMonitor sensor collection and Windows system metrics; references Core.
- `src/Dotline.Infrastructure` — operating-system and external-system integrations; references Core.
- `tests/Dotline.Core.Tests` — unit tests for framework-independent calculations.

The solution is being developed in phases. The current dashboard displays live metrics from the central monitoring service; unavailable sensors are labeled and are never shown as zero.

The WPF project keeps navigation and display state in `ViewModels`, reusable metric framing in `Controls`, and visual tokens in `Styles`. Illustrative hardware values are isolated in `DesignPreview` and must not be used as live readings.

The compact floating widget shares the same hardware monitoring service as the dashboard. Its size, position, opacity, displayed metrics, always-on-top state and click-through state are saved in the current user's local application data.

Application preferences are available from the dashboard or notification area Settings command. They include sensor polling and interface refresh intervals, graph retention, temperature units, visible metric groups, widget preferences, Windows startup and minimize-to-tray behavior, notification and temperature alert thresholds, monochrome theme contrast, and diagnostic logging. Preferences are stored under `%LOCALAPPDATA%\DOTLINE`; optional logs are stored in its `logs` folder. Alert thresholds are configured in Celsius regardless of the display unit.

## Monitoring behavior

Hardware and system collection runs outside the UI thread. Defaults are a one-second polling interval, a 500 ms dashboard refresh, and five minutes of graph history; these can be adjusted in settings. Some sensor readings depend on the hardware and driver and may be reported as unavailable.

The widget refreshes its presentation from the same latest snapshot. When click-through is active, use `Ctrl+Shift+F12` to restore interaction with the widget.

DOTLINE remains available in the Windows notification area. The tray menu can open the dashboard, show or hide the widget, preview current metrics, control Windows startup, change minimize-to-tray behavior, or exit cleanly. Starting DOTLINE again brings the existing dashboard to the foreground.

## Requirements

- Windows 10 or later (development currently uses Windows 11).
- .NET 10 SDK. The repository pins SDK `10.0.401` in `global.json`.
- Git for source control.

## Build

From the repository root, run:

```powershell
$dotnet = Join-Path $env:LOCALAPPDATA 'DOTLINE\dotnet\dotnet.exe'
& $dotnet restore .\DOTLINE.sln
& $dotnet build .\DOTLINE.sln --no-restore
```

To start the desktop shell on Windows:

```powershell
$dotnet = Join-Path $env:LOCALAPPDATA 'DOTLINE\dotnet\dotnet.exe'
& $dotnet run --project .\src\Dotline.App\Dotline.App.csproj
```

## Release (Windows x64)

Build the self-contained single-file release with:

```powershell
$dotnet = Join-Path $env:LOCALAPPDATA 'DOTLINE\dotnet\dotnet.exe'
& $dotnet publish .\src\Dotline.App\Dotline.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\artifacts\github-current\DOTLINE-1.0.0-win-x64
Compress-Archive -Path .\artifacts\github-current\DOTLINE-1.0.0-win-x64 -DestinationPath .\artifacts\github-current\DOTLINE-1.0.0-win-x64.zip -CompressionLevel Optimal -Force
```

The GitHub-ready package is `artifacts/github-current/DOTLINE-1.0.0-win-x64.zip`. It contains only the current Windows x64 build, its launch instructions, and required license notices; it includes the .NET runtime and uses an embedded DOTLINE icon and version `1.0.0`. Review `THIRD-PARTY-NOTICES.md`, `LICENSE.md`, and `licenses/` alongside the executable. DOTLINE's own source license has not been selected in this repository; the release documentation does not assign one.

The release target is Windows 10/11 x64. Hardware sensor coverage varies by hardware and drivers; only the development machine is used for the launch check in this phase.
