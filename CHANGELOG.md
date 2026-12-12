## 3.0.239 — Windows startup branding (integrated source; publication pending)

- Equal official startup marks, installer-localized developer credit and native dual-language visual regression. Existing data recovery and upgrade gates retained.
- See [release notes](docs/releases/v3.0.239.md). Windows 3.0.238 remains official until exact main and destination gates pass.

## 3.0.227 / Android Direct 0.2.16 — stable official release (2026-11-18)

- **Release público confirmado:** [Windows 3.0.227 + Android Direct 0.2.16](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.227-android-v0.2.16), 13 assets, `draft=false`, `prerelease=false`; [fuente #44377747872](https://github.com/michels-lab/michel-s-life/actions/runs/44377747872) **SUCCESS** y [publicador destino #44379633157](https://github.com/michels-lab/michel-s-life-releases/actions/runs/44379633157) **SUCCESS**, SHA exacto `773dd064e4c54cd68ac464d60d55d2d957b73e36`, certificado permanente Android, SHA-256 y binarios Windows validados.
- **Funcionalidad integrada:** [PR #217](https://github.com/michels-lab/michel-s-life/pull/217) merge `bb287f489330171462608dd134c7eb93a98c7c06`. Antiguo FocusDock, FocusFab y panel lateral eliminados en la fuente, no solo ocultados; Pomodoro nítido e inmersivo y fondos Chapter preservados; alarmas originales de 24 segundos, Radar, Quick Alarm, tonos propios, notificaciones nativas; PR #216 duplicada cerrada.
- **Pruebas:** código y UI en Windows/Android, protección de actualización, construcción Windows Setup/Portable, firma Android Direct code18 e instalación/reapertura de Android 15 emulado aprobados. No equivale a verificación en Galaxy físico o cuentas reales.
- **Pendientes de aceptación:** Doze, alerta bajo bloqueo, ringtone MP3 en teléfono Samsung real, actualización in-place sin pérdida de datos y Google/Supabase reales; **[#168](https://github.com/michels-lab/michel-s-life/issues/168)** error sintáctico esporádico sigue abierto, aunque los ensayos exact-SHA del release hayan pasado. No Play/Store/RC/Developer Edition.

## 3.0.226 / Android Direct 0.2.15 — final stable release (2026-11-17)

- **Publicación verificada:** [Michel's Life 3.0.226 / Direct 0.2.15](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.226-android-v0.2.15), 13 assets públicos con SHA-256 y origen verificado, `draft=false`, `prerelease=false`. El [publisher destino #44200803116](https://github.com/michels-lab/michel-s-life-releases/actions/runs/44200803116) terminó **SUCCESS**; origen `071ae2e9` después de versión [PR #215](https://github.com/michels-lab/michel-s-life/pull/215) `1edb8579`, funcionalidad [PR #214](https://github.com/michels-lab/michel-s-life/pull/214) `171ce86b`.
- **Inicio Windows:** primera apertura instalada configura inicio con Windows en HKCU para el usuario, y la preferencia manual de desactivar en bandeja se conserva.
- **Quick Alarm:** botones +5/+10/+15/+30/+60/+120 minutos crean alarmas únicas con precisión en milisegundos; AlarmManager nativo Android cuando la app esté cerrada, sujeto a permisos exact-alarm/Doze.
- **Audio:** selector individual de System/Classic bell/Soft chime/Digital/Gentle sunrise/Pulse y MP3/WAV/OGG propio de hasta 6 MiB, con reproducción previa. Windows persiste el archivo en IndexedDB; Android lo importa por selector documental y valida/copia a directorio privado para reproducción nativa y overlay; archivos privados sin carga remota.
- **Pomodoro y sidebar:** reloj legible y controles de comenzar/pausar/saltar/reiniciar sin superposiciones; frases/afirmaciones en desplegable opcional por debajo de controles. Se esconde FocusDock heredado inerte de sidebar incluso después de renderAll. Se mantienen wallpapers de Chapter.
- **Gates:** código y UI Windows/Android a SHA exacto, seguridad del actualizador, compilación y arranque Windows Setup/Portable, Android Direct 0.2.15/code17 certificado permanente, instalación/reapertura Android15 firmada con PNG reales. El último paso origen falló por `401 Bad credentials` del token cruzado; destino publicó binarios idénticos firmados con checksum/procedencia y 13 assets verificados.
- **Pendiente físico:** Galaxy S26 Ultra (MP3 al sonar con pantalla bloqueada, overlay, Doze y permisos), upgrade in-place sin pérdida, cuentas reales de Google/Supabase. Error intermitente Story/Pomodoro [#168](https://github.com/michels-lab/michel-s-life/issues/168) sigue abierto; no es una corrección reclamada. No RC ni Developer Edition.

## 3.0.225 / Android Direct 0.2.14 — final stable release (2026-11-17)

- **Published and verified:** [unified public stable release](https://github.com/michels-lab/michel-s-life-releases/releases/tag/v3.0.225-android-v0.2.14), 13 assets, Windows Setup/Portable and Android Direct APK `versionCode 16` with permanent production signer. [Destination-owned publisher run 44177651306](https://github.com/michels-lab/michel-s-life-releases/actions/runs/44177651306) **SUCCESS**, with downloaded asset/hash and provenance verification. Source intent `fd6f9aa6`, packaged source version change `e2a8cc93`.
- **Android Calendar:** manual opt-in create/update/remove of one dated mission's linked event, scoped `calendar.events` consent, account binding and explicit confirmation; bulk automatic sync remains disabled.
- **Android WebView and Chapter:** remove redundant forced GPU layer and offscreen pre-raster to reduce startup overhead; Chapter real artwork recovery is covered by deterministic failure regression. Preserve immersive Pomodoro/alarms, backgrounds and affirmations.
- **Cloud/account integrity:** preserve fail-closed check on local edits during Supabase download, account A/B/C isolation, backups and bounded retry; CI browser tests for Windows/Android and Chapter/Focus/Alarm passed on release source SHA.
- **Native release evidence:** Windows Setup and Portable executed in CI; Android Direct permanently signed APK installed, onboarding and relaunched on Android 15 emulator (independent alternate GPU attempt green). The source publisher's final step failed HTTP 401 on the old cross-repository token, so the destination-owned workflow performed verified public publication with its own token; this is not a binary build failure.
- **Still open:** intermittent Story/Pomodoro browser runtime JS syntax issue [#168](https://github.com/michels-lab/michel-s-life/issues/168), physical Galaxy acceptance, real Google/Supabase provider, lock-screen/Doze delivery, and actual in-place upgrade/data persistence. No RC or Developer Edition.

## Unreleased — Granada 2026-11-15/16: Chapter, Pomodoro, and personal Alarms restored

- **Chapter / Master’s Arc:** reduced the opaque full-width shade; restored a visible themed artwork recovery layer beneath selected Chapter packs and previews. Broken images now show the actual loaded app theme or a dimensional ambient fallback instead of a black rectangle.
- **Windows Pomodoro:** the launcher and full-screen/minimized controls now own finished click events ahead of legacy app capture handlers. Fixed the rapid Pause→Resume suppression and selected the canonical loaded theme wallpaper for the immersive work/break view. Canonical FocusStory persistence/XP/phase ownership is unchanged.
- **Personal Alarms:** the launcher owns real click events; repeat/once schedules remain persisted. The Windows tray polls the same web alarm owner while the application is minimized and restores the immersive alert with a native Windows bell/balloon. A 15-minute wake-up grace period prevents a short suspension from discarding due reminders. Android retains its independent OS alarm scheduling.
- **Evidence:** [dedicated exact-source Chapter/Pomodoro/Alarms regression](https://github.com/michels-lab/michel-s-life/actions/runs/43801288565) **SUCCESS**, 14/14 isolated source cases, actual Chromium clicks, fullscreen/mini focus pause/resume, Chapter scene failure recovery, alarm daily create/reopen/ring/dismiss and once-only native notification queue. [Source validation + Windows C# alarm shell compile](https://github.com/michels-lab/michel-s-life/actions/runs/43800694585) **SUCCESS**.
- **Distribution status:** code merged to `main` but **not included in published Windows 3.0.223 / Android Direct 0.2.12**. A new official build and installed device acceptance are required before calling the user's installed app fixed; no RC or Developer edition and no claim of an alarm firing with Windows app completely exited.

## 3.0.216 — Supabase primary sync migration (pre-release)

### Windows portable naming transition — 2026-10-06
- Canonical portable release asset is now `MichelsLife-Portable-vX.Y.Z.exe` with a matching SHA-256 sidecar.
- The v3.0.216 updater host is materialized to prefer the explicit portable asset name.
- Releases retain byte-identical `MichelsLife-vX.Y.Z.exe` + checksum aliases temporarily so older installed updaters can still discover v3.0.216.
- The Setup installer remains the recommended normal-user download.
- No release publication or version bump is part of this migration; current-commit CI must validate the transition.

### Canonical Michel's Lab identity adoption — 2026-10-06
- Adopted the approved Michel's Life **The Ascent** mountain/path/star geometry as the product identity source for Windows, Android, startup and in-app branding.
- Rebuilt About around the governed hierarchy: product identity/version → canonical Michel Duarte portrait → official Michel's Lab parent brand → Instagram/Facebook/LinkedIn/GitHub/Email links with visible icons and network names.
- Windows icon generation now derives from the canonical app-icon SVG; Android now uses canonical launcher/adaptive-icon geometry and Android 12+ splash branding.
- Added a cross-platform identity validator and expanded UI smoke coverage so legacy logo drift, stale About identity and missing social icons fail CI.
- This entry records implementation only; CI validation is recorded separately after the new branch head runs.

### Supabase backend
- Created a dedicated **michels-life** Supabase project for Michel's Life rather than sharing the unrelated IG Cleaner backend.
- Added authenticated master-state sync through `ml_state`, revision history through `ml_state_history`, and cross-device presence/activity through `ml_devices`.
- Enabled Row Level Security on every Michel's Life table and scoped all policies to the authenticated user's `auth.uid()`.
- Explicitly revoked anonymous table privileges. Supabase Security Advisor reports zero findings after the final hardening migration.
- Desktop/mobile clients use only the modern Supabase publishable key. Release validation rejects `sb_secret_` and `service_role` markers.

- Android PR validation now overlays the branch's canonical frontend before running mobile/Supabase smoke tests and uses the same version-bump/i18n/validation sequence as the production Android build.

### Cross-platform sync
- Authentication UX rule: **password-first**. Email + password is the default sign-in surface on Desktop and Android; email OTP/code is an explicit fallback and never persists as the next-session default.
- Added optional 6-digit email OTP request/verification for existing accounts only (`create_user:false`), while account creation remains password-based.
- Added email/password Supabase Auth, access-token refresh, persistent session handling and a dedicated Settings → Sync surface.
- Reused the existing full Michel's Life backup payload as the initial canonical snapshot format so Missions, Journal, Projects, Stats, Chapters and settings migrate without a parallel data model.
- Sync uses monotonic revisions and a dirty flag: unchanged polling does not create new revisions.
- If another device has a newer revision, automatic sync refuses to overwrite it and surfaces a conflict; cloud/local replacement remains an explicit user action.
- The previous remote snapshot is preserved in Supabase history before overwrites.
- The global Sync Center, Command Palette and Windows tray Sync Now now prefer Supabase.
- Google Drive remains available only as a temporary manual recovery/migration fallback. Its automatic sync is disabled whenever a Supabase session is active.
- Google Calendar remains an independent optional integration.

### Android 0.2.2
- The Android WebView reuses the same Supabase client as Windows and reports `source_platform='android'` with a separate Android device identity.
- Android version bumped to **0.2.2 / versionCode 4**.
- Android builds now overlay the branch's canonical frontend into the base AppBundle before APK/AAB packaging, preventing test builds from silently embedding an older public-release frontend.
- Android sync validation requires the Supabase contract and rejects privileged Supabase keys.
- Native Google Drive code remains temporarily available as a fallback only.

### Sync hardening — 2026-10-06
- Automatic Supabase uploads now use revision compare-and-swap semantics. If another device changes the same remote revision between read and write, the conditional update affects zero rows and Michel's Life surfaces a conflict instead of overwriting the winner.
- **Use this PC** remains an explicit force action and preserves the replaced remote snapshot in `ml_state_history`.
- **Use cloud** now writes the current local state to Supabase history with reason `before_download_local` before applying the remote snapshot.
- Backup Timeline restores preserve Supabase session/device metadata and republish restored state to Supabase first; Google Drive is used only when Supabase is not connected.
- Tightened database grants to least privilege: `ml_state` and `ml_devices` get authenticated CRUD; `ml_state_history` gets authenticated SELECT/INSERT only. Client roles no longer have TRUNCATE/TRIGGER/REFERENCES privileges. Security Advisor remains at zero findings.
- Versioned the three production Supabase migrations under `supabase/migrations/`.
- Added a Michel's Life-specific AppBundle resolver for the shared releases repository. Builds no longer use GitHub `releases/latest`, which broke when LouderMe became the repository's newest release; they now select the highest stable `vX.Y.Z` release containing `AppBundle.zip`.

### Validation
- Final functional commit `e28e8ce36aebf2d38aeca9699877f2f1beefd5bc`: **UI smoke #657 — success**, **Android UI smoke #79 — success**, **Source validation #771 — success**, **Windows release build #48 — success**, **Android test build #102 — success**.
- Supabase production schema: RLS enabled, anonymous table privileges revoked, Security Advisor **0 findings**.
- Release-candidate validation on `aefcffb9`: **Source validation #746 — success**, **UI smoke #632 — success**, **Android UI smoke #54 — success**, **Windows release build #23 — success**, and **Android native build #77 — success**.
- Source validation **#721 — success** on the shared Windows/Android Supabase product code.
- UI smoke **#611 — success**, including Supabase sign-in simulation, first master upload, dirty-state revision upload, newer-remote conflict protection, explicit cloud restore and the existing bilingual/UI regression suite.
- Android-mode Supabase smoke validates Android platform detection, `and_` device identity, Android master-state attribution and Android device registration without privileged keys.
- Windows build #23 produced the correctly versioned `MichelsLife-v3.0.216` candidate. Android build #77 produced `MichelsLife-Android-TEST-v0.2.2`; its Play AAB is intentionally marked `UNSIGNED` until the repository signing secrets are configured.
- Supabase production tables currently contain 0 rows, confirming that no live user account has yet written production sync data.
- Real same-account Windows ↔ Android sync/restore/conflict validation and interactive native-device checks are still required before public release; no v3.0.216 release has been published.

### Handoff / `limon`
- Project handoff keyword: **`limon`**.
- Meaning: update the permanent project logs, capture the exact current branch/CI/pending state, and leave a clean continuation point for a new chat.
- Current continuation point: Supabase primary sync is implemented and CI-green on Desktop/shared frontend and Android WebView contract; public v3.0.216 remains unpublished.
- Remaining release gates: live same-account Windows ↔ Android sync/restore/conflict test, interactive Windows candidate verification, configure Android Play signing secrets + device/Play-delivered validation, then merge/release completion.

# Changelog

> Official development log for Michel's Life. Every meaningful app change must be recorded here before a version is considered complete. Entries should describe verified changes only and be grouped by version/date.


## 3.0.216 — 2026-10-05 — Desktop Quick Capture, tray and automatic update detection (validated pre-release)

### Desktop workflow
- Added a native Windows system-tray shell without changing the approved Michel's Life visual baseline.
- Closing or minimizing the desktop window now keeps Michel's Life resident in the tray.
- The tray menu exposes Open Michel's Life, Quick Capture, Current Mission, Sync Now, Start with Windows and Exit.
- Tray labels follow the active English/Spanish interface language, and a failed global Quick Capture hotkey registration is surfaced instead of failing silently.
- Current Mission reuses the existing Current Mission authority; Sync Now reuses the existing Google Drive Cloud Sync API; Start with Windows is an optional per-user Windows startup toggle.
- Added a global `Ctrl + Shift + Space` hotkey that restores Michel's Life and opens Quick Capture.
- Added bilingual Quick Capture for fast Mission or Journal capture while preserving the existing mission and journal data models.
- Quick Capture Mission creation supports category selection; Journal capture appends a timestamped note to the current day.

### Desktop experience expansion
- Added a compact Sync Center that surfaces cloud state, last sync, this PC, connected-device activity and real cloud conflicts without duplicating the existing Google Drive sync engine.
- The existing cloud badge is now a persistent compact entry point: healthy, syncing, attention and conflict states remain visible without opening Settings.
- Expanded the global `Ctrl + K` Command Palette with keyboard navigation and commands for Quick Capture, Sync Center, Sync Now, update checks, Current Mission, Focus, planning, main sections, Settings destinations and starting individual missions.
- Added progressive startup scheduling: critical UI renders first while initial Google/cloud status and cloud-overview work is deferred until browser idle time (with bounded fallbacks), reducing competition with first paint.
- Added native Windows taskbar integration for Current Mission. Running missions use the Windows indeterminate progress state; paused missions use the paused taskbar state; the taskbar/window title and tray tooltip include mission name and focused time.
- Taskbar integration is best-effort and isolated from the app: unsupported/failing Windows taskbar APIs cannot break Michel's Life.

### Automatic updates
- Reused the existing safe GitHub Releases updater instead of introducing a second update system.
- Michel's Life now checks the public release channel automatically shortly after desktop startup, every six hours while open, and on refocus when the previous check is old enough.
- A newer online release produces one persistent bilingual notification per version per app session.
- Automatic network-check failures stay silent; the existing manual update check continues to surface errors.
- Installation remains user-initiated and retains the existing SHA-256 verification and pre-update restore point.

### Validation
- Source validation #702 — **success**, including release-readiness checks, bilingual corpus checks, Store packaging and Windows host compilation with tray + taskbar integration.
- UI smoke #594 — **success** with the same product code and the dedicated Sync Center / Command Palette smoke included.
- Dedicated automatic-update smoke — **success**.
- Dedicated Quick Capture smoke — **success**, including categorized Mission creation, Journal append and Spanish UI.
- Dedicated desktop-experience smoke — **success**, including Ctrl+K opening, Spanish command search, arrow-key selection, Sync Center rendering/actions and progressive-startup timing markers.
- Existing Spanish first-run, Missions, exhaustive UI, language round trip, Settings, Dashboard and seasonal-animation continuity tests all remained green.
- UI smoke #587 exposed a timing-flaky animation assertion: the same seasonal canvas remained mounted and the tab switched in 17.5 ms, but the frame counter had not advanced within the first requestAnimationFrame. The test now samples across ~80 ms without changing product animation code; #588 passed.

### Release state
- Work is isolated on `desktop-v3.0.216` / draft PR #10.
- No v3.0.216 public release has been published and `main` has not been changed by this pre-release cycle.
- Windows release candidate build #22 — **success** on `25054d18`, producing the correctly versioned `MichelsLife-v3.0.216` artifact with the current Supabase/Desktop code. The PR now builds native Windows candidates automatically without publishing them.

## 3.0.215 — 2026-09-30 — Spanish navigation performance

### Performance
- Changed normal tab navigation to rerender only the tab bar and active main panel instead of running the full application renderer.
- Preserved global visual/animation layers during tab switches so navigation does not unnecessarily recreate unrelated UI.
- Added bounded translation memoization and precomputed translation rule lists so repeated Spanish labels do not rerun the full normalization pipeline on every tab render.

### Localization
- Added the missing `Start Break` → `Iniciar descanso` translation used by the Focus recovery timer.

### Regression protection
- Extended the Spanish seasonal-animation smoke test to switch among Missions, Premium Contracts, Stats and Dashboard while verifying that the same canvas keeps advancing and the next paint stays responsive.
- Added that animation/tab-switch test to the main UI smoke workflow.
- Source validation #517 — **success**.
- UI smoke #461 — **success**, including Spanish tab-switch animation continuity.

## 3.0.214 — 2026-09-30 — Approved visual fidelity lock

### Visual fidelity
- Preserved the approved pre-regression Michel's Life presentation while keeping the current bilingual text system.
- Re-established the approved visual authorities for sidebar geometry, Settings layout, cards, hero, backgrounds, spacing and typography without redesigning the interface.
- Kept the current celestial Michel's Life logo asset inside the approved sidebar geometry.
- Preserved the language selector's readable text color without changing the surrounding Settings design.
- Compared the current frontend against the approved v3.0.211 baseline: the remaining `index.html` differences are limited to Settings classification/deduplication logic, not CSS/layout redesign.

### Validation
- Final pre-release source commit: `01d662b3`.
- Source validation #512 — **success**.
- UI smoke #456 — **success**.
- Verified critical UI render, Spanish first run, installed-language selector, Missions, general and exhaustive Spanish UI, bilingual corpus, Spanish ↔ English round trip, translated-control overflow, installer/Settings language behavior, Settings integrity and Spanish Dashboard.

## 3.0.213 — 2026-09-30 — Visual baseline restoration with bilingual parity

### Visual restoration
- Restored the exact v3.0.211 frontend renderer baseline from commit `fd8cd4b3` after v3.0.212 localization work unintentionally changed the rendered interface.
- Preserved the approved v3.0.211 layout, cards, sidebar, hero, typography, sizing, backgrounds, spacing and visual hierarchy.
- Kept visual presentation identical between English and Spanish: changing language changes copy, dates and labels only, not structure or styling.

### Bilingual behavior
- Kept the expanded v3.0.212 translation dictionary and language persistence layer while returning presentation authority to the v3.0.211 renderers.
- English and Spanish coexist in the same application and remain switchable from Settings.
- Verified Spanish first run, installed-language switching, Missions, exhaustive Spanish UI, bilingual corpus, Spanish ↔ English round trip, translated-control overflow, Settings integrity and Spanish Dashboard without changing the restored visual baseline.

### Validation
- Visual-baseline restoration commit `01a23af9`.
- Source validation #504 — **success**.
- UI smoke #448 — **success**.
- Windows host/icon compilation, release-readiness, canonical frontend validation, Spanish source audit, bilingual corpus and Store packaging all passed before the v3.0.213 bump.


## 3.0.212 — 2026-09-30 — Source-bilingual UI hardening and CI recovery

### Language & localization
- Aligned duplicate Spanish system defaults with the canonical dictionary, including `Read all` → `Marcar todo como leído` and `This month vs last month` → `Este mes vs el mes pasado`.
- Removed stale `Boss Quest` anglicisms and standardized those system messages around `Misión de jefe`.
- Canonicalized duplicate late-night copy so Spanish → English → Spanish round trips are deterministic.
- Localized search, Settings relabels, status chrome, contract status, planning surfaces and cloud-conflict language detection at their active source renderers.
- Canonicalized system contract identity across languages and stabilized visible language round trips without rewriting user-authored text.
- Rerendered source-owned bilingual UI on language changes and retired the obsolete English status writer that could reintroduce mixed-language copy.

### Navigation & UI stability
- Gave the left navigation its own i18n helper and stabilized the Michel's Life brand lockup/navigation across authoritative rerenders.
- Repaired renderer dependencies exposed by exhaustive Spanish UI testing and added actionable DOM/route diagnostics to the UI smoke suite.
- Refined Spanish UI auditing to evaluate visible product surfaces while avoiding false positives from inactive/hidden legacy markup.

### Validation & Windows build
- Restored GitHub Actions runner availability by temporarily using public repository visibility after private-repository jobs stopped receiving runners.
- Verified the full pre-release functional suite on commit `50383840`: Source validation #497 and UI smoke #441 both completed successfully.
- Bumped Michel's Life from **v3.0.211** to **v3.0.212** across the .NET project, host materialization, installer, frontend bump/validators and Windows/UI workflows.
- Preserved the canonical v3.0.209 frontend source as the supported baseline while generating and validating the v3.0.212 packaged frontend during CI/release builds.


## 3.0.211 — 2026-09-28 — Bilingual Round-trip Hardening

### Language & localization
- Fixed Spanish → English switching for freshly rerendered UI nodes by restoring known canonical English system labels even when their original DOM node no longer exists.
- Added English normalization for system text, placeholders, tooltips and ARIA labels that could otherwise remain in Spanish after changing languages.
- Removed remaining English copy from Spanish mode across focus, thesis, statistics, calendar, comparison, Gold, action and notification surfaces.
- Normalized legacy mixed-language defaults such as `Revisión weekly`, `Usar equipo de casa 2 times`, `Prepare comida 3 times`, `Today vs ayer` and `Este mes vs mes pasado`.
- Added exact bilingual handling for time-of-day/default labels including Breakfast/Desayuno, Lunch/Comida, Work/Trabajo, Home/Casa, Dinner/Cena and After/Después.

### Settings & regression protection
- Fixed duplicate Settings cards produced by repeated Settings reconstruction.
- Prevented selected language and typography controls from inheriting the global dark-on-accent text override.
- Strengthened the Spanish UI audit to detect full English phrases and functional vocabulary instead of relying on a short list of known strings.
- Strengthened the Spanish → English round-trip audit to catch Spanish and mixed-language residue across all principal routes.
- Verified Spanish UI, English round-trip, installer/Settings language behavior, Settings integrity and Spanish Dashboard together before the version bump.

### Build / versioning
- Bumped Michel's Life from **v3.0.210** to **v3.0.211** across the .NET project, generated host, installer, validators, frontend versioning and Windows workflows.
- Kept the frontend bump compatible with either the v3.0.209 canonical source or a v3.0.210 generated source while rejecting stale version markers.

## 3.0.210 — 2026-09-28 — Bilingual Windows / Language Reliability

### Language & localization
- Completed the Spanish UI pass across Dashboard, Missions, Contracts, Calendar, Journal, Stats, Compare, Weekly Review, Projects, Achievements, Affirmations, Story, Settings, dialogs, hidden panels, tooltips, placeholders, ARIA labels, dates, weekdays, months, and dynamic status text.
- Added editorial Spanish checks for spelling, accents, punctuation, agreement, avoidable anglicisms, and awkward literal translations.
- Fixed mixed-language UI strings such as standalone difficulty labels, completion actions, category names, mission metadata, dynamic `Next #n` labels, and default mission text.
- Reworked Spanish → English switching so translated DOM values retain their canonical English originals and restore cleanly instead of relying on reverse translation.
- Added narrow normalization for legacy default content that was already stored in Spanish, without reverse-translating user-authored content.
- Added automatic fitting checks for translated controls and shortened cramped mission actions to `Siguiente` and `Vincular` where needed.

### Installer & Settings language behavior
- Fixed the Windows installer language bridge so choosing Spanish during installation wins even when Windows/WebView2 reports English.
- Added a late WebView2 reconciliation path so installer language is applied even if the web document is already loaded.
- Persisted the installer language baseline to remove startup timing races.
- Preserved manual language choices made in Settings across reloads/restarts.
- Fixed the Settings language control so it no longer reverts immediately because of delayed/global UI refreshes.
- Standardized the current Settings language control around explicit `English` / `Español` choices and validated their active state.

### Regression protection
- Added first-run coverage for **English OS/browser + Spanish installer**.
- Added installed-app language tests covering installer language, Settings switching, persistence after reload, and late native bridge arrival.
- Added Spanish ↔ English round-trip tests that fail if system-language residue remains.
- Added translated-control overflow tests using actual rendered geometry.
- Expanded exhaustive Spanish UI auditing to visible and hidden DOM text plus controls and accessibility attributes.
- Added a permanent Spanish source-copy audit to CI.

### Build / versioning
- Bumped Michel's Life from **v3.0.209** to **v3.0.210** across the .NET project, generated host, installer, validators, UI-smoke artifact naming, and Windows build workflows.
- Added a deterministic frontend version-bump step so the canonical generated HTML is packaged as v3.0.210 without manually editing the oversized frontend bundle.
- Added v3.0.209 to the legacy-version checks so stale build markers are rejected.
- Final source validation and the complete UI smoke suite passed for the v3.0.210 codebase.

## 3.0.207 — Google Cloud Baseline

- Established v3.0.207 as the approved Michel’s Life baseline.
- Fixed Desktop OAuth credential handling so `client_secret` is sent as the actual secret value rather than the credential JSON document.
- Switched the host build to the approved Google Desktop OAuth client for project `michel-s-life`.
- Verified Google authorization, token exchange, Google Drive API access, and persistent Cloud Sync access end-to-end.
- Kept Google connection/status/error feedback inside Settings → Google instead of Michel’s Life-owned popup dialogs.
- Preserved the accepted Typography architecture and About the Developer presentation unchanged.
- Added CI protection that rejects a mismatched Google OAuth secret before an official Windows build is produced.


## 3.0.202 — Release Readiness

- Added **App Health & Diagnostics** in Settings → Data & Backup.
- Added automatic local error reports and on-demand diagnostic snapshots.
- Added portable **`.michelslife` export/import** with a safety restore point before import.
- Prepared the public GitHub Releases update channel.
- Online updates require a matching **SHA-256** checksum before installation.
- Added Windows installer definition and CI/release automation.
- Moved the Google OAuth build credential out of committed source.
- Removed legacy personal backup/bootstrap files from the bundled product source.
- Replaced account-specific Instagram matching logic with a generic account detector.
- Preserved all 204 existing JPG visual assets byte-for-byte.

## 3.0.201 — Backup Timeline

- Unified local restore points and Google Drive history in a chronological Backup Timeline.
- Added restore preview/comparison and automatic safety snapshots before restore.

## 3.0.200 — Product Finish Systems

- Added first-run onboarding for new installations.
- Added weekly/monthly progress recaps.
- Added safe local EXE updater with mandatory restore point.
- Removed personal starter data from fresh installs.

## 3.0.199 — Final Five Worlds

- Added Obsidian Empire, Celestial Garden, The Last Observatory, Cathedral of the Moon, and Golden Dunes as six-stage dynamic world packs.

### Final Supabase packaging verification — 2026-10-05
- Final branch HEAD `d70c1e07e1cac63d13d74ca0e621f22b06815461` passed Source validation **#748**, UI smoke **#634**, Android UI smoke **#56**, Android native build **#79** and Windows release build **#25**.
- Windows artifact `MichelsLife-v3.0.216` was downloaded and inspected. It contains `MichelsLife-v3.0.216.exe`, installer, AppBundle and SHA-256 manifest; the embedded AppBundle contains the Supabase primary-sync module.
- Windows artifact ZIP SHA-256: `1ea8e0d09eb48b3cc1eaae137de87b6d325d7dee7a1527f2ee1c7012c1702e54`.
- Android artifact `MichelsLife-Android-TEST-v0.2.2` was downloaded and inspected. The APK contains the canonical frontend with the Supabase primary-sync module plus the Android bridge/platform marker.
- Android artifact ZIP SHA-256: `ab7658be649ee2090df4ff7e8d1ad624dddb17289e0870f383d680aa130d618b`.
- Direct package scans found no `sb_secret_` or `service_role` credentials in either Windows or Android application payloads.
- Supabase Security Advisor for project `michels-life`: **0 security findings**. All three sync tables have RLS enabled.
- Remaining migration gate is live same-account validation between a physical Windows install and Android device; no further schema/client implementation is pending for the snapshot-based migration phase.
