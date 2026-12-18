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
