using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

static class StudioNativeQA
{
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static int checks;
    static void Check(bool ok,string message) { if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);checks++; }
    static Task<string> Script(object core,string source) { return (Task<string>)core.GetType().GetMethod("ExecuteScriptAsync",new[]{typeof(string)}).Invoke(core,new object[]{source}); }
    [STAThread] static int Main(string[] args)
    {
        try {
            if(args.Length>2) {var log=new StreamWriter(args[2],false){AutoFlush=true};Console.SetOut(log);Console.SetError(log);}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string app=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
            var assembly=Assembly.LoadFrom(app);
            bool verifyRestart=args.Length>3 && args[3]=="--verify-restored-theme";
            string appRoot=AppDomain.CurrentDomain.BaseDirectory;
            string settingsPath=Path.Combine(appRoot,"data","studio-settings.json");
            if(!File.Exists(Path.Combine(appRoot,"portable.flag")))
                throw new InvalidOperationException("Run the native QA executable in an isolated portable test folder.");
            if(!verifyRestart && File.Exists(settingsPath))
                throw new InvalidOperationException("The initial native QA launch requires a fresh portable test folder.");
            string expectedDesign=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",0))>=22000 ? "fluent":"windows10";
            using(var watchdog=new System.Threading.Timer(_=>{
                Console.Error.WriteLine("Native WebView2 QA timed out.");
                Environment.Exit(1);
            },null,60000,System.Threading.Timeout.Infinite)) {
            var type=assembly.GetType("MirrorDesk.StudioForm",true);
            var form=(Form)Activator.CreateInstance(type,true);
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-30000,-30000);
            form.Shown+=async(s,e)=> {
                try {
                    for(int i=0;i<250 && !(bool)type.GetField("ready",Flags).GetValue(form);i++)await Task.Delay(100);
                    var browser=type.GetField("browser",Flags).GetValue(form);
                    var core=browser.GetType().GetProperty("CoreWebView2").GetValue(browser,null);
                    if(!(bool)type.GetField("ready",Flags).GetValue(form)) {
                        Console.WriteLine("WebView2 core created: "+(core!=null));
                        if(core!=null) {Console.WriteLine(await Script(core,"document.body ? document.body.innerText : 'no body'"));Console.WriteLine(await Script(core,"location.href"));await Capture(core,Path.Combine(output,"native-failure.png"));}
                    }
                    Check((bool)type.GetField("ready",Flags).GetValue(form),"native WebView2 shell loads its embedded offline UI");
                    Check((await Script(core,"location.origin"))=="\"https://weimirror.local\"","native bridge is restricted to the app's local origin");
                    Check((await Script(core,"document.querySelectorAll('.page').length"))=="5","five functional navigation destinations are present");
                    Check((await Script(core,"document.querySelector('#version-number').textContent"))=="\"2.0.1\"","embedded workbench reports the release assembly version");
                    if(verifyRestart) {
                        Check(await Script(core,"window.WeiMirrorUI.settings.DesignManuallySelected && document.body.dataset.design === 'glass'")=="true",
                            "a new process restores the previously chosen manual theme");
                        Check(await Script(core,"document.documentElement.lang")=="\"en\"","a new process restores the saved language");
                        form.Close(); return;
                    }
                    Check(await Script(core,"document.body.dataset.design")=="\""+expectedDesign+"\"" &&
                        await Script(core,"window.WeiMirrorUI.settings.DesignManuallySelected")=="false","first launch uses the detected Windows theme");
                    await Script(core,"window.WeiMirrorUI.navigate('appearance'); if(document.documentElement.lang !== 'zh-CN') document.querySelector('#language').click();");
                    await Script(core,"document.querySelector('button[data-design='+document.body.dataset.design+']').click()");
                    for(int attempt=0;attempt<30 && (!File.Exists(settingsPath) || !File.ReadAllText(settingsPath).Contains("\"DesignManuallySelected\":true"));attempt++)await Task.Delay(20);
                    Check(File.Exists(settingsPath) && File.ReadAllText(settingsPath).Contains("\"Design\":\""+expectedDesign+"\"") &&
                        File.ReadAllText(settingsPath).Contains("\"DesignManuallySelected\":true"),"clicking the active Windows theme immediately persists an explicit choice");
                    Check((await Script(core,"document.querySelector('#version [data-i18n=releaseEdition]').textContent"))=="\"正式版\"","Chinese edition reads 正式版");
                    Check((await Script(core,"!document.querySelector('#portable-version').classList.contains('hidden')"))=="true","portable edition retains its own indicator");
                    await Capture(core,Path.Combine(output,"native-windows-auto.png"));
                    await Script(core,"window.WeiMirrorUI.navigate('appearance'); document.querySelector('button[data-design=glass]').click(); document.querySelector('#language').click();");
                    await Task.Delay(1200);
                    Check((await Script(core,"document.body.dataset.design"))=="\"glass\"","glass style switches in the actual desktop renderer");
                    Check((await Script(core,"document.documentElement.lang"))=="\"en\"","English switches without restarting the application");
                    Check((await Script(core,"document.querySelector('#version [data-i18n=releaseEdition]').textContent"))=="\"Release\"","English edition reads Release");
                    Check((await Script(core,"document.querySelector('#footer-status').textContent"))=="\"Connect a device to get started.\"","existing native status switches to English with the interface");
                    await Capture(core,Path.Combine(output,"native-glass-settings.png"));
                    string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data","studio-settings.json");
                    string savedSettings=File.ReadAllText(settings);
                    Check(savedSettings.Contains("\"Design\":\"glass\"")&&savedSettings.Contains("\"DesignManuallySelected\":true")&&savedSettings.Contains("\"Language\":\"en\""),"manual theme and language are persisted in portable local storage");
                    await Script(core,"window.chrome.webview.postMessage({action:'unknown-test-action'})");
                    await Task.Delay(200);
                    Check((await Script(core,"document.querySelector('#toast').classList.contains('show')"))=="true","unknown bridge commands are rejected and surfaced safely");
                    if(args.Length>3) {
                        using(var panel=new Panel { Width=96,Height=96,Left=0,Top=0 }) {
                            form.Controls.Add(panel);panel.BringToFront();
                            var info=new ProcessStartInfo(args[3],panel.Handle.ToInt64().ToString()) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
                            info.EnvironmentVariables["IPHONE_MIRROR_LOG_FILE"]=Path.Combine(output,"cross-process-preview.log");
                            using(var probe=Process.Start(info)) {
                                var stdout=probe.StandardOutput.ReadToEndAsync();var stderr=probe.StandardError.ReadToEndAsync();
                                if(!await Task.Run(()=>probe.WaitForExit(15000))) {probe.Kill();throw new TimeoutException("preview probe timed out");}
                                string text=await stdout,error=await stderr;Console.Write(text);
                                Check(probe.ExitCode==0,"production D3D11 preview accepts the UI process HWND: "+error);
                            }
                        }
                    }
                    Console.WriteLine(checks+" native UI checks passed ("+(Environment.Is64BitProcess?"x64":"x86")+")");
                    form.Close();
                } catch(Exception error) {Console.Error.WriteLine(error);Console.Out.Flush();Console.Error.Flush();Environment.Exit(1);}
            };
            Application.Run(form);
            }
            if(!verifyRestart) {
                string restartLog=Path.Combine(output,"native-restart.log");
                var info=new ProcessStartInfo(typeof(StudioNativeQA).Assembly.Location,
                    "\""+app+"\" \""+output.TrimEnd(Path.DirectorySeparatorChar)+"\" \""+restartLog+"\" --verify-restored-theme") {
                    UseShellExecute=false,CreateNoWindow=true
                };
                using(var second=Process.Start(info)) {
                    if(!second.WaitForExit(70000)) { second.Kill(); throw new TimeoutException("Native restart test timed out."); }
                    Check(second.ExitCode==0,"a second portable process passed its persisted-theme checks");
                }
            }
            return 0;
        } catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
    static async Task Capture(object core,string path)
    {
        var format=core.GetType().Assembly.GetType("Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat",true);
        using(var file=File.Create(path))await (Task)core.GetType().GetMethod("CapturePreviewAsync").Invoke(core,new[]{Enum.Parse(format,"Png"),(object)file});
    }
}
