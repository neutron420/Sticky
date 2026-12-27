# Sticky One-Time Payment & Activation Plan (Polar.sh)

A brief end-to-end plan for selling **Sticky** as a one-time purchase with automatic activation codes powered by **Polar.sh** (Merchant of Record). No custom backend server is required.

---

## How the activation code reaches the buyer

You **do not** send activation codes manually. Polar handles it automatically:

```text
Buyer clicks "Buy" (Polar No-code Checkout Link)
        │
        ▼
Polar collects payment, handles global VAT/GST/sales tax, issues receipt
        │
        ▼
Polar automatically generates a unique License Key (3-PC cap, no expiry)
        │
        ▼
Polar emails the buyer a receipt with a link to their key + Customer Portal
        │
        ▼
Buyer downloads Sticky-Paid, opens Settings › Licence, pastes key, clicks Activate
        │
        ▼
Sticky validates & activates via Polar's public API and caches activation locally (DPAPI)
```

- **Lost keys:** Buyers sign in to Polar’s Customer Portal with their purchase email and a 6-digit verification code to view their key or remove an old PC.
- **Moving to a new PC:** Buyers click **Remove from this PC** in **Settings › Licence** (frees a slot via `/deactivate`), or remove the old device in the Polar portal.

---

## Step-by-step setup

### 1. Finish Polar account setup
On `polar.sh/dashboard` → **Finance › Account**:
1. Complete **Verify your identity**.
2. Confirm **Support email**.
3. Keep **Payout account** and **Describe what you sell** complete.
4. Add your **Product website** once your landing page is live.

### 2. Create the product & license-key benefit
In **Catalog → Products → New Product**:
- **Billing type:** One-time purchase (e.g. launch price `$9`, regular `$29`).
- **Benefit:** Attach a **License Keys** benefit:
  - **Expiration:** Never (lifetime)
  - **Activation limit:** `3` (up to 3 Windows PCs)
  - **Customer deactivation:** Enabled
- *(Optional)* Attach the `Sticky-Paid.zip` / `Setup.exe` download as a **File Download** benefit so buyers get both the app download and their key in the same purchase email.
- Copy two **public** UUIDs (never embed any secret Polar API token in `Sticky.exe`):
  - **Organization ID**
  - **License Key Benefit ID**

### 3. Create a No-code checkout link
In **Finance › Account → Set up checkout → No-code**:
- Create a checkout link pointing to the product above.
- Put that URL behind the **Buy Sticky** button on your landing page (and link your refund, privacy, and support pages).

### 4. Build the Paid edition (separate from Preview)
Run from the repo root:

```powershell
.\scripts\Build-Sticky.ps1 `
  -Organization "YOUR_ORG_UUID" `
  -Benefit "YOUR_BENEFIT_UUID" `
  -SupportEmail "support@yourdomain.com" `
  -Test -Package
```

- Outputs the locked build to `dist\Sticky-Paid\Sticky.exe` and `dist\Sticky-Paid.zip`.
- Optional: add `-Installer` (requires Inno Setup 6) and `-CertThumbprint` / `-PfxPath` (requires Windows SDK `signtool.exe` + code-signing certificate) to produce a signed `Setup.exe`.
- Optional: add `-UpdateFeed` + `-PublicKey` for signed HTTPS update checks.
- **Never upload `dist\Sticky\Sticky.exe` (unlocked Preview) as the paid download.**

---

## What is already built in Sticky

| Component | Status |
| --- | --- |
| Public Polar API (`validate`, `activate`, `deactivate`) in [License.cs](../src/Services/License.cs) | Done — no client secret required |
| HTTP `200` `valid == true` & `status == "granted"` verification | Done |
| Activation limit (`3` PCs) & friendly `403` / `404` / network error messages | Done |
| Non-personal PC label (`Windows 10/11 PC · <4-char hash>`) | Done |
| DPAPI-encrypted local cache (`%LOCALAPPDATA%\Sticky\activation.bin`) | Done |
| Weekly background re-validation (offline-safe; revokes on invalid / `403` / `404`) | Done |
| Soft lock when unactivated (read/edit/archive/export stay open; create/import locked) | Done |
| Copy/cut/paste/select-all key box (`Ctrl+C/V/X/A`) & lost-key portal hint | Done |
| `PAID` edition build & smoke test (`-Organization`, `-Benefit`, `-Test`) | Done |

---

## Pre-launch test checklist

Before turning on real payments, verify with a test purchase/key on Polar:

- [ ] Checkout email arrives with both the download link and the unique license key.
- [ ] Fresh `Sticky-Paid` launch opens **Settings › Licence** and blocks new-note creation/import.
- [ ] Pasting the key activates cleanly and unlocks creating/importing notes.
- [ ] Existing notes remain readable, editable, archivable, and exportable even without a key.
- [ ] 4th PC activation hits the `3`-PC limit with a clear error message.
- [ ] **Remove from this PC** frees a slot and lets another PC activate.
- [ ] Launching offline keeps the activated app working.
- [ ] Revoking/refunding the order in Polar causes the next check to clear local activation cleanly.
- [ ] *(Before wide release)* Code-sign the executable/installer to avoid Windows SmartScreen warnings.
