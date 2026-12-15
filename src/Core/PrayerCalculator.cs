using System;
using System.Collections.Generic;

namespace JamaatHush.Core
{
    // Prayer time (waqto) calculation. This is a faithful, dependency-free port of the
    // Adhan 0.9.0 library (https://github.com/davidpet86/Adhan-csharp, MIT licence) that
    // Salat Desk uses, so JamaatHush gives the same waqto times as Salat Desk.
    // Bangladesh has no daylight saving time, so local times are UTC + 6 hours.

    public class PrayerMethodOption
    {
        public string Key, Label, Description;
        public double FajrAngle, IshaAngle;
        public PrayerMethodOption(string key, string label, string description, double fajrAngle, double ishaAngle)
        {
            Key = key; Label = label; Description = description; FajrAngle = fajrAngle; IshaAngle = ishaAngle;
        }
    }

    public class PrayerDay
    {
        public DateTime Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha; // local Bangladesh time, seconds = 0
        public DateTime Waqto(string key)
        {
            switch (key)
            {
                case "fajr": return Fajr;
                case "sunrise": return Sunrise;
                case "dhuhr": return Dhuhr;
                case "asr": return Asr;
                case "maghrib": return Maghrib;
                case "isha": return Isha;
                default: return Dhuhr;
            }
        }
    }

    public static class PrayerMethods
    {
        public const string Karachi = "Karachi";
        public const string MuslimWorldLeague = "MuslimWorldLeague";
        public const string NorthAmerica = "NorthAmerica";
        public const string Egyptian = "Egyptian";
        public const string Dubai = "Dubai";
        public const string Kuwait = "Kuwait";
        public const string Singapore = "Singapore";
        public const string MoonsightingCommittee = "MoonsightingCommittee";
        public const string Custom = "Custom";

        public static readonly PrayerMethodOption[] All = new PrayerMethodOption[]
        {
            new PrayerMethodOption("Karachi", "University of Islamic Sciences, Karachi", "Fajr 18\u00B0, Isha 18\u00B0. Default (same as Salat Desk).", 18, 18),
            new PrayerMethodOption("MuslimWorldLeague", "Muslim World League", "Fajr 18\u00B0, Isha 17\u00B0.", 18, 17),
            new PrayerMethodOption("NorthAmerica", "Islamic Society of North America (ISNA)", "Fajr 15\u00B0, Isha 15\u00B0.", 15, 15),
            new PrayerMethodOption("Egyptian", "Egyptian General Authority of Survey", "Fajr 20\u00B0, Isha 18\u00B0.", 20, 18),
            new PrayerMethodOption("Dubai", "Dubai", "Fajr 18.2\u00B0, Isha 18.2\u00B0.", 18.2, 18.2),
            new PrayerMethodOption("Kuwait", "Kuwait", "Fajr 18\u00B0, Isha 17.5\u00B0.", 18, 17.5),
            new PrayerMethodOption("Singapore", "Singapore", "Fajr 20\u00B0, Isha 18\u00B0.", 20, 18),
            new PrayerMethodOption("MoonsightingCommittee", "Moonsighting Committee", "Fajr 18\u00B0, Isha 18\u00B0 with seasonal adjustments.", 18, 18),
            new PrayerMethodOption("Custom", "Custom angles", "Use your own Fajr and Isha angles.", 18, 18)
        };

        public static PrayerMethodOption Find(string key)
        {
            foreach (PrayerMethodOption o in All)
                if (string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase)) return o;
            return All[0];
        }

        public static bool IsKnown(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            foreach (PrayerMethodOption o in All)
                if (string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    public class PrayerParams
    {
        public string Method = PrayerMethods.Karachi;
        public double FajrAngle = 18, IshaAngle = 18;
        public int IshaInterval = 0;
        public bool Hanafi = true;
        public int HighLatitudeRule = 0; // 0 middle of night, 1 seventh, 2 twilight angle
        public int MethodFajr, MethodSunrise, MethodDhuhr, MethodAsr, MethodMaghrib, MethodIsha;
        public int AdjFajr, AdjSunrise, AdjDhuhr, AdjAsr, AdjMaghrib, AdjIsha;

        public static PrayerParams FromSettings(SettingsDoc s)
        {
            PrayerParams p = new PrayerParams();
            string key = s.MethodKey;
            PrayerMethodOption opt = PrayerMethods.Find(key);
            p.Method = opt.Key;
            p.Hanafi = s.Hanafi;
            if (string.Equals(opt.Key, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                p.FajrAngle = s.FajrAngle > 0 ? s.FajrAngle : 18;
                p.IshaAngle = s.IshaAngle > 0 ? s.IshaAngle : 18;
            }
            else
            {
                p.FajrAngle = opt.FajrAngle;
                p.IshaAngle = opt.IshaAngle;
            }
            // Method adjustments, same values as Adhan 0.9.0 CalculationMethod.GetParameters()
            switch (opt.Key)
            {
                case "MuslimWorldLeague": p.MethodDhuhr = 1; break;
                case "Egyptian": p.MethodDhuhr = 1; break;
                case "Karachi": p.MethodDhuhr = 1; break;
                case "Dubai": p.MethodSunrise = -3; p.MethodDhuhr = 3; p.MethodAsr = 3; p.MethodMaghrib = 3; break;
                case "MoonsightingCommittee": p.MethodDhuhr = 5; p.MethodMaghrib = 3; break;
                case "NorthAmerica": p.MethodDhuhr = 1; break;
                case "Singapore": p.MethodDhuhr = 1; break;
            }
            return p;
        }
    }

    public static class PrayerCalc
    {
        public const double BangladeshOffsetHours = 6.0;

        public static PrayerDay Calculate(double latitude, double longitude, DateTime localDate, PrayerParams p)
        {
            // Adhan takes the calendar date as a UTC midnight DateComponents value.
            DateTime date = new DateTime(localDate.Year, localDate.Month, localDate.Day, 0, 0, 0, DateTimeKind.Utc);
            DateTime? tempFajr = null, tempSunrise = null, tempDhuhr = null, tempAsr = null, tempMaghrib = null, tempIsha = null;
            int year = date.Year;
            int dayOfYear = date.DayOfYear;

            SolarTime solarTime = new SolarTime(date, latitude, longitude);
            DateTime? transit = TimeDate(solarTime.Transit, date);
            DateTime? sunriseC = TimeDate(solarTime.Sunrise, date);
            DateTime? sunsetC = TimeDate(solarTime.Sunset, date);
            bool error = transit == null || sunriseC == null || sunsetC == null;

            if (!error)
            {
                tempDhuhr = transit; tempSunrise = sunriseC; tempMaghrib = sunsetC;
                double shadow = p.Hanafi ? 2.0 : 1.0;
                tempAsr = TimeDate(solarTime.Afternoon(shadow), date);

                DateTime tomorrowSunrise = sunriseC.Value.AddDays(1);
                double night = (tomorrowSunrise - sunsetC.Value).TotalMilliseconds;

                tempFajr = TimeDate(solarTime.HourAngle(-p.FajrAngle, false), date);

                bool moonsight = string.Equals(p.Method, "MoonsightingCommittee", StringComparison.OrdinalIgnoreCase);
                if (moonsight && latitude >= 55)
                    tempFajr = sunriseC.Value.AddSeconds(-1 * (int)(night / 7000));

                double portionF = NightPortion(p, true);
                DateTime safeFajr;
                if (moonsight)
                    safeFajr = SeasonAdjustedMorningTwilight(latitude, dayOfYear, year, sunriseC.Value);
                else
                {
                    long nightFraction = (long)(portionF * night / 1000);
                    safeFajr = sunriseC.Value.AddSeconds(-1 * (int)nightFraction);
                }
                if (tempFajr == null || tempFajr.Value < safeFajr) tempFajr = safeFajr;

                if (p.IshaInterval > 0)
                {
                    tempIsha = tempMaghrib.Value.AddSeconds(p.IshaInterval * 60);
                }
                else
                {
                    tempIsha = TimeDate(solarTime.HourAngle(-p.IshaAngle, true), date);
                    if (moonsight && latitude >= 55)
                    {
                        long nightFraction = (long)night / 7000;
                        tempIsha = sunsetC.Value.AddSeconds(nightFraction);
                    }
                    double portionI = NightPortion(p, false);
                    DateTime safeIsha;
                    if (moonsight)
                        safeIsha = SeasonAdjustedEveningTwilight(latitude, dayOfYear, year, sunsetC.Value);
                    else
                    {
                        long nightFraction = (long)(portionI * night / 1000);
                        safeIsha = sunsetC.Value.AddSeconds(nightFraction);
                    }
                    if (tempIsha == null || tempIsha.Value > safeIsha) tempIsha = safeIsha;
                }
            }

            PrayerDay day = new PrayerDay();
            if (error || tempAsr == null || tempFajr == null || tempIsha == null || tempDhuhr == null || tempSunrise == null || tempMaghrib == null)
            {
                // Adhan returns DateTime.MinValue when the calculation failed
                day.Fajr = day.Sunrise = day.Dhuhr = day.Asr = day.Maghrib = day.Isha = DateTime.MinValue.AddHours(BangladeshOffsetHours);
                return day;
            }

            day.Fajr = RoundedLocal(tempFajr.Value, p.AdjFajr + p.MethodFajr);
            day.Sunrise = RoundedLocal(tempSunrise.Value, p.AdjSunrise + p.MethodSunrise);
            day.Dhuhr = RoundedLocal(tempDhuhr.Value, p.AdjDhuhr + p.MethodDhuhr);
            day.Asr = RoundedLocal(tempAsr.Value, p.AdjAsr + p.MethodAsr);
            day.Maghrib = RoundedLocal(tempMaghrib.Value, p.AdjMaghrib + p.MethodMaghrib);
            day.Isha = RoundedLocal(tempIsha.Value, p.AdjIsha + p.MethodIsha);
            return day;
        }

        static double NightPortion(PrayerParams p, bool fajr)
        {
            switch (p.HighLatitudeRule)
            {
                case 1: return 1.0 / 7.0;
                case 2: return (fajr ? p.FajrAngle : p.IshaAngle) / 60.0;
                default: return 1.0 / 2.0;
            }
        }

        static DateTime RoundedLocal(DateTime utcMinutesFromAdhan, int adjustMinutes)
        {
            DateTime t = utcMinutesFromAdhan.AddMinutes(adjustMinutes);
            return RoundedMinute(t).AddHours(BangladeshOffsetHours);
        }

        static DateTime RoundedMinute(DateTime when)
        {
            decimal ticks = (decimal)(when - DateTime.MinValue).Ticks;
            decimal minutes = ticks / (decimal)TimeSpan.FromMinutes(1).Ticks;
            long rounded = Convert.ToInt64(Math.Round(minutes, MidpointRounding.ToEven));
            return new DateTime(rounded * TimeSpan.FromMinutes(1).Ticks);
        }

        static DateTime? TimeDate(double value, DateTime date)
        {
            if (value == double.MaxValue || double.IsNaN(value)) return null;
            double hours = Math.Floor(value);
            double minutes = Math.Floor((value - hours) * 60.0);
            double seconds = Math.Floor((value - (hours + minutes / 60.0)) * 60 * 60);
            return date.Date.AddHours((int)hours).AddMinutes((int)minutes).AddSeconds((int)seconds);
        }

        // ---- Adhan internals ----
        const double Deg2Rad = 0.017453292519943295769236907684886;
        const double Rad2Deg = 57.295779513082320876798154814105;
        static double ToRad(double d) { return (double)(d * Deg2Rad); }
        static double ToDeg(double r) { return (double)(r * Rad2Deg); }

        static double NormalizeWithBound(double value, double max) { return value - (max * Math.Floor(value / max)); }
        static double UnwindAngle(double value) { return NormalizeWithBound(value, 360); }
        static double ClosestAngle(double angle)
        {
            if (angle >= -180 && angle <= 180) return angle;
            return angle - (360 * Math.Round(angle / 360));
        }

        class SolarCoord
        {
            public double Declination, RightAscension, ApparentSiderealTime;
            public SolarCoord(double julianDay)
            {
                double T = (julianDay - 2451545.0) / 36525;
                double L0 = MeanSolarLongitude(T);
                double Lp = MeanLunarLongitude(T);
                double node = AscendingLunarNodeLongitude(T);
                double lambda = ToRad(ApparentSolarLongitude(T, L0));
                double theta0 = MeanSiderealTime(T);
                double dPsi = NutationInLongitude(T, L0, Lp, node);
                double dEps = NutationInObliquity(T, L0, Lp, node);
                double eps0 = MeanObliquityOfTheEcliptic(T);
                double epsApp = ToRad(ApparentObliquityOfTheEcliptic(T, eps0));
                Declination = ToDeg(Math.Asin(Math.Sin(epsApp) * Math.Sin(lambda)));
                RightAscension = UnwindAngle(ToDeg(Math.Atan2(Math.Cos(epsApp) * Math.Sin(lambda), Math.Cos(lambda))));
                ApparentSiderealTime = theta0 + (((dPsi * 3600) * Math.Cos(ToRad(eps0 + dEps))) / 3600);
            }
        }

        class SolarTime
        {
            public double Transit, Sunrise, Sunset;
            readonly double latitude, longitude;
            readonly SolarCoord solar, prevSolar, nextSolar;
            readonly double approximateTransit;

            public SolarTime(DateTime today, double lat, double lon)
            {
                latitude = lat; longitude = lon;
                DateTime calendar = today.ToUniversalTime();
                DateTime tomorrow = calendar.AddDays(1);
                DateTime yesterday = calendar.AddDays(-1);
                prevSolar = new SolarCoord(JulianDay(yesterday));
                solar = new SolarCoord(JulianDay(today));
                nextSolar = new SolarCoord(JulianDay(tomorrow));
                approximateTransit = ApproximateTransit(longitude, solar.ApparentSiderealTime, solar.RightAscension);
                double solarAltitude = -50.0 / 60.0;
                Transit = CorrectedTransit(approximateTransit, longitude, solar.ApparentSiderealTime, solar.RightAscension,
                    prevSolar.RightAscension, nextSolar.RightAscension);
                Sunrise = CorrectedHourAngle(approximateTransit, solarAltitude, lat, lon, false, solar.ApparentSiderealTime,
                    solar.RightAscension, prevSolar.RightAscension, nextSolar.RightAscension, solar.Declination,
                    prevSolar.Declination, nextSolar.Declination);
                Sunset = CorrectedHourAngle(approximateTransit, solarAltitude, lat, lon, true, solar.ApparentSiderealTime,
                    solar.RightAscension, prevSolar.RightAscension, nextSolar.RightAscension, solar.Declination,
                    prevSolar.Declination, nextSolar.Declination);
            }

            public double HourAngle(double angle, bool afterTransit)
            {
                return CorrectedHourAngle(approximateTransit, angle, latitude, longitude, afterTransit, solar.ApparentSiderealTime,
                    solar.RightAscension, prevSolar.RightAscension, nextSolar.RightAscension, solar.Declination,
                    prevSolar.Declination, nextSolar.Declination);
            }

            public double Afternoon(double shadowLength)
            {
                double tangent = Math.Abs(latitude - solar.Declination);
                double inverse = shadowLength + Math.Tan(ToRad(tangent));
                double angle = ToDeg(Math.Atan(1.0 / inverse));
                return HourAngle(angle, true);
            }
        }

        static double JulianDay(DateTime date)
        {
            DateTime calendar = date.ToUniversalTime();
            return JulianDay(calendar.Year, calendar.Month, calendar.Day, calendar.Hour + calendar.Minute / 60.0);
        }

        static double JulianDay(int year, int month, int day, double hours)
        {
            int Y = month > 2 ? year : year - 1;
            int M = month > 2 ? month : month + 12;
            double D = day + (hours / 24);
            int A = Y / 100;
            int B = 2 - A + (A / 4);
            int i0 = (int)(365.25 * (Y + 4716));
            int i1 = (int)(30.6001 * (M + 1));
            return i0 + i1 + D + B - 1524.5;
        }

        static double MeanSolarLongitude(double T)
        {
            double L0 = 280.4664567 + (36000.76983 * T) + (0.0003032 * Math.Pow(T, 2));
            return UnwindAngle(L0);
        }

        static double MeanLunarLongitude(double T)
        {
            return UnwindAngle(218.3165 + (481267.8813 * T));
        }

        static double ApparentSolarLongitude(double T, double L0)
        {
            double longitude = L0 + SolarEquationOfTheCenter(T, MeanSolarAnomaly(T));
            double node = 125.04 - (1934.136 * T);
            double lambda = longitude - 0.00569 - (0.00478 * Math.Sin(ToRad(node)));
            return UnwindAngle(lambda);
        }

        static double AscendingLunarNodeLongitude(double T)
        {
            double node = 125.04452 - (1934.136261 * T) + (0.0020708 * Math.Pow(T, 2)) + (Math.Pow(T, 3) / 450000);
            return UnwindAngle(node);
        }

        static double MeanSolarAnomaly(double T)
        {
            double M = 357.52911 + (35999.05029 * T) - (0.0001537 * Math.Pow(T, 2));
            return UnwindAngle(M);
        }

        static double SolarEquationOfTheCenter(double T, double M)
        {
            double Mr = ToRad(M);
            double term1 = (1.914602 - (0.004817 * T) - (0.000014 * Math.Pow(T, 2))) * Math.Sin(Mr);
            double term2 = (0.019993 - (0.000101 * T)) * Math.Sin(2 * Mr);
            double term3 = 0.000289 * Math.Sin(3 * Mr);
            return term1 + term2 + term3;
        }

        static double MeanObliquityOfTheEcliptic(double T)
        {
            return 23.439291 - (0.013004167 * T) - (0.0000001639 * Math.Pow(T, 2)) + (0.0000005036 * Math.Pow(T, 3));
        }

        static double ApparentObliquityOfTheEcliptic(double T, double eps0)
        {
            double O = 125.04 - (1934.136 * T);
            return eps0 + (0.00256 * Math.Cos(ToRad(O)));
        }

        static double MeanSiderealTime(double T)
        {
            double JD = (T * 36525) + 2451545.0;
            double theta = 280.46061837 + (360.98564736629 * (JD - 2451545)) + (0.000387933 * Math.Pow(T, 2)) - (Math.Pow(T, 3) / 38710000);
            return UnwindAngle(theta);
        }

        static double NutationInLongitude(double T, double L0, double Lp, double node)
        {
            double t1 = (-17.2 / 3600) * Math.Sin(ToRad(node));
            double t2 = (1.32 / 3600) * Math.Sin(2 * ToRad(L0));
            double t3 = (0.23 / 3600) * Math.Sin(2 * ToRad(Lp));
            double t4 = (0.21 / 3600) * Math.Sin(2 * ToRad(node));
            return t1 - t2 - t3 + t4;
        }

        static double NutationInObliquity(double T, double L0, double Lp, double node)
        {
            double t1 = (9.2 / 3600) * Math.Cos(ToRad(node));
            double t2 = (0.57 / 3600) * Math.Cos(2 * ToRad(L0));
            double t3 = (0.10 / 3600) * Math.Cos(2 * ToRad(Lp));
            double t4 = (0.09 / 3600) * Math.Cos(2 * ToRad(node));
            return t1 + t2 + t3 - t4;
        }

        static double AltitudeOfCelestialBody(double phi, double delta, double H)
        {
            double term1 = Math.Sin(ToRad(phi)) * Math.Sin(ToRad(delta));
            double term2 = Math.Cos(ToRad(phi)) * Math.Cos(ToRad(delta)) * Math.Cos(ToRad(H));
            return ToDeg(Math.Asin(term1 + term2));
        }

        static double ApproximateTransit(double L, double theta0, double alpha2)
        {
            double Lw = L * -1;
            return NormalizeWithBound((alpha2 + Lw - theta0) / 360, 1);
        }

        static double CorrectedTransit(double m0, double L, double theta0, double alpha2, double alpha1, double alpha3)
        {
            double Lw = L * -1;
            double theta = UnwindAngle(theta0 + (360.985647 * m0));
            double alpha = UnwindAngle(InterpolateAngles(alpha2, alpha1, alpha3, m0));
            double H = ClosestAngle(theta - Lw - alpha);
            double deltaM = H / -360;
            return (m0 + deltaM) * 24;
        }

        static double CorrectedHourAngle(double m0, double h0, double lat, double lon, bool afterTransit,
            double theta0, double alpha2, double alpha1, double alpha3, double delta2, double delta1, double delta3)
        {
            double Lw = lon * -1;
            double term1 = Math.Sin(ToRad(h0)) - (Math.Sin(ToRad(lat)) * Math.Sin(ToRad(delta2)));
            double term2 = Math.Cos(ToRad(lat)) * Math.Cos(ToRad(delta2));
            double H0 = ToDeg(Math.Acos(term1 / term2));
            double m = afterTransit ? m0 + (H0 / 360) : m0 - (H0 / 360);
            double theta = UnwindAngle(theta0 + (360.985647 * m));
            double alpha = UnwindAngle(InterpolateAngles(alpha2, alpha1, alpha3, m));
            double delta = Interpolate(delta2, delta1, delta3, m);
            double H = (theta - Lw - alpha);
            double h = AltitudeOfCelestialBody(lat, delta, H);
            double term3 = h - h0;
            double term4 = 360 * Math.Cos(ToRad(delta)) * Math.Cos(ToRad(lat)) * Math.Sin(ToRad(H));
            double deltaM = term3 / term4;
            return (m + deltaM) * 24;
        }

        static double Interpolate(double y2, double y1, double y3, double n)
        {
            double a = y2 - y1;
            double b = y3 - y2;
            double c = b - a;
            return y2 + ((n / 2) * (a + b + (n * c)));
        }

        static double InterpolateAngles(double y2, double y1, double y3, double n)
        {
            double a = UnwindAngle(y2 - y1);
            double b = UnwindAngle(y3 - y2);
            double c = b - a;
            return y2 + ((n / 2) * (a + b + (n * c)));
        }

        static DateTime SeasonAdjustedMorningTwilight(double latitude, int day, int year, DateTime sunrise)
        {
            double a = 75 + ((28.65 / 55.0) * Math.Abs(latitude));
            double b = 75 + ((19.44 / 55.0) * Math.Abs(latitude));
            double c = 75 + ((32.74 / 55.0) * Math.Abs(latitude));
            double d = 75 + ((48.10 / 55.0) * Math.Abs(latitude));
            double adjustment;
            int dyy = DaysSinceSolstice(day, year, latitude);
            if (dyy < 91) adjustment = a + (b - a) / 91.0 * dyy;
            else if (dyy < 137) adjustment = b + (c - b) / 46.0 * (dyy - 91);
            else if (dyy < 183) adjustment = c + (d - c) / 46.0 * (dyy - 137);
            else if (dyy < 229) adjustment = d + (c - d) / 46.0 * (dyy - 183);
            else if (dyy < 275) adjustment = c + (b - c) / 46.0 * (dyy - 229);
            else adjustment = b + (a - b) / 91.0 * (dyy - 275);
            return sunrise.AddSeconds(-(int)Math.Round(adjustment * 60.0));
        }

        static DateTime SeasonAdjustedEveningTwilight(double latitude, int day, int year, DateTime sunset)
        {
            double a = 75 + ((25.60 / 55.0) * Math.Abs(latitude));
            double b = 75 + ((2.050 / 55.0) * Math.Abs(latitude));
            double c = 75 - ((9.210 / 55.0) * Math.Abs(latitude));
            double d = 75 + ((6.140 / 55.0) * Math.Abs(latitude));
            double adjustment;
            int dyy = DaysSinceSolstice(day, year, latitude);
            if (dyy < 91) adjustment = a + (b - a) / 91.0 * dyy;
            else if (dyy < 137) adjustment = b + (c - b) / 46.0 * (dyy - 91);
            else if (dyy < 183) adjustment = c + (d - c) / 46.0 * (dyy - 137);
            else if (dyy < 229) adjustment = d + (c - d) / 46.0 * (dyy - 183);
            else if (dyy < 275) adjustment = c + (b - c) / 46.0 * (dyy - 229);
            else adjustment = b + (a - b) / 91.0 * (dyy - 275);
            return sunset.AddSeconds((int)Math.Round(adjustment * 60.0));
        }

        static int DaysSinceSolstice(int dayOfYear, int year, double latitude)
        {
            int daysSinceSolstice;
            int northernOffset = 10;
            bool isLeapYear = DateTime.IsLeapYear(year);
            int southernOffset = isLeapYear ? 173 : 172;
            int daysInYear = isLeapYear ? 366 : 365;
            if (latitude >= 0)
            {
                daysSinceSolstice = dayOfYear + northernOffset;
                if (daysSinceSolstice >= daysInYear) daysSinceSolstice = daysSinceSolstice - daysInYear;
            }
            else
            {
                daysSinceSolstice = dayOfYear - southernOffset;
                if (daysSinceSolstice < 0) daysSinceSolstice = daysSinceSolstice + daysInYear;
            }
            return daysSinceSolstice;
        }
    }
}
