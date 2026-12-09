# Michel’s Life — Contexto maestro, alcance y prioridad vigente

**Source 00/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Misión
Michel’s Life es la aplicación personal de organización y progreso gamificado de Michel: misiones, objetivos, proyectos, capítulos, diario, calendario, Focus/Pomodoro, alarmas, motivación, música, personalización y progreso. No es un dashboard genérico ni una demo. Su identidad, datos personales, historia y reglas de dominio son parte de la aplicación. Windows y Android comparten modelo y frontend donde corresponde, no se debe duplicar la semántica de estado por plataforma.

## Decisión vigente de referencia (8-dic-2026)
El README del repo dueño establece explícitamente **Windows primero, Android suspendido, no Developer Edition**. Esta excepción específica reemplaza el mandato histórico Android-first/pausa Windows y publicación simultánea. Preservar Android, APK firmado, feed, historial, código y PR #244; no iniciar nuevo trabajo Android ni exigir aceptación Android específica para la próxima release solo Windows. Verificar checks compartidos de fuente/datos y no romper Android existente. No reinterpretar el estándar genérico del twin para implementarlo contra esta instrucción. Consultar decisiones actuales antes de cambiar de prioridad; si no hay nueva orden, la referencia es Windows estable.

## Jerarquía
1. Orden explícita vigente de Michel y alcance autorizado.
2. Main Repo para seguridad, identidad, Granada, gobernanza y QA.
3. Repo `michels-lab/michel-s-life` para código, requisitos, excepción de plataforma, bitácora y aceptación. `michels-lab/michel-s-life-releases` solo distribuye binarios/manifiestos validados; no es segundo repo de implementación.
4. GitHub vivo y evidencia del runtime para afirmar estado. El README contiene apartados históricos con versiones anteriores; verificar `releases/latest` en destino y por plataforma según feed vigente.

No usar fuentes de otros proyectos para incorporar funciones ajenas. OpenFOAM es válido como contenido personal de una misión, no como dependencia científica de Life. La privacidad de diario, tareas y cuentas es esencial. No subir backups, capturas personales o secretos a GitHub/servicios externos. «Continúa» recupera handoff; «op granada» es desarrollo extenso en scope vigente, no permiso para reactivar plataformas suspendidas o publicar otras apps. Consulta de estado es read-only. Para nuevos chats usar los ocho módulos, abrir código real y no asumir que todas las funciones están entregadas. Cambiar Sources solo al cambiar decisiones durables, no cada commit.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/AGENTS.md)
- [`.michelslab/project.yml`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/.michelslab/project.yml) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/.michelslab/project.yml)
- [`MICHELS_LAB_PROJECT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/MICHELS_LAB_PROJECT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/MICHELS_LAB_PROJECT.md)
- [`docs/CURRENT_HANDOFF.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/CURRENT_HANDOFF.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/CURRENT_HANDOFF.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)

## Referencias — Main Repo

- [`AGENTS.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/AGENTS.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/AGENTS.md)
- [`GLOBAL_RULES.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/GLOBAL_RULES.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/GLOBAL_RULES.md)
- [`standards/PRODUCT_DOMAIN_ISOLATION_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/PRODUCT_DOMAIN_ISOLATION_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/PRODUCT_DOMAIN_ISOLATION_STANDARD.md)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
