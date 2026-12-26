# Releasing Cyanotype 1.0 on GitHub

Draft 1 (2026-12-26), **approved by the user 2026-12-26**. The user's choices (2026-12-26):
- the full history, with the author email rewritten;
- a portable zip with .NET inside;
- all docs kept;
- the first release built by hand, GitHub Actions later.

The repo has been local only until now (CLAUDE.md). This plan covers the steps that make it public and how players install the app.

## 1. How players install

- **One zip per release** on GitHub Releases: `Cyanotype-1.0.0-win-x64.zip`. It holds:
  - `Cyanotype.exe`, self-contained and single-file, with .NET 10 and WPF inside, about 70 MB;
  - `LICENSE.md`;
  - a short `README.txt`: what it is, the unofficial notice, the SmartScreen click, and where settings live.
- **Install:** unzip anywhere, run `Cyanotype.exe`. No installer, no admin rights, nothing else to install. The startup check then finds Factorio, its files and its data, and asks for a library folder.
- **Uninstall:** delete the folder; settings are in `%APPDATA%\Cyanotype`.
- **Update:** download the new zip and replace the exe. Settings and library stay.
- **SmartScreen:** the exe is unsigned, so Windows may show "Windows protected your PC" until the download has a reputation. The README and `README.txt` say: *More info ▸ Run anyway*. Signing is left for later (§6).
- **Requirements:** Windows 10 or 11, 64-bit, and Factorio 2.1 installed. Space Age is optional.

**Build** (`tools/release/make-release.ps1`, dev only):
```
dotnet publish src/Blueprint.App -c Release -r win-x64 --self-contained true
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none
```
It then zips the exe with `LICENSE.md` and `README.txt` into `release/out/`, which git ignores.

**To check before release:**
- WPF and Windows' media player (the speaker's notes) both work from a single-file exe.
- The exe runs on a PC without the .NET SDK. A Windows user account that never had it is enough. Windows Sandbox isn't available on Windows Home.

## 2. Before the push (in the repo)

1. **Version 1.0.0:** `<Version>1.0.0</Version>` in `Blueprint.App.csproj`, shown in About your Factorio as "Cyanotype 1.0.0".
2. **Licence:** add the `Required Notice: Copyright (c) 2026 Brian Pruitt` line PolyForm asks for (the name the user chose). The text of the licence stays unchanged.
3. **README:** `release/repo-README.md` becomes `README.md`. The screenshots go to `docs/screenshots/`, as the rule allows. The download section links to the Releases page, and Getting started takes §1's install steps.
4. **CLAUDE.md:**
   - "Local-only repo" becomes the new rules: a GitHub remote; push only when the user asks; work on branches, merged into `main`.
   - The dev-exe path and the status line are updated.
5. **Branches:** merge `m0-speed-spike` into `main`, which becomes the default. Delete `themes`, which is already merged.
6. **Commit email from now on:** in this repo's git config, the noreply address of §3.

## 3. Rewriting the author email

- **Done on a fresh clone**, never in place. The original repo stays as the backup until the push is checked.
- **The tool** is git's own `filter-branch --env-filter`, which needs nothing installed. It sets `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` to the noreply address (`55466918+stonecodemonkey@users.noreply.github.com`, the account's own) on all 150 commits. Names, dates, messages and files are untouched.
- **New hashes:** every commit gets one. The docs cite old hashes, so the rewrite writes `docs/commit-map.md`, a table of old hash, new hash and subject, committed after the rewrite. History is not edited further.
- **Check:** `git log --format='%ae' | sort -u` shows only the noreply address. The trees of the old and new heads are identical (`git rev-parse HEAD^{tree}` in both).

## 4. Publishing

1. **The user creates the repo** on GitHub: name `cyanotype`, public, empty (no README or licence from GitHub).
   - Description: "A blueprint designer for Factorio that runs outside the game. Unofficial; needs your copy of Factorio."
   - Topics: `factorio`, `factorio-blueprints`, `wpf`, `dotnet`.
2. **Push** the rewritten `main` to it, once the user says to.
3. **Look at it on GitHub before anything else:** the README renders, the images show, the licence is detected, and no file is there that shouldn't be.
4. **Release:**
   - tag `v1.0.0`;
   - a GitHub Release "Cyanotype 1.0.0" with the zip, short notes (what it does, install, SmartScreen, requirements) and a screenshot or two.
5. **Announce:** on release day, the email to Wube (`release/email-to-wube.md`), then the posts on the Factorio forums, r/factorio and the Factorio Discord, linking to the release page.

## 5. Order of work

1. §1's build script and the checks: single file, sounds, a PC without .NET.
2. §2 in the repo; committed.
3. §3 on a fresh clone; checked.
4. The user creates the repo; we push and look (§4.1 to 4.3).
5. The release (§4.4), then the announcements (§4.5): the forum drafts come before this step.

## 6. Later, not for 1.0

- A GitHub Actions workflow that builds the zip on a version tag.
- winget (`winget install Cyanotype`), once a release exists.
- Code signing, for example Azure Trusted Signing, if SmartScreen puts players off.
- An update check in the app: opt-in, since it is a network call.
- Issue templates: bug report (with `errors.log`) and wish.
