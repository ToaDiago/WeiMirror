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
    window.chrome.webview={postMessage:message=>window.bridgeMessages.push(structuredClone(message)),addEventListener:()=>{}};
  });
  const errors=[];page.on('pageerror',e=>{errors.push(e.message);console.error('BROWSER ERROR',e.message)});
  page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error('BROWSER CONSOLE',m.text())}});
  await page.goto(`http://127.0.0.1:${server.address().port}/`);
  await page.waitForFunction(()=>Boolean(window.WeiMirrorUI),null,{timeout:15000});
  const missing=await page.evaluate(()=>[...document.querySelectorAll('[data-i18n]')].map(e=>e.dataset.i18n).filter(k=>!window.WeiMirrorUI.en[k]));
  assert.deepEqual(missing,[],'all visible UI strings have an English translation');checks++;
  const base=await page.evaluate(()=>window.WeiMirrorUI.settings);
  const designs=['material','glass','fluent','windows10'];
  const tile=design=>page.locator(`button.design-choice[data-design="${design}"]`);
  const surfaces={light:new Set(),dark:new Set()};
  assert.equal(await page.locator('button.design-choice').count(),designs.length,'all four designs are available');checks++;
  for(const design of designs)for(const language of ['zh-CN','en'])for(const dark of ['light','dark']){
    await page.evaluate(({base,design,language,dark})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Language:language,ColorMode:dark,Design:design,DesignManuallySelected:false,Motion:false},version:'2.0.1',androidAvailable:true,appleAvailable:true,componentsReady:false}}),{base,design,language,dark});
    assert.equal(await page.locator('body').getAttribute('data-design'),design);
    assert.equal(await page.locator('body').getAttribute('data-dark'),String(dark==='dark'));
    assert.equal(await tile(design).getAttribute('aria-pressed'),'true');checks+=3;
    for(const route of ['home','media','appearance','components','tools']){
      await page.evaluate(route=>window.WeiMirrorUI.navigate(route),route);
      await page.waitForTimeout(50);
      const dimensions=await page.evaluate(()=>({body:document.body.scrollWidth,width:innerWidth,main:document.querySelector('main').scrollWidth,client:document.querySelector('main').clientWidth}));
      assert.ok(dimensions.body<=dimensions.width&&dimensions.main<=dimensions.client+1,`no horizontal overflow: ${design}/${language}/${dark}/${route}`);checks++;
      if(route==='appearance'){
        assert.ok(await tile(design).locator('.choice-check').isVisible(),'the selected theme has a visible checkmark');
        assert.equal(await page.locator('.design-choice[aria-pressed=true]').count(),1);checks+=2;
        const swatch=page.locator('button[data-color="#006A6A"]');
        const label=language==='en'?'Teal':'青黛';
        assert.equal(await swatch.locator('.swatch-name').innerText(),label);
        assert.equal(await swatch.getAttribute('aria-label'),label);checks+=2;
      }
      if(language==='zh-CN'&&route==='home'){
        const theme=await page.locator('.connect-card').evaluate(el=>{
          const card=getComputedStyle(el);
          const pane=getComputedStyle(document.querySelector('.sidebar'));
          return {
            signature:[card.borderRadius,card.background,card.boxShadow,pane.background].join('|'),
            corner:parseFloat(card.borderTopLeftRadius),
            navIndicator:parseFloat(getComputedStyle(document.querySelector('.nav-item.active'),'::before').width),
            background:getComputedStyle(document.querySelector('.fluid')).backgroundImage,
            phone:getComputedStyle(document.querySelector('.phone')).backgroundImage,
            screen:getComputedStyle(document.querySelector('.screen-grid')).backgroundImage
          };
        });
        surfaces[dark].add(theme.signature);
        if(design==='glass'){
          assert.notEqual(theme.background,'none','the glass backdrop has a reflection');
          assert.notEqual(theme.screen,'none');
          assert.equal(theme.screen,theme.phone,'the glass preview mirrors its image across screens');checks+=3;
        }
        if(design==='windows10'||design==='fluent'){
          assert.ok(theme.navIndicator>0,'Windows navigation has a visible selection marker');
          assert.equal(theme.corner===0,design==='windows10','the Windows themes use distinct panel shapes');checks+=2;
        }
      }
      const windowsAppearance=route==='appearance'&&['fluent','windows10'].includes(design);
      if(language==='zh-CN'&&(route==='home'||windowsAppearance)){
        await page.waitForTimeout(250);
        const screenshot=windowsAppearance?`${design}-appearance-${dark}.png`:`${design}-${dark}.png`;
        await page.screenshot({path:path.join(output,screenshot)});
      }
    }
  }
  for(const [mode,signatures] of Object.entries(surfaces)){
    assert.equal(signatures.size,designs.length,`each theme renders distinct surfaces in ${mode} mode`);checks++;
  }
  const switchMotion=await page.evaluate(base=>{
    const ui=window.WeiMirrorUI;
    const click=selector=>document.querySelector(selector).click();
    const current=id=>document.getAnimations().filter(animation=>animation.id===id);
    ui.receive({kind:'init',data:{settings:{...base,Motion:true,Platform:'apple',Transport:'usb'},androidAvailable:true,appleAvailable:true}});
    ui.navigate('media');
    const first=current('page-arrival')[0];
    ui.navigate('tools');
    const fastSwitch=[first?.playState,current('page-arrival').length,document.querySelector('.page.active').id];
    ui.navigate('home');
    click('[data-transport=wireless]');
    const airplay=current('connection-arrival').map(a=>a.effect.target.id);
    const receiver=current('connection-arrival').find(a=>a.effect.target.id==='airplay-area');
    click('[data-transport=wireless]');
    const sameTransport=Boolean(receiver)&&current('connection-arrival').includes(receiver);
    click('[data-platform=android]');
    const android=current('connection-arrival').map(a=>a.effect.target.id);
    click('#theme-quick');
    const colorMode=current('theme-arrival').length;
    click('#language');
    const language=current('language-arrival').length;
    const summary=document.querySelector('[data-media-target=video]');
    summary.focus();
    summary.click();
    const jump=[current('heading-arrival').length,current('section-arrival').length,document.activeElement.id];
    ui.receive({kind:'visibility',data:false});
    const remaining=current('section-arrival').length;
    ui.receive({kind:'visibility',data:true});
    ui.navigate('home');
    return {fastSwitch,airplay,sameTransport,android,colorMode,language,jump,remaining};
  },base);
  assert.deepEqual(switchMotion.fastSwitch,['idle',1,'page-tools'],'a quick route change cancels the departing page motion');checks++;
  assert.ok(switchMotion.airplay.includes('airplay-area')&&!switchMotion.airplay.includes('device-area'),'the visible AirPlay form animates on arrival');checks++;
  assert.ok(switchMotion.sameTransport,'selecting the current transport preserves its current transition');checks++;
  assert.ok(switchMotion.android.includes('wireless-tools')&&switchMotion.android.includes('device-area')&&!switchMotion.android.includes('airplay-area'),'Android Wi-Fi fields replace the AirPlay transition');checks++;
  assert.deepEqual([switchMotion.colorMode,switchMotion.language],[1,1],'explicit light/dark and language switches animate');checks++;
  assert.deepEqual(switchMotion.jump,[0,1,'heading-video'],'a quick link emphasizes the target section and keeps keyboard focus there');checks++;
  assert.equal(switchMotion.remaining,0,'minimizing the host cancels any in-progress section transition');checks++;
  const motionReport=await page.evaluate(({base,designs})=>{
    const ui=window.WeiMirrorUI;
    ui.receive({kind:'init',data:{settings:{...base,Design:'material',Motion:true}}});
    ui.navigate('appearance');
    const choose=design=>document.querySelector(`button[data-design="${design}"]`).click();
    const arrivals=()=>document.getAnimations().filter(animation=>animation.id==='theme-arrival');
    choose('material');
    const sameTheme=arrivals().length;
    const switches=['glass','fluent','windows10','material'].map(design=>{
      choose(design);
      const running=arrivals();
      return [document.body.dataset.design,running.length,running[0]?.effect.getTiming().iterations];
    });
    ui.navigate('home');
    const card=document.querySelector('.stage-card');
    const scene=card.querySelector('.device-scene');
    const monitor=card.querySelector('.monitor-screen');
    const report=[];
    for(const design of designs){
      ui.receive({kind:'init',data:{settings:{...base,Design:design,Motion:true}}});
      for(const state of ['idle','busy','listening','reconnecting','connected']){
        const data=Object.fromEntries(['busy','listening','reconnecting','connected'].map(key=>[key,key===state]));
        ui.receive({kind:'state',data});
        const surface=state==='connected'?monitor:scene;
        const style=getComputedStyle(surface,'::after');
        const name=style.animationName;
        const cycle=Number(style.animationIterationCount);
        const existing=surface.getAnimations({subtree:true}).find(a=>a.animationName===name);
        ui.receive({kind:'state',data});
        const repeated=surface.getAnimations({subtree:true}).find(a=>a.animationName===name);
        report.push([design,state,card.dataset.sessionState,name,cycle,Boolean(existing)&&existing===repeated]);
      }
    }
    return {sameTheme,switches,report};
  },{base,designs});
  assert.equal(motionReport.sameTheme,0,'clicking the current theme does not start a transition');
  assert.deepEqual(motionReport.switches,['glass','fluent','windows10','material'].map(design=>[design,1,1]),'rapid selections leave one finite transition for the final choice');checks+=2;
  const cues={listening:'receiver-beacon',reconnecting:'receiver-retry',connected:'mirror-arrival'};
  for(const [design,state,reported,name,iterations,unchanged] of motionReport.report){
    assert.equal(reported,state,`${design}: native ${state} reaches the illustration`);
    if(cues[state]) {
      assert.equal(name,cues[state],`${design}: ${state} cue`);
      assert.ok(Number.isFinite(iterations)&&iterations>0&&unchanged,'a cue is finite and stable across native polls');
    } else assert.notEqual(name,cues.connected,`${state} never signals a successful connection`);
    checks++;
  }
  await page.evaluate(base=>{
    const ui=window.WeiMirrorUI;
    ui.receive({kind:'init',data:{settings:{...base,Design:'glass',Platform:'android',ColorMode:'dark',Language:'zh-CN',Motion:true},componentsReady:true,appleAvailable:true,androidAvailable:true}});
    ui.receive({kind:'devices',data:[{id:'demo',name:'演示设备',state:'device'}]});
    ui.receive({kind:'state',data:{connected:false}});
    ui.receive({kind:'state',data:{connected:true,canSnapshot:true,status:'正在通过 USB 投屏。'}});
    for(const animation of document.querySelector('.stage-card').getAnimations({subtree:true})){
      if(animation.animationName==='mirror-arrival'){animation.pause();animation.currentTime=320;}
    }
  },base);
  await page.screenshot({path:path.join(output,'glass-connection-feedback.png')});
  await page.evaluate(()=>window.WeiMirrorUI.receive({kind:'state',data:{status:'',canSnapshot:false,connected:false}}));
  for(const gate of ['preference','hidden','reduced','high contrast']){
    await page.emulateMedia({reducedMotion:gate==='reduced'?'reduce':'no-preference',forcedColors:gate==='high contrast'?'active':'none'});
    const state=await page.evaluate(({base,gate})=>{
      const ui=window.WeiMirrorUI;
      ui.receive({kind:'init',data:{settings:{...base,Design:'fluent',Motion:gate!=='preference'}}});
      ui.receive({kind:'visibility',data:gate!=='hidden'});
      ui.navigate('appearance');
      const movingPage=document.getAnimations().some(animation=>animation.id==='page-arrival');
      document.querySelector('button[data-design="glass"]').click();
      const running=document.getAnimations().some(a=>a.id==='theme-arrival'&&a.playState==='running');
      ui.navigate('home');
      ui.receive({kind:'state',data:{connected:true}});
      const feedback=getComputedStyle(document.querySelector('.phone'),'::after');
      return [movingPage,running,feedback.animationName!=='mirror-arrival'||feedback.animationPlayState==='paused'];
    },{base,gate});
    assert.deepEqual(state,[false,false,true],`page, theme and connection motion respect ${gate}`);checks++;
  }
  await page.emulateMedia({reducedMotion:'no-preference',forcedColors:'none'});
  await page.evaluate(()=>{
    window.WeiMirrorUI.receive({kind:'visibility',data:true});
    window.WeiMirrorUI.receive({kind:'state',data:{connected:false}});
  });
  await page.evaluate(({base})=>{
    window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Design:'glass',Motion:true}}});
    window.WeiMirrorUI.navigate('appearance');
  },{base});
  const preview=tile('fluent').locator('.design-preview span:nth-child(2)');
  await tile('fluent').hover();
  await page.waitForFunction(()=>parseFloat(getComputedStyle(document.querySelector('button[data-design="fluent"] .design-preview span:nth-child(2)')).translate)>0);
  assert.ok(parseFloat(await preview.evaluate(el=>getComputedStyle(el).translate))>0,'hover reveals an interactive preview');checks++;
  await page.emulateMedia({reducedMotion:'reduce'});
  assert.ok(['none','0px'].includes(await preview.evaluate(el=>getComputedStyle(el).translate)),'reduced motion keeps the hovered preview stationary');checks++;
  await page.emulateMedia({reducedMotion:'no-preference'});
  await page.evaluate(({base})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Language:'en',Design:'material',ColorMode:'light'},version:'2.0.1',androidAvailable:true,appleAvailable:true,componentsReady:false}}),{base});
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
  await tile('glass').click();
  assert.equal(await page.locator('body').getAttribute('data-design'),'glass');checks++;
  for(const [design,language] of [['windows10','en'],['fluent','zh-CN']]){
    await page.evaluate(({base,design,language})=>{
      window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Design:design,Language:language,DesignManuallySelected:false}}});
      window.WeiMirrorUI.navigate('appearance');
      window.bridgeMessages.length=0;
    },{base,design,language});
    const policy=page.locator('#design-policy');
    const automatic=(await policy.innerText()).trim();
    assert.ok(automatic,`show automatic design status in ${language}`);checks++;
    await tile(design).press('Space');
    assert.equal(await page.evaluate(()=>window.WeiMirrorUI.settings.DesignManuallySelected),true);
    assert.deepEqual(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.action==='selectDesign')),[{action:'selectDesign',design}]);
    const manual=(await policy.innerText()).trim();
    assert.ok(manual&&manual!==automatic,`choosing the current tile updates the policy in ${language}`);checks+=3;
    const next=design==='fluent'?'material':'glass';
    await tile(next).press('Enter');
    assert.equal(await page.locator('body').getAttribute('data-design'),next);
    assert.equal(await tile(next).getAttribute('aria-pressed'),'true');
    assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.action==='selectDesign').at(-1)?.design),next);checks+=3;
  }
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
  await page.evaluate(({base})=>window.WeiMirrorUI.receive({kind:'init',data:{settings:{...base,Platform:'apple'},version:'2.0.1',androidAvailable:true,appleAvailable:false,componentsReady:false}}),{base});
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
  for(const width of [560,920,1280]){
    await page.setViewportSize({width,height:900});
    for(const design of designs){
      await tile(design).click();
      const interiorsFit=await page.locator('.design-choice').evaluateAll(buttons=>buttons.every(button=>{
        const boundary=button.getBoundingClientRect();
        const preview=button.querySelector('.design-preview').getBoundingClientRect();
        return preview.width>0&&preview.height>0&&preview.left>=boundary.left-1&&preview.right<=boundary.right+1&&button.scrollWidth<=button.clientWidth+1;
      }));
      assert.ok(interiorsFit,`all four theme tiles fit in ${design} at ${width}px`);checks++;
    }
  }
  await tile('glass').click();
  await page.emulateMedia({reducedMotion:'reduce'});
  assert.equal(await page.locator('.fluid i').first().evaluate(el=>getComputedStyle(el).animationName),'none');checks++;
  await page.emulateMedia({forcedColors:'active',reducedMotion:'reduce'});
  for(const design of designs){
    await tile(design).press('Enter');
    assert.equal(await tile(design).getAttribute('aria-pressed'),'true');
    assert.ok(await tile(design).locator('.choice-check').isVisible());
    assert.equal(await page.locator('.fluid').evaluate(el=>getComputedStyle(el).display),'none');
    assert.ok(await tile(design).evaluate(el=>el.matches(':focus-visible')&&getComputedStyle(el).outlineStyle!=='none'),'keyboard focus remains visible in forced colors');checks+=4;
  }

  // Reproduce a physically small WinForms window at 200% Windows scaling.
  const mediaPage=await browser.newPage({viewport:{width:640,height:410},deviceScaleFactor:2});
  mediaPage.on('pageerror',error=>errors.push(error.message));
  mediaPage.on('console',message=>{if(message.type()==='error') errors.push(message.text());});
  await mediaPage.goto(page.url());
  await mediaPage.waitForFunction(()=>Boolean(window.WeiMirrorUI));
  assert.equal(await mediaPage.evaluate(()=>devicePixelRatio),2);checks++;
  const enterMedia=async(design,language)=>{
    await mediaPage.evaluate(({base,design,language})=>{
      const ui=window.WeiMirrorUI;
      ui.receive({kind:'init',data:{settings:{...base,Design:design,Language:language,ColorMode:'dark',Motion:false,Platform:'android'},androidAvailable:true,appleAvailable:true}});
      ui.navigate('media');
      document.querySelector('main').scrollTop=0;
    },{base,design,language});
  };
  for(const width of [640,760]){
    await mediaPage.setViewportSize({width,height:width===640?410:510});
    for(const design of designs) for(const language of ['zh-CN','en']){
      await enterMedia(design,language);
      for(const section of ['advanced','video','audio']){
        const link=mediaPage.locator(`[data-media-section="${section}"]`);
        assert.ok(await link.isVisible(),`compact media navigation: ${section}`);checks++;
        await link.press('Enter');
        const visibleFocus=await mediaPage.locator('#media-'+section).evaluate(panel=>{
          const title=panel.querySelector('h2');
          const bounds=title.getBoundingClientRect();
          const viewport=document.querySelector('main').getBoundingClientRect();
          const hit=document.elementFromPoint(bounds.left+bounds.width/2,bounds.top+bounds.height/2);
          return panel.contains(document.activeElement)&&bounds.top>=viewport.top-1&&bounds.bottom<=viewport.bottom+1&&title.contains(hit);
        });
        assert.ok(visibleFocus,`${width}px ${design}/${language}: keyboard reaches the unobscured ${section} heading`);checks++;
      }
      const rows=await mediaPage.locator('#page-media').evaluate(panel=>{
        const main=document.querySelector('main');
        const fields=[...panel.querySelectorAll('.unit-input')].filter(row=>row.checkVisibility());
        return {
          fits:main.scrollWidth<=main.clientWidth+1,
          stacked:document.querySelector('#media-audio').getBoundingClientRect().bottom<=document.querySelector('#media-video').getBoundingClientRect().top+1,
          namedAndReadable:fields.length>=4&&fields.every(row=>{
            const input=row.querySelector('input'),unit=row.querySelector('span');
            return input.labels?.length && unit?.textContent.trim() && input.getAttribute('aria-describedby')?.split(' ').includes(unit.id) && !input.disabled &&
              input.getBoundingClientRect().right<=unit.getBoundingClientRect().left+1 &&
              input.getBoundingClientRect().width>=input.value.length*9+8 && row.scrollWidth<=row.clientWidth+1;
          })
        };
      });
      assert.ok(rows.fits&&rows.stacked&&rows.namedAndReadable,`${width}px ${design}/${language}: numeric inputs, labels and units fit`);checks++;
      if(width===640&&design==='fluent'&&language==='zh-CN'){
        await mediaPage.locator('#audio-bitrate').evaluate(field=>field.scrollIntoView({block:'center'}));
        const stickyFlush=await mediaPage.locator('.media-jumps').evaluate(bar=>
          Math.abs(bar.getBoundingClientRect().top-document.querySelector('main').getBoundingClientRect().top)<=2
        );
        assert.ok(stickyFlush,'the sticky section bar meets the top of the scroller without a strip of clipped text');checks++;
        await mediaPage.screenshot({path:path.join(output,'media-audio-compact-200.png')});
      }
    }
  }
  await mediaPage.setViewportSize({width:1360,height:850});
  await enterMedia('fluent','zh-CN');
  const audioBox=await mediaPage.locator('#media-audio').boundingBox();
  const videoBox=await mediaPage.locator('#media-video').boundingBox();
  assert.ok(Math.abs(audioBox.y-videoBox.y)<=2 && videoBox.x>=audioBox.x+audioBox.width,'wide media page uses aligned audio and video columns');checks++;
  await mediaPage.evaluate(()=>document.activeElement.blur());
  await mediaPage.screenshot({path:path.join(output,'media-wide.png'),scale:'css'});
  const bitrate=mediaPage.locator('#audio-bitrate');
  await bitrate.fill('192');
  await bitrate.press('Tab');
  await mediaPage.locator('[data-route="home"]').click();
  await mediaPage.locator('[data-platform="apple"]').click();
  await mediaPage.locator('[data-route="media"]').click();
  assert.ok(await bitrate.isHidden(),'Apple media page removes Android-only options');checks++;
  assert.ok(await mediaPage.locator('#page-media .android-feature').evaluateAll(rows=>rows.every(row=>
    !row.checkVisibility() || [...row.querySelectorAll('button,select,input')].every(control=>control.disabled)
  )),'unsupported controls cannot enter the tab order');checks++;

  await mediaPage.setViewportSize({width:885,height:640});
  for(const section of ['video','advanced']){
    const jump=mediaPage.locator('[data-media-section="'+section+'"]');
    await jump.press('Enter');
    // A short Apple page can reach the scroll limit while navigating to video.
    await mediaPage.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
    assert.equal(await jump.getAttribute('aria-current'),'location',`short Apple page retains the chosen ${section} section`);checks++;
  }

  await mediaPage.locator('[data-route="home"]').click();
  await mediaPage.locator('[data-platform="android"]').click();
  await mediaPage.locator('[data-route="media"]').click();
  assert.ok(await bitrate.isVisible() && await bitrate.isEnabled() && await bitrate.inputValue()==='192','returning to Android restores the chosen audio bitrate');checks++;
  await mediaPage.close();

  assert.deepEqual(errors,[],'no browser runtime errors');checks++;
  console.log(`${checks} UI checks passed; screenshots: ${output}`);
}finally{if(browser)await browser.close();await new Promise(resolve=>server.close(resolve));}
