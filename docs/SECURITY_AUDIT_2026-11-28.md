# SmartCHIFA / CHIFA Pro — Security & Bug Audit

| | |
|---|---|
| **Date** | 2026-11-28 |
| **Commit** | `4f27606` (merge `claude/patient-phonebook-711c81`) |
| **Scope** | `CHIFA Pro` (WinForms), `CHIFA.Services`, `CHIFA.Contract`, `CHIFA.Gateway`, `CHIFA.Gateway.Data`, `CHIFA.Agent`, `CHIFA.Mobile` (Blazor WASM PWA), `deploy/`, `website/`, build/release scripts |
| **Out of scope** | `.claude/worktrees/**`, `bin/`, `obj/`, third-party `jsQR.js`, DevExpress/Npgsql internals, the SmartApp licensing server (separate product) |
| **Method** | Manual code review + targeted dynamic checks (ACL inspection, endpoint routing repro, full unit/integration suite) |
| **Result** | **4 Critical, 12 High, 61 Medium, 26 Low** — details below |

> **Handling warning.** This report deliberately redacts live secrets. The two committed credentials (Azure storage key/SAS and the PostgreSQL password) must be treated as compromised now. Rotate them *before* sharing this report further.

**Contents:** [1. Executive summary](#1-executive-summary) · [2. Critical](#2-critical-findings) · [3. High](#3-high-findings) · [4. Medium](#4-medium-findings) · [5. Low](#5-low-findings) · [6. Sound controls](#6-what-was-checked-and-found-sound) · [7. Remediation](#7-remediation-roadmap) · [8. Appendix](#8-appendix--verification-notes)

---

## 1. Executive summary

The application has a sound security architecture in several places: licenses are ECDSA-signed, agent and device tokens are stored only as SHA-256 hashes, every pharmacy-scoped query derives the pharmacy from the token, the owner/staff split is enforced server-side, SQL is parameterized (no SQL injection found), the mobile app uses bearer tokens (no CSRF surface), and no XSS sink was found in the PWA or website.

The dominant risks are **deployment and local-host trust**, not the web API:

1. **The release pipeline is compromised by design.** A full-permission Azure Storage account key and SAS token are committed in `publish.bat` / `publish-local.bat`. That container is both the auto-update feed and the public installer download. Anyone with the repository (or its history) can publish a malicious update that every pharmacy installs automatically at startup. The website even teaches users to click through SmartScreen.
2. **The pharmacy database uses a public default password.** `CHIFA2.Data 4.8.24` embeds `User Id=pharm; Password=<redacted>` and both the desktop app and the Windows agent use it unchanged. The database must be reachable from workstations, so any device on the pharmacy LAN can read/write all patient data with a credential published in a NuGet package.
3. **The agent key is readable by every local Windows user.** `%ProgramData%\SmartCHIFA\mobile.json` contains a plaintext 43-character bearer key and inherits `BUILTIN\Users:(RX)`. That key can mint an **owner** pairing code for the pharmacy.

Everything else is a mix of access-control gaps around the local “administrator” feature, PHI leaking through notifications, missing revocation for password sessions, financial-calculation inconsistencies, and unbounded queries that will degrade large databases.

### Immediate actions (next 24–72 h)

1. Revoke the Azure Storage account key and SAS token; purge them from git history; move release credentials to CI secrets with a write-only, short-lived SAS.
2. Rotate the PostgreSQL `pharm` password on every installation; remove the default from `CHIFA2.Data`; enforce `scram-sha-256` and a firewall/VPN.
3. Rotate every pharmacy agent key; tighten `%ProgramData%\SmartCHIFA` ACLs; audit linked devices for unknown owner phones.
4. Add Authenticode signing + signature verification to the Velopack feed; stop applying updates automatically at startup.
5. Add per-account lockout and restrict the gateway origin to Cloudflare IP ranges.

---

## 2. Critical findings

### C-01 — Azure Storage account key and full-permission SAS committed in the release scripts

> **Status (2026-11-29): accepted, out of scope.** `publish.bat` is a local file, never committed; the desktop app is published from it on the developer PC.

| | |
|---|---|
| **Severity** | Critical (supply-chain RCE) |
| **Location** | `publish.bat:36-37`, `publish-local.bat:34` |
| **Status** | Verified from source; secret still present in git history |
| **CWE** | CWE-798 (hard-coded credentials), CWE-494 (download without integrity check) |

**Evidence**

```bat
:: publish.bat:36-37 (values redacted here; see the file/history)
if not defined VPK_KEY set "VPK_KEY=<redacted>"
if not defined VPK_SAS set "VPK_SAS=sv=2024-11-04&ss=bfqt&srt=co&sp=rwdlacupiytfx&se=2028-…"
```

* The SAS grants `read, write, delete, list, add, create, update, process, immutable-policy, tag, filter` (`sp=rwdlacupiytfx`) on the whole `nadirsmartapp/chifa-pro` container and is valid until **2028-03-18**.
* The same container serves `https://nadirsmartapp.blob.core.windows.net/chifa-pro` — the Velopack update feed (`CHIFA Pro/Helpers/AppUpdater.cs:17`) — and the public installer (`website/index.html:109,564,653,982`).

**Impact**

An attacker with the repository (or any leaked clone/backup) can:

* upload a new `releases.win.json` + package; every pharmacy downloads and **auto-applies it at startup** (`frmMain.cs:324`) → arbitrary code execution as the pharmacy user on all customers;
* replace `CHIFA.Pro-win-Setup.exe` linked by the marketing site → new installs are trojanized;
* delete or ransom the releases (denial of updates).

Velopack checks the package hash from `releases.json`, but that manifest is in the same writable container, so it provides no protection against a writer.

**Fix**

1. Revoke the storage key and SAS now; rotate the account key; purge the values from all git history (`git filter-repo`/BFG) and from any CI logs.
2. Move release credentials to GitHub Actions/Azure DevOps secrets, scoped to a dedicated container with write-only, short-lived SAS.
3. Enable blob versioning + immutability/legal hold on released packages.
4. Authenticode-sign every binary and `vpk` package; verify the signer or a pinned public key in the app before applying (see C-04).

---

### C-02 — Public default PostgreSQL credentials used by the desktop and the agent

> **Status (2026-11-29): accepted, out of scope.** The `pharm` password is set by CNAS for CHIFA_OFFICINE and cannot be changed.

| | |
|---|---|
| **Severity** | Critical (PHI confidentiality/integrity) |
| **Location** | `CHIFA2.Data 4.8.24` (NuGet), used by `CHIFA.Services/**` and `CHIFA.Agent/Program.cs:18-29` |
| **Status** | Verified from the packaged DLL; the app never overrides it |
| **CWE** | CWE-798, CWE-1392 (use of default credentials) |

**Evidence**

The `ChifaDb.ConString` literal in `CHIFA2.Data.dll` (all TFMs) is:

```text
Server=localhost; Port=5432; User Id=pharm; Password=<redacted-default>; Database=CHIFA_OFFICINE;
```

* `CHIFA Pro/Program.cs:52` only calls `DatabaseDefaults.ForDesktop(ChifaDb.ConString)` (pool/timeout tuning, no password change).
* `XtraHelper.ApplyConnectionSettings` (`CHIFA Pro/Helpers/XtraHelper.cs:334-347`) changes only `Host` and `Port`.
* `CHIFA.Agent/Program.cs:23-29` falls back to the same `ChifaDb.ConString`.
* `AppSettings.DbPassword` (`CHIFA Pro/Helpers/Settings/AppSettings.cs:39`) is only used for `pg_dump`/`pg_restore`, not for the live connection.

**Impact**

CHIFA_OFFICINE’s portable PostgreSQL must listen on the LAN so other workstations can connect. Anyone who knows the default credentials — which are in a public NuGet package and in every install — can connect to `pharm` and read or modify every patient, invoice, prescription, and payment record. No app-level control (license, admin password, role) is involved.

**Fix**

* Generate a random per-install password during setup; store it with DPAPI/LSA or a protected config, not in the NuGet package.
* Enforce `scram-sha-256` in `pg_hba.conf`, remove `trust`, bind PostgreSQL to the LAN interface only behind a firewall/VPN, and require TLS (`SSL Mode=VerifyFull`).
* Ship a migration that rotates the password on existing installations.
* Remove the default from `CHIFA2.Data` entirely.

---

### C-03 — Pharmacy agent key readable by every local user; it mints owner-level access

| | |
|---|---|
| **Severity** | Critical (local privilege boundary → PHI) |
| **Location** | `CHIFA Pro/Mobile/MobileLink.cs:335-356`, `CHIFA.Agent/AgentOptions.cs:14-15`, `CHIFA.Gateway/Features/Link/LinkEndpoints.cs:19-20,120-146` |
| **Status** | Verified: file exists with a 43-char key; ACL is `BUILTIN\Users:(RX)` |
| **CWE** | CWE-732 (incorrect permission), CWE-522 (insufficiently protected credentials) |

**Evidence**

* `MobileLink.Save` writes `%ProgramData%\SmartCHIFA\mobile.json` with `File.WriteAllText` and no ACL hardening.
* On this machine: `icacls C:\ProgramData\SmartCHIFA\mobile.json` → `BUILTIN\Users:(I)(RX)`, and the file contains `Agent.GatewayUrl` + a 43-character `Agent.AgentKey`.
* The gateway authenticates the agent with `Authorization: Bearer <agentKey>` (`AgentKeyAuthenticationHandler`).
* `POST /api/link/codes` is authorized with the agent-key scheme; `RequestedRoleAsync` defaults to `owner`, and `IssueCodeAsync` stores that role. So the key can create a pairing code that links a phone as **titulaire**.

**Impact**

Any local Windows account (employee, shared counter session, malware running as another user, backup tool) can read the key and then, from any device:

1. `POST /api/link/codes {"role":"owner"}` → link their own phone as owner;
2. read turnover, margins, CNAS/CASNOS payments, rejections, statistics, patient lists and the license state;
3. list/revoke other phones, rotate the agent key (disconnect the real agent), or call `/api/link/license` with a license they hold.

This completely bypasses the owner/staff separation and the local “administrateur” screen.

A second local path uses the same file: a user who can **create** files in `C:\ProgramData\SmartCHIFA` before the pharmacy links can pre-create `mobile.json` with *their own* agent key (from their own trial/paid pharmacy) and the real gateway URL. `MobileLink.SyncWithServiceAsync` starts the agent from `Load()` without checking that `GatewayUrl` equals the compiled gateway (`MobileLink.cs:79-103,306-317`), and the Windows service reads the same file. The victim’s agent then connects to the gateway as the attacker’s pharmacy and answers the attacker’s phone with the victim’s CHIFA data. The same takeover works with a copied `license.lic` via `POST /api/link/register`, which rotates the agent key without any additional proof.

**Fix**

* Store the key with DPAPI (`ProtectedData`, LocalMachine or a service account) or in the service’s LSA secret; never as plaintext JSON.
* ACL the directory/file to `SYSTEM`, `Administrators`, and the single account that runs CHIFA Pro/the service; remove `BUILTIN\Users`.
* Rotate every agent key now (admin API `POST /admin/pharmacies/{id}/agent-key`) and review `/api/link/devices` for unknown owner phones.
* Consider splitting the “run the agent” key from the “manage pairing/devices” key.

---

### C-04 — Auto-updates have no signature verification; the website teaches SmartScreen bypass

| | |
|---|---|
| **Severity** | Critical (RCE chain with C-01) |
| **Location** | `CHIFA Pro/Helpers/AppUpdater.cs:17,54,66-86,167-178`; `CHIFA Pro/Views/frmMain.cs:324`; `website/index.html:668` |
| **Status** | Verified |
| **CWE** | CWE-494, CWE-345 (insufficient verification of data authenticity) |

**Evidence**

```csharp
private const string UpdateFeedUrl = "https://nadirsmartapp.blob.core.windows.net/chifa-pro";
var mgr = new UpdateManager(UpdateFeedUrl);          // no signature/public-key options
...
mgr.ApplyUpdatesAndRestart(update.TargetFullRelease); // auto-applied
```

`frmMain_Load` calls `Updater.UpdateNowAsync()` on every startup; the hourly check downloads silently and offers only a restart. The website says: “Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires** puis **Exécuter quand même**” (`website/index.html:668`).

**Impact**

HTTPS + a same-container hash manifest are the only integrity controls. Combined with C-01 (or any blob/CDN compromise, or a MITM with a trusted certificate), this yields code execution on every pharmacy PC. The SmartScreen instruction conditions users to ignore the last line of defense.

**Fix**

* Code-sign the installer and all binaries; configure Velopack signing (`--signParams`/Authenticode) and verify the signer/public key in the app.
* Publish SHA-256 hashes and the signing certificate fingerprint on the site.
* Do not auto-apply at startup; require an explicit user action with version/changelog.
* Remove the SmartScreen bypass text; publish a signed installer so SmartScreen reputation can build.

---

## 3. High findings

### H-01 — Elevated PowerShell argument injection via the user-writable `CHIFA_OFFICINE_SERVER`

| | |
|---|---|
| **Severity** | High (argument injection into an elevated command; RCE path not proven) |
| **Location** | `CHIFA Pro/Mobile/AgentService.cs:86-98`, `CHIFA Pro/Helpers/XtraHelper.cs:324-328`, `CHIFA Pro/Helpers/DbConnectionRules.cs:17-44`, `CHIFA.Agent/install-agent.ps1:15-50` |
| **CWE** | CWE-88 (argument injection), CWE-78 |

**Evidence**

```csharp
var database = new NpgsqlConnectionStringBuilder(ChifaDb.ConString);
var folder = ... $" -ChifaFolder \"{AppSettings.Default.ChifaPath...}\"";
var start = new ProcessStartInfo("powershell.exe")
{
    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Source \"{ShippedDirectory}\" " +
                $"-ChifaHost \"{database.Host}\" -ChifaPort {database.Port}{folder}",
    UseShellExecute = true,
    Verb = "runas",                 // elevated
};
```

`database.Host` comes from the `CHIFA_OFFICINE_SERVER` **user** environment variable, which `XtraHelper.SetServerVariable` writes and `TryNormalizeHost` only rejects for `\`, `/` and whitespace. A crafted value can close the `-ChifaHost` quote and add arguments to the elevated `powershell.exe` command line.

**Verified limit:** PowerShell rejects a **duplicate** named parameter (`Cannot bind parameter because parameter 'Source' is specified more than once`). Since the app already passes `-Source`, the obvious “inject a second `-Source` to copy an attacker payload into Program Files” path does **not** work. The injection can still supply parameters the app did not pass (for example `-Uninstall`, which removes the service and `C:\Program Files\SmartCHIFA\Agent`) and can tamper with the elevated operation depending on the quoting. Treat it as a real command-line injection with at least a denial-of-service impact; the full RCE chain was not demonstrated.

**Impact**

A non-admin who controls the Windows session that runs SmartCHIFA can set the user environment variable and wait for the pharmacist/administrator to click “Installer le service” and accept UAC. At minimum they can make the elevated installer remove/replace the agent service; depending on the script’s parameter surface, the injected arguments may alter other elevated behavior. The command construction is unsafe regardless of the current payload.

**Fix**

* Never build a command line from configuration. Use `ProcessStartInfo.ArgumentList` (no string interpolation) and a fixed, signed script.
* Strictly validate the host against `^[A-Za-z0-9.-]+$` (or an IP) before any use.
* Remove `-Source`/`-Uninstall` from the script’s public parameters when invoked by the app, or verify the payload’s signature before copying.
* Do not read the DB host from a user-writable environment variable for an elevated operation.

---

### H-02 — Gateway rate limit is bypassable; no account lockout; origin reachable directly

| | |
|---|---|
| **Severity** | High (credential brute force; WAF bypass) |
| **Location** | `deploy/gateway/nginx-chifa-gateway.conf:9-12,32-46`, `CHIFA.Gateway/Program.cs:57-69,74-80`, `CHIFA.Gateway/Features/Auth/AuthEndpoints.cs:162-202` |
| **CWE** | CWE-307 (no lockout), CWE-290 (IP spoofing), CWE-693 |

**Evidence**

```nginx
map $http_cf_connecting_ip $chifa_gateway_client_ip {
    ""      $remote_addr;
    default $http_cf_connecting_ip;
}
...
proxy_set_header X-Forwarded-For $chifa_gateway_client_ip;
```

The gateway clears `KnownProxies`/`KnownIPNetworks` (`Program.cs:74-80`), so it trusts whatever `X-Forwarded-For` nginx sends. The nginx config has no `allow` list for Cloudflare ranges and no authenticated origin pull. The login limiter is per-IP, 10/min, with no per-account lockout.

**Impact**

An attacker who reaches the VPS IP directly (`curl -k https://<ip>/...`, the Cloudflare Origin CA certificate is not publicly trusted but can be ignored) can send a random `CF-Connecting-IP` per request. That bypasses the 10/min limit and Cloudflare’s WAF, enabling unlimited password guessing against mobile users (policy: 8+ chars, no lockout) and poisoning the per-IP usage/rate-limit data. Pairing codes remain infeasible to brute force (31⁸), but passwords are not.

**Fix**

* Firewall 443 to Cloudflare IP ranges only, or use Cloudflare Tunnel/Authenticated Origin Pulls.
* Use nginx `real_ip` with `set_real_ip_from` for the Cloudflare ranges and `real_ip_header CF-Connecting-IP`; do not trust the header from arbitrary clients.
* Add per-account lockout/backoff (e.g. 5 failures → 15 min) and alerting; consider a CAPTCHA after repeated failures.

---

### H-03 — Gateway admin master key persisted in `localStorage`, survives app logout

| | |
|---|---|
| **Severity** | High (platform-wide compromise) |
| **Location** | `CHIFA.Mobile/Admin/AdminApi.cs:14,22-51`; `CHIFA.Mobile/Session.cs:57-61`; `/console` is a public route |
| **CWE** | CWE-522, CWE-539 |

**Evidence**

```csharp
private const string StorageKey = "chifa.admin";
_key = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
await js.InvokeVoidAsync("localStorage.setItem", StorageKey, _key);
```

`Session.SignOutAsync` removes only `chifa.session`. The key is the `Gateway:AdminKey` master secret, which can create pharmacies/users and replace agent keys.

**Impact**

Anyone who later uses the same browser profile opens `/console` already authenticated as platform admin. A synced browser profile, a shared phone, a malicious extension, or any future XSS on the app origin can read it. It never expires and is not tied to a user.

**Fix**

* Keep the admin key in memory or `sessionStorage`, clear it on tab close and on app logout.
* Replace the shared master key with real admin accounts + MFA and short-lived tokens.
* Add a strict CSP and `Referrer-Policy` on `/console`.

---

### H-04 — Push notifications put patient names and amounts on the lock screen

| | |
|---|---|
| **Severity** | High (PHI disclosure) |
| **Location** | `CHIFA.Agent/AlertTracker.cs:99-101,159,236,250`; `CHIFA.Mobile/wwwroot/service-worker.js:9-19`; `service-worker.published.js:71-81` |
| **CWE** | CWE-359 (privacy violation), CWE-200 |

**Evidence**

The agent builds e.g. `"Patient suivi : BENALI Ahmed"` and `"{Montant} DA · 2 boîtes"`, and sends it as the notification `title`/`body`. The service worker renders the payload verbatim with `showNotification`. There is no privacy setting and no redaction.

**Impact**

Patient names, invoice amounts, bordereau numbers, and centre names are visible on the lock screen and persist in the notification centre. Pharmacy phones are often left on the counter; this bypasses the app’s own access-control screens.

**Fix**

* Default the notification to generic text (“Nouveau mouvement — ouvrir SmartCHIFA”); show details only after the app is unlocked.
* Add an explicit “Afficher les détails dans les notifications” setting, off by default.
* Consider sending a silent/data push and letting the app fetch details when opened.

---

### H-05 — Revocation does not apply to password sessions; logout is a no-op for them

| | |
|---|---|
| **Severity** | High (stale access to PHI) |
| **Location** | `CHIFA.Gateway/Features/Auth/AuthEndpoints.cs:100-108,118-143,194-201`; `GatewayOptions.cs:72-73` (`LifetimeHours` up to 720) |
| **CWE** | CWE-613 (insufficient session expiration), CWE-298 |

**Evidence**

```csharp
public static async Task RejectRevokedDeviceAsync(TokenValidatedContext context)
{
    if (!Guid.TryParse(context.Principal?.FindFirstValue(DeviceIdClaim), out var deviceId))
        return;                    // password-login tokens have no device_id
    ...
}
```

`LoginAsync` creates claims `sub`, `name`, `pharmacy_id` only. `LogoutAsync` revokes/deletes by `device_id`; for a password session it does nothing.

**Impact**

Deactivating or deleting a `MobileUser` (`IsActive = false`) does not invalidate its existing token; it keeps working until expiry (default 12 h, configurable up to 30 days). A stolen password-session token cannot be revoked by logout; “Se déconnecter” only clears the client. This is a direct PHI exposure window.

**Fix**

* Add a session/refresh-token row for password logins (or reuse `MobileDevice` with a synthetic device), set a `session_id` claim, and check `MobileUser.IsActive` + revocation on every request.
* Revoke on logout and on user deactivation.
* Use short access tokens (15–60 min) + refresh tokens.

---

### H-06 — License expiry/revocation can be dismissed and the app keeps running from the tray

| | |
|---|---|
| **Severity** | High (business control bypass) |
| **Location** | `CHIFA Pro/Helpers/LicenseGate.cs:196-204`; `CHIFA Pro/Views/frmMain.cs:448-456` |
| **CWE** | CWE-863 (incorrect authorization) |

**Evidence**

```csharp
// LicenseGate.HandleBackgroundResult
using var form = new LicenseForm(_client, startup: true);
if (form.ShowDialog(mainForm) != DialogResult.OK)
    mainForm.Close();
```

```csharp
// FrmMain_FormClosing
if (e.CloseReason == CloseReason.UserClosing)
{
    e.Cancel = true;          // Close() is turned into "minimize to tray"
    await MinimizeApp();
}
```

`Changed` is raised only when the status/expiry changes, and `RefreshInBackgroundAsync` runs once at startup. After the pharmacist closes the license dialog, the app is hidden in the tray, can be restored, and no further check re-asserts the revocation for the session.

**Impact**

A revoked or expired license only blocks the login dialog once; a long-running session (pharmacies keep the app open all day) continues to use every screen and the phone gateway (the gateway has its own check, but the desktop does not).

**Fix**

* Use a dedicated shutdown path (`Application.Exit()` / a flag checked by `FormClosing`) instead of `Close()`.
* Re-check periodically (e.g. hourly) and on tray restore; disable data access/phone agent while invalid.

---

### H-07 — Live database restore is reachable without admin rights or confirmation

| | |
|---|---|
| **Severity** | High (data loss) |
| **Location** | `CHIFA Pro/Views/ParametresUC.cs:196-211`; `CHIFA Pro/Helpers/DbChecker.cs:397-411,414-425` |
| **CWE** | CWE-862 (missing authorization), CWE-693 |

**Evidence**

```csharp
if (dialog.ShowDialog() == DialogResult.OK)
    await DbChecker.Restore(dialog.FileName);
...
await RunPgToolAsync(AppSettings.Default.ChifaRestore, $"""-c "{fileName}" """, ...);
```

The “PARAMÈTRES” screen is opened by `frmMain.cs:231-234` with no `AccessGuard.EnsureAccess`. There is no confirmation, no admin password, no pre-restore backup, and `-c` (clean) drops/recreates objects in the production database.

**Impact**

Any local user can overwrite the pharmacy’s live data with any `.backup` file, or leave it partially restored after a failure. Accidental clicks are also destructive.

**Fix**

* Require the admin password and an explicit typed confirmation.
* Take an automatic backup first, restore into a temporary database, validate it, then swap.
* Restrict restore to the server PC and to an allow-listed backup folder.

---

### H-08 — Auto-execution of `Lancer_Serveur.bat` from a discovered/writable `ChifaPath`

| | |
|---|---|
| **Severity** | High (local code execution/persistence) |
| **Location** | `CHIFA Pro/Helpers/DbChecker.cs:129-158,179-199,222-241`; `CHIFA Pro/Views/ParametresUC.cs:101` |
| **CWE** | CWE-426 (untrusted search path), CWE-94 |

**Evidence**

`EnsureConnectedAtStartup` scans `%USERPROFILE%\Desktop` and `%PUBLIC%\Desktop` for `*CHIFA*.lnk`, resolves the target, checks only that `CHIFA_OFFICINE_DB\bin\postgres.exe` and `Lancer_Serveur.bat` exist, then runs the `.bat` hidden with `UseShellExecute = true`. `ChifaPath` is also editable on the unprotected Paramètres screen.

**Impact**

A local attacker who can place a shortcut (own desktop, or public desktop with write rights) or edit HKCU gets their batch/EXE executed in the pharmacist’s session at the next start, without a prompt. This is a persistence/privilege-boundary issue on shared PCs.

**Fix**

* Do not auto-run a discovered path; ask for confirmation and show the resolved path.
* Require the folder to be under a trusted install root and owned by Administrators; verify a signature/manifest.
* Remove the free-text `ChifaPath` field or restrict it to the folder picker + admin check.

---

### H-09 — “Administrateur” screen protection is cosmetic and weak

| | |
|---|---|
| **Severity** | High (local access control) |
| **Location** | `CHIFA Pro/Helpers/AccessGuard.cs:20,29,31-34,36-42`; `CHIFA Pro/Views/LoginForm.cs:8-10`; `CHIFA Pro/Views/SecurityForm.cs:31-46`; `CHIFA Pro/Helpers/Settings/SettingsToRegistry.cs:8,22,48` |
| **CWE** | CWE-521 (weak password), CWE-307, CWE-732 |

**Evidence**

* Default password `0000` is printed on the login dialog until changed.
* Minimum length 4, no current-password check, no attempt limit, no timeout; `IsAdmin` stays true until explicit logout.
* `PasswordHash` and the “hidden” flags are ordinary `HKCU` values; any local process can replace the hash with its own PBKDF2 value or set `HideStatistics=0`.
* Only `StatisticsUc` and `BordereauxUc` are mapped in `ItemFor`; Settings/Users/Factures/Psychotropes are not protected.

**Impact**

The “admin” restriction protects nothing against the machine’s own users. A 4-digit password is brute-forceable by hand; a registry edit reveals hidden screens; a shared session stays unlocked. It creates a false sense of privacy for turnover/margins.

**Fix**

* Treat this as a convenience lock only and document it; do not claim security.
* If real protection is required: per-user app accounts (or Windows identity), server-side authorization, ACL-protected settings (DPAPI), strong password + lockout + auto-lock, and protect every sensitive view.

---

### H-10 — “Hidden” financial data leaks through other screens, notifications and the title bar

| | |
|---|---|
| **Severity** | High (control bypass) |
| **Location** | `CHIFA Pro/Views/frmMain.cs:104-107,300-306,493-511`; `CHIFA Pro/Views/FacturesUC.cs` (amount columns); `CHIFA Pro/Views/PsychotropesUc.cs:149-154`; `CHIFA Pro/Helpers/BordereauAlerts.cs:35-46` |
| **CWE** | CWE-863 |

**Evidence**

* `HomeMontant`/`HomeFactures`/`HomeMarge` only hide chart series (`HomeUc.ApplyAccess`); the `FACTURES` tile always opens `FacturesUc`, which shows `MontFact` and totals.
* `PsychotropesUc` sums `Montant` in the grid footer and is not in `AccessGuard.ItemFor`.
* `ShowBordereauxNotifications` displays messages containing `bord.Montant` / `bord.NmbrFact` regardless of `ProtectedItem.Bordereaux`.
* `ChangeTitle` keeps the license customer/expiry in the window title even when `ProtectedItem.License` is hidden.

**Impact**

A logged-out user sees turnover and bordereau amounts through paths the security screen claims to hide. The feature is not a reliable privacy control.

**Fix**

* Put `EnsureAccess` on every navigation path (or a navigation policy), and add `FacturesUc`/`PsychotropesUc`/`Settings`/`Users` to the protected map.
* Redact amounts at the DTO/service level for the non-admin session, not only in the grid.
* Suppress monetary notifications and the license text in the title when hidden.

---

### H-11 — A `?code=` link silently re-pairs an already-linked phone

| | |
|---|---|
| **Severity** | High (login CSRF / session overwrite) |
| **Location** | `CHIFA.Mobile/Pages/Login.razor:96-97,115-127,196-205`; `CHIFA.Mobile/Session.cs:41-45` |
| **CWE** | CWE-352 (CSRF-like), CWE-384 (session fixation) |

**Evidence**

```csharp
if (!string.IsNullOrWhiteSpace(CodeFromQr))
{
    _code = Format(CodeFromQr);
    if (IsComplete)
        await LinkAsync();          // no confirmation, no signed-in check first
    return;
}
if (Session.IsSignedIn)
    Nav.NavigateTo("");
```

`LinkAsync` → `Api.PairAsync` → `Session.SignInAsync`, which replaces `chifa.session` including the device token.

**Impact**

A pharmacist who taps `https://<gateway>/login?code=ABCD-2345` from a message (or scans an attacker’s QR) is immediately linked to the code owner’s pharmacy with the role the code creator chose. Their existing session/token is overwritten (denial of access to their own pharmacy), and if they then save patient contacts/notes, that PHI is stored in the attacker’s pharmacy context. It is also a one-click way to downgrade/upgrade the phone’s role.

**Fix**

* If a session exists, never auto-submit a URL/QR code: show the pharmacy name and ask “Replace the current link?”.
* Show the target pharmacy and role before pairing; require a deliberate tap.
* Use `replace: true` consistently and expire codes after one failed attempt.

---

### H-12 — Patient phone book and watchlist are writable by every local user

| | |
|---|---|
| **Severity** | High (PHI integrity) |
| **Location** | `CHIFA.Agent/SharedFile.cs:26-36`; `CHIFA.Agent/ContactStore.cs:17`; `CHIFA.Agent/WatchlistStore.cs:14` |
| **CWE** | CWE-732 |

**Evidence**

```csharp
security.AddAccessRule(new FileSystemAccessRule(
    new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
    FileSystemRights.Modify, AccessControlType.Allow));
```

This is applied to `contacts.json` and `watchlist.json` on every save.

**Impact**

Any local user can read, alter, or delete the pharmacist’s patient phone numbers, notes, favourites, and watch rules. Besides privacy, this enables fraud/social engineering (change a patient’s number to the attacker’s) and hides watch alerts. The folder itself also allows `BUILTIN\Users` to create files (`(CI)(WD,AD,…)`).

**Fix**

* ACL to `SYSTEM`, `Administrators`, and the service account only; expose reads/writes to CHIFA Pro through the service (or impersonation), not by opening the file to `Users`.
* Sign or hash the files if tamper evidence is needed.

---

## 4. Medium findings

### 4.1 Gateway, mobile and deployment

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-01** | Mobile detail pages reload and show a spinner **every 30 s**. `MainLayout` refreshes the status and calls `StateHasChanged`; `Detail<T>.OnParametersSetAsync` unconditionally calls `LoadAsync()`. | `CHIFA.Mobile/Components/Detail.cs:20`; `Layout/MainLayout.razor:151,163-182` | The patient/invoice/medicine page collapses to a loader and loses scroll every 30 s; one extra agent request per open page. Guard with a load-once flag or compare route parameters. |
| **M-02** | Device token is a permanent bearer credential stored in `localStorage`; it is never rotated, and the app has no CSP. | `Session.cs:12,63-64`; `Api.cs:263-277`; `AuthEndpoints.cs:95-96` | Any script on the origin (future XSS, extension) gets durable PHI access. Rotate the device token on each renewal, add CSP, shorten access-token lifetime. |
| **M-03** | Push lifecycle gaps: no `pushsubscriptionchange` handler; a 401 sign-out never unsubscribes; password sessions have no `DeviceId`, so the gateway cannot clean their subscription; `AlertPoller` includes `DeviceId == null`. | `service-worker.published.js:5-96`; `MainLayout.razor:247-248`; `Api.cs:280-288`; `Push/AlertPoller.cs:41-43` | Alerts silently stop after a browser rotation, or keep arriving after logout. Add the event + server cleanup + a `DeviceId` for password sessions. |
| **M-04** | Fixed full-screen overlays have no scrolling; long subscription-ended/guest screens clip the renewal/download buttons on small phones. | `wwwroot/css/app.css:625-647`; `Components/SubscriptionEnded.razor`; `GuestScreen.razor` | The paid-renewal path can be unreachable. Add `overflow-y:auto` and a max-height layout. |
| **M-05** | `Session.LoadAsync` catches only `JsonException`; a blocked `localStorage` (`SecurityError`/`JSException`) aborts startup before Blazor runs. | `Session.cs:28-39`; `Program.cs:15` | iOS “Block All Cookies”/restricted webviews stay on the loading screen. Catch JS exceptions and fall back to an in-memory session. |
| **M-06** | Contact/watchlist fetch failures silently hide the whole control. | `ContactCard.razor:117-124`; `WatchButton.razor:32-39` | A transient outage looks like “no phone number / not watched”; no retry. Show an error + retry. |
| **M-07** | `BordereauDetailPage` computes “Rejeté” as `MontGlobal - Virment` for **any** partial payment and hard-codes 5 DA FAE. | `Pages/BordereauDetailPage.razor:24-25,36` | An open/pending bordereau is mislabelled as a rejection, contradicting the list. Use the agent’s `MontantRejete`/status. |
| **M-08** | `LicenseRequestCard.SendAsIsAsync` can throw `NullReferenceException` when the stored contact has a null phone; the button is not gated by `IsComplete`. | `Components/LicenseRequestCard.razor:128,202-214` | The request is not sent and the global error bar appears. Validate before the call. |
| **M-09** | No CSP, frame protection, `Referrer-Policy` or `Permissions-Policy` on the PWA/website/gateway; `/login?code=…` carries a one-time capability in the URL. | `CHIFA.Mobile/wwwroot/index.html:3-33`; `deploy/website/nginx-smartchifa.conf:39-52`; `deploy/gateway/nginx-chifa-gateway.conf:32-46` | UI redressing of destructive/privileged actions, and referrer leakage of the pairing code on old browsers. Add `frame-ancestors 'none'`, HSTS, `Referrer-Policy: no-referrer`, and a CSP (hash the inline scripts). |
| **M-10** | Reviews are published immediately (`IsPublished = true`) with a free-text display name and city; moderation is a separate manual step. | `CHIFA.Gateway.Data/Review.cs:24`; `Review/ReviewEndpoints.cs:96-110`; `website/index.html:1072-1084` | Any subscriber can impersonate another pharmacy, spam, or manipulate the public rating. Default to unpublished or moderate before publishing. |
| **M-11** | Changing another phone between owner/staff is a one-tap action with no confirmation. | `Pages/Abonnement.razor:80-82,158-178` | A mistaken tap grants full turnover/margin access to an employee. Add a confirmation like the desktop form. |
| **M-12** | `?code`/`deviceName` are accepted as-is; the device name is client-controlled (truncated to 100) and shown in the pharmacist’s device list. | `AuthEndpoints.cs:61-76,154-160` | Cosmetic spoofing in the device list; encode/render is safe. Low impact, listed for completeness. |

### 4.2 Desktop privacy and access control

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-13** | `BordereauDto.StatutRejet` misclassifies null virements, open bordereaux and overpayments as “Rejet Partiel” (nullable comparisons). | `CHIFA.Services/Dtos/BordereauDto.cs:15,21,26-27` | Users chase nonexistent CNAS rejections. Treat `null`/`0`/open explicitly, and clamp negative rejections. |
| **M-14** | Facture/patient history with a null `NumAssure` queries `NumAssure == null && RangAd == null`, listing every anonymous/walk-in sale. | `FacturesUC.cs:80-83`; `TraitSpecUc.cs:39-43`; `frmTraitSpec.cs:29-33`; `ChifaService.cs:677-681` | Cross-patient confusion (amounts/dates of unrelated sales). Disable the history action when the key is null. |
| **M-15** | Any user can repoint the client to an arbitrary PostgreSQL host (unprotected Paramètres/startup dialog). | `ConnectionForm.cs:39,152-165`; `ParametresUC.cs:95-115`; `DbConnectionRules.cs:17-44` | Rogue server feeds fake data or captures the SCRAM login attempt; DoS. Require admin + allow-list of hosts. |
| **M-16** | Numeric settings are unvalidated; `Convert.ToInt32(null)` becomes 0 and a `FormatException` leaves the in-memory settings half-applied (path/server already changed) with no message. | `ParametresUC.cs:104-112,131-134` | Silent misconfiguration; a `MaxDays/MaxMontant/MaxNmbr` of 0 disables alerts. Validate ranges and show errors before saving. |
| **M-17** | Cross-thread `XtraMessageBox.Show` from grid-load continuations (`ConfigureAwait(false)`); only DB errors use the throttled `BeginInvoke` path. | `XtraHelper.cs:44,65-68,229-230` | Dialog ownership/ordering issues, possible DevExpress skinning exceptions. Marshal non-DB errors to the UI thread. |
| **M-18** | `FactureReportService` formats invoice amounts with `InvariantCulture` (`1,234.56`) while the UI uses fr-FR (`1 234,56`); the `DA` suffix is inconsistent; `RefreshReport()` is called twice; `Officine` is cached forever. | `FactureReportService.cs:15-42,56-59,80-86,112,136-139`; `FacturePreviewForm.cs:52,56-59` | Printed invoices look wrong/foreign and can show a stale pharmacy name. Use `fr-FR` and refresh the cache. |
| **M-19** | `CentersUc` save buttons do nothing because `SetOptions()` forces the grid read-only; `EndEdit()` writes nothing. | `CentersUC.cs:19-31`; `XtraHelper.cs:189-190` | Data edits silently lost. Enable editing for this grid or remove the buttons. |
| **M-20** | `RachatAnticipeUc` assigns `_rows` inside a cancellable load; a superseded period still overwrites it, and `Bind()`/summary use rows from the previous period. | `RachatAnticipeUc.cs:50-58,61-74` | Grid and summary disagree. Guard with the generation/cancellation token. |
| **M-21** | `PrevisionChroniquesUc` passes no token to `GetChronicForecastsAsync` (the token is checked only after the query) and is not reachable from any menu. | `PrevisionChroniquesUc.cs:55-67` | Dead screen; a cancelled navigation still runs a long query. Add the token and wire or remove the screen. |
| **M-22** | `MobileLink`’s 30 s watcher dies on `InvalidOperationException`; `Http.SendAsync` is never given a cancellation token; a malformed JSON response becomes a generic “Error” dialog. | `MobileLink.cs:107-121,136-152,218-256` | After one bad gateway URL/response, the in-app agent and license reporting stop permanently. Catch/log and restart the loop; pass a token; map `JsonException`. |
| **M-23** | “Quitter” in the startup connection dialog only closes the dialog; `frmMain_Load` returns with an empty main window, and X then hides it to the tray. | `ConnectionForm.cs:19-23`; `frmMain.cs:312-313,361-372` | The app appears broken/empty. Call `Application.Exit()` or close the main form with a non-cancelled reason. |
| **M-24** | `HomeUc` still queries weekly turnover/marge when all three figures are hidden; `ApplyAccess` indexes chart series/panes by name, so a designer rename crashes the home screen. | `HomeUc.cs:28-41,50-67,161-167` | Hidden data is still fetched/logged; a rename is a startup crash. Look up safely and skip the query when hidden. |
| **M-25** | “Réinitialiser” on Statistics sets `From` to `max(MinDate, Today-2y)`, not all-time; “Toutes” is the all-time view. | `StatisticsUc.cs:130-135,162-175` | Users believe they cleared the filter but still see two years. Rename or use `MinDate`. |
| **M-26** | The Bordereaux screen has no date filter and silently inherits the 2-year default `Period.From`. | `BorderauxUC.cs:13`; `Period.cs:10` | Closed bordereaux older than two years are invisible with no indication. Add a filter or an explicit “all” option. |
| **M-27** | Dashboard export uses `GetSelectedGrid()`/`GetSelectedChart()` with no `Dashboard` case, so it exports the (unloaded) bordereaux grid/chart. | `StatisticsUc.cs:592-655` | Empty/wrong dashboard exports. Add dashboard cases (`chartHourly`, top-products grid). |
| **M-28** | Dashboard period race: the debounced section load can run with the default 2-year period and mark the section loaded before the date editors are set; the immediate reload is then skipped. | `StatisticsUc.cs:188-213,272-279`; `NavigationService.cs:21-33` | KPIs computed over a different period than displayed. Invalidate the loaded sections after `LoadMaxAndMinDates` or force the reload. |
| **M-29** | CNAS KPI treats every centre not named CASNOS/AUTRE/MUTUELLE/MILITAIRE as CNAS. | `StatisticsUc.cs:505-516` | Private clinics/typos inflate the CNAS share; the printed verso classifies by code prefix instead. Use the same code/centre mapping. |
| **M-30** | `DeleteFactureAsync` leaves `FactureCm`/`DetailFactCm` rows (no callers today). | `ChifaService.cs:877-898` | Orphan CNAS contrôle-médical data if the method is ever used. Delete them in the same transaction. |
| **M-31** | `GetUsersAsync` projects the `DroitAcces` association, which is not a column; the users grid shows “Aucun” for everyone. | `ChifaService.cs:498-504`; `UsersUC.cs:15,21-33` | User-rights administration is blind. Load the rights explicitly (join) or remove the column. |

### 4.3 Data correctness (CHIFA.Services)

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-32** | `DetailFact → Medicament` is an INNER JOIN (association `CanBeNull=false`), so lines whose `num_enr` is absent from `medicament` disappear from invoice details, patient history, product stats, psychotropes and `SearchMedicamentsAsync`. | `ChifaService.cs:292,441,578,725`; `ScopeService.cs:220`; `PatientService.cs:182`; `StatisticsService.cs:451` | Under-reported sales and an incomplete **regulatory psychotrope register**. Use `LeftJoin` and fall back to `NumEnr` (as `LoadControlsMedicalAsync` already does). |
| **M-33** | `LoadHistoryAsync` sets `Majoration = MontMajFae` while every other path uses `MontMaj`. | `ChifaService.cs:693` vs `176,314` | The same invoice shows different majorations in the factures grid and the patient history/phone. Use `MontMaj`. |
| **M-34** | Margin formulas differ by screen: `ThisWeekStat` = `Montant (TTC) / 6`; `DailyStat/Weekly/Monthly/Yearly/Bord` = `MontOff / 6`; `ClientsStat` = `MantFact / 6`; `ProductStat` = `Total / 6`. | `ThisWeekStat.cs:11`; `DailyStat.cs:19`; `WeeklyStat.cs:31`; `MonthlyStat.cs:22`; `YearlyStat.cs:22`; `BordStatDto.cs:25`; `ClientsStat.cs:16`; `ProductStat.cs:22` | The home chart and the “jours” statistics tab show different margins for the same day; financial decisions are inconsistent. Define one formula (and document that it is an estimate). |
| **M-35** | Grouping by nullable/empty `CodeDci` merges all OTC/unreimbursed medicines into one row (`first = items[0]`). | `ChifaService.cs:457,597,740` | Patient consumption/history hides medicines and shows a misleading combined history. Fall back to `NumEnr` (`EarlyRefillService` already does). |
| **M-36** | Chronic forecast uses one arbitrary latest detail line for duration/date; `Duree <= 0` becomes 30 days regardless of other chronic lines. | `ScopeService.cs:309-335` | Wrong refill reminders (too early/late). Use the earliest next refill across chronic lines per DCI. |
| **M-37** | `DateFinDroit` is `MAX(COALESCE(benef, assure))` in the list but the latest facture’s `benef ?? assure` in the detail. | `ChifaService.cs:204` vs `PatientService.cs:116-122` | The same patient shows different end-of-rights dates. Compute both from the latest facture. |
| **M-38** | `GetMedicObsAsync` with a null/empty code becomes `WHERE TRUE` and returns the first medicine’s observation. | `ChifaService.cs:394-401`; `NomenclaturUC.cs:25-26` | Wrong observation displayed. Return null for an empty code. |
| **M-39** | `GetBordereauAsync` totals include only factures with `DateFact != null` (via `SetPeriod`), while the grid totals (`FactureTotals`) include null-dated ones. | `ChifaService.cs:105-117,128` | A bordereau with null-dated factures shows different counts/amounts on the detail and list. Use one source. |
| **M-40** | `TraitSpec2.Historic` is assigned `null!` when there is one item, but the property is non-nullable with `[]`. | `ChifaService.cs:762-773`; `TraitSpec2.cs:9` | Any consumer iterating `Historic` gets an NRE. Return `[]`. |
| **M-41** | `ControleMedicalDto.Decision` treats `QteAccord = 0` but the field is nullable; `(null, >0)` falls through to “—”. | `ControleMedicalDto.cs:71-77` | A rejected line can display as “—”. Treat null as 0. |
| **M-42** | “Traitement spécial” filters use three different thresholds and `PatientsWithTraitSpecAsync` applies the one-year limit only to the high-price branch. | `ChifaService.cs:155,408,438,712,786-787`; `MedicalThresholds.cs:7-9` | The same patient appears on one screen and not another; detail pages can be empty. Define one predicate. |
| **M-43** | `Period.EndExclusive` throws for `To = DateTime.MaxValue`; phone `StatsQuery`/period accepts arbitrary dates. | `Period.cs:19` | 500/424 for an extreme but valid input. Clamp. |
| **M-44** | `StatisticsService.GetStatsAsync("mois")` builds `new DateTime(year, Math.Max(1, month), 1)` from parsed strings; `MonthlyStat` uses `int.Parse` on empty strings. | `StatisticsService.cs:166-174`; `MonthlyStat.cs:5` | Corrupt data/edge rows throw `ArgumentOutOfRangeException`/`FormatException`. Validate 1–12/1–9999. |
| **M-45** | `BordStatDto.Jours` subtracts timestamps without `.Date`, so a bordereau spanning midnight by a few hours counts one day too many/few. | `BordStatDto.cs:19` | Per-day amounts are slightly wrong. Use `.Date` (as Weekly/Monthly do). |
| **M-46** | `WeeklyStat.StartDate` and `FactureDto.Time` use the current culture; under a non-Gregorian process culture the “ISO” string is Hijri while the phone parses Gregorian. | `StatisticsService.cs:357`; `FactureDto.cs:23` | Wrong dates on the phone if the process culture changes. Use invariant. |

### 4.4 Performance, scale and reliability

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-47** | `GetAllFacturesAsync` loads every facture of the period (default 1–2 years) into the grid, with two correlated `EXISTS` subqueries per row. | `ChifaService.cs:148-190`; `FacturesUC.cs:94-135` | 10⁴–10⁵ rows on a busy pharmacy → UI freezes/OOM and a slow DB. Page the grid (the phone already does) or cap the period. |
| **M-48** | `FactureTotals` is a `GROUP BY num_bord` over **all** factures; `BordereauxInPeriod` never passes the bordereau numbers, unlike `ScopeService`. | `ChifaService.cs:58-61,126-146` | Every bordereaux page/list aggregates the full facture history. Pass `numBords` and add an index. |
| **M-49** | `SearchPatientsAsync` joins the filtered beneficiaries with a subquery that groups **all** factures. | `PatientService.cs:32-49` | Every patient search (including live phone search) scans the full facture table. Filter the factures by the matched patients first. |
| **M-50** | Patient detail opens the outer `ChifaDb` plus `LoadConsumptionAsync` and `LoadHistoryAsync` connections (3 simultaneously); `LoadHistoryAsync` reads the full history before `Take(30)`. | `PatientService.cs:124-146`; `ChifaService.cs:573,679` | Exhausts the desktop pool (20) under a few concurrent requests and wastes I/O. Load with one connection and `Take(30)` in SQL. |
| **M-51** | Long service methods take no `CancellationToken` (patient search/detail, rejets, forecasts, recent factures, stats, medics, controls, etc.). | `PatientService.cs:17,71,154,206,293,328`; `ScopeService.cs:12,27,56,70,286,361,414,427`; `ChifaService.cs:368,513,632,703,781`; `StatisticsService.cs:114,152` | “Latest load wins” and screen-close cancellation do not stop these queries; they keep holding connections. Thread the token through. |
| **M-52** | Statistics materialize all clients/products/bordereaux before truncating (`MaxRows`), and `"bordereaux"` has no cap at all. | `StatisticsService.cs:147,201-217,225-255,396-469` | A phone owner can ask for years of data and cause a memory/CPU spike. Cap in SQL and validate the range. |
| **M-53** | `Coverage.LoadAsync(db, null)` groups all factures for all patients, and `GetBeneficiaresAsync` then loads every beneficiary. | `Coverage.cs:56-99`; `ChifaService.cs:192-256` | The Assures screen is O(all history + all patients). Page or restrict to recent patients. |
| **M-54** | `LoadControlsMedicalAsync` loads every CM facture and every CM line into memory (`ToList`) before the grid. | `ChifaService.cs:632-675` | Multi-year CM history can be huge. Page by date. |
| **M-55** | Shared mutable `Period` on `ChifaService`/`ScopeService`/`StatisticsService`, plus static settable `Period.MinDate/MaxDate`, plus non-thread-safe `Instance => _instance ??= new()`. | `ChifaService.cs:8-12`; `ScopeService.cs:7-10`; `StatisticsService.cs:7-10`; `Period.cs:21-22` | Two screens can change each other’s date filter; parallel callers can create two singletons. Make the period a parameter and use `Lazy<T>`/`static readonly`. |

### 4.5 Testing

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-56** | The gateway fixture shares one in-memory SQLite connection with background services (`AlertPoller`, `PhoneActivityFlusher`); concurrent access intermittently throws `SQLite Error 5: database is locked`. | `CHIFA.Tests/Gateway/GatewayFixture.cs:36,59-64` | Test suite is flaky: 3 of 4 full runs had one failure (Alerts ×2, Staff totals ×1). Use a file-backed/temp SQLite DB with a connection per context, or disable background services in tests. |
| **M-57** | The fixture binds to `http://localhost:5000` despite `UseKestrel(0)` on machines where that port is in the excluded range; tests then fail before any assertion. | `GatewayFixture.cs:66-67` | Local/CI runs can fail with `WSAEACCES` (10013). Set `ASPNETCORE_URLS=http://127.0.0.1:0` or fix the fixture. |

### 4.6 Additional hardening

| ID | Finding | Location | Impact / fix |
|---|---|---|---|
| **M-58** | Staff field hiding is a **denylist** of three property names (`montantTotal`, `montantMoyenHabituel`, `montant`). Any new sensitive field added to a patient/medicine DTO is exposed to employee phones by default. Per-invoice amounts remain visible by design, so staff can still sum turnover from `/factures/recent` or a patient’s facture list. | `CHIFA.Gateway/Features/Officine/OfficineEndpoints.cs:84-93`; `Features/Agents/AgentInvoker.cs:15-32`; `CHIFA.Tests/Gateway/RoleTests.cs:96-102` | Future data leak and a weak “no turnover for employees” guarantee. Prefer an allowlist/owner-only DTO or an annotation, and decide explicitly whether per-invoice amounts may be aggregated. |
| **M-59** | Any authenticated phone (including staff) can call `POST /api/push/test` in a loop with a known endpoint; there is no rate limit or owner check. | `CHIFA.Gateway/Features/Push/PushEndpoints.cs:60-73` | Notification spam / battery drain on the pharmacist’s phone. Rate-limit and require owner. |
| **M-60** | The gateway adds `X-Robots-Tag`/`Cache-Control` for HTML but sets no `Cache-Control: no-store` on authenticated API responses. | `CHIFA.Gateway/Program.cs:118-134`; `Features/Officine/OfficineEndpoints.cs` | PHI could be retained by browser/proxy caches. Set `Cache-Control: no-store` (and `Pragma: no-cache`) on `/api` and `/admin` responses. |
| **M-61** | Password-based `MobileUser` accounts have **no role**; `GetDeviceRole()` defaults to `Owner`, and `LoginAsync` issues no `device_role` claim. An employee account created by the admin API therefore sees turnover, margins, bordereaux, payments and device management. | `CHIFA.Gateway.Data/MobileUser.cs`; `Features/Auth/DeviceRoleClaims.cs:16`; `Features/Auth/AuthEndpoints.cs:194-201`; `Features/Admin/AdminEndpoints.cs:86-113` | The owner/staff separation is bypassed for password accounts. Add a role column to `MobileUser` (default staff), issue the claim, and filter `AlertPoller` accordingly; or restrict password login to the pharmacist. |

---

## 5. Low findings

| ID | Finding | Location | Note |
|---|---|---|---|
| L-01 | Balloon notification title/body are swapped, so the long bordereau message is truncated and the body is just “SmartCHIFA”. | `frmMain.cs:506-517` | Swap the arguments. |
| L-02 | “Aperçu Facture” and “Imprimer Facture” both call `PrintFactureAsync(avecMajoration: true)`; the non-majorated invoice is unreachable. | `FacturesUC.cs:41-45` | Use the second flag or remove one button. |
| L-03 | Invoice amounts use invariant culture (`1,234.56`) while the UI is fr-FR. | `FactureReportService.cs` | Covered by M-18. |
| L-04 | `FacturePreviewForm` calls `RefreshReport()` before `ShowDialog()` and again on `Load`; `Officine` is cached forever. | `FacturePreviewForm.cs:52,56-59`; `FactureReportService.cs:15-42` | Double render; stale name/address. |
| L-05 | `NomenclaturUC` fires a DB query per focus change with no cancellation; the last reply wins, so the observation can belong to the previous medicine. | `NomenclaturUC.cs:21-32` | Debounce/cancel. |
| L-06 | `DateFilter.SetUpAsync` adds `EditValueChanged` handlers every time it runs and never removes them. | `DateFilter.cs:21-52` | Duplicate loads on handle recreation. |
| L-07 | `XtraHelper.ListAllDevicesOnLocalNetwork` creates 254 `Ping` objects in parallel and never disposes them. | `XtraHelper.cs:282-313` | Handle exhaustion on repeated scans. |
| L-08 | `LicenseForm.ShowState` slices `_client.MachineId` from `Prefix.Length`, which can throw if the id is shorter than `"site-"`. | `LicenseForm.cs:96-98` | Guard length. |
| L-09 | `CloseHiddenTabs` only checks direct children of a tab page; a protected view nested in a container will not be closed on logout. | `frmMain.cs:112-124` | Recurse or use a marker interface. |
| L-10 | Password login navigates to `""` without `replace: true`, leaving `/login` in history; Back bounces. | `Login.razor:224` | Use `replace: true`. |
| L-11 | “Afficher plus” has no in-flight guard; two taps request the same `skip` and append the page twice. | `PagedPage.cs:38-63`; `Patients.razor`; `Medicaments.razor` | Disable while `Loading`. |
| L-12 | If `UnsubscribePushAsync` throws after the browser unsubscribed, the page still shows “Activées”. | `Notifications.razor:184-193` | Set the state in `finally`. |
| L-13 | A malformed QR `?code=%ZZ` throws `UriFormatException` inside `tick()`, which stops the scan loop and leaves the camera on. | `Login.razor:182-183`; `index.html:213` | Catch and show “QR invalide”. |
| L-14 | CHIFA’s 1900 sentinel dates are not filtered on patient/invoice screens. | `PatientPage.razor:28,41`; `FactureDetail.razor:27` | Show “—”. |
| L-15 | A new pharmacy with no sales gets a red “Aucune donnée” error on Home. | `RecentDays.razor:51-55` | Use an empty state. |
| L-16 | Drawer is off-screen but still tabbable; chart bars use `role="listitem"` on buttons; sortable `<th>`/clickable `<tr>` are not keyboard accessible; search input has no accessible name. | `MainLayout.razor:9-48`; `app.css:167-180`; `BarChart.razor:8`; `ConsolePharmacies.razor:26,35`; `SearchBox.razor:5` | Add `inert`, roles, labels, keyboard handlers. |
| L-17 | `GetBordereauAsync`/`GetPatientAsync`/`GetAllFacturesAsync` may load null-dated factures inconsistently. | `ChifaService.cs` | Covered by M-39. |
| L-18 | `AppSettings`/`SecuritySettings` are stored in HKCU; any local process can read/modify them. | `SettingsToRegistry.cs:8,22,48` | Part of H-09. |
| L-19 | `FactureDto.Time` uses `ToShortTimeString()` (culture/time format). | `FactureDto.cs:23` | Use invariant/24 h. |
| L-20 | `WeeklyStat.StartDate` is a `yyyy-MM-dd` string in current culture. | `StatisticsService.cs:357` | Covered by M-46. |
| L-21 | `BordereauDto.StatutRejet`/`RejetDto` use different tolerance/status rules (desktop grid vs phone). | `BordereauDto.cs`; `RejetDto.cs` | Unify. |
| L-22 | `ReviewEndpoints`/website: reviews are fetched client-side and never appear in the initial HTML/JSON-LD; the AR page announces French rating labels. | `website/index.html:1057-1091`; `ar/index.html` | SEO/localization. |
| L-23 | `PharmacyLicenseId` is a deterministic SHA-256 of the low-entropy `CodePs`; if the licensing server treats it as proof of site identity, it is guessable. | `PharmacyLicenseId.cs:21-22` | Confirm server-side checks; do not use it as a secret. |
| L-24 | `AllowedHosts: "*"` and no HTTPS redirection/HSTS in the gateway app itself (nginx handles TLS). | `CHIFA.Gateway/appsettings.json`; `Program.cs` | Defense in depth. |
| L-25 | `Watchlist` JSON with `"patients": null` (or `medicaments: null`) makes `WatchlistStore.Normalize`/`IsEmpty` throw `NullReferenceException`, surfaced as a generic agent error. | `CHIFA.Contract/AgentProtocol.cs:83-96`; `CHIFA.Agent/WatchlistStore.cs:54-69` | Tolerate null arrays (`?? []`). |
| L-26 | The agent-key authentication handler accepts the key from `?access_token=` for **all** requests, not only WebSocket upgrades. | `CHIFA.Gateway/Features/Agents/AgentKeyAuthenticationHandler.cs:40-48` | Keys can leak into nginx access logs, browser history, and referrers. Restrict query-string keys to `/hubs/agent` upgrades. |

---

## 6. What was checked and found sound

* **Licence verification**: `LicenseTokens.Verify` uses ECDSA P-256/SHA-256 over the full `SL1.payload` input, checks product, format version, expiry and offline window; the public key is pinned. Both the gateway and the app verify it.
* **Token storage**: agent keys, device tokens and pairing codes are stored as SHA-256 hashes (`AgentKeys.Hash`); the raw values are only returned once.
* **Tenant scoping**: every phone query derives `pharmacy_id` from the JWT/agent key, never from the request; `RequireOwner` is enforced server-side; staff-hidden fields are stripped in the gateway before the phone sees them.
* **SQL injection**: all raw SQL is parameterized (`ColumnsSql`, `unnest(@s)`); LinqToDB builds parameterized predicates. No injection path found.
* **XSS**: no `MarkupString`/`innerHTML`/`eval` with user data in the PWA; the website uses `textContent` for reviews. `tel:`/`sms:` links are built only from validated Algerian numbers.
* **CSRF**: bearer tokens in an `Authorization` header, no cookie auth, JSON bodies.
* **Pairing code entropy**: 8 characters from a 31-symbol alphabet (≈ 8.5 × 10¹¹), single use, 10-minute TTL, rate-limited.
* **Unit/integration suite**: **368 tests**; all pass on a clean run, but 3 of 4 full runs had one flaky failure traced to SQLite `database is locked` (M-56). No product assertion failed.

---

## 7. Remediation roadmap

### Now (P0, 24–72 h)

1. **Rotate the Azure storage key and SAS**; purge from git history; move to CI secrets; enable versioning/immutability.
2. **Rotate the PostgreSQL password** on all installations; remove the default from `CHIFA2.Data`; enforce `scram-sha-256` + firewall/VPN + TLS.
3. **Rotate all agent keys**; ACL `%ProgramData%\SmartCHIFA` to SYSTEM/Administrators only; review `/api/link/devices` for unknown owner phones.
4. **Sign the installer/updates** and verify the signer in the app; stop auto-applying at startup; remove the SmartScreen bypass advice.
5. **Restrict the gateway origin** to Cloudflare ranges (or authenticated origin pulls) and add per-account lockout.

### This week (P1)

6. Fix H-05 (session revocation for password logins) and H-06 (license enforcement).
7. Move the admin key out of `localStorage`; clear it on logout; add admin accounts/MFA.
8. Make push notifications generic by default (H-04).
9. Add confirmation/authorization to `pg_restore` (H-07) and to `?code=` re-pairing (H-11).
10. Protect `contacts.json`/`watchlist.json` and the Paramètres/Settings screens (H-09/H-12).
11. Fix the elevated PowerShell command line (H-01) and the `ChifaPath` auto-run (H-08).

### This month (P2)

12. Fix the financial-calculation bugs (M-13, M-32–M-37, M-45–M-46) and add regression tests with known invoices.
13. Fix the data-access bugs (M-14, M-31, M-38–M-42) and the mobile reload/push lifecycle (M-01–M-07).
14. Add paging/cancellation/indexes (M-47–M-54); set a query budget and test on a multi-year database.
15. Add CSP/security headers (M-09) and the accessibility fixes (L-16).
16. Fix the flaky test fixture (M-56/M-57) so the suite can gate releases.

---

## 8. Appendix — verification notes

**Commands used**

```powershell
# Full non-DB test suite (368 tests)
$env:ASPNETCORE_URLS="http://127.0.0.1:5199"
dotnet test "CHIFA.Tests\CHIFA.Tests.csproj" --filter "Category!=DbFunctional&Category!=Perf" -c Debug
```

**Runtime checks**

* `icacls C:\ProgramData\SmartCHIFA\mobile.json` → `BUILTIN\Users:(I)(RX)`; the file contains `Agent.GatewayUrl` and a 43-character `Agent.AgentKey` (value not reproduced here).
* `strings` on `CHIFA2.Data 4.8.24` (all TFMs) → `User Id=pharm; Password=<redacted-default>; Database=CHIFA_OFFICINE`.
* Route check: the desktop license-request route is `/api/link/license-request` and the phone route is `/api/license-request`; they are distinct (an earlier suspected ambiguous match was disproved by a minimal repro and the passing `LicenseRequestTests`).

**Severity definitions**

* **Critical** — direct compromise of many installations, or unauthenticated PHI/RCE.
* **High** — PHI disclosure or privilege escalation within a pharmacy, or a bypass of a stated control.
* **Medium** — limited disclosure, data corruption, financial miscalculation, or a reliability/scale defect with customer impact.
* **Low** — cosmetic, edge-case, accessibility or hardening item.

**Limitations**

* No live production database, license server, Azure account or Cloudflare configuration was accessed; findings that depend on them are marked as deployment-dependent.
* The CHIFA2.Data connection string was read from the packaged DLL; whether a given installation overrides it was not checked on customer machines.
* The `DroitAcces`/LinqToDB behavior (M-31) and the Blazor parent-render behavior behind M-01 are based on static analysis; both have clear code evidence but should be confirmed with a quick runtime test.
* Secrets in this report are redacted; the originals remain in the working tree/history until rotated and purged.
