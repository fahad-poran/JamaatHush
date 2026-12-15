using System;
using System.Globalization;
using JamaatHush.Widget;

// Test-only harness used during development to read/write the PC's master volume.
static class VolumeProbe
{
    static int Main(string[] a)
    {
        string err;
        if (a.Length == 0 || a[0] == "get")
        {
            double l; bool m;
            bool ok = Audio.TryGetVolume(out l, out m, out err);
            Console.WriteLine(ok ? ("level=" + l.ToString("0.####", CultureInfo.InvariantCulture) + " muted=" + m) : ("ERR " + err));
            return ok ? 0 : 1;
        }
        if (a[0] == "set" && a.Length >= 2)
        {
            double l = double.Parse(a[1], CultureInfo.InvariantCulture);
            bool m = a.Length >= 3 && a[2] == "1";
            bool ok = Audio.TrySetVolume(l, m, out err);
            Console.WriteLine(ok ? "ok" : ("ERR " + err));
            return ok ? 0 : 1;
        }
        return 2;
    }
}
