using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    public class Config
    {
        public string Mode = "single";      // "single" or "sync"
        public string Server = "";
        public string Pass = "";
        public string DeviceId = "";
        public string DeviceName = "";
        public string PinSalt = "";
        public string PinHash = "";
        public int PinIter = 10000;
        public int X = int.MinValue, Y = int.MinValue;
        public bool Hidden = false;
        public bool OnTop = false;
        public bool SoundButtonEnabled = true;
        public bool SoundButtonPin = false;
        public bool TestMode = false;
        public string TestNow = "";
        public int AppliedVer = 0;
        public bool Pending = false;
        public string PendingLabel = "";
        public int PushedVer = 0;
        public bool HintShown = false;

        public bool HasPin { get { return !string.IsNullOrEmpty(PinHash) && !string.IsNullOrEmpty(PinSalt); } }
        public bool IsSync { get { return Mode == "sync" && Server.Length > 0 && Pass.Length > 0; } }

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder(600);
            sb.Append("{\"mode\":").Append(Json.Esc(Mode));
            sb.Append(",\"server\":").Append(Json.Esc(Server));
            sb.Append(",\"pass\":").Append(Json.Esc(Pass));
            sb.Append(",\"deviceId\":").Append(Json.Esc(DeviceId));
            sb.Append(",\"deviceName\":").Append(Json.Esc(DeviceName));
            sb.Append(",\"pinSalt\":").Append(Json.Esc(PinSalt));
            sb.Append(",\"pinHash\":").Append(Json.Esc(PinHash));
            sb.Append(",\"pinIter\":").Append(PinIter.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"x\":").Append(X.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"y\":").Append(Y.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"hidden\":").Append(Hidden ? "true" : "false");
            sb.Append(",\"onTop\":").Append(OnTop ? "true" : "false");
            sb.Append(",\"soundButtonEnabled\":").Append(SoundButtonEnabled ? "true" : "false");
            sb.Append(",\"soundButtonPin\":").Append(SoundButtonPin ? "true" : "false");
            sb.Append(",\"testMode\":").Append(TestMode ? "true" : "false");
            sb.Append(",\"testNow\":").Append(Json.Esc(TestNow));
            sb.Append(",\"appliedVer\":").Append(AppliedVer.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"pending\":").Append(Pending ? "true" : "false");
            sb.Append(",\"pendingLabel\":").Append(Json.Esc(PendingLabel));
            sb.Append(",\"pushedVer\":").Append(PushedVer.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"hintShown\":").Append(HintShown ? "true" : "false");
            sb.Append('}');
            return sb.ToString();
        }

        public static Config Parse(string json)
        {
            Config c = new Config();
            if (string.IsNullOrEmpty(json)) return c;
            Dictionary<string, object> d;
            try { d = Json.Parse(json) as Dictionary<string, object>; } catch { return c; }
            if (d == null) return c;
            c.Mode = Json.Str(d, "mode", "single") == "sync" ? "sync" : "single";
            c.Server = Json.Str(d, "server", "");
            c.Pass = Json.Str(d, "pass", "");
            c.DeviceId = Json.Str(d, "deviceId", "");
            c.DeviceName = Json.Str(d, "deviceName", "");
            c.PinSalt = Json.Str(d, "pinSalt", "");
            c.PinHash = Json.Str(d, "pinHash", "");
            c.PinIter = Math.Max(1000, Math.Min(200000, Json.Int(d, "pinIter", 10000)));
            c.X = Json.Int(d, "x", int.MinValue);
            c.Y = Json.Int(d, "y", int.MinValue);
            c.Hidden = Json.Bool(d, "hidden", false);
            c.OnTop = Json.Bool(d, "onTop", false);
            c.SoundButtonEnabled = Json.Bool(d, "soundButtonEnabled", true);
            c.SoundButtonPin = Json.Bool(d, "soundButtonPin", false);
            c.TestMode = Json.Bool(d, "testMode", false);
            c.TestNow = Json.Str(d, "testNow", "");
            c.AppliedVer = Math.Max(0, Json.Int(d, "appliedVer", 0));
            c.Pending = Json.Bool(d, "pending", false);
            c.PendingLabel = Json.Str(d, "pendingLabel", "");
            c.PushedVer = Math.Max(0, Json.Int(d, "pushedVer", 0));
            c.HintShown = Json.Bool(d, "hintShown", false);
            return c;
        }

        public void SetPin(string pin)
        {
            byte[] salt = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            PinSalt = Hex(salt);
            PinIter = 10000;
            PinHash = Hex(Derive(pin, salt, PinIter));
            if (PinHash.Length == 0) PinHash = "x";
        }

        public bool VerifyPin(string pin)
        {
            if (!HasPin) return false;
            byte[] salt = FromHex(PinSalt);
            if (salt == null) return false;
            byte[] want = FromHex(PinHash);
            byte[] got = Derive(pin ?? "", salt, PinIter);
            if (want == null || want.Length != got.Length) return false;
            int diff = 0;
            for (int i = 0; i < got.Length; i++) diff |= want[i] ^ got[i];
            return diff == 0;
        }

        static byte[] Derive(string pin, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(pin, salt, iterations)) return k.GetBytes(32);
        }

        static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static byte[] FromHex(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length % 2 != 0) return null;
            try
            {
                byte[] b = new byte[s.Length / 2];
                for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
                return b;
            }
            catch { return null; }
        }
    }

    public static class Store
    {
        public static string DataDir = "";
        public static string ConfigPath { get { return Path.Combine(DataDir, "config.json"); } }
        public static string SettingsPath { get { return Path.Combine(DataDir, "settings.json"); } }
        public static string StatePath { get { return Path.Combine(DataDir, "state.json"); } }

        public static bool ConfigExists { get { return File.Exists(ConfigPath); } }

        public static string ReadAll(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : ""; }
            catch { return ""; }
        }

        public static void WriteAtomic(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text ?? "", new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch { }
        }

        public static Config LoadConfig()
        {
            Config c = Config.Parse(ReadAll(ConfigPath));
            if (string.IsNullOrEmpty(c.DeviceId)) c.DeviceId = Guid.NewGuid().ToString("N");
            if (string.IsNullOrEmpty(c.DeviceName)) c.DeviceName = Environment.MachineName;
            return c;
        }

        public static void SaveConfig(Config c) { WriteAtomic(ConfigPath, c.ToJson()); }

        public static SettingsDoc LoadSettings()
        {
            return SettingsDoc.ParseOrDefault(ReadAll(SettingsPath));
        }

        public static void SaveSettings(SettingsDoc d) { WriteAtomic(SettingsPath, d.ToJson()); }

        public static RuntimeState LoadState()
        {
            return RuntimeState.Parse(ReadAll(StatePath));
        }

        public static void SaveState(RuntimeState s) { WriteAtomic(StatePath, s.ToJson()); }
    }
}
