# Progreso

| Hito | Estado | Notas |
|---|---|---|
| Preparación | Hecho | Unity 6000.3.31f1 (con Windows Mono y Linux) instalado y con licencia Personal en una máquina en la nube; el PC de la persona no se usa. |
| M0 · Cimientos | Hecho (2026-12-18) | Compila sin errores ni avisos en Unity. Escena `Boot` generada por builder. Test PlayMode de humo en verde (1/1). Builds de Windows y Linux correctas; la de Linux arranca y escribe "[Lemons] Arranque correcto: Hola, limón". |
| M1 · Núcleo económico | Hecho (2026-12-18) | 112/112 tests EditMode en verde dentro de Unity (`scripts/test.sh`). 10 minutos de limonada ganan 255,56 $ (rango esperado 100–400 $). |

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
