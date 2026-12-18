# Progreso

| Hito | Estado | Notas |
|---|---|---|
| Preparación | Hecho | Unity 6000.3.31f1 (con Windows Mono y Linux) instalado y con licencia Personal en una máquina en la nube; el PC de la persona no se usa. |
| M0 · Cimientos | Hecho (2026-12-18) | Compila sin errores ni avisos en Unity. Escena `Boot` generada por builder. Test PlayMode de humo en verde (1/1). Builds de Windows y Linux correctas; la de Linux arranca y escribe "[Lemons] Arranque correcto: Hola, limón". |
| M1 · Núcleo económico | Hecho (2026-12-18) | 112/112 tests EditMode en verde dentro de Unity (`scripts/test.sh`). 10 minutos de limonada ganan 255,56 $ (rango esperado 100–400 $). |
| M2 · Primer contacto | Hecho (2026-12-18), falta la prueba de 10 minutos de la persona | Villalimón generada por código (`Lemons/Build/Villalimón`): paseo marítimo, puesto, Don Paco, clientes con NavMesh que hacen cola, HUD, menú de pausa con opciones de confort, textos EN/ES, sonidos sintetizados, estilo toon con contorno. Tests: 165/165 EditMode y 5/5 PlayMode (uno juega el tutorial y una limonada perfecta solo con teclado y ratón simulados). Builds de Windows y Linux correctas; la de Linux arranca sin errores en inglés y en español. |
| M3 · Empleados | Hecho (2026-12-18), falta la prueba a mano de la persona | Candidatos con rasgos (26) y frases de entrevista, contratar, despedir, mover, moral, sueldos, horas extra, ventajas, aviso y huelga con tres salidas (subir sueldos, pizza, máquinas) o esperar, máquinas por estación, gerentes que contratan solos y suben sueldos ante un aviso, el primo Nico en el tutorial. Panel de gestión (tecla Tab) con pestañas Negocios y Empleados. Empleados en 3D tras el mostrador; los huelguistas salen con pancartas y el portavoz abre la gestión. Tests: 196/196 EditMode y 6/6 PlayMode (uno contrata desde el panel, provoca una huelga, habla con el portavoz y la resuelve). |
| M4 · Ciudad | Hecho (2026-12-18), falta la prueba a mano de la persona | Villalimón entera generada por teselas desde `city_01.json` (30 × 30 teselas de 20 m, 6 barrios): calles, aceras, farolas, playa, puerto, parques, parcelas en venta, monumentos con chiste y la torre del rival. Barrios cerrados con vallas de obra y carteles satíricos; se abren con permiso o con sobre. Locales de los negocios 2 a 6 (tacos, lavado, cafetería, gimnasio, hotel) con su minijuego, cola y plantilla; los negocios 7 a 10 tienen cartel de "próximamente". Patinete y coche, tráfico y peatones que se apartan gritando, día y noche con ventanas y farolas encendidas, lluvia y calor, mapa con destino (M) y pestaña Ciudad en la gestión. Tests: 224/224 EditMode (el simulador de balance cumple §6.5 a ±20 % hasta la primera mudanza, en 81 s) y 7/7 PlayMode (uno compra los permisos, recorre los 6 barrios, vende en los 5 locales nuevos, conduce el coche y abre el mapa). |
| M4.5 · Dificultad, tienda y acabado | Hecho (2026-12-18), falta la prueba a mano de la persona | **Más difícil al principio:** cada venta gasta ingredientes, los clientes se van si esperan más de 25 s, los minijuegos piden más precisión y las propinas premian hacerlo perfecto; el primo no llega hasta que mejoras el puesto. Food truck a ~23 min y primera mudanza a ~4 h 20 min en el simulador. **Tienda:** el Bazar El Chollo (junto al puesto) vende 24 artículos que se ven en el mundo: adornos para cada negocio, herramientas que facilitan los minijuegos y ropa que se ve en tus manos (guantes, reloj, anillos, traje). Lo que compras aparece con un salto y confeti cuando lo miras. **Animaciones:** la gente anda, trabaja, celebra y se enfada moviendo brazos y piernas; tus manos hacen un gesto distinto en cada minijuego; las monedas vuelan al contador; carteles de ¡HITO! al llegar a los niveles 10, 25, 50 y 100, y el puesto se va adornando (guirnalda, limón gigante, alfombra roja, mostrador de oro). **Gráficos:** árboles al viento, mar con destellos y calidad Automática/Baja/Media/Alta en la pausa (Baja ~60 % más rápida). Tests: 238/238 EditMode (balance a ±20 % de §6.5 en ~25 s) y 9/9 PlayMode. |
| M5 · Guardado, offline, ajustes e idiomas | Hecho (2026-12-18), falta la prueba a mano de la persona | **Pantalla de título** con la ciudad al atardecer detrás y **3 ranuras** de partida (continuar, nueva, borrar con confirmación). **Guardado robusto:** automático cada 60 s, al salir y con "Guardar y volver al título"; cada ranura tiene 2 copias anteriores, escritura atómica, suma de control y migración desde la versión anterior; si el archivo está dañado se recupera la copia anterior y se avisa. **Informe del contable** al volver: lo que ganaron tus gerentes mientras no estabas (hasta 8 h), menos ingredientes, sueldos e impuestos, con un comentario sarcástico. **Ajustes completos** (en la pausa y en el título): comodidad, controles, imagen (calidad, pantalla completa, sincronía vertical, tamaño de la interfaz 75-150 %), sonido (general, efectos, voces) e idioma, con botón de valores por defecto. **Mando:** B vuelve atrás o cierra, LB/RB cambian de pestaña, la cruceta ya no abre el mapa encima de los menús y el foco no se pierde al pulsar. **Idiomas:** una prueba recorre HUD, gestión, pausa, ajustes, título e informe en inglés y no encuentra ni un texto en español. Tests: 258/258 EditMode y 14/14 PlayMode. |

## Plan de M0 y M1 (resumen)
1. Crear el proyecto Unity 6.3 LTS con URP desde batchmode y añadir paquetes (Input System, Cinemachine 3, Localization, AI Navigation, Test Framework, Newtonsoft JSON, ProBuilder).
2. Crear la estructura de carpetas de §20.2 y los asmdefs Core/Game/UI/Platform, con Core sin referencias a UnityEngine.
3. Builder de editor que genera una escena vacía con el texto "Hola, limón" (menú `Lemons/Build/Escena inicial`).
4. `scripts/test.sh` que lanza Unity en batchmode con EditMode, PlayMode y Balance y resume resultados; `scripts/build.sh` para Windows/Mac/Linux.
5. Test trivial y build de Windows que arranca: cierre de M0.
6. M1: `GameState`, negocios, estaciones, niveles y costes `coste_base × r^n` con compra ×1/×10/×100/Máx por suma geométrica.
7. M1: demanda (hora, clima, reputación, precio con elasticidad, cuota rival), capacidad por cuello de botella, ventas, ingresos, sueldos, mantenimiento e impuestos.
8. M1: formato de números ES/EN y notación científica; carga de JSON de `Assets/Data` con validador.
9. M1: ≥ 60 tests EditMode y un test que simula 10 minutos de limonada con ingresos en rango.
10. Commit local al cerrar cada hito y lista de "qué probar" para la persona.

## Qué probar a mano (M0 y M1)
1. Descarga el zip de Windows, descomprímelo en una carpeta y abre `FromLemonsToBillions.exe`.
2. Debe salir una ventana de fondo verde azulado con el texto amarillo grande "Hola, limón" en el centro.
3. Cierra la ventana (Alt+F4). No debe salir ningún mensaje de error.
4. Nada más que probar a mano en M1: es la economía por dentro, sin gráficos; la prueban los 112 tests automáticos.

## Qué probar a mano (M2)
Juega unos 10 minutos sin leer esto primero y luego repasa la lista:
1. Al abrir el juego estás en una calle junto al mar. Arriba a la izquierda, una nota amarilla te dice qué hacer. ¿Lo entiendes sin ayuda?
2. Muévete con W A S D, mira con el ratón, corre con Mayúsculas y salta con Espacio.
3. Acércate al señor mayor del bastón (Don Paco), míralo y pulsa E varias veces: te explica el negocio y se va a sentar al banco.
4. Ve al puesto amarillo, mira el mostrador y pulsa E. La vista se pone detrás del mostrador.
5. Cuando haya un cliente delante: mantén el clic izquierdo para exprimir el limón (suéltalo cerca de la marca alta de la barra, sin pasarte), gira la rueda del ratón para echar azúcar hasta la zona verde, haz clic para confirmar y otro clic para servir. Debe sonar la caja y subir el dinero.
6. Sal del puesto con clic derecho. Mira el exprimidor o el bote de azúcar y pulsa R para mejorarlo (si tienes dinero suficiente).
7. Pulsa Esc: se abre la pausa. Prueba a cambiar el idioma, el campo de visión, la sensibilidad del ratón, el balanceo de la cámara y la forma del punto de mira. Vuelve con "Seguir".
8. Si tienes un mando, prueba lo mismo con él (los textos de los botones cambian solos).
9. Dime qué parte no se entendía, qué se hacía pesado y si algo se veía raro.

## Qué probar a mano (M3)
Empieza una partida nueva y juega sin leer esto primero; luego repasa:
1. Haz la primera limonada y mejora algo con R, como en M2. Al poco llega un chico bajito con gorra amarilla: tu primo Nico. Háblale con E un par de veces y la tercera vez lo contratas.
2. Nico se pone detrás del mostrador. Aléjate del puesto: los clientes deberían seguir comprando aunque tú no estés.
3. Pulsa Tab: se abre la gestión. En "Negocios" mira el dinero por segundo, mejora estaciones con los botones ×1, ×10, ×100 y Máx, compra una máquina y mueve el precio. Pasa el ratón por encima de los números: sale una explicación.
4. En "Empleados" contrata a alguien de los candidatos, mira su rasgo (pasa el ratón por encima), cámbialo de puesto, sube y baja el sueldo y prueba las horas extra. Las caritas cambian con la moral.
5. Provoca una huelga: baja el sueldo al mínimo y activa horas extra, y deja pasar un par de días de juego. Primero sale un aviso; después los empleados salen delante del puesto con pancartas.
6. Mira al primero de la fila y pulsa E: habla el portavoz y se abre la gestión. Prueba a resolverla subiendo sueldos, con una fiesta de pizza (suele fallar) o cambiándolos por máquinas.
7. Con dinero suficiente, asciende a un empleado a gerente: se pone a un lado con traje y contrata solo cuando falta gente.
8. Esc cierra la gestión sin pausar; con la gestión cerrada, Esc pausa como siempre.
9. Dime qué no se entendía, qué botones faltaban o sobraban y si algo se veía raro.

## Qué probar a mano (M4)
Empieza una partida nueva; si quieres ir rápido, haz la limonada del tutorial y deja a Nico trabajando un rato. Luego:
1. Pasea por la Calle Mayor. Al final de las calles hay vallas rojas y blancas: mira un cartel y pulsa E. Se abre la gestión en la pestaña "Ciudad" con los permisos.
2. Compra el permiso de El Puerto. La valla desaparece. Ve andando hasta el lavado de coches o la cafetería y pulsa E en el mostrador para abrirlo (cuesta dinero).
3. Con el local abierto, vuelve a pulsar E en el mostrador y juega su minijuego cuando llegue un cliente. Prueba los cinco que hay: tacos (clic en los ingredientes en orden), lavado (mantén el clic y frota), café (dibuja la forma con el clic mantenido y pulsa "Servir"), gimnasio (clic cuando la aguja esté en verde) y hotel (tira de las cuatro esquinas y deja caer la chocolatina). E hace una venta rápida sin propina y clic derecho te saca del mostrador.
4. En la pestaña "Ciudad" compra el patinete (al abrir El Puerto) y, más adelante, el coche (al abrir Centro). Aparecen aparcados cerca del puesto. Acércate y pulsa F para subir, W/S para acelerar y frenar, A/D para girar y F parado para bajar. Los peatones se apartan con un grito.
5. Pulsa M: sale el mapa con los barrios, tus negocios, tus vehículos y una flecha que eres tú. Haz clic en un sitio para marcar un destino; al cerrar el mapa verás una marca con los metros que faltan.
6. Espera a que se haga de noche (cada día dura 15 minutos): se encienden ventanas y farolas. Algunos días llueve o hace mucho calor.
7. Busca los monumentos (una fuente, un turista de bronce, el fundador del banco, un engranaje, un mural y una estatua dorada en La Colina) y pulsa E para leer su placa.
8. Dime si te has perdido en algún momento, si algún minijuego no se entiende, si el coche se conduce raro y si algo se ve mal.

## Qué probar a mano (M4.5)
Empieza una partida nueva (lo de antes no vale: la economía ha cambiado). Luego:
1. Vende las primeras limonadas. Ahora cuesta más: cada vaso gasta limones y, si tardas, el cliente se enfada y se va. Fíjate en si al principio se siente difícil pero justo, o si se hace pesado.
2. Habla con Don Paco y sigue el tutorial: antes de que llegue tu primo tienes que mejorar el puesto una vez.
3. Ve al Bazar El Chollo (la tienda naranja a la derecha del puesto, con toldo de rayas). Mira los artículos de la estantería: sale el precio y lo que hace. Compra los guantes con E: deberías verlos en tus manos al momento.
4. Compra la sombrilla o el cartel para el puesto y vuelve: cuando mires el puesto, aparece con un saltito y confeti.
5. Mientras haces limonadas, mira cómo vuelan las monedas al contador de dinero y cómo se mueven los brazos de clientes y empleados.
6. Sube un puesto al nivel 10 o 25: debería salir un cartel de ¡HITO! con confeti, y el puesto se adorna (guirnalda de luces, luego un limón gigante que gira).
7. Pulsa Esc y prueba "Calidad gráfica": en Baja el juego debería ir más fluido en tu ordenador. Dime con cuál juegas a gusto.
8. Mira los árboles (se mueven con el viento) y baja a la playa a ver el mar.
9. Dime si los minijuegos se sienten mejor, si algo de la tienda te parece muy caro o muy barato y si te dan ganas de seguir jugando.

## Qué probar a mano (M5)
1. Abre el juego: sale la pantalla de título con el puesto detrás. Pulsa "Empezar" en la Partida 1.
2. Juega un par de minutos, pulsa Esc y elige "Guardar y volver al título". En la Partida 1 deberías ver tu dinero, el día y el tiempo jugado. Pulsa "Continuar": todo sigue como lo dejaste.
3. Cierra el juego sin guardar a mano (con la X de la ventana o "Salir del juego") y vuelve a abrirlo: la partida debe seguir ahí.
4. Si ya tienes un gerente, cierra el juego y vuelve al rato (más de 2 minutos): saldrá el "Informe del contable" con lo que has ganado mientras no estabas.
5. Prueba "Nueva partida" y "Borrar" en una ranura: te pide confirmación antes.
6. En Esc > Ajustes prueba el volumen, el tamaño de la interfaz, la pantalla completa y "Valores por defecto".
7. Cambia el idioma a inglés y recorre los menús: no debería quedar nada en español.
8. Si tienes un mando: Start pausa, B vuelve atrás, Vista abre la gestión, LB/RB cambian de pestaña y con la cruceta te mueves por los botones.

