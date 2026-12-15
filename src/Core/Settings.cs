using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JamaatHush.Core
{
    public class PrayerConfig
    {
        public string Key, Name;
        public bool Enabled;
        public int Offset;        // minutes added to waqto before rounding
        public int Step;          // round up to this many minutes (1 = no rounding)
        public int PlusMinus;     // minutes added after rounding (may be negative)
        public string FixedTime;  // "" or "HH:mm" (24-hour)
        public int SilenceBefore; // minutes before Jamaat to start silence
        public int SilenceAfter;  // minutes after Jamaat to end silence

        public PrayerConfig Clone()
        {
            PrayerConfig c = new PrayerConfig();
            c.Key = Key; c.Name = Name; c.Enabled = Enabled; c.Offset = Offset; c.Step = Step;
            c.PlusMinus = PlusMinus; c.FixedTime = FixedTime; c.SilenceBefore = SilenceBefore; c.SilenceAfter = SilenceAfter;
            return c;
        }
    }

    public class SettingsDoc
    {
        public string City;
        public double Lat, Lon;
        public string MethodKey;
        public double FajrAngle, IshaAngle;
        public bool Hanafi;
        public PrayerConfig[] Prayers;
        public string JumuahTime; // "" or "HH:mm" Friday Dhuhr

        public static readonly int[] StepChoices = new int[] { 1, 5, 10, 15, 20, 30, 60 };
        public static readonly string[] PrayerKeys = new string[] { "fajr", "dhuhr", "asr", "maghrib", "isha" };
        public static readonly string[] PrayerNames = new string[] { "Fajr", "Dhuhr", "Asr", "Maghrib", "Isha" };

        public static SettingsDoc Default()
        {
            SettingsDoc d = new SettingsDoc();
            Locations.City dhaka = Locations.Dhaka;
            d.City = dhaka.Name; d.Lat = dhaka.Lat; d.Lon = dhaka.Lon;
            d.MethodKey = PrayerMethods.Karachi;
            d.FajrAngle = 18; d.IshaAngle = 18;
            d.Hanafi = true;
            d.JumuahTime = "";
            d.Prayers = new PrayerConfig[5];
            for (int i = 0; i < 5; i++)
            {
                PrayerConfig p = new PrayerConfig();
                p.Key = PrayerKeys[i]; p.Name = PrayerNames[i];
                p.Enabled = p.Key != "fajr" && p.Key != "isha";
                p.Offset = p.Key == "maghrib" ? 5 : 10;
                p.Step = p.Key == "maghrib" ? 1 : 15;
                p.PlusMinus = 0;
                p.FixedTime = "";
                p.SilenceBefore = 5; p.SilenceAfter = 30;
                d.Prayers[i] = p;
            }
            return d;
        }

        public PrayerConfig Prayer(string key)
        {
            foreach (PrayerConfig p in Prayers)
                if (p.Key == key) return p;
            return null;
        }

        public SettingsDoc Clone()
        {
            SettingsDoc d = new SettingsDoc();
            d.City = City; d.Lat = Lat; d.Lon = Lon; d.MethodKey = MethodKey;
            d.FajrAngle = FajrAngle; d.IshaAngle = IshaAngle; d.Hanafi = Hanafi; d.JumuahTime = JumuahTime;
            d.Prayers = new PrayerConfig[Prayers.Length];
            for (int i = 0; i < Prayers.Length; i++) d.Prayers[i] = Prayers[i].Clone();
            return d;
        }

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder(700);
            sb.Append("{\"schema\":1,");
            sb.Append("\"city\":").Append(Json.Esc(City));
            sb.Append(",\"lat\":").Append(Json.N(Lat));
            sb.Append(",\"lon\":").Append(Json.N(Lon));
            sb.Append(",\"method\":").Append(Json.Esc(MethodKey));
            sb.Append(",\"fajrAngle\":").Append(Json.N(FajrAngle));
            sb.Append(",\"ishaAngle\":").Append(Json.N(IshaAngle));
            sb.Append(",\"asr\":").Append(Json.Esc(Hanafi ? "Hanafi" : "Shafi"));
            sb.Append(",\"jumuah\":").Append(Json.Esc(JumuahTime ?? ""));
            sb.Append(",\"prayers\":{");
            for (int i = 0; i < Prayers.Length; i++)
            {
                PrayerConfig p = Prayers[i];
                if (i > 0) sb.Append(',');
                sb.Append(Json.Esc(p.Key)).Append(":{");
                sb.Append("\"on\":").Append(p.Enabled ? "true" : "false");
                sb.Append(",\"offset\":").Append(p.Offset.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"step\":").Append(p.Step.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"plus\":").Append(p.PlusMinus.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"fixed\":").Append(Json.Esc(p.FixedTime ?? ""));
                sb.Append(",\"before\":").Append(p.SilenceBefore.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"after\":").Append(p.SilenceAfter.ToString(CultureInfo.InvariantCulture));
                sb.Append('}');
            }
            sb.Append("}}");
            return sb.ToString();
        }

        // Tolerant parser: missing or bad fields fall back to the defaults.
        public static SettingsDoc Parse(string json)
        {
            SettingsDoc d = Default();
            if (string.IsNullOrEmpty(json)) return d;
            Dictionary<string, object> root;
            try
            {
                root = Json.Parse(json) as Dictionary<string, object>;
            }
            catch { return d; }
            if (root == null) return d;

            string city = Json.Str(root, "city", d.City);
            if (city.Length > 0) d.City = city;
            Locations.City known = Locations.Find(d.City);
            if (known != null)
            {
                d.Lat = known.Lat; d.Lon = known.Lon;
            }
            if (root.ContainsKey("lat")) d.Lat = Json.Num(root, "lat", d.Lat);
            if (root.ContainsKey("lon")) d.Lon = Json.Num(root, "lon", d.Lon);

            string method = Json.Str(root, "method", d.MethodKey);
            d.MethodKey = PrayerMethods.IsKnown(method) ? PrayerMethods.Find(method).Key : PrayerMethods.Karachi;
            PrayerMethodOption opt = PrayerMethods.Find(d.MethodKey);
            d.FajrAngle = Json.Num(root, "fajrAngle", opt.FajrAngle);
            d.IshaAngle = Json.Num(root, "ishaAngle", opt.IshaAngle);
            string asr = Json.Str(root, "asr", "Hanafi");
            d.Hanafi = !string.Equals(asr, "Shafi", StringComparison.OrdinalIgnoreCase);
            d.JumuahTime = NormalizeTimeString(Json.Str(root, "jumuah", ""));

            Dictionary<string, object> prayers = Json.Obj(root, "prayers");
            if (prayers != null)
            {
                foreach (PrayerConfig p in d.Prayers)
                {
                    Dictionary<string, object> o = Json.Obj(prayers, p.Key);
                    if (o == null) continue;
                    p.Enabled = Json.Bool(o, "on", p.Enabled);
                    p.Offset = Json.Int(o, "offset", p.Offset);
                    p.Step = Json.Int(o, "step", p.Step);
                    p.PlusMinus = Json.Int(o, "plus", p.PlusMinus);
                    p.FixedTime = NormalizeTimeString(Json.Str(o, "fixed", p.FixedTime ?? ""));
                    p.SilenceBefore = Json.Int(o, "before", p.SilenceBefore);
                    p.SilenceAfter = Json.Int(o, "after", p.SilenceAfter);
                }
            }
            d.Normalize();
            return d;
        }

        public static SettingsDoc ParseOrDefault(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Trim().Length < 5) return Default();
            return Parse(json);
        }

        public void Normalize()
        {
            if (!PrayerMethods.IsKnown(MethodKey)) MethodKey = PrayerMethods.Karachi;
            if (double.IsNaN(FajrAngle) || double.IsInfinity(FajrAngle) || FajrAngle <= 0 || FajrAngle > 30) FajrAngle = 18;
            if (double.IsNaN(IshaAngle) || double.IsInfinity(IshaAngle) || IshaAngle <= 0 || IshaAngle > 30) IshaAngle = 18;
            if (double.IsNaN(Lat) || Lat < -90 || Lat > 90) { Locations.City c0 = Locations.Find(City) ?? Locations.Dhaka; Lat = c0.Lat; }
            if (double.IsNaN(Lon) || Lon < -180 || Lon > 180) { Locations.City c1 = Locations.Find(City) ?? Locations.Dhaka; Lon = c1.Lon; }
            JumuahTime = NormalizeTimeString(JumuahTime);
            foreach (PrayerConfig p in Prayers)
            {
                if (p.Offset < 0) p.Offset = 0; if (p.Offset > 120) p.Offset = 120;
                if (Array.IndexOf(StepChoices, p.Step) < 0)
                {
                    int best = 15;
                    foreach (int s in StepChoices) if (s <= p.Step) best = s;
                    p.Step = best;
                }
                if (p.PlusMinus < -60) p.PlusMinus = -60; if (p.PlusMinus > 60) p.PlusMinus = 60;
                if (p.SilenceBefore < 0) p.SilenceBefore = 0; if (p.SilenceBefore > 120) p.SilenceBefore = 120;
                if (p.SilenceAfter < 0) p.SilenceAfter = 0; if (p.SilenceAfter > 180) p.SilenceAfter = 180;
                p.FixedTime = NormalizeTimeString(p.FixedTime);
            }
        }

        public static bool TryParseTime(string s, out int minutesOfDay)
        {
            minutesOfDay = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            string[] parts = s.Split(':');
            if (parts.Length != 2) return false;
            int h, m;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out h)) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out m)) return false;
            if (h < 0 || h > 23 || m < 0 || m > 59) return false;
            minutesOfDay = h * 60 + m;
            return true;
        }

        public static string FormatHm(int minutesOfDay)
        {
            minutesOfDay = ((minutesOfDay % 1440) + 1440) % 1440;
            return (minutesOfDay / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutesOfDay % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // Returns "" for empty/invalid, otherwise "HH:mm"
        public static string NormalizeTimeString(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int m;
            if (!TryParseTime(s, out m)) return "";
            return FormatHm(m);
        }

        public static string FormatTime12(DateTime t)
        {
            int h = t.Hour % 12; if (h == 0) h = 12;
            return h.ToString(CultureInfo.InvariantCulture) + ":" + t.Minute.ToString("00", CultureInfo.InvariantCulture) + (t.Hour < 12 ? " AM" : " PM");
        }

        public static string FormatTime12(string hhmm24)
        {
            int m;
            if (!TryParseTime(hhmm24, out m)) return "";
            return FormatTime12(new DateTime(2000, 1, 1, m / 60, m % 60, 0));
        }

        public static string FormatCountdown(TimeSpan left)
        {
            if (left.TotalSeconds < 0) left = TimeSpan.Zero;
            int total = (int)Math.Ceiling(left.TotalSeconds);
            int h = total / 3600, m = (total % 3600) / 60, s = total % 60;
            return h.ToString("00") + ":" + m.ToString("00") + ":" + s.ToString("00");
        }
    }
}
