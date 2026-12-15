using System;
using Batoulapps.Adhan;
using Batoulapps.Adhan.Internal;
using JamaatHush.Core;
using Xunit;

namespace JamaatHush.Tests
{
    public class PrayerCalculatorTests
    {
        static PrayerTimes AdhanTimes(double lat, double lon, DateTime date, string methodKey, bool hanafi)
        {
            CalculationMethod m;
            switch (methodKey)
            {
                case "Karachi": m = CalculationMethod.KARACHI; break;
                case "MuslimWorldLeague": m = CalculationMethod.MUSLIM_WORLD_LEAGUE; break;
                case "NorthAmerica": m = CalculationMethod.NORTH_AMERICA; break;
                case "Egyptian": m = CalculationMethod.EGYPTIAN; break;
                case "Dubai": m = CalculationMethod.DUBAI; break;
                case "Kuwait": m = CalculationMethod.KUWAIT; break;
                case "Singapore": m = CalculationMethod.SINGAPORE; break;
                case "MoonsightingCommittee": m = CalculationMethod.MOON_SIGHTING_COMMITTEE; break;
                default: m = CalculationMethod.OTHER; break;
            }
            CalculationParameters bp = m.GetParameters();
            CalculationParameters p = new CalculationParameters(bp.FajrAngle, bp.IshaAngle, m);
            p.Madhab = hanafi ? Madhab.HANAFI : Madhab.SHAFI;
            p.HighLatitudeRule = bp.HighLatitudeRule;
            p.MethodAdjustments = bp.MethodAdjustments ?? new PrayerAdjustments();
            p.IshaInterval = 0;
            p.Adjustments = new PrayerAdjustments();
            return new PrayerTimes(new Coordinates(lat, lon), new DateComponents(date.Year, date.Month, date.Day), p);
        }

        static DateTime Local(DateTime utcFromAdhan)
        {
            // Salat Desk converts the UTC result into Asia/Dhaka (+6, no DST)
            return DateTime.SpecifyKind(utcFromAdhan, DateTimeKind.Utc).AddHours(6);
        }

        [Fact]
        public void Matches_Adhan_0_9_0_for_every_method_city_and_season()
        {
            string[] methods = { "Karachi", "MuslimWorldLeague", "NorthAmerica", "Egyptian", "Dubai", "Kuwait", "Singapore", "MoonsightingCommittee" };
            Locations.City[] cities = { Locations.Find("Dhaka"), Locations.Find("Chattogram"), Locations.Find("Sylhet"), Locations.Find("Rajshahi"), Locations.Find("Cox's Bazar"), Locations.Find("Panchagarh") };
            DateTime start = new DateTime(2026, 1, 1);
            int mismatches = 0;
            string firstMismatch = "";
            foreach (string method in methods)
            {
                foreach (bool hanafi in new[] { true, false })
                {
                    foreach (Locations.City city in cities)
                    {
                        for (int d = 0; d < 365; d += 5)
                        {
                            DateTime date = start.AddDays(d);
                            SettingsDoc doc = SettingsDoc.Default();
                            doc.MethodKey = method; doc.Hanafi = hanafi; doc.City = city.Name; doc.Lat = city.Lat; doc.Lon = city.Lon;
                            PrayerDay mine = PrayerCalc.Calculate(city.Lat, city.Lon, date, PrayerParams.FromSettings(doc));
                            PrayerTimes theirs = AdhanTimes(city.Lat, city.Lon, date, method, hanafi);
                            DateTime[] a = { mine.Fajr, mine.Sunrise, mine.Dhuhr, mine.Asr, mine.Maghrib, mine.Isha };
                            DateTime[] b = { Local(theirs.Fajr), Local(theirs.Sunrise), Local(theirs.Dhuhr), Local(theirs.Asr), Local(theirs.Maghrib), Local(theirs.Isha) };
                            for (int i = 0; i < 6; i++)
                            {
                                if (a[i] != b[i])
                                {
                                    mismatches++;
                                    if (firstMismatch.Length == 0)
                                        firstMismatch = method + " hanafi=" + hanafi + " " + city.Name + " " + date.ToString("yyyy-MM-dd") + " idx=" + i + " mine=" + a[i].ToString("HH:mm") + " adhan=" + b[i].ToString("HH:mm");
                                }
                            }
                        }
                    }
                }
            }
            Assert.True(mismatches == 0, mismatches + " mismatches, first: " + firstMismatch);
        }

        [Fact]
        public void Dhaka_default_gives_sensible_times()
        {
            SettingsDoc doc = SettingsDoc.Default();
            PrayerDay day = PrayerCalc.Calculate(doc.Lat, doc.Lon, new DateTime(2026, 6, 21), PrayerParams.FromSettings(doc));
            Assert.True(day.Fajr.Hour == 3 || day.Fajr.Hour == 4);
            Assert.True(day.Dhuhr.Hour == 12);
            Assert.True(day.Maghrib.Hour == 18);
            Assert.True(day.Isha.Hour >= 19);
        }
    }
}
