# From Lemons to Billions · Guía para Claude Code

Tycoon incremental 3D en primera persona, satírico, para Steam (Windows, macOS, Linux). Unity 6.3 LTS + URP.
**Fuente de verdad:** `docs/PROMPT_MAESTRO.md`. Si algo no está ahí, elige lo más simple que respete los pilares y anótalo en `docs/DECISIONES.md`.

## La persona
- No programa y habla español. Todas las decisiones técnicas son nuestras; las de diseño ya están tomadas: no cambiarlas sin preguntar.
- Al cerrar cada hito: tests en verde, sin warnings nuevos, `docs/PROGRESO.md` al día y una lista corta de "qué probar a mano" en español sin jerga.
- No subir nada a remotos, no crear repos en GitHub, no publicar en Steam sin preguntar. Commit local por hito.

## Reglas
1. Hitos M0 → M12 en orden (§21). No avanzar con tests en rojo.
2. Todo reproducible por código: escenas, prefabs, materiales y ciudades salen de builders en `Assets/Editor/Builders/` (menú `Lemons/Build/...`).
3. Simulación separada: `Lemons.Core` es C# puro, sin `UnityEngine`. Unity solo dibuja, suena y traduce input en comandos.
4. Balance en `Assets/Data/*.json`. Ningún número mágico de economía en el código.
5. Tests: EditMode (núcleo), PlayMode (humo), Balance (simulador, ±20 % de §6.5, < 2 min). Todo con `scripts/test.sh`.
6. Solo assets CC0 o generados por código, registrados en `CREDITS.md`.
7. Nada de marcas, personajes ni interfaces de juegos reales. Sin micropagos, anuncios ni telemetría.
8. Ningún texto visible codificado: Unity Localization, EN y ES escritos por separado.
9. Ante la duda entre más contenido y más acabado: más acabado.

## Arquitectura (§20)
- `Assets/Scripts/Core` (Lemons.Core), `Game` (Lemons.Game), `UI` (Lemons.UI, UI Toolkit), `Platform` (Lemons.Platform, Steam y disco).
- Tick fijo de 10 Hz, `GameState` serializable, comandos (`BuyLevelCommand`, ...), bus de eventos tipado, RNG con semilla, sin singletons con estado (`GameContext`).
- Números grandes en `double`. Compra en bloque con suma geométrica cerrada.
- Guardado JSON versionado, 3 copias rotativas, escritura atómica, migraciones.

## Entorno de desarrollo
- Máquina de la persona: Linux Mint 22.3 (base Ubuntu 24.04), 2 núcleos, ~7,5 GB RAM, gráfica Intel UHD 600. Es justa para el editor: preferir batchmode y tests del núcleo fuera del editor.
- Plugin de Unity para Claude Code: `unity@unity-agent-plugin` (skills + Unity CLI; `unity status`, `unity pipeline install`).
