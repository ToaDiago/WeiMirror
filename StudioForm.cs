// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MirrorDesk
{
    internal sealed class StudioForm : Form
    {
        static readonly Size StartupClientSize = new Size(1380,880);
        readonly WebView2 browser=new WebView2 { Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(248,247,252) };
        readonly AndroidReceiver android=new AndroidReceiver();
        readonly EngineClient apple=new EngineClient();
        readonly System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer { Interval=650 };
        readonly System.Windows.Forms.Timer geometrySave=new System.Windows.Forms.Timer { Interval=500 };
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        readonly SemaphoreSlim actions=new SemaphoreSlim(1,1);
        StudioSettings settings;
        PreviewWindow preview;
        PreviewChrome previewChrome;
        string engineRoot, activePlatform, sourceId, statusZh, statusEn;
        string status { get { return T(statusZh,statusEn); } set { statusZh=statusEn=value; } }
        void SetStatus(string zh,string en) { statusZh=zh;statusEn=en; }
        bool ready,busy,polling,listening,streaming,reconnecting,closing,closed;
        object devices=new object[0];
        int idleTicks,retryTicks;
        string T(string zh,string en) { return settings.Language=="en" ? en : zh; }
        bool Android { get { return settings.Platform=="android"; } }
        public StudioForm()
        {
            Environment.SetEnvironmentVariable("WEIMIRROR_DATA_ROOT",StudioFiles.DataRoot);
            settings=StudioFiles.Load();
            if(!Environment.Is64BitOperatingSystem) settings.Platform="android";
            Text="WeiMirror · Studio"; StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.Dpi; ClientSize=StartupClientSize; MinimumSize=new Size(920,680);
            Load+=SizeForStartupMonitor;
            using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("WeiMirror.ico")) if(icon!=null) Icon=new Icon(icon);
            Controls.Add(browser); SetStatus("连接设备，开始投屏。","Connect a device to get started.");
            HandleCreated+=(s,e)=>ApplyPreviewAppearance();
            poll.Tick+=async(s,e)=>await Poll();
            geometrySave.Tick+=(s,e)=> {geometrySave.Stop();SaveCurrentSettings();};
            Shown+=async(s,e)=>await InitializeBrowser();
            FormClosing+=CloseStudio;
            Resize+=(s,e)=>Send("visibility",WindowState!=FormWindowState.Minimized);
        }
        internal static Rectangle CalculateStartupBounds(Rectangle workArea, int dpi, Size frame)
        {
            // ClientSize and the live window frame are device pixels. Scale only the desktop gutter.
            int margin = DpiLayout.Pixels(12,dpi / 96f);
            Size desired = StartupClientSize + frame;
            int width = Math.Min(desired.Width, Math.Max(1,workArea.Width - 2 * margin));
            int height = Math.Min(desired.Height, Math.Max(1,workArea.Height - 2 * margin));
            return new Rectangle(workArea.Left + (workArea.Width - width) / 2,
                workArea.Top + (workArea.Height - height) / 2,width,height);
        }

        void SizeForStartupMonitor(object sender, EventArgs e)
        {
            Load-=SizeForStartupMonitor;
            if (StartPosition != FormStartPosition.CenterScreen || WindowState != FormWindowState.Normal) return;
            // The HWND now has the launch monitor's DPI and the actual non-client frame.
            var bounds = CalculateStartupBounds(Screen.FromControl(this).WorkingArea,
                DpiLayout.Read(this), Size - ClientSize);
            MinimumSize = new Size(Math.Min(MinimumSize.Width,bounds.Width),Math.Min(MinimumSize.Height,bounds.Height));
            Bounds = bounds;
        }

        async Task InitializeBrowser()
        {
            try {
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(StudioFiles.DataRoot,"webview"));
                await browser.EnsureCoreWebView2Async(env);
                browser.CoreWebView2.Settings.AreHostObjectsAllowed=false;
                browser.CoreWebView2.Settings.IsStatusBarEnabled=false;
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled=false;
                browser.CoreWebView2.Settings.IsGeneralAutofillEnabled=false;
                browser.CoreWebView2.AddWebResourceRequestedFilter("https://weimirror.local/*",CoreWebView2WebResourceContext.All);
                browser.CoreWebView2.WebResourceRequested+=(s,e)=> {
                    var uri=new Uri(e.Request.Uri); string path=uri.AbsolutePath.TrimStart('/'); if(path=="") path="index.html";
                    var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("WeiMirror.Ui/"+path);
                    if(stream==null) { e.Response=env.CreateWebResourceResponse(new MemoryStream(),404,"Not Found",""); return; }
                    string mime=path.EndsWith(".js") ? "text/javascript" : path.EndsWith(".css") ? "text/css" : path.EndsWith(".svg") ? "image/svg+xml" : "text/html";
                    e.Response=env.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+mime+"; charset=utf-8\r\nCache-Control: no-cache\r\nContent-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'none'; object-src 'none'; frame-src 'none'; base-uri 'none'");
                };
                browser.CoreWebView2.NavigationStarting+=(s,e)=> { if(!e.Uri.StartsWith("https://weimirror.local/",StringComparison.Ordinal)) e.Cancel=true; };
                browser.CoreWebView2.NewWindowRequested+=(s,e)=>e.Handled=true;
                browser.CoreWebView2.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                browser.CoreWebView2.WebMessageReceived+=Receive;
                engineRoot=await Task.Run(()=>RuntimePack.Find());
                browser.CoreWebView2.Navigate("https://weimirror.local/");
            } catch(Exception ex) {
                StudioFiles.Log(ex.ToString());
                string message=T("界面需要 Microsoft Edge WebView2 Runtime。请运行安装包中的 WebView2 安装程序，或从微软官网下载后重新打开微映。","Microsoft Edge WebView2 Runtime is required. Install it using the bundled runtime installer or Microsoft's official download, then reopen WeiMirror.");
                MessageBox.Show(this,message,"WeiMirror",MessageBoxButtons.OK,MessageBoxIcon.Information);
                Close();
            }
        }
        async void Receive(object sender,CoreWebView2WebMessageReceivedEventArgs e)
        {
            if(closing || !e.Source.StartsWith("https://weimirror.local/",StringComparison.Ordinal)) return;
            bool ownsAction = false;
            string action=null;
            try {
                if(closing) return;
                if(e.WebMessageAsJson.Length>32768) throw new InvalidDataException("Message too large.");
                var data=StudioFiles.Json.Deserialize<Dictionary<string,object>>(e.WebMessageAsJson);
                action=Convert.ToString(data["action"]);
                if(action=="selectDesign") {
                    string design=Convert.ToString(data["design"]);
                    if (!StudioSettings.IsKnownDesign(design)) throw new ArgumentException("Unknown design.");
                    string previousDesign=settings.Design;
                    bool wasManual=settings.DesignManuallySelected;
                    try {
                        settings.Design=design;
                        settings.DesignManuallySelected=true;
                        StudioFiles.Save(settings);
                    } catch {
                        settings.Design=previousDesign;
                        settings.DesignManuallySelected=wasManual;
                        Send("designPreference",new { design=previousDesign, manual=wasManual });
                        throw;
                    }
                    ApplyPreviewAppearance();
                    return;
                }
                await actions.WaitAsync();
                ownsAction = true;
                if(closing) return;
                if(action=="ready") { ready=true; Send("init",new { settings,appleDownloadDirectory=AppleDownloadDirectory,version=typeof(StudioForm).Assembly.GetName().Version.ToString(3),portable=StudioFiles.Portable,androidAvailable=android.Available,appleAvailable=Environment.Is64BitOperatingSystem,componentsReady=engineRoot!=null }); Push(); poll.Start(); return; }
                if(action=="save") {
                    var next=ReadStudioSettings(data["settings"]);
                    if(busy) { Send("error",T("当前操作完成后再更改设置。","Wait for the current operation before changing settings.")); return; }
                    bool changed=next.Platform!=settings.Platform || next.Transport!=settings.Transport;
                    if(changed && (streaming||listening||reconnecting||android.Running)) await Stop();
                    bool audioChanged=next.PlayAudio!=settings.PlayAudio;
                    next.Design=settings.Design;
                    next.DesignManuallySelected=settings.DesignManuallySelected;
                    settings=next; StudioFiles.Save(settings);
                    if(audioChanged && streaming) await apple.Call("audio","enabled",settings.PlayAudio);
                    if(preview!=null) preview.Pinned=settings.AlwaysOnTop;
                    ApplyPreviewAppearance();
                    if(changed) { devices=new object[0]; Send("devices",devices); }
                    Push(); return;
                }
                if(busy) return;
                busy=true; Push();
                try {
                    switch(action) {
                    case "refresh": await RefreshDevices(); break;
                    case "start":
                        if(streaming||listening||reconnecting||android.Running) await Stop();
                        else {
                            if(data.ContainsKey("settings")) settings=ReadStudioSettings(data["settings"]);
                            await Start();
                        }
                        break;
                    case "stop": await Stop(); break;
                    case "prepareApple":
                        if(data.TryGetValue("source",out object source))
                            settings.AppleDownloadSource=RuntimePack.NormalizeSource(Convert.ToString(source));
                        StudioFiles.Save(settings);
                        Send("progress",new { value=0,message="" });
                        await Stop();
                        await apple.Shutdown();
                        var progress=new Progress<RuntimeProgress>(ReportComponentProgress);
                        engineRoot=await RuntimePack.PreparePackageAsync(Guid.NewGuid(),null,AppleDownloadDirectory,
                            settings.AppleDownloadSource,progress,lifetime.Token);
                        Send("components",new { ready=true }); SetStatus("Apple 组件已准备好。","Apple components are ready."); break;
                    case "chooseAppleDownloadDirectory":
                        using(var picker=new FolderBrowserDialog {
                            Description=T("选择 Apple 组件下载目录","Choose the Apple component download folder"),
                            SelectedPath=Directory.Exists(AppleDownloadDirectory) ? AppleDownloadDirectory : "",
                            ShowNewFolderButton=true })
                        {
                            if(picker.ShowDialog(this)==DialogResult.OK) {
                                string path=RuntimePack.NormalizeDownloadDirectory(picker.SelectedPath);
                                if(path.Length==0) throw new ArgumentException(T("请选择有效的下载目录。","Choose a valid download folder."));
                                string previous=settings.AppleDownloadDirectory;
                                settings.AppleDownloadDirectory=path;
                                try { StudioFiles.Save(settings); }
                                catch { settings.AppleDownloadDirectory=previous; throw; }
                                Send("appleDownloadDirectory",AppleDownloadDirectory);
                            }
                        }
                        break;
                    case "openAppleDownloadDirectory":
                        Directory.CreateDirectory(AppleDownloadDirectory);
                        Process.Start(new ProcessStartInfo(AppleDownloadDirectory) { UseShellExecute=true })?.Dispose();
                        break;
                    case "importApple":
                        using(var picker=new OpenFileDialog { Filter=T("组件压缩包 (*.zip;*.7z)|*.zip;*.7z","Component archive (*.zip;*.7z)|*.zip;*.7z") })
                            if(picker.ShowDialog(this)==DialogResult.OK) { await Stop(); await apple.Shutdown(); engineRoot=await RuntimePack.PrepareAsync(picker.FileName,new Progress<RuntimeProgress>(ReportComponentProgress),lifetime.Token); Send("components",new { ready=true }); }
                        break;
                    case "chooseApple":
                        using(var picker=new FolderBrowserDialog { Description=T("选择 iPhoneMirror v1.8.3 组件目录","Select the iPhoneMirror v1.8.3 component folder") })
                            if(picker.ShowDialog(this)==DialogResult.OK) { await Stop(); await apple.Shutdown(); engineRoot=await Task.Run(()=>RuntimePack.UseDirectory(picker.SelectedPath)); Send("components",new { ready=true }); }
                        break;
                    case "pair": await android.Pair(Convert.ToString(data["address"]),Convert.ToString(data["code"])); SetStatus("配对成功。请填写连接端口并连接。","Paired. Enter the connection port to connect."); break;
                    case "connect": await android.Connect(Convert.ToString(data["address"])); await RefreshDevices(); break;
                    case "recordPath":
                        using(var picker=new SaveFileDialog { Filter="Matroska video (*.mkv)|*.mkv",FileName="WeiMirror-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".mkv" })
                            if(picker.ShowDialog(this)==DialogResult.OK) { settings.RecordPath=picker.FileName; StudioFiles.Save(settings); Send("recordPath",settings.RecordPath); } break;
                    case "screenshot": await Screenshot(); break;
                    case "wallpaper": Send("wallpaper",WallpaperPixels()); break;
                    case "showPreview":
                        if(preview!=null) { preview.Show(); if(preview.WindowState==FormWindowState.Minimized) preview.WindowState=FormWindowState.Normal; preview.Activate(); }
                        else if(android.Running) android.ShowWindow();
                        break;
                    case "exportSource": BundledFiles.Export(this,false); break;
                    case "latency": BundledFiles.OpenBenchmark(this); break;
                    case "exportLogs": ExportLogs(); break;
                    case "license": OpenLocal("LICENSE.txt"); break;
                    case "agreement": OpenLocal(settings.Language=="en" ? "User-Agreement.en.txt" : "User-Agreement.zh-CN.txt"); break;
                    case "github": Process.Start(new ProcessStartInfo("https://github.com/TripleNova/WeiMirror") { UseShellExecute=true })?.Dispose(); break;
                    case "componentsFolder": if(engineRoot!=null) Process.Start(new ProcessStartInfo(engineRoot) { UseShellExecute=true })?.Dispose(); break;
                    default: throw new ArgumentException("Unknown action.");
                    }
                } finally { busy=false; Push(); }
            } catch(OperationCanceledException) { }
            catch(Exception ex) {
                StudioFiles.Log(ex.ToString());
                string error=ex is ComponentDownloadException ? ex.Message : ex.GetBaseException().Message;
                if(settings.Language=="en" && Regex.IsMatch(error,@"\p{IsCJKUnifiedIdeographs}")) error="Connection failed. Check device trust, components and network. Export diagnostic logs for details.";
                if(action=="prepareApple"||action=="importApple") Send("progress",new { value=0,message=error,failed=true });
                status=error; Send("error",error); Push();
            }
            finally { if (ownsAction) actions.Release(); }
        }
        string AppleDownloadDirectory { get { return RuntimePack.GetDownloadDirectory(settings.AppleDownloadDirectory); } }

        StudioSettings ReadStudioSettings(object data)
        {
            var next=StudioFiles.Json.Deserialize<StudioSettings>(StudioFiles.Json.Serialize(data));
            next.AppleDownloadDirectory=settings.AppleDownloadDirectory;
            next.Design=settings.Design;
            next.DesignManuallySelected=settings.DesignManuallySelected;
            next.Validate();
            return next;
        }

        void OpenLocal(string name)
        {
            string path=Path.Combine(StudioFiles.AppRoot,name);
            if(File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute=true })?.Dispose();
        }
        void ReportComponentProgress(RuntimeProgress progress)
        {
            SetStatus(progress.Message,progress.EnglishMessage);
            Send("progress",new { value=progress.Percent,message=status });
        }
        async Task EnsureApple()
        {
            if(engineRoot==null) throw new InvalidOperationException(T("请到「组件」准备或导入 Apple 组件。","Prepare or import Apple components in Components first."));
            await apple.Start(engineRoot);
        }
        async Task RefreshDevices()
        {
            if(Android) devices=await android.Devices();
            else { await EnsureApple(); devices=await apple.Call("usb"); }
            Send("devices",devices); SetStatus("设备列表已更新。","Device list updated.");
        }
        async Task Start()
        {
            StudioFiles.Save(settings); activePlatform=settings.Platform;
            if(Android) {
                if(settings.Record && File.Exists(settings.RecordPath)) {
                    string directory=Path.GetDirectoryName(settings.RecordPath),stem=Path.GetFileNameWithoutExtension(settings.RecordPath);
                    settings.RecordPath=Path.Combine(directory,stem+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,4)+".mkv");
                    StudioFiles.Save(settings);Send("recordPath",settings.RecordPath);
                }
                await android.Start(settings); SetStatus("Android 投屏已开始。","Android mirroring started."); return;
            }
            await EnsureApple();
            if(settings.Transport=="wireless") {
                var profile = settings.AirPlayDisplayProfile();
                await apple.Call("listen","name",settings.ReceiverName,"width",profile.Width,"height",profile.Height,"fps",profile.Fps);
                listening=true; SetStatus("AirPlay 已开启，在设备的屏幕镜像中选择 "+settings.ReceiverName,"AirPlay is ready. Select "+settings.ReceiverName); return;
            }
            if(String.IsNullOrWhiteSpace(settings.Serial)) throw new InvalidOperationException(T("请刷新并选择一台已信任的设备。","Refresh and select a trusted device."));
            await StartAppleDevice(settings.Serial,false);
        }
        async Task StartAppleDevice(string id,bool wireless,PreviewWindow retained=null)
        {
            var window=retained ?? new PreviewWindow { Icon=Icon,Pinned=settings.AlwaysOnTop,AlwaysShowToolbar=true };
            preview=window; ApplyPreviewAppearance();
            window.SetOverlay(T("等待第一帧…","Waiting for the first frame…"));
            if(retained==null) {
                window.RestorePreviewLayout(settings.PreviewLayout);
                window.SetSource(wireless ? "AirPlay · "+settings.ReceiverName : "Apple · USB");
                window.PinChanged+=(s,e)=> {settings.AlwaysOnTop=window.Pinned;SaveCurrentSettings();Send("pin",settings.AlwaysOnTop);};
                window.PreviewLayoutChanged+=(s,e)=> {settings.PreviewLayout=window.CapturePreviewLayout();Send("previewLayout",settings.PreviewLayout);geometrySave.Stop();geometrySave.Start();};
                window.StopRequested+=async(s,e)=> { await actions.WaitAsync(); try { if(!closing) { busy=true; await Stop(); } } catch(Exception ex) { status=ex.Message; } finally { busy=false; Push(); actions.Release(); } };
                window.SnapshotRequested+=async(s,e)=> { await actions.WaitAsync(); try { if(!closing) await Screenshot(); } catch(Exception ex) { Send("error",ex.Message); } finally { actions.Release(); } };
                window.Surface.HandleCreated+=async(s,e)=> { if(streaming && preview==window) try { await apple.Call("preview","hwnd",window.Surface.Handle.ToInt64()); } catch(Exception ex) { StudioFiles.Log(ex.Message); } };
                window.Show();
            }
            try {
                await apple.Call("start","id",id,"wireless",wireless,"hwnd",window.Surface.Handle.ToInt64(),"audio",settings.PlayAudio,"buffer",settings.AudioBuffer,
                    "width",settings.NativeResolution ? 0 : settings.Width,"height",settings.NativeResolution ? 0 : settings.Height,"fps",Math.Min(60,settings.Fps));
                sourceId=id; streaming=true; reconnecting=false; SetStatus("已连接，等待画面。","Connected. Waiting for video.");
            } catch { if(retained==null) {window.CloseFromController();preview=null;} throw; }
        }
        async Task Stop()
        {
            try {
                if(activePlatform=="android" || android.Running) await android.Stop();
                if(streaming || listening || reconnecting) await apple.Call("stop");
            } catch(Exception ex) {StudioFiles.Log(ex.ToString());}
            finally {
                streaming=listening=reconnecting=false;
                if(preview!=null) { preview.CloseFromController(); preview=null; }
                sourceId=null; activePlatform=null; SetStatus("投屏已停止。","Mirroring stopped."); Send("metrics",null);
            }
        }
        async Task SuspendUsb()
        {
            try {await apple.Call("stop");}catch(Exception ex){StudioFiles.Log(ex.Message);}
            streaming=false;reconnecting=true;retryTicks=0;
            SetStatus("USB 已断开，接回同一台设备后自动恢复。","USB disconnected. Reconnect the same device to resume.");
            if(preview!=null){preview.SetOverlay(status);preview.SetSnapshotAvailable(false);preview.SetStats("");}
            Send("metrics",null);
        }
        async Task Poll()
        {
            if(!ready || closing || polling || busy) return;
            if(!await actions.WaitAsync(0)) return;
            polling=true;
            try {
                if(activePlatform=="android") {
                    if(!android.Running) { activePlatform=null; SetStatus("Android 投屏已结束。","Android mirroring ended."); string text=android.LastOutput; if(text.IndexOf("ERROR",StringComparison.OrdinalIgnoreCase)>=0) Send("error",text); }
                    else if(previewChrome!=null) android.ApplyAppearance(previewChrome);
                } else if(reconnecting) {
                    if(++retryTicks%4==0 && preview!=null && !preview.IsDisposed) {
                        await EnsureApple();var candidates=(IEnumerable)await apple.Call("usbFast");
                        foreach(Dictionary<string,object> candidate in candidates)
                            if(Convert.ToString(candidate["id"])==sourceId){await StartAppleDevice(sourceId,false,preview);break;}
                    }
                } else if(listening || streaming) {
                    if(listening && !streaming) {
                        int state=Convert.ToInt32(await apple.Call("wirelessState"));
                        if(state==3 || state==0) { await Stop(); SetStatus("AirPlay 服务已中断，请重试。","AirPlay stopped. Please retry."); }
                        else if(state==2) {
                            var peers=(IEnumerable)await apple.Call("air");
                            foreach(Dictionary<string,object> peer in peers) { await StartAppleDevice(Convert.ToString(peer["id"]),true); break; }
                        }
                    }
                    if(streaming) {
                        var current=(Dictionary<string,object>)await apple.Call("status"); int state=Convert.ToInt32(current["State"]);
                        if(state==0 || state==6 || state==7) {
                            int failure=current.ContainsKey("FailureKind") ? Convert.ToInt32(current["FailureKind"]) : 0;
                            if(!listening && (failure==0 || failure==8)) await SuspendUsb();
                            else {await Stop(); SetStatus("设备已断开。请重新连接。","Device disconnected. Reconnect to continue.");}
                        }
                        else {
                            uint width=Convert.ToUInt32(current["Width"]),height=Convert.ToUInt32(current["Height"]);
                            bool video=width>0 && height>0 && Convert.ToUInt64(current["Frames"])>0;
                            if(preview!=null) { preview.SetOverlay(video ? null : T("等待画面…","Waiting for video…")); preview.SetSnapshotAvailable(video && !Convert.ToBoolean(current["ProtectedVideo"])); if(video) { preview.SetVideoSize(width,height); preview.SetStats(width+" × "+height+" · "+Convert.ToDouble(current["Fps"]).ToString("0.#")+" fps"); } }
                            Send("metrics",new { width,height,fps=current["Fps"],frames=current["Frames"] });
                        }
                    }
                } else if(Android && ++idleTicks%8==0 && android.Available) { devices=await android.Devices(); Send("devices",devices); }
                Push();
            } catch(Exception ex) {
                StudioFiles.Log(ex.ToString());
                if(streaming && !listening) await SuspendUsb();
                else if(reconnecting) SetStatus("等待同一台 USB 设备重新连接。","Waiting for the same USB device to reconnect.");
                else status=ex.GetBaseException().Message;
            }
            finally { polling=false; actions.Release(); }
        }
        void ApplyPreviewAppearance()
        {
            previewChrome=PreviewChrome.FromSettings(settings);
            if(IsHandleCreated) previewChrome.ApplyCaption(Handle);
            if(preview!=null) {
                preview.ApplyChrome(previewChrome,settings.Motion);
                preview.UseEnglish(settings.Language=="en");
            }
            android.ApplyAppearance(previewChrome,true);
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            const int SettingChange=0x001a, SystemColorChange=0x0015;
            if((message.Msg==SettingChange || message.Msg==SystemColorChange) && settings!=null && IsHandleCreated && !closing)
                ApplyPreviewAppearance();
        }
        async Task Screenshot()
        {
            using(var picker=new SaveFileDialog { Filter="PNG image (*.png)|*.png",FileName="WeiMirror-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png" }) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                if(Android) await android.Screenshot(settings.Serial,picker.FileName);
                else if(streaming) await apple.Call("snapshot","path",picker.FileName);
                else throw new InvalidOperationException(T("先连接设备。","Connect a device first."));
                Send("notice",T("截图已保存。","Screenshot saved."));
            }
        }
        object WallpaperPixels()
        {
            string path=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper",null));
            if(String.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException(T("未找到桌面壁纸，请从图片取色。","No desktop wallpaper found. Choose an image instead."));
            using(var source=Image.FromFile(path)) using(var bitmap=new Bitmap(source,new Size(48,48))) {
                var pixels=new List<uint>(); for(int y=0;y<48;y++) for(int x=0;x<48;x++) pixels.Add(unchecked((uint)bitmap.GetPixel(x,y).ToArgb())); return pixels;
            }
        }
        void ExportLogs()
        {
            using(var picker=new SaveFileDialog { Filter="ZIP archive (*.zip)|*.zip",FileName="WeiMirror-diagnostics-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip" }) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                string folder=Path.Combine(StudioFiles.DataRoot,"logs");
                using(var stream=new FileStream(picker.FileName,FileMode.Create,FileAccess.Write))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)) {
                    if(Directory.Exists(folder)) foreach(var path in Directory.EnumerateFiles(folder,"*.log")) {
                        if(new FileInfo(path).Length>20*1024*1024) continue;
                        using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) using(var target=zip.CreateEntry(Path.GetFileName(path)).Open()) input.CopyTo(target);
                    }
                }
                Send("notice",T("诊断日志已导出。","Diagnostic logs exported."));
            }
        }
        void Send(string kind,object data) { if(ready && !closed && browser.CoreWebView2!=null) browser.CoreWebView2.PostWebMessageAsJson(StudioFiles.Json.Serialize(new { kind,data })); }
        void SaveCurrentSettings() {try {StudioFiles.Save(settings);}catch(Exception ex){StudioFiles.Log(ex.Message);}}
        void Push() { Send("state",new { busy,connected=streaming||android.Running,listening,reconnecting,status,componentsReady=engineRoot!=null,platform=settings.Platform,canSnapshot=streaming||android.Running,canShowPreview=preview!=null||android.HasWindow }); }
        async void CloseStudio(object sender,FormClosingEventArgs e)
        {
            if(closed) return; e.Cancel=true; if(closing) return; closing=true; poll.Stop(); geometrySave.Stop(); lifetime.Cancel();
            await actions.WaitAsync();
            try { SaveCurrentSettings(); await Stop(); await apple.Shutdown(); }
            catch(Exception ex) { StudioFiles.Log(ex.Message); }
            finally { actions.Release(); closed=true; Close(); }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { poll.Dispose(); geometrySave.Dispose(); lifetime.Dispose(); android.Dispose(); apple.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
