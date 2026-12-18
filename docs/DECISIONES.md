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
| 2026-12-18 | M2: los niveles de las estaciones también aceleran las fases del minijuego manual (exprimir con el exprimidor, endulzar con el azúcar), con tope en `MaxPhaseSpeedMult` de `minigames.json`. | Que mejorar se note también al trabajar a mano. |
| 2026-12-18 | M2: las mejoras se compran en el propio puesto (mirar la pieza y pulsar R); el panel de gestión llega en M3. | El tutorial necesita una primera mejora antes de que exista el panel. |
| 2026-12-18 | M2: el patrimonio que muestra el HUD es igual al dinero hasta que haya bienes (M3+). | No hay nada más que valorar todavía. |
| 2026-12-18 | M2: tras el tutorial, el objetivo es "Ahorra 200 $" (`Tutorial.SaveGoal`); al lograrlo se avisa de que el food truck llega más adelante (M4). | Dar una meta clara al final de los 3 primeros minutos sin adelantar contenido. |
| 2026-12-18 | Los controles (teclado, ratón y mando) se definen en código (`LemonsInput`) en vez de en un asset de Input System. | Regla 2: todo reproducible por código; facilita los tests con input simulado. |
| 2026-12-18 | Las opciones de confort se guardan en `settings.json` dentro de la carpeta de datos del juego, con escritura atómica. Las partidas no se guardan hasta M5. | Las opciones deben sobrevivir al cerrar el juego; el guardado completo es de M5. |
| 2026-12-18 | Los clientes que se ven salen de la demanda de la simulación (llegadas a ese ritmo) y no cambian el balance; las ventas automáticas atienden al primero de la cola. | La economía sigue mandando desde Lemons.Core (regla 3). |
| 2026-12-18 | Contorno "básico" de M2: casco invertido con normales suavizadas y grosor constante en píxeles. El contorno por bordes en pantalla queda para el pulido. | Es barato y se ve bien en la gráfica integrada de la persona. |
| 2026-12-18 | Sin textos escritos en el mundo (carteles) en M2: el cartel del puesto es un limón dibujado. | Evitar textos sin traducir (regla 8) hasta tener textos en el mundo localizados. |
| 2026-12-18 | El puesto cierra a las 22:00 de juego (unos 10 minutos reales desde las 6:00); el ciclo de día y noche completo es de M4. | Hace falta un límite simple mientras no hay noche. |
| 2026-12-18 | Cinemachine no se usa en M2: la cámara del jugador y la del puesto se mueven por código. | Menos dependencias; se añadirá si alguna cámara lo necesita. |
| 2026-12-18 | Tipografía del HUD: la que trae el tema por defecto de UI Toolkit, incluida en el motor. | No es un asset externo; se cambiará por una fuente CC0 propia en el pulido si hace falta. |
| 2026-12-18 | El idioma sigue el del sistema (español si el sistema está en español, inglés si no) hasta que se elige otro en la pausa. | Lo más simple para la persona, cuyo sistema está en español. |
| 2026-12-18 | Herramienta `Lemons/Dev/Capturas de Villalimón` para revisar la escena desde puntos fijos sin abrir el editor (se guardan en `Logs/shots`, que no se sube). | En la nube no hay pantalla; sirve para revisar el aspecto. |
