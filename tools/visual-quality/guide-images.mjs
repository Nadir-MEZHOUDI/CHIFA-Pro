// Crops, blurs and converts the screenshots used by website/comment-ca-marche into website/assets/guide/*.webp.
// Phone shots come from guide-shots.mjs; desktop shots are existing captures with the pharmacy and patient names cut or blurred.
// Run from tools/visual-quality: node guide-images.mjs
import { chromium } from 'playwright';
import { readFile, writeFile, mkdir } from 'node:fs/promises';

const root = '../..';
const out = `${root}/website/assets/guide`;
await mkdir(out, { recursive: true });

const phone = name => ({ src: `artifacts/guide-shots/${name}.png`, out: `m-${name}`, width: 600 });
const jobs = [
  phone('login'), phone('home'), phone('bordereaux'), phone('bordereau'), phone('bordereau-2'), phone('facture'),
  // Title bar (licence holder) and status bar (pharmacy, officine code) are cut off.
  { src: 'docs/video/screens/03-menu-application-mobile.png', out: 'pc-accueil', crop: [10, 38, 2558, 1320], width: 1600 },
  // August capture: content area only (the old menu and title are cut off); patient names and insurance numbers blurred.
  { src: 'marketing/Chifa.Pro/Desktop/Screenshot 2026-08-22 173316.png', out: 'pc-factures', crop: [228, 78, 1450, 902], width: 1450,
    blur: [[523, 262, 110, 420], [633, 262, 229, 420], [1460, 262, 203, 420]] },
  { src: 'docs/video/screens/04-mobile-dialog.png', out: 'pc-lier', width: 802 },
];

const browser = await chromium.launch({ headless: true, ...(process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : {}) });
const page = await browser.newPage();
for (const j of jobs) {
  const data = 'data:image/png;base64,' + (await readFile(`${root}/${j.src}`)).toString('base64');
  const b64 = await page.evaluate(async ({ data, j }) => {
    const img = new Image();
    img.src = data;
    await img.decode();
    const [cx, cy, cw, ch] = j.crop || [0, 0, img.width, img.height];
    const src = document.createElement('canvas');
    src.width = cw; src.height = ch;
    const g = src.getContext('2d');
    g.drawImage(img, cx, cy, cw, ch, 0, 0, cw, ch);
    for (const [x, y, w, h] of j.blur || []) {
      g.save();
      g.beginPath(); g.rect(x - cx, y - cy, w, h); g.clip();
      g.filter = 'blur(9px)';
      g.drawImage(img, cx, cy, cw, ch, 0, 0, cw, ch);
      g.restore();
    }
    const scale = Math.min(1, j.width / cw);
    const dst = document.createElement('canvas');
    dst.width = Math.round(cw * scale); dst.height = Math.round(ch * scale);
    const d = dst.getContext('2d');
    d.imageSmoothingQuality = 'high';
    d.drawImage(src, 0, 0, dst.width, dst.height);
    return [dst.width, dst.height, dst.toDataURL('image/webp', 0.84).split(',')[1]];
  }, { data, j });
  const [w, h, body] = b64;
  await writeFile(`${out}/${j.out}.webp`, Buffer.from(body, 'base64'));
  console.log(`${j.out}.webp ${w}x${h} ${Math.round(body.length * 0.75 / 1024)} KB`);
}
await browser.close();
