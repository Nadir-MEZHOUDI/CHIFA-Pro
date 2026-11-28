# Visual quality audit runner

Run from this directory with Node.js 20+ and a .NET 10 SDK available for publishing.
The runner serves an actual published Blazor WASM PWA on an ephemeral loopback port.
The API responses are synthetic fixtures; no live pharmacy, gateway, credentials,
or patient database is contacted. Each screenshot gets a fresh browser context.

```powershell
npm ci
npx playwright install chromium firefox webkit
# From the repository root, before editing product files:
dotnet publish CHIFA.Mobile/CHIFA.Mobile.csproj -c Release -o artifacts/visual-quality/before
# After edits:
dotnet publish CHIFA.Mobile/CHIFA.Mobile.csproj -c Release -o artifacts/visual-quality/after
# From tools/visual-quality:
node audit.mjs before
node audit.mjs after
$env:ENGINES = 'firefox,webkit'
node audit.mjs before
node audit.mjs after
Remove-Item Env:ENGINES
$env:PROBES_ONLY = '1'
node audit.mjs before
node audit.mjs after
Remove-Item Env:PROBES_ONLY
```

Outputs: `docs/visual-quality/{before,after}`. The optional third argument overrides
the published `wwwroot` directory. Publish snapshots under `artifacts` are ignored
by Git; baseline screenshots and computed styles are retained under `docs`.
To recreate this audit's baseline, publish commit
`e7f29ae2337b917870b8d09eb3408362cb296a9c` in a separate checkout. Publishing today's
modified source as `before` will not recreate the historical baseline.

Use the **same browser executable** for paired captures. This audit used Chromium
149.0.7827.55 for that purpose, via an already installed Playwright browser:

```powershell
$env:CHROMIUM_PATH = "$env:LOCALAPPDATA/ms-playwright/chromium-1228/chrome-win64/chrome.exe"
```

Omit `CHROMIUM_PATH` to use the browser bundled with the pinned Playwright version.
Cross-browser captures use its Firefox and WebKit builds. Modern browser versions
and operating systems can rasterize glyphs differently; pixel equality across them
is not an acceptance criterion.

The normal matrix covers 44 Chromium captures per phase plus 16 Firefox/WebKit
captures per phase. The `after` run fails on page-wide horizontal overflow,
uncaught page errors, detected WCAG violations in the axe sample, or an undersized
visible PNG source. PNG intrinsic sizes come from IHDR, because `srcset` adjusts
the browser's `naturalWidth` to CSS-density units. Computed-style logs intentionally
retain children extending outside **local** horizontal scrollers; these are not
page-wide overflow failures.

`probes.mjs` additionally exercises keyboard navigation, Escape focus restoration,
pairing-code input, pinch zoom, a 200% browser font preference, forced colors,
short-screen offline scrolling, and real versioned worker replacement. The update
probe derives a second integrity-consistent release in ignored artifacts by adding
a CSS comment and changing its hash and the manifest/worker version. It never
modifies product files or injects replacement content into the service-worker cache.

The native standalone media emulation attempt is recorded as unsupported when the
browser reports `false`; it is not counted as a successful installed-PWA test.
Physical phone safe areas, native Windows display changes, and device GPU behavior
require the manual checks in `VISUAL_QUALITY_AUDIT.md`.
