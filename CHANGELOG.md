# Changelog

All notable changes to this project are documented here.

## [0.1.1] - 2026-07-19

### Changed

- Refreshes weekly allowance data once per minute.
- Recomputes the displayed reset countdown every ten minutes.
- Adds persistent overlay background opacity presets to the system tray.

### Privacy

- Documents the local-only settings fields and confirms that refresh checks do not invoke model inference.

## [0.1.0] - 2026-07-19

### Added

- Windows desktop overlay for weekly Codex usage and reset countdown.
- Event-driven ChatGPT/Codex pet window tracking with manual binding fallback.
- Local Codex App Server integration limited to account and rate-limit methods.
- Tray controls, local cache, startup option, diagnostics, and automated builds.
