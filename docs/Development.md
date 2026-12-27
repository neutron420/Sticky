# Building Sticky

Use Windows with the .NET Framework 4.x compiler (`csc.exe`) and WPF installed. `Build-Sticky.ps1` runs on both Windows PowerShell 5.1 and PowerShell 7 and does not restore external packages.

```powershell
./scripts/Build-Sticky.ps1 -Test -Package
```

`Format-Source.ps1` uses Roslyn from PowerShell 7:

```powershell
pwsh ./scripts/Format-Source.ps1
```

## Build flags

| Parameter | Purpose |
| --- | --- |
| `-Stage` | Build into `artifacts\stage\<Edition>` instead of `dist\Sticky` (useful while Sticky is running) |
| `-Test` | Compile and run isolated `PREVIEW` and `PAID` smoke tests, then copy rendered PNGs to `docs\screenshots` |
| `-Package` | Copy `docs\User-Guide.md` beside the output and zip it into `dist\Sticky-<Edition>.zip` |
| `-Installer` | Compile `scripts\Sticky.iss` into `dist\Sticky-<Edition>-<Version>-Setup.exe` (requires Inno Setup 6 `ISCC.exe`) |
| `-CertThumbprint` or `-PfxPath` (+ `-PfxPassword`) | Authenticode-sign the executable and optional installer with `signtool.exe` (SHA-256 + DigiCert timestamp) |
| `-Organization` / `-Benefit` | Public Polar GUIDs enabling the separate `Paid` edition (`dist\Sticky-Paid`) |
| `-SupportEmail` | Optional validated support address shown under **Settings › About** |
| `-UpdateFeed` / `-PublicKey` | HTTPS JSON feed URL and RSA public XML file (>= 2048-bit, no `<D>` private element) |

## Windows registration (without Inno Setup)

`scripts\Install-Sticky.ps1` registers the portable executable per-user (no admin required):

- Start Menu shortcut at `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Sticky.lnk`
- **Settings → Apps → Installed apps** entry under `HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Sticky`
- App Paths entry under `HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\Sticky.exe`

Pass `-Uninstall` to remove all three entries and any `Run\Sticky` startup entry while preserving `%LOCALAPPDATA%\Sticky`.

## Paid distribution

Configure a Polar one-time product with a non-expiring licence benefit, a 3-device activation limit, and customer deactivation enabled. See [Polar licensing plan](Polar-Licensing-Plan.md) for the full checkout, key delivery, and test checklist. Pass the public IDs via `-Organization` and `-Benefit`. Never ship the unlocked preview as the paid executable.

Sticky calls Polar’s public `/v1/customer-portal/license-keys/{validate,activate,deactivate}` endpoints (no client secret needed), checks both HTTP status and `valid == true` / `status == "granted"`, labels activations with a non-personal Windows OS + short hash tag, and caches activation via current-user Windows DPAPI. Test checkout delivery, activation, 3-PC cap, deactivation, portal recovery, offline launch, and refund revocation before accepting payments.

## Updates

Optional `-UpdateFeed` and `-PublicKey` take an HTTPS JSON feed URL and an RSA public XML file. Keep the private signing key outside the project. Feed JSON fields: `version`, `installer`, and `signature` (Base64 RSA PKCS#1 v1.5 SHA-256 over the exact installer bytes).

## Data

The default store is `%LOCALAPPDATA%\Sticky` (`notes.json`, `notes.json.bak`, optional `location.txt`, DPAPI-protected `activation.bin` and `sync.key`). Never commit user notes, certificates, build secrets, or activation files.
