# Bundled typography

Manrope (body) and Bricolage Grotesque (display) retain the existing Latin identity.
Both files contain real variable weights; Bricolage also contains an optical-size axis.
Neither contains Arabic characters.

`noto-sans-arabic.woff2` is an Arabic subset of Google's Noto Sans Arabic,
normal width, variable weights 400–800. Arabic layout/shaping tables and combining
marks are retained. Its `unicode-range` avoids replacing Latin text. It is loaded
from this app's origin and included in the published service-worker asset cache.
There are no runtime calls to Google Fonts.

- Upstream: https://github.com/google/fonts/tree/main/ofl/notosansarabic
- License: [SIL Open Font License](OFL-NotoSansArabic.txt)
- Upstream file: `NotoSansArabic[wdth,wght].ttf`
- Source SHA-256: `63111b5b2e074dd48cc67692e0a2726d86ee94c1c37fe8598257b7b4e87e869e`
- Rebuild: `py tools/visual-quality/subset-arabic.py path/to/NotoSansArabic.ttf`
- Tooling: Python `fonttools` and `brotli`.

The UI intentionally leaves font rasterization to the browser and operating system.
It does not force font smoothing or disable synthetic styling globally.
