// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace MirrorDesk
{
    public sealed class StudioSettings
    {
        static readonly int[] ResolutionWidths = { 1280, 1920, 2560, 3840 };
        public string Language { get; set; } = DefaultLanguage();
        static string DefaultLanguage()
        {
            string installed=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\WeiMirror","InstallLanguage",null));
            return installed=="english" ? "en" : installed=="chinesesimplified" ? "zh-CN" : CultureInfo.CurrentUICulture.Name.StartsWith("zh") ? "zh-CN" : "en";
        }
        public string Platform { get; set; } = "apple";
        public string Transport { get; set; } = "usb";
        public string Design { get; set; } = "material";
        public string Seed { get; set; } = "#6750A4";
        public string ColorMode { get; set; } = "system";
        public bool Motion { get; set; } = true;
        public bool PlayAudio { get; set; } = true;
        public bool AlwaysOnTop { get; set; }
        public bool StayAwake { get; set; }
        public bool ScreenOff { get; set; }
        public bool ReadOnly { get; set; }
        public string ReceiverName { get; set; } = "WeiMirror";
        public string VideoCodec { get; set; } = "h264";
        public int VideoBitrate { get; set; } = 8;
        public int AudioBitrate { get; set; } = 128;
        public int AudioBuffer { get; set; } = 20;
        public int AudioOutputBuffer { get; set; } = 10;
        public int VideoBuffer { get; set; }
        public int Width { get; set; } = 1920;
        public int Height { get; set; } = 1080;
        public int Fps { get; set; } = 60;
        public bool NativeResolution { get; set; } = true;
        public string RecordPath { get; set; } = "";
        public bool Record { get; set; }
        public string Serial { get; set; } = "";
        public string PreviewLayout { get; set; } = "";
        public string AppleDownloadSource { get; set; } = "auto";
        public string AppleDownloadDirectory { get; set; } = "";

        public void Validate()
        {
            Language = Language == "en" ? "en" : "zh-CN";
            Platform = Platform == "android" ? "android" : "apple";
            Transport = Transport == "wireless" ? "wireless" : "usb";
            Design = Design == "glass" ? "glass" : "material";
            ColorMode = ColorMode == "dark" || ColorMode == "light" ? ColorMode : "system";
            if (!System.Text.RegularExpressions.Regex.IsMatch(Seed ?? "", "^#[0-9a-fA-F]{6}$")) Seed = "#6750A4";
            ReceiverName = MirrorCore.ValidateReceiverName(ReceiverName);
            VideoCodec = VideoCodec == "h265" || VideoCodec == "av1" ? VideoCodec : "h264";
            VideoBitrate = Clamp(VideoBitrate, 1, 100);
            AudioBitrate = Clamp(AudioBitrate, 32, 512);
            AudioBuffer = Clamp(AudioBuffer, 5, 200);
            AudioOutputBuffer = Clamp(AudioOutputBuffer, 5, 100);
            VideoBuffer = Clamp(VideoBuffer, 0, 200);
            int edge = Math.Max(Width, Height);
            if (edge <= 0) edge = 1920;
            int presetWidth = ResolutionWidths[0];
            foreach (int candidate in ResolutionWidths)
                if (Math.Abs((long)candidate - edge) < Math.Abs((long)presetWidth - edge))
                    presetWidth = candidate;
            Width = presetWidth;
            Height = presetWidth * 9 / 16;
            Fps = Clamp(Fps, 15, 120);
            Serial = Serial ?? "";
            RecordPath = RecordPath ?? "";
            PreviewLayout = PreviewLayout ?? "";
            AppleDownloadSource = RuntimePack.NormalizeSource(AppleDownloadSource);
            AppleDownloadDirectory = RuntimePack.NormalizeDownloadDirectory(AppleDownloadDirectory);
            if(PreviewLayout.Length>512) PreviewLayout="";
            if (RecordPath.Length > 1024 || (RecordPath.Length > 0 && !Path.IsPathRooted(RecordPath))) RecordPath = "";
        }

        internal WirelessProfile AirPlayDisplayProfile()
        {
            int fps = Math.Min(Fps, 60);
            if (NativeResolution)
                return fps <= 30 ? WirelessProfile.Find(1280, 720, 30) : WirelessProfile.Find(1920, 1080, 60);
            return WirelessProfile.Find(Width, Height, fps) ?? WirelessProfile.Custom(Width, Height, fps);
        }

        static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
    }

    internal static class StudioFiles
    {
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        internal static string AppRoot { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        internal static bool Portable { get { return File.Exists(Path.Combine(AppRoot, "portable.flag")); } }
        internal static string DataRoot { get { return Portable ? Path.Combine(AppRoot, "data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WeiMirror"); } }
        internal static string SettingsPath { get { return Path.Combine(DataRoot, "studio-settings.json"); } }
        internal static string LogPath { get { return Path.Combine(DataRoot, "logs", "studio.log"); } }
        internal static StudioSettings Load()
        {
            try {
                if (new FileInfo(SettingsPath).Length > 32768) return new StudioSettings();
                var settings = Json.Deserialize<StudioSettings>(File.ReadAllText(SettingsPath));
                settings.Validate(); return settings;
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidOperationException) {
                var old = PreferencesStore.ForCurrentUser().Load();
                return new StudioSettings { PlayAudio=old.PlayAudio, ReceiverName=old.ReceiverName, AlwaysOnTop=old.AlwaysOnTop, Transport=old.Wireless ? "wireless" : "usb", ColorMode=old.DarkMode ? "dark" : "system" };
            }
        }
        internal static void Save(StudioSettings settings)
        {
            settings.Validate(); Directory.CreateDirectory(DataRoot);
            var temp = SettingsPath + "." + Guid.NewGuid().ToString("N");
            try {
                File.WriteAllText(temp, Json.Serialize(settings), new UTF8Encoding(false));
                if (File.Exists(SettingsPath)) File.Replace(temp, SettingsPath, null); else File.Move(temp, SettingsPath);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal static void Log(string message)
        {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 2 * 1024 * 1024) File.Delete(LogPath);
                File.AppendAllText(LogPath, DateTime.Now.ToString("O") + " " + message.Replace("\r", " ").Replace("\n", " ") + Environment.NewLine);
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
