# Michel’s Life — Operación Granada Windows-first

**Source 03/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Secuencia obligatoria para una Granada extensa
Una sola invocación activa normalmente 3–6 entregables sustanciales relacionados o un flujo completo de alto impacto. No son 3–6 PR obligatorios. No terminar por cumplir un número de minutos, una primera corrección o un diagnóstico. Priorizar P0, convergencia, código utilizable y aceptación. La amplitud no permite pisar trabajo ajeno ni inventar ejecución en segundo plano.

1. Antes de escribir, identificar el objetivo y ámbito autorizado; leer AGENTS y protocolo vigente del maestro, contrato hijo, bitácora, progreso y fuentes que poseen el comportamiento. Consultar HEAD, issues sin contar PR, PR abiertos/drafts/apilados, claims, checks y releases. Registrar base y gates. Explicar el cambio y anunciar avance global con hitos verificados; si falta denominador, `baseline_pending` y `null`.
2. Revisar cada PR por su diff y dependencias. Si hay más de 12 PR totales, más de 8 PR de implementación o más de 3 frentes funcionales, FREEZE de frentes nuevos no críticos. Priorizar fallos P0/CI, integración y saneamiento. No contar cierre administrativo como avance funcional. Excepciones justificadas: P0, reparación que desbloquea PR existente o mandato explícito imposible en frentes actuales.
3. Reservar paquetes independientes con claim y alcance de archivos. Reusar infraestructura y pruebas. Implementar, reproducir fallo y añadir regresión negativa. Mientras CI externo está en cola, avanzar otro paquete elegible no solapado; consultar resultados reales cuando estén disponibles en sesión. Si dos intentos equivalentes no producen progreso, cambiar estrategia, guardar evidencia y punto de reentrada, pasar a un frente seguro.
4. Integrar solo con checks aplicables del SHA exacto y base vigente. Si la base cambió, reconciliar sin sobrescribir trabajo ajeno y revalidar el delta. Para cerrar un histórico sin merge, demostrar ausencia de delta único o decisión del dueño, identificar sucesor, SHA, run y pendientes; preservar ramas, evidencia y comentarios. No cerrar issue por tener un documento o un test en cola.
5. Cerrar únicamente en corte natural, objetivo cumplido, trabajo seguro agotado o límite real de acceso/herramientas. Informar cuál. No ofrecer una nueva orden Granada como sustituto de ejecutar lo que ya se autorizó. No prometer actividad del chat tras el turno.

## Progreso y sincronización
Medir la ruta finita en hitos de aceptación verificables (no líneas ni esfuerzo); no reducir denominador ni subir porcentajes por CI en cola, merges sin evidencia requerida o documentos. Informar antes→después, X/Y, fase y pendientes. Cada Granada actualiza `.michelslab/project-progress.json`, `docs/PROJECT_PROGRESS.md`, bitácora propia, README cuando corresponda, y ambos `reports/project-progress.json` y `reports/PROJECT_PROGRESS.md` en el maestro. Verificar commit real del master main; si falla, `MASTER_SYNC_BLOCKED` con SHA, razón y reentrada. El maestro conserva resúmenes, el hijo evidencia detallada. No editar informes de otro producto ni pisar actualizaciones concurrentes.

## Decisión de cierre
| Estado | Acción |
|---|---|
| CI rojo | Leer job exacto, reparar causa, preservar cobertura y probar otra vez. |
| CI en curso | Continuar frente independiente autorizado; no presentar PASS. |
| Claim activo ajeno | No intervenir, escoger otra tarea; informar colisión. |
| Claim stale | Comprobar proceso, rama, diff y handoff antes de recuperar. |
| PR listo | Validar propietario, base, SHA y gates antes de integrar. |
| Gate físico/proveedor pendiente | Mantener pendiente; no simular aceptación ni ejecutar contra datos reales sin autorización. |
| No hay más trabajo seguro | Cerrar con evidencia, bloqueo y reentrada. |

Cierre de chat: paquetes funcionales, pruebas y SHAs, integración, publicación real o ninguna, aceptación física separada, inventario antes/después, claims, pendientes, progreso central comprobado o bloqueo y decisiones no solicitadas. Una respuesta clara con enlaces, no decenas de informes inconexos.

## Campañas de alto impacto específicas
1. Windows instalado: resolver fallos de onboarding/input/render real, probar Setup/Portable, minimizar/reabrir misma instancia, icono, UI, audio, Focus, alarmas y Settings. No sustituir captura WebView2 por mock browser ni una vista sintética sin identificación. Reusar baseline y suite nativa del PR activo.
2. Estado y actualización: revisar backup/restore, preflight, archivos personales, cuenta/board y migración desde la estable real; verificar instalador previo, hash, payload, actualización y rollback. No iniciar reset de datos como atajo de QA.
3. Construcción reproducible y distribución: validar pipeline local y CI, fuente materializada, AppBundle y versión, Setup/Portable, feed separado y destino. Converger PR existentes antes de nuevos frentes; publicación protegida solo si los gates Windows vigentes pasan, conservar Android firmado y feed intactos.
4. Funcionalidad diaria: completar un flujo de Focus/Alarmas/Misiones/Música y sus regresiones de estado/idioma. No rediseñar dashboard ni cambiar temas aprobados como efecto lateral.

Los PR #248 (Windows), #249 (build local) y destino #25 eran frentes observados; revalidar antes de escribir. No reactivar #244 Android ni #166 por costumbre durante pausa. La coexistencia de documentos viejos Android-first exige leer README y órdenes actuales. No considerar que compilación Android verde desbloquea Windows. Una Granada Windows puede incluir tests de fuente compartida pero no nuevos desarrollos o empaquetados Android. El indicador 8/15 observado es ruta integral histórica; si el dueño cambia alcance, explicar y acordar denominador, no reducirlo para inflar porcentaje. Registrar release Windows independiente y aceptación física separadamente.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/AGENTS.md)
- [`.michelslab/GRANADA.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/.michelslab/GRANADA.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/.michelslab/GRANADA.md)
- [`docs/CURRENT_HANDOFF.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/CURRENT_HANDOFF.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/CURRENT_HANDOFF.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)
- [`GIT_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/GIT_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/GIT_AUDIT_LOG.md)

## Referencias — Main Repo

- [`AGENTS.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/AGENTS.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/AGENTS.md)
- [`.michelslab/GRANADA.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/.michelslab/GRANADA.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/.michelslab/GRANADA.md)
- [`standards/GRANADA_CONTINUOUS_BLOCK_PROTOCOL.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/GRANADA_CONTINUOUS_BLOCK_PROTOCOL.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/GRANADA_CONTINUOUS_BLOCK_PROTOCOL.md)
- [`standards/OPERACION_GRANADA_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/OPERACION_GRANADA_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/OPERACION_GRANADA_STANDARD.md)
- [`standards/PROJECT_PROGRESS_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/PROJECT_PROGRESS_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/PROJECT_PROGRESS_STANDARD.md)
- [`decisions/2026-11-27_GRANADA_EXTENSA_UNIVERSAL.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/decisions/2026-11-27_GRANADA_EXTENSA_UNIVERSAL.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/decisions/2026-11-27_GRANADA_EXTENSA_UNIVERSAL.md)

## Referencias — distribución (repositorio separado)

- [`README.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/README.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/AGENTS.md)
- [`RELEASE_AUDIT_LOG.md`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/RELEASE_AUDIT_LOG.md) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/RELEASE_AUDIT_LOG.md)
- [`.github/workflows/verify-life-unified-release.yml`](https://github.com/michels-lab/michel-s-life-releases/blob/b8a5a995be5a8b81e1cff7d54a37d5aba765b82b/.github/workflows/verify-life-unified-release.yml) · [vigente](https://github.com/michels-lab/michel-s-life-releases/blob/main/.github/workflows/verify-life-unified-release.yml)
