# Decisiones técnicas

Registro de decisiones no especificadas en el prompt maestro (regla 1).

| Fecha | Decisión | Motivo |
|---|---|---|
| 2026-12-18 | El proyecto vive en `~/Proyectos/FromLemonsToBillions`, git local en rama `main`, un commit por hito. | Petición de la persona. |
| 2026-12-18 | El prompt maestro se guarda en `docs/PROMPT_MAESTRO.md` como fuente de verdad. | Regla 1. |
| 2026-12-18 | Los tests viven en `Assets/Tests/{EditMode,PlayMode,Balance}` en vez de `Tests/` en la raíz. | Unity solo compila código dentro de `Assets/` o paquetes. |
