using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    public class Widget : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int val, int size);
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;
        bool dwmRound = false;

        Config cfg;
        SettingsDoc doc;
        RuntimeState state;
        VolumeGuard guard;

        // clock (real, or pretend via test mode / --test-now)
        bool cliFake = false;
        DateTime cliClockStart;
        bool cfgFake = false;
        DateTime cfgClockStart;
        DateTime fakeAnchorReal = DateTime.Now;
        bool FakeActive { get { return cliFake || cfgFake; } }
        DateTime Now
        {
            get
            {
                if (cliFake) return cliClockStart.Add(DateTime.Now - fakeAnchorReal);
                if (cfgFake) return cfgClockStart.Add(DateTime.Now - fakeAnchorReal);
                return DateTime.Now;
            }
        }

        // runtime state
        ActiveWindow active;
        NextWindow next;
        bool mutedForActive = false;
        DateTime lastGuardReal = DateTime.MinValue;
        bool initializing = true;
        bool exiting = false;
        bool posDirty = false;
        bool adjusting = false;

        // toast
        string toastText = "";
        Color toastColor = Ui.Green;
        DateTime toastUntilReal = DateTime.MinValue;
        bool ToastActive { get { return toastText.Length > 0 && DateTime.Now < toastUntilReal; } }

        // pointer state
        Rectangle soundRect = Rectangle.Empty;
        Rectangle pinRect = Rectangle.Empty;
        Rectangle gearRect = Rectangle.Empty;
        bool hoverSound = false;
        bool hoverPin = false;
        bool hoverGear = false;
        bool soundDown = false;
        bool pinDown = false;
        bool gearDown = false;

        // timers
        System.Windows.Forms.Timer uiTimer;
        System.Windows.Forms.Timer syncTimer;

        // sync state
        bool syncBusy = false;
        bool syncOk = false;
        DateTime lastSyncOkReal = DateTime.MinValue;
        string syncError = "";
        List<DeviceInfo> devices = new List<DeviceInfo>();
        double serverNowMs = 0;
        int serverVer = 0;

        // look
        float scale = 1f;
        Font fontTiny, fontTitle, fontCount, fontBtn, fontEmojiBig, fontEmojiSm, fontToast;
        NotifyIcon tray;
        ContextMenuStrip menu;
        IntPtr icoIdle = IntPtr.Zero, icoMuted = IntPtr.Zero;
        Icon trayIconIdle, trayIconMuted;

        public Widget(string cliTestNow)
        {
            cfg = Store.LoadConfig();
            doc = Store.LoadSettings();
            state = Store.LoadState();
            guard = new VolumeGuard(Store.DataDir);

            if (!string.IsNullOrEmpty(cliTestNow))
            {
                DateTime t;
                if (TryParseTest(cliTestNow, out t)) { cliFake = true; cliClockStart = t; }
            }
            ResetFakeAnchor();

            try
            {
                using (Graphics g = CreateGraphics())
                    scale = Math.Max(1f, g.DpiX / 96f);
            }
            catch { scale = 1f; }

            fontTiny = Ui.MakeFont(7.5f, FontStyle.Bold);
            fontTitle = Ui.MakeFont(10.5f, FontStyle.Bold);
            fontCount = Ui.MakeMono(21f, FontStyle.Bold);
            fontBtn = Ui.MakeFont(9f, FontStyle.Bold);
            fontEmojiBig = Ui.MakeEmoji(12f);
            fontEmojiSm = Ui.MakeEmoji(9.5f);
            fontToast = Ui.MakeFont(8.25f, FontStyle.Regular);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "JamaatHush";
            BackColor = Ui.Bg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(S(280), S(54));

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int x = cfg.X, y = cfg.Y;
            if (x == int.MinValue || y == int.MinValue)
            {
                x = wa.Right - Width - S(16);
                y = wa.Bottom - Height - S(16);
            }
            ClampXY(ref x, ref y, wa);
            Location = new Point(x, y);
            ApplyRegion();

            InitTray();

            // reconcile a snapshot left behind by a previous run (crash / restart)
            DateTime now = Now;
            ActiveWindow a = SilenceEngine.ActiveAt(doc, state, now);
            guard.Recover(a, now, cfg.DeviceName);
            active = a;
            mutedForActive = a != null && guard.HasSnapshot;
            if (a != null) LogEvent("Silence is active at start for " + a.Slot.Name + " Jamaat");

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Tick += delegate { Evaluate(false); };
            syncTimer = new System.Windows.Forms.Timer();
            syncTimer.Interval = 60000;
            syncTimer.Tick += delegate { SyncNow(); };

            Shown += delegate
            {
                initializing = false;
                Evaluate(true);
                uiTimer.Start();
                syncTimer.Start();
                if (!cfg.HintShown)
                {
                    cfg.HintShown = true;
                    Store.SaveConfig(cfg);
                    SetToast("Right-click the widget or tray icon for Settings", Ui.Dim, 10);
                }
                BeginInvoke((MethodInvoker)delegate { SyncNow(); });
            };
        }

        // Windows 11 rounds the window with smooth anti-aliased corners (same as LinkDrop);
        // only fall back to a hard Region clip on older Windows.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int pref = DWMWCP_ROUND;
            try { dwmRound = DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, 4) == 0; }
            catch { dwmRound = false; }
            ApplyRegion();
        }

        // ---------- helpers ----------

        int S(int v) { return (int)Math.Round(v * scale); }
        float Sf(float v) { return v * scale; }

        static bool TryParseTest(string s, out DateTime t)
        {
            t = DateTime.Now;
            if (string.IsNullOrEmpty(s)) return false;
            if (DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return true;
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        }

        void ResetFakeAnchor()
        {
            fakeAnchorReal = DateTime.Now;
            cfgFake = false;
            if (cfg.TestMode)
            {
                DateTime t;
                if (TryParseTest(cfg.TestNow, out t)) { cfgFake = true; cfgClockStart = t; }
            }
        }

        // Skip / Extend / Enable sound made under the pretend test clock must not stick to
        // the real day's windows (a test-time pause used to hide that prayer after the test).
        void ReloadStateAfterTest()
        {
            if (!FakeActive) state = Store.LoadState();
        }

        void LogEvent(string message)
        {
            guard.Log(cfg.DeviceName, message + (FakeActive ? " [test mode]" : ""));
        }

        void ClampXY(ref int x, ref int y, Rectangle wa)
        {
            if (x > wa.Right - S(60)) x = wa.Right - Width;
            if (y > wa.Bottom - S(30)) y = wa.Bottom - Height;
            if (x < wa.Left - Width + S(60)) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
        }

        void SavePosition()
        {
            cfg.X = Left; cfg.Y = Top;
            Store.SaveConfig(cfg);
            posDirty = false;
        }

        void SetToast(string text, Color color, int seconds)
        {
            toastText = text ?? "";
            toastColor = color;
            toastUntilReal = DateTime.Now.AddSeconds(seconds);
            FitSize();
            Invalidate();
        }

        // ---------- tray ----------

        void InitTray()
        {
            int sz = Math.Max(16, SystemInformation.SmallIconSize.Width);
            icoIdle = MakeTrayHandle(false, sz);
            icoMuted = MakeTrayHandle(true, sz);
            trayIconIdle = Icon.FromHandle(icoIdle);
            trayIconMuted = Icon.FromHandle(icoMuted);

            menu = new ContextMenuStrip();
            menu.Opening += delegate { BuildTrayMenu(); };
            this.ContextMenuStrip = menu; // right-click on the widget itself opens the same menu

            tray = new NotifyIcon();
            tray.Icon = trayIconIdle;
            tray.Text = "JamaatHush";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ToggleWidget();
            };
        }

        static void SpeakerShape(Graphics g, float k, Color col)
        {
            PointF[] pts = new PointF[]
            {
                new PointF(4 * k, 12 * k), new PointF(8 * k, 12 * k), new PointF(13 * k, 7 * k),
                new PointF(13 * k, 25 * k), new PointF(8 * k, 20 * k), new PointF(4 * k, 20 * k)
            };
            using (SolidBrush b = new SolidBrush(col)) g.FillPolygon(b, pts);
            using (Pen p = new Pen(col, Math.Max(1.6f, 1.6f * k)))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawArc(p, 12 * k, 11 * k, 8 * k, 10 * k, -55, 110);
                g.DrawArc(p, 12 * k, 8 * k, 13 * k, 16 * k, -55, 110);
            }
        }

        static IntPtr MakeTrayHandle(bool muted, int size)
        {
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float k = size / 32f;
                Color bg = muted ? Ui.Danger : Ui.Accent;
                using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, size, size), size * 0.22f))
                using (SolidBrush b = new SolidBrush(bg))
                    g.FillPath(b, p);
                SpeakerShape(g, k, Color.White);
                if (muted)
                {
                    using (Pen slash = new Pen(Color.White, Math.Max(2f, 2.4f * k)))
                    {
                        slash.StartCap = LineCap.Round; slash.EndCap = LineCap.Round;
                        // dark halo so the slash reads over the speaker
                        using (Pen halo = new Pen(bg, Math.Max(3.4f, 4.2f * k)))
                        {
                            halo.StartCap = LineCap.Round; halo.EndCap = LineCap.Round;
                            g.DrawLine(halo, 6 * k, 25 * k, 26 * k, 7 * k);
                        }
                        g.DrawLine(slash, 6 * k, 25 * k, 26 * k, 7 * k);
                    }
                }
                return bmp.GetHicon();
            }
        }

        void ClearMenu()
        {
            while (menu.Items.Count > 0)
            {
                ToolStripItem it = menu.Items[0];
                menu.Items.RemoveAt(0);
                it.Dispose();
            }
        }

        void BuildTrayMenu()
        {
            ClearMenu();
            DateTime now = Now;

            ToolStripMenuItem head = new ToolStripMenuItem(active != null
                ? active.Slot.Name + " Jamaat is going on"
                : (next != null ? "Next: " + next.Slot.Name + " " + SettingsDoc.FormatTime12(next.At) : "No prayers enabled"));
            head.Enabled = false;
            menu.Items.Add(head);

            if (active != null)
            {
                ToolStripMenuItem snd = new ToolStripMenuItem("Enable sound (" + active.Slot.Name + ")");
                snd.Enabled = cfg.SoundButtonEnabled;
                snd.Click += delegate { EnableSound(); };
                menu.Items.Add(snd);

                ToolStripMenuItem ext = new ToolStripMenuItem("Extend 10 min");
                ext.Click += delegate { ExtendTen(); };
                menu.Items.Add(ext);
            }

            ToolStripMenuItem skip = new ToolStripMenuItem("Skip today");
            DayPlan plan = SilenceEngine.PlanFor(doc, now.Date);
            bool any = false;
            foreach (PrayerSlot sl in plan.Slots)
            {
                if (!sl.Enabled) continue;
                any = true;
                PrayerSlot captured = sl;
                ToolStripMenuItem it = new ToolStripMenuItem(sl.Name + "  " + SettingsDoc.FormatTime12(sl.Jamaat));
                it.Checked = state.IsSkipped(sl);
                it.Click += delegate { ToggleSkip(captured); };
                skip.DropDownItems.Add(it);
            }
            if (active != null && active.Slot.Jamaat.Date != now.Date)
            {
                PrayerSlot captured = active.Slot;
                ToolStripMenuItem it = new ToolStripMenuItem(sl2Name(captured) + "  " + SettingsDoc.FormatTime12(captured.Jamaat));
                it.Checked = state.IsSkipped(captured);
                it.Click += delegate { ToggleSkip(captured); };
                skip.DropDownItems.Add(it);
                any = true;
            }
            skip.Enabled = any;
            menu.Items.Add(skip);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem show = new ToolStripMenuItem(Visible ? "Hide widget" : "Show widget");
            show.Click += delegate { ToggleWidget(); };
            menu.Items.Add(show);

            ToolStripMenuItem pinItem = new ToolStripMenuItem("Pin widget on top");
            pinItem.Checked = cfg.OnTop;
            pinItem.Click += delegate { TogglePin(); };
            menu.Items.Add(pinItem);

            if (cfg.IsSync)
            {
                string why;
                DotColor(out why);
                ToolStripMenuItem syncItem = new ToolStripMenuItem("Sync: " + why);
                syncItem.Enabled = false;
                menu.Items.Add(syncItem);
                ToolStripMenuItem open = new ToolStripMenuItem("Open web settings page");
                open.Click += delegate { try { System.Diagnostics.Process.Start(cfg.Server); } catch { } };
                menu.Items.Add(open);
            }

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem settings = new ToolStripMenuItem("Settings...");
            settings.Click += delegate { OpenSettings(); };
            menu.Items.Add(settings);

            ToolStripMenuItem quit = new ToolStripMenuItem("Quit");
            quit.Click += delegate { QuitWithPin(); };
            menu.Items.Add(quit);
        }

        static string sl2Name(PrayerSlot s) { return s.Name + " (" + s.Jamaat.ToString("ddd", CultureInfo.InvariantCulture) + ")"; }

        void ToggleWidget()
        {
            if (Visible) { Hide(); cfg.Hidden = true; }
            else { Show(); cfg.Hidden = false; }
            Store.SaveConfig(cfg);
            BuildTrayMenu();
        }

        void TogglePin()
        {
            cfg.OnTop = !cfg.OnTop;
            Store.SaveConfig(cfg);
            TopMost = active != null || cfg.OnTop;
            LogEvent(cfg.OnTop ? "Widget pinned on top of all windows" : "Widget unpinned");
            Invalidate();
        }

        // ---------- actions ----------

        void ToggleSkip(PrayerSlot slot)
        {
            bool nowSkipped = state.IsSkipped(slot);
            state.SetSkipped(slot, !nowSkipped);
            if (!FakeActive) Store.SaveState(state);
            LogEvent((nowSkipped ? "Un-skipped " : "Skipped ") + slot.Name + " for " + slot.Jamaat.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            Evaluate(true);
        }

        void ExtendTen()
        {
            if (active == null) return;
            state.ExtendedWindowId = active.Slot.WindowId;
            state.ExtendedMinutes = Math.Min(240, state.ExtendedMinutes + 10);
            if (!FakeActive) Store.SaveState(state);
            LogEvent("Extended " + active.Slot.Name + " silence by 10 minutes (total +" + state.ExtendedMinutes + " min)");
            Evaluate(true);
        }

        void EnableSound()
        {
            if (active == null) return;
            ActiveWindow a = active;
            if (cfg.SoundButtonPin && !PinDialog.RequirePin(this, cfg, "enable sound")) return;
            DateTime now = Now;
            state.PausedWindowId = a.Slot.WindowId;
            if (!FakeActive) Store.SaveState(state);
            if (guard.HasSnapshot) guard.Restore(false, cfg.DeviceName, "Enable sound pressed during " + a.Slot.Name + (FakeActive ? " [test mode]" : ""));
            LogEvent("Enable sound pressed during " + a.Slot.Name + " Jamaat at " + now.ToString("HH:mm", CultureInfo.InvariantCulture) + " - sound stays on for the rest of this window");
            mutedForActive = false;
            Evaluate(true);
            SetToast("Sound enabled for this " + a.Slot.Name + " window \u2713", Ui.Green, 6);
        }

        void QuitWithPin()
        {
            if (!PinDialog.RequirePin(this, cfg, "quit")) return;
            exiting = true;
            Close();
        }

        void OpenSettings()
        {
            if (!PinDialog.RequirePin(this, cfg, "open Settings")) return;
            string oldJson = doc.ToJson();
            using (SettingsForm f = new SettingsForm(doc, cfg))
            {
                DialogResult r = f.ShowDialog(this);
                if (r == DialogResult.OK)
                {
                    cfg.TestMode = f.TestModeOn;
                    cfg.TestNow = f.TestModeOn ? f.TestNowValue.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "";
                    Store.SaveConfig(cfg);
                    ResetFakeAnchor();
                    ReloadStateAfterTest();

                    SettingsDoc newDoc = f.ResultDoc;
                    string newJson = newDoc.ToJson();
                    bool adopted = f.SyncAdoptedDocJson.Length > 0;
                    bool adoptedChanged = adopted && newJson != SettingsDoc.Parse(f.SyncAdoptedDocJson).ToJson();
                    bool changed = newJson != oldJson;

                    if (changed || adoptedChanged)
                    {
                        doc = newDoc;
                        Store.SaveSettings(doc);
                        string label = SilenceEngine.ChangedLabel(SettingsDoc.Parse(oldJson), doc, Now.Date);
                        LogEvent("Settings saved" + (label.Length > 0 ? " (" + label + ")" : ""));
                        if (cfg.IsSync && (!adopted || adoptedChanged))
                        {
                            cfg.Pending = true;
                            cfg.PendingLabel = label;
                            Store.SaveConfig(cfg);
                            SetToast("Saving... \u23F3", Ui.Amber, 20);
                            SyncNow();
                        }
                        else if (adopted && !adoptedChanged)
                        {
                            SetToast("Synced with the server \u2713", Ui.Green, 5);
                        }
                        else
                        {
                            SetToast("Saved \u2713" + (label.Length > 0 ? " (" + label + ")" : ""), Ui.Green, 6);
                            if (cfg.IsSync) SyncNow();
                        }
                    }
                    else if (cfg.IsSync)
                    {
                        SyncNow();
                    }
                    else if (f.SyncChangedToSingle)
                    {
                        devices.Clear(); syncOk = false; syncError = "";
                    }
                }
                else
                {
                    ResetFakeAnchor();
                    ReloadStateAfterTest();
                    if (f.SyncChangedToSingle)
                    {
                        devices.Clear(); syncOk = false; syncError = "";
                    }
                    else if (f.SyncAdoptedDocJson.Length > 0)
                    {
                        // sync setup adopted the server's settings while in this dialog (already saved)
                        doc = SettingsDoc.Parse(f.SyncAdoptedDocJson);
                    }
                    if (cfg.IsSync) SyncNow();
                }
            }
            Evaluate(true);
        }

        // ---------- engine ----------

        void Evaluate(bool forceGuard)
        {
            if (initializing) return;
            if (posDirty) SavePosition();
            DateTime now = Now;
            ActiveWindow a = SilenceEngine.ActiveAt(doc, state, now);
            bool wasSilent = active != null;

            if (a != null)
            {
                bool newWindow = active == null || active.Slot.WindowId != a.Slot.WindowId;
                if (newWindow || !guard.HasSnapshot)
                {
                    if (!guard.HasSnapshot || newWindow) guard.EnforceMute(a, now, cfg.DeviceName);
                    mutedForActive = guard.HasSnapshot;
                    lastGuardReal = DateTime.Now;
                    if (newWindow) LogEvent("Silence started for " + a.Slot.Name + " Jamaat (until " + SettingsDoc.FormatTime12(a.End) + ")");
                }
                else if (forceGuard || (DateTime.Now - lastGuardReal).TotalSeconds >= 3 || guard.Snapshot.WindowEnd != a.End)
                {
                    guard.TickGuard(a, now, cfg.DeviceName);
                    lastGuardReal = DateTime.Now;
                }
                active = a;
            }
            else
            {
                if (guard.HasSnapshot)
                {
                    guard.Restore(false, cfg.DeviceName, "silence window ended");
                    LogEvent("Silence ended");
                }
                else if (mutedForActive)
                {
                    LogEvent("Silence ended");
                }
                mutedForActive = false;
                active = null;
            }

            next = SilenceEngine.NextAfter(doc, state, now);
            if (active != null)
            {
                NextWindow after = SilenceEngine.NextAfter(doc, state, active.End);
                if (after != null && after.Slot.WindowId != active.Slot.WindowId) next = after;
            }

            TopMost = active != null || cfg.OnTop;
            if (active != null && !Visible && !cfg.Hidden) Show();
            UpdateTrayIcon();
            FitSize();
            Invalidate();
            ScheduleTimer();
        }

        void UpdateTrayIcon()
        {
            if (tray == null) return;
            tray.Icon = active != null ? trayIconMuted : trayIconIdle;
            string s;
            if (active != null)
                s = active.Slot.Name + " Jamaat \u00B7 " + SettingsDoc.FormatCountdown(active.End - Now);
            else if (next != null)
                s = "Next: " + next.Slot.Name + " " + SettingsDoc.FormatTime12(next.At);
            else
                s = "JamaatHush";
            if (FakeActive) s = "TEST \u00B7 " + s;
            if (s.Length > 63) s = s.Substring(0, 60) + "...";
            tray.Text = s;
        }

        int LogicalW()
        {
            if (active != null) return cfg.SoundButtonEnabled ? 356 : 244;
            if (ToastActive)
            {
                Size sz = TextRenderer.MeasureText(toastText, fontToast);
                int need = (int)Math.Ceiling(sz.Width / scale) + 26;
                return Math.Max(280, Math.Min(560, need));
            }
            return 280;
        }

        int LogicalH()
        {
            if (active != null) return cfg.SoundButtonEnabled ? 96 : 82;
            return ToastActive ? 74 : 54;
        }

        Size regionSize = Size.Empty;

        // Clip the window itself to the rounded card so the corners are see-through (not dark)
        // in the red alert view as well.
        void ApplyRegion()
        {
            if (dwmRound)
            {
                if (Region != null)
                {
                    Region old = Region;
                    Region = null;
                    old.Dispose();
                }
                regionSize = Size;
                return;
            }
            if (Width <= 0 || Height <= 0 || regionSize == Size) return;
            regionSize = Size;
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, Width, Height), Sf(10)))
            {
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }

        void FitSize()
        {
            int w = S(LogicalW()), h = S(LogicalH());
            if (Width != w || Height != h)
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                int x = Left, y = Top;
                if (x + w > wa.Right) x = wa.Right - w;
                if (y + h > wa.Bottom) y = wa.Bottom - h;
                if (x < wa.Left) x = wa.Left;
                if (y < wa.Top) y = wa.Top;
                adjusting = true;
                SetBounds(x, y, w, h);
                adjusting = false;
            }
            ApplyRegion();
        }

        void ScheduleTimer()
        {
            if (uiTimer == null) return;
            int interval;
            if (active != null) interval = 1000;
            else if (guard.HasSnapshot) interval = 5000;
            else
            {
                DateTime now = Now;
                double ms = 3600000; // hourly safety re-check
                if (next != null)
                {
                    double until = (next.Slot.WindowStart - now).TotalMilliseconds;
                    if (until < 0) until = 0;
                    ms = Math.Min(ms, until + 120);
                }
                if (ToastActive)
                    ms = Math.Min(ms, Math.Max(250, (toastUntilReal - DateTime.Now).TotalMilliseconds + 60));
                interval = (int)Math.Max(200, Math.Min(ms, 3600000));
            }
            if (uiTimer.Interval != interval) uiTimer.Interval = interval;
        }

        // ---------- painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (active != null) PaintSilence(g);
            else PaintNormal(g);
        }

        static void DrawPinIcon(Graphics g, Rectangle r, Color col)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 22f, r.Height / 22f);
            using (SolidBrush b = new SolidBrush(col))
            using (Pen p = new Pen(col, 1.8f))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                g.DrawLine(p, 11f, 13.2f, 11f, 19.6f);
                PointF[] body = { new PointF(5.2f, 7.4f), new PointF(16.8f, 7.4f), new PointF(15f, 13.2f), new PointF(7f, 13.2f) };
                g.FillPolygon(b, body);
                Ui.FillRound(g, col, new RectangleF(4.4f, 4.4f, 13.2f, 3.6f), 1.4f);
            }
            g.Restore(st);
        }

        static void DrawGearIcon(Graphics g, Rectangle r, Color col, Color hole)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 22f, r.Height / 22f);
            using (SolidBrush b = new SolidBrush(col))
            {
                for (int i = 0; i < 8; i++)
                {
                    GraphicsState t = g.Save();
                    g.TranslateTransform(11f, 11f);
                    g.RotateTransform(i * 45f);
                    g.FillRectangle(b, -1.7f, -8.8f, 3.4f, 4.2f);
                    g.Restore(t);
                }
                g.FillEllipse(b, 4.6f, 4.6f, 12.8f, 12.8f);
            }
            using (SolidBrush hb = new SolidBrush(hole))
                g.FillEllipse(hb, 8.4f, 8.4f, 5.2f, 5.2f);
            g.Restore(st);
        }

        void PaintNormal(Graphics g)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            soundRect = Rectangle.Empty;
            if (dwmRound) g.Clear(Ui.Card);
            else Ui.FillRound(g, Ui.Card, new RectangleF(0.5f, 0.5f, w - 1, h - 1), Sf(10));
            int pad = S(12);
            Color headCol = FakeActive ? Ui.Amber : Ui.Dim;
            TextRenderer.DrawText(g, FakeActive ? "NEXT JAMAAT \u00B7 TEST MODE" : "NEXT JAMAAT", fontTiny,
                new Rectangle(pad, S(6), w - pad * 2 - S(18), S(14)), headCol,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // status dot: grey in single-PC mode, green/amber/red in sync mode
            string why;
            Color dot = DotColor(out why);
            int d = S(11);
            using (SolidBrush b = new SolidBrush(dot))
                g.FillEllipse(b, w - pad - d, S(8), d, d);

            // pin (always on top) and settings buttons
            int bs = S(22);
            gearRect = new Rectangle(w - pad - bs * 2 - S(6), S(26), bs, bs);
            pinRect = new Rectangle(w - pad - bs, S(26), bs, bs);
            if (hoverGear) Ui.FillRound(g, Ui.CardHover, new RectangleF(gearRect.X, gearRect.Y, gearRect.Width, gearRect.Height), Sf(6));
            if (hoverPin || cfg.OnTop) Ui.FillRound(g, Ui.CardHover, new RectangleF(pinRect.X, pinRect.Y, pinRect.Width, pinRect.Height), Sf(6));
            DrawGearIcon(g, gearRect, hoverGear ? Ui.Fg : Ui.Dim, hoverGear ? Ui.CardHover : Ui.Card);
            DrawPinIcon(g, pinRect, cfg.OnTop ? Ui.Accent : (hoverPin ? Ui.Fg : Ui.Dim));

            int textW = gearRect.X - S(4) - pad;
            string line = next != null ? next.Slot.Name + " " + SettingsDoc.FormatTime12(next.At) : "No prayers enabled";
            TextRenderer.DrawText(g, line, fontTitle, new Rectangle(pad, S(22), textW, S(24)),
                next != null ? Ui.Fg : Ui.Dim,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            if (ToastActive)
            {
                TextRenderer.DrawText(g, toastText, fontToast, new Rectangle(pad, S(50), w - pad * 2, S(18)), toastColor,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        void PaintSilence(Graphics g)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            if (dwmRound) g.Clear(Ui.Danger);
            else Ui.FillRound(g, Ui.Danger, new RectangleF(0.5f, 0.5f, w - 1, h - 1), Sf(10));
            int pad = S(12);
            int em = S(22);
            int bs = S(22);
            pinRect = new Rectangle(w - pad - bs, S(8), bs, bs);
            gearRect = Rectangle.Empty;
            TextRenderer.DrawText(g, Ui.MutedIcon, fontEmojiBig, new Rectangle(pad, S(8), em, S(24)), Color.White,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            int titleX = pad + em + S(2);
            TextRenderer.DrawText(g, active.Slot.Name + " Jamaat is going on", fontTitle,
                new Rectangle(titleX, S(8), pinRect.X - S(4) - titleX, S(24)), Color.White,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (hoverPin || cfg.OnTop)
                Ui.FillRound(g, Color.FromArgb(70, 255, 255, 255), new RectangleF(pinRect.X, pinRect.Y, pinRect.Width, pinRect.Height), Sf(6));
            DrawPinIcon(g, pinRect, cfg.OnTop || hoverPin ? Color.White : Color.FromArgb(255, 226, 224));

            string cd = SettingsDoc.FormatCountdown(active.End - Now);
            Size cdSize = TextRenderer.MeasureText(g, cd, fontCount, new Size(1000, 100), TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, cd, fontCount, new Rectangle(pad, S(32), cdSize.Width + 2, S(38)), Color.White,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);

            Color soft = Color.FromArgb(255, 226, 224);
            TextRenderer.DrawText(g, "until " + SettingsDoc.FormatTime12(active.End), fontToast,
                new Rectangle(pad + cdSize.Width + S(6), S(44), S(90), S(20)), soft,
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);

            if (cfg.SoundButtonEnabled)
            {
                int bw = S(132), bh = S(30);
                soundRect = new Rectangle(w - S(12) - bw, S(50), bw, bh);
                Color fill = hoverSound ? Color.FromArgb(255, 232, 232) : Color.White;
                Ui.FillRound(g, fill, new RectangleF(soundRect.X, soundRect.Y, soundRect.Width, soundRect.Height), Sf(15));
                Color txt = Color.FromArgb(140, 26, 22);
                TextRenderer.DrawText(g, Ui.SpeakerIcon, fontEmojiSm,
                    new Rectangle(soundRect.X + S(9), soundRect.Y, S(18), soundRect.Height), txt,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "Enable sound", fontBtn,
                    new Rectangle(soundRect.X + S(30), soundRect.Y, soundRect.Width - S(32), soundRect.Height), txt,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            }
            else
            {
                soundRect = Rectangle.Empty;
            }
        }

        // ---------- mouse ----------

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!pinRect.IsEmpty && pinRect.Contains(e.Location)) { pinDown = true; return; }
            if (!gearRect.IsEmpty && gearRect.Contains(e.Location)) { gearDown = true; return; }
            if (active != null && cfg.SoundButtonEnabled && soundRect.Contains(e.Location))
            {
                soundDown = true;
                return;
            }
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (pinDown)
            {
                pinDown = false;
                if (!pinRect.IsEmpty && pinRect.Contains(e.Location)) TogglePin();
                return;
            }
            if (gearDown)
            {
                gearDown = false;
                if (!gearRect.IsEmpty && gearRect.Contains(e.Location)) OpenSettings();
                return;
            }
            if (soundDown)
            {
                soundDown = false;
                if (active != null && soundRect.Contains(e.Location)) EnableSound();
                return;
            }
            if (posDirty) SavePosition();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hovSound = active != null && cfg.SoundButtonEnabled && soundRect.Contains(e.Location);
            bool hovPin = !pinRect.IsEmpty && pinRect.Contains(e.Location);
            bool hovGear = !gearRect.IsEmpty && gearRect.Contains(e.Location);
            if (hovSound != hoverSound || hovPin != hoverPin || hovGear != hoverGear)
            {
                hoverSound = hovSound; hoverPin = hovPin; hoverGear = hovGear;
                Cursor = (hovSound || hovPin || hovGear) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            if (posDirty && e.Button == MouseButtons.None) { }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverSound || hoverPin || hoverGear)
            {
                hoverSound = false; hoverPin = false; hoverGear = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (!initializing && !adjusting) posDirty = true;
        }

        // ---------- sync ----------

        DeviceInfo LatestPeer()
        {
            DeviceInfo best = null;
            foreach (DeviceInfo d in devices)
            {
                if (d.Id == cfg.DeviceId) continue;
                if (best == null || d.LastSeenMs > best.LastSeenMs) best = d;
            }
            return best;
        }

        string PeerName()
        {
            DeviceInfo p = LatestPeer();
            if (p != null && p.Name.Length > 0) return p.Name;
            return "the other PC";
        }

        Color DotColor(out string why)
        {
            why = "Single PC";
            if (!cfg.IsSync) return Ui.Dim;
            if (!syncOk || (DateTime.Now - lastSyncOkReal).TotalSeconds > 180)
            {
                why = syncError.Length > 0 ? syncError : "No contact with the server";
                return Ui.Red;
            }
            DeviceInfo peer = LatestPeer();
            if (peer == null || serverNowMs - peer.LastSeenMs > 180000)
            {
                why = "The other PC has not been seen for 3 minutes";
                return Ui.Red;
            }
            int need = Math.Max(serverVer, cfg.AppliedVer);
            if (cfg.AppliedVer < serverVer || peer.AppliedVer < need)
            {
                why = "Waiting for " + (peer.Name.Length > 0 ? peer.Name : "the other PC") + " to receive the latest settings";
                return Ui.Amber;
            }
            why = "Synced with " + (peer.Name.Length > 0 ? peer.Name : "the other PC") + " \u2713";
            return Ui.Green;
        }

        class SyncOutcome
        {
            public string Fail;
            public bool AuthFail;
            public bool Pushed;
            public int PushedVer;
            public bool PullOk;
            public bool Unchanged;
            public bool HasPullDoc;
            public string PulledDocJson = "";
            public int PulledVer;
            public int ServerVer;
            public double NowMs;
            public int Updated;
            public List<DeviceInfo> Devices;
        }

        void SyncNow()
        {
            if (!cfg.IsSync || syncBusy) return;
            if (IsDisposed || !IsHandleCreated) return;
            syncBusy = true;
            string server = cfg.Server, pass = cfg.Pass, deviceId = cfg.DeviceId, deviceName = cfg.DeviceName;
            bool pending = cfg.Pending;
            string pendingDocJson = doc.ToJson();
            int appliedVer = cfg.AppliedVer;
            ThreadPool.QueueUserWorkItem(delegate
            {
                SyncOutcome o = new SyncOutcome();
                try
                {
                    int ver = appliedVer;
                    if (pending)
                    {
                        PushResult pr = SyncClient.Push(server, pass, pendingDocJson, appliedVer);
                        if (!pr.Ok)
                        {
                            o.Fail = pr.Error;
                            if (pr.Status == 401 || pr.Status == 403) o.AuthFail = true;
                        }
                        else { ver = pr.Ver; o.Pushed = true; o.PushedVer = pr.Ver; }
                    }
                    if (o.Fail == null)
                    {
                        PullResult pull = SyncClient.Pull(server, pass, ver);
                        if (!pull.Ok) o.Fail = pull.Error;
                        else
                        {
                            o.PullOk = true;
                            o.ServerVer = pull.Ver;
                            o.Unchanged = pull.Unchanged;
                            if (!pull.Unchanged && pull.DocJson.Length > 0)
                            {
                                o.HasPullDoc = true;
                                o.PulledDocJson = pull.DocJson;
                                o.PulledVer = pull.Ver;
                            }
                            ver = pull.Ver;
                        }
                    }
                    if (o.Fail == null)
                    {
                        HeartbeatResult hb = SyncClient.Heartbeat(server, pass, deviceId, deviceName, ver);
                        if (hb.Ok)
                        {
                            o.ServerVer = hb.Ver;
                            o.NowMs = hb.NowMs;
                            o.Updated = hb.Updated;
                            o.Devices = hb.Devices;
                        }
                        else
                        {
                            o.Fail = hb.Error;
                            if (hb.Status == 401 || hb.Status == 403) o.AuthFail = true;
                        }
                    }
                }
                catch (Exception ex) { o.Fail = ex.Message; }

                try
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke((MethodInvoker)delegate { syncBusy = false; OnSyncOutcome(o); });
                    else syncBusy = false;
                }
                catch { syncBusy = false; }
            });
        }

        void OnSyncOutcome(SyncOutcome o)
        {
            if (cfg.Mode != "sync" || cfg.Server.Length == 0) return;
            if (o.Fail != null)
            {
                bool firstFail = syncOk || syncError.Length == 0;
                syncOk = false;
                syncError = o.AuthFail ? "Wrong passphrase - check capitals and spaces" : o.Fail;
                if (firstFail) LogEvent("Sync failed: " + syncError);
                UpdateTrayIcon();
                FitSize();
                Invalidate();
                return;
            }
            if (!syncOk) LogEvent("Sync connected as " + cfg.DeviceName);
            syncOk = true;
            syncError = "";
            lastSyncOkReal = DateTime.Now;
            serverVer = o.ServerVer;
            serverNowMs = o.NowMs;
            if (o.Devices != null) devices = o.Devices;

            if (o.Pushed)
            {
                cfg.AppliedVer = o.PushedVer;
                cfg.Pending = false;
                cfg.PushedVer = o.PushedVer;
                Store.SaveConfig(cfg);
                LogEvent("Settings saved to server (version " + o.PushedVer + ")");
                string label = cfg.PendingLabel.Length > 0 ? " (" + cfg.PendingLabel + ")" : "";
                SetToast("Saved \u2713 \u00B7 waiting for " + PeerName() + " \u23F3" + label, Ui.Amber, 12);
            }

            if (o.PullOk && o.HasPullDoc)
            {
                SettingsDoc serverDoc = SettingsDoc.Parse(o.PulledDocJson);
                string serverJson = serverDoc.ToJson();
                string localJson = doc.ToJson();
                if (o.PulledVer > cfg.AppliedVer || (o.PulledVer == cfg.AppliedVer && serverJson != localJson))
                {
                    if (serverJson != localJson)
                    {
                        SettingsDoc oldDoc = doc;
                        doc = serverDoc; doc.Normalize();
                        Store.SaveSettings(doc);
                        string label = SilenceEngine.ChangedLabel(oldDoc, doc, Now.Date);
                        LogEvent("Settings received from server (version " + o.PulledVer + (label.Length > 0 ? ", " + label : "") + ")");
                        SetToast("Settings updated from the other PC \u2713" + (label.Length > 0 ? " (" + label + ")" : ""), Ui.Green, 8);
                        Evaluate(true);
                    }
                    cfg.AppliedVer = o.PulledVer;
                    cfg.Pending = false;
                    Store.SaveConfig(cfg);
                }
                else if (o.PulledVer < cfg.AppliedVer)
                {
                    // server is behind this PC (e.g. database was reset) - push local settings again
                    cfg.Pending = true;
                    Store.SaveConfig(cfg);
                    BeginInvoke((MethodInvoker)delegate { SyncNow(); });
                }
            }
            else if (o.PullOk && (o.Unchanged || !o.HasPullDoc) && cfg.AppliedVer == 0 && serverVer == 0 && !cfg.Pending)
            {
                // empty server on an existing PC: upload these settings as the starting point
                cfg.Pending = true;
                Store.SaveConfig(cfg);
                BeginInvoke((MethodInvoker)delegate { SyncNow(); });
            }

            // did the other PC confirm our latest version?
            if (cfg.PendingLabel.Length > 0 && cfg.AppliedVer > 0 && cfg.AppliedVer >= serverVer)
            {
                DeviceInfo peer = LatestPeer();
                if (peer != null && o.NowMs - peer.LastSeenMs <= 180000 && peer.AppliedVer >= cfg.AppliedVer)
                {
                    string name = peer.Name.Length > 0 ? peer.Name : "The other PC";
                    string text = "Saved \u2713 \u00B7 " + name + " received \u2713" + (cfg.PendingLabel.Length > 0 ? " (" + cfg.PendingLabel + ")" : "");
                    LogEvent("Settings version " + cfg.AppliedVer + " confirmed by " + name);
                    cfg.PendingLabel = "";
                    Store.SaveConfig(cfg);
                    SetToast(text, Ui.Green, 12);
                }
            }

            UpdateTrayIcon();
            FitSize();
            Invalidate();
        }

        // ---------- closing ----------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            bool shutdown = e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing;
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                BeginInvoke((MethodInvoker)delegate { QuitWithPin(); });
                return;
            }
            if (!shutdown)
            {
                try
                {
                    if (guard.HasSnapshot) guard.Restore(false, cfg.DeviceName, "JamaatHush closed");
                }
                catch { }
            }
            cfg.X = Left; cfg.Y = Top;
            Store.SaveConfig(cfg);
            if (uiTimer != null) uiTimer.Stop();
            if (syncTimer != null) syncTimer.Stop();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Icon = null;
                tray.Dispose();
                tray = null;
            }
            if (menu != null) { menu.Dispose(); menu = null; }
            if (trayIconIdle != null) { trayIconIdle.Dispose(); trayIconIdle = null; }
            if (trayIconMuted != null) { trayIconMuted.Dispose(); trayIconMuted = null; }
            if (icoIdle != IntPtr.Zero) { DestroyIcon(icoIdle); icoIdle = IntPtr.Zero; }
            if (icoMuted != IntPtr.Zero) { DestroyIcon(icoMuted); icoMuted = IntPtr.Zero; }
            if (fontTiny != null) fontTiny.Dispose();
            if (fontTitle != null) fontTitle.Dispose();
            if (fontCount != null) fontCount.Dispose();
            if (fontBtn != null) fontBtn.Dispose();
            if (fontEmojiBig != null) fontEmojiBig.Dispose();
            if (fontEmojiSm != null) fontEmojiSm.Dispose();
            if (fontToast != null) fontToast.Dispose();
        }
    }
}
