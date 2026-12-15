using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string dataDir = null, testNow = null;
            bool restoreOnly = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--data-dir" && i + 1 < args.Length) dataDir = args[++i];
                else if (args[i] == "--test-now" && i + 1 < args.Length) testNow = args[++i];
                else if (args[i] == "--restore-volume") restoreOnly = true;
            }
            if (string.IsNullOrEmpty(dataDir))
                dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JamaatHush");
            try { Directory.CreateDirectory(dataDir); } catch { }
            Store.DataDir = dataDir;

            if (restoreOnly)
            {
                try
                {
                    VolumeGuard g = new VolumeGuard(dataDir);
                    g.LoadSnapshot();
                    if (g.HasSnapshot) g.Restore(false, Environment.MachineName, "JamaatHush was stopped for update or uninstall");
                }
                catch { }
                return;
            }

            bool firstRun = !Store.ConfigExists;
            Config cfg = Store.LoadConfig();
            if (firstRun || !cfg.HasPin)
            {
                using (FirstRunDialog d = new FirstRunDialog(cfg.DeviceName))
                {
                    if (d.ShowDialog() != DialogResult.OK) return;
                    cfg.Mode = d.SyncMode ? "sync" : "single";
                    cfg.Server = d.SyncMode ? d.Server : "";
                    cfg.Pass = d.SyncMode ? d.Pass : "";
                    if (!string.IsNullOrEmpty(d.DeviceName)) cfg.DeviceName = d.DeviceName;
                    cfg.SetPin(d.Pin);
                    cfg.AppliedVer = d.SyncMode ? d.AppliedVer : 0;
                    cfg.Pending = false;
                    cfg.PendingLabel = "";
                    cfg.PushedVer = 0;
                    Store.SaveConfig(cfg);
                    if (d.AdoptedDocJson.Length > 0)
                        Store.SaveSettings(SettingsDoc.Parse(d.AdoptedDocJson));
                    else if (Store.ReadAll(Store.SettingsPath).Trim().Length == 0)
                        Store.SaveSettings(SettingsDoc.Default());
                }
            }

            bool created;
            string mutexName = "JamaatHush_" + HashName(dataDir);
            using (Mutex mutex = new Mutex(true, mutexName, out created))
            {
                if (!created) return; // already running for this data folder
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    LogError(dataDir, e.Exception);
                };
                try
                {
                    Application.Run(new Widget(testNow));
                }
                catch (Exception ex)
                {
                    LogError(dataDir, ex);
                    throw;
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        static void LogError(string dataDir, Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(dataDir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + ex + "\r\n\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }

        static string HashName(string s)
        {
            uint h = 2166136261;
            string low = (s ?? "").ToLowerInvariant();
            foreach (char c in low)
            {
                h ^= c;
                h *= 16777619;
            }
            return h.ToString("x8");
        }
    }
}
