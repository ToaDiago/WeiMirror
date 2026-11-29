using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MirrorDesk
{
    internal sealed class PreviewChrome
    {
        internal readonly AppPalette Palette;
        internal readonly Color Bar, Matte;
        internal readonly int ButtonRadius;
        internal readonly bool Glass;

        internal PreviewChrome(AppPalette palette, Color bar, Color matte, int radius, bool glass=false)
        {
            Palette=palette; Bar=bar; Matte=matte; ButtonRadius=radius; Glass=glass;
        }

        internal static PreviewChrome FromSettings(StudioSettings settings)
        {
            bool dark=settings.ColorMode=="dark" || (settings.ColorMode=="system" &&
                Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",1) ?? 1)==0);
            Color seed=ColorTranslator.FromHtml(settings.Seed);
            Color Tone(string value) { return ColorTranslator.FromHtml(value); }
            Color Tint(string value,double weight) { return AppPalette.Blend(Tone(value),seed,weight); }
            var palette=new AppPalette(ThemeOptions.CustomIndex,dark,
                new CustomThemeColors(seed,Tint("#faf9fc",.025),Tint("#19191e",.045)));

            switch(settings.Design) {
                case "windows10":
                    return new PreviewChrome(palette,Tone(dark ? "#242424" : "#efefef"),Tone("#151515"),0);
                case "fluent":
                    return new PreviewChrome(palette,Tint(dark ? "#1c2026" : "#e9edf2",.06),Tone("#191c21"),6);
                case "glass":
                    return new PreviewChrome(palette,Tint(dark ? "#1c2633" : "#edf5f6",.10),Tint("#101b25",.08),14,true);
                default:
                    return new PreviewChrome(palette,palette.Field,Tint("#17161d",.055),18);
            }
        }

        internal Color Surface { get { return SystemInformation.HighContrast ? SystemColors.Window : Bar; } }
        internal Color Ink { get { return SystemInformation.HighContrast ? SystemColors.WindowText : Palette.Ink; } }
        internal Color Muted { get { return SystemInformation.HighContrast ? SystemColors.WindowText : Palette.Muted; } }
        internal Color Accent { get { return SystemInformation.HighContrast ? SystemColors.Highlight : Palette.Accent; } }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

        internal void ApplyCaption(IntPtr hwnd)
        {
            bool system=SystemInformation.HighContrast;
            int useDark=!system && Palette.Dark ? 1 : 0;
            if(DwmSetWindowAttribute(hwnd,20,ref useDark,4)!=0) DwmSetWindowAttribute(hwnd,19,ref useDark,4);
            int caption=system ? -1 : ColorTranslator.ToWin32(Bar);
            int text=system ? -1 : ColorTranslator.ToWin32(Ink);
            int border=system ? -1 : ColorTranslator.ToWin32(AppPalette.Blend(Bar,Ink,.19));
            int corners=!system && ButtonRadius==0 ? 1 : 0;
            // Unsupported color attributes fall back to the OS caption on Windows 10.
            DwmSetWindowAttribute(hwnd,33,ref corners,4);
            DwmSetWindowAttribute(hwnd,34,ref border,4);
            DwmSetWindowAttribute(hwnd,35,ref caption,4);
            DwmSetWindowAttribute(hwnd,36,ref text,4);
        }
    }

    internal enum PreviewGlyph { Pin, Snapshot, Aspect, Full }

    internal sealed class PreviewToolButton : Button
    {
        readonly PreviewGlyph glyph;
        PreviewChrome chrome;
        bool selected, hot, pressed, compact;

        internal PreviewToolButton(PreviewGlyph glyph)
        {
            this.glyph=glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw,true);
        }

        internal bool Compact
        {
            set { if(compact!=value) { compact=value; Invalidate(); } }
        }

        internal void Style(PreviewChrome style,bool active)
        {
            chrome=style; selected=active; Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot=pressed=false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed=e.Button==MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed=false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if(chrome==null) { base.OnPaint(e); return; }
            var g=e.Graphics;
            g.Clear(chrome.Surface);
            var box=Rectangle.Inflate(ClientRectangle,-1,-1);
            if(box.Width<4 || box.Height<4) return;
            var p=chrome.Palette;
            bool contrast=SystemInformation.HighContrast;
            bool active=Enabled && selected;
            var ink=Enabled ? contrast && active ? SystemColors.HighlightText : chrome.Ink :
                contrast ? SystemColors.GrayText : chrome.Muted;
            var fill=contrast ? active ? SystemColors.Highlight : SystemColors.Window :
                AppPalette.Blend(chrome.Surface,p.Accent,pressed ? .28 : active ? hot ? .23 : .17 : hot && Enabled ? .10 : 0);
            var edge=contrast ? SystemColors.WindowText : AppPalette.Blend(chrome.Surface,p.Accent,active ? .65 : .18);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int radius=chrome.ButtonRadius==0 ? 0 : Math.Min(box.Height/2,chrome.ButtonRadius*Font.Height/15);
            if(radius==0) {
                using(var b=new SolidBrush(fill)) g.FillRectangle(b,box);
                using(var pen=new Pen(edge)) g.DrawRectangle(pen,box);
            } else {
                using(var shape=GlassUi.Round(box,radius))
                using(var border=new Pen(edge))
                using(var b=new LinearGradientBrush(box,chrome.Glass && !contrast ?
                    AppPalette.Blend(fill,Color.White,p.Dark ? .14 : .65) : fill,fill,90f)) {
                    g.FillPath(b,shape); g.DrawPath(border,shape);
                }
            }
            const TextFormatFlags measure=TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int size=Math.Min(box.Height-6,Font.Height+1), gap=Math.Max(4,size/3);
            int textWidth=compact ? 0 : TextRenderer.MeasureText(g,Text,Font,Size.Empty,measure).Width;
            int x=Math.Max(box.X+2,box.X+(box.Width-size-(compact ? 0 : gap+textWidth))/2);
            var state=g.Save();
            g.TranslateTransform(x,(Height-size)/2);
            g.ScaleTransform(size/24f,size/24f);
            using(var pen=new Pen(ink,1.65f) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round }) {
                switch(glyph) {
                    case PreviewGlyph.Pin:
                        g.DrawPolygon(pen,new[] { new Point(8,4),new Point(16,4),new Point(15,7),new Point(15,11),new Point(18,14),new Point(6,14),new Point(9,11),new Point(9,7) });
                        g.DrawLine(pen,12,14,12,20); break;
                    case PreviewGlyph.Snapshot:
                        g.DrawPolygon(pen,new[] { new Point(3,8),new Point(7,8),new Point(9,5),new Point(15,5),new Point(17,8),new Point(21,8),new Point(21,19),new Point(3,19) });
                        g.DrawEllipse(pen,8.5f,9.5f,7,7); break;
                    case PreviewGlyph.Aspect:
                        g.DrawRectangle(pen,3,5,18,14);
                        g.DrawLine(pen,7,15,16,9); break;
                    case PreviewGlyph.Full:
                        g.DrawLines(pen,new[] { new Point(4,10),new Point(4,5),new Point(9,5) });
                        g.DrawLines(pen,new[] { new Point(15,5),new Point(20,5),new Point(20,10) });
                        g.DrawLines(pen,new[] { new Point(20,14),new Point(20,19),new Point(15,19) });
                        g.DrawLines(pen,new[] { new Point(9,19),new Point(4,19),new Point(4,14) }); break;
                }
            }
            g.Restore(state);
            if(!compact) {
                int left=x+size+gap;
                TextRenderer.DrawText(g,Text,Font,Rectangle.FromLTRB(left,box.Top,Math.Max(left,box.Right-2),box.Bottom),
                    ink,measure | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(box,-3,-3),ink,fill);
        }
    }

    internal sealed class PreviewWaiting : Label
    {
        readonly Timer timer=new Timer { Interval=16 };
        readonly Stopwatch time=new Stopwatch();
        PreviewChrome chrome;
        internal bool Motion { get; set; }

        internal PreviewWaiting()
        {
            Name="PreviewOverlay"; Dock=DockStyle.Fill; BackColor=Theme.Stage;
            Font=Theme.Font(13); TabStop=false; UseMnemonic=false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,true);
            timer.Tick+=delegate {
                if(time.ElapsedMilliseconds>=180 || !Visible || !Motion || !PageTransition.ReadAnimationsEnabled()) timer.Stop();
                Invalidate();
            };
        }

        internal void ApplyChrome(PreviewChrome value) { chrome=value; Invalidate(); }
        internal void Reveal()
        {
            if(!Motion || SystemInformation.HighContrast || !PageTransition.ReadAnimationsEnabled()) return;
            time.Restart(); timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool contrast=SystemInformation.HighContrast;
            Color matte=contrast ? SystemColors.Window : chrome?.Matte ?? Theme.Stage;
            e.Graphics.Clear(matte);
            int em=Font.Height, icon=Math.Min(em*3,ClientSize.Height/4);
            if(icon<4) return;
            double rest=timer.Enabled ? Math.Max(0,1-time.Elapsed.TotalMilliseconds/180) : 0;
            Color accent=contrast ? SystemColors.WindowText :
                AppPalette.Blend(chrome?.Palette.Accent ?? Theme.Accent,Color.White,.57);
            var badge=new Rectangle((Width-icon)/2,Height/2-icon-em/2,icon,icon);
            if(!contrast && chrome?.ButtonRadius!=0) {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=GlassUi.Round(badge,Math.Max(4,em/2)))
                using(var fill=new SolidBrush(AppPalette.Blend(matte,accent,.08)))
                using(var edge=new Pen(AppPalette.Blend(matte,accent,.28))) {
                    e.Graphics.FillPath(fill,shape);
                    e.Graphics.DrawPath(edge,shape);
                }
            }
            var glyph=Rectangle.Inflate(badge,-icon/5,-icon/5);
            glyph.Offset(0,(int)Math.Round(em*.24*rest));
            GlassUi.Glyph(e.Graphics,InterfaceGlyph.Casting,glyph,AppPalette.Blend(accent,matte,rest*.65));
            var textBox=new Rectangle(em,Height/2+em/3,Math.Max(0,Width-em*2),Math.Max(0,Height/2-em));
            TextRenderer.DrawText(e.Graphics,Text,Font,textBox,contrast ? SystemColors.WindowText : Color.FromArgb(241,242,249),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
