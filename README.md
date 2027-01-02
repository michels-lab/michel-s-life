<div align="center">
  <img src="branding/michels_life_app_icon.svg" alt="The Ascent — official Michel's Life mark" width="112" />

# Michel's Life

**Turn everyday progress into a personal adventure.**

An RPG-inspired personal progress system by [Michel Duarte / Michel's Lab](https://github.com/michels-lab).

[![Windows 3.0.247](https://img.shields.io/badge/Windows-3.0.247-155b91)](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.247)
[![Android Direct 0.2.24](https://img.shields.io/badge/Android%20Direct-0.2.24-4f8065)](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.235-android-v0.2.24)
[![License: Personal use](https://img.shields.io/badge/License-Personal%20use-725881)](LICENSE.txt)

**[Download for Windows](https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.247/MichelsLife-Setup-v3.0.247.exe)** · **[Download for Android](https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.235-android-v0.2.24/MichelsLife-Android-Direct-v0.2.24.apk)** · **[All official releases / Todas las releases](https://github.com/michels-lab/michel-s-life-releases/releases)** · [Documentation](#documentation--support)

</div>

![Michel's Life 3.0.247 Windows dashboard, with Current Chapter, daily progress and sidebar navigation in the native QA profile](docs/assets/presentation/windows-dashboard-v3.0.247.png)

*Actual installed Windows 3.0.247 capture, synthetic QA profile (not personal data). [Capture provenance](docs/audit/2026-12-30-repository-presentation.md).*

## Make progress visible

Michel's Life combines everyday planning, RPG-style progression and reflection in one workspace. Organize your tasks as missions, define the goals behind them, focus on the next step and follow your own story over time.

| Workspace | Purpose |
| --- | --- |
| **Missions & Premium Contracts** | Organize recurring tasks and longer-term commitments. |
| **Current Chapter & Story** | Follow personal goals, chapters, achievements and milestones. |
| **Focus & alarms** | Pomodoro sessions, ambient audio and reminders. |
| **Calendar & Journal** | Plan your time and reflect on your progress. |
| **Statistics & themes** | Review activity, customize appearance and use English or Spanish. |

<img src="docs/assets/presentation/windows-focus-v3.0.247.png" alt="Actual Windows floating Focus timer with 24:59 remaining, Pause and music controls" width="360" />

*Floating Focus timer — native Windows QA capture.*

## Download & installation

Official installers are published in [Michel's Life Releases](https://github.com/michels-lab/michel-s-life-releases/releases). This is the development repository; its Tags and internal transfer pre-releases are not the public download channel. No GitHub account is needed to download the official installers. Choose the Windows or Android download above: GitHub's single `Latest` pointer currently preserves the Android update channel and is not the latest Windows version.

**Descargas oficiales:** puedes instalar Michel's Life sin iniciar sesión. Usa el instalador de Windows o el APK de Android indicados arriba; las etiquetas (Tags) de este repositorio corresponden al desarrollo.

| Platform | Published stable | Official downloads |
| --- | --- | --- |
| Windows | **3.0.247** · Dec 17, 2026 | [Setup (recommended)](https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.247/MichelsLife-Setup-v3.0.247.exe) · [Portable](https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.247/MichelsLife-Portable-v3.0.247.exe) · [Checksums and release notes](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.247) |
| Android Direct | **0.2.24** · Nov 27, 2026 | [APK](https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.235-android-v0.2.24/MichelsLife-Android-Direct-v0.2.24.apk) · [Checksum and signing certificate](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.235-android-v0.2.24) |

Windows Setup targets compatible x64 Windows systems; the app uses WebView2. Android source declares API 26 minimum; that is not evidence of physical testing on every supported version. The Direct APK is not a Google Play release. Microsoft Store publication is not asserted here.

### Quick start

1. Download the appropriate official package and verify its SHA-256 against the release sidecar.
2. Back up your existing profile before updating. On Windows, close the application and install over your existing installation; do not uninstall or delete your profile.
3. For Android, retain the existing signing lineage and backup. Do not uninstall or switch signing channels merely to force an update.
4. Open the Dashboard, create a mission and start a Focus session.

Windows Authenticode signing was not configured for 3.0.247; do not disable system security to bypass warnings. See [release channel](docs/RELEASE_CHANNEL.md) and [backup preflight](docs/BACKUP_PREFLIGHT.md).

## Documentation & support

| Resource | Details |
| --- | --- |
| [Project status](docs/PROJECT_PROGRESS.md) · [Current handoff](docs/CURRENT_HANDOFF.md) | Engineering milestones and remaining acceptance |
| [Changelog](CHANGELOG.md) · [Release channel](docs/RELEASE_CHANNEL.md) | Version history, distribution and update mechanics |
| [Backup preflight](docs/BACKUP_PREFLIGHT.md) · [Safe legacy backup conversion](docs/SAFE_LEGACY_BACKUP_CONVERSION.md) | Data protection and recovery |
| [Android development](android/README.md) · [Infrastructure audit](docs/INFRASTRUCTURE_AUDIT.md) | Platform-specific design and service limitations |
| [Audit log](GIT_AUDIT_LOG.md) · [Archived README history](docs/README_HISTORY_2026-12-30.md) | Detailed decisions, prior releases and chronological evidence |
| [Issues](https://github.com/michels-lab/michel-s-life/issues) | Track known problems and report issues |

## Project status

The documented acceptance route remains **8/15 milestones (53%)**. Windows and Android are active in parallel under the owner's January 2, 2027 decision; each has independent native QA and shared-state changes require both applicable gates. The published Windows 3.0.247 installer passed [exact-source native installation and update QA](https://github.com/michels-lab/michel-s-life/actions/runs/49862872976) and [independent public release verification](https://github.com/michels-lab/michel-s-life-releases/actions/runs/50093124943). Physical owner review, live-account sync/recovery and device acceptance remain separate and pending. Open development PRs are not released features.

## Privacy & license

Personal data, backups, account tokens and signing secrets must stay out of the repository. Read the [privacy policy](docs/privacy/index.html), [backup guidance](docs/BACKUP_PREFLIGHT.md) and [license](LICENSE.txt). The source is publicly visible, but the application is proprietary and free for personal, non-commercial use under its license; public visibility is not open-source permission.

---

<div align="center">

**Michel Duarte · Michel's Lab**  
`TOOLS WITH IDENTITY.`

</div>
