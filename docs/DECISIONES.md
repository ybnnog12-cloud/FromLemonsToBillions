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
| 2026-12-18 | Las máquinas trabajan solas: una estación sin empleados pero con máquina rinde como 2 empleados (`MachineSoloWorkforce`). | El prompt pide máquinas pero no dice cuánto rinden sin nadie; 2 hace que comprarla se note. |
| 2026-12-18 | Una estación vacía la cubren los compañeros al 35 % de la plantilla del resto (`CoverShare`). | Que un negocio con un solo empleado funcione (más lento) sin que el jugador tenga que llenar cada puesto. |
| 2026-12-18 | Huelga: si la moral media pasa un día entero por debajo de 20 hay aviso; si sigue otro día, huelga. Esperar recupera 15 de moral al día y la huelga acaba al llegar a 35. | Da tiempo a reaccionar al aviso y hace que esperar sea posible pero lento. |
| 2026-12-18 | A los huelguistas no se les paga y el negocio se para. | Lo más simple y lo que el jugador entiende sin explicación. |
| 2026-12-18 | "Cambiar por máquinas" compra las máquinas que falten y despide a toda la plantilla (−20 de reputación). | Es la salida cara y cínica; el coste se ve en el botón. |
| 2026-12-18 | Los gerentes rellenan solos estaciones vacías con el candidato más rápido, suben el sueldo un escalón ante un aviso de huelga y dan +8 de moral. Su precio por negocio está en `employees.json`. | Que un negocio pueda funcionar solo, que es el criterio de M3. |
| 2026-12-18 | Los candidatos se renuevan cada día (3 por negocio); el cazatalentos cuesta 40 $ y los renueva al momento. La oferta del primo no caduca. | Variedad sin tener que gestionar una bolsa de trabajo. |
| 2026-12-18 | Honradez: cada punto por debajo de 5 pierde un 1 % de la caja; amabilidad: cada punto por encima de 3 sube un 3 % las propinas. | Los atributos tienen que notarse en el dinero sin ser decisivos. |
| 2026-12-18 | La política de sueldo, horas extra y ventajas es por negocio, no por empleado. | Menos clics; la diferencia entre empleados la ponen los rasgos. |
| 2026-12-18 | Los nombres de los empleados son inventados y no se traducen. | Son nombres propios. |
| 2026-12-18 | Tutorial: tras la primera mejora llega el primo Nico (rasgo "de la familia", cobra la mitad) y hay que contratarle antes del objetivo de ahorro. | Enseña a contratar dentro del propio juego. |
| 2026-12-18 | El panel de gestión se abre con Tab (Select en mando) y Esc lo cierra antes de pausar. Se pinta con UI Toolkit desde código, sin UXML. | Coherente con el HUD de M2; todo reproducible por código. |
| 2026-12-18 | Mientras el jugador atiende el mostrador, la plantilla sirve al segundo de la cola. | Evita que un empleado "robe" el cliente del minijuego. |
| 2026-12-18 | Los empleados en 3D reutilizan el cuerpo de los clientes con delantal y gorra; salen de la puerta del edificio más cercano por el este. | Mismo estilo, sin modelos nuevos. |
| 2026-12-18 | El juego acepta `-lemons-shots <carpeta>` para montar escenas fijas, guardar capturas y cerrarse (solo herramienta de revisión; sin el argumento no hace nada). | En la nube no hay pantalla ni editor con ventana para revisar el aspecto. |
| 2026-12-18 | M4: la ciudad se dibuja por trozos de 5 × 5 teselas, juntando en una sola malla todas las piezas del mismo material (con colores por vértice) y cajas de colisión simples aparte. | La gráfica integrada de la persona no aguanta miles de objetos sueltos. |
| 2026-12-18 | La ciudad se coloca de modo que el puesto de limonada quede donde estaba en M2 (calle del paseo marítimo). | Las partidas y pruebas de M2 y M3 siguen valiendo. |
| 2026-12-18 | Las vallas entre dos barrios se quitan solo cuando los dos están abiertos. | Así no se puede entrar por la puerta de atrás en un barrio sin permiso. |
| 2026-12-18 | Precios de permisos: El Puerto 2.000 $, Centro 60.000 $, Polígono 400.000 $, Distrito Tech 900.000 $, La Colina 1,5 M$ (en `city_01.json`). El sobre cuesta el 60 % y −10 de reputación, y solo se ofrece con reputación −20 o peor. | El prompt pide permiso o sobre pero no da cifras; así encajan con los hitos de §6.5. |
| 2026-12-18 | Patinete 450 $ (al abrir El Puerto) y coche 9.000 $ (al abrir Centro), en `vehicles.json`. | Asequibles cuando abres el barrio correspondiente. |
| 2026-12-18 | Los minijuegos 2 a 6 se juegan en una ventana dibujada en pantalla con un cursor que se mueve con el ratón o el stick; E hace la venta rápida y clic derecho deja el mostrador, igual que en la limonada. | Mismos controles en todos; funciona con mando. |
| 2026-12-18 | En el arte latte el "logo de tu empresa" es un limón dibujado, y los clientes comentan con frases de galimatías sin emoji. | La fuente del juego no tiene emoji y no queremos depender de una fuente extra. |
| 2026-12-18 | El gimnasio resta 1 de reputación por cada cliente retenido de forma perfecta, sin bajar de −20. | El chiste de §7: cuanto mejor lo haces, peor te ven. |
| 2026-12-18 | Los negocios 7 a 10 tienen su local en la ciudad con un cartel de "próximamente"; se podrán abrir en hitos posteriores. | M4 pide los negocios 1 a 6; así la ciudad no tiene huecos. |
| 2026-12-18 | El tráfico y los peatones son decorativos: no compran ni cuentan para la demanda. Los coches paran si tienen algo delante y no hay atropellos. | §4.1: sin daños ni atropellos; los clientes de verdad siguen saliendo de la simulación. |
| 2026-12-18 | El coche del jugador es descapotable. | Desde dentro de una cabina cerrada el contorno del estilo toon taparía la vista. |
| 2026-12-18 | El destino del mapa se marca con un clic y se ve en pantalla como un pin con los metros que faltan; en el mapa se dibuja la línea recta. No hay marcadores del rival todavía. | Es la guía más simple que funciona; el rival llega en un hito posterior. |
| 2026-12-18 | Noche de 21:30 a 5:00 con transiciones de hora y media; de noche se encienden ventanas y farolas. La lluvia se ve como partículas alrededor del jugador. | §5.4 pide noche con luces y clima diario sin dar más detalle. |
| 2026-12-18 | La limonada y los tacos cierran a las 24:00 en vez de a las 22:00. | Con el día de 15 minutos, cerrar a las 22:00 dejaba un bache de ingresos que rompía el balance de §6.5. |
| 2026-12-18 | El patrimonio del HUD es el dinero más una parte de lo invertido en los negocios (`BusinessBookValue` en `economy.json`). | Una forma simple de "lo que vales" hasta que haya inmuebles. |
| 2026-12-18 | `scripts/core.sh` compila y prueba el núcleo (y el simulador de balance) sin abrir Unity. | La máquina de la persona va justa con el editor. |
| 2026-12-18 | Para depurar, `LEMONS_DEV=1` hace compilaciones de desarrollo (con números de línea en los errores). Las que se entregan son normales. | Solo ayuda a encontrar fallos. |
| 2026-12-18 | Las mallas de la ciudad (`Assets/Art/Generated/Meshes/City`, unos 80 MB) no se guardan en git: las rehace `Lemons/Build/Regenerar todo`, que también se ejecuta antes de cada build. | Son reproducibles por código (regla 2) y harían crecer mucho el repositorio. |
| 2026-12-18 | **Cambio de diseño pedido por la persona:** el principio es bastante más difícil (food truck ~25 min, primera mudanza ~5 h), hay una tienda con artículos visibles (§11.3) y se añade el hito M4.5 de calidad, dificultad y tienda antes de M5. Actualizado en `PROMPT_MAESTRO.md` (§6.5, §11.3, §21). | La persona quiere un juego más adictivo y con más sensación de progreso. |
