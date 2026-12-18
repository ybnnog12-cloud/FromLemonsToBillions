# Progreso

| Hito | Estado | Notas |
|---|---|---|
| Preparación | Hecho | Unity 6000.3.31f1 (con Windows Mono y Linux) instalado y con licencia Personal en una máquina en la nube; el PC de la persona no se usa. |
| M0 · Cimientos | Hecho (2026-12-18) | Compila sin errores ni avisos en Unity. Escena `Boot` generada por builder. Test PlayMode de humo en verde (1/1). Builds de Windows y Linux correctas; la de Linux arranca y escribe "[Lemons] Arranque correcto: Hola, limón". |
| M1 · Núcleo económico | Hecho (2026-12-18) | 112/112 tests EditMode en verde dentro de Unity (`scripts/test.sh`). 10 minutos de limonada ganan 255,56 $ (rango esperado 100–400 $). |
| M2 · Primer contacto | Hecho (2026-12-18), falta la prueba de 10 minutos de la persona | Villalimón generada por código (`Lemons/Build/Villalimón`): paseo marítimo, puesto, Don Paco, clientes con NavMesh que hacen cola, HUD, menú de pausa con opciones de confort, textos EN/ES, sonidos sintetizados, estilo toon con contorno. Tests: 165/165 EditMode y 5/5 PlayMode (uno juega el tutorial y una limonada perfecta solo con teclado y ratón simulados). Builds de Windows y Linux correctas; la de Linux arranca sin errores en inglés y en español. |
| M3 · Empleados | Hecho (2026-12-18), falta la prueba a mano de la persona | Candidatos con rasgos (26) y frases de entrevista, contratar, despedir, mover, moral, sueldos, horas extra, ventajas, aviso y huelga con tres salidas (subir sueldos, pizza, máquinas) o esperar, máquinas por estación, gerentes que contratan solos y suben sueldos ante un aviso, el primo Nico en el tutorial. Panel de gestión (tecla Tab) con pestañas Negocios y Empleados. Empleados en 3D tras el mostrador; los huelguistas salen con pancartas y el portavoz abre la gestión. Tests: 196/196 EditMode y 6/6 PlayMode (uno contrata desde el panel, provoca una huelga, habla con el portavoz y la resuelve). |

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
