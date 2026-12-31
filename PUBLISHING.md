# Publishing source on GitHub

Generate a clean source archive:

```powershell
powershell -NoProfile -File src/Export-GitHub.ps1
```

Extract `dist/OptiScaler-Tools-GitHub-source.zip` into a new repository. The archive contains an explicit allowlist of source, build/test scripts, assets, fixtures, design documents and an example configuration. It excludes local game paths/configuration, credentials, user profiles, caches, prepared packages, logs, development binaries and captures. Its SHA-256 manifest allows integrity checks. Review repository contents before publishing.

Build on Windows with .NET Framework 4.x/WPF:

```powershell
powershell -NoProfile -File src/Build.ps1
```

The build runs self-tests. A Windows GitHub Actions workflow repeats this and provides the executable as an artifact. Keep binaries in Releases rather than source history. Copy `OptiScaler-Tools.example.toml` to `OptiScaler-Tools.toml` for local configuration. The design guide is included locally; no personal global folder is required to read it.

The app is a separate OptiScaler helper. Third-party runtime DLLs are not included in the source archive: supply the components listed in README before preparing/installing packages. Do not redistribute them under an assumed license. The author must choose a license for the app before claiming that others can freely reuse its source; no license grant is invented by this export.

## Storage

- `source/`: locally supplied DLLs and download state; excluded from the source archive except explicitly allowed source assets/fixtures.
- `output/`: prepared nightly packages and local logs; excluded from Git. Old prepared packages remain available and are not automatically removed; Settings → Delete old files / Optimize storage remove superseded nightlies on request.
- Path Tracing packages (`cp2077_rrfork/output/`, `output/path-tracing/`): *Optimize storage* removes those no registered game uses, keeping the newest package for each set of supported games. If the installed-games list cannot be read, every package is kept. Build folders of the port (for example `cp2077_rrfork/.build/`) are never touched by the app.
- `output/.logs/usage/`: local usage journal (monthly JSONL, about 180 days) and `usage-report.md`; never uploaded. Disable with `app.usage_log = false`. See `docs/USAGE-LOGS.md`.
- `work/`, captures, test profiles and `dist/`: local development artifacts, excluded from Git.
- User profile: installed-game data, chosen artwork and rollback data are retained.
- Disposable `preview-*.png` thumbnails: files older than 30 days or beyond a 128 MiB cache target are removed when opening a gallery, preserving current gallery candidates. Originals, selected game artwork, credentials and backups are never part of this cleanup. Protected candidates may temporarily exceed the target.

The source ZIP is intended for publishing source, not as a complete OptiScaler runtime payload or a backup of personal installations. Publishing/uploading the repository is a separate action.

## Releases and in-app updates

The app updates itself from the **latest** GitHub release of `luismarcondesmed-art/OptiScaler-Tools` (*Update app* in the top bar, Settings → *Check for updates*, or `OptiScaler-Tools.exe --app-update`). A release is offered only when:

- its tag is a version such as `v2.1.0` (date tags like `v2026.10.22` are ignored);
- it has an asset named exactly `OptiScaler-Tools.exe` with a SHA-256 digest (GitHub computes it for uploaded assets);
- the downloaded file's AssemblyTitle is `OptiScaler Tools` and its version equals the tag.

Release checklist:

1. Bump `src/Core/AssemblyInfo.cs`, run `src/Build.ps1` (self-tests) and the `--ui-test` suite.
2. Build the installer: `powershell -NoProfile -File src/Build-Setup.ps1` → `dist/OptiScaler-Tools-<version>-Setup.exe` (version read from the app).
3. Create the release with tag `v<version>` and upload `OptiScaler-Tools.exe`, the setup, the portable ZIP and `SHA256SUMS.txt`.

The installer installs per user to `%LOCALAPPDATA%\OptiScaler Tools` (or the folder of a previous installation), keeps `OptiScaler-Tools.toml`, `source/` and `output/`, and supports `--silent [--dir PATH] [--no-shortcuts]`. An installed copy has its own `source/` and `output/` folders, separate from a portable copy.
