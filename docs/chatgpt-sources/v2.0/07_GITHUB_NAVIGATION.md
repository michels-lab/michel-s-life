# Michel’s Life — Navegación viva y mantenimiento

**Source 07/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Mapa canónico
| Necesidad | Ruta |
|---|---|
| Prioridad vigente, versión fuente | README.md (decisión más reciente); AGENTS.md; .michelslab/project.yml |
| Progreso/handoff | docs/PROJECT_PROGRESS.md; docs/CURRENT_HANDOFF.md; .michelslab/project-progress.json |
| Logs | GIT_AUDIT_LOG.md; android/ANDROID_AUDIT_LOG.md; docs/INFRASTRUCTURE_AUDIT.md |
| UI y fuente | src/MichelsLife/frontend/index.html, módulos frontend, DesktopShell.cs, host materializado y tools/ |
| Baseline | docs/BASELINE_3.0.207.md; docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md |
| Backup | docs/BACKUP_PREFLIGHT.md; docs/RECOVERY_LOSS_TRIAGE.md; docs/SAFE_LEGACY_BACKUP_CONVERSION.md |
| Distribución | docs/RELEASE_CHANNEL.md; .michelslab/release-intents/; destino michel-s-life-releases |
| Android preservado | docs/ANDROID_PLATFORM_PARITY.md; android/; docs/ANDROID_SIGNING_OPERATOR.md |

Vivo: [PR fuente](https://github.com/michels-lab/michel-s-life/pulls), [issues](https://github.com/michels-lab/michel-s-life/issues), [Actions](https://github.com/michels-lab/michel-s-life/actions), [PR destino](https://github.com/michels-lab/michel-s-life-releases/pulls), [Actions destino](https://github.com/michels-lab/michel-s-life-releases/actions), [latest oficial](https://github.com/michels-lab/michel-s-life-releases/releases/latest). Consultar API/conector autenticado: `git/trees/main?recursive=1`, `pulls?state=open`, `actions/runs`, `releases/latest` en destino; revisar paginación, truncamiento, base y SHA. No usar latest fuente como autoridad de binarios. Verificar feed por plataforma; un tag más nuevo no necesariamente ofrece APK nueva. No afirmar acceso a provider solo por ver repo.

## Corte de orientación, NO orden de ejecución
Fuente `7891cd9458545a0c60d635047cc43ad43dea4e2c`, destino `b8a5a995be5a8b81e1cff7d54a37d5aba765b82b`. El log fuente de referencia muestra 53% (8/15), #248 Windows, #249 build local, #244 Android preservado, #166/#62 históricos; #25 destino en preparación. Consulta viva posterior devolvió #249 `b3ab8ea8`, #248 `34cff694`, #244 `54d273c1`, #166 `b7c2b5e6`, #62 `f0e8cee0`; destino #25 `23c7b3bb`. Son observaciones de momentos distintos; refrescar y no tratar como branches fijos. Latest destino observado `v3.0.235-android-v0.2.24`, 27-nov, 13 assets, preservación de Android exigida. README contiene encabezados antiguos con 3.0.231; no repetirlos como latest. Ninguna nueva publicación o aceptación se acredita por estas Sources.

## Mantenimiento
Antes de cada tarea leer decisión de prioridad, progreso/handoff, PR, exact-head CI, logs y tests del dueño; si cambia feed leer publisher de destino. Para nuevas decisiones durables actualizar solo módulos afectados con fecha, SHA y enlaces. No duplicar bitácoras, ni copiar secretos, datos privados o archivos de usuario a Sources. Si falta permiso o ruta, indicar cuál y usar árbol actual. Estas Sources sintetizan árbol, documentos y auditorías seleccionadas, no certifican código línea por línea ni ejecución física. El archivo no se sincroniza solo: el estado dinámico vive en GitHub.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/AGENTS.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)
- [`docs/CURRENT_HANDOFF.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/CURRENT_HANDOFF.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/CURRENT_HANDOFF.md)
- [`GIT_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/GIT_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/GIT_AUDIT_LOG.md)
- [`docs/RELEASE_CHANNEL.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RELEASE_CHANNEL.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RELEASE_CHANNEL.md)
- [`.michelslab/project-progress.json`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/.michelslab/project-progress.json) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/.michelslab/project-progress.json)
- [`docs/ANDROID_PLATFORM_PARITY.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/ANDROID_PLATFORM_PARITY.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/ANDROID_PLATFORM_PARITY.md)

## Referencias — Main Repo

- [`reports/PROJECT_PROGRESS.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/reports/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/reports/PROJECT_PROGRESS.md)
- [`reports/project-progress.json`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/reports/project-progress.json) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/reports/project-progress.json)
- [`reports/ACTION_QUEUE.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/reports/ACTION_QUEUE.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/reports/ACTION_QUEUE.md)
- [`AGENTS.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/AGENTS.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/AGENTS.md)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
