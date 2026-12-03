// Phone screenshots for website/comment-ca-marche: logs in to the local e2e harness (launch config "e2e", port 5080)
// and captures each screen with patient names, insurance numbers and prescribers blurred.
// Run from tools/visual-quality in PowerShell (Git Bash rewrites "/" arguments): node guide-shots.mjs
import { chromium } from 'playwright';
import { readFile, mkdir } from 'node:fs/promises';

const origin = 'http://localhost:5080';
const out = process.env.OUT || '../../artifacts/guide-shots';
await mkdir(out, { recursive: true });
const creds = Object.fromEntries((await readFile('../../artifacts/e2e/bin/credentials.txt', 'utf8'))
  .split('\n').filter(Boolean).map(l => [l.slice(0, l.indexOf(':')).trim(), l.slice(l.indexOf(':') + 1).trim()]));

function mask() {
  const blur = el => el && (el.style.filter = 'blur(6px)');
  // On an invoice page the list holds medicines, not patients.
  if (!/\/factures\/./.test(location.pathname))
    document.querySelectorAll('.item-head strong:first-child').forEach(s => { if (!/^N°/.test(s.textContent.trim())) blur(s); });
  document.querySelectorAll('.item-sub span').forEach(e => {
    e.innerHTML = e.innerHTML.replace(/Assuré [\d-]+/, m => `<span style="filter:blur(6px)">${m}</span>`);
  });
  document.querySelectorAll('a[href*="factures/"] strong, strong a[href*="factures/"]').forEach(blur);
  document.querySelectorAll('dt').forEach(dt => { if (/^(Malade|Assuré|N° assuré|Médecin)$/.test(dt.textContent.trim())) blur(dt.nextElementSibling); });
}

const browser = await chromium.launch({ headless: true, ...(process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : {}) });
const context = await browser.newContext({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, locale: 'fr-FR', reducedMotion: 'reduce' });
const page = await context.newPage();
const settle = async () => { await page.waitForLoadState('networkidle'); await page.waitForTimeout(2000); };
const shot = async name => { await page.evaluate(mask); await page.screenshot({ path: `${out}/${name}.png` }); console.log(name, page.url()); };

await page.goto(origin + '/login');
await settle();
await shot('login');

await page.getByText('Se connecter avec un identifiant').click();
await page.locator('input[autocomplete="username"]').fill(creds.user);
await page.locator('input[type="password"]').fill(creds.password);
await page.locator('input[type="password"]').press('Tab');
await page.locator('button[type="submit"]').click();
await page.waitForURL(u => !u.pathname.startsWith('/login'));
await settle();
await shot('home');

await page.getByRole('button', { name: '3 mois' }).first().click();
await settle();
await page.locator('text=Total facturé').first().evaluate(e => e.scrollIntoView({ block: 'start' }));
await page.evaluate(() => scrollBy(0, -120));
await page.waitForTimeout(500);
await shot('home-total');

await page.goto(origin + '/bordereaux');
await settle();
await shot('bordereaux');
await page.getByRole('button', { name: 'Avec rejets' }).click();
await settle();
await page.locator('a.card.item.link').first().click();
await settle();
await shot('bordereau');
await page.evaluate(() => scrollBy(0, 640));
await page.waitForTimeout(500);
await shot('bordereau-2');

await page.goto(origin + '/factures');
await settle();
await shot('factures');
await page.locator('a.card.item').first().click();
await settle();
await shot('facture');

await browser.close();
