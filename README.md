# OptiScaler Tools

A portable Windows app for preparing OptiScaler nightlies, installing them into a selected game, and editing OptiScaler.ini. Open **OptiScaler-Tools.exe** to start.

## Interface

The WPF interface follows Windows 11: native Mica behind the top bar and the game list, opaque content, Segoe Fluent icons, and one accent colour taken from **Windows Settings → Personalization → Colors** (adjusted when needed so it stays readable).

The pages are at the top, in the window's title bar, with **Settings** on the right. On **Games**, the list of games is on the left and the selected game takes the rest; `Ctrl+B` hides or shows the list. The other pages use the full width.

- **Games** (`Alt+1`) — every game with OptiScaler and its state. An arrow marks a game with an update. The filter button shows only games with updates or that need attention, and sorts by name or last update. **⋯** has *Scan for games again*, *Import installed game* and *Remove missing games*. Right-click a game, or press `Shift+F10`, for its commands; **Manage** has the same ones.
- **Add a game** (`Alt+3`, or the button under the list) — choose the game executable and press **Install**. Package version, OptiPatcher and load method are under **Advanced options**; the defaults are the recommended ones.
- **Changelog** (`Alt+6`) — what changed in each OptiScaler nightly, in plain sentences, with filters, search and the version each game uses. It also says how many versions your games are behind and updates them.
- **INI editor** (`Alt+4`) — every `OptiScaler.ini` setting, for an **Installed game** or for the **Package defaults**. It opens on the game selected in Games.
- **Activity** (`Alt+5`) — what the app did, with filters and saved sessions.
- **Settings** — app updates, theme, startup, SteamGridDB, storage and advanced tools.

- **Components** — the prepared OptiScaler nightly, Streamline and DLSS Enabler. Installing or updating a game prepares the newest nightly automatically, so this page is not in the top bar: open it from **Settings → Startup & downloads → Components** or with `Alt+2`.

The grouping follows OptiScaler's own upscaling and frame-generation input/output concepts. This is a separate application, not an official OptiScaler manager.

References used for the design and settings:

- https://github.com/optiscaler/OptiScaler
- https://github.com/optiscaler/OptiScaler/blob/master/OptiScaler.ini
- https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ne-dwmapi-dwm_systembackdrop_type
- https://learn.microsoft.com/en-us/windows/apps/design/style/mica

### Backdrop

The app requests native Mica (`DWMWA_SYSTEMBACKDROP_TYPE`) in the current theme. Only the top bar and the game list show it; pages, cards, popups and dialogs are opaque, so text always sits on a known colour. In high contrast or when Mica is unavailable, a solid colour is used and the regular Windows title bar stays above the pages. Mica availability and appearance depend on Windows, composition, and the user's system settings.

## Editing an INI

1. Choose **Package defaults** and a prepared nightly, or **Installed game** and a registered game. **Browse** opens the INI beside another application executable. This selection is independent of the Install page.
2. Use **Quick controls** for common options, or **All settings** to edit every setting present in the selected file. Filter by section or search by key, value, or description.
3. Hover over a key or value to read the original multi-line and inline INI comments. Grouped settings share their preceding description. Keys without a description say so. Tooltips stay visible for up to one minute.
4. Use **Save changes** to write the changes. A `.bak` copy preserves the previous file.

Only edited keys are changed, in their own sections. Unrecognized values are shown as **Current: ...** and are retained unless changed. Other settings, comments, inline descriptions, spacing on untouched lines, and sections are preserved. Values entered in All settings synchronize with Quick controls. Searching or switching views retains unsaved changes.

**Reset to defaults** stages all settings defined by the original INI shipped with the selected release, including model, input/output, and spoofing values. The original template is saved before this app applies its profile, at `OptiScaler/OptiScaler-Tools.defaults.ini`, and accompanies game installations. For older managed installations, the editor can use the matching prepared nightly's original template. Reset never borrows defaults from a different release. It keeps custom keys without a known default, changes only the selected file after **Save changes**, and creates a `.bak` backup. If no matching template exists, reset is disabled with an explanation; prepare the matching package or update the managed game first.

**Recommended profile**, under **Models and profiles**, loads the application's built-in recommendations into the editor. It does not write the file until **Save changes** is used. Its defaults are:

| Setting | Predefined value |
| --- | --- |
| Upscaling DX11, DX12, Vulkan | Automatic |
| Frame generation enabled | Automatic |
| FG input | NvngxFG (`nvngxfg`) |
| FG output | FSR FG (`fsrfg`) |
| FG replacement | Combo |
| FSR backend/model and DLSS preset | Automatic |
| GPU spoofing | Automatic |

**Reload** discards staged values after confirmation and reloads the selected file. Under **Models and profiles**, **Saved profile** stages the TOML profile instead of the built-in values; **Save profile** saves the current selections for future packages. An existing INI with custom spoofing switches can be saved directly; choose a named spoofing preset before saving a reusable TOML profile.

The editor explains invalid NvngxFG/XeFG or NvngxFG/DLSSG combinations inline and disables saving until they are corrected. This input requires FSR FG output in the supported nightly. FSR indices, FP8/INT8 support, and DLSS presets still depend on the GPU and installed libraries.

## Folder layout

| Path | Content |
| --- | --- |
| `source/streamline/` | Production Streamline x64 DLLs and integrity manifest |
| `source/dlssenabler/version.dll` | Copied as `OptiScaler/dlss-enabler-headless.dll` |
| `source/amd_files/` | Local AMD/FSR DLLs |
| `source/asi_loader/asiloader.dll` | x64 ASI Loader, installed as `version.dll` in ASI mode |
| `source/.cache/` | Verified downloads and application state |
| `output/<nightly>/` | Prepared nightly packages |
| `output/.logs/` | Readable session logs, JSONL events, and `latest-run.json` |
| `output/.backups/` | Installation backups and transaction records |
| `src/` | C# source, WPF theme, tests, and interface previews |

The previous `plugins`, `dados`, and `pacotes` layouts are migrated without overwriting conflicting files. Legacy on-disk package metadata names remain compatible. Old Portuguese-language session files are archived under `output/.logs/legacy/pre-english/`; they are preserved rather than rewritten as if they were new evidence.

## TOML and CLI

Keep **OptiScaler-Tools.toml** next to the executable. Existing values remain compatible.

```toml
[app]
gui = true
open_output = true
check_updates = true

[game]
executable = 'D:\Games\My Game\Binaries\Win64\Game-Win64-Shipping.exe'
proxy = 'auto'
optipatcher = 'auto'
```

With `app.gui = true`, starting without arguments opens the graphical interface. With `false`, it opens the console and prepares the latest nightly. `--gui` forces the interface. Explicit commands use CLI mode.

With `app.check_updates = true` (the default), the window checks GitHub for the newest nightly when it opens and marks each game that runs an older official nightly as **Update available**. With `false`, nothing is requested at startup; **Check now** on the Changelog page checks on demand. The last known release is cached, so the badge also works offline. Path Tracing installations are flagged only when a newer Path Tracing package for the same game is available. Updating uses that package and never switches to an official nightly by itself, because official nightlies do not include FSR Ray Regeneration. The package selector on the game page also lists the prepared official nightlies, so any game can return to an earlier version.

`proxy` accepts `auto`, `dxgi`, `asi`, or `winmm`. `optipatcher` accepts `auto` or `off`. The `[ini]` values define the default profile used when preparing new packages. The supplied configuration documents every supported key. The parser supports these named tables, quoted strings, booleans, and comments; it is not a general-purpose TOML implementation. Unknown or duplicate keys and invalid values produce `E_CONFIG` with the line number.

In PowerShell, pipe the windowed EXE to `Out-Host` to wait for it:

```powershell
.\OptiScaler-Tools.exe --install --no-open --no-pause | Out-Host
.\OptiScaler-Tools.exe --game 'D:\Games\Game\Game.exe' --proxy auto --no-pause | Out-Host
.\OptiScaler-Tools.exe --streamline --no-pause | Out-Host
.\OptiScaler-Tools.exe --gui
.\OptiScaler-Tools.exe --organize --no-pause | Out-Host
.\OptiScaler-Tools.exe --self-test --no-pause | Out-Host
```

`--force`, `--clear-streamline`, `--menu`, `--dest`, and `--help` are also available. `--dest` changes the workspace base for `source/` and `output/`; the configuration is still read beside the application.

## Preparing and installing

**Update** checks `optiscaler/OptiScaler-nightly`, including pre-releases. Downloads are reused only when the size and the publisher's SHA-256, when provided, match. Large downloads use eight HTTP ranges with a single-connection fallback. ZIP is built in; 7z uses NanaZip, 7-Zip, or Windows tar.

Streamline is fetched from `NVIDIA-RTX/Streamline`. ARM/aarch64, x86/Win32, Linux, macOS, debug, source, and symbol packages are excluded. Only production DLLs directly in `bin/x64` are extracted. The cache is checked against asset identity and per-DLL hashes. A local fallback is reported as a warning; a fallback with known hash mismatches is rejected.

Updating games (**Update**, **Update all** or `--update-all`) also updates DLSS Enabler. The app looks in your Windows Downloads folder for a DLSS Enabler `.dll` or `.zip`, including folders with "enabler" in their name, and uses the newest x64 build if it is newer than `source/dlssenabler/version.dll`. It does not download DLSS Enabler: the official builds are on Nexus Mods and need an account. If you go back to an older version by hand, only something newer than the version you left is applied automatically. The DLL is not digitally signed, so the app checks its product name, version and architecture, not who made it: keep only copies you trust in Downloads. Path Tracing packages keep the files they came with.

The package receives the local DLSS Enabler and AMD files, Streamline, and the selected TOML profile. The previous package is retained if preparation fails. Rebuilding the same nightly regenerates its files; manual modifications in that output folder may be replaced. Other nightly folders are retained.

On the Install page, select the actual Windows x64 game executable and close the game before installing. Automatic mode chooses the first available method:

1. `dxgi.dll`
2. `OptiScaler.asi` plus the ASI Loader as `version.dll`
3. `winmm.dll`

This priority checks file conflicts; it does not launch the game to test compatibility. Files belonging to another mod are kept. If no method is available, installation stops with `E_PROXY_CONFLICT`.

The same **OptiScaler-Tools.exe** runs the built-in installer in a separate background worker process, without prompts or a second executable. It implements the equivalent file operations of the current nightly's `setup_windows.bat`; the BAT is not blindly fed answers.

The built-in installer stages the package, applies the current local files in `source`, verifies each copied file, records versions, and backs up replaced files. On failure it attempts to restore originals and remove new files. Backups and transaction records are retained. The game manifest, `OptiScaler-Tools.install.json`, includes versions, proxy, OptiPatcher status, hashes, and the backup location. When changing proxies, only files still matching the previous managed installation are removed.

OptiPatcher uses a positive executable-name match from the official `dllmain.cpp` checks before downloading the rolling ASI. When installed, `[Plugins] LoadAsiPlugins=true` is set. Unsupported games or unavailable downloads are reported and skipped. Name matching does not validate game-specific launch requirements or prove runtime compatibility.

Source: https://github.com/optiscaler/OptiPatcher

### DLSS Ray Reconstruction plugin

The app does not download a Ray Reconstruction plugin. For larp-more-better, see [Ray Reconstruction on AMD and Intel](#ray-reconstruction-on-amd-and-intel). If you install OtterRR yourself (`OptiScaler/plugins/OtterRR.asi` in the game folder, together with the `OtterRR` folder of its package), installing, updating and removing OptiScaler leave it untouched, and the game page lists it under **Ray Reconstruction plugin**. For Darner on GPUs without an NVIDIA driver, the app also puts NVIDIA's `nvngx_dlssd.dll` in `native\dlss`, which Darner needs to offer Ray Reconstruction, and, when `OtterRR.asi` is installed, beside `native\darner.exe`, where the plugin looks for it. After installing the plugin, close the game and open the app once. A file you put there yourself is kept. The plugin is still yours to install.

The helper does not start the game. On the Install page the default package is **Latest official nightly · prepared automatically**: the newest nightly is downloaded and prepared as part of the installation, so a separate Update step is not required. If GitHub cannot be reached and a prepared package already exists, that package is used and `W_PACKAGE_FALLBACK` is logged. Selecting a specific prepared package installs it as-is without checking online. **Edit OptiScaler.ini** on the Install page opens the game's actual INI directly.

Install, Update, Change proxy, OptiPatcher refresh, and Uninstall check whether any program is running from the game folder before touching files. If one is, the operation stops with `E_GAME_RUNNING` / exit code 50 and nothing is changed; close the game and try again.

### larp-more-better

Select `larp.exe` (in the larp-more-better folder since 0.9, in its `bin` folder before that); the installation also covers `larp-znver5.exe`. The app recognizes this layout and applies its own profile:

- GPU spoofing is turned off. larp-more-better generates shaders for the GPU vendor it detects, so automatic spoofing on AMD or Intel makes it run its NVIDIA paths on the wrong GPU.
- Without an NVIDIA driver, fakenvapi is turned on and its low-latency output is set to LatencyFleX 2. The automatic choice, Anti-Lag 2, held every frame for about 185 ms with frame generation on. If the graphics device is lost, try LatencyFleX 1 (`LowLatencyOutput=2`). The frame-generation adapter also corrects the depth and motion vectors, so a fast car is not drawn a second time on the road beneath it; an empty file named `repeated-car-fix.off` beside `OptiScaler\custom\LmbDlssEnabler\dlssg\nvngx_dlssg.dll` turns that off. larp-more-better uses it only with `LARP_REFLEX = "on"`, shown below.
- DLSS Enabler is offered as the DLSS frame-generation provider (`FGInput=nvngxfg`, `FGNvngxReplacement=LmbDlssEnabler`) when its DLL is in the package. The app installs a small adapter in `OptiScaler\custom\LmbDlssEnabler`, because larp-more-better omits two NGX parameters that DLSS Enabler needs, sends motion vectors in another scale and resets the history only for the first generated frame after a camera cut; its source is in `src/Native`. It is used only if larp-more-better asks for DLSS frame generation.

The profile is applied again on every OptiScaler version, so larp-more-better updates like any other game. Automatic values are corrected and explicit choices are kept, with `W_LMB_SPOOFING` when DXGI spoofing was enabled by hand. When the window opens, the app also corrects automatic values and a missing or old adapter, with a backup, if the game is closed (`LMB_REPAIRED`). `W_LMB_COMPAT` warns when a new version no longer documents an option the profile needs; **Update OptiScaler** can return to an earlier prepared version.

Selecting DLSS in the launcher works only on NVIDIA RTX GPUs. On AMD or Intel, when DLSS Enabler is in the package, installing or updating adds these lines to `lmb.toml` if they are absent. Close the game and its launcher first. This setup is experimental.

```toml
[overrides]
LARP_FG_BACKEND = "fsr"
LARP_FRAME_GENERATOR = "dlss"
LARP_REFLEX = "on"
LARP_UPSCALER = "dittosr"
```

`LARP_UPSCALER = "dittosr"` makes larp-more-better send DLSS upscaling to OptiScaler without GPU spoofing: DittoSR is not installed, so it falls back to DLSS, which OptiScaler answers. It stops working if DittoSR is installed in `bin\dittosr`. Use `"fsr"` to send FSR instead. While these lines are present, the launcher and F10 menu do not change those settings. Without them, select **FSR** in the launcher; `W_LMB_DLSS` is logged while DLSS is selected.

Values already in `lmb.toml` are kept, and the previous file is saved as `lmb.toml.optiscaler-tools.bak`. To opt out, change or delete a line: updates do not add it again. Removing OptiScaler takes back the lines the app added and you did not change.

#### Ray Reconstruction on AMD and Intel

larp-more-better 0.9 runs DLSS Ray Reconstruction only through Streamline, and loads Streamline only when it finds an NVIDIA card. If you install a Ray Reconstruction plugin for OptiScaler yourself (OpenRR's `openrr-amd.asi` or `OtterRR.asi` in `OptiScaler\plugins`, with the other files of its package beside `larp.exe`), installing or updating OptiScaler, or opening the app with the game and launcher closed, also does this:

- installs `OptiScaler\plugins\LmbStreamlineGate.asi`, which adds an NVIDIA entry to the list of cards larp-more-better checks before loading Streamline. The card it renders on keeps its own name and vendor, so shaders are still made for it;
- turns on `StreamlineSpoofing`, which reaches only Streamline's own list of cards;
- sets `LARP_UPSCALER = "dlss-rr"` in `lmb.toml`, with `LARP_STREAMLINE_DIR`, `LARP_DLSS_PATH` and, to keep frame generation on, `LARP_FRAME_GENERATION` with the multiplier chosen in the launcher.

To go back to upscaling only, change `dlss-rr` to `dittosr`; updates keep that. If the plugin is removed, the next installation or app start undoes all of it. `W_LMB_RR` reports a larp-more-better version the library does not recognize. The app does not download these plugins. This was tested outside the game only.

Saving from OptiScaler's own in-game menu writes `SpoofHAGS=auto`, which OptiScaler turns on for this frame-generation input. The app corrects it the next time its window opens or the installation is updated.

### Darner

Select `native\darner.exe`. The `darner.exe` in the folder above only prepares and starts the game, so the app refuses it and names the right file. The app applies its own profile:

- GPU spoofing is turned off. Darner chooses its shader workarounds and prepared pipelines by the GPU vendor it detects.
- Without an NVIDIA driver, DLSS can be selected in Darner (F1) and goes to OptiScaler. The app installs `mods\DarnerDlssInput.dll`, which tells Darner where OptiScaler answers DLSS, and copies NVIDIA's `nvngx_dlss.dll`, `nvngx_dlssg.dll` and `nvngx_dlssd.dll` from the package to `native\dlss` if they are not there.
- With DLSS Enabler in the package, Darner's DLSS frame generation uses it through a small adapter (`FGInput=nvngxfg`, `FGNvngxReplacement=DarnerDlssEnabler`), with up to 4x tested outside the game.
- That adapter also corrects the depth and motion vectors Darner sends, so a fast car is no longer drawn a second time on the road beneath it (plate, bumper and shadow). It costs about 0.2 ms per rendered frame at 3440x1440 on an RX 9070 XT. An empty file named `repeated-car-fix.off` beside the adapter, in `native\OptiScaler\custom\DarnerDlssEnabler\dlssg`, turns it off, also while playing. The idea comes from Darner's own FSR path (GPL-3.0-or-later); the shader is ours.
- `mods\DarnerReflex.dll` makes Darner's Reflex setting available. Darner then holds frames back by its own timing, which does not need NVIDIA. fakenvapi is on with LatencyFleX 1 as output; LatencyFleX 2 lost the graphics device in a test with as many submissions a frame as this game makes.

No executable is changed. Darner reads these libraries from `native\mods`, a folder its updates leave alone, and they find their places by what the code does, not by addresses. They were checked against v2026.12.25.01 and v2026.12.26.01. If a later Darner changes that code, they change nothing and `W_DARNER_MOD` reports it at the next app start.

The profile is applied again on every OptiScaler version. Automatic values are corrected and explicit choices are kept, with `W_DARNER_SPOOFING` when DXGI spoofing was enabled by hand. When the window opens, the app also restores missing or old libraries, with a backup, if the game is closed (`DARNER_REPAIRED`). The app does not edit Darner's own settings: select DLSS as upscaler and as frame generation type in F1. DLSS and 3x frame generation ran in the game on an RX 9070 XT with v2026.12.25.01; Reflex and v2026.12.26.01 have not been tested in the game.

Darner v2026.12.26.01 and later fit the interface to ultrawide displays themselves.

## Games and Update all

larp-more-better and Darner are updated often, by their own updaters. If such an update removed OptiScaler, **Update all** installs it again and keeps the game's saved settings. Other games without an installation are only reported.

**Games** maintains a persistent list of installations managed by this app. Successful installs are added automatically, with the executable path, OptiScaler and Streamline versions, loader, OptiPatcher preference, last update time, and per-game result code. Installations from earlier versions are recovered from successful session logs and the configured game when their installation manifests are still available. **Import installed** adds another existing installation by selecting its game executable and verifying its OptiScaler Tools manifest.

**Update all** checks and prepares the latest nightly once, then updates every registered game in sequence. Each game keeps its installed loader and OptiPatcher preference. Existing INI values, custom sections, and comments are retained; missing settings from the new package are added. Supported OptiPatcher installation may enable `LoadAsiPlugins` as required. Each game receives its own file backup and transaction. Close the games first.

A failed or missing game does not stop later games from updating. Per-game results remain visible, and logs record `BATCH_START`, `BATCH_GAME`, `BATCH_GAME_FAILED`, and `BATCH_COMPLETE`. Partial completion returns `E_BATCH_PARTIAL` / exit code 55. If preparing the new package fails, no game is updated. Games that have moved or lost their manifest remain listed as missing; import the new executable path and remove the obsolete entry.

Each game card shows its status and two labelled actions. The first is the most useful next step for that game: **Locate** when the executable has moved, **Repair** when the installation record or `OptiScaler.ini` is missing or the last operation failed, **Update** when a newer official nightly is available (it runs the update directly and keeps the game's INI, loader, and OptiPatcher preference), and **Configure** otherwise. **Manage** opens the game page. The selected-game panel offers the same next step.

The game page has four tabs:

- **Overview** — a suggested fix when a problem is detected (missing executable, installation record, or INI; a loader changed outside the app; files kept during removal; a failed operation), the current setup (status, OptiScaler and Streamline versions, load method, OptiPatcher, last update), and **Update this game** with the package selector.
- **Configuration** — the game's own `OptiScaler.ini`: upscalers, frame generation, FSR, DLSS preset, and GPU spoofing. **Save configuration** writes only the changed keys, keeps comments and custom sections, and backs up the previous file as `OptiScaler.ini.bak`; **Revert** discards unsaved changes; **All settings…** opens the full editor for that game. Invalid frame-generation combinations cannot be saved. Leaving the tab with unsaved changes asks whether to save them.
- **Installation** — load method (with the loader-repair option), OptiPatcher, **Reinstall**, and **Remove OptiScaler** (with the force-remove option).
- **More** — artwork, game name, SteamGridDB, folders, the full INI editor, and **Forget game**.

Double-click or Enter on a card opens the Overview.

Changing the load method, reinstalling, removing OptiScaler and forgetting a game ask for confirmation first. The dialog names what will change and what is kept; for removals, Cancel has the focus, so Enter does not remove anything.

Preferences in **Settings** are saved as soon as they change; the SteamGridDB key is saved when its field loses focus or the dialog closes, and an empty field keeps the stored key.

Select a game to **Open folder**, **Edit INI**, or **Remove from list**. Removing a game does not delete or uninstall its files; it also prevents history discovery from automatically re-adding it. Explicit import adds it again. The list and its backup are saved locally at `source/.cache/installed-games.json` and `.json.bak`; keep that file when moving the app to another folder. It is excluded from GitHub and portable release packages.

Only **OptiScaler-Tools.exe** is required as an executable. The installation worker always uses this same binary, so updater and installer versions stay matched.

CLI equivalents:

```powershell
.\OptiScaler-Tools.exe --games --no-pause | Out-Host
.\OptiScaler-Tools.exe --update-all --no-open --no-pause | Out-Host
```

## Logs

New application, installer, configuration, and test messages are in English. Common localized Windows file/network errors are presented with English descriptions, HRESULT/native codes, exception types, and stack information.

Each operation has a session ID, timestamp with time-zone offset, level, and event code. A readable `.log` and structured `.jsonl` are written to `output/.logs/`. **latest-run.json** records start/finish, success, warnings, versions, exit code, and the log path. Installer output is also forwarded to the parent UI session.

The log viewer can filter warnings/errors and search event text or codes. Historic sessions can be loaded from the session selector. Previous-language history is retained in the legacy archive.

| Exit code | Meaning |
| --- | --- |
| 0 | Completed; warnings are explicit |
| 10 | Configuration or arguments |
| 20–21 | Network or download integrity |
| 30 | Extraction/package |
| 40 | INI format or incompatible settings |
| 50–51 | Game path or proxy conflict |
| 52 | Permission denied |
| 53 | Copy/source integrity |
| 54 | Installed-games list, import or selection |
| 55 | Batch update completed with failed or missing games |
| 60–61 | Setup or optional patcher binary |
| 1 | Other I/O or unexpected error |

`ROLLBACK_OK` and `E_ROLLBACK` identify rollback results. `W_PATCHER_UNAVAILABLE` identifies an optional patcher problem. A successful copy is not reported as a successful game launch.

## Disk usage

- Files whose SHA-256 already matches the installation are skipped: no overwrite and no redundant backup.
- Original files of 64 KiB or more are stored once, gzip-compressed and addressed by SHA-256, under `output/.backups/.objects/`. Multiple transactions and games reuse the same verified object. Each transaction's `transaction.json` maps original paths to their object hashes in `compressedOriginals`. Keep the object folder together with the transaction folders. Automatic rollback decompresses to a temporary file, checks its SHA-256, then restores it. Smaller originals, including INIs and JSON manifests, remain directly accessible in each backup folder. For manual recovery, a standard gzip tool can extract an object; its destination filename is recorded by the transaction map.
- The Streamline SDK ZIP is removed only after DLL extraction and verification. Valid extracted DLLs are reused on later updates. Repairing damaged DLLs requires downloading the SDK again; this trades archive retention for lower disk use.
- Only the current OptiScaler download archive is retained. Prepared nightlies, game files, the game library, and existing rollback backups are preserved.
- Complete release ZIPs are not generated automatically during builds. The development script and icon source stay under `src/`.

Prepared packages and actual game directories retain independent copies of the DLLs they need; mutable game files are not hard-linked to a shared cache.

## Build and verification

For a source checkout, copy `OptiScaler-Tools.example.toml` to `OptiScaler-Tools.toml` and run `src/Build.ps1`. Compilation and synthetic tests do not require third-party DLLs. To prepare real game packages, place DLSS Enabler at `source/dlssenabler/version.dll`, AMD files in `source/amd_files/`, and the ASI Loader in `source/asi_loader/` when ASI installation is needed. Runtime libraries, downloads, logs, and personal configuration are excluded from version control.

Keep **OptiScaler-Tools.exe**, the TOML, and `source/` together. Runtime DLLs are stored externally once in source instead of also being embedded inside the application. PowerShell is used only for building from source; it is not used to launch or install the app.

`src/Build.ps1` uses the Windows .NET Framework 4.8 compiler, WPF, the embedded theme, and `src/assets/app.ico`, builds one executable, and runs the engine and installer tests. The icon has seven resolutions from 16 to 256 pixels. No Python, browser, SDK, or third-party UI package is required. The executable is unsigned.

`--ui-test` renders every WPF page and verifies the update flow, section-aware editing, full-file editing, rendered text visibility, comment tooltips, search persistence, independent package/application selection, per-target original-default resets, synchronization between views, and inline validation. The engine tests cover architecture selection, cache integrity, TOML, extraction, migration, proxy order, ASI Loader, preserving other mods, rollback, and helper execution against synthetic game folders. API and patcher tests use simulated HTTP responses. These checks do not prove download availability or compatibility inside a running real game.

## Release changes and per-game management (1.4)

Release notes are fetched automatically when the app opens, independently of any prepared package. The app queries the nightly release collection (including pre-releases), selects the newest published downloadable release and displays its complete upstream description with its tag, source and check time. **Check now** on the Changelog page repeats this lightweight request without downloading any archive. The nightlies seen so far (up to 60) are kept in `source/.cache/nightly-changelog.json`, so the changelog also works offline and covers versions GitHub no longer lists first. Network failures are shown explicitly and do not clear saved notes. The display accepts 24-hour and 48-hour summaries, BOM characters, plain no-change messages and other upstream formats. Prepared packages separately retain their own OptiScaler-Tools.changelog.md.

In **Games**, hover over a game card or focus it with the keyboard to reveal its actions; the selected game shows them beside the list. Search filters by name, path or nightly. Each action opens its own screen; Edit .ini opens the selected game in the editor. Double-click opens Manage game. The screens offer **Update game**, **Edit .ini**, **Open folder**, **Update OptiPatcher**, **Remove OptiScaler**, **Forget game**, and a load-method selector with **Change proxy**. Update game checks/prepares the latest nightly and retains that game's settings, proxy and patcher preference. Change proxy uses the current installed binary without a nightly download or changing INI values. Both run off the UI thread, lock the installation and retain transaction backups.

OptiPatcher runs through the built-in installation worker; a visible CMD window is not required. Auto mode follows the official setup's support checks across executable filenames in the selected game folder, downloads the rolling x64 ASI from the official project and sets `[Plugins] LoadAsiPlugins=true`. The exact result is logged and visible in the game's details: installed, unsupported, disabled, unavailable, or retained-local. If checking/downloading fails, a valid existing installed patcher is kept with a warning and ASI loading remains enabled. It does not force the patcher into unsupported games. Use **Update OptiPatcher** on a selected game to retry this independently of a nightly update and enable auto mode for subsequent updates. Recognition is filename-based and does not verify behavior inside a running game.

**Remove OptiScaler** asks for confirmation, processes only paths from the matching managed installation manifest, and backs up every file it removes or restores. It follows the manifest/transaction history in `output/.backups/` to restore pre-install originals, including across updates and proxy changes. Edited INIs are saved in the removal backup. Unrelated files are kept. Modified DLLs are kept with `UNINSTALL_MODIFIED`; an incomplete removal remains in the library with `W_UNINSTALL_MODIFIED` so it can be reviewed. Keep the backup history with the application: invalid/missing backup records stop removal before modifying game files. **Forget game** only removes the library entry and leaves game files untouched. Close the game before any management operation.

Version 1.5 replaces the installation table and fixed bottom toolbar with scrollable game cards. Update, proxy, patcher and removal screens show the selected game and require an explicit action button; opening a screen does not modify game files. Back to games returns to the library. More includes Open folder and Forget game.

## Library appearance (1.6)

The dark interface uses a horizontal navigation bar, a compact game library on the left, and a large selected-game panel with red action accents. Hover, keyboard focus or selection reveals quick actions on each game. The selected-game panel provides Update, Edit .ini, Change proxy, Remove and More. Each management action keeps its dedicated review screen. The Library is the initial page.

Use More > Choose artwork to give a game its own background. One local image is stored per executable under source/artwork/, separately from the EXE and excluded from GitHub. An uncropped original is kept; the UI cover-fits it and fades it into the window behind the text. Without artwork, the panel uses a lightweight gradient and the game icon when available. This is an OptiScaler Tools interface inspired by the supplied references, not an AMD product.

## SteamGridDB backgrounds (1.7)

The selected game automatically downloads a static hero background from SteamGridDB API v2 when an API key is configured. Steam App IDs are detected from steam_appid.txt or the matching Steam appmanifest, including games whose executable is in a nested folder. Other games use an exact normalized title match or one unambiguous full title ending in the executable's normalized name (six characters minimum). Ambiguous results require selection under More > SteamGridDB artwork. That screen provides game search, key configuration and a manual download retry.

The game's background is a full-width band at the top of the content, beside the game list, like a Steam library hero. SteamGridDB heroes are wide (about 3:1), so the art is fitted to the width at its own aspect ratio and native resolution: nothing is cropped, zoomed or blurred, and it keeps its colours. Only its lower edge dissolves into the window material (light or dark). In **Games** the game's name sits where the art fades, with a soft theme-coloured glow for contrast; status and actions follow below. On the game page the same band heads the page behind Back and the name, then gives way to the cards. Pages that are not about one game (Configuration, Activity logs, Components) keep a plain surface, and games without artwork keep a plain information card.

**Choose SteamGridDB background** chooses the game itself too. A **Game** row at the top has a name field, **Search** and a list of SteamGridDB matches. When the game is not matched automatically (no Steam App ID and no single exact title match), pick the right entry there and its artwork loads in place. Applying an image also saves that game match.

The key is stored using Windows DPAPI for the current Windows account in source/.cache/steamgriddb.key. It is excluded from version control and release bundles. STEAMGRIDDB_API_KEY is also supported. No key is embedded in the EXE or sent to the image CDN. When moving to another Windows account, configure its key again through the app.

Hero requests exclude animated, NSFW, humor and epilepsy-tagged images and accept JPEG/PNG. The downloaded file is checked for valid landscape image dimensions and a 12 MB limit. One image is cached per SteamGridDB image ID under source/artwork/, shared by installations that use the same hero. Per-game metadata records the image author and match. Background fetches run without blocking the interface and do not replace a manually chosen background. Errors keep the cached image and are displayed in the library. CLI: OptiScaler-Tools.exe --artwork --no-open --no-pause.

## Universal Windows profile (1.8)

Installed games now share one profile per Windows user at `%APPDATA%/optiscaler_tool/`, independently of the EXE location or selected download workspace. Each game has a readable `<executable-name>-<path-hash>/` folder containing `game.json`, `installation.json`, the latest saved `OptiScaler.ini`, artwork matching metadata and any manually selected background. The suffix prevents different games named Game.exe from colliding. More > Open saved profile opens this folder. INI snapshots update when the editor saves, installations register, and the library refreshes; the active game continues to use the INI beside its executable.

The shared index and its backup live at the profile root; SteamGridDB images live once in `.artwork/`, the protected API credential lives at the profile root, and new rollback transactions and compressed objects live in `.backups/`. This data is shared by app copies on the same Windows account. Nightly downloads, source DLLs and output packages remain in the application workspace.

Legacy game lists, per-game artwork metadata and credentials migrate automatically on launch. Existing rollback folders are moved into a workspace-specific legacy archive when possible and old manifest paths remain resolvable. If a cross-volume move cannot complete, the recorded original workspace remains a fallback and should be retained. Migration does not overwrite a corrupt legacy index, duplicate an existing game, or re-import a game explicitly forgotten from the library. Tests use isolated temporary profiles and never migrate real user backups.

The hero now fits the complete landscape image in a dedicated region at full opacity. Game details sit on a separate opaque dark panel. Gray washes, blur and gradient overlays over the artwork have been removed. Bahnschrift is the primary UI font, with Windows UI font fallbacks.

## Real game titles (1.9)

The library and hero display the game's title instead of its executable filename. Identification uses the matching Steam installation manifest, the previously selected SteamGridDB game, a cached database lookup, and game product metadata. Technical Shipping/Win64 suffixes are stripped only for the final local estimate. Known Steam App IDs can be looked up in SteamGridDB; unresolved games are queried in the background with at most two concurrent name lookups. Ambiguous matches are left for explicit selection rather than assigned an unrelated title.

More > Game name and identification shows the current source, lets you save a custom title, restore automatic identification or select the correct SteamGridDB game. A custom title has priority, including over an online request that finishes later. Titles are cached in the universal game profile and remain available offline. Changing a display name never renames the executable, game folder or profile identity. Updates retain the selected title.

### Keyboard and typography (1.10)

The interface uses Segoe UI Variable / Segoe UI, with 15–16 px body text and larger headings and inputs.

- Tab / Shift+Tab: move focus; arrows: select games and options.
- Enter / Space: activate the focused button. Enter in the SteamGridDB query runs Search.
- / or Ctrl+F: focus search in Games, Changelog, INI editor or Activity. Esc clears a search.
- Ctrl+S: save changes in the INI editor.
- Alt+1 through Alt+6: Games, Components, Add a game, INI editor, Activity, Changelog.
- Esc: return from a game action. F1: show shortcut help.

SteamGridDB results render explicit game titles. The themed selector is verified with a simulated API response; this does not diagnose an unseen network error or screenshot.

## Harbor appearance
The application now uses a neutral Harbor-inspired top bar and solid surfaces. Choose System, Dark or Light in Settings. System follows Windows; manual choices persist. The previous executable is retained under work/OptiScaler-Tools.pre-harbor.exe during development. See docs/design-validation/README.md for verification scope and limitations.

## Source distribution and storage
See PUBLISHING.md for the clean GitHub source export, Windows build workflow and storage policy. Run src/Export-GitHub.ps1 to create a source-only ZIP. Runtime components, prepared nightlies, personal configuration, credentials, logs and development artifacts are excluded. Disposable gallery previews use a 30-day/128 MiB retention target; selected artwork and rollback data are retained.
