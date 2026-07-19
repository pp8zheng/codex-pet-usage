# Codex Pet Usage

Show weekly Codex allowance and the reset countdown directly below the
ChatGPT/Codex desktop pet.

```text
      [Codex Pet]
     63%｜4d12h
```

Codex Pet Usage is an unofficial Windows utility. It runs locally and reads
account rate limits through `codex app-server`. It never creates threads,
starts turns, sends prompts, or invokes model inference.

## Features

- Automatically discovers and follows the desktop pet window.
- Hides with the pet and recovers after the pet window is recreated.
- Offers click-to-bind fallback when automatic detection is ambiguous.
- Supports multiple monitors and per-monitor DPI.
- Refreshes from App Server events plus a one-minute safety check.
- Recomputes the local countdown every ten minutes between network refreshes.
- Adjusts and saves the overlay background opacity from the system tray.
- Stays out of the taskbar and Alt+Tab, does not take focus, and is click-through.
- Includes no telemetry, advertising, server, database, or cloud relay.

## Requirements and installation

Windows 11 x64, the ChatGPT/Codex Windows application with desktop pet support,
and an authenticated Codex CLI installation are required. Download the latest
ZIP from [Releases](https://github.com/pp8zheng/codex-pet-usage/releases), extract
it, and run `CodexPetUsage.exe`.

The executable is not code-signed. Windows SmartScreen may show an "unknown
publisher" warning. Download only from this repository and verify the published
SHA-256 checksum.

## First run

The app starts in the system tray and scans for the pet. If the overlay does not
appear, choose **Rebind pet** from the tray and click the pet once. Only a stable
window fingerprint is saved; the volatile HWND is not persisted.

If the overlay shows `—%｜未连接`, verify that `codex --version` works or select
the Codex executable with **Set Codex path**. See
[`docs/troubleshooting.md`](docs/troubleshooting.md).

## Privacy, build, and license

No personal data is collected, uploaded, or sold. See [`PRIVACY.md`](PRIVACY.md).
Build commands are listed in the Chinese README and in the GitHub Actions files.
The project is released under the [MIT License](LICENSE).

Codex Pet Usage is an unofficial community project and is not affiliated with or endorsed by OpenAI.
ChatGPT, Codex, and OpenAI are trademarks of their respective owner.
