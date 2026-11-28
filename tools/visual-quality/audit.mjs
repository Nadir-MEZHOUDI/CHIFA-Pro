// Published Blazor app + local synthetic API. No gateway, credentials, or patient data required.
import { chromium, firefox, webkit } from 'playwright';
import { createServer } from 'node:http';
import { readFile, writeFile, mkdir, stat } from 'node:fs/promises';
import { resolve, extname, sep } from 'node:path';
import { createRequire } from 'node:module';
import assert from 'node:assert/strict';
const require = createRequire(import.meta.url);
const phase = process.argv[2] || 'before';
const root = resolve(process.argv[3] || `../../artifacts/visual-quality/${phase}/wwwroot`);
let activeRoot = root;
const output = resolve(`../../docs/visual-quality/${phase}`);
await mkdir(output, { recursive: true });
const days = Array.from({ length: 8 }, (_, i) => ({ date: `2026-11-${28-i}T00:00:00`, factures: 83-i*7, montant: 184726.35-i*13271.12, maj: 1274.5-i*53, marge: 23419.72-i*1248 }));
const invoices = Array.from({ length: 6 }, (_, i) => ({ numFact: `2026-00148${i}`, dateFact: '2026-11-28T10:35:00', malade: i === 0 ? 'BENABDELRAHMANE Amina — nom de démonstration' : 'Patient de démonstration', numAssure: '123456789012', rang: '00', montFact: 12347.65+i*182, montOff: 9878.12, montAss: 2469.53, centre: 'CNAS', specialite: 'Médecine générale', ts: true, longDuree: true, majoration: 125.5 }));
function api(path) {
  if (path === '/api/officine/status') return { name: 'Pharmacie de démonstration', online: true, lastSeenAt: '2026-11-28T10:35:00' };
  if (path === '/api/review') return { canReview: false, sent: true };
  if (path === '/api/officine/stats/recent') return days;
  if (path === '/api/officine/dashboard') return { montantTotalFact: 4284917.65, montantTotalCaisse: 3427934.12, montantTotalAssure: 856983.53, montantTotalMajoration: 31728.45, nombreFactures: 1743, nombreAssuresUniques: 982, nombreBoites: 5238, panierMoyen: 2458.36, repartitionParCaisse: [{ centre:'CNAS', montantTotal:3427934.12, montantCaisse:2742347.3, nombreFactures:1394 },{centre:'CASNOS', montantTotal:856983.53, montantCaisse:685586.82, nombreFactures:349}], activiteHoraire: Array.from({length:12},(_,i)=>({heure:i+8,nombreFactures:17+(i*13)%63})), topMedicaments:[{designation:'Médicament de démonstration 500 mg',dci:'Dénomination de démonstration',quantiteTotale:347,montantTotal:97284.65}] };
  if (path === '/api/officine/factures/recent') return invoices;
  return undefined;
}
const mime = { '.html':'text/html; charset=utf-8', '.js':'text/javascript', '.json':'application/json', '.webmanifest':'application/manifest+json', '.css':'text/css', '.wasm':'application/wasm', '.woff2':'font/woff2', '.png':'image/png', '.svg':'image/svg+xml', '.dat':'application/octet-stream' };
const server = createServer(async (req,res) => {
  const url = new URL(req.url,'http://localhost');
  const fixture = api(url.pathname);
  if (fixture !== undefined) { res.writeHead(200,{'Content-Type':'application/json','Cache-Control':'no-store'}); res.end(JSON.stringify(fixture)); return; }
  if (url.pathname.startsWith('/api/')) { res.writeHead(404); res.end(); return; }
  try {
    let file = resolve(activeRoot, '.' + decodeURIComponent(url.pathname));
    if (!file.startsWith(activeRoot+sep)) file = resolve(activeRoot,'index.html');
    if (!(await stat(file).catch(()=>null))?.isFile()) file = resolve(activeRoot,'index.html');
    res.writeHead(200,{'Content-Type':mime[extname(file)]||'application/octet-stream','Cache-Control':'no-cache'});
    res.end(await readFile(file));
  } catch (e) { res.writeHead(500); res.end(String(e)); }
});
await new Promise(r=>server.listen(0,'127.0.0.1',r));
const origin = `http://127.0.0.1:${server.address().port}`;
const summaries=[];
const states=[['welcome','/',false,'.guest-welcome'],['login','/login',false,'.code-input'],['dashboard','/',true,'.chart .col'],['invoices','/factures',true,'.card.item']];
const cases=[];
for (const [device,width,height] of [['desktop',1440,900],['mobile',390,844]]) for(const dpr of [1,2,3]) cases.push({name:`${device}-dpr${dpr}`,width,height,dpr,states});
for(const dpr of [1,1.25,1.5,2]) cases.push({name:`windows-${dpr*100}`,width:Math.round(1920/dpr),height:Math.round(1080/dpr),dpr,states:[states[2],states[3]]});
cases.push({name:'narrow',width:320,height:568,dpr:2,states}, {name:'tablet',width:768,height:1024,dpr:2,states:[states[2],states[3]]}, {name:'landscape',width:844,height:390,dpr:3,states:[states[0],states[1]]}, {name:'dark-mobile',width:390,height:844,dpr:3,colorScheme:'dark',states});
const engines = Object.fromEntries(Object.entries({chromium,firefox,webkit}).filter(([name])=>(process.env.ENGINES||'chromium').split(',').includes(name)));
try {
  if(process.env.PROBES_ONLY==='1') {
    const {runProbes}=await import('./probes.mjs');
    await runProbes({origin,root,output,phase,setRoot:value=>activeRoot=value});
  } else {
  for(const [engine,type] of Object.entries(engines)) {
    const browser = await type.launch({headless:true, ...(engine==='chromium' && process.env.CHROMIUM_PATH ? {executablePath:process.env.CHROMIUM_PATH} : {})});
    try {
      for(const c of engine==='chromium'?cases:[{name:'mobile',width:390,height:844,dpr:3,states},{name:'desktop',width:1440,height:900,dpr:1,states}]) {
        for(const [state,path,signedIn,ready] of c.states) {
          const context=await browser.newContext({viewport:{width:c.width,height:c.height},deviceScaleFactor:c.dpr,colorScheme:c.colorScheme||'light',reducedMotion:'reduce'});
          if(signedIn) await context.addInitScript(()=>localStorage.setItem('chifa.session',JSON.stringify({accessToken:'local-visual-fixture',expiresAt:'2099-01-01T00:00:00Z',pharmacy:'Pharmacie de démonstration',role:'owner'})));
          const page=await context.newPage();
          const errors=[];page.on('pageerror',e=>errors.push(e.message));
          await page.goto(origin+path);
          await page.locator(ready).first().waitFor({timeout:60000});
          await page.waitForFunction(()=>document.fonts.status==='loaded');
          // A published worker can take control during first boot (notably in WebKit).
          // Retry inspection across that navigation rather than recording a partial DOM.
          const stableEvaluate=async fn=>{
            for(let attempt=0;attempt<3;attempt++) {
              try {return await page.evaluate(fn);}
              catch(e) {if(attempt===2||!e.message.includes('Execution context was destroyed'))throw e;await page.locator(ready).first().waitFor();await page.waitForFunction(()=>document.fonts.status==='loaded');}
            }
          };
          const computed=await stableEvaluate(async()=>{
            const visible=e=>{const s=getComputedStyle(e),r=e.getBoundingClientRect();return r.width>0&&r.height>0&&s.visibility!=='hidden'&&s.display!=='none';};
            const sample=e=>{const s=getComputedStyle(e),r=e.getBoundingClientRect();return {tag:e.tagName,class:e.className?.baseVal??e.className,text:e.textContent.trim().slice(0,85),rect:{x:r.x,y:r.y,width:r.width,height:r.height},font:s.font,fontFamily:s.fontFamily,color:s.color,background:s.backgroundColor,transform:s.transform,zoom:s.zoom,willChange:s.willChange,filter:s.filter,backdropFilter:s.backdropFilter,outline:s.outline,textSizeAdjust:s.textSizeAdjust,fontSmoothing:s.webkitFontSmoothing};};
            const elements=[...document.querySelectorAll('body,main,.drawer,.topbar,.tabbar,h1,h2,.button,.chip,.card-head,.item-head,.col,.guest-logo')].filter(visible);
            const images=[...document.images].filter(visible).map(e=>({src:new URL(e.currentSrc).pathname,densityCorrectedWidth:e.naturalWidth,width:e.width,height:e.height,complete:e.complete}));
            return {dpr:devicePixelRatio,viewport:{width:innerWidth,height:innerHeight,scale:visualViewport?.scale},documentWidth:document.documentElement.scrollWidth,fonts:[...document.fonts].map(f=>({family:f.family,weight:f.weight,status:f.status})),samples:elements.map(sample),overflow:[...document.querySelectorAll('main *')].filter(visible).filter(e=>e.getBoundingClientRect().right>innerWidth+1).map(sample),canvases:[...document.querySelectorAll('canvas')].map(e=>({width:e.width,height:e.height,cssWidth:e.clientWidth,cssHeight:e.clientHeight})),images,tabStops:[...document.querySelectorAll('a[href],button,input')].filter(e=>visible(e)&&e.getBoundingClientRect().right<0).map(e=>e.textContent.trim())};
          });
          // srcset density-corrects HTMLImageElement.naturalWidth. Read PNG IHDR
          // to compare actual source pixels with CSS size × DPR (without another fetch).
          for(const img of computed.images) {
            const bytes=await readFile(resolve(root,'.'+img.src));
            img.naturalWidth=bytes.readUInt32BE(16);
            img.undersized=img.naturalWidth<img.width*computed.dpr;
          }
          let platformFonts;
          if(engine==='chromium') {
            const cdp=await context.newCDPSession(page);await cdp.send('DOM.enable');await cdp.send('CSS.enable');
            const {root:doc}=await cdp.send('DOM.getDocument');
            const {nodeId}=await cdp.send('DOM.querySelector',{nodeId:doc.nodeId,selector:state==='welcome'?'.guest-welcome':state==='login'?'.code-input':'.pharmacy'});
            platformFonts=(await cdp.send('CSS.getPlatformFontsForNode',{nodeId})).fonts;
            await cdp.detach();
          }
          let accessibility;
          if((c.name==='mobile-dpr2'||c.name==='desktop-dpr1'||c.name==='dark-mobile')&&engine==='chromium') {
            await page.addScriptTag({path:require.resolve('axe-core/axe.min.js')});
            accessibility=await page.evaluate(async()=>{const a=await axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}});return {violations:a.violations.map(v=>({id:v.id,impact:v.impact,description:v.description,nodes:v.nodes.map(n=>({target:n.target,summary:n.failureSummary}))})),incomplete:a.incomplete.map(v=>({id:v.id,targets:v.nodes.map(n=>n.target)}))};});
          }
          const result={engine,browserVersion:browser.version(),case:c.name,state,errors,...computed,platformFonts,accessibility};
          summaries.push(result);
          await page.screenshot({path:resolve(output,`${engine}-${c.name}-${state}.png`),fullPage:true,animations:'disabled',scale:'device'});
          console.log(`${engine} ${c.name} ${state}: overflow=${computed.overflow.length} width=${computed.documentWidth}/${c.width} axe=${accessibility?.violations.map(v=>v.id).join(',')||'-'} errors=${errors.length}`);
          if(phase==='after') {
            assert.equal(computed.documentWidth,c.width,'Page-wide horizontal overflow');
            assert.equal(errors.length,0,'Unhandled browser error');
            assert.equal(accessibility?.violations.length||0,0,'Automated accessibility violation');
            assert(computed.images.every(i=>!i.undersized),'Undersized visible raster image');
          }
          await context.close();
        }
      }
    }finally{await browser.close();}
  }
  }
} finally {
  if(process.env.PROBES_ONLY!=='1') await writeFile(resolve(output,process.env.ENGINES?.includes('firefox') ? 'cross-browser-computed-styles.json' : 'computed-styles.json'),JSON.stringify(summaries,null,2));
  server.close();
}
