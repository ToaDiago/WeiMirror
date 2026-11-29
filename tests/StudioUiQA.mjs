import http from 'node:http';
import fs from 'node:fs/promises';
import path from 'node:path';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
const project=path.resolve(process.argv[2]||'.');
const output=path.resolve(process.argv[3]||path.join(project,'work','studio-ui-qa'));
await fs.mkdir(output,{recursive:true});
const playwright=await import(process.env.PLAYWRIGHT_MODULE||'playwright');
const root=path.join(project,'ui');
const server=http.createServer(async(req,res)=>{try{const file=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));if(!file.startsWith(root+path.sep)&&file!==root)throw Error();const target=file===root||file===root+path.sep?path.join(root,'index.html'):file;res.setHeader('Content-Type',target.endsWith('.js')?'text/javascript':target.endsWith('.css')?'text/css':target.endsWith('.svg')?'image/svg+xml':'text/html');res.end(await fs.readFile(target));}catch(error){console.error('HTTP 404',req.url,error.message);res.writeHead(404);res.end('Not found')}});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
let browser;let checks=0;
try{
  browser=await playwright.chromium.launch({executablePath:process.env.CHROME_PATH||'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',headless:true});
  const page=await browser.newPage({viewport:{width:1280,height:820},deviceScaleFactor:1});
  await page.addInitScript(()=>{
    window.bridgeMessages=[];
    window.chrome.webview={postMessage:message=>window.bridgeMessages.push(message),addEventListener:()=>{}};
  });
  const errors=[];page.on('pageerror',e=>{errors.push(e.message);console.error('BROWSER ERROR',e.message)});
  page.on('console',m=>{if(m.type()==='error')console.error('BROWSER CONSOLE',m.text())});
  await page.goto(`http://127.0.0.1:${server.address().port}/`);
  await page.waitForFunction(()=>Boolean(window.WeiMirrorUI),null,{timeout:15000});
  const missing=await page.evaluate(()=>[...document.querySelectorAll('[data-i18n]')].map(e=>e.dataset.i18n).filter(k=>!window.WeiMirrorUI.en[k]));
  assert.deepEqual(missing,[],'all visible UI strings have an English translation');checks++;
  const base=await page.evaluate(()=>window.WeiMirrorUI.settings);
  for(const design of ['material','glass'])for(const language of ['zh-CN','en'])for(const dark of ['light','dark']){
    await page.evaluate(({base,design,language,dark})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Language:language,ColorMode:dark,Design:design,Motion:false},version:'2.0.0',androidAvailable:true,appleAvailable:true,componentsReady:false}}),{base,design,language,dark});
    for(const route of ['home','media','appearance','components','tools']){
      await page.evaluate(route=>window.WeiMirrorUI.navigate(route),route);
      await page.waitForTimeout(50);
      const dimensions=await page.evaluate(()=>({body:document.body.scrollWidth,width:innerWidth,main:document.querySelector('main').scrollWidth,client:document.querySelector('main').clientWidth}));
      assert.ok(dimensions.body<=dimensions.width&&dimensions.main<=dimensions.client+1,`no horizontal overflow: ${design}/${language}/${dark}/${route}`);checks++;
      if(language==='zh-CN'&&route==='home'){
        await page.waitForTimeout(250);
        await page.screenshot({path:path.join(output,`${design}-${dark}.png`)});
      }
    }
  }
  await page.evaluate(({base})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Language:'en',Design:'material',ColorMode:'light'},version:'2.0.0',androidAvailable:true,appleAvailable:true,componentsReady:false}}),{base});
  await page.locator('[data-route=media]').click();
  const resolution=page.locator('#resolution-preset');
  assert.equal(await resolution.count(),1,'resolution is a single preset control');checks++;
  assert.deepEqual(await resolution.locator('option').allTextContents(),['720p','1080p','2K (1440p)','4K (2160p)']);checks++;
  assert.equal(await page.locator('#width,#height').count(),0);checks++;
  assert.ok(await resolution.isDisabled(),'automatic resolution disables manual presets');checks++;
  await page.locator('[data-setting=NativeResolution]').uncheck();
  await resolution.selectOption('1440');
  await page.waitForFunction(()=>window.bridgeMessages.some(m=>m.action==='save' && m.settings.Width===2560 && m.settings.Height===1440 && m.settings.NativeResolution===false));
  checks++;
  await page.locator('[data-setting=NativeResolution]').check();
  assert.ok(await resolution.isDisabled());checks++;
  await page.evaluate(()=>window.WeiMirrorUI.navigate('home'));
  await page.locator('[data-platform=android]').click();
  await page.locator('[data-transport=wireless]').click();
  assert.ok(await page.locator('#wireless-tools').isVisible());checks++;
  await page.evaluate(()=>window.WeiMirrorUI.receive({kind:'devices',data:[{id:'test-device',name:'Authorized phone',state:'device'},{id:'blocked',name:'Untrusted phone',state:'unauthorized'}]}));
  assert.equal(await page.locator('#devices').inputValue(),'test-device');
  assert.ok(await page.locator('#devices option[value=blocked]').isDisabled());checks+=2;
  await page.locator('[data-route=appearance]').click();
  await page.locator('[data-color="#006A6A"]').click();
  assert.equal(await page.evaluate(()=>window.WeiMirrorUI.settings.Seed),'#006A6A');checks++;
  assert.equal(await page.locator('#tonal-preview span').count(),10);checks++;
  await page.locator('[data-design=glass]').click();
  assert.equal(await page.locator('body').getAttribute('data-design'),'glass');checks++;
  const downloadDirectory='D:\\组件下载\\Apple components '+ 'long-path/'.repeat(10);
  await page.evaluate(({base,downloadDirectory})=>{
    window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Language:'en'},appleDownloadDirectory:downloadDirectory,appleAvailable:true}});
    window.WeiMirrorUI.navigate('components');
  },{base,downloadDirectory});
  assert.equal(await page.locator('#apple-download-directory').textContent(),downloadDirectory);checks++;
  assert.equal(await page.locator('[data-apple-source=auto]').getAttribute('aria-pressed'),'true');checks++;
  await page.locator('[data-apple-source=gitcode]').click();
  await page.locator('[data-action=prepareApple]').click();
  assert.deepEqual(await page.evaluate(()=>window.bridgeMessages.find(m=>m.action==='prepareApple')),{action:'prepareApple',source:'gitcode'});checks++;
  for(const action of ['chooseAppleDownloadDirectory','openAppleDownloadDirectory']){
    await page.locator(`[data-action=${action}]`).click();
    assert.ok(await page.evaluate(action=>window.bridgeMessages.some(m=>m.action===action),action));checks++;
  }
  await page.evaluate(()=>window.WeiMirrorUI.receive({kind:'state',data:{busy:true}}));
  assert.ok(await page.locator('[data-apple-source=github]').isDisabled());checks++;
  await page.evaluate(()=>window.WeiMirrorUI.receive({kind:'state',data:{busy:false}}));
  for(const width of [560,760,980]){
    await page.setViewportSize({width,height:900});
    assert.ok(await page.locator('main').evaluate(el=>el.scrollWidth<=el.clientWidth+1),`component download controls fit ${width}px`);checks++;
  }
  await page.evaluate(({base})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Platform:'apple'},version:'2.0.0',androidAvailable:true,appleAvailable:false,componentsReady:false}}),{base});
  assert.equal(await page.evaluate(()=>window.WeiMirrorUI.settings.Platform),'android');
  assert.ok(await page.locator('[data-platform=apple]').isDisabled());checks+=2;
  for(const width of [560,760,980,1440,1920]){
    await page.setViewportSize({width,height:900});
    for(const route of ['home','media','appearance']){
      await page.evaluate(route=>window.WeiMirrorUI.navigate(route),route);
      const overflow=await page.evaluate(()=>document.body.scrollWidth>innerWidth||document.querySelector('main').scrollWidth>document.querySelector('main').clientWidth+1);
      assert.equal(overflow,false,`responsive layout ${width}/${route}`);checks++;
    }
  }
  await page.emulateMedia({reducedMotion:'reduce'});
  assert.equal(await page.locator('.fluid i').first().evaluate(el=>getComputedStyle(el).animationName),'none');checks++;
  assert.deepEqual(errors,[],'no browser runtime errors');checks++;
  console.log(`${checks} UI checks passed; screenshots: ${output}`);
}finally{if(browser)await browser.close();await new Promise(resolve=>server.close(resolve));}
