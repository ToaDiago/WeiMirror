using System;
using System.Drawing;
using System.Windows.Forms;

namespace MirrorDesk
{
    internal sealed partial class PreviewWindow : Form
    {
        readonly Panel toolbar = new Panel { Name="PreviewToolbar", Visible=false };
        readonly Panel stage = new Panel { Dock = DockStyle.None, BackColor = Color.Black };
        readonly Panel surface = new Panel { Name = "VideoSurface", Dock = DockStyle.Fill, BackColor = Color.Black };
        readonly PreviewWaiting overlay = new PreviewWaiting();
        readonly Label stats = Theme.Label("", 10, Theme.Muted);
        readonly Label feedback = Theme.Label("", 10, Theme.Ink);
        readonly Timer toolbarTimer = new Timer { Interval = 100 };
        readonly Timer feedbackTimer = new Timer { Interval = 4000 };
        readonly PreviewToolButton pin = new PreviewToolButton(PreviewGlyph.Pin) { Name = "PinPreview", Text = "置顶" };
        readonly PreviewToolButton snapshot = new PreviewToolButton(PreviewGlyph.Snapshot) { Name = "SaveSnapshot", Text = "截图" };
        readonly PreviewToolButton full = new PreviewToolButton(PreviewGlyph.Full) { Name = "FullPreview", Text = "全屏" };
        readonly PreviewToolButton aspect = new PreviewToolButton(PreviewGlyph.Aspect) { Name = "FollowAspect", Text = "跟随比例", AccessibleName = "窗口随画面比例调整" };
        readonly ToolTip tips = new ToolTip();
        DpiLayout previewDpi;
        PreviewChrome chrome;
        bool showToolbar;
        bool closePending, controllerClosing, snapshotAvailable, snapshotBusy, layingOut;
        string currentStats = "", snapshotMessage = "";
        bool english;
        string sourceCaption;
        string Ui(string zh,string en) { return english ? en : zh; }
        Rectangle previousBounds;
        FormWindowState previousState;

        public event EventHandler ToolbarPreferenceChanged;
        public bool AlwaysShowToolbar
        {
            get { return showToolbar; }
            set {
                if (showToolbar==value) return;
                showToolbar=value;
                LayoutTools();
                UpdateToolbar();
                if (geometryReady) {
                    preferredVideoArea=0;
                    pendingFit=followAspect && !sourceSize.IsEmpty;
                    FitIfPending();
                }
                ToolbarPreferenceChanged?.Invoke(this,EventArgs.Empty);
            }
        }
        public event EventHandler StopRequested;
        public event EventHandler PinChanged;
        public event EventHandler SnapshotRequested;
        public Panel Surface { get { return surface; } }
        public bool IsFullscreen { get; private set; }
        public bool Pinned
        {
            get { return TopMost; }
            set
            {
                if (TopMost == value) return;
                TopMost = value;
                pin.Text = value ? Ui("已置顶","Pinned") : Ui("置顶","Pin");
                StyleButton(pin,value);
                tips.SetToolTip(pin,value ? Ui("取消窗口置顶","Unpin window") : Ui("让画面显示在其他窗口之上","Keep the mirror above other windows"));
                PinChanged?.Invoke(this,EventArgs.Empty);
            }
        }

        public PreviewWindow()
        {
            Text = "微映投屏";
            Font = Theme.Font(10);
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(960, 600);
            MinimumSize = new Size(360, 240);
            BackColor = Color.Black;

            stats.Name = "PreviewStats";
            stats.Dock = DockStyle.None;
            stats.UseMnemonic = false;
            foreach (var button in new[] { pin, snapshot, aspect, full }) {
                button.Font = Font;
                button.FlatStyle = FlatStyle.Flat;
                button.UseVisualStyleBackColor = false;
                button.Cursor = Cursors.Hand;
                button.TextImageRelation = TextImageRelation.ImageBeforeText;
                button.TextAlign = ContentAlignment.MiddleCenter;
                StyleButton(button,false);
            }
            pin.AccessibleDescription = "切换画面窗口置顶";
            snapshot.AccessibleDescription = "将当前画面保存为 PNG，快捷键 Ctrl+S";
            full.AccessibleDescription = "切换全屏，快捷键 F11";
            tips.SetToolTip(pin,"让画面显示在其他窗口之上");
            tips.SetToolTip(full,"全屏 F11，退出全屏 Esc");
            tips.SetToolTip(snapshot,"保存当前画面为 PNG  ·  Ctrl+S");
            pin.Click += delegate { Pinned = !Pinned; };
            snapshot.Click += delegate { RequestSnapshot(); };
            full.Click += delegate { ToggleFullscreen(); };
            aspect.Click += delegate { ChangeAspectMode(); };
            UpdateAspectButton();
            toolbar.Controls.AddRange(new Control[] { stats, pin, snapshot, aspect, full });
            ClientSizeChanged += delegate { LayoutTools(); };
            snapshot.Enabled = false;

            overlay.Visible = false;
            stage.Controls.Add(surface);
            stage.Controls.Add(overlay);
            feedback.Name = "SnapshotFeedback";
            feedback.Dock = DockStyle.None;
            feedback.UseMnemonic = false;
            feedback.Visible = false;
            stage.Controls.Add(feedback);
            overlay.BringToFront();
            stage.SizeChanged += delegate { LayoutFeedback(); };
            feedbackTimer.Tick += delegate {
                feedbackTimer.Stop();
                snapshotMessage = "";
                DisplayFeedback();
            };
            Controls.Add(stage);
            Controls.Add(toolbar);
            toolbar.BringToFront();
            toolbar.Paint+=PaintToolbar;
            ApplyPalette(new AppPalette(0,true));
            toolbarTimer.Tick+=delegate { UpdateToolbar(); };
            Activated+=delegate { UpdateToolbar(); };
            Deactivate+=delegate { if (!showToolbar) SetToolbarVisible(false); };
            previewDpi=new DpiLayout(this);

            surface.DoubleClick += delegate { ToggleFullscreen(); };
            overlay.DoubleClick += delegate { ToggleFullscreen(); };
        }

        protected override void OnLoad(EventArgs e)
        {
            ScalePreview(DpiLayout.Read(this));
            LoadPlacement();
            chrome.ApplyCaption(Handle);
            toolbarTimer.Start();
            LayoutTools();
            base.OnLoad(e);
        }

        void ScalePreview(int dpi)
        {
            if (!previewDpi.Apply(dpi)) return;
            designMinimum=new Size(DpiLayout.Pixels(360,dpi/96f),DpiLayout.Pixels(240,dpi/96f));
            LimitMinimum(Screen.FromControl(this).WorkingArea);
            LayoutTools();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (previewDpi!=null) ScalePreview(e.DeviceDpiNew);
        }

        public void ApplyPalette(AppPalette next)
        {
            ApplyChrome(new PreviewChrome(next,next.Field,Theme.Stage,12),true);
        }

        internal void ApplyChrome(PreviewChrome next,bool motion)
        {
            chrome=next;
            if(IsHandleCreated) chrome.ApplyCaption(Handle);
            toolbar.BackColor=feedback.BackColor=next.Surface;
            stats.ForeColor=next.Muted;
            feedback.ForeColor=next.Ink;
            overlay.Motion=motion;
            overlay.ApplyChrome(next);
            foreach(var button in new[] { pin,snapshot,aspect,full })
                StyleButton(button,button==pin ? Pinned : button==aspect && followAspect);
            toolbar.Invalidate();
        }

        void StyleButton(PreviewToolButton button,bool active) { button.Style(chrome,active); }

        void PaintToolbar(object sender,PaintEventArgs e)
        {
            if(chrome==null) return;
            Color edge=SystemInformation.HighContrast ? SystemColors.WindowText :
                AppPalette.Blend(chrome.Surface,chrome.Ink,.17);
            using(var pen=new Pen(edge)) e.Graphics.DrawLine(pen,0,toolbar.Height-1,toolbar.Width,toolbar.Height-1);
            int diameter=Math.Max(5,stats.Font.Height/2), inset=Math.Max(5,Font.Height/4)*2;
            if(stats.Left<=inset || stats.Height<diameter) return;
            Color dot=overlay.Visible || currentStats.Length==0 || SystemInformation.HighContrast ? chrome.Accent :
                ColorTranslator.FromHtml(chrome.Palette.Dark ? "#86d5ab" : "#27794f");
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var brush=new SolidBrush(dot))
                e.Graphics.FillEllipse(brush,inset,stats.Top+(stats.Height-diameter)/2,diameter,diameter);
        }

        // Width breakpoints also drive the prospective video size before a device rotates.
        int ArrangeToolbar(int width,bool apply)
        {
            int gap=Math.Max(4,Font.Height/4), outer=2*gap, h=Font.Height+3*gap;
            int WidthFor(string label) { return TextRenderer.MeasureText(label,Font).Width+Font.Height+4*gap; }
            int available=Math.Max(1,width-2*outer);
            var widths=new[] { WidthFor(Ui("已置顶","Pinned")),WidthFor(snapshot.Text),WidthFor(aspect.Text),WidthFor(full.Text) };
            int group=widths[0]+widths[1]+widths[2]+widths[3]+3*gap;
            int dot=2*gap+Math.Max(5,stats.Font.Height/2);
            int minStats=TextRenderer.MeasureText("2732 × 2048 · 59.9 fps",stats.Font).Width+dot;
            bool compact=available<group+gap+minStats;
            if(compact) {
                int buttonWidth=Math.Max(1,Math.Min(h+gap,(available-3*gap)/4));
                for(int i=0;i<widths.Length;i++) widths[i]=buttonWidth;
                group=4*buttonWidth+3*gap;
            }
            bool stacked=available<group+gap+minStats;
            int top=stacked ? stats.Font.Height+2*gap : gap;
            int height=top+h+gap;
            if (!apply) return height;
            stats.SetBounds(outer+dot,gap,Math.Max(0,(stacked ? available : available-group-gap)-dot),stacked ? stats.Font.Height : h);
            var buttons=new[]{pin,snapshot,aspect,full};
            int x=width-outer-group;
            for (int i=0;i<buttons.Length;i++) {
                buttons[i].Compact=compact;
                buttons[i].SetBounds(x,top,widths[i],h);
                x+=widths[i]+gap;
            }
            return height;
        }

        int MeasureToolbarHeight(int width) { return showToolbar && !IsFullscreen ? ArrangeToolbar(width,false) : 0; }

        void UpdateToolbar()
        {
            if (IsDisposed || toolbar==null || !IsHandleCreated || !Visible) return;
            if (IsFullscreen || WindowState==FormWindowState.Minimized) { SetToolbarVisible(false); return; }
            Point mouse=PointToClient(Cursor.Position);
            bool overTop=Form.ActiveForm==this && ClientRectangle.Contains(mouse) &&
                mouse.Y < (toolbar.Visible ? toolbar.Height : Math.Max(7,Font.Height/2));
            SetToolbarVisible(showToolbar || overTop);
        }

        void SetToolbarVisible(bool visible)
        {
            if (toolbar.Visible==visible) return;
            toolbar.Visible=visible;
            DisplayFeedback();
        }
        void LayoutTools()
        {
            if (layingOut || toolbar==null || stage==null || ClientSize.Width<=0) return;
            layingOut=true;
            try {
                int width=ClientSize.Width;
                toolbar.SetBounds(0,0,width,ArrangeToolbar(width,true));
                int offset=MeasureToolbarHeight(width);
                stage.SetBounds(0,offset,width,Math.Max(0,ClientSize.Height-offset));
            }
            finally { layingOut=false; }
        }

        public void SetSnapshotAvailable(bool available)
        {
            snapshotAvailable=available;
            snapshot.Enabled=available && !snapshotBusy && !closePending && !controllerClosing;
        }

        public void SetSnapshotBusy(bool busy)
        {
            snapshotBusy=busy;
            SetSnapshotAvailable(snapshotAvailable);
        }

        void RequestSnapshot()
        {
            if (snapshot.Enabled && !IsDisposed && !closePending && !controllerClosing)
                SnapshotRequested?.Invoke(this,EventArgs.Empty);
        }

        public string ChooseSnapshotPath()
        {
            if (IsDisposed || closePending || controllerClosing) return null;
            using (var dialog = new SaveFileDialog {
                Title="保存投屏截图", Filter="PNG 图片 (*.png)|*.png", DefaultExt="png",
                AddExtension=true, OverwritePrompt=true, RestoreDirectory=true,
                FileName="微映-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png"
            }) {
                return dialog.ShowDialog(this)==DialogResult.OK ? dialog.FileName : null;
            }
        }

        public void SetSource(string name)
        {
            sourceCaption=name;
            Text = String.IsNullOrWhiteSpace(name) ? "WeiMirror" : "WeiMirror · "+name;
            if(currentStats.Length==0) DisplayFeedback();
        }
        internal void UseEnglish(bool value)
        {
            if(english==value) return;
            english=value;
            pin.Text=Pinned ? Ui("已置顶","Pinned") : Ui("置顶","Pin");
            snapshot.Text=Ui("截图","Screenshot");full.Text=Ui("全屏","Fullscreen");aspect.Text=Ui("跟随比例","Keep aspect");
            pin.AccessibleDescription=Ui("切换画面窗口置顶","Toggle always on top");
            snapshot.AccessibleDescription=Ui("将当前画面保存为 PNG，快捷键 Ctrl+S","Save a PNG screenshot · Ctrl+S");
            full.AccessibleDescription=Ui("切换全屏，快捷键 F11","Toggle fullscreen · F11");
            aspect.AccessibleName=Ui("窗口随画面比例调整","Keep the device aspect ratio");
            tips.SetToolTip(pin,Ui("切换画面窗口置顶","Toggle always on top"));
            tips.SetToolTip(full,Ui("全屏 F11，退出全屏 Esc","Fullscreen: F11 · Exit: Esc"));
            tips.SetToolTip(snapshot,Ui("保存当前画面为 PNG  ·  Ctrl+S","Save current frame as PNG · Ctrl+S"));
            UpdateAspectButton();SetSource(sourceCaption);LayoutTools();
        }

        public void SetStats(string text)
        {
            bool wasEmpty=currentStats.Length==0;
            currentStats = text ?? "";
            if(snapshotMessage.Length==0) stats.Text=StatusText;
            if(wasEmpty!=(currentStats.Length==0)) toolbar.Invalidate();
        }

        string StatusText { get { return overlay.Visible || currentStats.Length==0 ? Ui("等待画面","Waiting for video") : currentStats; } }

        public void ShowSnapshotResult(string message)
        {
            if (IsDisposed || controllerClosing || closePending) return;
            snapshotMessage = message ?? "";
            feedbackTimer.Stop();
            DisplayFeedback();
            if (snapshotMessage.Length!=0) feedbackTimer.Start();
        }

        void DisplayFeedback()
        {
            stats.Text = snapshotMessage.Length==0 ? StatusText : snapshotMessage;
            tips.SetToolTip(stats,snapshotMessage);
            feedback.Text = snapshotMessage;
            feedback.Visible = !toolbar.Visible && snapshotMessage.Length!=0;
            if (feedback.Visible) { LayoutFeedback(); feedback.BringToFront(); }
        }

        void LayoutFeedback()
        {
            if (snapshotMessage.Length==0) return;
            int pad=Math.Max(8,feedback.Font.Height/2);
            int width=Math.Min(Math.Max(1,stage.ClientSize.Width-2*pad),
                TextRenderer.MeasureText(snapshotMessage,feedback.Font).Width+2*pad);
            feedback.Padding=new Padding(pad,0,pad,0);
            feedback.SetBounds(Math.Max(0,stage.ClientSize.Width-width-pad),pad,width,feedback.Font.Height+2*pad);
        }

        public void SetOverlay(string text)
        {
            bool show = !String.IsNullOrEmpty(text);
            if(overlay.Text==(text ?? "") && overlay.Visible==show) return;
            overlay.Text = text ?? "";
            if (show) overlay.BringToFront();
            overlay.Visible = show;
            if(show) overlay.Reveal();
            toolbar.Invalidate();
            DisplayFeedback();
            if (feedback.Visible) feedback.BringToFront();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData==Keys.F8) { AlwaysShowToolbar=!AlwaysShowToolbar; return true; }
            if (keyData==(Keys.Control|Keys.R)) { ChangeAspectMode(); return true; }
            if (keyData == (Keys.Control | Keys.S))
            {
                RequestSnapshot();
                return true;
            }
            if (keyData == Keys.F11 || (keyData == Keys.Escape && IsFullscreen))
            {
                ToggleFullscreen();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void ToggleFullscreen()
        {
            if (controllerClosing || closePending || IsDisposed) return;
            arrangingWindow=true; SuspendLayout();
            try
            {
                if (IsFullscreen)
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    Bounds = previousBounds;
                    WindowState = previousState;
                    IsFullscreen = false;
                }
                else
                {
                    var screen = Screen.FromControl(this);
                    previousState = WindowState == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
                    previousBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                    WindowState = FormWindowState.Normal;
                    toolbar.Visible = false;
                    FormBorderStyle = FormBorderStyle.None;
                    Bounds = screen.Bounds;
                    IsFullscreen = true;
                }
            }
            finally { ResumeLayout(true); arrangingWindow=false; chrome.ApplyCaption(Handle); LayoutTools(); UpdateToolbar(); DisplayFeedback(); }
            FitIfPending(); RecordPlacement();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (controllerClosing || StopRequested == null) return;
            // Keep the target HWND valid while the controller detaches native capture.
            e.Cancel = true;
            if (closePending) return;
            closePending = true;
            BeginInvoke(new Action(delegate {
                if (!IsDisposed && !controllerClosing) StopRequested?.Invoke(this, EventArgs.Empty);
            }));
        }

        public void CloseFromController()
        {
            if (IsDisposed) return;
            controllerClosing = true;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                toolbarTimer.Dispose();
                feedbackTimer.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
