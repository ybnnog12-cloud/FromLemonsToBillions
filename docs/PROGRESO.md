# Progreso

| Hito | Estado | Notas |
|---|---|---|
| Preparación | En curso | Carpeta, git y CLAUDE.md creados. Falta instalar Unity Hub, Unity 6.3 LTS y el plugin de Unity. |
| M0 · Cimientos | En curso | Estructura, asmdefs, builder de escena "Hola, limón", `scripts/test.sh` y build escritos. Falta Unity para compilar y probar. |
| M1 · Núcleo económico | En curso | Núcleo (costes, formato de números, datos JSON con validador, demanda, capacidad, impuestos, comandos) y ~110 tests escritos, **sin compilar todavía**. |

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
