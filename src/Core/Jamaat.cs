using System;
using System.Collections.Generic;
using System.Text;

namespace JamaatHush.Core
{
    // The Jamaat rule approved in the plan:
    //   jamaat = ceil((waqto + offset) / step) * step, in minutes from midnight
    // Override layers, strongest first:
    //   1. Fixed time for the prayer (and the Friday Jumu'ah time for Dhuhr on Fridays)
    //   2. Plus/minus minutes on the auto result
    //   3. Pure auto
    public static class JamaatRules
    {
        public static DateTime Auto(DateTime waqto, int offset, int step, int plusMinus)
        {
            if (step < 1) step = 1;
            if (offset < 0) offset = 0;
            int minutes = waqto.Hour * 60 + waqto.Minute + offset;
            int rounded = ((minutes + step - 1) / step) * step;
            return waqto.Date.AddMinutes(rounded + plusMinus);
        }

        public static DateTime JamaatFor(PrayerConfig p, DateTime waqto, bool isFriday, string jumuahTime)
        {
            int fixedMinutes;
            if (p.Key == "dhuhr" && isFriday && SettingsDoc.TryParseTime(jumuahTime, out fixedMinutes))
                return waqto.Date.AddMinutes(fixedMinutes);
            if (SettingsDoc.TryParseTime(p.FixedTime, out fixedMinutes))
                return waqto.Date.AddMinutes(fixedMinutes);
            return Auto(waqto, p.Offset, p.Step, p.PlusMinus);
        }

        // Describes which layer decided this time: "jumuah", "fixed" or "auto".
        public static string SourceFor(PrayerConfig p, bool isFriday, string jumuahTime)
        {
            int fixedMinutes;
            if (p.Key == "dhuhr" && isFriday && SettingsDoc.TryParseTime(jumuahTime, out fixedMinutes)) return "jumuah";
            if (SettingsDoc.TryParseTime(p.FixedTime, out fixedMinutes)) return "fixed";
            return "auto";
        }

        public static string RuleText(PrayerConfig p)
        {
            if (SettingsDoc.NormalizeTimeString(p.FixedTime).Length > 0)
                return "Fixed " + SettingsDoc.FormatTime12(p.FixedTime);
            string t = p.Step <= 1
                ? "Waqt + " + p.Offset + " min"
                : "ceil((Waqt + " + p.Offset + ") / " + p.Step + ") x " + p.Step;
            if (p.PlusMinus > 0) t += " + " + p.PlusMinus;
            else if (p.PlusMinus < 0) t += " - " + (-p.PlusMinus);
            return t;
        }
    }

    public class PrayerSlot
    {
        public string Key, Name;
        public DateTime Waqto, Jamaat, WindowStart, WindowEnd;
        public bool Enabled;
        public string Source;   // auto, fixed, jumuah
        public string WindowId; // key|yyyy-MM-dd (day of the Jamaat)
    }

    public class DayPlan
    {
        public DateTime Date; // local date (midnight, Kind Unspecified)
        public PrayerDay Times;
        public PrayerSlot[] Slots;
        public bool IsFriday;

        public PrayerSlot Slot(string key)
        {
            foreach (PrayerSlot s in Slots) if (s.Key == key) return s;
            return null;
        }
    }

    // Per-day operator choices. Persisted so a restart keeps them.
    public class RuntimeState
    {
        public Dictionary<string, string> Skipped = new Dictionary<string, string>(); // prayer key -> yyyy-MM-dd
        public string PausedWindowId = "";   // window where "Enable sound" was pressed
        public string ExtendedWindowId = ""; // window extended with "Extend 10 min"
        public int ExtendedMinutes = 0;

        public bool IsSkipped(PrayerSlot slot)
        {
            string date;
            if (!Skipped.TryGetValue(slot.Key, out date)) return false;
            return date == slot.Jamaat.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        public void SetSkipped(PrayerSlot slot, bool skip)
        {
            if (skip) Skipped[slot.Key] = slot.Jamaat.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            else Skipped.Remove(slot.Key);
        }

        public int ExtraFor(PrayerSlot slot)
        {
            return ExtendedWindowId == slot.WindowId ? ExtendedMinutes : 0;
        }

        public DateTime EffectiveEnd(PrayerSlot slot)
        {
            return slot.WindowEnd.AddMinutes(ExtraFor(slot));
        }

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"skipped\":{");
            bool first = true;
            foreach (KeyValuePair<string, string> kv in Skipped)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(Json.Esc(kv.Key)).Append(':').Append(Json.Esc(kv.Value));
            }
            sb.Append("},\"paused\":").Append(Json.Esc(PausedWindowId ?? ""));
            sb.Append(",\"extendId\":").Append(Json.Esc(ExtendedWindowId ?? ""));
            sb.Append(",\"extendMin\":").Append(ExtendedMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.Append('}');
            return sb.ToString();
        }

        public static RuntimeState Parse(string json)
        {
            RuntimeState st = new RuntimeState();
            if (string.IsNullOrEmpty(json)) return st;
            Dictionary<string, object> root;
            try { root = Json.Parse(json) as Dictionary<string, object>; } catch { return st; }
            if (root == null) return st;
            Dictionary<string, object> sk = Json.Obj(root, "skipped");
            if (sk != null)
                foreach (KeyValuePair<string, object> kv in sk)
                    if (kv.Value is string) st.Skipped[kv.Key] = (string)kv.Value;
            st.PausedWindowId = Json.Str(root, "paused", "");
            st.ExtendedWindowId = Json.Str(root, "extendId", "");
            st.ExtendedMinutes = Math.Max(0, Math.Min(240, Json.Int(root, "extendMin", 0)));
            if (st.ExtendedMinutes == 0) st.ExtendedWindowId = "";
            return st;
        }
    }

    public class ActiveWindow
    {
        public PrayerSlot Slot;
        public DateTime End;           // effective end (with extension)
        public int ExtraMinutes;
        public DateTime Start { get { return Slot.WindowStart; } }
    }

    public class NextWindow
    {
        public PrayerSlot Slot;
        public DateTime At; // the Jamaat time of the next enabled window
    }

    public static class SilenceEngine
    {
        public static DayPlan PlanFor(SettingsDoc doc, DateTime date)
        {
            DateTime day = date.Date;
            DayPlan plan = new DayPlan();
            plan.Date = day;
            plan.IsFriday = day.DayOfWeek == DayOfWeek.Friday;
            PrayerParams pp = PrayerParams.FromSettings(doc);
            plan.Times = PrayerCalc.Calculate(doc.Lat, doc.Lon, day, pp);
            plan.Slots = new PrayerSlot[doc.Prayers.Length];
            for (int i = 0; i < doc.Prayers.Length; i++)
            {
                PrayerConfig p = doc.Prayers[i];
                PrayerSlot s = new PrayerSlot();
                s.Key = p.Key; s.Name = p.Name;
                s.Enabled = p.Enabled;
                s.Waqto = plan.Times.Waqto(p.Key);
                s.Jamaat = JamaatRules.JamaatFor(p, s.Waqto, plan.IsFriday, doc.JumuahTime);
                s.Source = JamaatRules.SourceFor(p, plan.IsFriday, doc.JumuahTime);
                s.WindowStart = s.Jamaat.AddMinutes(-p.SilenceBefore);
                s.WindowEnd = s.Jamaat.AddMinutes(p.SilenceAfter);
                s.WindowId = p.Key + "|" + s.Jamaat.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                plan.Slots[i] = s;
            }
            return plan;
        }

        // The silence window that covers 'now', or null. Checks yesterday/today/tomorrow so
        // windows crossing midnight (Isha late, Fajr early) work.
        public static ActiveWindow ActiveAt(SettingsDoc doc, RuntimeState st, DateTime now)
        {
            for (int off = -1; off <= 1; off++)
            {
                DayPlan plan = PlanFor(doc, now.Date.AddDays(off));
                foreach (PrayerSlot s in plan.Slots)
                {
                    if (!s.Enabled) continue;
                    if (st.IsSkipped(s)) continue;
                    if (st.PausedWindowId == s.WindowId) continue;
                    DateTime end = st.EffectiveEnd(s);
                    if (now >= s.WindowStart && now < end)
                    {
                        ActiveWindow a = new ActiveWindow();
                        a.Slot = s; a.End = end; a.ExtraMinutes = st.ExtraFor(s);
                        return a;
                    }
                }
            }
            return null;
        }

        // Next enabled, not-skipped, not-paused window whose silence has not ended yet.
        public static NextWindow NextAfter(SettingsDoc doc, RuntimeState st, DateTime now)
        {
            NextWindow best = null;
            for (int off = -1; off <= 2; off++)
            {
                DayPlan plan = PlanFor(doc, now.Date.AddDays(off));
                foreach (PrayerSlot s in plan.Slots)
                {
                    if (!s.Enabled) continue;
                    if (st.IsSkipped(s)) continue;
                    DateTime end = st.EffectiveEnd(s);
                    if (st.PausedWindowId == s.WindowId && now < end) continue;
                    if (end <= now) continue;
                    if (best == null || s.Jamaat < best.At)
                    {
                        NextWindow n = new NextWindow();
                        n.Slot = s; n.At = s.Jamaat;
                        best = n;
                    }
                }
            }
            return best;
        }

        public static bool ShouldMute(SettingsDoc doc, RuntimeState st, DateTime now)
        {
            return ActiveAt(doc, st, now) != null;
        }

        // A short label for the first enabled prayer whose Jamaat time changed, e.g. "4:00 PM Asar".
        public static string ChangedLabel(SettingsDoc before, SettingsDoc after, DateTime today)
        {
            for (int day = 0; day <= 1; day++)
            {
                DateTime d = today.Date.AddDays(day);
                DayPlan a = PlanFor(before, d);
                DayPlan b = PlanFor(after, d);
                foreach (PrayerSlot s in b.Slots)
                {
                    PrayerSlot old = a.Slot(s.Key);
                    if (!s.Enabled && !old.Enabled) continue;
                    if (s.Jamaat != old.Jamaat)
                        return SettingsDoc.FormatTime12(s.Jamaat) + " " + s.Name;
                }
            }
            return "";
        }
    }
}
