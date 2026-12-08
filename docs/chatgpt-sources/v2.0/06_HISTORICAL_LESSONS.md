# Michel’s Life — Lecciones históricas y no regresión

**Source 06/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

No son incidentes necesariamente abiertos. Consultar estado actual y distinguir mecanismo reproducido de causa física confirmada.

| Incidente / decisión | Lección | Prevención |
|---|---|---|
| Lovable rechazado 22-oct | Demo genérica reemplazaba visual y semántica real por checkboxes/datos hardcoded; sin baseline comparable. | Capturar app real y mismo estado, inventario de paridad, aprobar redesign específico antes de gasto; mantener diseño. |
| PR #56 cloud 11-oct | Backup casi indiscriminado de localStorage incluía sesiones y device metadata; restore podía sobrescribir login de otro equipo. No prueba fuga real. | Allowlist canónica y RLS; negativo con fake tokens/remoto A-B-A; sesión/device propios sobreviven restore. |
| Backup legado | Dos estados discrepantes o IDs duplicados no se pueden resolver por tamaño/fecha. | Offline preflight y triage sin mutación; copia create-only, sin secretos, comparar IDs y eventos; recuperación explícita. |
| Música clásica #230 | Fragmentos estaban en desplegable Audio al final, nombres Dreamy/Cinematic; dueño no los veía. | Sección visible, reproducción y cambio real, no llamar fragmentos obras completas; mantener tonos previos. |
| #237 audio | Navegar pista/colección podía alterar pausa y archivo de pistas no cargadas. | Test pausa→switch, archive/restauración, persistencia; no autoplay no pedido. |
| #248 Windows WebView2 | Instalación/launch/mismo PID podían pasar mientras confirmación onboarding/captura real fallaba. | Input real, hit-test, persistencia onboarding, capturas únicas, exact-head; causa definitiva no probada en corte. |
| #249 build local | Icono y versión frontend pueden divergir del binario si materialización/bootstrap incorrectos. | Marcadores coincidentes, PE x64, regresiones negativas, validar build local real por separado del contrato CI. |
| File Steward destino | Conflicto Git por escritura concurrente y verificador que exigía una vieja versión. | Regenerar con HEAD fresco, no force, allowlist de reportes, validar latest dinámico y assets reales. |
| Pausas contradictorias | Documento de octubre decía Windows pausado/Android-first; README 8-dic invierte prioridad. | Consultar decisión más reciente; no reactivar Android/Developer ni gate móvil por un contrato antiguo. |

## Estrategia ante errores del dueño
Preguntar por versión, plataforma, pasos y síntoma solo si no está disponible; recuperar log y reproduce con datos sintéticos. Identificar si defecto es estado, UI, host, generado, installer, updater o proveedor. Reproducir en fuente real y artefacto, proteger estado, añadir negativo y verificar raíz/detección. No tocar diseño aprobado para resolver fallo de un control. Si un texto test quedó viejo tras cambio válido, conservar criterio semántico. Si un diálogo WebView2 falla en runner, no sustituirlo por screenshot de HTML o asumir causa física; evidencia separada. No pedir usuario usar artefacto candidato como si fuera release; ofrecer estable oficial cuando verificada. En fallo de backup o pérdida, no elegir automáticamente copia antigua ni resetear: inspeccionar y preservar originales antes de recomendar restore. Cuando falla sync, comprobar cuenta, board, revisión, RLS y proveedor sin exponer valores ni subir datos. Registro en bitácora y maestro para regla reusable; no contar diagnóstico repetido como arreglo.

La preservación de datos y experiencia diaria son el criterio central: prueba que abre la app no prueba que recupera progreso; un PNG bonito no prueba que Focus funcione; una compilación firmada no prueba que Galaxy despierte a tiempo; una sesión de prueba no acredita login real. Mantener gates y su tipo de evidencia separados.

## Referencias de verificación — repo dueño

- [`docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md)
- [`docs/INFRASTRUCTURE_AUDIT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/INFRASTRUCTURE_AUDIT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/INFRASTRUCTURE_AUDIT.md)
- [`docs/BACKUP_PREFLIGHT.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/BACKUP_PREFLIGHT.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/BACKUP_PREFLIGHT.md)
- [`docs/RECOVERY_LOSS_TRIAGE.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/RECOVERY_LOSS_TRIAGE.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/RECOVERY_LOSS_TRIAGE.md)
- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)
- [`docs/CURRENT_HANDOFF.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/CURRENT_HANDOFF.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/CURRENT_HANDOFF.md)

## Referencias — Main Repo

- [`standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/AGENT_RECURRENCE_PREVENTION_STANDARD.md)
