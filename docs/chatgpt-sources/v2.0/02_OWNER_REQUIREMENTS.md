# Michel’s Life — Requisitos del propietario y experiencia diaria

**Source 02/07 · v2.0 · 8 de diciembre de 2026.**  
**Repositorio dueño:** [michels-lab/michel-s-life](https://github.com/michels-lab/michel-s-life).  
**Corte de referencia:** `7891cd9458545a0c60d635047cc43ad43dea4e2c`.  
**Autoridad transversal:** [michels-lab/Michel-Software-Standards](https://github.com/michels-lab/Michel-Software-Standards), corte `fc878b91a817058e842e0eaf40a1530835730237`.  
**Uso:** contexto durable de ChatGPT/Work; consultar siempre main y HEAD efectivo, decisiones y evidencia viva. Los enlaces fijados permiten revisar el corte; no certifican estado actual.

## Prioridad actual: Windows funcional antes que Android
Decisión del 8-dic en README: completar una versión Windows estable, sin más desarrollo Android ni Developer Edition. Conservar estado existente, no deshacer código ni releases Android; suspender nuevos frentes móviles hasta nueva orden. Esta decisión prima sobre documentos históricos de paridad obligatoria inmediata. Las siguientes preferencias se registran como objetivos del propietario, no afirmaciones de que ya existen.

| Superficie | Requisito / criterio de aceptación |
|---|---|
| Dashboard | Mantener identidad glass, layout aprobado de tres columnas en escritorio, misiones reales, Premium, estadísticas, capítulo y progreso. Yesterday/Tomorrow, Today y navegación clara. |
| Misiones y captura | Crear/editar/completar, recurrencia y proyectos; misión rápida con formulario funcional, no abrir panel vacío. No duplicar XP/registro por doble clic o reimportación. |
| Focus/Pomodoro | Acceso directo fuera de Settings/sidebar, experiencia inmersiva/pantalla completa, reloj visible, work/break, preset y personalizado, reset/skip/pause/resume, misión asociada, sesiones e historial. |
| Alarmas | Única/diaria/semanal, quick alarm 5/10/60 min, opciones sonido/vibración donde aplique, apagar/snooze correcto; evitar doble evento. |
| Motivación | Frases/afirmaciones visibles en Focus y alarmas sin tapar reloj ni sacrificar uso. |
| Música | Ambientar con play/pause/skip, selectores de tonos, campanas de fin y MP3 propios, colecciones y archivo; preservar elección, pausa y estado. No confundir pista breve con obra completa. |
| Configuración | Selector de color con preview vivo/flotante, colores de texto/días, temas y tipografía existentes; español completo incluido onboarding, errores y dinámicos. |
| Windows | Arranque opcional con Windows, minimizar no cerrar, relanzar misma instancia, icono correcto, notificaciones, restauración y actualizador seguro. |
| Diario/Calendar/Story | Navegación y persistencia de entradas, capítulos/proyectos y fechas; no perder historia al cambiar tema o cuenta. |
| Android (futuro) | Focus accesible, UI móvil nativa, alertas de pantalla bloqueada/otras apps y sonido/vibración con permisos; conservar firma, datos y Direct. Suspendido, no es gate Android adicional para próxima estable Windows. |

## Diseño aprobado y no regresión
`docs/BASELINE_3.0.207.md` documenta baseline de tipografía, About, Themes/backgrounds/Current Chapter y autorización Google; no implica que toda versión posterior deba volver a ese código. Históricamente el dueño pidió recuperar el aspecto general 3.0.230 conservando mejoras Focus. Comparar el baseline exacto pertinente con el actual, mismo viewport, estado, tema y datos sintéticos. Mantener logo montaña/camino/estrella, atmósfera, tarjetas, colores y densidad aprobados. Lovable UI Lab fue rechazado (22-oct); no reutilizar demo ni justificar rediseño por herramienta. Toda propuesta externa necesita aprobación expresa de diseño, comparativa y paridad; no gastar créditos ni subir datos sin permiso. Esto no impone revisión previa de cada release normal.

About: producto, autor, Michel’s Lab y redes con icono+nombre; acceso en header fijo, compacto/alto DPI. No crear Developer Edition para Life conforme excepción vigente. Las auditorías internas de QA son tooling y no son un twin entregado.

## Audio, idioma y seguridad de datos
Música clásica debe ser visible, no esconderse en desplegables; distinguir fragmentos sintetizados, grabaciones con licencia y MP3 del propietario. Importar solo contenido autorizado, conservar créditos/licencias; no usar servicios pagados sin autorización. Cambiar colección/pista no debe iniciar reproducción si estaba pausada. Alertas personales no se sincronizan como permisos/device tokens. Traducir textos generados, nombres de secciones, notificaciones, onboarding y accesibilidad; nunca alterar contenido personal (títulos de misión/diario) al traducir interfaz. Proteger XP, recurrencia, datos, cuentas y progreso al actualizar. No probar con diario real en CI.

## Referencias de verificación — repo dueño

- [`README.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/README.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/README.md)
- [`AGENTS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/AGENTS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/AGENTS.md)
- [`docs/BASELINE_3.0.207.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/BASELINE_3.0.207.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/BASELINE_3.0.207.md)
- [`docs/ANDROID_PLATFORM_PARITY.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/ANDROID_PLATFORM_PARITY.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/ANDROID_PLATFORM_PARITY.md)
- [`docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/audit/2026-10-22-granada-lovable-ui-prototype-rejected.md)
- [`docs/PROJECT_PROGRESS.md`](https://github.com/michels-lab/michel-s-life/blob/7891cd9458545a0c60d635047cc43ad43dea4e2c/docs/PROJECT_PROGRESS.md) · [vigente](https://github.com/michels-lab/michel-s-life/blob/main/docs/PROJECT_PROGRESS.md)

## Referencias — Main Repo

- [`standards/PRODUCT_IDENTITY_STANDARD.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/PRODUCT_IDENTITY_STANDARD.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/PRODUCT_IDENTITY_STANDARD.md)
- [`standards/RELEASE_PROTOCOL.md`](https://github.com/michels-lab/Michel-Software-Standards/blob/fc878b91a817058e842e0eaf40a1530835730237/standards/RELEASE_PROTOCOL.md) · [vigente](https://github.com/michels-lab/Michel-Software-Standards/blob/main/standards/RELEASE_PROTOCOL.md)
