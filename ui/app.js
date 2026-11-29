import {argbFromHex,hexFromArgb,themeFromSourceColor,applyTheme,QuantizerCelebi,Score} from './vendor/material/index.js';

const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)];
const en={
space:'YOUR WORKSPACE',workspace:'Workspace',media:'Audio & video',appearance:'Appearance',components:'Components',tools:'Tools & about',local:'Between your devices',localNote:'Local connections. Every frame, yours.',homeTitle:'Device mirroring',homeSubtitle:'Choose your device and connection method.',connection:'Connect your device',usb:'USB cable',device:'Choose a device',emptyDevices:'Waiting for a device',receiverName:'Receiver name',airplayNote:'Choose this name in Screen Mirroring on your iPhone or iPad.',connectionFooter:'Authorization stays on your own device.',notConnected:'Not connected',stageTitle:'Mirroring window',castPlatform:'Platform',castTransport:'Connection method',readyStatus:'Connect a device to get started.',latencyPriority:'Audio',audioBufferShort:'audio buffer',picture:'Picture',yourStyle:'Appearance',screenshot:'Save screenshot',showPreview:'Show mirror window',wirelessDebug:'Android wireless debugging',wirelessDebugNote:'Enable Wireless debugging in Developer options. Pairing and connection may use different ports.',pairAddress:'Pairing address',pairCode:'Six-digit pairing code',pair:'Pair',connectAddress:'Connection address',connectDevice:'Connect device',mediaSubtitle:'Resolution, frame rate and encoding changes apply to the next connection.',navHome:'Mirror',navMedia:'Media',navLook:'Style',navParts:'Packs',navTools:'Tools',mediaAudio:'Audio',mediaVideo:'Video',mediaAdvanced:'Advanced',nextConnection:'Changes apply to the next connection',audioTitle:'Sound & latency',playAudio:'Play sound on this computer',audioSupport:'Android audio requires Android 11 or later.',audioBuffer:'Audio buffer',faster:'Faster',steadier:'More stable',lowLatency:'Low latency',balanced:'Balanced',stable:'Jitter tolerant',bufferNote:'A receiver buffer target, not total latency. Increase it if audio breaks up.',audioBitrate:'Audio bit rate',audioOutput:'Audio output buffer',outputNote:'Default: 10 ms. Change only if needed.',appleBitrate:'Apple devices choose their audio and video encoding bit rates. Receiver buffering and resolution limits are configurable.',videoTitle:'Picture & encoding',nativeResolution:'Adaptive resolution',nativeNote:'The device negotiates its output size and keeps its aspect ratio.',resolutionLimit:'Resolution limit',resolutionNote:'Android limits the longest edge. Apple negotiates the actual size.',fps:'Frame rate limit',codec:'Video codec',codecNote:'H.264 favors latency. Other codecs require device support.',videoBitrate:'Video bit rate',videoBuffer:'Extra video buffer',videoBufferNote:'Default: 0 ms. Display received frames promptly.',advanced:'More control',pin:'Keep mirror window on top',stayAwake:'Keep device awake while connected',screenOff:'Turn device screen off while mirroring',readOnly:'View only, without device control',record:'Also record to MKV',recordPath:'Choose recording file',appearanceSubtitle:'Choose the design, accent color and light or dark appearance.',designLanguage:'Design language',materialNote:'Clear hierarchy, tonal surfaces and expressive shapes.',fluentDesign:'Windows 11',fluentNote:'Mica-style surfaces, rounded corners and inset navigation.',windows10Design:'Windows 10',windows10Note:'Square corners, flat surfaces and a slim navigation indicator.',liquidGlass:'Liquid Glass',glassNote:'Frosted surfaces, a subtle tint and softly lit edges.',monet:'Monet colors',monetNote:'Your seed color generates palettes for light and dark modes.',customColor:'Choose your seed color',extractImage:'From an image',extractWallpaper:'From wallpaper',display:'Display & motion',colorMode:'Light & dark',followSystem:'Follow system',light:'Light',dark:'Dark',motion:'Fluid background & motion',motionNote:'Pauses when minimized. Respects the system reduced-motion preference.',glassBlurNote:'Liquid Glass blurs the backdrop behind buttons and panels. Labels and icons stay sharp.',language:'Language',componentsSubtitle:'Manage the components used for Android and Apple mirroring.',scrcpyNote:'Official scrcpy 5.0.1 is included: ADB, audio/video forwarding, keyboard and mouse control, recording and wireless debugging.',androidSetup:'USB: enable Developer options and USB debugging, connect a data cable, then authorize debugging on the phone. Audio requires Android 11+.',appleComponentNote:'iPhoneMirror v1.8.3 components with WeiMirror’s audio latency improvements.',downloadComponents:'Download & prepare',importZip:'Import ZIP / 7z',chooseDirectory:'Choose existing folder',appleComponentSize:'The selected folder holds temporary downloads. Prepared components go in the app data folder.',appleDownloadSource:'Download source',appleAutoSource:'Auto',appleAutoSourceNote:'Auto checks both sources and tries the other one if the download fails.',appleDownloadFolder:'Download folder',appleChooseDownloadFolder:'Change download folder',appleOpenDownloadFolder:'Open download folder',architectureNote:'Apple components require 64-bit Windows. ARM64 uses an x64 worker; USB driver compatibility depends on the device and system.',toolsSubtitle:'Measure, troubleshoot, or get to know this project.',latencyTest:'Latency test page',latencyTestNote:'Export a timer to compare the device and computer displays.',diagnostics:'Export diagnostic logs',diagnosticsNote:'Receiver and audio queue logs help locate accumulated sound delay.',source:'Export complete source',sourceNote:'Desktop app, native core, build scripts and licenses.',releaseEdition:'Release',portableEdition:'Portable',aboutNote:'A local mirroring workspace for Android, iPhone and iPad.',agreement:'User agreement',openSourceLicense:'Open-source license',legalNote:'GPL-3.0-only · scrcpy and Material Color Utilities retain their respective licenses. Android, Apple and AirPlay belong to their respective owners. This is an independent project.'
};
const zh={};$$('[data-i18n]').forEach(el=>zh[el.dataset.i18n]=el.textContent);
const icons={
cast:'<rect x="2" y="3" width="20" height="15" rx="3"/><path d="m7 22 5-6 5 6Z"/>',sliders:'<path d="M5 3v7m0 4v7m7-18v12m0 4v2m7-18v3m0 4v11M2 10h6m1 9h6m1-13h6"/>',palette:'<path d="M12 3a9 9 0 1 0 0 18h2a2 2 0 0 0 1-3.7 1.4 1.4 0 0 1 .8-2.6H18a4 4 0 0 0 4-4C22 6.4 17.5 3 12 3Z"/><circle cx="7" cy="10" r=".8"/><circle cx="11" cy="7" r=".8"/><circle cx="16" cy="8" r=".8"/><circle cx="6" cy="15" r=".8"/>',box:'<path d="m12 2 9 5v10l-9 5-9-5V7Zm-9 5 9 5 9-5M12 12v10M7 4.8l9 5"/>',grid:'<rect x="3" y="3" width="7" height="7" rx="2"/><rect x="14" y="3" width="7" height="7" rx="2"/><rect x="3" y="14" width="7" height="7" rx="2"/><rect x="14" y="14" width="7" height="7" rx="2"/>',shield:'<path d="m12 2 8 3v6c0 5-4 8-8 11-4-3-8-6-8-11V5Zm-4 10 3 3 5-6"/>',sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1.5 1.5m11 11L19 19M19 5l-1.5 1.5m-11 11L5 19"/>',globe:'<circle cx="12" cy="12" r="9"/><ellipse cx="12" cy="12" rx="4" ry="9"/><path d="M3 12h18"/>',apple:'<path d="M12 7c-3-3-8-1-8 4 0 5 3 10 6 10l2-1 2 1c2 0 4-3 5-5-3-1-4-6 0-8-2-2-5-2-7-1Zm0-2c0-3 2-4 4-4 0 3-2 4-4 4Z"/>',android:'<path d="m7 4-2-2m12 2 2-2M4 12a8 8 0 0 1 16 0ZM4 15v4h16v-4M8 19v3m8-3v3M1 13v5m22-5v5"/><path d="M8 8h.01M16 8h.01"/>',usb:'<path d="M9 2v4m6-4v4M7 6h10v6l-3 3h-4l-3-3Zm5 9v7"/>',wifi:'<path d="M2 8a16 16 0 0 1 20 0M5 12a11 11 0 0 1 14 0M8 16a6 6 0 0 1 8 0M12 20h.01"/>',refresh:'<path d="M20 8a8 8 0 1 0 .5 7M20 3v5h-5"/>',info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v6m0-10h.01"/>',play:'<path d="m9 5 10 7-10 7Z"/>',stop:'<rect x="6" y="6" width="12" height="12" rx="2"/>',lock:'<rect x="5" y="10" width="14" height="11" rx="3"/><path d="M8 10V6a4 4 0 0 1 8 0v4m-4 5v2"/>',sparkles:'<path d="m12 2 2.7 7.3L22 12l-7.3 2.7L12 22l-2.7-7.3L2 12l7.3-2.7ZM20 2v4m-2-2h4"/>',wave:'<path d="M3 10v4m4-8v12m5-16v20m5-16v12m4-8v4"/>',monitor:'<rect x="2" y="3" width="20" height="14" rx="3"/><path d="M12 17v4m-5 0h10"/>',camera:'<path d="M4 6h3l2-3h6l2 3h3a2 2 0 0 1 2 2v11H2V8a2 2 0 0 1 2-2Z"/><circle cx="12" cy="12" r="4"/>',external:'<path d="M14 3h7v7m0-7L11 13M10 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-5"/>',folder:'<path d="M3 5h6l2 3h10v12H3Z"/>',layers:'<path d="m12 2 10 5-10 5L2 7Zm-10 10 10 5 10-5M2 17l10 5 10-5"/>',check:'<path d="m5 12 4 4L20 5"/>',image:'<rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8" cy="8" r="1.5"/><path d="m3 17 5-5 4 4 4-6 5 7"/>',download:'<path d="M12 2v13m-5-5 5 5 5-5M3 16v5h18v-5"/>',timer:'<circle cx="12" cy="14" r="8"/><path d="M12 6V2M9 2h6m4 5 2-2m-9 5v5l3 2"/>',file:'<path d="M5 2h9l5 5v15H5Zm9 0v6h5M8 12h8m-8 4h8"/>',code:'<path d="m8 6-6 6 6 6m8-12 6 6-6 6M14 3l-4 18"/>'
};
function icon(name){return `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true">${icons[name]||icons.cast}</svg>`}
$$('[data-icon]').forEach(el=>el.innerHTML=icon(el.dataset.icon));
const defaults={Language:navigator.language.startsWith('zh')?'zh-CN':'en',Platform:'apple',Transport:'usb',Design:'material',DesignManuallySelected:false,Seed:'#6750A4',ColorMode:'system',Motion:true,PlayAudio:true,AlwaysOnTop:false,StayAwake:false,ScreenOff:false,ReadOnly:false,ReceiverName:'WeiMirror',VideoCodec:'h264',VideoBitrate:8,AudioBitrate:128,AudioBuffer:20,AudioOutputBuffer:10,VideoBuffer:0,Width:1920,Height:1080,Fps:60,NativeResolution:true,Record:false,RecordPath:'',Serial:'',AppleDownloadSource:'auto'};
let settings={...defaults},state={busy:false,connected:false,listening:false,componentsReady:false},route='home',saveTimer,toastTimer,devices=[],nativeReady=false;
let capabilities={androidAvailable:false,appleAvailable:true},hostVisible=true;
const bridge=window.chrome?.webview;
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
const forcedColors = matchMedia('(forced-colors: active)');
let interfaceAnimations = [];
function motionEnabled() {
  return settings.Motion && hostVisible && !document.hidden && !reducedMotion.matches && !forcedColors.matches;
}
function cancelInterfaceAnimations() {
  for (const animation of interfaceAnimations) animation.cancel();
  interfaceAnimations = [];
}
function syncMotion() {
  document.body.classList.toggle('paused', !hostVisible || document.hidden);
  if (!motionEnabled()) {
    cancelInterfaceAnimations();
    $('.nav-arrived')?.classList.remove('nav-arrived');
  }
}
function animateArrival(target, id, {offset = 0, opacity = .78, duration = 200} = {}) {
  if (!motionEnabled() || !target?.animate || !target.getClientRects().length) return;
  const origin = {opacity};
  const settled = {opacity: 1};
  if (offset) {
    origin.translate = '0 ' + offset + 'px';
    settled.translate = '0 0';
  }
  interfaceAnimations.push(target.animate([origin, settled], {
    id, duration, easing: 'cubic-bezier(.2,.75,.25,1)'
  }));
}
function animateThemeChange() {
  cancelInterfaceAnimations();
  animateArrival($('.page.active'), 'theme-arrival', {duration: 220});
}
function animateLanguageChange() {
  cancelInterfaceAnimations();
  animateArrival($('.page.active'), 'language-arrival', {opacity: .85, duration: 165});
}

function tr(key){return (settings.Language==='en'?en:zh)[key]||key}
function t(zhText,enText){return settings.Language==='en'?enText:zhText}
function send(action,extra={}){if(bridge)bridge.postMessage({action,...extra});else if(action!=='save'&&action!=='ready')toast(t('请在 WeiMirror 桌面软件中使用此功能。','Use this feature in the WeiMirror desktop app.'))}
function persist(){clearTimeout(saveTimer);saveTimer=setTimeout(()=>send('save',{settings}),350)}
function toast(message){const el=$('#toast');el.textContent=String(message);el.classList.add('show');clearTimeout(toastTimer);toastTimer=setTimeout(()=>el.classList.remove('show'),6500)}
function navigate(next) {
  if (!['home','media','appearance','components','tools'].includes(next)) next='home';
  const currentButton = $('[data-route].active');
  const nextButton = document.querySelector('[data-route="' + next + '"]');
  const changed = next !== route;
  const focusWasInPage = changed && $('.page.active')?.contains(document.activeElement);
  const travel = changed && currentButton ? nextButton.offsetTop - currentButton.offsetTop : 0;
  if (changed) {
    cancelInterfaceAnimations();
    currentButton?.classList.remove('nav-arrived');
    if (travel && motionEnabled() && ['fluent','windows10'].includes(settings.Design)) {
      nextButton.style.setProperty('--nav-travel', -travel + 'px');
      nextButton.classList.add('nav-arrived');
    }
  }
  route = next;
  $$('.page').forEach(page => page.classList.toggle('active', page.id === 'page-' + route));
  $$('[data-route]').forEach(button => {
    const active = button === nextButton;
    button.classList.toggle('active', active);
    button.setAttribute('aria-current', active ? 'page' : 'false');
  });
  $('#route-label').textContent = tr({home:'workspace',media:'media',appearance:'appearance',components:'components',tools:'tools'}[route]);
  if (changed) {
    mediaJumpOffset = null;
    $('#main').scrollTop=0;
    if (route === 'media') markMediaSection('audio');
    const page = $('.page.active');
    const heading = page.querySelector('h1');
    if (focusWasInPage) {
      heading.tabIndex = -1;
      heading.focus({preventScroll: true});
    }
    animateArrival(page, 'page-arrival', {duration: 215});
    animateArrival(heading, 'heading-arrival', {offset: travel < 0 ? -9 : 9, opacity: 1, duration: 215});
  }
}
function applyLanguage(){document.documentElement.lang=settings.Language;
  $$('.color-presets button').forEach(button => {
    const label = t(button.dataset.nameZh, button.dataset.nameEn);
    button.querySelector('.swatch-name').textContent = label;
    button.setAttribute('aria-label', label);
    button.title = label;
  });$$('[data-i18n]').forEach(el=>el.textContent=tr(el.dataset.i18n));$('#language').innerHTML=(settings.Language==='en'?'简中':'EN')+icon('globe');$$('[data-route]').forEach(button=>{
    const name = tr({home:'workspace',media:'media',appearance:'appearance',components:'components',tools:'tools'}[button.dataset.route]);
    button.title = name;
    button.setAttribute('aria-label',name);
  });$$('[data-title=refresh]').forEach(b=>b.title=t('刷新设备','Refresh devices'));$('#theme-quick').title=t('切换明暗模式','Toggle light and dark');$('#scrcpy-status').textContent=capabilities.androidAvailable?t('● 官方组件已集成','● Official components included'):t('○ 组件缺失，请重新解压完整包','○ Components missing. Extract the complete package.');navigate(route);updatePlatform();updateSummary();renderDevices();updateState()}
function isDark(){return settings.ColorMode==='dark'||(settings.ColorMode==='system'&&matchMedia('(prefers-color-scheme: dark)').matches)}
function applyColors(){
  const color=argbFromHex(settings.Seed),theme=themeFromSourceColor(color),dark=isDark();
  applyTheme(theme,{target:document.documentElement,dark});
  const n=theme.palettes.neutral;document.documentElement.style.setProperty('--surface-low',hexFromArgb(n.tone(dark?6:97)));document.documentElement.style.setProperty('--surface-high',hexFromArgb(n.tone(dark?13:94)));document.documentElement.style.setProperty('--seed',settings.Seed);document.body.dataset.dark=String(dark);document.body.dataset.design=settings.Design;document.body.dataset.motion=String(settings.Motion);syncMotion();$('#seed').value=settings.Seed;$('#seed-hex').value=settings.Seed.toUpperCase();
  const tones=[10,20,30,40,50,60,70,80,90,95];$('#tonal-preview').replaceChildren(...tones.map(tone=>{const s=document.createElement('span');s.style.background=hexFromArgb(theme.palettes.primary.tone(tone));return s}));
  $$('[data-color]').forEach(b=>{const active=b.dataset.color.toUpperCase()===settings.Seed.toUpperCase();b.classList.toggle('active',active);b.setAttribute('aria-pressed',String(active))});$$('button[data-design]').forEach(b=>{b.classList.toggle('active',b.dataset.design===settings.Design);b.setAttribute('aria-pressed',String(b.dataset.design===settings.Design))});
  updateSummary();
}
function updateSummary(){
  $('#audio-summary').textContent=settings.AudioBuffer;
  const resolution=settings.NativeResolution ? tr('nativeResolution') : ($('#resolution-preset').selectedOptions[0]?.textContent||String(settings.Width)+' × '+settings.Height);
  $('#video-summary').textContent=resolution+' · '+Math.min(settings.Fps,settings.Platform==='apple'?60:120)+' fps';
  const policy=$('#design-policy');
  if(policy) policy.textContent=settings.DesignManuallySelected
    ? t('使用手动选择的主题。','Using your chosen theme.')
    : t('按 Windows 版本自动选择。','Selected automatically for your Windows version.');
  const selectedDesign=$$('button[data-design]').find(button=>button.dataset.design===settings.Design);
  $('#design-summary').textContent=selectedDesign?.querySelector('h3')?.textContent||'Material 3';
  $('#record-path').textContent=settings.Platform==='android' ? settings.RecordPath||'' : '';
  $$('[data-latency]').forEach(b=>b.classList.toggle('active',settings.AudioBuffer===({low:20,balanced:50,stable:100}[b.dataset.latency])));
  $('#audio-buffer-value').textContent=settings.AudioBuffer+' ms';
}
function applySettings(){for(const el of $$('[data-setting]')){const value=settings[el.dataset.setting];if(el.type==='checkbox')el.checked=Boolean(value);else el.value=String(value)}$('#resolution-preset').value=String(settings.Height);$('#receiver-name').value=settings.ReceiverName;applyLanguage();applyColors()}
function updatePlatform(){
  const android=settings.Platform==='android',wireless=settings.Transport==='wireless'; if(!android && settings.Fps>60){settings.Fps=60;document.querySelector('#fps').value=60} document.querySelectorAll('#fps option').forEach(option=>option.disabled=!android&&Number(option.value)>60);
  $$('[data-platform]').forEach(b=>{b.classList.toggle('active',b.dataset.platform===settings.Platform);b.setAttribute('aria-pressed',String(b.dataset.platform===settings.Platform))});$$('[data-transport]').forEach(b=>{b.classList.toggle('active',b.dataset.transport===settings.Transport);b.setAttribute('aria-pressed',String(b.dataset.transport===settings.Transport))});
  $('#wireless-label').textContent=android?'Wi-Fi':t('AirPlay 无线','AirPlay');$('#device-area').classList.toggle('hidden',!android&&wireless);$('#airplay-area').classList.toggle('hidden',android||!wireless);$('#wireless-tools').classList.toggle('hidden',!android||!wireless);$$('.apple-only').forEach(el=>el.classList.toggle('hidden',android));$$('.android-feature').forEach(el=>{el.classList.toggle('unsupported',!android);el.querySelectorAll('input,select,button').forEach(c=>c.disabled=!android);if(el.tagName==='BUTTON')el.disabled=!android});
  $('#connection-guide').textContent=android?t(wireless?'先在下方完成无线配对与连接，再选择设备。':'启用 USB 调试，并在设备上允许这台电脑。',wireless?'Pair and connect below, then choose your device.':'Enable USB debugging and authorize this computer on the device.'):t(wireless?'在同一局域网开启接收，再从设备的「屏幕镜像」中选择接收端。':'使用数据线连接并解锁设备，按提示选择「信任」。',wireless?'On the same network, start the receiver and select it in Screen Mirroring.':'Connect and unlock the device, then confirm Trust when prompted.');
  $('#resolution-preset').disabled=settings.NativeResolution;
  $('#adaptive-resolution-note').textContent=android?tr('nativeNote'):wireless?t('AirPlay 使用兼容档位：60 fps 对应 1080p，30 fps 对应 720p。','AirPlay uses compatible presets: 1080p at 60 fps or 720p at 30 fps.'):t('USB 尝试 2K，保持设备画面比例。','USB requests up to 2K and preserves the device aspect ratio.');
  const castLink=$('#cast-link-icon'),linkIcon=wireless?'wifi':'usb';
  if(castLink.dataset.icon!==linkIcon){castLink.dataset.icon=linkIcon;castLink.innerHTML=icon(linkIcon)}
  $('#footer-mode').textContent=settings.Platform.toUpperCase()+' / '+(wireless?(android?'WI-FI':'AIRPLAY'):'USB');
}
function renderDevices(){const select=$('#devices'),previous=settings.Serial;select.replaceChildren();const empty=document.createElement('option');empty.value='';empty.textContent=tr('emptyDevices');select.append(empty);for(const device of devices){const option=document.createElement('option');option.value=device.id;option.disabled=device.state!=='device';option.textContent=device.name+(device.state==='unauthorized'?t(' · 等待授权',' · needs authorization'):device.state==='offline'?t(' · 离线',' · offline'):'');select.append(option)}if(devices.some(d=>d.id===previous&&d.state==='device'))select.value=previous;else{const first=devices.find(d=>d.state==='device');select.value=first?.id||'';if(settings.Serial!==select.value){settings.Serial=select.value;persist()}}}
function updateState(){
  const connected=state.connected||state.listening||state.reconnecting;
  const stage=$('.stage-card');
  const sessionState=state.connected?'connected':state.reconnecting?'reconnecting':state.listening?'listening':state.busy?'busy':'idle';
  if(stage.dataset.sessionState!==sessionState) stage.dataset.sessionState=sessionState;
  const start=$('#start');start.disabled=Boolean(state.busy);start.firstElementChild.innerHTML=icon(connected?'stop':'play');$('#start-label').textContent=state.busy?t('正在处理…','Working…'):connected?t('停止投屏','Stop mirroring'):settings.Platform==='apple'&&!state.componentsReady?t('先准备投屏组件','Prepare components'):settings.Platform==='apple'&&settings.Transport==='wireless'?t('开启 AirPlay 接收','Start AirPlay receiver'):t('开始投屏','Start mirroring');
  const badge=$('#status-badge');badge.classList.toggle('connected',sessionState==='connected');badge.classList.toggle('listening',sessionState==='listening'||sessionState==='reconnecting');badge.querySelector('span').textContent=state.connected?t('已连接','Connected'):state.reconnecting?t('等待重连','Reconnecting'):state.listening?t('等待设备','Waiting for device'):state.busy?t('正在处理','Working'):tr('notConnected');
  const status=state.status||tr('readyStatus');$('#status-text').textContent=status;$('#footer-status').textContent=status;
  $('#apple-status').textContent=state.componentsReady?t('● 组件已准备好','● Components ready'):t('○ 等待准备组件','○ Components not prepared');
  $('#page-home [data-action=screenshot]').disabled=!state.canSnapshot||state.busy;
  $('#page-home [data-action=showPreview]').disabled=!Boolean(state.canShowPreview ?? state.connected);
  $$('[data-platform],[data-transport]').forEach(b=>b.disabled=state.busy||(b.dataset.platform==='apple'&&!capabilities.appleAvailable));
  $$('[data-apple-source]').forEach(button=>{
    const selected=button.dataset.appleSource===settings.AppleDownloadSource;
    button.classList.toggle('active',selected);
    button.setAttribute('aria-pressed',String(selected));
  });
  $$('[data-apple-source],[data-action=prepareApple],[data-action=importApple],[data-action=chooseApple],[data-action=chooseAppleDownloadDirectory],[data-action=openAppleDownloadDirectory]').forEach(button=>button.disabled=state.busy||!capabilities.appleAvailable);
  document.body.dataset.connected=String(Boolean(state.connected));
}
function pickSeed(value){if(!/^#[0-9a-f]{6}$/i.test(value))return;settings.Seed=value;applyColors();persist()}
function pixelsToSeed(pixels){const result=Score.score(QuantizerCelebi.quantize(pixels.map(v=>v>>>0),128));if(result.length)pickSeed(hexFromArgb(result[0]))}
const presets=[['#6750A4','紫藤 / Wisteria'],['#006A6A','青黛 / Teal'],['#385CA8','晴空 / Azure'],['#8C4A60','玫瑰 / Rose'],['#6B5E10','银杏 / Ginkgo'],['#8D4B32','陶土 / Terracotta'],['#52634F','鼠尾草 / Sage'],['#465D91','静海 / Ocean'],['#76546E','暮色 / Dusk'],['#006C4C','薄荷 / Mint'],['#5D5E62','石墨 / Graphite'],['#955000','琥珀 / Amber']];
for (const [color, name] of presets) {
  const button = document.createElement('button');
  const [zhName, enName] = name.split(' / ');
  button.type = 'button';
  button.dataset.color = color;
  button.dataset.nameZh = zhName;
  button.dataset.nameEn = enName;
  button.style.setProperty('--swatch-color', color);
  const sample = document.createElement('span');
  sample.className = 'swatch-sample';
  sample.setAttribute('aria-hidden', 'true');
  const label = document.createElement('span');
  label.className = 'swatch-name';
  button.append(sample, label);
  button.onclick = () => pickSeed(color);
  $('#color-presets').append(button);
}
const mediaJumps = $$('.media-jumps button');
const mainScroller = $('#main');
let mediaJumpOffset = null;
function markMediaSection(name) {
  for (const button of mediaJumps) {
    if (button.dataset.mediaSection === name) button.setAttribute('aria-current', 'location');
    else button.removeAttribute('aria-current');
  }
}
function jumpToMediaSection(name) {
  const target = document.getElementById('media-' + name);
  if (!target) return;
  const changed = !mediaJumps.some(button => button.dataset.mediaSection === name && button.hasAttribute('aria-current'));
  const heading = target.querySelector('h2');
  heading.focus({preventScroll: true});
  if ($('.media-jumps').offsetHeight || heading.getBoundingClientRect().top < mainScroller.getBoundingClientRect().top)
    target.scrollIntoView({block:'start', behavior:'instant'});
  // A short page may reach its scroll limit before the selected heading reaches the top.
  mediaJumpOffset = mainScroller.scrollTop;
  markMediaSection(name);
  if (changed) {
    cancelInterfaceAnimations();
    animateArrival(heading, 'section-arrival', {opacity: .6, duration: 175});
  }
}
function trackMediaScroll() {
  if (route !== 'media') return;
  const bar = $('.media-jumps');
  if (!bar.offsetHeight) return;
  const top = mainScroller.scrollTop;
  if (mediaJumpOffset !== null && Math.abs(top - mediaJumpOffset) < 1) return;
  mediaJumpOffset = null;
  const line = bar.getBoundingClientRect().bottom + 24;
  const atEnd = top > 0 && mainScroller.scrollHeight - mainScroller.clientHeight - top <= 2;
  const name = atEnd || $('#media-advanced').getBoundingClientRect().top <= line ? 'advanced'
    : $('#media-video').getBoundingClientRect().top <= line ? 'video' : 'audio';
  markMediaSection(name);
}
let mediaScrollFrame = 0;
mainScroller.addEventListener('scroll', () => {
  if (route !== 'media' || mediaScrollFrame) return;
  mediaScrollFrame = requestAnimationFrame(() => { mediaScrollFrame = 0; trackMediaScroll(); });
}, {passive:true});
window.addEventListener('resize',trackMediaScroll);
mediaJumps.forEach(button => button.onclick = () => jumpToMediaSection(button.dataset.mediaSection));
$$('[data-route]').forEach(button => {
  button.onclick = () => navigate(button.dataset.route);
  button.addEventListener('animationend', event => {
    if (event.animationName === 'nav-indicator-travel') button.classList.remove('nav-arrived');
  });
});
$('.brand').addEventListener('click', event => { event.preventDefault(); navigate('home'); });
$$('[data-go]').forEach(button => button.onclick = () => {
  navigate(button.dataset.go);
  if (button.dataset.mediaTarget) jumpToMediaSection(button.dataset.mediaTarget);
});
function animateConnectionChange() {
  cancelInterfaceAnimations();
  for (const target of $$('#device-area, #airplay-area, .connection-guide, #wireless-tools')) {
    animateArrival(target, 'connection-arrival', {offset: 5, duration: 175});
  }
}
$$('[data-platform]').forEach(button => button.onclick = () => {
  if (settings.Platform === button.dataset.platform) return;
  settings.Platform = button.dataset.platform;
  settings.Serial = '';
  devices = [];
  applySettings();
  animateConnectionChange();
  persist();
});
$$('[data-transport]').forEach(button => button.onclick = () => {
  if (settings.Transport === button.dataset.transport) return;
  settings.Transport = button.dataset.transport;
  updatePlatform();
  updateState();
  animateConnectionChange();
  persist();
});
$$('button[data-design]').forEach(button=>button.onclick=()=>{
  const changed = settings.Design !== button.dataset.design;
  settings.Design=button.dataset.design;
  settings.DesignManuallySelected=true;
  if(bridge) send('selectDesign',{design:settings.Design});
  applyColors();
  if (changed) animateThemeChange();
});
$$('[data-setting]').forEach(el => el.addEventListener(el.type === 'range' ? 'input' : 'change', () => {
  const key = el.dataset.setting;
  let value = el.type === 'checkbox' ? el.checked
    : el.type === 'number' || el.type === 'range' || key === 'Fps' ? Number(el.value) : el.value;
  if (typeof value === 'number') {
    if (!Number.isFinite(value)) return;
    if (el.min && value < Number(el.min)) value = Number(el.min);
    if (el.max && value > Number(el.max)) value = Number(el.max);
    el.value = value;
  }
  const changed = settings[key] !== value;
  const wasDark = key === 'ColorMode' && isDark();
  settings[key] = value;
  if (key === 'Language') {
    applyLanguage();
    if (changed) animateLanguageChange();
  }
  if (key === 'ColorMode' || key === 'Motion') applyColors();
  if (key === 'ColorMode' && wasDark !== isDark()) animateThemeChange();
  updatePlatform();
  updateSummary();
  persist();
}));
$('#resolution-preset').onchange=e=>{const option=e.target.selectedOptions[0];settings.Width=Number(option.dataset.width);settings.Height=Number(option.value);updateSummary();persist()};
$$('[data-apple-source]').forEach(button=>button.onclick=()=>{
  settings.AppleDownloadSource=button.dataset.appleSource;
  updateState();
  persist();
});
$$('[data-action]').forEach(b=>b.onclick=()=>{if(b.dataset.action==='start'){if(settings.Platform==='apple'&&!state.componentsReady&&!state.connected){navigate('components');return}clearTimeout(saveTimer);send('start',{settings});return}if(b.dataset.action==='prepareApple'){send('prepareApple',{source:settings.AppleDownloadSource});return}send(b.dataset.action)});
$('#devices').onchange=()=>{settings.Serial=$('#devices').value;persist()};$('#receiver-name').onchange=()=>{settings.ReceiverName=$('#receiver-name').value;persist()};
$('#pair-button').onclick=()=>{send('pair',{address:$('#pair-address').value.trim(),code:$('#pair-code').value.trim()});$('#pair-code').value=''};$('#connect-button').onclick=()=>send('connect',{address:$('#connect-address').value.trim()});
$('#seed').oninput=e=>pickSeed(e.target.value);$('#seed-hex').onchange=e=>pickSeed(e.target.value);
$('#language').onclick = () => {
  settings.Language = settings.Language === 'en' ? 'zh-CN' : 'en';
  $('#language-select').value = settings.Language;
  applyLanguage();
  animateLanguageChange();
  persist();
};
$('#theme-quick').onclick = () => {
  settings.ColorMode = isDark() ? 'light' : 'dark';
  $('#color-mode').value = settings.ColorMode;
  applyColors();
  animateThemeChange();
  persist();
};
$$('[data-latency]').forEach(b=>b.onclick=()=>{settings.AudioBuffer={low:20,balanced:50,stable:100}[b.dataset.latency];$('#audio-buffer').value=settings.AudioBuffer;updateSummary();persist()});
$('#image-color').onclick=()=>$('#image-file').click();$('#image-file').onchange=async e=>{const file=e.target.files[0];if(!file)return;if(file.size>30*1024*1024){toast(t('请选择小于 30 MiB 的图片。','Choose an image smaller than 30 MiB.'));return}const url=URL.createObjectURL(file);try{const image=new Image();image.src=url;await image.decode();const canvas=document.createElement('canvas');canvas.width=canvas.height=64;const context=canvas.getContext('2d',{willReadFrequently:true});context.drawImage(image,0,0,64,64);const data=context.getImageData(0,0,64,64).data,pixels=[];for(let i=0;i<data.length;i+=4)if(data[i+3]>200)pixels.push((0xff000000|(data[i]<<16)|(data[i+1]<<8)|data[i+2])>>>0);pixelsToSeed(pixels);toast(t('已从图片生成莫奈配色。','Monet colors generated from your image.'))}catch{toast(t('无法读取这张图片。','This image could not be read.'))}finally{URL.revokeObjectURL(url);e.target.value=''}};
function receive(message){const {kind,data}=message;switch(kind){case'visibility':hostVisible=Boolean(data);syncMotion();break;case'init':nativeReady=true;capabilities={androidAvailable:Boolean(data.androidAvailable),appleAvailable:Boolean(data.appleAvailable)};settings={...defaults,...data.settings};if(!capabilities.appleAvailable)settings.Platform='android';state.componentsReady=data.componentsReady;$('#apple-download-directory').textContent=data.appleDownloadDirectory||'';if(data.version)$('#version-number').textContent=data.version;$('#portable-version').classList.toggle('hidden',!data.portable);$('#scrcpy-status').textContent=data.androidAvailable?t('● 官方组件已集成','● Official components included'):t('○ 组件缺失，请重新解压完整包','○ Components missing. Extract the complete package.');applySettings();break;case'state':state={...state,...data};updateState();break;case'devices':devices=data||[];renderDevices();break;case'error':toast(data);break;case'notice':toast(data);break;case'components':state.componentsReady=data.ready;updateState();break;case'appleDownloadDirectory':$('#apple-download-directory').textContent=data;break;case'recordPath':settings.RecordPath=data;updateSummary();break;case'designPreference':settings.Design=data.design;settings.DesignManuallySelected=data.manual;applyColors();break;case'previewLayout':settings.PreviewLayout=data;break;case'pin':settings.AlwaysOnTop=data;document.querySelector('[data-setting=AlwaysOnTop]').checked=data;break;case'wallpaper':pixelsToSeed(data);toast(t('已从桌面壁纸生成配色。','Colors generated from your desktop wallpaper.'));break;case'progress':$('#component-progress').classList.toggle('hidden',Boolean(data.failed));$('#component-progress').value=data.value;$('#component-progress-text').textContent=data.message;break;case'metrics':$('#live-metrics').textContent=data?`${data.width} × ${data.height} · ${Number(data.fps).toFixed(1)} fps`:'';break}}
bridge?.addEventListener('message',event=>receive(event.data));
document.addEventListener('visibilitychange', syncMotion);
reducedMotion.addEventListener('change', syncMotion);
forcedColors.addEventListener('change', syncMotion);
matchMedia('(prefers-color-scheme: dark)').addEventListener('change',()=>{if(settings.ColorMode==='system')applyColors()});
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&route!=='home')navigate('home');if(e.ctrlKey&&e.key===','){e.preventDefault();navigate('appearance')}});
// A small signed-distance refraction texture, generated locally, bends only
// the backdrop at the glass boundary. No external images or shader service.
function refractionMap(){const canvas=document.createElement('canvas');canvas.width=160;canvas.height=80;const ctx=canvas.getContext('2d'),map=ctx.createImageData(160,80);for(let y=0;y<80;y++)for(let x=0;x<160;x++){const px=x-79.5,py=y-39.5,qx=Math.abs(px)-62,qy=Math.abs(py)-22,d=Math.hypot(Math.max(qx,0),Math.max(qy,0))+Math.min(Math.max(qx,qy),0)-17;const power=Math.exp(-Math.abs(d+3)/7)*42;let nx=px/80,ny=py/40;if(qx>0&&qy>0){const n=Math.hypot(qx,qy)||1;nx=Math.sign(px)*qx/n;ny=Math.sign(py)*qy/n}const i=(y*160+x)*4;map.data[i]=128+nx*power;map.data[i+1]=128+ny*power;map.data[i+2]=128;map.data[i+3]=255}ctx.putImageData(map,0,0);$('#refraction-map').setAttribute('href',canvas.toDataURL())}
refractionMap();applySettings();if(!bridge)$('#scrcpy-status').textContent=t('桌面应用内可用','Available in the desktop app');send('ready');
// Exposed only as local test hooks; no browser-to-native capabilities added.
window.WeiMirrorUI={get settings(){return {...settings}},get state(){return {...state}},receive,navigate,icons,en,zh};
