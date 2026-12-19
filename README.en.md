# WinAuth Reborn

[简体中文](README.md) | **English**

[![Latest Release](https://img.shields.io/github/v/release/1234205a/winauth-reborn?label=Release)](https://github.com/1234205a/winauth-reborn/releases/latest)
[![License: GPL-3.0](https://img.shields.io/badge/License-GPL%20v3.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20(.NET%204.5%2B)-0078D4.svg)](https://dotnet.microsoft.com/)

The original [WinAuth](https://github.com/winauth/winauth) stopped receiving updates in 2019. Since then, Steam deprecated its legacy mobile login endpoints—breaking trade confirmations—and the UI stayed blurry on modern High-DPI displays. Because I still rely on WinAuth daily, I rewrote the Steam confirmation flow, fixed High-DPI scaling, completed the Simplified Chinese translation, and bundled modern HD brand icons with auto-matching. Sharing it here for anyone else still using WinAuth.

> **[Download the Latest Release (WinAuth Reborn v3.7.0)](https://github.com/1234205a/winauth-reborn/releases/latest)**

---

## What is WinAuth?

**WinAuth** is a classic open-source, portable two-factor authenticator (2FA) for Windows. It lets you generate and manage verification codes for all your accounts directly on your desktop—no phone required.

- **Portable, Open Source & Local-Only**: No installer and no third-party cloud servers. All secrets stay encrypted locally on your PC, and the full source code is open for inspection.
- **Broad Protocol & Platform Support**: Supports standard RFC 6238 (TOTP—Google, Microsoft, GitHub, Cloudflare, exchanges, etc.) and HOTP counter-based tokens, plus native support for **Steam (Guard codes + trade/market confirmations)**, Battle.net, Guild Wars 2, Trion / Glyph, RuneScape, and SWTOR.
- **Fast Desktop Workflow**: Manage multiple authenticators side by side with on-demand or auto-refresh display, double-click copy, and global hotkeys (show notification, copy to clipboard, or type directly into the active/target window).
- **Strong Encryption & Backup Friendly**: Protect your config with a master password, bind it to your Windows account or machine, add per-entry passwords, use portable mode, and import/export via standard `otpauth://` (`KeyUriFormat`).

---

## Why WinAuth Reborn? (v3.7.0 Improvements)

- **Fixed Steam Trade Confirmations**: Updated to Steam's current authentication and confirmation APIs—login, token refresh, listing, accepting, and cancelling confirmations work again.
- **Crisp High-DPI Rendering**: Enabled System DPI awareness, scaled MetroFramework and custom list controls, and fixed clipped polling controls in the confirmations dialog.
- **Complete Simplified Chinese Localization**: All 170 localized strings (0 missing vs English), proper `CurrentUICulture` lookup, and `Steam_Language` cookie support so Steam confirmation details prefer the UI language.
- **80+ Modern HD Brand Icons & Auto-Matching**: Bundled categorized icons for AI, social, gaming, cloud, self-hosted, and payment services. Entries without a manual `Skin` automatically match icons by display name (ignoring `@gmail.com` domains in parentheses). Custom icon import limit raised to `128×128`.
- **Drop-In Compatible**: Uses the exact same `%APPDATA%\WinAuth\winauth.xml` config file—no re-linking required.

---

## Quick Start

1. **Back up your config**: Copy `%APPDATA%\WinAuth\winauth.xml` somewhere safe.
2. **Exit the old WinAuth**: Make sure the old process (including the system tray icon) is closed.
3. **Extract & run**: Download `WinAuth-Reborn-3.7.0-win.zip` from [Releases](https://github.com/1234205a/winauth-reborn/releases/latest), extract it, and run `WinAuth.exe` (includes the standalone 128×128 `icons\` folder).

> The first time you open **Confirmations** for an existing Steam entry, sign in once to obtain a new session token.

---

## FAQ

**Will this trigger a Steam trade hold?**
No. It reuses your existing `shared_secret`, `identity_secret`, and `device_id` without removing or re-adding your authenticator.

**Is my data sent anywhere?**
No. Secrets stay encrypted locally in `%APPDATA%\WinAuth\winauth.xml`. Network traffic only goes to Steam endpoints for time sync and trade confirmations, and logs redact passwords, tokens, and cookies.

**Why might Windows Defender / antivirus flag it?**
Because this is an unsigned community build without a commercial code-signing certificate. The full source is open here, and you can build it yourself with `build.ps1`.

---

## Known Limitations

- Only **existing Steam authenticator trade confirmations** (login, refresh, fetch, accept, cancel) were rewritten. The legacy **initial enrollment** flow for adding a brand-new Steam authenticator has not been rewritten.
- The original repository does not include the compiled C++ YubiKey native DLLs (`WinAuth.YubiKey.x86/x64.dll`), so they are omitted from this build with a safe null check on load.

---

## Build From Source (No Visual Studio Required)

Run `build.ps1` from the repository root in Windows PowerShell:

```powershell
.\build.ps1
```

It automatically:
1. Restores the 7 required NuGet packages plus `Microsoft.NETFramework.ReferenceAssemblies.net45` (1.0.3);
2. Compiles `WinAuth.exe` and `zh-CN` / `de` satellite assemblies using built-in Windows `MSBuild.exe` (v4.0.30319) and `csc.exe`;
3. Outputs to `dist\WinAuth\` (supports `-OutDir` and `-CleanSymbols`).

---

<details>
<summary><strong>Technical Details</strong></summary>

### Steam Protocol (`Authenticator/SteamClient.cs`)
- Replaced deprecated `/mobilelogin/dologin`, `GetWGToken`, and HTML `mobileconf/conf` scraping with:
  - `IAuthenticationService/GetPasswordRSAPublicKey/v1/`
  - `IAuthenticationService/BeginAuthSessionViaCredentials/v1/`
  - `IAuthenticationService/UpdateAuthSessionWithSteamGuardCode/v1/`
  - `IAuthenticationService/PollAuthSessionStatus/v1/`
  - `IAuthenticationService/GenerateAccessTokenForApp/v1/` (auto-refreshes `access_token`, attempts `refresh_token` renewal when near expiry)
- Switched confirmations to `mobileconf/getlist` JSON (`m=react`) and `mobileconf/ajaxop` (`tag=accept` / `tag=reject`) with summary-card fallback for details.
- Legacy `oauthtoken` entries from old `winauth.xml` files are safely treated as logged out.

### High-DPI & UI Layout
- `WinAuth/Properties/app.manifest`: `dpiAware=true`, `dpiAwareness=System`, Windows 10/11 compatibility.
- `MetroFramework`: DPI-scaled fonts, headers, padding, checkboxes, radio buttons, and combo box arrows.
- `AuthenticatorListBox`: DPI-scaled row heights, icons, pie timers, hit-testing, and rename box with `HighQualityBicubic` + `ClearTypeGridFit` (keeping the classic `48×48` refresh icon).
- `ShowSteamTradesForm`: Added `LayoutControlsForDpi()` and disabled outer `tradesTab` scrollbars to prevent clipping.

### Icons & Localization
- `WinAuth/Resources/strings.zh-CN.resx`: 170 entries (0 missing vs 127 English entries).
- `WinAuth/ResourceForm.cs`: Fixed resource lookup to use `CurrentUICulture`.
- `WinAuth/WinAuthAuthenticator.cs`: Added `ResolveAutoIconByName()` for smart name-based icon resolution.
- `WinAuth/Resources/`: Upgraded 34 default brand PNGs (`48×48` → `96×96`), redrew the `64×64` options gear, and embedded 80+ modern brand PNGs.

</details>

---

## Credits & License

- Original project: [WinAuth](https://github.com/winauth/winauth) by Colin Mackie
- Modern brand icons: [homarr-labs/dashboard-icons](https://github.com/homarr-labs/dashboard-icons)
- License: [GNU General Public License v3.0](LICENSE)
