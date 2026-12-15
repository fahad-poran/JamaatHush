using System;
using JamaatHush.Core;
using Xunit;

namespace JamaatHush.Tests
{
    public class SettingsTests
    {
        [Fact]
        public void Default_round_trips_through_json()
        {
            SettingsDoc d = SettingsDoc.Default();
            string json = d.ToJson();
            SettingsDoc back = SettingsDoc.Parse(json);
            Assert.Equal(json, back.ToJson());
        }

        [Fact]
        public void Edited_values_round_trip()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.City = "Sylhet"; d.Lat = 24.8949; d.Lon = 91.8687;
            d.MethodKey = "MuslimWorldLeague"; d.Hanafi = false;
            d.JumuahTime = "13:30";
            d.Prayer("fajr").Enabled = true;
            d.Prayer("asr").FixedTime = "16:15";
            d.Prayer("asr").PlusMinus = -5;
            d.Prayer("maghrib").SilenceAfter = 40;
            string json = d.ToJson();
            SettingsDoc back = SettingsDoc.Parse(json);
            Assert.Equal(json, back.ToJson());
            Assert.Equal("Sylhet", back.City);
            Assert.Equal("MuslimWorldLeague", back.MethodKey);
            Assert.False(back.Hanafi);
            Assert.Equal("13:30", back.JumuahTime);
            Assert.True(back.Prayer("fajr").Enabled);
            Assert.Equal("16:15", back.Prayer("asr").FixedTime);
            Assert.Equal(-5, back.Prayer("asr").PlusMinus);
            Assert.Equal(40, back.Prayer("maghrib").SilenceAfter);
        }

        [Fact]
        public void Empty_or_broken_json_falls_back_to_defaults()
        {
            Assert.Equal(SettingsDoc.Default().ToJson(), SettingsDoc.ParseOrDefault("").ToJson());
            Assert.Equal(SettingsDoc.Default().ToJson(), SettingsDoc.ParseOrDefault("{}").ToJson());
            Assert.Equal(SettingsDoc.Default().ToJson(), SettingsDoc.ParseOrDefault("not json").ToJson());
            // partial document keeps defaults for missing fields
            SettingsDoc p = SettingsDoc.Parse("{\"city\":\"Khulna\",\"prayers\":{\"asr\":{\"offset\":20}}}");
            Assert.Equal("Khulna", p.City);
            Assert.Equal(22.8456, p.Lat, 3);
            Assert.Equal(20, p.Prayer("asr").Offset);
            Assert.Equal(15, p.Prayer("asr").Step);
            Assert.Equal(10, p.Prayer("dhuhr").Offset);
            Assert.Equal("Karachi", p.MethodKey);
        }

        [Fact]
        public void Out_of_range_values_are_clamped()
        {
            SettingsDoc d = SettingsDoc.Parse("{\"method\":\"Nope\",\"jumuah\":\"99:99\",\"prayers\":{\"asr\":{\"offset\":999,\"step\":7,\"plus\":-400,\"before\":-2,\"after\":500,\"fixed\":\"bad\"}}}");
            Assert.Equal("Karachi", d.MethodKey);
            Assert.Equal("", d.JumuahTime);
            PrayerConfig asr = d.Prayer("asr");
            Assert.Equal(120, asr.Offset);
            Assert.Equal(5, asr.Step); // largest allowed step <= 7
            Assert.Equal(-60, asr.PlusMinus);
            Assert.Equal(0, asr.SilenceBefore);
            Assert.Equal(180, asr.SilenceAfter);
            Assert.Equal("", asr.FixedTime);
        }

        [Fact]
        public void City_list_has_64_districts_and_dhaka()
        {
            Assert.Equal(64, Locations.All.Length);
            Assert.Equal(23.8103, Locations.Dhaka.Lat, 3);
            Assert.NotNull(Locations.Find("Cox's Bazar"));
            Assert.NotNull(Locations.Find("Chattogram"));
        }

        [Fact]
        public void Method_list_matches_salat_desk_choices()
        {
            Assert.Equal(9, PrayerMethods.All.Length);
            Assert.Equal("Karachi", PrayerMethods.Find("karachi").Key);
            Assert.Equal(18, PrayerMethods.Find("Karachi").FajrAngle);
            Assert.Equal(18, PrayerMethods.Find("Karachi").IshaAngle);
            Assert.True(PrayerMethods.IsKnown("MoonsightingCommittee"));
            Assert.False(PrayerMethods.IsKnown("Bogus"));
        }

        [Fact]
        public void Custom_method_uses_custom_angles()
        {
            SettingsDoc d = SettingsDoc.Default();
            d.MethodKey = "Custom"; d.FajrAngle = 16.5; d.IshaAngle = 14;
            PrayerParams p = PrayerParams.FromSettings(d);
            Assert.Equal(16.5, p.FajrAngle);
            Assert.Equal(14, p.IshaAngle);
            // A larger Fajr angle means the sun is lower: Fajr is earlier
            SettingsDoc d2 = SettingsDoc.Default();
            d2.MethodKey = "Custom"; d2.FajrAngle = 19; d2.IshaAngle = 14;
            DateTime date = new DateTime(2026, 6, 1);
            PrayerDay a = PrayerCalc.Calculate(d.Lat, d.Lon, date, PrayerParams.FromSettings(d));
            PrayerDay b = PrayerCalc.Calculate(d2.Lat, d2.Lon, date, PrayerParams.FromSettings(d2));
            Assert.True(b.Fajr < a.Fajr);
        }

        [Fact]
        public void Runtime_state_round_trips()
        {
            RuntimeState st = new RuntimeState();
            st.Skipped["asr"] = "2026-12-15";
            st.PausedWindowId = "dhuhr|2026-12-15";
            st.ExtendedWindowId = "maghrib|2026-12-15";
            st.ExtendedMinutes = 20;
            string json = st.ToJson();
            RuntimeState back = RuntimeState.Parse(json);
            Assert.Equal("2026-12-15", back.Skipped["asr"]);
            Assert.Equal("dhuhr|2026-12-15", back.PausedWindowId);
            Assert.Equal("maghrib|2026-12-15", back.ExtendedWindowId);
            Assert.Equal(20, back.ExtendedMinutes);
            RuntimeState empty = RuntimeState.Parse("junk");
            Assert.Empty(empty.Skipped);
            Assert.Equal("", empty.PausedWindowId);
        }
    }
}
