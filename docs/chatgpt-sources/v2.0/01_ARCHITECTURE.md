# Michel’s Life — Arquitectura técnica y propiedad de estado

**Source 01/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Aplicación y pipeline de fuente
Windows es C#/.NET con host nativo y frontend HTML/JS bajo `src/MichelsLife/frontend/`. `MichelsLife.csproj`, `DesktopShell.cs`, `BuildSecrets.cs`, `InstallerLanguageBootstrap.cs`, `WindowIconBootstrap.cs` y archivos `Program.cs.gz.b64`/`GoogleCalendarService.cs.gz.b64` forman el host y pipeline. Las fuentes comprimidas se materializan con `tools/materialize_host_source.py`; inspeccionar mecanismo antes de editar. `AppBundle.zip` contiene assets y bootstrap de release; el overlay/delta versionado es deliberado. No editar únicamente un HTML generado que será reemplazado. Identificar entrada fuente, transformación, version bump y salida exacta con `tools/validate_generated_index.py`, `tools/replace_bundle_index.py`, `tools/bump_frontend_version.py`, `tools/inject_bundle_asset.py` y workflow actual. Build local: `BUILD_MICHELS_LIFE_WINDOWS.bat`, `tools/build_windows_local.ps1`; instalador `installer/MichelsLife.iss`.

| Dominio | Rutas / componentes | Contrato |
|---|---|---|
| Modelo/UX | `src/MichelsLife/frontend/index.html` | Misiones, contratos, XP, proyectos, diario, capítulos, progreso y preferencias canónicos. |
| Focus | `frontend/focus-immersive.js`, `motivation-immersive.js` | Único timer, pausa/reanudar, preset, misión asociada, historia, vista inmersiva. |
| Alarmas | `frontend/personal-alarms.js`; host nativo donde aplique | Horarios, repetición, estados, notificación, persistencia; no duplicar temporizadores. |
| Apariencia | `frontend/i18n.js`, `settings-color-floating-preview.js` | Español, tema, colores y preview en tiempo real preservando base aprobada. |
| Android preservado | `MainActivity.kt`, `AndroidBridge.kt`, `NativeFocusAlarm.kt`, `NativePersonalAlarms.kt`, `PersonalAlarmOverlay.kt`, `FocusSnoozeReminder.kt` | WebView y puentes; permisos/notificación/alarma y vida del proceso son device-local. |
| Android cloud/Google | `CloudSync.kt`, `GoogleAuthorizationCoordinator.kt`, `AndroidCalendarGateway.kt`, `AndroidCalendarConsent.kt`, `AndroidCalendarWriteConsent.kt`, `CalendarSyncRules.kt` | Auth y scopes explícitos; Calendar lectura/escritura diferenciados. |
| Android Direct | `AndroidDirectUpdateChecker.kt`, `VerifiedDirectApk.kt`, `DirectUpdatePolicy.java` | Canal firmado, package/versionCode y digest correctos; no cambiar durante pausa. |
| Supabase | `supabase/migrations/`, `supabase/README.md` | RLS, estado por usuario, revisiones y dispositivos. |
| QA | `tools/ui_*`, `tools/test_*`, `android/tools/`, `.github/workflows/` | Probar fuente reconstruida, browser, instalado y proveedor por separado. |

Rutas frontend abreviadas bajo `src/MichelsLife/`; Android Kotlin/Java bajo `android/app/src/main/java/com/michelslab/michelslife/`. Confirmar orden real de carga y contratos antes de modificar. No multiplicar overlays o persistencia si existe un dueño.

## Estado, sync y backups
Un modelo canónico de misiones/contratos, diario, capítulos, proyectos, sesiones Focus y preferencias. La clave histórica `vida_rpg_personal_progress_v2` aparece en backups; no cambiar schema sin plan de compatibilidad. Supabase es autoridad primaria de sync de cuenta/estado/dispositivo: `public.ml_state`, `ml_state_history`, `ml_devices`, owner RLS por `auth.uid()`. Revisiones monótonas y dirty flag; no sobrescribir remoto más nuevo ni crear revisiones por polling sin cambios. Google Drive es fallback de migración/recuperación, no segundo sincronizador autoritativo; Calendar es integración opcional independiente. Distinguir cuenta, dispositivo, board y revisión. El backup compartido incluye estado y preferencias allowlisted, no tokens, IDs locales, permisos ni credenciales de otra máquina. `MLV_SHARED_STORAGE_KEYS` es fuente de allowlist para herramientas; no duplicarla manualmente.

Backups locales, historial remoto, archivos de música/IndexedDB y datos de dispositivo son superficies distintas; no prometer que un JSON de estado conserva todos los medios. Import/restore requiere preflight, confirmación y recheck de cuenta/board, copia de seguridad independiente y rollback si falla una escritura; preservar original. `tools/granada_backup_preflight.py`, `granada_recovery_loss_triage.py`, `granada_safe_backup_converter.py` inspeccionan/convieren offline según sus límites; no restauran automáticamente. No elegir el backup ganador por contar más misiones; comparar IDs, historia, XP, diario, cambios esperados y autorización.

## Distribución separada
El repo fuente construye y valida; el destino publica Setup, Portable, alias histórico cuando aplique, sidecars, AppBundle, provenance y APK firmado preservado. El updater de Windows no debe depender de tokens privados de GitHub ni de Supabase. Verificar feed Windows y Android por plataforma, evitar que un latest Windows-only sustituya oferta Android incorrectamente. Store/MSIX y Google Play son canales distintos; no confundir disponibilidad de Direct con Play ni reactivar flujos dormidos fuera de alcance.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`docs/INFRASTRUCTURE_AUDIT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/INFRASTRUCTURE_AUDIT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/INFRASTRUCTURE_AUDIT.md)
- [`docs/RELEASE_CHANNEL.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RELEASE_CHANNEL.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RELEASE_CHANNEL.md)
- [`docs/ANDROID_PLATFORM_PARITY.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/ANDROID_PLATFORM_PARITY.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/ANDROID_PLATFORM_PARITY.md)
- [`src/MichelsLife/frontend/index.html`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/src/MichelsLife/frontend/index.html) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/src/MichelsLife/frontend/index.html)
- [`tools/materialize_host_source.py`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/tools/materialize_host_source.py) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/tools/materialize_host_source.py)
- [`docs/BACKUP_PREFLIGHT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/BACKUP_PREFLIGHT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/BACKUP_PREFLIGHT.md)
- [`docs/SAFE_LEGACY_BACKUP_CONVERSION.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/SAFE_LEGACY_BACKUP_CONVERSION.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/SAFE_LEGACY_BACKUP_CONVERSION.md)

## Referencias — Main Repo

- [`docs/GOVERNANCE_AND_REPORTING.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/docs/GOVERNANCE_AND_REPORTING.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/docs/GOVERNANCE_AND_REPORTING.md)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
