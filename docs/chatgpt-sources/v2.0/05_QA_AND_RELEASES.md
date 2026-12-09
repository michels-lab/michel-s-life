# Michel’s Life — QA, protección de datos y release Windows

**Source 05/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Puertas no intercambiables
| Puerta | Evidencia exigida |
|---|---|
| SOURCE | Regresión de la lógica real, no solo búsqueda de strings. |
| BUILD | Artefacto producido, versión y arquitectura. |
| LAUNCH | Ejecutar exactamente el artefacto que se pretende distribuir. |
| RENDER | Capturas reales de Home/About y superficies afectadas, viewport, SHA y digest. |
| VISUAL REVIEW | Revisión explícita de las capturas; no inferir aprobación del dueño. |
| FUNCTIONAL/DEVICE | Comportamiento interactivo y equipo/proveedor real cuando aplique. |
| INTEGRATION | Merge y CI aplicable del SHA/base vigentes. |
| RELEASE | Tag final, assets, checksums, provenance, canal y descarga independiente. |

Causa raíz y brecha de detección obligatorias en fallos repetidos; añadir test negativo capaz de detectar defecto previo y conservar cobertura. No saltar checks ni rebajar umbrales sin justificación y autorización aplicable. CI verde de otra rama, screenshots antiguos y mocks no certifican ejecución nativa. Reportar restricciones de herramienta de forma honesta.

Solo release estable definitivo. Granada de esta app da autoridad condicional según mandato maestro del 21-oct-2026, si todos los gates aplicables y holds vigentes lo permiten. Una orden consumida o una reserva de versión no autoriza otra publicación. No RC, beta/prerelease ni previews públicos como sustituto. Artefactos internos no son releases. El dueño prueba la estable oficial después de publicar según su decisión; no pedir aprobación visual previa por rutina. Captura y revisión automatizada aplicable siguen obligatorias; aceptación del dueño y gates externos realmente exigidos permanecen distintos. Para Windows, Setup normal y Portable explícito, comprobar instalación/ejecución/desinstalación aislada y actualización sin perder datos; verificar SHA-256 vinculado a asset y origen oficial. Authenticode solo si existe certificado configurado y se verificó, checksum no equivale a firma. Después de publicar verificar tag, activos, versiones y canal real; si falta gate, no publicar y continuar trabajo seguro.

Los reportes File Steward distinguen existencia, antigüedad y SHA auditado por ejecución exitosa; no demuestran calidad funcional. Proteger secretos y datos en todos los fixtures, informes y logs. No mutar cuentas, producción o infraestructura externa sin autorización.

## Matriz de tests de Life (fuente observada)
| Superficie | Tests/herramientas en tools/ | Negativos y aceptación |
|---|---|---|
| Fuente/Bundle | `validate_generated_index.py`, `release_smoke_test.py`, `test_michels_life_bootstrap.py` | No HTML stale, versión/asset incorrectos, overlay omitido; reconstrucción real. |
| Focus/alarma | `ui_desktop_focus_immersive_smoke.mjs`, `ui_desktop_chapter_pomodoro_alarm_regression.mjs`, `test_personal_alarm_contract.mjs` | Pausa, cancelación, reanudar, una sola alarma, cierre/relanzar, audio correcto. |
| Música | `test_granada_classical_focus.mjs`, `ui_classical_focus_visible_smoke.mjs`, `test_granada_focus_audio_quickmission.mjs` | Control visible, cambio de pista sin autoplay, tono y misión rápida, archivo/MP3 y créditos. |
| Apariencia | `ui_desktop_experience_smoke.mjs`, `ui_settings_integrity_smoke.mjs`, `test_settings_color_bundle.py`, `ui_language_roundtrip_smoke.mjs` | Diseño canónico, vista compacta, español, sin textos invisibles ni traducir datos propios. |
| Dominio | `ui_granada_large_projects_story_roundtrip_smoke.mjs`, `ui_weekly_premium_progress_roundtrip_smoke.mjs`, `ui_granada_data_health_smoke.mjs` | IDs duplicados, recurrencia, XP/diario/proyectos persistidos, no rollback silencioso. |
| Backup | `test_granada_backup_preflight.py`, `test_granada_recovery_loss_triage.py`, `test_granada_safe_backup_converter.py`, `ui_granada_transactional_restore_smoke.mjs` | Rechazar duplicados, conflicto de estados, auth/device keys, cuenta cambiada, error escritura; original intacto. |
| Sync | `ui_supabase_sync_smoke.mjs`, `ui_supabase_account_switch_smoke.mjs`, `ui_cloud_device_boundary_granada_smoke.mjs` | RLS, revisión remota nueva, cambio A-B-A, sesión aislada, sin declarar proveedor real por mock. |
| Update/runtime | `ui_auto_update_smoke.mjs`, `windows_launch_smoke.ps1`, `visual_release_gate.py`, `.github/workflows/build-test-windows.yml` | Setup real, Portable, payload, versión, descarga/hash, update in-place, mismo PID/HWND, captura Home/About. |

Confirmar nombres actuales y ejecución del workflow, no asumir todo está cubierto por un comando. Windows-first: no nuevo desarrollo ni gate específico Android previo a próxima estable Windows; checks compartidos aplicables siguen. Preservar APK/versionCode/certificado/manifest/feed existentes. La ruta de distribución debe probar que latest Windows-only no rompe descubrimiento de Android. No sobrescribir releases pareadas. El destino debe verificar provenance fuente, exact-source gates, mismo payload y checksum, predecesor oficial, pruebas de instalación/upgrade y aceptación aplicable. No afirmar firma Authenticode si no está configurada. No publicar si una prueba Windows requerida falla o el publisher no puede garantizar integridad.

## Backups y pruebas reales
Preflight puede devolver warnings o bloqueo, no elige backup ganador; triage compara IDs/historia, no solo recuentos. Converter produce copia nueva, nunca overwrite, filtra con allowlist real y falla cerrado en estados conflictivos. No volcar datos sensibles en stdout, artefactos o issues. Un sentinel de filesystem preservado no prueba toda migración semántica: verificar misiones, diario, XP, capítulos, idioma, alarmas, MP3/IndexedDB y cuentas cuando aplique. Cuenta real/proveedor y Galaxy físico son gates separados según alcance, no inventar su aceptación. Windows puede publicarse según decisión vigente sin reactivar Android, pero no etiquetar aceptación integral de ambas plataformas. No usar backups originales del usuario en CI. Release normal: Setup recomendado, Portable, checksum, updater y manifest; revisar `michel-s-life-releases` y auditoría posterior.

## Referencias de verificación — repo dueño

- [`docs/BACKUP_PREFLIGHT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/BACKUP_PREFLIGHT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/BACKUP_PREFLIGHT.md)
- [`docs/RECOVERY_LOSS_TRIAGE.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RECOVERY_LOSS_TRIAGE.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RECOVERY_LOSS_TRIAGE.md)
- [`docs/SAFE_LEGACY_BACKUP_CONVERSION.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/SAFE_LEGACY_BACKUP_CONVERSION.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/SAFE_LEGACY_BACKUP_CONVERSION.md)
- [`docs/RELEASE_CHANNEL.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RELEASE_CHANNEL.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RELEASE_CHANNEL.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)
- [`.github/workflows/build-test-windows.yml`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/.github/workflows/build-test-windows.yml) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/.github/workflows/build-test-windows.yml)
- [`tools/release_smoke_test.py`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/tools/release_smoke_test.py) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/tools/release_smoke_test.py)
- [`tools/visual_release_gate.py`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/tools/visual_release_gate.py) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/tools/visual_release_gate.py)

## Referencias — Main Repo

- [`standards/RELEASE_PROTOCOL.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/RELEASE_PROTOCOL.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/RELEASE_PROTOCOL.md)
- [`standards/RENDERED_UI_RELEASE_GATE.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/RENDERED_UI_RELEASE_GATE.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/RENDERED_UI_RELEASE_GATE.md)
- [`standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md)
- [`standards/RELEASE_INTEGRITY_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/RELEASE_INTEGRITY_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/RELEASE_INTEGRITY_STANDARD.md)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
