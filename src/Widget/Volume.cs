using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    // Windows Core Audio master volume (IAudioEndpointVolume) through COM interop - no extra DLLs.
    public static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice(string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(int access, out IntPtr properties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out int count);
            [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
            [PreserveSig] int GetVolumeStepInfo(out int step, out int stepCount);
            [PreserveSig] int VolumeStepUp(ref Guid eventContext);
            [PreserveSig] int VolumeStepDown(ref Guid eventContext);
            [PreserveSig] int QueryHardwareSupport(out int hardwareSupportMask);
            [PreserveSig] int GetVolumeRange(out float minDb, out float maxDb, out float incrementDb);
        }

        static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");

        static bool WithEndpoint(Func<IAudioEndpointVolume, bool> action, out string error)
        {
            error = null;
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioEndpointVolume volume = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorComObject());
                int hr = enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 0 /* eConsole */, out device);
                if (hr < 0 || device == null) { error = "No playback device (0x" + hr.ToString("X8") + ")"; return false; }
                Guid iid = IID_IAudioEndpointVolume;
                object obj;
                hr = device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out obj);
                if (hr < 0 || obj == null) { error = "Activate failed (0x" + hr.ToString("X8") + ")"; return false; }
                volume = (IAudioEndpointVolume)obj;
                return action(volume);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (volume != null) Marshal.ReleaseComObject(volume);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        public static bool TryGetVolume(out double level, out bool muted, out string error)
        {
            double lvl = 0; bool m = false; string err = null;
            bool ok = WithEndpoint(delegate (IAudioEndpointVolume v)
            {
                float l; int hr = v.GetMasterVolumeLevelScalar(out l);
                if (hr < 0) { err = "GetMasterVolumeLevelScalar 0x" + hr.ToString("X8"); return false; }
                bool mm; hr = v.GetMute(out mm);
                if (hr < 0) { err = "GetMute 0x" + hr.ToString("X8"); return false; }
                lvl = l; m = mm; return true;
            }, out err);
            level = lvl; muted = m; error = err;
            return ok;
        }

        public static bool TrySetVolume(double level, bool muted, out string error)
        {
            if (level < 0) level = 0; if (level > 1) level = 1;
            float lvl = (float)level; bool m = muted; string err = null;
            bool ok = WithEndpoint(delegate (IAudioEndpointVolume v)
            {
                Guid ctx = Guid.Empty;
                int hr = v.SetMasterVolumeLevelScalar(lvl, ref ctx);
                if (hr < 0) { err = "SetMasterVolumeLevelScalar 0x" + hr.ToString("X8"); return false; }
                hr = v.SetMute(m, ref ctx);
                if (hr < 0) { err = "SetMute 0x" + hr.ToString("X8"); return false; }
                return true;
            }, out err);
            error = err;
            return ok;
        }
    }

    public class VolumeSnapshot
    {
        public double Level;
        public bool Muted;
        public string WindowId = "";
        public string Prayer = "";
        public DateTime SavedAt;
        public DateTime WindowEnd;

        public string ToJson()
        {
            return "{\"level\":" + Json.N(Level) +
                   ",\"muted\":" + (Muted ? "true" : "false") +
                   ",\"windowId\":" + Json.Esc(WindowId ?? "") +
                   ",\"prayer\":" + Json.Esc(Prayer ?? "") +
                   ",\"savedAt\":" + Json.Esc(SavedAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)) +
                   ",\"windowEnd\":" + Json.Esc(WindowEnd.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)) + "}";
        }

        public static VolumeSnapshot Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            Dictionary<string, object> d;
            try { d = Json.Parse(json) as Dictionary<string, object>; } catch { return null; }
            if (d == null || !d.ContainsKey("level")) return null;
            VolumeSnapshot s = new VolumeSnapshot();
            s.Level = Math.Max(0, Math.Min(1, Json.Num(d, "level", 0)));
            s.Muted = Json.Bool(d, "muted", false);
            s.WindowId = Json.Str(d, "windowId", "");
            s.Prayer = Json.Str(d, "prayer", "");
            DateTime t;
            if (DateTime.TryParseExact(Json.Str(d, "savedAt", ""), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) s.SavedAt = t;
            if (DateTime.TryParseExact(Json.Str(d, "windowEnd", ""), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) s.WindowEnd = t;
            return s;
        }
    }

    // Owns the saved-level file and decides when to mute / re-mute / restore.
    public class VolumeGuard
    {
        readonly string dataDir;
        VolumeSnapshot snapshot;
        public string LastError = "";
        public int RemuteCount = 0;

        public VolumeGuard(string dataDir) { this.dataDir = dataDir; }

        public VolumeSnapshot Snapshot { get { return snapshot; } }
        public bool HasSnapshot { get { return snapshot != null; } }
        public string SnapshotPath { get { return Path.Combine(dataDir, "volume.json"); } }

        public VolumeSnapshot LoadSnapshot()
        {
            snapshot = null;
            try
            {
                if (File.Exists(SnapshotPath)) snapshot = VolumeSnapshot.Parse(File.ReadAllText(SnapshotPath, Encoding.UTF8));
            }
            catch { snapshot = null; }
            return snapshot;
        }

        void Persist()
        {
            if (snapshot == null) return;
            try
            {
                Directory.CreateDirectory(dataDir);
                string tmp = SnapshotPath + ".tmp";
                File.WriteAllText(tmp, snapshot.ToJson(), new UTF8Encoding(false));
                File.Copy(tmp, SnapshotPath, true);
                File.Delete(tmp);
            }
            catch { }
        }

        public void DeleteSnapshot()
        {
            snapshot = null;
            try { if (File.Exists(SnapshotPath)) File.Delete(SnapshotPath); } catch { }
        }

        static string Local(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        public void Log(string deviceName, string message)
        {
            try
            {
                Directory.CreateDirectory(dataDir);
                string path = Path.Combine(dataDir, "events.log");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + deviceName + " | " + message;
                File.AppendAllText(path, line + "\r\n", new UTF8Encoding(false));
                // keep the log small: trim to the newest 400 lines when it grows past 128 KB
                FileInfo fi = new FileInfo(path);
                if (fi.Length > 128 * 1024)
                {
                    string[] lines = File.ReadAllLines(path);
                    File.WriteAllLines(path, Sub(lines, Math.Max(0, lines.Length - 400)), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        static string[] Sub(string[] a, int start)
        {
            string[] r = new string[a.Length - start];
            Array.Copy(a, start, r, 0, r.Length);
            return r;
        }

        // Keep the endpoint silent for the given window, saving the level first.
        public void EnforceMute(ActiveWindow active, DateTime now, string deviceName)
        {
            if (active == null) return;
            if (snapshot != null && snapshot.WindowId != active.Slot.WindowId)
                Restore(true, deviceName, "replaced by a newer silence window"); // put the old level back first

            if (snapshot == null)
            {
                double level; bool muted; string err;
                if (!Audio.TryGetVolume(out level, out muted, out err))
                {
                    LastError = err ?? "No audio device";
                    return;
                }
                VolumeSnapshot s = new VolumeSnapshot();
                s.Level = level; s.Muted = muted;
                s.WindowId = active.Slot.WindowId;
                s.Prayer = active.Slot.Name;
                s.SavedAt = now;
                s.WindowEnd = active.End;
                snapshot = s;
                Persist(); // saved BEFORE muting, so a crash or restart can still restore
                Log(deviceName, "Muted for " + active.Slot.Name + " Jamaat (saved level " + (int)Math.Round(level * 100) + "%, mute=" + muted + ")");
            }
            else if (snapshot.WindowEnd != active.End)
            {
                snapshot.WindowEnd = active.End;
                Persist();
            }

            string e2;
            if (!Audio.TrySetVolume(0, true, out e2)) { LastError = e2 ?? "Audio write failed"; return; }
            LastError = "";
        }

        // Called every few seconds while muted: pushes the volume back to 0 if raised.
        public void TickGuard(ActiveWindow active, DateTime now, string deviceName)
        {
            if (active == null || snapshot == null) return;
            if (snapshot.WindowId != active.Slot.WindowId) { EnforceMute(active, now, deviceName); return; }
            if (snapshot.WindowEnd != active.End) { snapshot.WindowEnd = active.End; Persist(); }
            double level; bool muted; string err;
            if (!Audio.TryGetVolume(out level, out muted, out err)) { LastError = err ?? "No audio device"; return; }
            if (level > 0.0005 || !muted)
            {
                string e2;
                if (Audio.TrySetVolume(0, true, out e2))
                {
                    RemuteCount++;
                    Log(deviceName, "Volume pushed back to 0 during " + active.Slot.Name + " silence");
                    LastError = "";
                }
                else LastError = e2 ?? "Audio write failed";
            }
        }

        // Puts the saved level back. onlyIfStillMuted: leave it alone when the operator already
        // changed the volume (used after the window ended while the app was closed).
        public bool Restore(bool onlyIfStillMuted, string deviceName, string reason)
        {
            if (snapshot == null) return false;
            double level; bool muted; string err;
            if (!Audio.TryGetVolume(out level, out muted, out err))
            {
                LastError = err ?? "No audio device";
                return false; // keep the snapshot so a later start can still restore
            }
            bool stillMuted = muted || level <= 0.0005;
            if (!onlyIfStillMuted || stillMuted)
            {
                string e2;
                if (!Audio.TrySetVolume(snapshot.Level, snapshot.Muted, out e2))
                {
                    LastError = e2 ?? "Audio restore failed";
                    return false;
                }
                Log(deviceName, "Restored volume to " + (int)Math.Round(snapshot.Level * 100) + "% (mute=" + snapshot.Muted + ") - " + reason);
            }
            else
            {
                Log(deviceName, "Volume was already changed by the operator (" + (int)Math.Round(level * 100) + "%, mute=" + muted + ") - left alone, " + reason);
            }
            DeleteSnapshot();
            LastError = "";
            return true;
        }

        public bool Restore(bool onlyIfStillMuted)
        {
            return Restore(onlyIfStillMuted, "", "restore");
        }

        // Startup: reconcile a snapshot left from a previous run with the current schedule.
        public void Recover(ActiveWindow active, DateTime now, string deviceName)
        {
            LoadSnapshot();
            if (active != null)
            {
                EnforceMute(active, now, deviceName);
                return;
            }
            if (snapshot != null)
                Restore(true, deviceName, "silence window had ended while the app was closed");
        }
    }
}
