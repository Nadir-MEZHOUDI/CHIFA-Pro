import { chromium } from 'playwright';
import { resolve } from 'node:path';
import { writeFile, readFile, cp } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { runInNewContext } from 'node:vm';
import assert from 'node:assert/strict';

export async function runProbes({origin,root,output,phase,setRoot}) {
  const results={phase,checks:[]};
  const browser=await chromium.launch({headless:true,...(process.env.CHROMIUM_PATH?{executablePath:process.env.CHROMIUM_PATH}:{})});
  async function ready(page,path,selector) { await page.goto(origin+path); await page.locator(selector).first().waitFor(); await page.evaluate(()=>document.fonts.ready); }
  async function geometry(page) {
    return page.evaluate(()=>({rootFont:getComputedStyle(document.documentElement).fontSize,width:innerWidth,documentWidth:document.documentElement.scrollWidth,scrollHeight:document.documentElement.scrollHeight,drawerVisibility:getComputedStyle(document.querySelector('.drawer')).visibility,focus:document.activeElement.outerHTML.slice(0,180),placeholder:getComputedStyle(document.querySelector('.code-input')||document.body,'::placeholder').color}));
  }
  try {
    const context=await browser.newContext({viewport:{width:390,height:844},deviceScaleFactor:3,isMobile:true,hasTouch:true,reducedMotion:'reduce'});
    const page=await context.newPage();
    await ready(page,'/login','.code-input');
    // Observe actual tab navigation, rather than treating every DOM link as focusable.
    const tabOrder=[];
    for(let i=0;i<8;i++){await page.keyboard.press('Tab');tabOrder.push(await page.evaluate(()=>({text:document.activeElement.textContent.trim().slice(0,50),inDrawer:!!document.activeElement.closest('.drawer'),outline:getComputedStyle(document.activeElement).outline})));}
    results.checks.push({name:'closed-drawer-keyboard',tabOrder});
    if(phase==='after') assert(tabOrder.every(x=>!x.inDrawer));
    await page.getByRole('button',{name:'Menu',exact:true}).click();
    await page.locator('.drawer-nav a').first().focus();
    await page.keyboard.press('Escape');
    results.checks.push({name:'drawer-escape',...await geometry(page)});
    await page.locator('.code-input').fill('ABCD-23');
    results.checks.push({name:'pairing-input',value:await page.locator('.code-input').inputValue()});
    if(phase==='after') assert.equal(await page.locator('.code-input').inputValue(),'ABCD-23');
    // Pinch zoom remains allowed; do not confuse it with browser layout zoom.
    const cdp=await context.newCDPSession(page);
    await cdp.send('Emulation.setPageScaleFactor',{pageScaleFactor:2});
    results.checks.push({name:'pinch-zoom',scale:await page.evaluate(()=>visualViewport.scale)});
    await cdp.send('Emulation.setPageScaleFactor',{pageScaleFactor:1});
    await cdp.send('Emulation.setEmulatedMedia',{features:[{name:'display-mode',value:'standalone'}]});
    results.checks.push({name:'standalone-media-emulation',matches:await page.evaluate(()=>matchMedia('(display-mode: standalone)').matches)});
    await page.screenshot({path:resolve(output,'probe-mobile-pairing.png'),fullPage:true});
    // Reuse the installed published worker for a genuine offline navigation.
    await page.evaluate(async()=>{await navigator.serviceWorker.ready;});
    await page.waitForFunction(()=>!!navigator.serviceWorker.controller);
    await page.setViewportSize({width:320,height:320});
    await context.setOffline(true);
    results.checks.push({name:'offline-network',online:await page.evaluate(()=>navigator.onLine)});
    await page.screenshot({path:resolve(output,'probe-offline-diagnostic.png')});
    await page.locator('#offline:not([hidden])').waitFor();
    results.checks.push({name:'short-offline-overlay',...await page.evaluate(()=>{
      const e=document.querySelector('#offline'),card=e.querySelector('.offline-card'),title=e.querySelector('h1'),button=e.querySelector('button');
      return {overflowY:getComputedStyle(e).overflowY,clientHeight:e.clientHeight,scrollHeight:e.scrollHeight,cardTop:card.getBoundingClientRect().top,titleTop:title.getBoundingClientRect().top,buttonBottom:button.getBoundingClientRect().bottom};
    })});
    await page.screenshot({path:resolve(output,'probe-short-offline-top.png')});
    await page.locator('.offline-retry').scrollIntoViewIfNeeded();
    results.checks.push({name:'offline-retry-reachable',...await page.locator('.offline-retry').evaluate(e=>({top:e.getBoundingClientRect().top,bottom:e.getBoundingClientRect().bottom,viewport:innerHeight}))});
    await page.screenshot({path:resolve(output,'probe-short-offline-retry.png')});
    await context.setOffline(false);
    await context.close();

    // Real user font preference, without scaling a DOM subtree.
    const large=await chromium.launch({headless:true,args:['--blink-settings=defaultFontSize=32'],...(process.env.CHROMIUM_PATH?{executablePath:process.env.CHROMIUM_PATH}:{})});
    try {
      const largeContext=await large.newContext({viewport:{width:390,height:844},deviceScaleFactor:2});
      const largePage=await largeContext.newPage();
      await ready(largePage,'/login','.code-input');
      results.checks.push({name:'browser-font-200-login',...await geometry(largePage)});
      await largePage.screenshot({path:resolve(output,'probe-font-200-login.png'),fullPage:true});
      await largePage.getByRole('button',{name:'Se connecter avec un identifiant'}).click();
      const credentialSize=await largePage.locator('input[autocomplete="username"]').evaluate(e=>getComputedStyle(e).fontSize);
      results.checks.push({name:'browser-font-200-credentials',fontSize:credentialSize});
      if(phase==='after') assert.equal(credentialSize,'30px');
      await largePage.screenshot({path:resolve(output,'probe-font-200-credentials.png'),fullPage:true});
      await largePage.evaluate(()=>localStorage.setItem('chifa.session',JSON.stringify({accessToken:'local-visual-fixture',expiresAt:'2099-01-01T00:00:00Z',pharmacy:'Pharmacie de démonstration',role:'owner'})));
      await ready(largePage,'/','.chart .col');
      results.checks.push({name:'browser-font-200-dashboard',...await geometry(largePage)});
      await largePage.screenshot({path:resolve(output,'probe-font-200-dashboard.png'),fullPage:true});
      await largePage.locator('.today').screenshot({path:resolve(output,'probe-font-200-tiles.png')});
      await largePage.locator('.tabbar').screenshot({path:resolve(output,'probe-font-200-navigation.png')});
      const enlarged=await largePage.evaluate(()=>({labels:[...document.querySelectorAll('.tab-label')].map(e=>({text:e.textContent,width:e.getBoundingClientRect().width,scrollWidth:e.scrollWidth,height:e.getBoundingClientRect().height})),charts:[...document.querySelectorAll('.chart,.hours')].map(e=>({width:e.clientWidth,scrollWidth:e.scrollWidth,overflow:getComputedStyle(e).overflowX})),tiles:getComputedStyle(document.querySelector('.tiles')).gridTemplateColumns}));
      results.checks.push({name:'enlarged-layout',...enlarged});
      if(phase==='after') assert(enlarged.labels.every(e=>e.scrollWidth<=e.width+1));
      await largeContext.close();
    }finally{await large.close();}

    // Keyboard chart selection and high-contrast mode.
    const dataContext=await browser.newContext({viewport:{width:390,height:844},deviceScaleFactor:2,reducedMotion:'reduce'});
    await dataContext.addInitScript(()=>localStorage.setItem('chifa.session',JSON.stringify({accessToken:'local-visual-fixture',expiresAt:'2099-01-01T00:00:00Z',pharmacy:'Pharmacie de démonstration',role:'owner'})));
    const chart=await dataContext.newPage();await ready(chart,'/','.chart .col');
    const bar=chart.locator('.chart .col').first();await bar.focus();await chart.keyboard.press('Enter');
    results.checks.push({name:'keyboard-chart-selection',selected:await bar.getAttribute('class'),role:await bar.getAttribute('role'),pressed:await bar.getAttribute('aria-pressed'),label:await bar.getAttribute('aria-label')});
    if(phase==='after') assert.equal(await bar.getAttribute('aria-pressed'),'true');
    await chart.emulateMedia({forcedColors:'active'});
    await chart.screenshot({path:resolve(output,'probe-forced-colors.png'),fullPage:true});
    results.checks.push({name:'forced-colors-chart',...await bar.evaluate(e=>({outline:getComputedStyle(e).outline,barBackground:getComputedStyle(e.querySelector('.col-stack')).backgroundColor}))});
    await dataContext.close();

    if(phase==='after') {
      // Create a second integrity-consistent release from the fixed publication.
      // Only a CSS comment changes; cache/worker versions change as a publish would.
      const nextRoot=resolve('../../artifacts/visual-quality/update-probe/wwwroot');
      await cp(root,nextRoot,{recursive:true});
      const nextCss=await readFile(resolve(nextRoot,'css/app.css'),'utf8')+'\n/* Visual quality update probe. */\n';
      await writeFile(resolve(nextRoot,'css/app.css'),nextCss);
      const sandbox={self:{}};
      runInNewContext(await readFile(resolve(nextRoot,'service-worker-assets.js'),'utf8'),sandbox);
      const manifest=sandbox.self.assetsManifest;
      const priorVersion=manifest.version;
      manifest.version='audit-'+priorVersion;
      manifest.assets.find(a=>a.url==='css/app.css').hash='sha256-'+createHash('sha256').update(nextCss).digest('base64');
      await writeFile(resolve(nextRoot,'service-worker-assets.js'),'self.assetsManifest = '+JSON.stringify(manifest)+';');
      const worker=await readFile(resolve(nextRoot,'service-worker.js'),'utf8');
      await writeFile(resolve(nextRoot,'service-worker.js'),worker+'\n// Audit release '+manifest.version);
      const updateContext=await browser.newContext({viewport:{width:390,height:844},deviceScaleFactor:2});
      const updating=await updateContext.newPage();await ready(updating,'/login','.code-input');
      await updating.evaluate(async()=>{await navigator.serviceWorker.ready;});
      await updating.waitForFunction(()=>!!navigator.serviceWorker.controller);
      const oldCaches=await updating.evaluate(()=>caches.keys());
      setRoot(nextRoot);
      await updating.locator('.code-input').fill('ABCD-23');
      await updating.evaluate(async()=>{const r=await navigator.serviceWorker.getRegistration();await r.update();});
      await updating.locator('.update-banner button').waitFor({timeout:60000});
      const typed=await updating.locator('.code-input').inputValue();
      assert.equal(typed,'ABCD-23');
      await updating.screenshot({path:resolve(output,'probe-update-while-typing.png'),fullPage:true});
      await updating.locator('.update-banner button').click();
      await updating.waitForFunction(async()=>!(await caches.keys()).some(k=>k.startsWith('offline-cache-')&&!k.startsWith('offline-cache-audit-')),{},{timeout:60000});
      await updating.locator('.code-input').waitFor();
      await updating.evaluate(()=>document.fonts.ready);
      const cacheState=await updating.evaluate(async()=>{
        const names=await caches.keys(),name=names.find(k=>k.startsWith('offline-cache-')),cache=await caches.open(name);
        const css=await (await cache.match('/css/app.css')).text();
        const arabic=await cache.match('/fonts/noto-sans-arabic.woff2');
        return {names,cssUpdated:css.includes('Visual quality update probe.'),arabicCached:!!arabic};
      });
      assert(cacheState.cssUpdated&&cacheState.arabicCached);
      assert.equal(cacheState.names.filter(k=>k.startsWith('offline-cache-')).length,1);
      assert(!cacheState.names.includes(oldCaches.find(k=>k.startsWith('offline-cache-'))));
      results.checks.push({name:'published-worker-upgrade',typed,oldCaches,...cacheState});
      await updateContext.close();
      setRoot(root);
    }
  } finally {
    await writeFile(resolve(output,'probes.json'),JSON.stringify(results,null,2));
    await browser.close();
  }
  console.log(JSON.stringify(results,null,2));
}
