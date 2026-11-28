# Visual fidelity and High-DPI rendering audit

**Date:** 28–29 November 2026 (Africa/Algiers)  
**Application:** `CHIFA.Mobile`, the Blazor WebAssembly PWA served by `CHIFA.Gateway`  
**Baseline:** `e7f29ae2337b917870b8d09eb3408362cb296a9c`, published before product edits  
**Method:** source inspection, actual published WASM execution, Playwright device-scale captures, computed styles, Chromium platform-font inspection, font-table inspection, axe-core, keyboard and service-worker probes.

## Outcome

The app already had a correct viewport, local variable Latin WOFF2 fonts, vector icons,
and DOM-based charts. There was no application-wide CSS zoom or permanent content
scale to remove. The fixes address verified contrast, Arabic fallback, raster sizing,
keyboard visibility, enlarged-text layout, offline scrolling, and update coordination.

- 44 paired Chromium scenarios per phase; DPR 1, 2 and 3 on both desktop and mobile viewports.
- 16 additional Firefox/WebKit scenarios per phase. **120 matrix screenshots** across both phases.
- No page-wide horizontal overflow or uncaught page errors in the final matrix.
- The 12 sampled axe checks went from **9 contrast findings / 12 affected-node occurrences** to **zero detected violations**. These are automated sample results, not a declaration of full WCAG conformance; contrast checks with complex backgrounds remain flagged for manual review.
- Browser font preference: the original root stayed at 15px when the browser default doubled; the fixed root becomes 30px. Cards reflow; navigation and charts scroll locally when their readable widths exceed the viewport.
- General form inputs retain a 16px floor for mobile focus behavior and grow with the user's preferred font size; the enlarged-credentials probe verifies 16px before / 30px after.
- Real published-worker replacement passes: an active pairing input survives the update offer, explicit activation loads the next CSS/font snapshot, and the previous offline cache is removed.

**Coverage limit:** browser viewport/DPR emulation is not a physical display or phone test. Native Windows scaling changes, installed iOS/Android standalone chrome, physical cutouts, and GPU/scroll performance still need device validation.

## Findings and fixes

| Area | Evidence and root cause | Change / disposition |
| --- | --- | --- |
| Viewport | `width=device-width, initial-scale=1.0, viewport-fit=cover`; no maximum scale or user zoom restriction. | Preserved. Pinch-zoom probe reports `visualViewport.scale = 2`. |
| Responsive layout | Normal 320–1920 CSS-pixel viewports had no page-wide overflow. The fixed 15px root ignored a 200% browser font preference. Dense fixed tracks and labels collided when that preference was honored. | Root uses 93.75% of the browser default, preserving the existing 15px appearance at the usual 16px default. Flexible minimum tracks, wrapping headers/details, bounded inputs, and numeric wrapping accommodate larger text. |
| Insets / short screens | Only top/bottom safe-area insets were handled consistently. At 320×320 the offline retry button ended at y=524, outside the viewport, and its fixed overlay could not scroll. | Added left/right safe-area padding and overlay scrolling. The retry button can now be scrolled to y=229.75–277 inside the 320px viewport. Actual nonzero cutout insets need a physical-device check. |
| Zoom / rasterization | No CSS `zoom`, `translateZ(0)`, global scale, or `will-change` was found. Fractional rectangles came from normal flex/grid and rem geometry. Two permanent elements were centered with `translate(-50%)`: the update banner (`width: max-content`) and the QR scanner frame (`min(68vw, 280px)`). An odd width puts them on half a pixel. | No pixel-snapping script or DPR-based page scaling was added. Banner and scanner frame are now centered by layout (`left/right: 0; margin-inline: auto`): computed `transform: none`, equal left/right offsets at 361/390/391 px, scanner center unchanged at 42%. Drawer translation, loading rotation and brief press feedback keep their transforms. |
| Font rendering | A global `-webkit-font-smoothing: antialiased` override forced a platform-specific policy. | Removed the override; browser/OS rasterization defaults apply. This does not claim a Windows sharpness gain from that property. No global smoothing or synthetic-font prohibition was added. |
| Latin typography | Manrope has real variable weights 200–800. Bricolage Grotesque has weights 200–800 and optical sizes 12–96. Existing CSS requests supported weight ranges; neither file contains Arabic. | Retained existing Latin typography, `font-display: swap`, and the Manrope preload. Added tabular numeric figures to main financial values. |
| Arabic typography | Chromium reported Tahoma for Arabic glyphs in the welcome heading, mixed with Segoe UI Black: weight 800 selects Segoe UI Black on Windows, which has no Arabic. The CSS listed Noto Sans Arabic after platform fonts, without bundling it, so output depended on each OS. | Bundled a shaping-preserving Noto Sans Arabic WOFF2 subset, real weights 400–800, normal width, with Arabic Unicode coverage. Arabic selectors prefer it, then Manrope for the Latin brand name, spaces and punctuation the Arabic subset does not cover. CDP now reports only web fonts on both Arabic lines (Noto Sans Arabic + Manrope/Bricolage), no Tahoma or Segoe UI. |
| Text contrast | White on light-theme primary buttons: 4.42:1. White on dark-theme primary/active chips: 3.28:1. Welcome brand word: 2.98:1 at large bold size. A positive delta on a tinted tile: 4.46:1. | Darkened the filled primary token to `#0e7a40` (white text 5.42:1), used the semantic primary color for the welcome brand word, and darkened the light-theme positive token. All detected sampled failures are resolved. Review pass: the favourite (star) button in its "on" state used `#c07a10` on a 16% amber tint, 3.1:1; it now uses the semantic `--warn` token, 4.83:1 light / 6.9:1 dark. |
| Input visibility | Pairing placeholder used the decorative border color: `#e7e3d9` on white, 1.28:1. Field boundaries used the same faint token. | Placeholder now uses the muted text token, 6.24:1 on white. Dedicated field borders achieve 3.94:1 on white / 3.58:1 on the light page, and 4.66:1 on the dark surface. |
| Raster assets | Welcome logo displayed at 88 CSS px, sourced from 192×192. At DPR 3 it needs at least 264 source pixels. | `srcset="icon-192.png 192w, logo-264.webp 264w"`, `sizes="88px"`, explicit intrinsic dimensions. `logo-264.webp` is a Lanczos downscale of `icon-512.png`, near-lossless WebP, 52,642 bytes (PSNR 50.2 dB against a lossless PNG; a 256-color PNG at 20 KB banded visibly). It replaces a first draft that sent every DPR > 2.2 phone the 305 KB `icon-512.png`. Verified: DPR 3 loads `logo-264.webp`, DPR 1 keeps `icon-192.png`. `.webp` is not in the worker precache list, so only high-DPR phones fetch it, on demand. Smaller 36/40px logos already have sufficient 192px sources. |
| SVG | Navigation icons use a 24-unit `viewBox` with 2px strokes, but the global rule drew them at **22px** (scale 0.917). Strokes then fall on half pixels at every integer DPR: at DPR 1 the top and bottom lines of the menu icon smear over two grey rows while the middle one is crisp ([menu before ×8](docs/visual-quality/icon-grid/before-menu-dpr1-x8.png), [sidebar before ×5](docs/visual-quality/icon-grid/before-sidebar-dpr1-x5.png)). QR codes use a vector path and `shape-rendering="crispEdges"`. | Default icon size is now 24px, the icons' own grid, so horizontal and vertical strokes cover whole device pixels at DPR 1, 2 and 3 ([menu after ×8](docs/visual-quality/icon-grid/after-menu-dpr1-x8.png), [sidebar after ×5](docs/visual-quality/icon-grid/after-sidebar-dpr1-x5.png)). Same for the menu and scan buttons. Explicitly smaller icons (16–19px in buttons and fields) are unchanged: no size other than 12/24/48px aligns a 24-unit grid, and they are sharp at phone DPRs. No raster icon library or forced `crispEdges` on curved icons. Manifest already supplies separate 192/512 any/maskable PNGs. |
| Charts / canvas | `BarChart.razor` and hourly charts use DOM/CSS, not a display canvas. The only canvas is a detached QR-decoding scratch surface capped to the camera-processing resolution. | No unnecessary DPR bitmap multiplier. Enlarged chart columns and hourly labels get minimum readable widths and local horizontal scrolling. The invisible scanner buffer remains optimized for decoding rather than display. |
| Chart accessibility | Chart buttons overrode their native role with `listitem`; selection was visual and values mainly in `title`. Forced-colors mode removed gradient bar fills. | Restore native button semantics, expose full values with `aria-label` and selection with `aria-pressed`, retain keyboard activation, and add system-color bars/selected outlines. |
| GPU / blur | No persistent `will-change` or forced 3D layers. The only backdrop blur is the small fixed bottom navigation. Measured: 4 s programmatic scroll of the invoice list at 390×844 DPR 3, hardware GPU (Intel HD 630, ANGLE D3D11), CPU throttled 6×: p50 16.7 ms, p95 16.8 ms, 0 frames over 33 ms, identical with and without the blur. The guest logo has a decorative drop shadow; offline pulses animate decoration. | Retained these effects: captures did not establish persistent text rasterization defects. Added an opaque navigation background fallback. Reduced-motion mode also suppresses drawer/press transitions, spinner rotation, and the offline retry shake. Physical scroll performance remains unprofiled. |
| Keyboard navigation | The first eight Tab presses on a closed mobile drawer focused invisible off-screen links. | Closed drawer uses `visibility: hidden`; the open drawer and desktop sidebar remain visible. Escape restores focus to the menu trigger. Added a working skip link, explicit search labels, and visible theme-aware focus outlines. |
| PWA updates | Published assets already use versioned integrity-checked caches; registration uses `updateViaCache: none` and periodic/visibility update checks. The first-ten-seconds update path bypassed the existing typing guard. | Added the same editing guard to the early-update path. A waiting update presents an explicit action while a form field is active. Existing snapshot caching, cache cleanup, offline boot assets, and push behavior are retained. |
| Windows scaling | Layout and device-pixel screenshots were captured at DPR 1, 1.25, 1.5 and 2 with CSS viewports derived from a 1920×1080 physical area. | All sampled page widths match their effective CSS viewport. This is an emulation of scaling geometry, not a change to Windows Settings or a ClearType/monitor test. |
| French typography | About 20 visible strings had a breakable space before ":" (the welcome screen wrapped "fonctions" / ": factures…", the colon starting a line). | That space is now a no-break space (U+00A0) in those strings (Razor markup and one C# string). Manrope and Bricolage contain U+00A0. |
| Chart label size | Chart value and axis labels are 9–9.6px (`.6rem`/`.64rem`): about a 5px x-height on a 100% desktop screen. | On computers (`min-width: 1024px` and a fine pointer) chart labels are `.72rem` (10.8px). Phone sizes unchanged. |
| Browser compatibility | Published WASM pages executed in Chromium 149.0.7827.55, Firefox 159.0, and Playwright WebKit 27.2 on Windows. | Final representative captures pass in all three. WebKit on Windows is not iOS Safari; browser installation flows and safe-area hardware remain manual. |

Normal fractional flex/grid widths are intentional. At 125% scaling, a 1 CSS-pixel border
covers 1.25 device pixels and can be antialiased. Rounding every coordinate would distort
layout and does not guarantee crisp text. Browser layout, vector rendering, correct
raster sources, and valid font weights are the appropriate baseline. See the
[MDN DPR documentation](https://developer.mozilla.org/en-US/docs/Web/API/Window/devicePixelRatio).

## Affected files

| File | Purpose |
| --- | --- |
| `CHIFA.Mobile/wwwroot/css/app.css` | Contrast, font fallback, user font preference, reflow, input boundaries, focus, safe-area padding, offline scrolling, reduced motion, and forced colors. |
| `CHIFA.Mobile/wwwroot/fonts/noto-sans-arabic.woff2` | 119,772-byte Arabic variable-font subset, loaded locally only when matching glyphs are needed. |
| `CHIFA.Mobile/wwwroot/fonts/OFL-NotoSansArabic.txt`, `fonts/README.md` | Font license, provenance, and rebuild instructions. |
| `CHIFA.Mobile/Components/GuestScreen.razor` | Responsive welcome-logo source; French no-break space. |
| `CHIFA.Mobile/wwwroot/logo-264.webp` | 3× welcome logo (52,642 bytes). |
| 13 other `CHIFA.Mobile` `.razor` files | No-break space before ":" in visible French text only. |
| `docs/visual-quality/icon-grid/*` | ×5/×8 nearest-neighbour crops of the DPR 1 icons before and after the 24px change. |
| `CHIFA.Mobile/Components/BarChart.razor` | Native chart button semantics, value labels, selected state. |
| `CHIFA.Mobile/Components/SearchBox.razor` | Stable accessible search name. |
| `CHIFA.Mobile/Layout/MainLayout.razor` | Skip link, focusable main target, Escape focus restoration, bounded tab labels. |
| `CHIFA.Mobile/wwwroot/index.html` | Reduced-motion retry behavior and typing-aware early worker updates. |
| `tools/visual-quality/*` | Repeatable Playwright fixtures, computed-style/PNG inspection, behavioral probes, font-subsetting script, pinned npm dependencies, and instructions. |
| `docs/visual-quality/{before,after}/*` | Original-resolution screenshots and JSON evidence. |

The visual audit does not change `manifest.webmanifest`, the worker caching implementation,
scanner decoding, API contracts, authentication, pharmacy data access, or the Windows desktop
projects. Unrelated concurrent payment/API edits appeared in the shared workspace during
the audit; they were left intact and are outside this report's change scope.

## Capture matrix and evidence

Four states use actual Blazor components: Arabic/French welcome, pairing form,
synthetic populated owner dashboard with charts, and synthetic invoice cards with a long name.
No production account, patient data, or live gateway was used. Each capture loads the
published app in a fresh browser context and waits for rendering/fonts. Screenshots
retain device-pixel resolution and do not downscale to CSS pixels.

| Matrix | CSS viewport | DPR | States per phase |
| --- | --- | --- | --- |
| Desktop | 1440×900 | 1, 2, 3 | All four: 12 captures |
| Mobile viewport | 390×844 | 1, 2, 3 | All four: 12 captures |
| Windows scaling model | 1920×1080; 1536×864; 1280×720; 960×540 | 1; 1.25; 1.5; 2 | Dashboard/invoices: 8 captures |
| Narrow | 320×568 | 2 | All four: 4 captures |
| Tablet | 768×1024 | 2 | Dashboard/invoices: 2 captures |
| Landscape | 844×390 | 3 | Welcome/pairing: 2 captures |
| Dark mobile | 390×844 | 3 | All four: 4 captures |
| Firefox + WebKit | 1440×900 at DPR 1; 390×844 at DPR 3 | 1, 3 | All four in each engine: 16 captures |

The principal matrix tests viewport/DPR combinations, not a specific phone user agent.
Additional probes use mobile/touch emulation, pinch zoom, a genuine doubled browser
default font size, 320×320 offline mode, keyboard activation and forced colors.
An attempted standalone media emulation returned `false`; no native installed-PWA pass is claimed.

### Selected before/after screenshots

| View | Before | After |
| --- | --- | --- |
| Welcome, mobile DPR 3 | [Before](docs/visual-quality/before/chromium-mobile-dpr3-welcome.png) | [After](docs/visual-quality/after/chromium-mobile-dpr3-welcome.png) |
| Pairing, desktop DPR 1 | [Before](docs/visual-quality/before/chromium-desktop-dpr1-login.png) | [After](docs/visual-quality/after/chromium-desktop-dpr1-login.png) |
| Dashboard, mobile DPR 2 | [Before](docs/visual-quality/before/chromium-mobile-dpr2-dashboard.png) | [After](docs/visual-quality/after/chromium-mobile-dpr2-dashboard.png) |
| Dashboard, desktop DPR 3 | [Before](docs/visual-quality/before/chromium-desktop-dpr3-dashboard.png) | [After](docs/visual-quality/after/chromium-desktop-dpr3-dashboard.png) |
| Windows 125% model | [Before](docs/visual-quality/before/chromium-windows-125-dashboard.png) | [After](docs/visual-quality/after/chromium-windows-125-dashboard.png) |
| Dark pairing | [Before](docs/visual-quality/before/chromium-dark-mobile-login.png) | [After](docs/visual-quality/after/chromium-dark-mobile-login.png) |
| Short-screen offline retry | [Before](docs/visual-quality/before/probe-short-offline-retry.png) | [After](docs/visual-quality/after/probe-short-offline-retry.png) |
| 200% preferred font size | [Before](docs/visual-quality/before/probe-font-200-dashboard.png) | [After](docs/visual-quality/after/probe-font-200-dashboard.png) |
| 200% preferred form font | [Before](docs/visual-quality/before/probe-font-200-credentials.png) | [After](docs/visual-quality/after/probe-font-200-credentials.png) |
| Forced-colors charts | [Before](docs/visual-quality/before/probe-forced-colors.png) | [After](docs/visual-quality/after/probe-forced-colors.png) |

Additional evidence: [enlarged navigation](docs/visual-quality/after/probe-font-200-navigation.png),
[enlarged tiles](docs/visual-quality/after/probe-font-200-tiles.png),
[update waiting while typing](docs/visual-quality/after/probe-update-while-typing.png).

Raw measurements:

- [Baseline computed styles](docs/visual-quality/before/computed-styles.json) and [final computed styles](docs/visual-quality/after/computed-styles.json).
- [Baseline cross-browser styles](docs/visual-quality/before/cross-browser-computed-styles.json) and [final cross-browser styles](docs/visual-quality/after/cross-browser-computed-styles.json).
- [Baseline behavioral probes](docs/visual-quality/before/probes.json) and [final behavioral probes](docs/visual-quality/after/probes.json).
- [Published asset versions, CSS/HTML hashes, and regression-test counters](docs/visual-quality/build-evidence.json).

Computed evidence includes actual bounding rectangles, font/weight declarations,
loaded font faces, Chromium rendered font names, colors, transforms, zoom,
compositing-related styles, intrinsic raster sizes, DPR, viewport scale, canvas
inventory, and axe findings. The overflow inventory includes off-screen children
of intended local scrollers; the separate document-width assertion detects page overflow.

## Verification and reproduction

See [runner instructions](tools/visual-quality/README.md) for publishing snapshots,
installing pinned Playwright/axe dependencies, and running both phases. Historical
baseline screenshots remain reviewable without rebuilding that commit.

- Release publication of `CHIFA.Mobile`: passed. The SDK notes that `wasm-tools`
  is not installed, so publication uses its existing non-AOT/non-native-optimized path.
- Final Chromium and Firefox/WebKit matrix assertions: passed.
- Keyboard drawer/skip/focus, pairing input, pinch zoom, enlarged text, forced colors,
  and offline-scroll probes: passed in Chromium.
- Published worker test: installs the real fixed release, then serves a second
  integrity-consistent test release with a changed CSS comment/hash and cache version.
  While the input is active, the update waits. Activation leaves one new offline cache,
  whose CSS includes the changed content and whose Arabic font is cached. This checks
  future updates coordinated by the fixed page; an already-open old client still runs
  its previous update coordinator until it loads this release.
- JavaScript syntax checks and `git diff --check`: passed.
- Filtered .NET regression suite: **433 passed, 0 failed** with
  `Category!=DbFunctional&Category!=Perf`. The first run hit 131 gateway fixture
  failures because Windows refused binding to `localhost:5000`; using a process-only
  `ASPNETCORE_URLS=http://127.0.0.1:0` override allowed all tests to pass without gateway
  product or test edits for that failure. The run also reports an existing nullable
  warning in `ScopeServiceTests.cs`.

The service-worker snapshot strategy is intentionally retained: changing to network-first
HTML alone risks mixing incompatible WASM and assets. See Microsoft's
[Blazor PWA cache/update guidance](https://learn.microsoft.com/en-us/aspnet/core/blazor/progressive-web-app?view=aspnetcore-10.0).
The Arabic family is distributed under its included SIL OFL; see
[upstream Noto Arabic](https://notofonts.github.io/arabic/).

## Review pass

A second pass re-measured the first set of changes against a live local gateway and agent (`artifacts/e2e`, the harness used for other phone-app checks; its screenshots show local pharmacy data and are not committed). It captured seven pages at mobile DPR 1/2/3 and Windows 100/125/150/200% before and after, Chromium platform fonts per element, and pixel crops. It added the icon-grid, centering, logo-size, star-contrast, French-spacing and desktop chart-label fixes above, and confirmed:

- 1px borders render as one solid device pixel at 125% and 150% (Chromium snaps border boxes), so fractional layout positions need no change.
- Manrope (wght 200–800) and Bricolage Grotesque (opsz 12–96, wght 200–800) are real variable fonts. Neither has `→`, which falls back to the system font in "Statistiques →" and date ranges; left as is.
- The tab-bar blur costs nothing measurable on the test GPU (see GPU / blur), so it stays.

Only the screenshots linked from this report are committed; the full matrix is regenerated by `tools/visual-quality`.

## Remaining limitations and device checklist

1. On real Windows monitors, select 100%, 125%, 150%, and 200% display scaling,
   reopen the browser/installed app, and move it between monitors. Compare the same
   charts, focus rings, Arabic marks and 1px borders. ClearType, GPU drivers and
   physical panel sharpness are outside headless screenshots.
2. Install on Android Chrome and iOS Safari, rotate with the keyboard open/closed,
   and check home indicators, physical cutouts, status bars, browser chrome, launch
   screens, icons and standalone update prompts. No OS setting or app installation
   was changed by this audit.
3. Verify camera scanning, QR readability on actual screens, Web Push delivery,
   screen-reader behavior and administrative/data-dependent pages against a test
   pharmacy. Representative component fixtures preserve UI behavior but do not prove
   every live backend flow or every route.
4. Profile scrolling and layer/GPU memory on a modest Android phone. Retained blur
   and decorative effects showed no persistent raster defect in the sampled captures;
   a claim about real-device frame rate would require a physical performance trace.
5. Axe reports manual contrast review needed for some gradient/translucent/icon
   backgrounds. Recheck those and arbitrary user-entered content; zero automated
   violations in the sample is not a full accessibility certification.
6. Production headers on `chifa-gateway.smartappdz.org` (checked 29 Nov 2026): HTML, CSS, JS, the worker and the manifest are `private, no-cache`, as the gateway sends them. **PNG and WOFF2 come back as `max-age=14400, must-revalidate`** with `cf-cache-status: REVALIDATED`, although the origin sends `private, no-cache`: a Cloudflare rule overrides them. An icon or font replaced under the same name can stay up to 4 hours in a browser (the worker install revalidates and is not affected). Either ship changed images/fonts under new names, as this change does, or set Cloudflare's Browser Cache TTL to "Respect existing headers".
7. CDN/gateway cache headers were source-reviewed, including the existing
   `private, no-cache` handling. Local worker tests do not prove remote deployment
   headers, atomic file rollout, or that already-installed clients have fetched this
   release. Deploy the complete published output together, then verify its manifest
   version and update on a previously installed device.
