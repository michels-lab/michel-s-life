# Michel's Life — Sources para ChatGPT / Work

Archivo oficial de las fuentes de contexto entregadas al propietario, separado del código ejecutable, los datos privados, las bitácoras de ingeniería y los releases de la aplicación.

## Versiones

| Versión de Sources | Fecha | Contenido | Estado |
| --- | --- | --- | --- |
| [v2.0](v2.0/) | 2026-12-08 | 8 módulos Markdown originales; [manifiesto de integridad](v2.0/manifest.json) | Primera versión archivada |

No se dispone de una edición v1 de Michel's Life: no se crea una versión histórica ficticia. La numeración de Sources es independiente de las versiones Windows y Android.

## Uso

Subir únicamente los ocho archivos Markdown numerados de la versión elegida al proyecto Michel's Life de ChatGPT. El manifiesto y este índice no son necesarios como Sources. Consultar siempre [AGENTS.md](../../AGENTS.md), [README](../../README.md), las decisiones vigentes y el [Main Repo](https://github.com/michels-lab/Michel-Software-Standards) antes de actuar. GitHub es la fuente viva de PR, CI, claims, releases y progreso. El archivo histórico no sustituye las reglas vigentes ni autoriza publicaciones. No existe sincronización automática con los proyectos de ChatGPT por el hecho de archivar aquí los documentos.

## Mantenimiento

- Crear un nuevo directorio de versión para cada revisión entregada; conservar intactas las versiones anteriores.
- Revisar cambios durables de requisitos y arquitectura, no duplicar bitácoras ni snapshots dinámicos en cada versión.
- Mantener los ocho nombres, actualizar corte de referencia y SHA-256 del manifiesto y registrar la nueva versión en este índice mediante PR.
- Verificar integridad, privacidad, coherencia con la autoridad vigente y dominio de Michel's Life. No guardar datos de usuarios, credenciales, ni fuentes completas de otras aplicaciones aquí; cada repo conserva su propio paquete.
- Este archivo es documental: no cambia versión del producto, no activa por sí mismo instaladores ni releases y no suma hitos funcionales.

## Registro inicial

2026-12-08: incorporación de los ocho archivos originales de Sources v2.0 solicitada por el propietario; blobs cotejados byte a byte por sus identificadores Git contra los archivos entregados. Sin modificación de código ni de la distribución. Corte de referencia de los documentos: `7891cd9458545a0c60d635047cc43ad43dea4e2c`; referencia de estándares: `fc878b91a817058e842e0eaf40a1530835730237`.

## Verificación del archivo

Comprobar los SHA-256 de los ocho módulos contra `v2.0/manifest.json` antes de importar una copia; una discrepancia requiere recuperar los bytes originales, no recalcular el manifiesto para ocultarla. Los checks del PR deben ejecutarse sobre el árbol combinado con el main vigente. El fallo de interfaz de diciembre (`Diciembre · Holiday season`, run 48176036190) ocurrió en una base anterior; el main actual incluye la traducción `Holiday season` → `Temporada festiva` y pasó UI smoke 48197494056. La nueva ejecución debe confirmarlo; no se modifica el corpus archivado ni se desactiva ninguna prueba.
