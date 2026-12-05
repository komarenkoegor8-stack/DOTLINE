# Repository guidance

## Scope

- Follow the DOTLINE development specification when it is available in the repository or task context. Do not invent product behavior when requirements are missing; record assumptions and keep scaffolding minimal.
- Keep changes within the currently requested phase. Phases 2 through 7 are authorized: implement monitoring, the dashboard, the floating widget, system tray integration, settings, polish and release preparation.

## Architecture

- `Dotline.App` is the WPF entry point and composition root.
- `Dotline.Core` contains framework-independent domain and application logic.
- `Dotline.Infrastructure` owns operating-system integrations and settings persistence and may depend on Core.
- `Dotline.Hardware` owns sensor collection and Windows metrics and may depend on Core.
- `Dotline.Core.Tests` contains framework-independent tests for domain calculations.
- Keep dependencies pointing inward: Core must not depend on App or Infrastructure.
- Add new projects to `DOTLINE.sln` and document their responsibility in `README.md`.

## Development

- Target .NET 10; keep the SDK version aligned with `global.json`.
- Use nullable reference types and implicit usings as configured in `Directory.Build.props`.
- Keep UI code in the WPF project and avoid putting product logic in code-behind.
- Prefer small, focused changes that match explicit requirements.
- Keep design-preview values isolated from production models and label the UI so sample readings cannot be mistaken for live sensor data.
- Represent missing metrics as unavailable with no numeric value; never substitute zero.
- Keep hardware polling off the UI thread, bounded graph history, and dispose the monitoring service at shutdown.
- The floating widget must share the application's central monitoring service; it must never start a second polling engine.
- Keep widget preferences in Infrastructure and preserve real sensor availability states in every presentation.
- Tray actions must reuse the existing application windows and central monitoring service, and tray resources must be disposed during shutdown.
- Enforce one application instance and make tray exit perform a complete orderly shutdown.
- Keep settings validated, user-scoped and resilient to corrupt or inaccessible files; never crash monitoring because a preference could not be saved.
- Log actionable errors without logging on every poll; error handling must preserve explicit unavailable metric states.
- Temperature alerts must only use available sensor readings, have configurable thresholds and avoid repeated notifications.
- Release artifacts must be self-contained for Windows x64, include version/resource metadata, preserve required third-party notices and licenses, and state testing limits honestly.
