using System;
using System.Drawing;
using System.Windows.Forms;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    public class SettingsForm : Form
    {
        readonly Config cfg;
        SettingsDoc doc;

        ComboBox cmbCity, cmbMethod, cmbAsr;
        NumericUpDown numFajrAngle, numIshaAngle;
        DateTimePicker dtJumuah;

        CheckBox[] chkOn = new CheckBox[5];
        NumericUpDown[] numOffset = new NumericUpDown[5];
        ComboBox[] cmbStep = new ComboBox[5];
        NumericUpDown[] numPlus = new NumericUpDown[5];
        DateTimePicker[] dtFixed = new DateTimePicker[5];
        NumericUpDown[] numBefore = new NumericUpDown[5];
        NumericUpDown[] numAfter = new NumericUpDown[5];
        Label[] lblToday = new Label[5];

        Label lblPreview, lblError, lblSync, lblTestInfo;
        string userError = "", warnings = "";
        CheckBox chkSoundEnabled, chkSoundPin;
        CheckBox chkTest;
        DateTimePicker dtTest;
        Button btnTestNext, btnStopTest, btnSync, btnPin, btnWeb;
        readonly bool testWasOn;
        Font fontUi, fontSmall, fontHead, fontMono, fontBold;
        bool loading = true;
        bool suppressPreview = false;

        // tells the widget what happened with the sync section
        public int SyncAppliedVer = -1;
        public string SyncAdoptedDocJson = "";
        public bool SyncChangedToSingle = false;

        public SettingsDoc ResultDoc { get; private set; }
        public bool TestModeOn { get { return chkTest.Checked; } }
        public DateTime TestNowValue { get { return dtTest.Value; } }

        public SettingsForm(SettingsDoc current, Config config)
        {
            cfg = config;
            testWasOn = config.TestMode;
            doc = current.Clone();
            fontUi = Ui.MakeFont(9.5f, FontStyle.Regular);
            fontSmall = Ui.MakeFont(8.25f, FontStyle.Regular);
            fontHead = Ui.MakeFont(8.25f, FontStyle.Bold);
            fontMono = Ui.MakeMono(9.5f, FontStyle.Regular);
            fontBold = Ui.MakeFont(12f, FontStyle.Bold);

            Text = "JamaatHush Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(720, 812);
            BackColor = Color.White;
            Font = fontUi;

            Panel scroll = new Panel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            scroll.BackColor = Color.White;
            Controls.Add(scroll);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 52;
            bottom.BackColor = Color.FromArgb(245, 246, 248);
            Controls.Add(bottom);
            lblError = Ui.Lbl("", 14, 12, 460, 32, fontSmall, Color.FromArgb(179, 38, 30));
            bottom.Controls.Add(lblError);
            Button btnSave = Ui.Btn("Save", 586, 10, 120, 32);
            Button btnCancel = Ui.Btn("Cancel", 482, 10, 96, 32);
            bottom.Controls.Add(btnSave);
            bottom.Controls.Add(btnCancel);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
            btnSave.Click += BtnSave_Click;
            btnCancel.DialogResult = DialogResult.Cancel;

            BuildPreview(scroll);
            BuildTimes(scroll);
            BuildRules(scroll);
            BuildSilence(scroll);
            BuildTestMode(scroll);
            BuildSync(scroll);

            LoadDoc(doc);
            chkSoundEnabled.Checked = cfg.SoundButtonEnabled;
            chkSoundPin.Checked = cfg.SoundButtonPin;
            chkTest.Checked = cfg.TestMode;
            DateTime tn;
            dtTest.Value = ParseTestNow(cfg.TestNow, out tn) ? tn : DateTime.Now;
            UpdateTestControls();
            UpdateSyncLabel();

            loading = false;
            UpdatePreview();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (fontUi != null) fontUi.Dispose();
                if (fontSmall != null) fontSmall.Dispose();
                if (fontHead != null) fontHead.Dispose();
                if (fontMono != null) fontMono.Dispose();
                if (fontBold != null) fontBold.Dispose();
            }
            base.Dispose(disposing);
        }

        static bool ParseTestNow(string s, out DateTime t)
        {
            t = DateTime.Now;
            if (string.IsNullOrEmpty(s)) return false;
            return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out t);
        }

        static GroupBox Group(Panel parent, string title, int x, int y, int w, int h, Font f)
        {
            GroupBox g = new GroupBox();
            g.Text = title;
            g.Location = new Point(x, y);
            g.Size = new Size(w, h);
            g.Font = f;
            g.BackColor = Color.White;
            parent.Controls.Add(g);
            return g;
        }

        // Time-of-day picker: checkbox = use this fixed time, spinner = change the hour/minute, shown as hh:mm AM/PM.
        static DateTimePicker TimePicker(int x, int y, int w, int hour, int minute)
        {
            DateTimePicker p = new DateTimePicker();
            p.Location = new Point(x, y);
            p.Size = new Size(w, 24);
            p.Font = Ui.MakeFont(9.5f, FontStyle.Regular);
            p.Format = DateTimePickerFormat.Custom;
            p.CustomFormat = "hh:mm tt";
            p.ShowUpDown = true;
            p.ShowCheckBox = true;
            p.Value = new DateTime(2001, 1, 1, hour, minute, 0);
            return p;
        }

        static void SetTimePicker(DateTimePicker p, string hhmm)
        {
            int m;
            if (SettingsDoc.TryParseTime(hhmm, out m))
            {
                if (!p.Checked) p.Checked = true;
                p.Value = new DateTime(2001, 1, 1, m / 60, m % 60, 0);
            }
            else
            {
                p.Checked = false;
            }
        }

        static string GetTimePicker(DateTimePicker p)
        {
            if (!p.Checked) return "";
            return SettingsDoc.FormatHm(p.Value.Hour * 60 + p.Value.Minute);
        }

        static NumericUpDown Num(int x, int y, int w, int min, int max, int value)
        {
            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(x, y);
            n.Width = w;
            n.Minimum = min; n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.TextAlign = HorizontalAlignment.Center;
            n.Font = Ui.MakeFont(9.5f, FontStyle.Regular);
            return n;
        }

        static NumericUpDown NumDec(int x, int y, int w, decimal min, decimal max, decimal value)
        {
            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(x, y);
            n.Width = w;
            n.Minimum = min; n.Maximum = max;
            n.DecimalPlaces = 1; n.Increment = 0.5m;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.TextAlign = HorizontalAlignment.Center;
            n.Font = Ui.MakeFont(9.5f, FontStyle.Regular);
            return n;
        }

        // ---------- sections ----------

        void BuildPreview(Panel scroll)
        {
            GroupBox g = Group(scroll, "Today at a glance", 10, 8, 684, 86, fontSmall);
            lblPreview = Ui.Lbl("", 12, 20, 662, 58, fontMono, Color.FromArgb(30, 30, 30));
            lblPreview.BackColor = Color.White;
            g.Controls.Add(lblPreview);
        }

        void BuildTimes(Panel scroll)
        {
            GroupBox g = Group(scroll, "Prayer times (same calculation as Salat Desk)", 10, 98, 684, 108, fontSmall);
            g.Controls.Add(Ui.Lbl("City", 12, 25, 40, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            cmbCity = new ComboBox();
            cmbCity.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCity.Location = new Point(56, 21); cmbCity.Size = new Size(180, 24);
            cmbCity.Font = fontUi;
            foreach (Locations.City c in Locations.All) cmbCity.Items.Add(c.Name);
            g.Controls.Add(cmbCity);

            g.Controls.Add(Ui.Lbl("Asr school", 252, 25, 64, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            cmbAsr = new ComboBox();
            cmbAsr.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAsr.Location = new Point(320, 21); cmbAsr.Size = new Size(150, 24);
            cmbAsr.Font = fontUi;
            cmbAsr.Items.Add("Hanafi (later Asr)");
            cmbAsr.Items.Add("Shafi (earlier Asr)");
            g.Controls.Add(cmbAsr);

            g.Controls.Add(Ui.Lbl("Method", 12, 55, 50, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            cmbMethod = new ComboBox();
            cmbMethod.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMethod.Location = new Point(68, 51); cmbMethod.Size = new Size(360, 24);
            cmbMethod.Font = fontUi;
            foreach (PrayerMethodOption o in PrayerMethods.All)
                cmbMethod.Items.Add(o.Label + "  (" + o.FajrAngle + "/" + o.IshaAngle + ")");
            g.Controls.Add(cmbMethod);

            g.Controls.Add(Ui.Lbl("Fajr angle", 12, 84, 66, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            numFajrAngle = NumDec(88, 80, 58, 0m, 30m, 18m);
            g.Controls.Add(numFajrAngle);
            g.Controls.Add(Ui.Lbl("Isha angle", 160, 84, 56, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            numIshaAngle = NumDec(218, 80, 58, 0m, 30m, 18m);
            g.Controls.Add(numIshaAngle);
            g.Controls.Add(Ui.Lbl("Friday Jumu'ah time (optional)", 292, 84, 180, 18, fontSmall, Color.FromArgb(70, 70, 70)));
            dtJumuah = TimePicker(476, 80, 104, 13, 0);
            g.Controls.Add(dtJumuah);

            cmbCity.SelectedIndexChanged += delegate { if (!loading) UpdatePreview(); };
            cmbMethod.SelectedIndexChanged += delegate { if (loading) return; ApplyMethodAngles(); UpdatePreview(); };
            cmbAsr.SelectedIndexChanged += delegate { if (!loading) UpdatePreview(); };
            numFajrAngle.ValueChanged += delegate { if (!loading) UpdatePreview(); };
            numIshaAngle.ValueChanged += delegate { if (!loading) UpdatePreview(); };
            dtJumuah.ValueChanged += delegate { if (!loading) UpdatePreview(); };
        }

        void BuildRules(Panel scroll)
        {
            GroupBox g = Group(scroll, "Jamaat rule per prayer  -  Jamaat = ceil((Waqt + after) / round up) x round up, then +/- min", 10, 212, 684, 232, fontSmall);
            string[] heads = { "Prayer", "On", "+ after Waqt", "Round up", "+/- min", "Fixed time", "Before", "After", "Today's Jamaat" };
            int[] xs = { 10, 68, 96, 158, 236, 294, 406, 466, 528 };
            int[] hw = { 54, 24, 64, 70, 56, 104, 54, 54, 146 };
            for (int c = 0; c < heads.Length; c++)
                g.Controls.Add(Ui.Lbl(heads[c], xs[c], 24, hw[c], 18, fontHead, Color.FromArgb(80, 80, 80)));

            for (int i = 0; i < 5; i++)
            {
                int y = 46 + i * 30;
                g.Controls.Add(Ui.Lbl(SettingsDoc.PrayerNames[i], xs[0], y + 4, 54, 20, fontUi, Color.FromArgb(20, 20, 20)));
                chkOn[i] = new CheckBox();
                chkOn[i].Location = new Point(xs[1] + 3, y + 2);
                chkOn[i].Size = new Size(20, 22);
                g.Controls.Add(chkOn[i]);

                numOffset[i] = Num(xs[2], y, 56, 0, 120, 0);
                g.Controls.Add(numOffset[i]);

                cmbStep[i] = new ComboBox();
                cmbStep[i].DropDownStyle = ComboBoxStyle.DropDownList;
                cmbStep[i].Location = new Point(xs[3], y);
                cmbStep[i].Size = new Size(72, 24);
                cmbStep[i].Font = fontUi;
                foreach (int s in SettingsDoc.StepChoices) cmbStep[i].Items.Add(s + " min");
                g.Controls.Add(cmbStep[i]);

                numPlus[i] = Num(xs[4], y, 52, -60, 60, 0);
                g.Controls.Add(numPlus[i]);

                dtFixed[i] = TimePicker(xs[5], y + 1, 104, 12, 0);
                g.Controls.Add(dtFixed[i]);

                numBefore[i] = Num(xs[6], y, 54, 0, 120, 5);
                g.Controls.Add(numBefore[i]);

                numAfter[i] = Num(xs[7], y, 54, 0, 180, 30);
                g.Controls.Add(numAfter[i]);

                lblToday[i] = Ui.Lbl("", xs[8], y + 4, 146, 20, fontHead, Color.FromArgb(20, 20, 20));
                g.Controls.Add(lblToday[i]);

                chkOn[i].CheckedChanged += delegate { if (!loading) UpdatePreview(); };
                numOffset[i].ValueChanged += delegate { if (!loading) UpdatePreview(); };
                cmbStep[i].SelectedIndexChanged += delegate { if (!loading) UpdatePreview(); };
                numPlus[i].ValueChanged += delegate { if (!loading) UpdatePreview(); };
                dtFixed[i].ValueChanged += delegate { if (!loading) UpdatePreview(); };
                numBefore[i].ValueChanged += delegate { if (!loading) UpdatePreview(); };
                numAfter[i].ValueChanged += delegate { if (!loading) UpdatePreview(); };
            }
            g.Controls.Add(Ui.Lbl("Tick 'Fixed time' to pick an exact time. Unticked = rounding rule. Before/After = minutes to mute before and after Jamaat.\r\n'Today's Jamaat' is the time the app will use today for each prayer. Fajr and Isha are off by default.", 12, 194, 664, 34, fontSmall, Color.FromArgb(110, 110, 110)));
        }

        void BuildSilence(Panel scroll)
        {
            GroupBox g = Group(scroll, "While silenced", 10, 452, 684, 86, fontSmall);
            chkSoundEnabled = new CheckBox();
            chkSoundEnabled.Text = "Show the 'Enable sound' button on the red widget";
            chkSoundEnabled.Location = new Point(14, 22);
            chkSoundEnabled.Size = new Size(420, 22);
            chkSoundEnabled.Font = fontUi;
            g.Controls.Add(chkSoundEnabled);
            chkSoundPin = new CheckBox();
            chkSoundPin.Text = "Ask for the PIN before enabling sound";
            chkSoundPin.Location = new Point(14, 50);
            chkSoundPin.Size = new Size(420, 22);
            chkSoundPin.Font = fontUi;
            g.Controls.Add(chkSoundPin);
            g.Controls.Add(Ui.Lbl("Enable sound restores the saved volume at once and pauses auto-mute\r\nfor the rest of that prayer window. The next prayer is normal.", 452, 20, 222, 56, fontSmall, Color.FromArgb(110, 110, 110)));
            chkSoundEnabled.CheckedChanged += delegate { chkSoundPin.Enabled = chkSoundEnabled.Checked; };
        }

        void BuildTestMode(Panel scroll)
        {
            GroupBox g = Group(scroll, "Test mode (pretend clock)", 10, 546, 684, 104, fontSmall);
            chkTest = new CheckBox();
            chkTest.Text = "Test mode - pretend it is the date and time below";
            chkTest.Location = new Point(14, 22);
            chkTest.Size = new Size(360, 22);
            chkTest.Font = fontUi;
            g.Controls.Add(chkTest);

            dtTest = new DateTimePicker();
            dtTest.Location = new Point(14, 50);
            dtTest.Size = new Size(190, 24);
            dtTest.Font = fontUi;
            dtTest.Format = DateTimePickerFormat.Custom;
            dtTest.CustomFormat = "yyyy-MM-dd HH:mm:ss";
            g.Controls.Add(dtTest);

            btnTestNext = Ui.Btn("Test next silence now", 214, 48, 160, 28);
            g.Controls.Add(btnTestNext);
            btnStopTest = Ui.Btn("Stop test mode", 384, 48, 118, 28);
            g.Controls.Add(btnStopTest);
            lblTestInfo = Ui.Lbl("", 14, 79, 660, 18, fontSmall, Color.FromArgb(110, 110, 110));
            g.Controls.Add(lblTestInfo);

            chkTest.CheckedChanged += delegate
            {
                if (loading) return;
                if (chkTest.Checked) EnsureTestHitsWindow();
                UpdateTestControls();
                UpdatePreview();
            };
            btnStopTest.Click += delegate { chkTest.Checked = false; };
            btnTestNext.Click += delegate
            {
                SetUserError("");
                SettingsDoc d = BuildDoc();
                DateTime? next = FindNextSilenceStart(d, DateTime.Now);
                if (!next.HasValue)
                {
                    SetUserError("No enabled prayer found to test. Tick a prayer first.");
                    return;
                }
                dtTest.Value = next.Value;
                chkTest.Checked = true;
                UpdateTestControls();
                UpdatePreview();
            };
            dtTest.ValueChanged += delegate { if (!loading) { UpdatePreview(); if (chkTest.Checked) UpdateTestControls(); } };
        }

        DateTime? FindNextSilenceStart(SettingsDoc d, DateTime from)
        {
            PrayerSlot best = null;
            for (int off = 0; off <= 4; off++)
            {
                DayPlan plan = SilenceEngine.PlanFor(d, from.Date.AddDays(off));
                foreach (PrayerSlot s in plan.Slots)
                {
                    if (!s.Enabled) continue;
                    if (s.WindowStart <= from) continue;
                    if (best == null || s.WindowStart < best.WindowStart) best = s;
                }
            }
            return best == null ? (DateTime?)null : best.WindowStart;
        }

        // Ticking "Test mode" should always land inside a silence window so pressing Save
        // immediately turns the widget red and mutes the PC; otherwise jump to the next one.
        void EnsureTestHitsWindow()
        {
            SettingsDoc d = BuildDoc();
            if (SilenceEngine.ActiveAt(d, new RuntimeState(), dtTest.Value) != null) return;
            DateTime? next = FindNextSilenceStart(d, DateTime.Now);
            if (!next.HasValue)
            {
                SetUserError("No enabled prayer found to test. Tick a prayer first.");
                return;
            }
            SetUserError("");
            dtTest.Value = next.Value;
        }

        void BuildSync(Panel scroll)
        {
            GroupBox g = Group(scroll, "Sync and PIN", 10, 656, 684, 96, fontSmall);
            lblSync = Ui.Lbl("", 14, 22, 330, 68, fontUi, Color.FromArgb(30, 30, 30));
            g.Controls.Add(lblSync);
            btnSync = Ui.Btn("Sync setup...", 352, 22, 156, 28);
            g.Controls.Add(btnSync);
            btnPin = Ui.Btn("Change PIN...", 514, 22, 156, 28);
            g.Controls.Add(btnPin);
            btnWeb = Ui.Btn("Open web settings page", 352, 56, 318, 28);
            g.Controls.Add(btnWeb);
            btnSync.Click += BtnSync_Click;
            btnPin.Click += delegate
            {
                if (PinSetDialog.Change(this, cfg)) SetUserError("");
            };
            btnWeb.Click += delegate
            {
                if (!cfg.IsSync || cfg.Server.Length == 0) return;
                try { System.Diagnostics.Process.Start(cfg.Server); } catch { }
            };
        }

        void UpdateTestControls()
        {
            bool on = chkTest.Checked;
            dtTest.Enabled = on;
            btnTestNext.Enabled = true;
            btnStopTest.Enabled = on;
            UpdateTestInfo();
        }

        void UpdateTestInfo()
        {
            if (lblTestInfo == null) return;
            if (chkTest.Checked)
            {
                SettingsDoc d = BuildDoc();
                RuntimeState st = new RuntimeState();
                ActiveWindow a = SilenceEngine.ActiveAt(d, st, dtTest.Value);
                if (a != null)
                    lblTestInfo.Text = "At " + SettingsDoc.FormatTime12(dtTest.Value) + " " + a.Slot.Name + " silence is active. Press Save: the widget turns red and this PC is muted.";
                else
                {
                    NextWindow n = SilenceEngine.NextAfter(d, st, dtTest.Value);
                    lblTestInfo.Text = n != null
                        ? "At " + SettingsDoc.FormatTime12(dtTest.Value) + " no prayer is active. Next: " + n.Slot.Name + " " + SettingsDoc.FormatTime12(n.At) + ". Click 'Test next silence now' to jump in."
                        : "At " + SettingsDoc.FormatTime12(dtTest.Value) + " no prayer is active.";
                }
            }
            else if (testWasOn)
                lblTestInfo.Text = "Press Save to stop test mode and return to the real clock.";
            else
                lblTestInfo.Text = "Tick Test mode (or click 'Test next silence now') then press Save. Test mode mutes this PC for real.";
        }

        void SetUserError(string text)
        {
            userError = text ?? "";
            RefreshMessage();
        }

        void RefreshMessage()
        {
            if (lblError == null) return;
            if (userError.Length > 0)
            {
                lblError.ForeColor = Color.FromArgb(179, 38, 30);
                lblError.Text = userError;
            }
            else if (warnings.Length > 0)
            {
                lblError.ForeColor = Color.FromArgb(180, 90, 0);
                lblError.Text = warnings;
            }
            else
            {
                lblError.Text = "";
            }
        }

        // A fixed time hours away from the prayer's own waqt is almost always a typo or AM/PM slip.
        string BuildWarnings(SettingsDoc d)
        {
            bool any = false;
            for (int i = 0; i < 5; i++) if (d.Prayers[i].Enabled) any = true;
            if (!any) return "No prayer is ticked - nothing will be silenced.";
            DayPlan plan = SilenceEngine.PlanFor(d, DateTime.Today);
            string w = "";
            foreach (PrayerSlot s in plan.Slots)
            {
                if (!s.Enabled || s.Source != "fixed") continue;
                int diff = Math.Abs((int)(s.Jamaat - s.Waqto).TotalMinutes);
                if (diff > 180)
                    w += s.Name + ": fixed time " + SettingsDoc.FormatTime12(s.Jamaat) + " is far from its waqt (" + SettingsDoc.FormatTime12(s.Waqto) + "). Untick 'Fixed time' to use the rule. ";
            }
            return w.Trim();
        }

        void UpdateSyncLabel()
        {
            if (cfg.IsSync)
            {
                string peer = cfg.DeviceName.Length > 0 ? cfg.DeviceName : Environment.MachineName;
                lblSync.Text = "Sync is ON\r\nWeb page: " + cfg.Server + "\r\nThis PC: " + peer + " (settings version " + cfg.AppliedVer + ")";
            }
            else
            {
                lblSync.Text = "Single PC - no sync, fully offline\r\nThis PC: " + (cfg.DeviceName.Length > 0 ? cfg.DeviceName : Environment.MachineName);
            }
            if (btnWeb != null) btnWeb.Enabled = cfg.IsSync;
        }

        void BtnSync_Click(object sender, EventArgs e)
        {
            string localJson = BuildDoc().ToJson();
            using (SyncSetupDialog d = new SyncSetupDialog(cfg, localJson))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!d.SyncMode)
                {
                    cfg.Mode = "single"; cfg.Server = ""; cfg.Pass = "";
                    cfg.AppliedVer = 0; cfg.Pending = false; cfg.PendingLabel = ""; cfg.PushedVer = 0;
                    Store.SaveConfig(cfg);
                    SyncChangedToSingle = true;
                    SyncAdoptedDocJson = "";
                    SetUserError("");
                }
                else
                {
                    cfg.Mode = "sync"; cfg.Server = d.Server; cfg.Pass = d.Pass; cfg.DeviceName = d.DeviceName;
                    cfg.AppliedVer = d.AppliedVer; cfg.Pending = false; cfg.PendingLabel = ""; cfg.PushedVer = 0;
                    Store.SaveConfig(cfg);
                    SyncAppliedVer = d.AppliedVer;
                    SyncAdoptedDocJson = d.AdoptedDocJson;
                    if (d.AdoptedDocJson.Length > 0)
                    {
                        loading = true;
                        doc = SettingsDoc.Parse(d.AdoptedDocJson);
                        Store.SaveSettings(doc);
                        LoadDoc(doc);
                        loading = false;
                        UpdatePreview();
                    }
                }
                UpdateSyncLabel();
            }
        }

        // ---------- load / save ----------

        void ApplyMethodAngles()
        {
            if (cmbMethod.SelectedIndex < 0) return;
            PrayerMethodOption o = PrayerMethods.All[cmbMethod.SelectedIndex];
            bool custom = o.Key == PrayerMethods.Custom;
            numFajrAngle.Enabled = custom;
            numIshaAngle.Enabled = custom;
            if (!custom)
            {
                suppressPreview = true;
                numFajrAngle.Value = Math.Max(0, Math.Min(30, (decimal)o.FajrAngle));
                numIshaAngle.Value = Math.Max(0, Math.Min(30, (decimal)o.IshaAngle));
                suppressPreview = false;
            }
        }

        void LoadDoc(SettingsDoc d)
        {
            bool wasLoading = loading;
            loading = true;
            try
            {
                int cityIdx = -1;
                for (int i = 0; i < Locations.All.Length; i++)
                    if (Locations.All[i].Name == d.City) { cityIdx = i; break; }
                cmbCity.SelectedIndex = cityIdx >= 0 ? cityIdx : 0;

                int methodIdx = 0;
                for (int i = 0; i < PrayerMethods.All.Length; i++)
                    if (PrayerMethods.All[i].Key == d.MethodKey) { methodIdx = i; break; }
                cmbMethod.SelectedIndex = methodIdx;
                ApplyMethodAngles();
                if (d.MethodKey == PrayerMethods.Custom)
                {
                    numFajrAngle.Value = Math.Max(0, Math.Min(30, (decimal)d.FajrAngle));
                    numIshaAngle.Value = Math.Max(0, Math.Min(30, (decimal)d.IshaAngle));
                }
                cmbAsr.SelectedIndex = d.Hanafi ? 0 : 1;
                SetTimePicker(dtJumuah, d.JumuahTime ?? "");

                for (int i = 0; i < 5; i++)
                {
                    PrayerConfig p = d.Prayers[i];
                    chkOn[i].Checked = p.Enabled;
                    numOffset[i].Value = Math.Max(0, Math.Min(120, p.Offset));
                    int stepIdx = Array.IndexOf(SettingsDoc.StepChoices, p.Step);
                    cmbStep[i].SelectedIndex = stepIdx >= 0 ? stepIdx : 2;
                    numPlus[i].Value = Math.Max(-60, Math.Min(60, p.PlusMinus));
                    SetTimePicker(dtFixed[i], p.FixedTime ?? "");
                    numBefore[i].Value = Math.Max(0, Math.Min(120, p.SilenceBefore));
                    numAfter[i].Value = Math.Max(0, Math.Min(180, p.SilenceAfter));
                }
            }
            finally { loading = wasLoading; }
        }

        SettingsDoc BuildDoc()
        {
            SettingsDoc d = SettingsDoc.Default();
            string cityName = cmbCity.SelectedItem as string;
            Locations.City c = Locations.Find(cityName ?? "");
            if (c == null) c = Locations.Dhaka;
            d.City = c.Name; d.Lat = c.Lat; d.Lon = c.Lon;

            int mi = cmbMethod.SelectedIndex < 0 ? 0 : cmbMethod.SelectedIndex;
            PrayerMethodOption opt = PrayerMethods.All[mi];
            d.MethodKey = opt.Key;
            if (opt.Key == PrayerMethods.Custom)
            {
                d.FajrAngle = (double)numFajrAngle.Value;
                d.IshaAngle = (double)numIshaAngle.Value;
            }
            else
            {
                d.FajrAngle = opt.FajrAngle;
                d.IshaAngle = opt.IshaAngle;
            }
            d.Hanafi = cmbAsr.SelectedIndex == 0;
            d.JumuahTime = GetTimePicker(dtJumuah);

            for (int i = 0; i < 5; i++)
            {
                PrayerConfig p = d.Prayers[i];
                p.Enabled = chkOn[i].Checked;
                p.Offset = (int)numOffset[i].Value;
                int si = cmbStep[i].SelectedIndex < 0 ? 2 : cmbStep[i].SelectedIndex;
                p.Step = SettingsDoc.StepChoices[si];
                p.PlusMinus = (int)numPlus[i].Value;
                p.FixedTime = GetTimePicker(dtFixed[i]);
                p.SilenceBefore = (int)numBefore[i].Value;
                p.SilenceAfter = (int)numAfter[i].Value;
            }
            d.Normalize();
            return d;
        }

        void UpdatePreview()
        {
            if (suppressPreview) return;
            try
            {
                SettingsDoc d = BuildDoc();
                DateTime day = chkTest.Checked ? dtTest.Value.Date : DateTime.Today;
                DayPlan plan = SilenceEngine.PlanFor(d, day);
                string[] s = new string[5];
                for (int i = 0; i < 5; i++)
                {
                    PrayerSlot sl = plan.Slots[i];
                    s[i] = sl.Name + " " + SettingsDoc.FormatTime12(sl.Waqto) + " -> " + SettingsDoc.FormatTime12(sl.Jamaat) + (sl.Enabled ? "" : " (off)");
                    string tag = sl.Source == "jumuah" ? " Jumu'ah" : (sl.Source == "fixed" ? " fixed" : "");
                    if (lblToday[i] != null)
                    {
                        lblToday[i].Text = SettingsDoc.FormatTime12(sl.Jamaat) + tag + (sl.Enabled ? "" : " (off)");
                        lblToday[i].ForeColor = sl.Enabled ? Color.FromArgb(20, 20, 20) : Color.FromArgb(130, 130, 130);
                    }
                }
                string jm = "";
                if (plan.IsFriday && d.JumuahTime.Length > 0)
                    jm = "   Jumu'ah " + SettingsDoc.FormatTime12(d.JumuahTime);
                string dateLabel = day.ToString("ddd dd MMM", System.Globalization.CultureInfo.InvariantCulture);
                lblPreview.Text = dateLabel + "   " + s[0] + " | " + s[1] + "\r\n" +
                                  "           " + s[2] + " | " + s[3] + "\r\n" +
                                  "           " + s[4] + jm + " | Sunrise " + SettingsDoc.FormatTime12(plan.Times.Sunrise);
                warnings = BuildWarnings(d);
            }
            catch (Exception ex)
            {
                lblPreview.Text = "Preview not available: " + ex.Message;
                for (int i = 0; i < 5; i++) if (lblToday[i] != null) lblToday[i].Text = "";
                warnings = "";
            }
            RefreshMessage();
        }

        void BtnSave_Click(object sender, EventArgs e)
        {
            SetUserError("");
            if (chkTest.Checked && dtTest.Value.Year < 2020)
            {
                SetUserError("Pick a test date in 2020 or later.");
                return;
            }
            SettingsDoc d = BuildDoc();
            cfg.SoundButtonEnabled = chkSoundEnabled.Checked;
            cfg.SoundButtonPin = chkSoundPin.Checked && chkSoundEnabled.Checked;
            Store.SaveConfig(cfg);
            ResultDoc = d;
            DialogResult = DialogResult.OK;
        }
    }
}
