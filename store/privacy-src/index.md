---
title: F-Shot Privacy Policy
lang: en
---

# F-Shot — Privacy Policy

**English** · [Tiếng Việt](vi.html) · [日本語](ja.html)

_Effective date: December 16, 2026_

F-Shot is a screenshot and annotation tool for Windows. This policy explains what the app does with your data.

## Summary

F-Shot **does not collect, send or share any personal data**. It has no account, no ads, no analytics and no telemetry, and it does not connect to the internet. Everything it handles stays on your computer.

## What F-Shot handles on your device

| Data | Why | Where it stays |
|------|-----|----------------|
| Screen content | To take the screenshot you ask for (only when you start a capture) | In memory until you save, copy or close it |
| Screenshots you save | Saved to the folder you choose (default: Pictures) | On your disk, under your control |
| Clipboard | When you choose Copy, the image (or saved file path) is placed on the Windows clipboard | Windows clipboard |
| Temporary image | "Open with" writes a temporary PNG to `%TEMP%\FShot` so another app can open it | Your temp folder |
| Settings | Your preferences (hotkeys, colors, language, save folder…) | `%APPDATA%\FShot\config.json` (app-private storage when installed from the Microsoft Store) |
| Flameshot settings | If Flameshot's config file exists, F-Shot can read it once to import your preferences | Read only; never sent anywhere |
| Diagnostic log | Technical events (may include file paths) to help troubleshoot; overwritten at each start | `%TEMP%\FShot\logs` |
| Keyboard | A system keyboard hook detects only the capture hotkey you configured (e.g. PrintScreen). Keystrokes are not stored or recorded | Not stored |

## Startup

If you enable "Start with Windows", F-Shot registers itself to start when you sign in. You can turn this off in F-Shot's settings or in Windows Settings › Apps › Startup.

## Third parties

F-Shot does not send data to us or to any third party. If you install F-Shot from the Microsoft Store, Microsoft may collect data under its own privacy statement (for example install and crash data): <https://privacy.microsoft.com/privacystatement>.

## Children

F-Shot does not collect data from anyone, including children.

## Removing your data

Uninstalling the Microsoft Store version removes its settings. You can also delete the folders listed above at any time. Screenshots you saved stay where you saved them until you delete them.

## Changes

If this policy changes, the new version will be published on this page with a new effective date.

## Contact

Questions or concerns: open an issue at <https://github.com/thatislg/FShot/issues>.
