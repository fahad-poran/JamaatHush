# JamaatHush

**Silences your PC at Jamaat time.**

JamaatHush is a small desktop widget for the office announcement/music PC. It works out the Jamaat
time for each prayer by itself, turns the Windows master volume to 0% a few minutes before Jamaat,
and puts the sound back when the prayer is over. Nobody has to remember or type times each season.

![JamaatHush widget](docs/screenshot.png)

- **Normal view**: a tiny dark box that shows the next Jamaat (like `Dhuhr 12:15 PM`) and the status
  dot, plus a **pin** button (keep on top of all windows) and a **gear** button (open Settings).
  Right-click the widget itself for the full menu. There is also a tray icon.
- **During silence**: the box turns red, stays on top, shows `Asr Jamaat is going on` with a big
  countdown and an **Enable sound** button.
- **Sound is put back safely**: the exact volume level and mute state are saved to a file *before*
  muting, so a crash, an app restart or a PC restart in the middle of a prayer still restores the
  right sound. If someone raises the volume during silence it is pushed back to 0. When the window
  ends the saved level returns.
- **Enable sound**: press it (or the tray menu) to get sound back at once for the rest of that
  prayer window. It is logged with the time in `events.log`. You can turn the button off in Settings,
  or make it ask for the PIN.
- **Tray menu**: next Jamaat, Enable sound, Extend 10 min, Skip today (per prayer), Hide/Show
  widget, Pin widget on top, sync status and Open web settings page, Settings, Quit. **Settings and
  Quit need the PIN.**

## How times are worked out

1. **Waqto (prayer start time)** is astronomy, calculated on your PC for the chosen district,
   calculation method and Asr school (the same Adhan library Salat Desk uses, checked against it).
2. **Jamaat time** follows the confirmed rule, per prayer:

   ```
   Jamaat = ceil((Waqto + after Waqt) / round up) × round up
   ```

   Example: Waqto 3:40 PM + 10 min = 3:50 PM → round up to 15 min → **4:00 PM**.
   Waqto 3:55 PM + 10 = 4:05 PM → **4:15 PM**.

3. **Overrides**, strongest first:
   - a **fixed time** for that prayer (for example Asr at 4:00 PM, or Friday Jumu'ah);
   - **+/- minutes** on the auto result;
   - pure auto.

Defaults: Fajr, Dhuhr, Asr and Isha use +10 min, round up 15 min; Maghrib uses +5 min, round up
1 min (no rounding). **Fajr and Isha are off** until you tick them. Friday Jumu'ah can have its own
fixed Dhuhr time (empty = use the rule).

4. **Silence window**: from 5 minutes before Jamaat until 30 minutes after Jamaat. Every prayer's
   "before" and "after" minutes can be changed.

**Today's Jamaat** is shown for every prayer, not only for fixed times: the bottom of the Settings
window (widget) and the web settings page both have a **Today's Jamaat** column. For each prayer it
shows the Jamaat time the app has worked out for today (rounded from the waqt, or the fixed time),
with the waqt and whether the time came from the auto rule, a fixed time or Friday Jumu'ah. Prayers
that are switched off are greyed out and marked `(off)`. The web column updates live while you
change the city, method or any rule.

## 1. Install (one PC)

Open **PowerShell** (Start → type PowerShell) and run:

```powershell
irm https://raw.githubusercontent.com/fahad-poran/JamaatHush/main/install.ps1 | iex
```

This downloads the latest release to `%LOCALAPPDATA%\Programs\JamaatHush`, adds a Start Menu
shortcut, makes it start with Windows and opens it. No admin rights are needed. Run the same line
again to update. To remove it, run:

```powershell
irm https://raw.githubusercontent.com/fahad-poran/JamaatHush/main/uninstall.ps1 | iex
```

Or download `JamaatHush.exe` and `JamaatHush.exe.config` from
[Releases](https://github.com/fahad-poran/JamaatHush/releases/latest) and keep them together in one
folder.

> The exe is not code-signed, so Windows SmartScreen may say "Windows protected your PC". Click
> **More info → Run anyway**.

**First run:** pick **Use on this PC only** or **Sync with another PC**, and choose a **Settings
PIN** (4 to 10 digits). Remember the PIN: Settings and Quit ask for it. The widget shows a tip -
right-click it (or the tray icon) and choose **Settings...** to check the district, method and
prayers, or click the small gear button on the widget.

## 2. Sync with another PC (optional, one time)

Your PCs can share one settings document through your own free Cloudflare Worker. Only settings
(location, rules, overrides, silence minutes) are shared - never passwords or audio. Each PC keeps
a local copy, so silence still works when the internet is down.

**You need:** a free [Cloudflare](https://dash.cloudflare.com/sign-up) account and a free
[GitHub](https://github.com/signup) account.

1. Click the button:

   [![Deploy to Cloudflare](https://deploy.workers.cloudflare.com/button)](https://deploy.workers.cloudflare.com/?url=https://github.com/fahad-poran/JamaatHush/tree/main/server)

2. Sign in to Cloudflare and connect GitHub when it asks.
3. On the setup page leave everything as it is, except **PASSPHRASE**: make up a long passphrase
   (for example four random words) and **write it down**. Every PC and the web page sign in with it.
4. Click **Create and deploy** and wait until it says it is done.
5. Find your **server address**: open **Workers & Pages** in Cloudflare, click **jamaathush**. It
   looks like `https://jamaathush.yourname.workers.dev`. Open it in a browser and sign in with your
   passphrase: that is the **web settings page**, where you can change settings from any device and
   see which PCs are connected. This project's own deployment is
   <https://jamaathush.itdesk-791.workers.dev/> (you still need the passphrase to sign in).

Now, on **each PC**: first run → **Sync with another PC** → type the server address, the passphrase
and a name for this PC (like `Office PC` or `Announcement PC`), then **Test connection** → OK. You can
also change it later in Settings → **Sync setup...**. There is no limit on the number of PCs.

**How sync behaves:**
- Every PC checks the server on start and every 60 seconds. If the server has a newer version, it
  takes it; when you press Save, your change is uploaded as the next version (newest write wins).
- Every PC also says "I'm here" every 60 seconds (heartbeat) with the settings version it has.

**Status dot** in the corner of the widget:

| Dot | Meaning |
| --- | --- |
| grey | Single-PC mode (no sync) |
| green | The other PC was seen in the last 3 minutes and has your latest settings |
| amber | Settings are saved on the server, waiting for the other PC to confirm them |
| red | No contact with the server, or the other PC has not been seen for 3 minutes |

After you change a time, a line appears: `Saved ✓ · waiting for Office PC ⏳ (4:00 PM Asr)`. When the
other PC picks it up it turns into `Saved ✓ · Office PC received ✓ (4:00 PM Asr)`. The web page shows
the same status and lists every PC with its version.

**Open the web settings page** from the app: Settings → **Open web settings page**, or the tray menu
(or widget right-click menu) → **Open web settings page**, or Sync setup → **Open web page**. It is
the same address as your server (`https://jamaathush.itdesk-791.workers.dev/` for this deployment),
so you can also type it in any browser and sign in with the passphrase. The **Jamaat rule per
prayer** table has a **Today's Jamaat** column showing the time the app will use today for each
prayer, with its waqt and whether it came from the auto rule, a fixed time or Jumu'ah.

## Everyday use

- **Move the widget** by dragging it. The **pin** button on the widget keeps it on top of all other
  windows; the **gear** button opens Settings (PIN). Right-click the widget itself for the same menu
  as the tray icon. Left-click the tray icon to hide or show the widget.
- **Right-click the tray icon** for the menu: Enable sound, Extend 10 min, Skip today (per prayer),
  Hide/Show widget, Pin widget on top, web settings page (in sync mode), Settings, Quit.
- **Settings** (PIN): district, calculation method, Asr school, Friday Jumu'ah time; per prayer:
  on/off, + minutes after Waqt, round up step, +/- minutes, fixed time (tick the box and pick the
  time with the clock arrows, shown as AM/PM), silence minutes before and after; Enable sound button
  on/off and PIN; sync setup and **Open web settings page**; Test mode; Change PIN. A live preview
  line at the top shows today's next times. The **Today's Jamaat** column in the prayer table shows
  the Jamaat time the app will use today for every prayer - the rounded rule as well as fixed times
  (tagged `fixed`, or `Jumu'ah` on Fridays), greyed out with `(off)` when the prayer is off - so you
  can check the detected time for each prayer at a glance. If a fixed time is hours away from that
  prayer's waqt, an orange warning appears next to Save (for example a fixed time left at 1:05 AM for
  Dhuhr).
- **Test mode**: tick **Test mode** in Settings (or press **Test next silence now**). Ticking it
  jumps the test time to the start of the next enabled prayer's silence window, so pressing **Save**
  always turns the widget red and mutes the PC at once. You can still pick another date and time
  with the clock; a line under it tells you whether a prayer is active at that time. The speakers
  are muted for real during this. Press **Stop test mode** (or untick Test mode) and **Save** to
  return to the real clock. Enable sound, Skip today and Extend 10 min pressed during a test only
  affect the test and are discarded when you stop it.
- **Skip today**: skips that prayer's silence window for today only. **Extend 10 min**: keeps the
  current silence going longer.

**Files** live in `%LOCALAPPDATA%\JamaatHush`:

| File | What it holds |
| --- | --- |
| `config.json` | PIN hash, your choices, and in sync mode the server address and passphrase |
| `settings.json` | the shared settings document (a local copy) |
| `state.json` | today's skip / extend / paused choices |
| `volume.json` | only exists while silenced: the volume level to put back |
| `events.log` | muted, restored, Enable sound, sync and confirmation events |

The passphrase in `config.json` is stored in plain text because the app has to send it to your
server. The file stays on your PC and is never uploaded or committed.

## Problems

- **Cloudflare build fails with "Could not detect a directory containing static files"**: the
  build ran in a folder that has no `wrangler.toml` (for example an older copy of the repository
  from before the root config was added, or a root directory set to a different folder). Check that
  the repository is up to date, and in Cloudflare open the Worker → Settings → Build and make sure
  **Root directory** is empty (or `server`). Then retry the deploy.
- **"Wrong passphrase - check capitals and spaces"**: the passphrase must match the Cloudflare
  secret exactly. Forgot it? In Cloudflare open the Worker → Settings → Variables and Secrets and
  set a new `PASSPHRASE`, then update every PC and the web page.
- **"That address is not a JamaatHush server"**: the server address is wrong; copy it again from
  Cloudflare. It must start with `https://`.
- **Red dot / "Can't reach the server"**: no internet or the PC is off. Everything still works
  locally. The dot turns green again on the next check after the server and the other PC are back.
- **Settings window asks for a PIN and I forgot it**: delete `config.json` in
  `%LOCALAPPDATA%\JamaatHush` while the app is closed; the next start asks again like a first run.
- **Nothing was muted**: check that the prayer is ticked in Settings, that Windows has a default
  playback device, and look at `events.log`.

## For developers

```
src/Core/      C# 5 shared logic: locations, prayer math, Jamaat rule, silence engine, JSON, settings
src/Widget/    the WinForms widget: Core Audio volume guard, UI, dialogs, settings, sync client
server/        Cloudflare Worker + D1 + web settings page (see server/README.md)
tests/         xunit tests for Core, and VolumeProbe (dev helper)
docs/          README images
```

- Build the widget with the C# compiler built into Windows (no SDK needed):
  `powershell -ExecutionPolicy Bypass -File build.ps1` → `dist\JamaatHush.exe`.
- Run the tests: `dotnet test tests/JamaatHush.Tests` (needs the .NET 10 SDK).
- Run the server locally: `cd server` then follow `server/README.md` (`npm install`, `.dev.vars`,
  `npm run dev` → http://127.0.0.1:8787).
- Widget command-line switches: `--data-dir <folder>` (use another data folder),
  `--test-now "yyyy-MM-dd HH:mm:ss"` (fake clock for testing), `--restore-volume` (put back a saved
  volume and exit).

## License

MIT - see [LICENSE](LICENSE).
