# Changelog

## v1.0.4

### Improvements

- **Today's Jamaat is shown for every prayer.** The Settings window's prayer table and the web
  settings page both have a new **Today's Jamaat** column that shows the Jamaat time the app will
  use today for each prayer - rounded rules as well as fixed times. Fixed times are tagged `fixed`,
  Friday Dhuhr is tagged `Jumu'ah`, and disabled prayers are greyed out with `(off)`. On the web
  page the column also shows each prayer's waqt and how the time was made (auto rule / fixed time /
  Jumu'ah), updates live as you change the city, method or rules, and has a "Today in <city> - <date>"
  line above the table. The prayer calculation was ported to JavaScript so the preview matches the
  widget exactly.
- **Smoother rounded corners on the widget.** The normal and red alert views now use the native
  Windows 11 rounded corners (DWM window corner preference) instead of a clipped window region, so
  the corners are as smooth as the LinkDropWidget sibling. Older Windows versions keep the region
  fallback.
- **Web settings page: the sign-in card now disappears after sign-in.** Its CSS `display: grid`
  overrode the `hidden` attribute and left the passphrase box on screen above the settings.
- **README:** the deployed sync server / web settings page address
  `https://jamaathush.itdesk-791.workers.dev/` is documented.

## Sync server

- **Deploying from the repository root now works.** Cloudflare's Deploy to Cloudflare button and
  Workers Builds run `wrangler deploy` at the root of the repository; there was no `wrangler.toml`
  there (the Worker lived only in `server/`), so the build stopped with "Could not detect a
  directory containing static files (e.g. html, css and js) for the project". Added a root
  `wrangler.toml` (Worker `server/worker.js`, assets `server/public`, D1 `jamaathush`, migrations
  `server/migrations`) and a root `package.json` (`deploy`, `db:migrate`, `PASSPHRASE` binding
  prompt). The `server/` folder still deploys on its own as before.
- **The Worker creates its table on a fresh database.** On the first API call it runs
  `CREATE TABLE IF NOT EXISTS settings` and inserts the default `doc` row, so a first deploy works
  even when the migration command was skipped.

## v1.0.3

Fixes after testing v1.0.2 on a live PC.

### Bug fixes

- **Actions during Test mode no longer leak into the real day.** Pressing **Enable sound** on the
  red widget during a test stored a "paused" flag for that prayer's real date (`state.json`), so
  after stopping the test the widget skipped the real Dhuhr and showed Asr. Enable sound, Skip
  today and Extend 10 min made under test mode now stay in memory only and are dropped when test
  mode is stopped (events made in test mode are marked `[test mode]` in the log).
- **Rounded corners in the red alert view.** The window itself is now clipped to the rounded card,
  so the corners are see-through on any wallpaper instead of showing the dark widget background.
  (The normal and toast views get the same clean rounded edge.)

## v1.0.2

Follow-up fix after v1.0.1 was installed on a live PC.

### Bug fixes

- **Ticking "Test mode" directly now starts a real test.** v1.0.1's "Test next silence now"
  button jumped into a silence window, but ticking the Test mode checkbox by itself still saved
  the current clock time, which is usually outside every window - so Save showed the normal widget
  with the TEST MODE header and nothing turned red or muted. Now ticking Test mode jumps the test
  time to the start of the next enabled prayer's silence window (unless the chosen time is already
  inside one), and a line under the picker says whether a silence is active at the chosen time
  ("At 1:00 PM Dhuhr silence is active. Press Save: the widget turns red and this PC is muted.").
- **Far-off fixed times are flagged.** If an enabled prayer has a fixed time more than 3 hours away
  from its waqt (for example a Dhuhr fixed time left at 1:05 AM), Settings shows an orange warning
  next to Save naming the prayer and its waqt, so the cause of a "missing" next Jamaat is visible
  at a glance.

## v1.0.1

Fixes reported after installing v1.0.0 on a live PC.

### Bug fixes

- **Fixed time is now a clock picker, not a text box.** v1.0.0 took the fixed time as typed
  `HH:mm` text. Typing `1:05` for Dhuhr was read as 1:05 AM, which pushed Dhuhr's silence window
  into the early morning; the widget then correctly (but confusingly) showed Asr 4:00 PM as the
  next Jamaat. Fixed times and Friday Jumu'ah now use a 12-hour AM/PM picker with a checkbox
  (ticked = use this exact time, unticked = use the rounding rule), so a wrong AM/PM cannot be
  typed by accident.
- **Test mode now does what it says.** The old test mode defaulted to the current time, which was
  usually outside any silence window, so pressing Save changed nothing. There is now a
  **Test next silence now** button that jumps to the start of the next enabled prayer's silence
  window; pressing **Save** turns the widget red and mutes the PC at once. A status line explains
  the next step, and **Stop test mode** + **Save** returns to the real clock.
- **Status dot is always visible.** In single-PC mode the widget now shows the grey dot
  (previously the dot was only drawn in sync mode).

### Improvements

- **Pin button on the widget** keeps it on top of all windows (also in the tray menu). The pin is
  highlighted when on and the choice is remembered.
- **Gear button and right-click on the widget** open Settings (PIN) and the same menu as the tray
  icon, so everything is reachable from the widget itself.
- **Web settings page link everywhere it is useful:** a **Open web settings page** button in
  Settings (sync section), an **Open web page** button in Sync setup, and a permanent tray menu
  item. The configured web address is shown in Settings.
- **First-run tip** on the widget pointing to right-click / tray / gear, shown once.
- README and screenshot updated for the new widget layout and test-mode flow.

## v1.0.0

- First release: automatic prayer and Jamaat times (64 BD districts, Adhan-port astronomy,
  calculation method, Asr school, Friday Jumu'ah), per-prayer overrides (fixed time, +/- minutes,
  rounding step, silence minutes), safe volume mute/restore via Core Audio with snapshot file and
  `--restore-volume` recovery, Enable sound / Extend 10 min / Skip today, PIN-gated Settings and
  Quit, single-PC or Cloudflare Worker + D1 sync with web settings page, one-line installer.
