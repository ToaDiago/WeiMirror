// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MirrorDesk
{
    internal static class ProcessArguments
    {
        internal static string Quote(string value) {
            if (value == null || value.IndexOf('\0') >= 0) throw new ArgumentException("Invalid process argument.");
            var result = new StringBuilder("\""); int slashes=0;
            foreach (char c in value) {
                if (c=='\\') { slashes++; continue; }
                if (c=='\"') result.Append('\\',slashes*2+1); else result.Append('\\',slashes);
                slashes=0; result.Append(c);
            }
            result.Append('\\',slashes*2); return result.Append('"').ToString();
        }
        internal static string Join(IEnumerable<string> args) { return String.Join(" ", args.Select(Quote)); }
    }
    internal sealed class AndroidDevice
    {
        public string id { get; set; }
        public string name { get; set; }
        public string state { get; set; }
    }
    internal sealed class AndroidReceiver : IDisposable
    {
        readonly string directory = Path.Combine(StudioFiles.AppRoot, "scrcpy");
        Process session;
        IntPtr styledWindow;
        readonly object outputGate = new object();
        readonly Queue<string> recentOutput = new Queue<string>();
        internal bool Running { get { try { return session != null && !session.HasExited; } catch (InvalidOperationException) { return false; } } }
        internal bool HasWindow { get { return styledWindow!=IntPtr.Zero && Running; } }
        internal bool Available { get { return File.Exists(Path.Combine(directory,"scrcpy.exe")) && File.Exists(Path.Combine(directory,"adb.exe")) && File.Exists(Path.Combine(directory,"scrcpy-server")); } }
        internal string LastOutput { get { lock(outputGate) return String.Join("\n",recentOutput); } }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        IntPtr SessionWindow()
        {
            if(!Running) return IntPtr.Zero;
            try {
                session.Refresh();
                return session.MainWindowHandle;
            } catch(InvalidOperationException) { return IntPtr.Zero; }
            catch(System.ComponentModel.Win32Exception) { return IntPtr.Zero; }
        }

        internal void ApplyAppearance(PreviewChrome chrome,bool force=false)
        {
            var window=SessionWindow();
            if(window==IntPtr.Zero || (!force && window==styledWindow)) return;
            chrome.ApplyCaption(window);
            styledWindow=window;
        }

        internal void ShowWindow()
        {
            var window=SessionWindow();
            if(window==IntPtr.Zero) return;
            if(IsIconic(window)) ShowWindowAsync(window,9);
            SetForegroundWindow(window);
        }
        internal static bool ValidSerial(string serial) { return Regex.IsMatch(serial ?? "", @"^[a-zA-Z0-9_.:\[\]%-]{1,128}$"); }
        internal static bool ValidAddress(string address) { return Regex.IsMatch(address ?? "", @"^(?:[a-zA-Z0-9][a-zA-Z0-9.\-]{0,252}|\[[0-9a-fA-F:]+\]):[0-9]{1,5}$") && Int32.TryParse(address.Substring(address.LastIndexOf(':')+1),out int port) && port>0 && port<=65535; }
        ProcessStartInfo Info(string exe, IEnumerable<string> arguments) { return new ProcessStartInfo(Path.Combine(directory,exe),ProcessArguments.Join(arguments)) { WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8 }; }
        internal async Task<string> Adb(params string[] arguments)
        {
            if (!Available) throw new FileNotFoundException("scrcpy / ADB components are missing.");
            using (var p=Process.Start(Info("adb.exe",arguments))) {
                var output=p.StandardOutput.ReadToEndAsync(); var error=p.StandardError.ReadToEndAsync();
                var exited=Task.Run(()=>p.WaitForExit(15000));
                if (!await exited) { try { p.Kill(); } catch(InvalidOperationException) {} throw new TimeoutException("ADB timed out. Check the device authorization."); }
                var text=(await output)+"\n"+(await error);
                if(p.ExitCode!=0) throw new InvalidOperationException(text.Trim());
                return text.Trim();
            }
        }
        internal async Task<AndroidDevice[]> Devices()
        {
            string output=await Adb("devices","-l");
            var list=new List<AndroidDevice>();
            foreach(var line in output.Split('\n')) {
                var match=Regex.Match(line.Trim(), @"^(\S+)\s+(device|unauthorized|offline)\b(.*)$");
                if(!match.Success || !ValidSerial(match.Groups[1].Value)) continue;
                var model=Regex.Match(match.Groups[3].Value,@"model:(\S+)");
                list.Add(new AndroidDevice { id=match.Groups[1].Value, name=(model.Success ? model.Groups[1].Value.Replace('_',' ') : match.Groups[1].Value),state=match.Groups[2].Value });
            }
            return list.ToArray();
        }
        internal async Task Pair(string address,string code)
        {
            if(!ValidAddress(address) || !Regex.IsMatch(code ?? "", "^[0-9]{6}$")) throw new ArgumentException("Use host:port and a six-digit pairing code.");
            await Adb("pair",address,code);
        }
        internal async Task Connect(string address)
        {
            if(!ValidAddress(address)) throw new ArgumentException("Use host:port.");
            string result=await Adb("connect",address);
            if(result.IndexOf("connected",StringComparison.OrdinalIgnoreCase)<0) throw new InvalidOperationException(result);
        }
        internal static string[] BuildArguments(StudioSettings settings)
        {
            settings.Validate();
            if(!ValidSerial(settings.Serial)) throw new ArgumentException("Select an authorized Android device.");
            var args=new List<string> { "--serial="+settings.Serial,"--window-title=WeiMirror · Android","--video-codec="+settings.VideoCodec,
                "--video-bit-rate="+settings.VideoBitrate+"M","--max-fps="+settings.Fps,"--video-buffer="+settings.VideoBuffer,
                "--audio-buffer="+settings.AudioBuffer,"--audio-output-buffer="+settings.AudioOutputBuffer,"--audio-codec=opus","--audio-bit-rate="+settings.AudioBitrate+"K" };
            if(!settings.NativeResolution) args.Add("--max-size="+Math.Max(settings.Width,settings.Height));
            var matte=PreviewChrome.FromSettings(settings).Matte;
            args.Add(String.Format("--background-color=#{0:X2}{1:X2}{2:X2}",matte.R,matte.G,matte.B));
            if(!settings.PlayAudio) args.Add("--no-audio");
            if(settings.AlwaysOnTop) args.Add("--always-on-top");
            if(settings.StayAwake) args.Add("--stay-awake");
            if(settings.ScreenOff) args.Add("--turn-screen-off");
            if(settings.ReadOnly) args.Add("--no-control");
            if(settings.Record) {
                if(String.IsNullOrEmpty(settings.RecordPath)) throw new ArgumentException("Choose a recording file first.");
                args.Add("--record="+settings.RecordPath);
            }
            return args.ToArray();
        }
        internal async Task Start(StudioSettings settings)
        {
            if(Running) return;
            if(!Available) throw new FileNotFoundException("scrcpy components are missing. Re-extract the complete portable package.");
            var devices=await Devices();
            var selected=devices.FirstOrDefault(d=>d.id==settings.Serial);
            if(selected==null || selected.state!="device") throw new InvalidOperationException("Unlock the phone and authorize USB debugging, then refresh.");
            var info=Info("scrcpy.exe",BuildArguments(settings));
            lock(outputGate) recentOutput.Clear();
            styledWindow=IntPtr.Zero;
            session=new Process { StartInfo=info,EnableRaisingEvents=true };
            DataReceivedEventHandler received=(s,e)=> { if(e.Data==null) return; lock(outputGate) { recentOutput.Enqueue(e.Data); while(recentOutput.Count>12) recentOutput.Dequeue(); } StudioFiles.Log("scrcpy "+e.Data); };
            session.OutputDataReceived+=received; session.ErrorDataReceived+=received;
            session.Start(); session.BeginOutputReadLine(); session.BeginErrorReadLine();
            await Task.Delay(650);
            if(!Running) throw new InvalidOperationException(LastOutput);
            ApplyAppearance(PreviewChrome.FromSettings(settings));
        }
        internal async Task Stop()
        {
            var process=session; session=null;
            if(process==null) return;
            try {
                // SDL receives its regular close request and can finalize MKV.
                if(!process.HasExited) process.CloseMainWindow();
                bool stopped=await Task.Run(()=>process.WaitForExit(5000));
                if(!stopped) { process.Kill(); await Task.Run(()=>process.WaitForExit(2000)); }
            } finally { process.Dispose(); }
        }
        internal async Task Screenshot(string serial,string path)
        {
            if(!ValidSerial(serial)) throw new ArgumentException("Invalid Android device.");
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var p=Process.Start(Info("adb.exe",new[]{"-s",serial,"exec-out","screencap","-p"})))
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    var stderr=p.StandardError.ReadToEndAsync();
                    var copy=p.StandardOutput.BaseStream.CopyToAsync(output);
                    if(await Task.WhenAny(copy,Task.Delay(15000))!=copy) { p.Kill(); throw new TimeoutException("Screenshot timed out."); }
                    await copy; await Task.Run(()=>p.WaitForExit());
                    if(p.ExitCode!=0) throw new IOException(await stderr);
                }
                using(var image=System.Drawing.Image.FromFile(temporary)) if(image.Width<1) throw new IOException("Invalid screenshot.");
                if(File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
            } finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }
        public void Dispose() { Stop().GetAwaiter().GetResult(); }
    }
}
