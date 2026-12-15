using System;
using JamaatHush.Core;
using Xunit;

namespace JamaatHush.Tests
{
    public class JamaatRuleTests
    {
        static DateTime At(int h, int m, int day = 15) { return new DateTime(2026, 12, day, h, m, 0); }

        [Fact]
        public void Rounding_examples_from_the_plan()
        {
            // 3:40 + 10 = 3:50 -> round up to 15 min -> 4:00
            Assert.Equal(At(16, 0), JamaatRules.Auto(At(15, 40), 10, 15, 0));
            // 3:55 + 10 = 4:05 -> round up to 15 min -> 4:15
            Assert.Equal(At(16, 15), JamaatRules.Auto(At(15, 55), 10, 15, 0));
        }

        [Fact]
        public void Exact_slot_is_not_pushed_to_next_slot()
        {
            Assert.Equal(At(16, 0), JamaatRules.Auto(At(15, 50), 10, 15, 0));
            Assert.Equal(At(15, 45), JamaatRules.Auto(At(15, 35), 10, 15, 0));
        }

        [Fact]
        public void Maghrib_default_offset_5_step_1_means_no_rounding()
        {
            SettingsDoc d = SettingsDoc.Default();
            PrayerConfig maghrib = d.Prayer("maghrib");
            Assert.Equal(5, maghrib.Offset);
            Assert.Equal(1, maghrib.Step);
            Assert.Equal(At(18, 23), JamaatRules.Auto(At(18, 18), maghrib.Offset, maghrib.Step, maghrib.PlusMinus));
        }

        [Fact]
        public void Defaults_match_the_approved_table()
        {
            SettingsDoc d = SettingsDoc.Default();
            Assert.Equal("Dhaka", d.City);
            Assert.Equal("Karachi", d.MethodKey);
            Assert.True(d.Hanafi);
            foreach (string k in new[] { "fajr", "dhuhr", "asr", "isha" })
            {
                PrayerConfig p = d.Prayer(k);
                Assert.Equal(10, p.Offset); Assert.Equal(15, p.Step);
                Assert.Equal(5, p.SilenceBefore); Assert.Equal(30, p.SilenceAfter);
            }
            Assert.False(d.Prayer("fajr").Enabled);
            Assert.False(d.Prayer("isha").Enabled);
            Assert.True(d.Prayer("dhuhr").Enabled);
            Assert.True(d.Prayer("asr").Enabled);
            Assert.True(d.Prayer("maghrib").Enabled);
            Assert.Equal("", d.JumuahTime);
        }

        [Fact]
        public void Plus_minus_applies_to_auto_result_not_to_waqto()
        {
            // 3:40 -> auto 4:00, +5 -> 4:05, -5 -> 3:55
            Assert.Equal(At(16, 5), JamaatRules.Auto(At(15, 40), 10, 15, 5));
            Assert.Equal(At(15, 55), JamaatRules.Auto(At(15, 40), 10, 15, -5));
        }

        [Fact]
        public void Fixed_time_beats_plus_minus_and_rounding()
        {
            PrayerConfig p = new PrayerConfig();
            p.Key = "asr"; p.Name = "Asr"; p.Offset = 10; p.Step = 15; p.PlusMinus = 7; p.FixedTime = "17:20";
            Assert.Equal(At(17, 20), JamaatRules.JamaatFor(p, At(15, 40), false, ""));
            Assert.Equal("fixed", JamaatRules.SourceFor(p, false, ""));
        }

        [Fact]
        public void Invalid_fixed_time_falls_back_to_auto()
        {
            PrayerConfig p = new PrayerConfig();
            p.Key = "asr"; p.Name = "Asr"; p.Offset = 10; p.Step = 15; p.FixedTime = "25:99";
            Assert.Equal(At(16, 0), JamaatRules.JamaatFor(p, At(15, 40), false, ""));
            Assert.Equal("auto", JamaatRules.SourceFor(p, false, ""));
        }

        [Fact]
        public void Jumuah_time_replaces_dhuhr_on_friday_only()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.JumuahTime = "13:30";
            PrayerConfig dhuhr = d.Prayer("dhuhr");
            // Friday 2026-12-18
            DateTime friday = new DateTime(2026, 12, 18);
            Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);
            Assert.Equal(friday.AddHours(13).AddMinutes(30), JamaatRules.JamaatFor(dhuhr, friday.AddHours(12).AddMinutes(5), true, d.JumuahTime));
            Assert.Equal("jumuah", JamaatRules.SourceFor(dhuhr, true, d.JumuahTime));
            // Thursday uses the auto rule (12:05 + 10 = 12:15)
            Assert.Equal(friday.AddDays(-1).AddHours(12).AddMinutes(15), JamaatRules.JamaatFor(dhuhr, friday.AddDays(-1).AddHours(12).AddMinutes(5), false, d.JumuahTime));
            // Other prayers ignore Jumu'ah
            Assert.Equal("auto", JamaatRules.SourceFor(d.Prayer("asr"), true, d.JumuahTime));
        }

        [Fact]
        public void Empty_jumuah_falls_back_and_friday_fixed_dhuhr_still_applies()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.Prayer("dhuhr").FixedTime = "13:15";
            DateTime friday = new DateTime(2026, 12, 18);
            Assert.Equal(friday.AddHours(13).AddMinutes(15), JamaatRules.JamaatFor(d.Prayer("dhuhr"), friday.AddHours(12), true, ""));
            Assert.Equal("fixed", JamaatRules.SourceFor(d.Prayer("dhuhr"), true, ""));
        }

        [Fact]
        public void Rounding_can_cross_midnight()
        {
            DateTime j = JamaatRules.Auto(new DateTime(2026, 12, 15, 23, 55, 0), 10, 15, 0);
            Assert.Equal(new DateTime(2026, 12, 16, 0, 15, 0), j);
        }
    }

    public class SilenceScheduleTests
    {
        static readonly DateTime Day = new DateTime(2026, 12, 15); // Tuesday

        static SettingsDoc DocWithFixedAsr(string asrTime)
        {
            SettingsDoc d = SettingsDoc.Default();
            d.City = "Dhaka";
            d.Prayer("asr").FixedTime = asrTime;
            d.Prayer("fajr").Enabled = false;
            d.Prayer("isha").Enabled = false;
            return d;
        }

        [Fact]
        public void Window_is_5_minutes_before_to_30_minutes_after_jamaat()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            RuntimeState st = new RuntimeState();
            DayPlan plan = SilenceEngine.PlanFor(d, Day);
            PrayerSlot asr = plan.Slot("asr");
            Assert.Equal(Day.AddHours(16), asr.Jamaat);
            Assert.Equal(Day.AddHours(15).AddMinutes(55), asr.WindowStart);
            Assert.Equal(Day.AddHours(16).AddMinutes(30), asr.WindowEnd);

            // Fake-clock check from the plan: 3:54 not yet, 3:55 muted, 4:29:59 muted, 4:30 back to normal
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(15).AddMinutes(54)));
            ActiveWindow a = SilenceEngine.ActiveAt(d, st, Day.AddHours(15).AddMinutes(55));
            Assert.NotNull(a);
            Assert.Equal("asr", a.Slot.Key);
            Assert.NotNull(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(29).AddSeconds(59)));
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(30)));
        }

        [Fact]
        public void Disabled_prayers_never_mute()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            d.Prayer("asr").Enabled = false;
            RuntimeState st = new RuntimeState();
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16)));
            // the disabled Asr is not offered as the next silence; Dhuhr is the next enabled one
            NextWindow n = SilenceEngine.NextAfter(d, st, Day.AddHours(9));
            Assert.Equal("dhuhr", n.Slot.Key);
        }

        [Fact]
        public void Window_crossing_midnight_is_found_after_midnight()
        {
            // Isha fixed at 23:50 -> window 23:45 to 00:20 next day
            SettingsDoc d = SettingsDoc.Default();
            d.Prayer("isha").Enabled = true;
            d.Prayer("isha").FixedTime = "23:50";
            d.Prayer("isha").SilenceAfter = 30;
            RuntimeState st = new RuntimeState();
            DayPlan plan = SilenceEngine.PlanFor(d, Day);
            PrayerSlot isha = plan.Slot("isha");
            Assert.Equal(Day.AddDays(1).AddMinutes(20), isha.WindowEnd);
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddMinutes(23 * 60 + 44)));
            ActiveWindow a = SilenceEngine.ActiveAt(d, st, Day.AddMinutes(23 * 60 + 50));
            Assert.NotNull(a); Assert.Equal("isha", a.Slot.Key);
            ActiveWindow after = SilenceEngine.ActiveAt(d, st, Day.AddDays(1).AddMinutes(10));
            Assert.NotNull(after); Assert.Equal("isha", after.Slot.Key);
            Assert.Equal(Day.AddDays(1).AddMinutes(20), after.End);
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddDays(1).AddMinutes(20)));
        }

        [Fact]
        public void Fajr_window_starting_before_midnight_works()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.Prayer("fajr").Enabled = true;
            d.Prayer("fajr").FixedTime = "00:02";
            d.Prayer("fajr").SilenceBefore = 5;
            RuntimeState st = new RuntimeState();
            // Window starts 23:57 the day before and ends 00:32
            ActiveWindow a = SilenceEngine.ActiveAt(d, st, Day.AddMinutes(23 * 60 + 59));
            Assert.NotNull(a);
            Assert.Equal("fajr", a.Slot.Key);
            Assert.Equal(Day.AddDays(1).AddMinutes(32), a.End);
        }

        [Fact]
        public void Next_jamaat_shows_next_enabled_prayer_even_disabled_ones_are_ignored()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            d.Prayer("maghrib").FixedTime = "18:10";
            RuntimeState st = new RuntimeState();
            NextWindow nd = SilenceEngine.NextAfter(d, st, Day.AddHours(10));
            Assert.Equal("dhuhr", nd.Slot.Key);
            // After Dhuhr's window ends, next is Asr
            NextWindow n = SilenceEngine.NextAfter(d, st, Day.AddHours(13));
            Assert.Equal("asr", n.Slot.Key);
            Assert.Equal(Day.AddHours(16), n.At);
            // After Asr's window ends, next is Maghrib
            NextWindow n2 = SilenceEngine.NextAfter(d, st, Day.AddHours(16).AddMinutes(31));
            Assert.Equal("maghrib", n2.Slot.Key);
            // Next morning before Fajr: Fajr is disabled, so tomorrow's Dhuhr
            NextWindow n3 = SilenceEngine.NextAfter(d, st, Day.AddHours(23));
            Assert.Equal("dhuhr", n3.Slot.Key);
            Assert.Equal(Day.AddDays(1), n3.At.Date);
        }

        [Fact]
        public void Skip_today_skips_only_that_day_then_resumes_tomorrow()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            RuntimeState st = new RuntimeState();
            DayPlan plan = SilenceEngine.PlanFor(d, Day);
            PrayerSlot asr = plan.Slot("asr");
            st.SetSkipped(asr, true);
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16)));
            NextWindow n = SilenceEngine.NextAfter(d, st, Day.AddHours(16).AddMinutes(5));
            Assert.Equal("maghrib", n.Slot.Key);
            // Tomorrow works normally
            Assert.NotNull(SilenceEngine.ActiveAt(d, st, Day.AddDays(1).AddHours(16)));

            // Persisted state keeps the skip
            RuntimeState back = RuntimeState.Parse(st.ToJson());
            Assert.Null(SilenceEngine.ActiveAt(d, back, Day.AddHours(16)));
            Assert.NotNull(SilenceEngine.ActiveAt(d, back, Day.AddDays(1).AddHours(16)));

            st.SetSkipped(asr, false);
            Assert.NotNull(SilenceEngine.ActiveAt(d, st, Day.AddHours(16)));
        }

        [Fact]
        public void Pause_after_enable_sound_ends_with_this_window_and_next_prayer_works()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            RuntimeState st = new RuntimeState();
            ActiveWindow a = SilenceEngine.ActiveAt(d, st, Day.AddHours(16));
            Assert.NotNull(a);
            st.PausedWindowId = a.Slot.WindowId;
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(5)));
            // next shown becomes Maghrib
            NextWindow n = SilenceEngine.NextAfter(d, st, Day.AddHours(16).AddMinutes(5));
            Assert.Equal("maghrib", n.Slot.Key);
            // tomorrow Asr is muted again
            Assert.NotNull(SilenceEngine.ActiveAt(d, st, Day.AddDays(1).AddHours(16)));
            // persisted
            RuntimeState back = RuntimeState.Parse(st.ToJson());
            Assert.Null(SilenceEngine.ActiveAt(d, back, Day.AddHours(16).AddMinutes(5)));
        }

        [Fact]
        public void Extend_10_minutes_extends_only_the_current_window()
        {
            SettingsDoc d = DocWithFixedAsr("16:00");
            RuntimeState st = new RuntimeState();
            ActiveWindow a = SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(20));
            st.ExtendedWindowId = a.Slot.WindowId;
            st.ExtendedMinutes = 10;
            ActiveWindow ext = SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(35));
            Assert.NotNull(ext);
            Assert.Equal(Day.AddHours(16).AddMinutes(40), ext.End);
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(40)));
            // tomorrow not extended
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddDays(1).AddHours(16).AddMinutes(35)));
            // second extend adds up
            st.ExtendedMinutes += 10;
            Assert.NotNull(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(49)));
            Assert.Null(SilenceEngine.ActiveAt(d, st, Day.AddHours(16).AddMinutes(50)));
            RuntimeState back = RuntimeState.Parse(st.ToJson());
            Assert.Equal(20, back.ExtendedMinutes);
            Assert.NotNull(SilenceEngine.ActiveAt(d, back, Day.AddHours(16).AddMinutes(49)));
        }

        [Fact]
        public void Changed_waqto_changes_jamaat_and_reports_a_label()
        {
            SettingsDoc before = SettingsDoc.Default();
            before.Prayer("asr").FixedTime = "16:00";
            SettingsDoc after = SettingsDoc.Default();
            after.Prayer("asr").FixedTime = "16:15";
            Assert.Equal("4:15 PM Asr", SilenceEngine.ChangedLabel(before, after, Day));
            // a changed rule (offset) that moves today's jamaat also shows up
            SettingsDoc a1 = SettingsDoc.Default();
            SettingsDoc a2 = SettingsDoc.Default();
            a2.Prayer("asr").PlusMinus = 15;
            string label = SilenceEngine.ChangedLabel(a1, a2, Day);
            Assert.EndsWith(" Asr", label);
            Assert.Contains("PM", label);
        }

        [Fact]
        public void Changing_city_changes_calculated_times()
        {
            SettingsDoc dhaka = SettingsDoc.Default();
            SettingsDoc sylhet = SettingsDoc.Default();
            Locations.City s = Locations.Find("Sylhet");
            sylhet.City = s.Name; sylhet.Lat = s.Lat; sylhet.Lon = s.Lon;
            DayPlan a = SilenceEngine.PlanFor(dhaka, Day);
            DayPlan b = SilenceEngine.PlanFor(sylhet, Day);
            // Sylhet is ~1.7 degrees east of Dhaka: solar noon is about 7 minutes earlier
            int diff = (int)(a.Slot("dhuhr").Waqto - b.Slot("dhuhr").Waqto).TotalMinutes;
            Assert.InRange(diff, 4, 12);
            Assert.NotEqual(a.Slot("dhuhr").Jamaat, b.Slot("dhuhr").Jamaat);
        }

        [Fact]
        public void Friday_plan_uses_jumuah_time_for_dhuhr()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.JumuahTime = "13:30";
            DateTime friday = new DateTime(2026, 12, 18);
            DayPlan plan = SilenceEngine.PlanFor(d, friday);
            Assert.True(plan.IsFriday);
            Assert.Equal(friday.AddHours(13).AddMinutes(30), plan.Slot("dhuhr").Jamaat);
            Assert.Equal("jumuah", plan.Slot("dhuhr").Source);
            ActiveWindow a = SilenceEngine.ActiveAt(d, new RuntimeState(), friday.AddHours(13).AddMinutes(30));
            Assert.NotNull(a); Assert.Equal("dhuhr", a.Slot.Key);
        }

        [Fact]
        public void Formatting_helpers()
        {
            Assert.Equal("4:00 PM", SettingsDoc.FormatTime12(new DateTime(2026, 1, 1, 16, 0, 0)));
            Assert.Equal("12:05 AM", SettingsDoc.FormatTime12(new DateTime(2026, 1, 1, 0, 5, 0)));
            Assert.Equal("12:30 PM", SettingsDoc.FormatTime12(new DateTime(2026, 1, 1, 12, 30, 0)));
            Assert.Equal("4:00 PM", SettingsDoc.FormatTime12("16:00"));
            Assert.Equal("00:23:10", SettingsDoc.FormatCountdown(new TimeSpan(0, 23, 10)));
            Assert.Equal("01:02:03", SettingsDoc.FormatCountdown(new TimeSpan(1, 2, 3)));
            Assert.Equal("00:00:00", SettingsDoc.FormatCountdown(TimeSpan.FromSeconds(-5)));
            Assert.Equal("16:00", SettingsDoc.NormalizeTimeString("16:00"));
            Assert.Equal("05:05", SettingsDoc.NormalizeTimeString("5:5"));
            Assert.Equal("", SettingsDoc.NormalizeTimeString("25:00"));
        }
    }
}
