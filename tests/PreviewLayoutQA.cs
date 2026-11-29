using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MirrorDesk;

internal static class PreviewLayoutQA
{
    static int count;
    static void Check(bool passed,string message) {
        if (!passed) throw new InvalidOperationException(message);
        Console.WriteLine("PASS "+message); count++;
    }
    static bool Ratio(PreviewWindow win,double ratio) {
        var s=win.Surface.ClientSize;
        return s.Height>0 && Math.Abs((double)s.Width/s.Height-ratio)<.012;
    }
    static void ToggleAspect(PreviewWindow win) {
        var key=Message.Create(win.Handle,0x100,(IntPtr)(int)(Keys.Control|Keys.R),IntPtr.Zero);
        typeof(PreviewWindow).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(win,new object[]{key,Keys.Control|Keys.R});
    }
    static void ResizeEvent(PreviewWindow win,string name) {
        typeof(PreviewWindow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(win,new object[]{EventArgs.Empty});
    }
    static PreviewWindow Open(string token) {
        var win=new PreviewWindow { Opacity=0,ShowInTaskbar=false };
        win.RestorePreviewLayout(token); win.Show(); Application.DoEvents(); return win;
    }
    static void CheckChrome(string screenshotDirectory) {
        using(var w=Open("")) {
            var settings=new StudioSettings { Design="fluent", ColorMode="dark" };
            var toolbar=w.Controls.Find("PreviewToolbar",true)[0];
            var overlay=w.Controls.Find("PreviewOverlay",true)[0];
            var pin=(Button)w.Controls.Find("PinPreview",true)[0];
            var snapshot=(Button)w.Controls.Find("SaveSnapshot",true)[0];
            var full=(Button)w.Controls.Find("FullPreview",true)[0];
            var stats=w.Controls.Find("PreviewStats",true)[0];
            IntPtr hwnd=w.Surface.Handle;
            w.AlwaysShowToolbar=true;
            w.SetSource("Apple · USB");
            w.SetOverlay("等待第一帧…");
            w.UseEnglish(false);
            w.ApplyChrome(PreviewChrome.FromSettings(settings),false);
            w.ClientSize=new Size(1080,700);
            Application.DoEvents();
            Check(overlay.Visible && w.Text=="WeiMirror · Apple · USB" && !snapshot.Enabled,"waiting chrome identifies the source without enabling capture");
            Check(overlay.Bounds==w.Surface.Bounds && overlay.Parent.Controls.GetChildIndex(overlay)<overlay.Parent.Controls.GetChildIndex(w.Surface),
                "the waiting placeholder covers the live renderer until the first frame");
            if(screenshotDirectory!=null) Capture(w,screenshotDirectory,"apple-fluent-dark.png");

            var colors=new System.Collections.Generic.HashSet<Color>();
            foreach(string design in new[]{ "material","fluent","windows10","glass" }) {
                settings.Design=design; settings.ColorMode="light";
                var colorsForDesign=PreviewChrome.FromSettings(settings);
                w.ApplyChrome(colorsForDesign,false);
                colors.Add(toolbar.BackColor);
                Check(toolbar.BackColor==colorsForDesign.Surface && w.Surface.Handle==hwnd,
                    design+" applies its toolbar palette without replacing video");
            }
            Check(SystemInformation.HighContrast || colors.Count==4,"all four light themes have distinct toolbar surfaces");

            settings.Design="windows10";
            w.ApplyChrome(PreviewChrome.FromSettings(settings),false);
            w.UseEnglish(true);
            w.SetSource("AirPlay · WeiMirror");
            w.SetOverlay("Waiting for the first frame…");
            w.ClientSize=new Size(Math.Max(390,w.MinimumSize.Width),700);
            Application.DoEvents();
            Check(pin.Left>=0 && full.Right<=toolbar.Width && snapshot.AccessibleDescription.Contains("Ctrl+S"),
                "narrow toolbar stays within the window and preserves accessibility");
            if(screenshotDirectory!=null) Capture(w,screenshotDirectory,"apple-windows10-light.png");

            w.SetOverlay(null);
            w.SetStats("1920 × 1080 · 59.9 fps");
            w.SetSnapshotAvailable(true);
            Check(!overlay.Visible && snapshot.Enabled && stats.Text=="1920 × 1080 · 59.9 fps" && w.Surface.Handle==hwnd,
                "the first frame removes the placeholder and exposes metrics and screenshot");
            int requests=0;
            w.SnapshotRequested+=delegate { requests++; };
            snapshot.PerformClick();
            Check(requests==1,"redesigned snapshot button raises the existing action");
            w.ToggleFullscreen();
            Check(!toolbar.Visible && w.Surface.Handle==hwnd,"fullscreen removes redesigned chrome and preserves the surface");
            w.ToggleFullscreen();
            Check(toolbar.Visible && w.Surface.Handle==hwnd,"returning from fullscreen restores themed controls");
        }
    }
    static void Capture(Form window,string directory,string name) {
        Directory.CreateDirectory(directory);
        using(var image=new Bitmap(window.ClientSize.Width,window.ClientSize.Height)) {
            var toolbar=window.Controls.Find("PreviewToolbar",true)[0];
            var overlay=window.Controls.Find("PreviewOverlay",true)[0];
            toolbar.DrawToBitmap(image,toolbar.Bounds);
            overlay.DrawToBitmap(image,overlay.Parent.Bounds);
            image.Save(Path.Combine(directory,name),ImageFormat.Png);
        }
    }
    [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr handle,uint result);

    [STAThread]
    static void Main(string[] args) {
        uint result=0;
        try {
            Application.EnableVisualStyles();
            var large=new Rectangle(-2560,20,2560,1440);
            var small=new Rectangle(0,40,1000,640);
            var imported=new PreviewPlacement("gone",new Rectangle(1600,700,1800,1200),large.Size,true,false);
            Check(small.Contains(imported.Restore(small,new Size(360,240))),"missing display and smaller work area produce fully visible bounds");
            var neg=new PreviewPlacement("left",new Rectangle(120,80,900,650),large.Size,false,false);
            Check(neg.Restore(large,new Size(360,240))==new Rectangle(-2440,100,900,650),"negative-coordinate monitor restores exact relative position");
            Check(PreviewPlacement.Decode("1|broken") == null && PreviewPlacement.Decode("1|!|0|0|0|0|500|500|1000|700")==null,
                "malformed layout falls back safely");
            string saved,fullscreenSaved;
            Rectangle normal;
            using(var w=Open("")) {
                var work=Screen.FromControl(w).WorkingArea;
                var hwnd=w.Surface.Handle;
                int events=0;w.PreviewLayoutChanged+=delegate {events++;};
                w.SetVideoSize(1920,1080); Application.DoEvents();
                Check(Ratio(w,16/9.0) && work.Contains(w.Bounds),"first frame fits landscape surface inside work area");
                var initial=w.Bounds;
                int before=events;
                w.SetVideoSize(1280,720);w.SetVideoSize(1280,720);Application.DoEvents();
                Check(w.Bounds==initial && events==before,"same aspect updates do not move the window or write preferences");
                w.SetVideoSize(1080,1920);Application.DoEvents();
                Check(Ratio(w,9/16.0) && work.Contains(w.Bounds) && w.Width<initial.Width && w.Surface.Handle==hwnd,"rotation fits portrait while retaining the native surface");
                w.SetVideoSize(1920,1080);Application.DoEvents();
                Check(Math.Abs(w.Width-initial.Width)<2 && Math.Abs(w.Height-initial.Height)<2,"repeated rotations retain original viewing area");
                ResizeEvent(w,"OnResizeBegin"); w.Size=new Size(Math.Min(760,work.Width),Math.Min(500,work.Height));
                ResizeEvent(w,"OnResizeEnd");Application.DoEvents();
                Check(Ratio(w,16/9.0),"manual resize lets user choose viewing size and follows ratio on release");
                var beforeFull=w.Bounds;
                w.ToggleFullscreen();var full=w.Bounds; w.SetVideoSize(1080,1920);Application.DoEvents();
                Check(w.IsFullscreen && w.Bounds==full && w.Surface.Handle==hwnd,"device rotation leaves fullscreen display geometry intact");
                var during=PreviewPlacement.Decode(w.CapturePreviewLayout());
                Check(during.RelativeBounds.Size==beforeFull.Size,"fullscreen does not become next saved normal size");
                w.ToggleFullscreen();Application.DoEvents();
                Check(!w.IsFullscreen && Ratio(w,9/16.0),"fullscreen exit applies pending rotation to normal geometry");
                w.WindowState=FormWindowState.Minimized;Application.DoEvents();
                w.SetVideoSize(1920,1080);Application.DoEvents();
                Check(w.WindowState==FormWindowState.Minimized,"rotation does not restore a minimized presentation");
                w.WindowState=FormWindowState.Normal;Application.DoEvents();
                Check(Ratio(w,16/9.0),"restoring a minimized window applies pending landscape frame");
                w.WindowState=FormWindowState.Maximized;Application.DoEvents();
                var max=w.Bounds;w.SetVideoSize(1080,1920);Application.DoEvents();
                Check(w.WindowState==FormWindowState.Maximized && w.Bounds==max,"maximized window stays maximized during rotation");
                w.WindowState=FormWindowState.Normal;Application.DoEvents();
                Check(Ratio(w,9/16.0),"restoring a maximized window applies pending portrait frame");
                ToggleAspect(w);normal=w.Bounds;
                w.SetVideoSize(1920,1080);Application.DoEvents();
                Check(normal==w.Bounds && !PreviewPlacement.Decode(w.CapturePreviewLayout()).Follow,"opt-out retains fixed size after rotation");
                w.Bounds=new Rectangle(work.Left+18,work.Top+26,Math.Min(work.Width-30,630),Math.Min(work.Height-42,468));
                Application.DoEvents();normal=w.Bounds;saved=w.CapturePreviewLayout();
                w.WindowState=FormWindowState.Minimized;Application.DoEvents();
                Check(saved==w.CapturePreviewLayout(),"minimized coordinates do not overwrite remembered placement");
                w.WindowState=FormWindowState.Normal;Application.DoEvents();w.ToggleFullscreen();fullscreenSaved=w.CapturePreviewLayout();
                w.CloseFromController();
            }
            using(var w=Open(fullscreenSaved)) {
                Check(!w.IsFullscreen && w.WindowState==FormWindowState.Normal && w.Bounds==normal &&
                    !PreviewPlacement.Decode(w.CapturePreviewLayout()).Follow,"reopened window restores display, exact normal bounds, opt-out and no fullscreen");
                w.WindowState=FormWindowState.Maximized;Application.DoEvents(); string maximized=w.CapturePreviewLayout();
                var record=PreviewPlacement.Decode(maximized);
                Check(record.Maximized && record.RelativeBounds.Size==normal.Size,"maximized windows retain restore bounds");
                using (var repeat=Open(maximized)) {
                    Check(repeat.WindowState==FormWindowState.Maximized,"maximized presentation preference restored");
                    repeat.WindowState=FormWindowState.Normal;Application.DoEvents();
                    Check(repeat.Bounds==normal,"restoring after relaunch recovers original normal bounds");
                    repeat.CloseFromController();
                }
                w.CloseFromController();
            }
            using(var w=Open(imported.Encode())) {
                Check(Screen.PrimaryScreen.WorkingArea.Contains(w.Bounds),"stale monitor identifier falls back to available primary screen");
                w.CloseFromController();
            }
            CheckChrome(args.Length==0 ? null : args[0]);
            Console.WriteLine("Preview layout and theme checks: "+count);
        } catch(Exception ex) {Console.Error.WriteLine(ex);result=1;}
        Console.Out.Flush(); Console.Error.Flush(); TerminateProcess(GetCurrentProcess(),result);
    }
}
