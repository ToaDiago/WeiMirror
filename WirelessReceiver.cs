// SPDX-License-Identifier: GPL-3.0-only
// MirrorDesk's AirPlay adapter. The native host bridge follows the public
// iPhoneMirror v1.8.3 CoreApi.h ABI. The process-global hub owns the pipe and
// feeds video and audio to the same capture session used by the USB preview.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MirrorDesk
{
    internal enum WirelessState { Off, Starting, Ready, Failed }

    internal sealed class WirelessProfile
    {
        // IDs are persisted and sent to worker processes. Keep 4 reserved for the retired profile.
        internal static readonly WirelessProfile[] Choices = {
            new WirelessProfile(0,1920,1080,60), new WirelessProfile(1,1280,720,30),
            new WirelessProfile(2,960,540,30), new WirelessProfile(3,1280,720,60,true),
            new WirelessProfile(5,2560,1440,60,true), new WirelessProfile(6,5120,2880,60)
        };
        internal const int DefaultIndex = 5;
        internal readonly int Id, Width, Height, Fps;
        internal readonly bool UsesCustomHost;
        WirelessProfile(int id,int width,int height,int fps,bool customHost=false)
        {
            Id=id; Width=width; Height=height; Fps=fps; UsesCustomHost=customHost;
        }
        internal static int IndexFromSavedId(int id)
        {
            return Array.FindIndex(Choices,p=>p.Id==(id==4 ? 0 : id));
        }
        internal static WirelessProfile FindById(int id)
        {
            return Array.Find(Choices,p=>p.Id==id);
        }
        internal static WirelessProfile Find(int width,int height,int fps)
        {
            return Array.Find(Choices,p=>p.Width==width && p.Height==height && p.Fps==fps);
        }
        internal static WirelessProfile Custom(int width,int height,int fps)
        {
            if(width<320 || width>7680 || height<240 || height>4320 || width%2!=0 || height%2!=0 || fps<15 || fps>60)
                throw new ArgumentException("AirPlay size must be even, 320–7680 × 240–4320, 15–60 fps.");
            return new WirelessProfile(7,width,height,fps,true);
        }
        public override string ToString()
        {
            if (Height==2880) return "高清自动 · 60 fps（推荐）";
            string resolution = Height==1440 ? "2K (1440p)" : Height + "p";
            return resolution + " · " + Fps + " fps" + (UsesCustomHost ? "（试验）" : "");
        }
    }

    internal sealed partial class MirrorCore
    {
        private const string HostFile = "iPhoneMirror.WirelessHost.exe";
        internal const string AirPlay720Directory = "WEIMIRROR_720_RECEIVER_DIRECTORY";
        internal const string AirPlayProfileIndex = "WEIMIRROR_AIRPLAY_PROFILE";
        internal const string AirPlayCustomProfile = "WEIMIRROR_AIRPLAY_CUSTOM";
        private static readonly string[] WirelessRuntimeFiles = {
            "airplay2dll.dll", "avcodec-58.dll", "avutil-56.dll",
            "dnssd.dll", "swresample-3.dll", "swscale-5.dll"
        };
        private readonly Stopwatch wirelessStartup = new Stopwatch();
        private bool wirelessRuntimeProbed;
        private string wirelessName;
        private int wirelessWidth, wirelessHeight, wirelessFps;

        [DllImport(CoreLibrary, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int im_wireless_receiver_start_ex(string receiverName,
            string hostPath, uint width, uint height, uint frameRate);

        [DllImport(CoreLibrary, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern int im_wireless_receiver_get_status(out int running, out int ready);

        [DllImport(CoreLibrary, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        private static extern void im_wireless_receiver_stop();

        public void StartWireless(string receiverName)
        {
            var profile=WirelessProfile.Choices[WirelessProfile.DefaultIndex];
            StartWireless(receiverName,profile.Width,profile.Height,profile.Fps);
        }

        public void StartWireless(string receiverName, int width, int height, int fps)
        {
            StartWirelessInternal(receiverName,width,height,fps,false);
        }
        public void StartWirelessConfigured(string receiverName, int width, int height, int fps)
        {
            StartWirelessInternal(receiverName,width,height,fps,true);
        }
        void StartWirelessInternal(string receiverName, int width, int height, int fps, bool allowCustom)
        {
            string name = ValidateReceiverName(receiverName);
            var profile=WirelessProfile.Find(width,height,fps);
            if(profile==null && allowCustom) profile=WirelessProfile.Custom(width,height,fps);
            if (profile==null)
                throw new ArgumentException("请选择支持的 AirPlay 分辨率和帧率。");

            lock (gate)
            {
                EnsureOpen();
                WirelessState previous = ReadWirelessState();
                bool sameSettings = string.Equals(wirelessName, name, StringComparison.Ordinal)
                    && wirelessWidth == width && wirelessHeight == height && wirelessFps == fps;
                if (sameSettings && (previous == WirelessState.Starting || previous == WirelessState.Ready))
                    return;

                string directory = Path.Combine(engineDirectory, "Wireless");
                string host = Path.Combine(directory, HostFile);
                if (!wirelessRuntimeProbed)
                {
                    CheckWirelessRuntime(directory, host);
                    wirelessRuntimeProbed = true;
                }
                if (previous != WirelessState.Off) StopWirelessLocked();

                if (profile.UsesCustomHost) {
                    // The core accepts a fixed set of profiles. The child owns the actual SDK advertisement.
                    string inherited = Environment.GetEnvironmentVariable(AirPlay720Directory);
                    string inheritedProfile = Environment.GetEnvironmentVariable(AirPlayProfileIndex);
                    string inheritedCustom = Environment.GetEnvironmentVariable(AirPlayCustomProfile);
                    try {
                        Environment.SetEnvironmentVariable(AirPlay720Directory, directory);
                        Environment.SetEnvironmentVariable(AirPlayProfileIndex,
                            profile.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        Environment.SetEnvironmentVariable(AirPlayCustomProfile, profile.Id==7 ? width+","+height+","+fps : null);
                        Check(im_wireless_receiver_start_ex(name, typeof(MirrorCore).Assembly.Location,
                            1280,720,30), "启动 " + profile + " AirPlay 接收");
                    } finally {
                        Environment.SetEnvironmentVariable(AirPlay720Directory,inherited);
                        Environment.SetEnvironmentVariable(AirPlayProfileIndex,inheritedProfile);
                        Environment.SetEnvironmentVariable(AirPlayCustomProfile,inheritedCustom);
                    }
                } else {
                    Check(im_wireless_receiver_start_ex(name, host, (uint)width, (uint)height,
                        (uint)fps), "启动 AirPlay 接收");
                }
                wirelessName = name;
                wirelessWidth = width;
                wirelessHeight = height;
                wirelessFps = fps;
                wirelessStartup.Restart();
            }
        }

        public void StopWireless()
        {
            lock (gate)
            {
                EnsureOpen();
                StopWirelessLocked();
            }
        }

        private void StopWirelessLocked()
        {
            try
            {
                if (currentDevice != null && currentDevice.Wireless) StopLocked();
            }
            finally
            {
                im_wireless_receiver_stop();
                wirelessName = null;
                wirelessFps = 0;
                wirelessStartup.Reset();
            }
        }

        public WirelessState GetWirelessState()
        {
            lock (gate)
            {
                EnsureOpen();
                return ReadWirelessState();
            }
        }

        public bool WirelessReady { get { return GetWirelessState() == WirelessState.Ready; } }
        public bool WirelessRunning
        {
            get
            {
                WirelessState state = GetWirelessState();
                return state == WirelessState.Ready || state == WirelessState.Starting;
            }
        }

        private WirelessState ReadWirelessState()
        {
            int running, ready;
            Check(im_wireless_receiver_get_status(out running, out ready), "读取 AirPlay 接收状态");
            if (running == 0) return wirelessName == null ? WirelessState.Off : WirelessState.Failed;
            if (ready != 0) return WirelessState.Ready;
            return wirelessStartup.IsRunning && wirelessStartup.Elapsed.TotalSeconds >= 20
                ? WirelessState.Failed : WirelessState.Starting;
        }

        internal static bool IsWirelessProfile(int width, int height, int fps)
        {
            return WirelessProfile.Find(width,height,fps)!=null;
        }

        internal static string ValidateReceiverName(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "WeiMirror" : name.Trim();
            // The combined host publishes a RAOP instance named 12 hex digits + '@' + name.
            // That complete DNS-SD label must fit in 63 octets (RFC 6763 §4.1.1).
            if (Encoding.UTF8.GetByteCount(name) > 50)
                throw new ArgumentException("接收名称最多可用 50 个 UTF-8 字节，请缩短名称。");
            foreach (char c in name)
            {
                if (char.IsControl(c) || c == '[' || c == ']' || c == ';' || c == '"')
                    throw new ArgumentException("接收名称含有不支持的符号，请使用文字、数字、空格或连字符。");
            }
            return name;
        }

        private static void CheckWirelessRuntime(string directory, string host)
        {
            if (!File.Exists(host)) throw new FileNotFoundException("AirPlay 接收组件不完整，缺少 " + HostFile, host);
            foreach (string file in WirelessRuntimeFiles)
            {
                string path = Path.Combine(directory, file);
                if (!File.Exists(path)) throw new FileNotFoundException("AirPlay 接收组件不完整，缺少 " + file, path);
            }
            // This upstream command only loads the decoder and checks exported
            // functions. It does not listen on any ports or advertise a receiver.
            var options = new ProcessStartInfo(host, "--check-runtime")
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            try
            {
                using (Process probe = Process.Start(options))
                {
                    if (probe == null) throw new IOException("无法运行 AirPlay 组件自检。");
                    if (!probe.WaitForExit(6000))
                    {
                        try { probe.Kill(); }
                        catch (InvalidOperationException) { }
                        throw new TimeoutException("AirPlay 组件自检超时，请检查组件后再试。");
                    }
                    int code = probe.ExitCode;
                    if (code == 40)
                        throw new InvalidOperationException("Windows 的代码完整性策略阻止加载 AirPlay 组件。");
                    if (code != 0)
                        throw new InvalidOperationException("AirPlay 组件无法加载，请检查 v1.8.3 运行库。自检代码 " + code + "。");
                }
            }
            catch (Win32Exception error)
            {
                throw new IOException("Windows 无法启动 AirPlay 组件自检。" + error.Message, error);
            }
        }
    }
}
