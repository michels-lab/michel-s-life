# Michel’s Life — Coordinación entre plataforma, fuente y destino

**Source 04/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Coordinación canónica
El Main Repo conserva `.michelslab/task-claims.json`, `.michelslab/task-handoffs.json`, `.michelslab/action-gates.json`, `reports/action-queue.json` y las herramientas `manage_task_claims.py`, `manage_task_handoffs.py`, `agent_orchestrator.py`, `parallel_agent_planner.py`, `granada_backlog_gate.py`. No inventar otra cola ni duplicar esos sistemas. Consultar metadata vigente antes de intervenir. Claim ajeno activo es stop de escritura en sus archivos y rama; claim stale no es permiso automático. Un claim puede sobrevivir a la desaparición de una señal de cola. El coordinador serializa escrituras centrales, reserva, mantiene heartbeat y completa o libera con evidencia. Si no hay permiso para reservar o no hay checkout, no fingir claim; registrar límite y evitar colisión.

Los perfiles locales app-maintainer, qa-regression y release-manager colaboran con governance-orchestrator, qa-auditor, identity-steward y release-governor del maestro. El consejo de perspectivas (contrarian, user-advocate, intelligence-architect, council, file-steward) sirve para evaluar decisiones. La existencia de un perfil o un prompt no prueba que se ejecutó un agente. Con Orca consultar `docs/ORCA.md`; con Granada Engine consultar su repo y estado real antes de usarlo; preferir recursos locales y gratuitos, verificar autenticación, cuotas, procesos, logs y artefactos. No inventar workers, supervisión o sesiones vivas.

Para trabajo simultáneo preferir repos distintos; dentro del mismo repo exigir paquetes `parallel_safe`, scopes distintos, contratos y archivos disjuntos. Separar código, QA y release sin convertirlos en ramas redundantes. Antes de merge, revisar base, diff, SHA y tests. No force-push, ni modificar trabajo activo ajeno. Si un agente se detiene, comprobar terminado, error, cuota, espera, claim, dependencia o proceso muerto por evidencia; no asumir causa. Mantener reentrada verificable para el siguiente chat.

Handoff mínimo: repo, task-id, owner, rama, base SHA, head SHA, archivos y contratos ocupados, entregables, pruebas/comandos reales, run/job/PR, resultados, gate faltante, bloqueo, siguiente paso y estado del claim. Excluir datos privados, tokens, credenciales, material de firma y archivos personales. No exigir que Michel recuerde el último commit: recuperar y contrastar handoff y GitHub.

Roles funcionales no implican agentes realmente lanzados: quien coordina responde por admisión e integración; quien mantiene modifica fuente propietaria; QA verifica defecto y exactitud; release-manager verifica artefactos y canal; identity-steward valida activos y aspecto. La bitácora permanece en la app, el maestro solo registra evidencia agregada y decisiones reutilizables.

## Dueños específicos
Windows host/instalador, frontend compartido, Focus/audio/alarma, dominio misiones/XP, cloud/backup, build AppBundle y destino release son fronteras que pueden compartir contratos. Dos PR que tocan el mismo frontend aunque uno sea de Android y otro Windows pueden solaparse; revisar funciones, scripts de overlay y tests antes de reconciliar. Un PR de destino solo publica activos verificables, no corrige dominio. Coordinar un solo SHA de fuente y manifest/intent de destino, no copiar funciones entre repos. Preservar pares publicados anteriores y APK firmado; durante pausa no abrir frentes Android ni Developer. Los perfiles de QA y auditoría internos no crean Developer Edition.

Durante Windows-first, la prioridad de integración es el PR fuente actual de Windows y la ruta de build reproducible, más destino protegido. Si el branch Android previo ocupa archivos, no force ni rebase ajeno; conservar como handoff y evitar graft accidental. No usar metadata antigua de claims para asumir trabajo libre. Consultar `.michelslab/release-intents/` y `candidate-intents/` reales, distinguir intención histórica consumida de nueva orden. No crear intent ni ejecutar publisher con nombre parecido sin leer inputs, restricciones y SHA. Verificar que un job de preflight no publica ni muta canal.

Para datos privados, el agente de cloud no debe acceder a la cuenta real sin autorización; usar fixtures sintéticas, redacción y pruebas RLS. Si falta acceso a Windows físico o proveedor, dejar gate pendiente y continuar código permitido. Handoff de datos incluye versión, schema, tipo de backup, cuenta/board redactados, revisión y qué se preservó, nunca tokens, diario, rutas privadas o MP3. Handoff Windows incluye SHA del build, Setup/Portable, origen, perfil aislado, versión anterior probada, run/job y comportamiento real. El dueño recibe una sola síntesis verificable.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/AGENTS.md)
- [`docs/CURRENT_HANDOFF.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/CURRENT_HANDOFF.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/CURRENT_HANDOFF.md)
- [`docs/RELEASE_CHANNEL.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RELEASE_CHANNEL.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RELEASE_CHANNEL.md)
- [`docs/INFRASTRUCTURE_AUDIT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/INFRASTRUCTURE_AUDIT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/INFRASTRUCTURE_AUDIT.md)

## Referencias — Main Repo

- [`docs/AGENT_OPERATING_PROTOCOL.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/docs/AGENT_OPERATING_PROTOCOL.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/docs/AGENT_OPERATING_PROTOCOL.md)
- [`docs/ORCA.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/docs/ORCA.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/docs/ORCA.md)
- [`.michelslab/task-claims.json`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/.michelslab/task-claims.json) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/.michelslab/task-claims.json)
- [`.michelslab/task-handoffs.json`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/.michelslab/task-handoffs.json) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/.michelslab/task-handoffs.json)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
