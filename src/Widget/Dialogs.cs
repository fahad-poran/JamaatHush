using System;
using System.Drawing;
using System.Windows.Forms;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    // Asks for the existing PIN before protected actions.
    public class PinDialog : Form
    {
        TextBox box;
        Label error;
        public string Pin = "";

        public PinDialog(string action)
        {
            Text = "JamaatHush - PIN";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(330, 165);
            BackColor = Color.White;
            Font = Ui.MakeFont(9.5f, FontStyle.Regular);

            Controls.Add(Ui.Lbl("Enter the Settings PIN to " + action + ".", 16, 14, 298, 36, Ui.MakeFont(10f, FontStyle.Regular), null));
            box = Ui.Txt(16, 58, 298, "");
            box.UseSystemPasswordChar = true;
            box.MaxLength = 16;
            Controls.Add(box);
            error = Ui.Lbl("", 16, 88, 298, 20, Ui.MakeFont(9f, FontStyle.Regular), Color.FromArgb(179, 38, 30));
            Controls.Add(error);
            Button ok = Ui.Btn("OK", 214, 118, 100, 30);
            Button cancel = Ui.Btn("Cancel", 114, 118, 92, 30);
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
            Shown += delegate { box.Focus(); };
        }

        public void Reset(string message)
        {
            error.Text = message;
            box.Text = "";
            box.Focus();
        }

        // Shows the dialog repeatedly until the right PIN is entered or the operator cancels.
        public static bool RequirePin(IWin32Window owner, Config cfg, string action)
        {
            if (!cfg.HasPin) return true;
            using (PinDialog d = new PinDialog(action))
            {
                while (d.ShowDialog(owner) == DialogResult.OK)
                {
                    if (cfg.VerifyPin(d.box.Text)) return true;
                    d.Reset("Wrong PIN - try again");
                }
            }
            return false;
        }
    }

    // Choose a new PIN (first run and "Change PIN").
    public class PinSetDialog : Form
    {
        TextBox pin1, pin2;
        Label error;
        public string Pin = "";

        public PinSetDialog(string title, string heading)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(360, 205);
            BackColor = Color.White;
            Font = Ui.MakeFont(9.5f, FontStyle.Regular);

            Controls.Add(Ui.Lbl(heading, 16, 14, 328, 36, Ui.MakeFont(10f, FontStyle.Regular), null));
            Controls.Add(Ui.Lbl("New PIN (4-10 digits)", 16, 56, 328, 18, Ui.MakeFont(9f, FontStyle.Regular), null));
            pin1 = Ui.Txt(16, 76, 150, "");
            pin1.UseSystemPasswordChar = true; pin1.MaxLength = 10;
            Controls.Add(pin1);
            Controls.Add(Ui.Lbl("Repeat PIN", 186, 56, 150, 18, Ui.MakeFont(9f, FontStyle.Regular), null));
            pin2 = Ui.Txt(186, 76, 150, "");
            pin2.UseSystemPasswordChar = true; pin2.MaxLength = 10;
            Controls.Add(pin2);
            Controls.Add(Ui.Lbl("This PIN is needed to open Settings, Quit, and (if you turn it on) Enable sound.", 16, 106, 328, 34, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(100, 100, 100)));
            error = Ui.Lbl("", 16, 138, 328, 20, Ui.MakeFont(9f, FontStyle.Regular), Color.FromArgb(179, 38, 30));
            Controls.Add(error);
            Button ok = Ui.Btn("Save PIN", 232, 162, 112, 30);
            Button cancel = Ui.Btn("Cancel", 136, 162, 88, 30);
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
            ok.Click += delegate
            {
                string err = Ui.ValidatePin(pin1.Text, pin2.Text);
                if (err.Length > 0) { error.Text = err; DialogResult = DialogResult.None; return; }
                Pin = pin1.Text;
            };
            Shown += delegate { pin1.Focus(); };
        }

        public static bool Change(IWin32Window owner, Config cfg)
        {
            using (PinSetDialog d = new PinSetDialog("JamaatHush - Change PIN", "Choose a new PIN for this PC."))
            {
                if (d.ShowDialog(owner) != DialogResult.OK) return false;
                cfg.SetPin(d.Pin);
                Store.SaveConfig(cfg);
                return true;
            }
        }
    }

    // First run: pick single-PC or sync mode, enter the PIN. In sync mode it also talks
    // to the server once: adopts the server's settings if they exist, otherwise uploads
    // this PC's defaults as the starting settings.
    public class FirstRunDialog : Form
    {
        RadioButton rbSingle, rbSync;
        TextBox txtServer, txtPass, txtName;
        TextBox pin1, pin2;
        Label status, error;
        Panel syncPanel;

        public bool SyncMode = false;
        public string Server = "", Pass = "", DeviceName = "", Pin = "";
        public string AdoptedDocJson = "";
        public int AppliedVer = 0;

        public FirstRunDialog(string machineName)
        {
            Text = "JamaatHush - first run";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            ClientSize = new Size(500, 628);
            BackColor = Color.White;
            Font = Ui.MakeFont(9.5f, FontStyle.Regular);

            Controls.Add(Ui.Lbl("Welcome to JamaatHush", 16, 14, 468, 30, Ui.MakeFont(15f, FontStyle.Bold), null));
            Controls.Add(Ui.Lbl("Silences this PC during Jamaat. Choose how this PC should work:", 16, 50, 468, 20, Ui.MakeFont(9.5f, FontStyle.Regular), Color.FromArgb(70, 70, 70)));

            GroupBox gbMode = new GroupBox();
            gbMode.Text = "How will you use JamaatHush?";
            gbMode.Location = new Point(16, 80);
            gbMode.Size = new Size(468, 336);
            gbMode.Font = Ui.MakeFont(9.5f, FontStyle.Regular);
            Controls.Add(gbMode);

            rbSingle = new RadioButton();
            rbSingle.Text = "Use on this PC only";
            rbSingle.Location = new Point(16, 24);
            rbSingle.Size = new Size(420, 22);
            rbSingle.Checked = true;
            gbMode.Controls.Add(rbSingle);
            gbMode.Controls.Add(Ui.Lbl("Fully offline. Nothing leaves this PC. Best for a single office PC.", 34, 46, 420, 18, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(100, 100, 100)));

            rbSync = new RadioButton();
            rbSync.Text = "Sync with another PC";
            rbSync.Location = new Point(16, 72);
            rbSync.Size = new Size(420, 22);
            gbMode.Controls.Add(rbSync);
            gbMode.Controls.Add(Ui.Lbl("Change settings on one PC and the other PC picks them up within a minute.", 34, 94, 420, 18, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(100, 100, 100)));

            syncPanel = new Panel();
            syncPanel.Location = new Point(30, 118);
            syncPanel.Size = new Size(424, 208);
            gbMode.Controls.Add(syncPanel);

            syncPanel.Controls.Add(Ui.Lbl("Server address (from your Cloudflare Worker)", 0, 0, 420, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtServer = Ui.Txt(0, 20, 420, "");
            syncPanel.Controls.Add(txtServer);
            syncPanel.Controls.Add(Ui.Lbl("Passphrase (the same on both PCs)", 0, 50, 200, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtPass = Ui.Txt(0, 70, 200, "");
            txtPass.UseSystemPasswordChar = true;
            syncPanel.Controls.Add(txtPass);
            syncPanel.Controls.Add(Ui.Lbl("Name of this PC", 216, 50, 200, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtName = Ui.Txt(216, 70, 204, machineName ?? "");
            txtName.MaxLength = 40;
            syncPanel.Controls.Add(txtName);
            Button btnTest = Ui.Btn("Test connection", 0, 104, 130, 30);
            syncPanel.Controls.Add(btnTest);
            status = Ui.Lbl("", 140, 102, 284, 44, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(80, 80, 80));
            syncPanel.Controls.Add(status);
            syncPanel.Controls.Add(Ui.Lbl("No account needed. Both PCs use the same server address and passphrase. Open that address in a browser on any device to see the web settings page.", 0, 150, 420, 46, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(120, 120, 120)));

            GroupBox gbPin = new GroupBox();
            gbPin.Text = "Settings PIN";
            gbPin.Location = new Point(16, 424);
            gbPin.Size = new Size(468, 108);
            gbPin.Font = Ui.MakeFont(9.5f, FontStyle.Regular);
            Controls.Add(gbPin);
            gbPin.Controls.Add(Ui.Lbl("The operator needs this PIN to open Settings or Quit (and to press Enable sound, if you turn that on).", 14, 22, 440, 32, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(100, 100, 100)));
            gbPin.Controls.Add(Ui.Lbl("New PIN (4-10 digits)", 14, 56, 160, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            pin1 = Ui.Txt(14, 76, 150, "");
            pin1.UseSystemPasswordChar = true; pin1.MaxLength = 10;
            gbPin.Controls.Add(pin1);
            gbPin.Controls.Add(Ui.Lbl("Repeat PIN", 184, 56, 160, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            pin2 = Ui.Txt(184, 76, 150, "");
            pin2.UseSystemPasswordChar = true; pin2.MaxLength = 10;
            gbPin.Controls.Add(pin2);

            error = Ui.Lbl("", 16, 538, 468, 32, Ui.MakeFont(9f, FontStyle.Regular), Color.FromArgb(179, 38, 30));
            Controls.Add(error);
            Button btnStart = Ui.Btn("Start JamaatHush", 288, 582, 184, 32);
            Button btnQuit = Ui.Btn("Quit", 190, 582, 88, 32);
            btnStart.DialogResult = DialogResult.OK;
            btnQuit.DialogResult = DialogResult.Cancel;
            AcceptButton = btnStart;
            CancelButton = btnQuit;
            Controls.Add(btnStart);
            Controls.Add(btnQuit);

            rbSingle.CheckedChanged += delegate { syncPanel.Enabled = rbSync.Checked; status.Text = ""; };
            rbSync.CheckedChanged += delegate { syncPanel.Enabled = rbSync.Checked; status.Text = ""; };
            syncPanel.Enabled = false;

            btnTest.Click += delegate
            {
                status.ForeColor = Color.FromArgb(80, 80, 80);
                status.Text = "Checking...";
                Application.DoEvents();
                string err = SyncClient.TestConnection(txtServer.Text, txtPass.Text.Trim());
                if (err.Length == 0) { status.ForeColor = Color.FromArgb(30, 130, 60); status.Text = "Connected to the server."; }
                else { status.ForeColor = Color.FromArgb(179, 38, 30); status.Text = err; }
            };

            btnStart.Click += delegate
            {
                error.Text = "";
                string err = Ui.ValidatePin(pin1.Text, pin2.Text);
                if (err.Length > 0) { error.Text = err; DialogResult = DialogResult.None; return; }
                Pin = pin1.Text;
                if (!rbSync.Checked)
                {
                    SyncMode = false;
                    DialogResult = DialogResult.OK;
                    return;
                }
                string server = SyncClient.NormalizeServer(txtServer.Text);
                string pass = txtPass.Text.Trim();
                string name = txtName.Text.Trim();
                if (server.Length == 0) { error.Text = "Enter the server address, or choose 'Use on this PC only'."; DialogResult = DialogResult.None; return; }
                if (pass.Length == 0) { error.Text = "Enter the passphrase."; DialogResult = DialogResult.None; return; }
                if (name.Length == 0) name = Environment.MachineName;
                Cursor = Cursors.WaitCursor;
                error.Text = "Connecting to the server...";
                Application.DoEvents();
                try
                {
                    PullResult p = SyncClient.Pull(server, pass, 0);
                    if (!p.Ok) { error.Text = p.Error; DialogResult = DialogResult.None; return; }
                    if (p.DocJson.Length > 0)
                    {
                        AdoptedDocJson = p.DocJson;
                        AppliedVer = p.Ver;
                    }
                    else
                    {
                        PushResult pr = SyncClient.Push(server, pass, SettingsDoc.Default().ToJson(), 0);
                        if (!pr.Ok) { error.Text = pr.Error; DialogResult = DialogResult.None; return; }
                        AppliedVer = pr.Ver;
                    }
                    SyncMode = true; Server = server; Pass = pass; DeviceName = name;
                    DialogResult = DialogResult.OK;
                }
                finally { Cursor = Cursors.Default; }
            };

            Shown += delegate { pin1.Focus(); };
        }
    }

    // Change sync settings later from Settings. In sync mode it checks the connection and
    // either adopts the server's settings or uploads this PC's settings.
    public class SyncSetupDialog : Form
    {
        RadioButton rbSingle, rbSync;
        TextBox txtServer, txtPass, txtName;
        Label status, error;
        Panel syncPanel;
        readonly string localDocJson;

        public bool SyncMode = false;
        public string Server = "", Pass = "", DeviceName = "";
        public string AdoptedDocJson = "";
        public int AppliedVer = 0;

        public SyncSetupDialog(Config cfg, string localDocJson)
        {
            this.localDocJson = localDocJson;
            Text = "JamaatHush - Sync setup";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(480, 380);
            BackColor = Color.White;
            Font = Ui.MakeFont(9.5f, FontStyle.Regular);

            Controls.Add(Ui.Lbl("Sync with another PC", 16, 12, 448, 26, Ui.MakeFont(12f, FontStyle.Bold), null));

            rbSingle = new RadioButton();
            rbSingle.Text = "Use on this PC only (no sync)";
            rbSingle.Location = new Point(16, 48);
            rbSingle.Size = new Size(440, 22);
            Controls.Add(rbSingle);
            rbSync = new RadioButton();
            rbSync.Text = "Sync with another PC";
            rbSync.Location = new Point(16, 76);
            rbSync.Size = new Size(440, 22);
            Controls.Add(rbSync);
            if (cfg.IsSync) rbSync.Checked = true; else rbSingle.Checked = true;

            syncPanel = new Panel();
            syncPanel.Location = new Point(30, 104);
            syncPanel.Size = new Size(434, 176);
            Controls.Add(syncPanel);
            syncPanel.Controls.Add(Ui.Lbl("Server address (your Cloudflare Worker address)", 0, 0, 430, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtServer = Ui.Txt(0, 20, 430, cfg.IsSync ? cfg.Server : "");
            syncPanel.Controls.Add(txtServer);
            syncPanel.Controls.Add(Ui.Lbl("Passphrase", 0, 52, 210, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtPass = Ui.Txt(0, 72, 210, cfg.IsSync ? cfg.Pass : "");
            txtPass.UseSystemPasswordChar = true;
            syncPanel.Controls.Add(txtPass);
            syncPanel.Controls.Add(Ui.Lbl("Name of this PC", 222, 52, 208, 18, Ui.MakeFont(8.5f, FontStyle.Regular), null));
            txtName = Ui.Txt(222, 72, 208, cfg.DeviceName ?? "");
            txtName.MaxLength = 40;
            syncPanel.Controls.Add(txtName);
            Button btnTest = Ui.Btn("Test connection", 0, 108, 130, 30);
            syncPanel.Controls.Add(btnTest);
            Button btnWeb = Ui.Btn("Open web page", 0, 144, 130, 26);
            syncPanel.Controls.Add(btnWeb);
            status = Ui.Lbl("", 140, 106, 292, 58, Ui.MakeFont(8.5f, FontStyle.Regular), Color.FromArgb(80, 80, 80));
            syncPanel.Controls.Add(status);

            error = Ui.Lbl("", 16, 294, 448, 32, Ui.MakeFont(9f, FontStyle.Regular), Color.FromArgb(179, 38, 30));
            Controls.Add(error);
            Button btnSave = Ui.Btn("Save", 336, 336, 128, 32);
            Button btnCancel = Ui.Btn("Cancel", 232, 336, 96, 32);
            btnSave.DialogResult = DialogResult.OK;
            btnCancel.DialogResult = DialogResult.Cancel;
            AcceptButton = btnSave;
            CancelButton = btnCancel;
            Controls.Add(btnSave);
            Controls.Add(btnCancel);

            rbSingle.CheckedChanged += delegate { syncPanel.Enabled = rbSync.Checked; };
            rbSync.CheckedChanged += delegate { syncPanel.Enabled = rbSync.Checked; };
            syncPanel.Enabled = rbSync.Checked;

            btnTest.Click += delegate
            {
                status.ForeColor = Color.FromArgb(80, 80, 80);
                status.Text = "Checking...";
                Application.DoEvents();
                string err = SyncClient.TestConnection(txtServer.Text, txtPass.Text.Trim());
                if (err.Length == 0) { status.ForeColor = Color.FromArgb(30, 130, 60); status.Text = "Connected to the server. Open the web page to see it in a browser."; }
                else { status.ForeColor = Color.FromArgb(179, 38, 30); status.Text = err; }
            };
            btnWeb.Click += delegate
            {
                string url = SyncClient.NormalizeServer(txtServer.Text);
                if (url.Length == 0)
                {
                    status.ForeColor = Color.FromArgb(179, 38, 30);
                    status.Text = "Enter the server address first.";
                    return;
                }
                try
                {
                    System.Diagnostics.Process.Start(url);
                    status.ForeColor = Color.FromArgb(80, 80, 80);
                    status.Text = "Opened " + url + " in your browser. Sign in with the passphrase.";
                }
                catch
                {
                    status.ForeColor = Color.FromArgb(179, 38, 30);
                    status.Text = "Could not open the browser. Type this address in a browser: " + url;
                }
            };

            btnSave.Click += delegate
            {
                error.Text = "";
                if (!rbSync.Checked)
                {
                    SyncMode = false;
                    DialogResult = DialogResult.OK;
                    return;
                }
                string server = SyncClient.NormalizeServer(txtServer.Text);
                string pass = txtPass.Text.Trim();
                string name = txtName.Text.Trim();
                if (server.Length == 0) { error.Text = "Enter the server address."; DialogResult = DialogResult.None; return; }
                if (pass.Length == 0) { error.Text = "Enter the passphrase."; DialogResult = DialogResult.None; return; }
                if (name.Length == 0) name = Environment.MachineName;
                Cursor = Cursors.WaitCursor;
                error.Text = "Connecting to the server...";
                Application.DoEvents();
                try
                {
                    PullResult p = SyncClient.Pull(server, pass, 0);
                    if (!p.Ok) { error.Text = p.Error; DialogResult = DialogResult.None; return; }
                    if (p.DocJson.Length > 0)
                    {
                        AdoptedDocJson = p.DocJson;
                        AppliedVer = p.Ver;
                    }
                    else
                    {
                        PushResult pr = SyncClient.Push(server, pass, localDocJson, 0);
                        if (!pr.Ok) { error.Text = pr.Error; DialogResult = DialogResult.None; return; }
                        AppliedVer = pr.Ver;
                    }
                    SyncMode = true; Server = server; Pass = pass; DeviceName = name;
                    DialogResult = DialogResult.OK;
                }
                finally { Cursor = Cursors.Default; }
            };
        }
    }
}
