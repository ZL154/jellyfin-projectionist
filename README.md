<p align="center">
  <img alt="projectionist-banner" src="https://raw.githubusercontent.com/ZL154/jellyfin-projectionist/main/docs/logo/logo-banner.png" />
</p>

```text
██████╗ ██████╗  ██████╗      ██╗███████╗ ██████╗████████╗██╗ ██████╗ ███╗   ██╗██╗███████╗████████╗
██╔══██╗██╔══██╗██╔═══██╗     ██║██╔════╝██╔════╝╚══██╔══╝██║██╔═══██╗████╗  ██║██║██╔════╝╚══██╔══╝
██████╔╝██████╔╝██║   ██║     ██║█████╗  ██║        ██║   ██║██║   ██║██╔██╗ ██║██║███████╗   ██║
██╔═══╝ ██╔══██╗██║   ██║██   ██║██╔══╝  ██║        ██║   ██║██║   ██║██║╚██╗██║██║╚════██║   ██║
██║     ██║  ██║╚██████╔╝╚█████╔╝███████╗╚██████╗   ██║   ██║╚██████╔╝██║ ╚████║██║███████║   ██║
╚═╝     ╚═╝  ╚═╝ ╚═════╝  ╚════╝ ╚══════╝ ╚═════╝   ╚═╝   ╚═╝ ╚═════╝ ╚═╝  ╚═══╝╚═╝╚══════╝   ╚═╝
```

<p align="center">
  <img src="https://img.shields.io/badge/Jellyfin-10.11%20%7C%2012-0b0b0b?style=for-the-badge&labelColor=000000&color=2b2b2b" />
  <img src="https://img.shields.io/badge/Type-Plugin-E50914?style=for-the-badge&labelColor=000000&color=E50914" />
  <img src="https://img.shields.io/badge/System-Prerolls-0b0b0b?style=for-the-badge&labelColor=000000&color=2b2b2b" />
  <img src="https://img.shields.io/badge/Version-1.3.1-0b0b0b?style=for-the-badge&labelColor=000000&color=2b2b2b" />
  <img src="https://img.shields.io/badge/License-MIT-0b0b0b?style=for-the-badge&labelColor=000000&color=2b2b2b" />
</p>

<p align="center">
  <a href="https://github.com/ZL154/jellyfin-projectionist/releases/latest"><img src="https://img.shields.io/github/v/release/ZL154/jellyfin-projectionist?style=for-the-badge&labelColor=000000&color=2b2b2b" /></a>
  <a href="https://github.com/ZL154/jellyfin-projectionist/releases"><img src="https://img.shields.io/github/downloads/ZL154/jellyfin-projectionist/total?style=for-the-badge&labelColor=000000&color=2b2b2b" /></a>
  <a href="https://github.com/ZL154/jellyfin-projectionist/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/ZL154/jellyfin-projectionist/ci.yml?branch=main&style=for-the-badge&labelColor=000000&color=2b2b2b" /></a>
</p>

# 🎬 Projectionist for Jellyfin

A Jellyfin plugin that plays preroll videos before movies **and** TV episodes. Folder-based source — no Jellyfin library required. Custom-designed dark admin UI. Schedules, per-library rules, per-user rules, maturity gating, cooldowns, skippable prerolls, stats dashboard, and a lot more.

> Built because every other Jellyfin preroll plugin either (a) requires you to create a Jellyfin library full of preroll files that then clutters your homepage, or (b) only works for movies. Projectionist solves both.

> ℹ️ Projectionist injects its episode-preroll script via its own ASP.NET middleware, so it works **standalone** in most setups. The optional [FileTransformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin is supported as a fallback in case a reverse proxy or an unusual deployment swallows the inline injection — install it only if episode prerolls don't fire after a hard refresh.

---

## 📑 Table of contents

- [Core features](#-core-features) — source, triggers, smart selection, advanced rules, stats
- [Episode support](#-episode-support)
- [Installation](#️-installation)
- [First-time setup](#-first-time-setup)
- [Sidecar metadata](#-sidecar-metadata-tags-weights-schedules)
- [Screenshots](#-screenshots)
- [How it works](#-how-it-works)
- [Building from source](#-building-from-source)
- [Compatibility](#-compatibility)
- [Support the project](#-support-the-project)
- [License](#-license)

- 🗂️ **Folder-based.** Point at a folder and you're done. We create + manage the hidden Jellyfin library transparently and remove it from every user's home screen automatically.
- 📺 **Episodes too.** A bundled web-client patch is injected into Jellyfin's `index.html` (via Projectionist's own ASP.NET middleware — no extra plugin required for standard installs) and hooks the playback manager so episodes also fetch intros, which the vanilla web client refuses to do.
- 🧠 **Smart selection.** Cooldown so you don't see the same intro on every rewatch. Maturity gating so your edgy ident doesn't play before *Bluey*. Skip-on-resume. First-of-binge for TV. Per-user rules.
- 🎃 **Seasonal / scheduled prerolls.** Drop a `halloween.mp4` and a `xmas.mp4` next to your default — they auto-trigger on the right dates.
- 📊 **Stats.** Per-file + per-user playback counters with a live dashboard, including each clip's share of plays since you added it, so a new preroll can be compared fairly with old ones.
- 🎨 **Custom dark admin UI.** 

---

## 🧩 Core features

### 🗂️ Source

- Folder-based discovery — **no library required**.
- Multiple preroll folders, each with default tags so library rules can target them.
- Optional sidecar metadata: `myfile.mp4.json` next to each video, OR a folder-level `prerolls.json`. Set per-file tags, weight, rating, and schedule.
- 6 video formats supported out of the box (`.mp4 .mkv .mov .webm .avi .m4v`), configurable.

### 🎬 Triggers

- **Movies, TV episodes, music videos** — toggle each independently.
- **TV episodes work** despite Jellyfin's web client only fetching intros for movies natively (we ship a tiny web-client patch).

### 🎲 Selection — 5 strategies

| Mode | Behaviour |
|------|-----------|
| **Random** | Uniform random pick (default) |
| **Sequential** | Round-robin across the pool |
| **Weighted** | Picks in proportion to the `weight` field from sidecar metadata: a clip with weight 2 plays about twice as often as one with weight 1 |
| **Equal Rotation** | Strict per-rule fairness — every file plays equally often |
| **Recency Boost** | Newly-added files get 2× weight for their first week |

### 🧠 Smart selection

- **Skip on resume** — replaying from a partial position skips the intro
- **Maturity gating** — preroll's rating must not exceed the feature's. Stops your R-rated ident from running before a kids' movie
- **Cooldown per item** — don't replay the same preroll for the same movie within N hours (default 12)
- **Per-user rules** — pick "all users", "only these users" (kids profile only?), or "all except these" (admin gets nothing). Click chips to toggle
- **Session modes** — every playback / first of session / once per day / first of binge (don't replay during episodes 2+ of the same series)

### 🎯 Advanced

- **Multiple folders** — add as many as you want; each has default tags
- **Library rules** — match by Jellyfin library name and/or item type, require/exclude tags, or disable per rule. First match wins
- **Series-specific prerolls** — put a `theme-preroll.mp4` (configurable name) in a show's `extras` folder (`Show/extras/theme-preroll.mp4`) and rescan. Overrides global selection for that show. A file left loose in the show folder still works but Jellyfin also lists it as an episode
- **Trailer mode** — chain N local trailers from the feature's own metadata before it plays. Cinema-style "and now our feature presentation"
- **Skippable prerolls** — skip-button overlay during preroll playback with a configurable min-seconds delay
- **Feature preload** — best-effort web-client warmup that prepares Jellyfin playback info for the movie or episode while prerolls are running
- **Opt-outs** — "never preroll this": pick movies, whole series or single episodes from a built-in library browser (or paste a GUID). A series entry covers every episode under it
- **Genre rules** — library rules can match on the feature's genres
- **Post-rolls** — a separate folder of outros that play after the feature ends
- **Coming-soon trailer** — prepend a trailer from a movie the viewer hasn't watched yet
- **Loudness check** — ffmpeg `volumedetect` flags prerolls that are much louder or quieter than the rest
- **Binge-friendly episodes** — when the next episode auto-plays, it gets its own preroll too
- **Native-app episodes** — optional server-side splicing gives Android TV / iOS / Roku episode prerolls too, with subtitles, resume and intro markers kept in sync

### 📊 Stats

- Per-file playback counts + last-played timestamps
- **Share since added:** each clip's percentage of all preroll plays since it appeared in the folder, next to the even share (100% / number of clips). Lifetime totals favour clips that have been around for months, so this is the number to look at when a new preroll seems to play less. It's counted from v1.3.1 onwards
- Per-user playback counts
- Skip rate + average seconds-before-skip per preroll
- Persisted to `<jellyfin>/data/plugins/configurations/Projectionist.stats.json` so it survives restarts
- Reset button

### ▶️ Preview

- Every clip in the admin page has a **Preview** button. The clip streams straight into the player (seeking works), and stops when you close it, press Esc or leave the page

### ✅ Validation

- One-click sanity check of your configuration. Tells you exactly what's missing and how to fix it ("hidden library not set up", "no preroll files found", "all content types disabled", etc.)

### 🙈 Hidden internal library

Jellyfin's player only streams files registered as library items. Projectionist creates a library called **Projectionist Prerolls** for your configured preroll folders, hides it from every user via per-user policy preferences (`MyMediaExcludes`, `LatestItemExcludes`, `OrderedViews`), and uses it internally for playback. You should never see it in the UI — and if you do, click "Set up library" again to re-apply the hide.

---

## 📺 Episode support 

Jellyfin's web/desktop/TV clients hard-code intro fetching to `Type === 'Movie'` only. Episodes never call `/Items/{id}/Intros`, so any plugin that just implements `IIntroProvider` can't do anything for episode playback.

Projectionist works around this with a small JavaScript hook that monkey-patches `playbackManager.play()`. When the user plays an episode, the hook fetches `/Items/{episodeId}/Intros` itself and prepends the result to the play options. The script is injected into Jellyfin's `index.html` via two parallel paths — an in-process ASP.NET `IStartupFilter` middleware AND a registration with the FileTransformation plugin (whichever fires first wins).

### Native apps (Android TV, iOS, Roku, …) — v1.3.0+

Native apps never load that script, so for them Projectionist puts the preroll **inside the episode's stream** on the server. Turn it on under **Episodes in native apps**:

| Setting | What happens |
|---------|--------------|
| **Off** (default) | Native apps play episodes without prerolls. Movies still get them. |
| **Only when already streamed as HLS** | If Jellyfin is already streaming the episode as HLS (the app can't play the file directly), the preroll is spliced in. Nothing else changes. |
| **Always** | For episodes that get a preroll, direct play is switched off so Jellyfin streams HLS. Video and audio are **copied** where the app supports them (a remux, not a transcode). Episodes without a preroll are untouched. Only done for file types Jellyfin knows the keyframes of — `.mkv` by default (Dashboard → Playback → Transcoding, *Allow on-demand keyframe extraction* list); other files still get a preroll whenever Jellyfin streams them as HLS anyway. |

How it stays correct:

- The preroll is converted once to **the episode's own format** (H.264/HEVC, AAC/AC3/E-AC3/MP3, TS or fMP4, resolution, frame rate) and cached, so the stream never switches codec mid-way.
- **External subtitles** are shifted by the preroll length, **progress reports** have it taken off (resume points and "watched" stay right), and **intro/credits markers** are shifted for that app.
- Why `.mkv` only for "Always": when Jellyfin *copies* the video it can only cut the stream at keyframes, and it only knows where those are for the file types on that list. For other files it guesses 6-second pieces; with the ~10-second keyframe spacing many encodes use, it restarts the stream partway and apps like Android TV hang for a while at the end of the episode. That happens with or without Projectionist, so it won't push a file that direct-plays fine into it.
- Cosmetic: apps label the seek bar with the episode's own length, so while the preroll plays the clock already counts (e.g. "0:05 / 0:30" during a 6-second preroll) and ends that many seconds past the runtime. Resume points and "watched" are unaffected.
- Anything it can't do safely plays exactly as before: resumed episodes, HDR episodes, subtitles carried inside the HLS stream, unsupported codecs. If the first conversion of a clip takes longer than the configured wait, that episode starts without a preroll and the clip is ready next time.

---

## 🛠️ Installation

> ### ℹ️ Projectionist works standalone — FileTransformation is an optional fallback
>
> Jellyfin's web client only natively fetches intros for movies. Projectionist ships a small JavaScript hook that adds the same behaviour for episodes, and injects it into Jellyfin's `index.html` via its own ASP.NET middleware (`IStartupFilter`). This works out of the box in standard Jellyfin installs.
>
> **Install FileTransformation only as a fallback** if episode prerolls don't fire after a hard refresh — usually a sign that a reverse proxy is caching `index.html` or otherwise swallowing the inline injection. Projectionist autodetects FileTransformation at runtime and will use it as a second injection path if present.
>
> To install the optional fallback:
>
> 1. Dashboard → Plugins → Repositories → **+**
> 2. Paste: `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`
> 3. Save → Catalog → install **File Transformation** → Restart

### Plugin repository (recommended)

One-click install + auto-updates. Add this URL to **Dashboard → Plugins → Repositories**:

```
https://raw.githubusercontent.com/ZL154/jellyfin-projectionist/main/manifest.json
```

Then:

1. Dashboard → Plugins → Repositories → **+** (top-right)
2. **Repository Name:** anything (e.g. `Projectionist`)
3. **Repository URL:** paste the URL above
4. **Save**
5. Switch to the **Catalog** tab → find **Projectionist** under General → Install
6. Restart Jellyfin when prompted
7. Dashboard → Plugins → Projectionist → configure

### Manual install

1. Download the zip for your Jellyfin version from the [latest release](https://github.com/ZL154/jellyfin-projectionist/releases/latest):

   | Your Jellyfin | Download |
   |---------------|----------|
   | 12.x | [`projectionist_1.3.1.1.zip`](https://github.com/ZL154/jellyfin-projectionist/releases/latest/download/projectionist_1.3.1.1.zip) |
   | 10.11.x | [`projectionist_1.3.1.0.zip`](https://github.com/ZL154/jellyfin-projectionist/releases/latest/download/projectionist_1.3.1.0.zip) |

   Jellyfin won't load the wrong one, so check your version under **Dashboard → About** first.
2. Extract it into your Jellyfin plugins directory. The zip already contains the folder, so you end up with:
   - **Docker:** `<config-volume>/plugins/Projectionist_1.3.1.0/` (or `_1.3.1.1/`)
   - **Bare metal:** `<jellyfin-data>/plugins/Projectionist_1.3.1.0/` (or `_1.3.1.1/`)

   Remove any older `Projectionist_*` folder so only one version is loaded.
3. Restart Jellyfin.
4. Dashboard → Plugins → Projectionist → configure.

---

## 🚀 First-time setup

1. **Drop your preroll videos** in any folder Jellyfin can read.
2. **Open Projectionist settings** → set the **Preroll folder path** → click **Save path**.
3. Scroll to the **Internal Library** card → click **Set up library**. This creates the hidden Jellyfin library at your folder, scans it, and applies the hide to every user. Wait for the status pill to flip to **Library OK**.
4. Pick which content types should trigger a preroll (Movies, TV episodes, etc.).
5. Save.
6. Play any movie — preroll plays. Play any episode — preroll plays. Open the dev console and you should see `[Projectionist] queueing N preroll(s) before episode <name>` for episodes.

---

## 📝 Sidecar metadata (tags, weights, schedules)

Drop `myfile.mp4.json` next to a video to override its discovery defaults:

```json
{
  "tags": ["halloween", "spooky"],
  "weight": 2.0,
  "rating": "PG-13",
  "schedule": {
    "months": [10],
    "dateRange": "10-15..10-31"
  }
}
```

Or use a single folder-level `prerolls.json`:

```json
{
  "halloween.mp4": {
    "tags": ["halloween"],
    "schedule": { "months": [10] }
  },
  "xmas.mp4": {
    "tags": ["xmas"],
    "schedule": { "dateRange": "12-15..12-31" }
  },
  "anime-default.mp4": {
    "tags": ["anime"],
    "weight": 1.5
  }
}
```

Then add a library rule in the UI: `Library Name = "Anime"` → `RequireTags = anime`. Done — your anime library uses anime-tagged prerolls.

### Schedule shape

```ts
type ScheduleRule = {
  months?: number[];          // 1-12
  daysOfWeek?: number[];      // 0=Sunday .. 6=Saturday
  startHour?: number;         // 0-23 inclusive
  endHour?: number;           // 0-24 exclusive
  dateRange?: string;         // "MM-DD..MM-DD" (handles year-wrap)
};
```

---

## 📷 Screenshots

### Source + Internal Library

![Source and Library](docs/screenshots/01-source-and-library.png)

### Playback Rules

![Triggers and selection](docs/screenshots/02-playback-rules.png)

### Smart Selection

![Smart rules](docs/screenshots/03-smart-selection.png)

### Advanced — Folders, Library rules, Series, Trailer mode

![Advanced](docs/screenshots/04-advanced.png)

### Skippable, Filters, Stats

![Skippable + filters + stats](docs/screenshots/05-skippable-filters-stats.png)

### Validation

![Configuration check](docs/screenshots/06-validation.png)

---

## 🔧 How it works

The plugin implements `MediaBrowser.Controller.Library.IIntroProvider` — Jellyfin's official "play this before that" hook. When playback starts, Jellyfin asks every registered `IIntroProvider` for items to play first.

For movies that's the whole story. The provider:

1. Checks the requested item's content type against the enabled-content-type config
2. Checks per-user inclusion / exclusion
3. Checks resume position (if enabled, skip if resuming)
4. Checks session mode (FirstOfSession / OncePerDay / FirstOfBinge)
5. Looks for a per-series preroll if the feature is an episode and `EnableSeriesPrerolls` is on (in the show's `extras` / `other` folder, then the show folder itself). That clip is already in your TV library, so it's handed over under its own library id
6. Otherwise discovers candidates from all configured folders, applies schedule + maturity + tag + cooldown filters
7. Picks N according to the selection mode
8. (Optional) prepends N local trailers
9. Resolves each pick via the hidden library to get a real `BaseItem.Id` (required for `MediaSourceInfo` lookup). A clip that isn't a library item yet (folder not scanned) is skipped with a warning rather than handed over, because Jellyfin silently drops intros it can't find
10. Optionally warms the feature's Jellyfin playback info in the web client while prerolls are running
11. Records cooldown, stats, session bookkeeping

For **episodes**, jellyfin-web (browsers, Jellyfin Media Player) never asks for intros, so the bundled JavaScript hook calls the same endpoint client-side. Native apps don't run that script; for them the preroll is spliced into the episode's HLS stream on the server (opt-in, see [Native apps](#native-apps-android-tv-ios-roku--v130)).

The hidden internal library exists because Jellyfin's player resolves `MediaSourceInfo` via `BaseItem.Id` — a path-only intro returns successfully but silently fails to stream. The library gives our prerolls real `BaseItem` IDs without the user having to manage a Jellyfin library themselves.

---

## 🏗️ Building from source

Requires the .NET 9 **and** .NET 10 SDKs — one source tree builds two plugins:

| Target | Jellyfin | Package version | targetAbi |
|--------|----------|-----------------|-----------|
| `net9.0` | 10.11.x | `X.Y.Z.0` | `10.11.0.0` |
| `net10.0` | 12.x | `X.Y.Z.1` | `12.0.0.0` |

```bash
git clone https://github.com/ZL154/jellyfin-projectionist
cd jellyfin-projectionist
dotnet build Projectionist.sln -c Release
dotnet test Projectionist.sln -c Release --no-build
# DLLs: src/Projectionist/bin/Release/{net9.0,net10.0}/Jellyfin.Plugin.Projectionist.dll
```

Or use the bundled PowerShell build script, which produces both release zips (with a per-package `meta.json`) and prints their MD5s for `manifest.json`:

```powershell
./build/build.ps1
# Produces: build-output/projectionist_<X.Y.Z>.0.zip  (Jellyfin 10.11)
#           build-output/projectionist_<X.Y.Z>.1.zip  (Jellyfin 12)
```

---

## 📋 Compatibility

| Jellyfin | Status | Notes |
|----------|--------|-------|
| 12.x | ✅ supported (v1.3.0+) | Separate .NET 10 build (`X.Y.Z.1`). The plugin catalog picks it automatically. |
| 10.11.11+ | ✅ supported (v1.3.0+) | These versions compress `index.html`; v1.3.0 fixes the "failed to decode" blank web UI ([#7](https://github.com/ZL154/jellyfin-projectionist/issues/7)). |
| 10.11.9 - 10.11.10 | ✅ supported (v1.1.1+) | Plugin includes an ABI shim for the removal of IUserManager.Users from the interface. |
| 10.11.0 - 10.11.8 | ✅ supported | Original target ABI. |
| 10.10.x | ❌ not supported | |

**Zero hard dependencies.** Both movie and episode prerolls work out of the box on standard Jellyfin installs (Projectionist injects its episode hook via its own ASP.NET middleware).

If episode prerolls don't fire on your setup — usually because a reverse proxy is caching `index.html` — install [FileTransformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) as a fallback. Add this manifest URL to **Dashboard → Plugins → Repositories** and install **File Transformation** from the catalog:

```
https://www.iamparadox.dev/jellyfin/plugins/manifest.json
```

Projectionist autodetects FileTransformation at runtime and uses it as a second injection path when present.


---

## 🤔 Why FileTransformation? (you probably don't need it)

Projectionist ships its OWN in-process injection via an ASP.NET IStartupFilter middleware. This works out of the box in standard Jellyfin installs. The FileTransformation plugin is an OPTIONAL fallback — install it only if episode prerolls don't fire on your setup, usually a sign that a reverse proxy is caching index.html.

---

## ❓ FAQ & Known limitations

### Does this work on Android TV / Roku / iOS native apps?

Movie prerolls — yes (server-side IIntroProvider). Episode prerolls — yes since v1.3.0, once you turn on **Episodes in native apps** (see [Native apps](#native-apps-android-tv-ios-roku--v130)). It's off by default because "Always" switches those episodes from direct play to an HLS remux.

With it off, the server doesn't hand episode intros to native apps at all. Some apps used to try playing them and flashed a "Playback Error" before the episode started.

### Does it slow down playback start?

Slightly — a few hundred milliseconds added by discovery + selection + media-source resolution. Enable Feature Preload (Warm or Hot) to mask most of that latency.

### The web UI is blank / "failed to decode" after installing.

That's Jellyfin 10.11.11+ and 12 serving a compressed `index.html`, which older Projectionist versions couldn't handle ([#7](https://github.com/ZL154/jellyfin-projectionist/issues/7)). Update to v1.3.0, restart Jellyfin, then hard-refresh the browser (Ctrl+F5).

### My per-series preroll never plays, or shows up as an episode / in "Up Next".

Before v1.3.0, per-series prerolls were logged and counted as played but never actually played ([#8](https://github.com/ZL154/jellyfin-projectionist/issues/8)). Update, then put the clip in an `extras` folder inside the show and rescan the TV library:

```
Supernatural/
  extras/
    theme-preroll.mkv
  Season 1/
```

Jellyfin lists any loose video in a show's folder as an episode; inside `extras/` it's a show extra instead. The file name must match **Series preroll filename** in the settings (default `theme-preroll`).

### My preroll plays but the skip button never shows.

Fixed in v1.3.0 (it was part of the never-published v1.2.0). Update.

### The "Projectionist Prerolls" library is showing in my home view.

Click "Set up library" in plugin settings to re-apply the per-user hide. Some Jellyfin upgrades reset user preferences; HideOnStartupService re-applies the hide ~8 seconds after plugin load. Hard-refresh the web client to see it.

### A preroll I added recently hardly ever plays.

Check its **share since added** on the Stats card rather than the play count. Lifetime counts keep growing for clips that have been in the folder longer, and if your server got quieter since you added the new one, it will look far behind even when it's getting its fair share. In Random mode every clip has the same chance; v1.3.1 was tested with 2,000 picks across 8 clips, and each got between 11.5% and 13.8%.

If one clip really is under its even share, check its sidecar metadata: a `rating` above the feature's rating (with maturity gating on), a `schedule`, a lower `weight` in Weighted mode, or library-rule tags can all keep it out.

### Prerolls take a few seconds to start for people watching outside my network.

That's usually Jellyfin's **Internet streaming bitrate limit** (Dashboard → Playback → Streaming). Any preroll above the limit gets transcoded before it plays, which adds a few seconds of black screen to a clip that's only a few seconds long. Encode prerolls below the limit (for example 1080p at 6-7 Mbps for an 8 Mbps limit) and they'll play directly.

### Does this interfere with Intro Skipper or similar?

No. They hook chapter detection; we hook the intro-list provider. Tested together in production.

---

## ❤ Support the project

Projectionist for Jellyfin is built and maintained in my spare time. If it's making your server feel more polished and you'd like to support ongoing development, any of these means a lot:

- ⭐ **Star this repo** — it's free and helps others find it
- 💖 **[Sponsor on GitHub](https://github.com/sponsors/ZL154)** — one-off or monthly, every dollar reaches the project
- ☕ **[Buy me a coffee on Ko-fi](https://ko-fi.com/zl154)** — one-off tips

Not expected, just appreciated. Issue reports and clear bug reports are equally valuable.

---

## 📜 License

MIT — see [LICENSE](LICENSE).
