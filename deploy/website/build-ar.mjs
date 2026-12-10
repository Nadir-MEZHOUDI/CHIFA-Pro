// Builds the Arabic pages from the French ones and their translations:
//   website/index.html                  + ar.json       -> website/ar/index.html
//   website/comment-ca-marche/index.html + guide.ar.json -> website/ar/comment-ca-marche/index.html
// Run after any change to one of them: node deploy/website/build-ar.mjs
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const site = path.join(here, "../../website");
const SITE = "https://smartchifa.smartappdz.org";

const escText = s => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
const escAttr = s => escText(s).replace(/"/g, "&quot;");

function build(src, dest, dictFile, head) {
  const AR = JSON.parse(fs.readFileSync(path.join(here, dictFile), "utf8"));
  let h = fs.readFileSync(path.join(site, src), "utf8").replace(/\r\n/g, "\n");
  const once = (from, to) => {
    const n = typeof from === "string" ? h.split(from).length - 1 : (h.match(new RegExp(from.source, "g")) || []).length;
    if (n !== 1) throw new Error(`${src}: expected 1 match, got ${n}: ${String(from).slice(0, 80)}`);
    h = h.replace(from, () => to);
  };

  const used = new Set();
  const missing = [];

  // Element text and HTML, replaced from the last match backwards so earlier offsets stay valid.
  const opens = [...h.matchAll(/<(\w+)\b[^>]*?\sdata-i18n(-html)?="([^"]+)"[^>]*>/g)].reverse();
  for (const m of opens) {
    const [tag, isHtml, key] = [m[1], !!m[2], m[3]];
    const start = m.index + m[0].length;
    const re = new RegExp(`<(/?)${tag}\\b[^>]*>`, "gi");
    re.lastIndex = start;
    let depth = 1, end = -1, t;
    while ((t = re.exec(h))) {
      depth += t[1] ? -1 : 1;
      if (depth === 0) { end = t.index; break; }
    }
    if (end < 0) throw new Error(`${src}: no closing </${tag}> for ${key}`);
    if (AR[key] == null) { missing.push(key); continue; }
    used.add(key);
    h = h.slice(0, start) + (isHtml ? AR[key] : escText(AR[key])) + h.slice(end);
  }

  h = h.replace(/(<img\b[^>]*?\salt=")[^"]*("[^>]*?\sdata-i18n-alt="([^"]+)")/g, (all, a, b, key) => {
    if (AR[key] == null) { missing.push(key); return all; }
    used.add(key);
    return a + escAttr(AR[key]) + b;
  });

  once(`<html lang="fr" dir="ltr">`, `<html lang="ar" dir="rtl">\n<!-- Generated from ${path.posix.relative(path.posix.dirname(dest), src)} and deploy/website/${dictFile} by deploy/website/build-ar.mjs: edit those, not this file. -->`);
  once(`<link rel="preload" href="/assets/fonts/bricolage-grotesque-latin.woff2" as="font" type="font/woff2" crossorigin>\n<link rel="preload" href="/assets/fonts/manrope-latin.woff2" as="font" type="font/woff2" crossorigin>`,
       `<link rel="preload" href="/assets/fonts/ibm-plex-sans-arabic-700-arabic.woff2" as="font" type="font/woff2" crossorigin>\n<link rel="preload" href="/assets/fonts/ibm-plex-sans-arabic-400-arabic.woff2" as="font" type="font/woff2" crossorigin>`);
  once(`<meta property="og:locale" content="fr_DZ">\n<meta property="og:locale:alternate" content="ar_DZ">`, `<meta property="og:locale" content="ar_DZ">\n<meta property="og:locale:alternate" content="fr_DZ">`);
  once(`aria-label="Menu"`, `aria-label="القائمة"`);
  head(() => h, once, AR);

  fs.mkdirSync(path.join(site, path.dirname(dest)), { recursive: true });
  fs.writeFileSync(path.join(site, dest), h);

  const unused = Object.keys(AR).filter(k => !used.has(k) && !/^[qa]\d$/.test(k));
  if (missing.length) console.warn(`${dictFile}: no Arabic text for:`, [...new Set(missing)].join(", "));
  if (unused.length) console.warn(`${dictFile}: unused:`, unused.join(", "));
  console.log(`website/${dest} written`);
}

const meta = (once, url, title, desc) => {
  once(/<title>[^<]*<\/title>/, `<title>${title}</title>`);
  once(/<meta name="description" content="[^"]*">/, `<meta name="description" content="${escAttr(desc)}">`);
  once(`<link rel="canonical" href="${SITE}${url}">`, `<link rel="canonical" href="${SITE}/ar${url}">`);
  once(`<meta property="og:url" content="${SITE}${url}">`, `<meta property="og:url" content="${SITE}/ar${url}">`);
  once(/<meta property="og:title" content="[^"]*">/, `<meta property="og:title" content="${title}">`);
  once(/<meta property="og:description" content="[^"]*">/, `<meta property="og:description" content="${escAttr(desc)}">`);
};

build("index.html", "ar/index.html", "ar.json", (page, once, AR) => {
  const TITLE = "SmartCHIFA — برنامج الشفاء للصيدليات في الجزائر";
  const DESC = "SmartCHIFA برنامج الشفاء للصيدليات الجزائرية: جداول الإرسال CNAS و CASNOS، المرفوضات، المؤثرات العقلية والإحصائيات على الحاسوب والهاتف. تجربة مجانية 7 أيام.";
  meta(once, "/", TITLE, DESC);
  once(/<meta property="og:image:alt" content="[^"]*">/, `<meta property="og:image:alt" content="SmartCHIFA، برنامج الشفاء للصيدليات الجزائرية">`);
  once(/<meta name="twitter:title" content="[^"]*">/, `<meta name="twitter:title" content="${TITLE}">`);
  once(/<meta name="twitter:description" content="[^"]*">/, `<meta name="twitter:description" content="${escAttr(DESC)}">`);

  const faq = [...page().matchAll(/<summary data-i18n="(q\d)">/g)].map(m => m[1]);
  const faqLd = {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    "inLanguage": "ar",
    "mainEntity": faq.map(q => ({ "@type": "Question", "name": AR[q], "acceptedAnswer": { "@type": "Answer", "text": AR["a" + q.slice(1)] } }))
  };
  once(/<script type="application\/ld\+json" id="ld-faq">[\s\S]*?<\/script>/, `<script type="application/ld+json" id="ld-faq">\n${JSON.stringify(faqLd, null, 2)}\n</script>`);
  once(`<a class="lang" id="lang" href="/ar/" hreflang="ar" lang="ar">عربي</a>`, `<a class="lang" id="lang" href="/" hreflang="fr" lang="fr">Français</a>`);
  once(`<a href="/comment-ca-marche/" data-i18n="nav.guide">`, `<a href="/ar/comment-ca-marche/" data-i18n="nav.guide">`);
  once(`<a href="/comment-ca-marche/" class="guide-link"`, `<a href="/ar/comment-ca-marche/" class="guide-link"`);
});

build("comment-ca-marche/index.html", "ar/comment-ca-marche/index.html", "guide.ar.json", (page, once) => {
  meta(once, "/comment-ca-marche/", "كيف يعمل SmartCHIFA؟ دليل مصوّر — الحاسوب والهاتف",
    "كيف يعمل SmartCHIFA: يقرأ قاعدة بيانات الشفاء في صيدليتك ويعرضها على الحاسوب والهاتف. دليل مصوّر: الاستقبال، الفواتير، جداول الإرسال، المرفوضات وربط الهاتف.");
  once(`<a class="lang" id="lang" href="/ar/comment-ca-marche/" hreflang="ar" lang="ar">عربي</a>`, `<a class="lang" id="lang" href="/comment-ca-marche/" hreflang="fr" lang="fr">Français</a>`);
  for (const id of ["home", "home2", "home3"]) once(`href="/" id="${id}"`, `href="/ar/" id="${id}"`);
});
