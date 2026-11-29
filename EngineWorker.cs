// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MirrorDesk
{
    // The x64 Apple core is isolated from the x86/x64/ARM64 UI. Anonymous
    // redirected pipes are inherited only by the launched child process.
    internal static class EngineWorkerProgram
    {
        [STAThread] static int Main(string[] args)
        {
            if(args.Length>0 && args[0]=="--pipe") return AirPlay720Host.Run(args);
            if(args.Length!=2 || args[0]!="--engine-worker") return 2;
            var json=new JavaScriptSerializer { MaxJsonLength=1024*1024 };
            try {
                using(var core=new MirrorCore(args[1])) {
                    string line;
                    while((line=Console.ReadLine())!=null) {
                        object value=null; string error=null; bool quit=false;
                        try {
                            if(line.Length>8192) throw new InvalidDataException("Command is too large.");
                            var message=json.Deserialize<Dictionary<string,object>>(line);
                            string action=Convert.ToString(message["action"]);
                            Func<string,string> text=key=>Convert.ToString(message[key]);
                            Func<string,int> number=key=>Convert.ToInt32(message[key]);
                            if(action=="hello") value="ABI 18 / WeiMirror 2.0";
                            else if(action=="usb" || action=="usbFast" || action=="air") value=(action=="air" ? core.GetWirelessDevices() : core.GetUsbDevices(action=="usb")).Select(d=>new { id=d.Id,name=d.Name,state="device" }).ToArray();
                            else if(action=="listen") { core.StartWirelessConfigured(text("name"),number("width"),number("height"),number("fps")); value=true; }
                            else if(action=="wirelessState") value=(int)core.GetWirelessState();
                            else if(action=="start") {
                                bool wireless=Convert.ToBoolean(message["wireless"]);
                                var list=wireless ? core.GetWirelessDevices() : core.GetUsbDevices(false);
                                var device=list.FirstOrDefault(d=>d.Id==text("id"));
                                if(device==null) throw new InvalidOperationException("Device disconnected. Refresh and retry.");
                                int buffer=Math.Max(5,Math.Min(200,number("buffer")));
                                Environment.SetEnvironmentVariable("WEIMIRROR_AUDIO_BUFFER_MS",buffer.ToString(System.Globalization.CultureInfo.InvariantCulture));
                                core.StartConfigured(device,new IntPtr(Convert.ToInt64(message["hwnd"])),Convert.ToBoolean(message["audio"]),
                                    (uint)Math.Max(0,Math.Min(7680,number("width"))),(uint)Math.Max(0,Math.Min(4320,number("height"))),(uint)Math.Max(15,Math.Min(60,number("fps"))));
                                value=true;
                            } else if(action=="status") value=core.GetStatus();
                            else if(action=="audio") { core.SetAudio(Convert.ToBoolean(message["enabled"])); value=true; }
                            else if(action=="snapshot") { using(var frame=core.CaptureSnapshot()) MirrorCore.SaveSnapshot(frame,text("path")); value=true; }
                            else if(action=="preview") { core.ReattachPreview(new IntPtr(Convert.ToInt64(message["hwnd"]))); value=true; }
                            else if(action=="stop") { core.Stop(); core.StopWireless(); value=true; }
                            else if(action=="shutdown") { quit=true; value=true; }
                            else throw new ArgumentException("Unknown engine command.");
                        } catch(Exception ex) { error=ex.GetBaseException().Message; }
                        Console.WriteLine(json.Serialize(new { ok=error==null,value=value,error=error }));
                        Console.Out.Flush();
                        if(quit) return 0;
                    }
                }
                return 0;
            } catch(Exception ex) { Console.Error.WriteLine(ex.GetBaseException().Message); return 3; }
        }
    }

    internal sealed class EngineClient : IDisposable
    {
        Process worker;
        readonly SemaphoreSlim serial=new SemaphoreSlim(1,1);
        internal async Task Start(string engine)
        {
            if(worker!=null && !worker.HasExited) return;
            if(worker!=null) { worker.Dispose(); worker=null; }
            if(!Environment.Is64BitOperatingSystem) throw new PlatformNotSupportedException("Apple mirroring requires 64-bit Windows. Android is available on 32-bit Windows.");
            string host=Path.Combine(StudioFiles.AppRoot,"engine","WeiMirror.Engine.exe");
            if(!File.Exists(host)) throw new FileNotFoundException("Apple engine worker is missing. Extract the complete package.",host);
            string cached=await Task.Run(()=>RuntimePack.PrepareHost(engine,host));
            var info=new ProcessStartInfo(cached,ProcessArguments.Join(new[]{"--engine-worker",engine})) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(cached) };
            string logs=Path.Combine(StudioFiles.DataRoot,"logs"); Directory.CreateDirectory(logs);
            info.EnvironmentVariables["IPHONE_MIRROR_LOG_FILE"]=Path.Combine(logs,"apple-engine.log");
            worker=Process.Start(info);
            worker.ErrorDataReceived+=(s,e)=> { if(e.Data!=null) StudioFiles.Log("Apple worker "+e.Data); };
            worker.BeginErrorReadLine();
            await Call("hello");
        }
        internal async Task<object> Call(string action, params object[] pairs)
        {
            await serial.WaitAsync();
            try {
                if(worker==null || worker.HasExited) throw new IOException("Apple engine exited. Reconnect the device and retry.");
                var data=new Dictionary<string,object> { {"action",action} };
                for(int i=0;i<pairs.Length;i+=2) data.Add((string)pairs[i],pairs[i+1]);
                await worker.StandardInput.WriteLineAsync(StudioFiles.Json.Serialize(data)); await worker.StandardInput.FlushAsync();
                var line=worker.StandardOutput.ReadLineAsync();
                if(await Task.WhenAny(line,Task.Delay(25000))!=line) throw new TimeoutException("Apple engine timed out. Stop and reconnect.");
                string text=await line;
                if(text==null || text.Length>1024*1024) throw new IOException("Apple engine connection closed.");
                var result=StudioFiles.Json.Deserialize<Dictionary<string,object>>(text);
                if(!Convert.ToBoolean(result["ok"])) throw new InvalidOperationException(Convert.ToString(result["error"]));
                return result["value"];
            } catch(TimeoutException) {
                if(worker!=null && !worker.HasExited) worker.Kill();
                throw;
            } finally { serial.Release(); }
        }
        internal async Task Shutdown()
        {
            if(worker==null) return;
            try {
                if(!worker.HasExited) {
                    try { await Call("shutdown"); } catch(Exception ex) { StudioFiles.Log(ex.Message); }
                    if(!await Task.Run(()=>worker.WaitForExit(3000))) worker.Kill();
                }
            } finally { worker.Dispose(); worker=null; }
        }
        public void Dispose() { if(worker!=null) { try { worker.StandardInput.Close(); if(!worker.WaitForExit(2000)) worker.Kill(); } catch(InvalidOperationException) {} worker.Dispose(); worker=null; } serial.Dispose(); }
    }
}
