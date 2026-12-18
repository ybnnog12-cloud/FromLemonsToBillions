# Decisiones técnicas

Registro de decisiones no especificadas en el prompt maestro (regla 1).

| Fecha | Decisión | Motivo |
|---|---|---|
| 2026-12-18 | El proyecto vive en `~/Proyectos/FromLemonsToBillions`, git local en rama `main`, un commit por hito. | Petición de la persona. |
| 2026-12-18 | El prompt maestro se guarda en `docs/PROMPT_MAESTRO.md` como fuente de verdad. | Regla 1. |
| 2026-12-18 | Los tests viven en `Assets/Tests/{EditMode,PlayMode,Balance}` en vez de `Tests/` en la raíz. | Unity solo compila código dentro de `Assets/` o paquetes. |
| 2026-12-18 | `ProjectSettings/` y los assets de URP de `Assets/Settings/` se copian de la plantilla oficial "3D (URP)" de Unity 6.3; se descartan la escena de ejemplo y el tutorial. | Es la forma más simple y fiable de tener URP configurado; esos assets no son contenido del juego. |
| 2026-12-18 | Cinemachine 3 se añade cuando haga falta (M2): la versión que trae el editor en caché es la 2.x. | Evitar fijar a ciegas una versión del registro que podría no resolver. |
| 2026-12-18 | El "Toque del Jefe" se da por agotado cuando queda menos de medio tick. | Restar 0,1 en `double` deja residuos de 1e-16 que lo mantenían activo para siempre. |
| 2026-12-18 | Inicio de sesión de Unity: CLI actualizada a 1.4.0 y sesión guardada en archivo propio (`unity auth login --insecure-storage`, sin llavero del sistema). Licencia Personal activada con `unity license activate --personal`. | El llavero GNOME de esta máquina anuncia una colección "login" que no existe y la CLI se quedaba esperándolo para siempre. Detalle en `docs/BUILD.md`. |
| 2026-12-18 | Unity se ejecuta en una máquina en la nube (Linux), no en el PC de la persona. Editor instalado con la CLI de Unity en `~/Unity/Hub/Editor/6000.3.31f1` con módulos Windows (Mono) y Linux (Mono, viene de serie). | El PC de la persona es demasiado justo para el editor; petición suya. |
| 2026-12-18 | El entorno de la nube permite solo los servidores de Unity necesarios (descarga, versiones, paquetes, inicio de sesión, licencias). Los de analítica de Unity siguen bloqueados y no hacen falta. | Mínimo acceso necesario; regla 7 (sin telemetría). |
| 2026-12-18 | Test de humo PlayMode de M0: crea el componente `HelloLemon` y comprueba que escribe la línea de arranque. | Criterio de M0 ("pasa con un test trivial") con el mínimo coste. |
| 2026-12-18 | Se aceptan los cambios que Unity hace solo en `ProjectSettings/` y `Assets/Settings/` al abrir el proyecto por primera vez (actualización de formato de URP). Analítica, informes de fallos, anuncios y compras siguen desactivados. | Son actualizaciones automáticas de formato; dejarlas fuera haría que se repitieran en cada apertura. |
