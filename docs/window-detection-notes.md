# Window detection notes

## Test environment

- Captured: 2026-07-19
- OS: Windows 11 x64 (`10.0.22635`)
- App package: `OpenAI.Codex_26.715.4045.0_x64__2p2nqsd0c76g0`
- Package family: `OpenAI.Codex_2p2nqsd0c76g0`
- Executable: package-installed `app\ChatGPT.exe`
- Probe output: `%LOCALAPPDATA%\CodexPetUsage\logs\window-probe.json`

The absolute package installation path and HWND values below are observations,
not detection constants.

## Observed windows

The live probe found two visible top-level windows from the same ChatGPT process.

| Property | Main window | Pet candidate |
|---|---:|---:|
| Title | `ChatGPT` | `Codex` |
| Class | `Chrome_WidgetWin_1` | `Chrome_WidgetWin_1` |
| Size during capture | 1280 x 820 | 408 x 400 |
| Owner | none | none |
| Visible / cloaked | yes / no | yes / no |
| Topmost | no | yes |
| Layered | no | yes |
| Tool window | no | yes |
| Appears in taskbar | yes | no |
| Extended style | `0x0000000000240100` | `0x00000000002800A8` |
| DPI / monitor | 96 / `DISPLAY1` | 96 / `DISPLAY1` |

The pet is therefore an independent top-level Chromium window in this app
version. It is not an accessibility node embedded in the main window.

## Binding strategy

Automatic discovery uses a score instead of a hard-coded class or title:

1. Require a live, visible, non-cloaked window in the ChatGPT/Codex process tree
   or package family.
2. Exclude the largest taskbar window and windows with zero-sized rectangles.
3. Score `WS_EX_TOOLWINDOW`, `WS_EX_LAYERED`, topmost, no taskbar presence, no
   standard caption, and a rectangle substantially smaller than the main window.
4. Treat the observed `Codex` title and `Chrome_WidgetWin_1` class as weak positive
   signals only.
5. Prefer candidates that produce repeated location-change events.
6. Refuse automatic binding when the top two scores are too close; offer manual
   click-to-bind instead.

The persisted fingerprint may include package family, process image name, class,
style traits, owner traits, and a broad size range. It never contains a persisted
HWND.

## Event verification status

`SetWinEventHook` was installed for move/size, location, show, hide, and destroy
events. Two unattended captures completed successfully, but no pet movement was
performed during the listening intervals, so no movement event was recorded.
Manual verification of three drags, tuck-away/show, and HWND recreation remains
required before claiming those acceptance checks as complete.

