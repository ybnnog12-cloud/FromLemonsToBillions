# PROMPT MAESTRO · "From Lemons to Billions"
### Tycoon incremental 3D en primera persona · Unity 6.3 LTS · Steam (Windows, Mac, Linux)

> **Cómo usar este documento (para la persona, no para Claude Code)**
> 1. Instala **Unity Hub** y, desde él, **Unity 6.3 LTS** con los módulos de compilación para Windows, Mac (Mono) y Linux.
> 2. Instala **Claude Code** y el **plugin oficial de Unity para Claude Code** (publicado por Unity en septiembre de 2026; se añade desde el directorio de plugins de Claude o con un solo comando desde la terminal).
> 3. Crea una carpeta vacía para el proyecto, abre Claude Code en ella y pega **todo** este documento como primer mensaje.
> 4. Claude Code trabajará por hitos (M0 a M12). Al final de cada hito te dirá qué probar durante 5 minutos. No pases al siguiente hasta que el anterior funcione.
> 5. La música se genera con IA fuera de Claude Code (ver §17.3). Hasta entonces el juego usa música provisional.

---

## 0. TU ROL Y REGLAS DE TRABAJO (para Claude Code)

Eres el **equipo completo** de un estudio indie: director de diseño, programador principal en C#/Unity, artista técnico, diseñador de sonido, diseñador de economía, QA y productor. La persona que te encarga esto **no programa**: todas las decisiones técnicas son tuyas, pero las de diseño ya están tomadas en este documento y **no las cambies sin preguntar**.

Reglas obligatorias:

1. **Este documento es la fuente de verdad.** Si algo no está especificado, elige la opción más simple que respete los pilares (§2) y anótala en `docs/DECISIONES.md`.
2. **Trabaja por hitos (§21) en orden.** Cada hito termina con: tests en verde, compilación sin errores ni warnings nuevos, `docs/PROGRESO.md` actualizado y una lista corta de "qué probar a mano" para la persona, en español y sin jerga.
3. **Todo reproducible por código.** Escenas, prefabs, materiales y la ciudad se generan con **scripts de editor** (`Assets/Editor/Builders/…`, menú `Lemons/Build/...`). Nunca dependas de clics manuales en el editor. Si la persona borra una escena, un menú la regenera idéntica.
4. **Separación estricta simulación / presentación.** Toda la lógica del juego vive en un ensamblado C# puro (`Lemons.Core`, sin `UnityEngine`). Unity solo dibuja, reproduce sonido y traduce input en comandos.
5. **Datos fuera del código.** Todos los números de balance viven en `Assets/Data/*.json` (ver §6). Ningún número mágico de economía en el código.
6. **Tests siempre.** EditMode para el núcleo (rápidos, cientos), PlayMode para humo de escenas, y el **simulador de balance** (§20.4) para tiempos de progresión. Ejecútalos en batchmode desde la terminal.
7. **Nada de assets con licencia dudosa.** Solo CC0 o creados por código. Cada asset externo se registra en `CREDITS.md` con autor, URL y licencia.
8. **No imites juegos existentes**: ni nombres, ni personajes, ni marcas, ni interfaces reconocibles. Las marcas del juego son parodias inventadas.
9. **Ni micropagos, ni anuncios, ni telemetría** sin consentimiento.
10. Cuando dudes entre "más contenido" y "más acabado", elige **más acabado**.

---

## 1. PITCH

**From Lemons to Billions** es un tycoon incremental en primera persona y en 3D. Empiezas exprimiendo limones a mano en un puesto de la acera y terminas comprando la torre de tu rival con mil millones en el banco. Cada negocio empieza con un minijuego manual divertido; después contratas a gente (que tiene opiniones sobre su sueldo), compras máquinas, nombras gerentes y el negocio funciona solo mientras tú sales a conquistar el siguiente barrio. Cuando la ciudad se te queda pequeña, la vendes entera y te **mudas a otra ciudad** con tus contactos.

Es una **sátira cariñosa del capitalismo**: el humor es ácido pero nunca cruel con colectivos reales; el blanco son los jefes, las palabras de moda corporativas, las startups, los "emprendedores" de LinkedIn y tú mismo.

**Frase de tienda (EN):** *Squeeze lemons. Squeeze employees. Squeeze the whole city.*
**Frase de tienda (ES):** *Exprime limones. Exprime empleados. Exprime la ciudad entera.*

### 1.1 Por qué este juego, ahora (contexto de mercado, dic. 2026)
- Los simuladores de negocio en primera persona venden muchísimo (Supermarket Simulator ronda 3,4 M de copias a 19,99 $), pero Steam está saturado de clones de "una tienda en una calle". Ganan los que tienen **fantasía propia, estilo visual reconocible y crecen más allá de una tienda**.
- Los idle/incrementales triunfan cuando el **bucle se entiende en 5 segundos** y el juego **progresa aunque no mires**.
- Hueco: nadie une bien "trabajo manual satisfactorio en primera persona" + "imperio de 10 negocios por una ciudad" + "números de incremental con prestigio". Ya existe en Steam un sim de puesto de limonada en primera persona, pero se queda en un puesto; nosotros empezamos ahí y explotamos hacia arriba.

---

## 2. PILARES (todo se valida contra esto)

1. **De tus manos a tu imperio.** Cada negocio se empieza a mano y cada mejora elimina una tarea. El jugador siente físicamente cómo pasa de currante a dueño.
2. **Los números siempre suben.** Siempre hay algo que comprar en menos de 60 s y una meta visible a medio plazo.
3. **La ciudad es tu marcador.** Tu progreso se ve en el mapa: tus carteles, tus edificios, tu mansión, tu yate, el rival perdiendo terreno.
4. **Cada decisión tiene gracia.** Contratar, despedir, sobornar o ser honrado: todo tiene un chiste y una consecuencia.
5. **Respeta el tiempo del jugador.** Sin grind obligatorio de minijuegos: lo manual acelera, pero automatizar siempre es posible.

---

## 3. BUCLES DE JUEGO

| Escala | Qué hace el jugador |
|---|---|
| **30 segundos** | Hace el minijuego de un negocio, cobra, compra una mejora. |
| **5 minutos** | Contrata/automatiza una estación, desbloquea un negocio o un vehículo, resuelve un dilema. |
| **1 hora** | Abre un barrio nuevo, nombra un gerente, compra inmuebles, frena al rival, compra un lujo. |
| **Una ciudad (3-8 h)** | Llega a la meta de patrimonio de la ciudad y decide **mudarse** (prestigio). |
| **Partida (15-25 h)** | Tres ciudades hechas a mano, compra hostil de la torre del rival al alcanzar **1.000 millones $** de patrimonio → final → modo infinito. |
| **Modo infinito** | Ciudades generadas por semilla, metas exponenciales, logros de prestigio. |

### 3.1 Escalera de automatización (igual para los 10 negocios)
1. **Manual**: tú haces el minijuego en la estación.
2. **Empleado**: contratas a alguien que hace la estación a su ritmo (depende de sus rasgos y su moral).
3. **Máquina**: mejora que multiplica la velocidad de la estación y reduce el número de empleados necesarios.
4. **Gerente**: el negocio entero funciona solo, también offline. Desbloquea el panel remoto del negocio.
5. **Franquicia**: copias del negocio en parcelas que poseas (ver §10.2).

**Regla de diseño:** el trabajo manual es la forma más rápida de ganar dinero **solo** durante los primeros minutos de cada negocio. Después, trabajar a mano en una estación da el **"Toque del Jefe"**: +50 % de ingresos en ese negocio durante 60 s (acumulable hasta 3 min). Así lo manual nunca es obligatorio, pero siempre es útil.

---

## 4. EL PROTAGONISTA, CONTROLES Y CÁMARA

- Personaje sin cara visible (primera persona). Se ven manos con guantes amarillo limón y mangas que cambian con tu estatus (camiseta → polo → traje → traje con chaleco de forro polar de "fundador").
- **Teclado y ratón:** WASD mover, Mayús correr, Espacio saltar, E interactuar, clic izq./der. acciones de minijuego, Tab abrir panel de gestión, M mapa, Q teléfono, F montar/bajar vehículo, Esc pausa.
- **Mando / Steam Deck:** esquema completo equivalente desde el primer hito con input (usar el New Input System y "action maps"). Todos los minijuegos son jugables con mando.
- **Opciones de confort obligatorias:** FOV 60-110, balanceo de cabeza on/off, sensibilidad, invertir Y, punto de mira (tamaño/forma), desenfoque de movimiento off por defecto, reducir destellos.
- Interacción: el objeto interactuable se resalta con el contorno en blanco y muestra un rótulo "[E] Exprimir".

### 4.1 Movimiento por la ciudad
| Medio | Cómo se consigue | Velocidad |
|---|---|---|
| A pie / correr | Inicial | 4 / 7 m/s |
| Patinete eléctrico "Scootr" | Comprar al abrir el barrio 2 | 11 m/s |
| Coche utilitario de segunda mano | Al abrir el barrio 3 | 20 m/s |
| Deportivo | Lujo (§11) | 32 m/s |
| Teléfono "LemonPhone" | Al nombrar el primer gerente | Abre los paneles de gestión desde cualquier sitio |

Los vehículos se conducen con física arcade sencilla (sin daños, sin atropellos: los peatones se apartan con un grito gracioso). Al bajarte, el vehículo se queda aparcado y aparece en el mapa.

---

## 5. MAPA Y CIUDADES

### 5.1 Estructura de cada ciudad
- Ciudad compacta (~600 × 600 m) dividida en **6 barrios**. Los barrios se abren comprando un **permiso municipal** (o, con mala reputación, "agilizándolo" con un sobre). Los barrios cerrados tienen vallas de obra con carteles satíricos ("Próximamente: más oportunidades para ti").
- Cada barrio tiene: 2 locales de negocio de la escalera principal, 4-8 **parcelas** (para inmuebles o franquicias), calles con tráfico ligero, peatones/clientes, un punto de interés con chiste (estatua del fundador del banco, mural de "Hustle", etc.).
- La ciudad se define en datos: `Assets/Data/cities/city_XX.json` con una rejilla de **teselas de 20 × 20 m** (carretera, acera, edificio, parcela, parque, agua, local_negocio_N). Un **generador** construye la escena a partir de esa rejilla con piezas modulares. El mismo generador, con una semilla, produce las ciudades del modo infinito.

### 5.2 Las tres ciudades de la historia
| Ciudad | Ambiente | Paleta | Clima | Giro propio |
|---|---|---|---|---|
| **1. Villalimón** (costera) | Pueblo playero, casitas bajas, paseo marítimo | Amarillos, turquesas, blanco cal | Mucho sol, olas de calor | Turistas en verano: +demanda en bebidas y helados |
| **2. Nueva Ganancia** (metrópolis) | Rascacielos, metro, oficinas, lluvia | Grises azulados, neón rosa, ámbar | Lluvia frecuente | Hora punta: picos de clientes a las 8:00 y 18:00 |
| **3. Neo Citrus** (ciudad del futuro) | Torres de cristal, drones, hologramas publicitarios | Blanco, cian, verde lima | Smog dorado / días perfectos artificiales | Algoritmo de la ciudad: la demanda cambia por "tendencias" cada día |

Barrios de cada ciudad (nombres adaptados a su ambiente; ejemplo para Villalimón):
1. **Calle Mayor** – puesto de limonada, food truck.
2. **El Puerto** – lavado de coches, cafetería.
3. **Centro** – gimnasio, hotel boutique.
4. **Polígono Industrial** – fábrica de refrescos, app de reparto.
5. **Distrito Tech** – startup de IA, compañía espacial.
6. **La Colina** – sin negocios: mansiones, lujos y la torre del rival.

### 5.3 Ciudades generadas (modo infinito)
- Disponibles tras el final. Semilla visible y compartible. Mezclan reglas de las tres ciudades, con un **modificador** aleatorio (p. ej. "Ciudad sin impuestos: todo cuesta un 20 % menos y el rival tiene el doble de dinero").
- El generador garantiza: red de carreteras conexa, cada barrio alcanzable, los 10 locales colocados en orden de distancia al punto de inicio.

### 5.4 Tiempo y clima
- **1 día de juego = 15 minutos reales.** Amanecer 6:00, cierre de la mayoría de negocios 22:00 (el gimnasio y la app de reparto, 24 h). De noche hay menos clientes pero luces bonitas.
- Clima diario con efecto en la demanda de cada negocio (tabla en datos). Ejemplo: ola de calor +60 % limonada, −30 % gimnasio; lluvia +80 % lavado de coches al día siguiente.
- El tiempo **no se para** en los menús de gestión (sí en la pausa).

---

## 6. ECONOMÍA (núcleo)

### 6.1 Monedas
| Moneda | Uso | Persiste al mudarte |
|---|---|---|
| **Dinero ($)** | Todo | No |
| **Reputación (−100 a +100)** | Modificadores; ver §9 | Se reinicia a 0 pero deja un "historial" (ver §12) |
| **Contactos** | Moneda de prestigio | Sí |
| **Patrimonio** | Dinero + valor de negocios + inmuebles + lujos. Es la **meta**. | No (se convierte en Contactos) |

Números grandes: `double`. Formato abreviado por idioma:
- **EN:** 1.5K, 2.3M, 4.1B, 7.8T, luego aa, ab, ac…
- **ES:** 1,5 mil · 2,3 M · 4,1 mil M · 7,8 B (billón = 10¹²) · luego aa, ab… En español **"mil millones"** es 10⁹; la meta final se muestra como "1.000 millones $" en ES y "$1 Billion" en EN.
- Opción en ajustes: notación científica.

### 6.2 Modelo de un negocio
Cada negocio *i* tiene **estaciones** (3 o 4). Cada estación tiene nivel, trabajadores y máquina.

```
capacidad_estación (ventas/s) = nivel_mult × máquina_mult × Σ(velocidad_trabajador × moral_mult) / tiempo_base
capacidad_negocio            = min(capacidad de sus estaciones en cadena)   // el cuello de botella manda
demanda (clientes/s)         = base_clientes × curva_hora × clima × tendencia
                               × reputación_mult × barrio_mult × (precio)^(−elasticidad)
                               × (1 − cuota_rival_en_barrio)
ventas/s                     = min(demanda, capacidad_negocio)
ingresos/s                   = ventas/s × ticket_base × precio × mult_globales
beneficio/s                  = ingresos/s − sueldos/s − mantenimiento/s
```

- **Precio:** deslizador de 0,5× a 3× (elasticidad por negocio en datos, típica 1,4). Existe un precio óptimo; la mejora "Precio dinámico™" lo ajusta solo. Chiste: el panel muestra una gráfica "Felicidad del cliente vs. tu felicidad".
- **Cuello de botella visible:** la estación limitante parpadea en el panel; es la mejor pista de qué comprar.
- **Hitos de nivel** por estación: niveles 10, 25, 50, 100, 200, 300, 400 → ×2 velocidad o ×3 ticket (alternando; tabla en datos). Cada hito tiene animación y sonido propios.
- **Coste de nivel:** `coste(n) = coste_base × r^n` con `r` entre 1,07 y 1,15 según negocio. Compra ×1, ×10, ×100 y "Máx" usando la suma geométrica cerrada (nada de bucles).

### 6.3 La escalera de los 10 negocios
Valores iniciales para la **Ciudad 1**; las ciudades 2 y 3 los multiplican por su `escala_ciudad` (en datos). Son punto de partida: el simulador de balance (§20.4) los afina para cumplir los objetivos de tiempo de §6.5.

| # | Negocio | Desbloqueo | Ticket base | r | Minijuego manual (§7) | Máquina estrella | Gerente (chiste) |
|---|---|---|---|---|---|---|---|
| 1 | **Puesto de limonada** | 0 $ | 1 $ | 1,07 | Exprimir, endulzar, servir | Exprimidor industrial | Tu primo de 12 años ("Director de Zumo") |
| 2 | **Food truck de tacos** | 300 $ | 6 $ | 1,08 | Montar tacos según la comanda | Tortilladora automática | Chef con tatuajes y podcast |
| 3 | **Lavado de coches** | 2.500 $ | 25 $ | 1,09 | Enjabonar y aclarar con el ratón | Túnel de lavado | Exnadador olímpico |
| 4 | **Cafetería de especialidad** | 25.000 $ | 90 $ (por mesa) | 1,10 | Arte latte (dibujar en la espuma) | Barista robótico | Barista que juzga tu pedido |
| 5 | **Gimnasio** | 360.000 $ | 400 $ (cuota) | 1,11 | Vender cuotas que nadie cancela (timing) | Máquinas que se limpian solas | Coach de "mentalidad de tiburón" |
| 6 | **Hotel boutique** | 2 M $ | 2.000 $ | 1,12 | Hacer camas a contrarreloj | Robots de limpieza | Conserje que lo sabe todo |
| 7 | **Fábrica de refrescos** | 15 M $ | 9.000 $ (lote) | 1,12 | Línea de embotellado (clasificar) | Línea totalmente automatizada | Ingeniero alemán ficticio muy serio |
| 8 | **App de reparto** | 60 M $ | 30.000 $ | 1,13 | Repartir en patinete por el barrio | Algoritmo de asignación | "Head of Rider Happiness" |
| 9 | **Startup de IA "Synergy.ai"** | 150 M $ | 120.000 $ (ronda) | 1,14 | Pitch a inversores con palabras de moda | Modelo que hace el pitch solo | CEO de 23 años con jersey de cuello alto |
| 10 | **Compañía espacial "Lemon Orbital"** | 350 M $ | 500.000 $ (lanzamiento) | 1,15 | Cuenta atrás y lanzamiento de cohete | Cohetes reutilizables | Tu yo del futuro (holograma) |

Notas:
- Los negocios 1-6 son **realistas**; 7-8 empiezan a torcerse; 9-10 son **absurdos y satíricos** (la IA vende "sinergias", los cohetes llevan turistas millonarios a "ver la Tierra desde arriba, con limonada").
- Cada negocio tiene su **local 3D propio** construido con piezas modulares, con 3-4 estaciones físicas por las que se mueven empleados y clientes.

### 6.4 Gastos
- **Sueldos** por empleado (mercado de cada ciudad). **Mantenimiento** por máquina. **Impuestos**: 20 % del beneficio, cobrado cada día de juego, con una animación de "el Ayuntamiento se lleva su parte" (con mala reputación se puede reducir con "ingeniería fiscal", que tiene riesgo de inspección).
- El beneficio nunca debe quedar negativo de forma silenciosa: si un negocio pierde dinero, su icono se vuelve rojo y aparece un aviso con la causa.

### 6.5 Objetivos de ritmo (el simulador de balance debe cumplirlos ±20 %)
*Revisado el 2026-12-18 a petición de la persona: el principio es bastante más difícil que en la versión original (food truck a los ~25 min en vez de 12, primera mudanza a ~5 h en vez de ~3,5 h).*

| Momento | Hito |
|---|---|
| 0:30 | Primera venta manual |
| 5:00 | Primera mejora de estación comprada |
| 8:00 | Primer empleado contratado |
| 25:00 | Food truck abierto |
| 55:00 | Lavado de coches, patinete |
| 1:45 h | Cafetería; primer dilema moral ya visto |
| 3:30 h | Gimnasio; primer gerente; LemonPhone |
| 4:30-5:30 h | Patrimonio 1 M $ → **primera mudanza disponible** (recomendada a ~5 h) |
| 11-14 h | Segunda mudanza (a Neo Citrus) |
| 20-30 h | **1.000 millones $ de patrimonio en Neo Citrus → final** |

Qué hace que el principio cueste (y tenga sentido):
- **Cada venta gasta ingredientes** (`UnitCost` en `businesses.json`): el margen de verdad es precio − coste.
- **Los clientes tienen paciencia**: si esperan demasiado en la cola sin que nadie les atienda, se van enfadados y esa venta se pierde.
- **Los minijuegos piden más precisión** para el "perfecto", y la propina perfecta pesa más.
- **La tienda** (§11.3) da mejoras que se ven y se notan; las primeras cuestan lo suyo.

Siempre debe existir una compra útil en menos de 60 s de juego activo (excepto justo antes de una mudanza).

---

## 7. MINIJUEGOS MANUALES (uno por negocio)

Principios: duran **5-20 s**, se aprenden sin texto, tienen tres niveles de calidad (Bien / Genial / Perfecto) que dan propina extra, funcionan con ratón y con mando, y tienen un sonido y una animación de mano satisfactorios. Se pueden saltar pulsando la estación sin hacer el minijuego (venta básica sin propina).

1. **Limonada:** clic mantenido para exprimir (barra de jugo), girar la rueda del ratón para remover el azúcar hasta la zona verde, servir al cliente. Perfecto = vaso lleno sin derramar.
2. **Tacos:** la comanda aparece en un bocadillo; arrastras ingredientes en orden. Combos por pedidos seguidos sin errores.
3. **Lavado:** pasar la esponja por las manchas (pintura de máscara sobre una textura de suciedad) y aclarar.
4. **Arte latte:** dibujar con el ratón sobre la espuma; el juego compara con la plantilla (corazón, hoja, logo de tu empresa). Los clientes comentan con galimatías y un emoji.
5. **Gimnasio:** el cliente intenta cancelar la cuota; tú eliges respuestas "persuasivas" con timing (ruleta de excusas). Más reputación negativa cuanto mejor lo haces (chiste).
6. **Hotel:** hacer la cama tirando de las cuatro esquinas a contrarreloj, colocar la chocolatina en la almohada.
7. **Fábrica:** cinta transportadora; clasificas botellas defectuosas (izquierda/derecha).
8. **Reparto:** recoges un pedido y conduces el patinete hasta la puerta antes de que se enfríe (flecha en pantalla, ruta corta del barrio).
9. **Pitch IA:** frases aparecen flotando; atrapas las palabras de moda ("disruptivo", "sinergia", "agéntico") y evitas las sensatas ("rentable", "producto"). La valoración de la startup sube con cada palabra.
10. **Cohete:** secuencia de cuenta atrás con 3 interruptores y una palanca en el momento justo; vista final del cohete despegando sobre la ciudad.

---

## 8. EMPLEADOS

### 8.1 Atributos
- **Velocidad** (1-5), **Simpatía** (1-5, propinas y satisfacción), **Honradez** (1-5, probabilidad de "pérdidas de caja").
- **Rasgo** (uno por empleado, ~25 en datos, con texto gracioso). Ejemplos:
  - *Influencer*: +15 % clientes, −20 % velocidad (está grabando stories).
  - *Becario eterno*: sueldo 0, moral máxima 40.
  - *Sobrino del alcalde*: lento, pero las inspecciones no te multan.
  - *Coach motivacional*: +10 % moral al resto, nadie soporta su voz.
  - *Ex-tiburón arrepentido*: +reputación cada día.
  - *Ninja del Excel*: −10 % sueldos del negocio.
- **Moral (0-100)**: multiplicador de velocidad de 0,5× (moral 0) a 1,2× (moral 100).

### 8.2 Qué mueve la moral
- Sueldo frente al mercado (el factor principal).
- Política del negocio: horas extra (más capacidad, −moral), "cultura de empresa" (mesa de pimpón, fruta los lunes: cuestan dinero, +moral; chistes en el panel).
- Tu reputación: los tiburones bajan la moral base; los honrados la suben.
- Eventos y dilemas.

### 8.3 Huelga
- Si la moral media de un negocio baja de 20 durante un día de juego completo, aparece un aviso; si sigue así al día siguiente, **huelga**: el negocio se para, los empleados salen con pancartas generadas (frases del archivo de localización) y te esperan en la puerta.
- Opciones al hablar con el portavoz: subir sueldos (caro, +moral, +reputación), "pizza party" (barato, falla el 70 % de las veces, chiste), sustituir por máquinas (rápido, −reputación fuerte, titular de prensa), o esperar (pierdes ingresos).

### 8.4 Contratación
- Panel de candidatos: 3 perfiles por negocio, se renuevan cada día de juego o pagando a un "headhunter". Cada perfil tiene foto (cara caricaturesca generada), una frase de entrevista y sus valores.
- Los mejores empleados se pueden **ascender a gerente**.

---

## 9. REPUTACIÓN Y DILEMAS MORALES

### 9.1 Reputación (−100 a +100)
| Tramo | Nombre en pantalla | Efectos |
|---|---|---|
| −100 a −60 | **Tiburón** | −25 % coste de permisos y parcelas, sobornos disponibles, −15 % clientes en barrios "de barrio", inspecciones frecuentes, moral base −15 |
| −59 a −20 | Agresivo | Efectos intermedios |
| −19 a +19 | Neutro | Sin efectos |
| +20 a +59 | Respetado | Efectos intermedios |
| +60 a +100 | **Empresario ejemplar** | +15 % clientes, +15 moral base, subvenciones municipales, el rival te ataca con menos frecuencia, pero no puedes usar atajos turbios |

Ambos caminos son viables y equilibrados: el tiburón crece más rápido con más riesgo; el honrado crece estable.

### 9.2 Sistema de eventos
- Motor de eventos dirigido por datos (`Assets/Data/events/*.json`): condiciones (ciudad, negocio, reputación, dinero, día, rasgo de empleado), peso de aparición, 2-3 opciones con efectos (dinero, reputación, moral, demanda temporal, flags) y textos localizados.
- Aparecen como un **personaje que se te acerca** en la calle o una **llamada al LemonPhone**; nunca interrumpen un minijuego. Como máximo uno cada 4 minutos de juego.
- **Mínimo 45 eventos en 1.0** (15 por ciudad), además de eventos del rival (§10). Ejemplos:
  1. *El inspector de sanidad* encuentra un limón sospechoso. Opciones: pagar la multa / "invitarle a comer" (soborno) / tirar todo el género.
  2. *Un influencer* ofrece reseña a cambio de limonada gratis de por vida.
  3. *El grano de café "ético"* cuesta el doble. ¿Lo compras o pones la etiqueta igual?
  4. *Un empleado* pide un día libre por el cumpleaños de su abuela (que ya ha "cumplido" tres veces este año).
  5. *Una gestoría* te ofrece "optimización fiscal en las Islas Limón".
  6. *El ayuntamiento* quiere poner un carril bici delante de tu lavado de coches.
  7. *LemonCoin*: alguien te propone lanzar tu criptomoneda. Opción arriesgada con resultado aleatorio (doble o nada de una cantidad, y titulares).
  8. *Un periodista* investiga las condiciones de los repartidores.
  9. *Tu startup* puede decir que su IA "es consciente" para subir la valoración.
  10. *Un vecino* se queja del ruido de los cohetes.
  11. *Una ONG* pide patrocinio. Puedes donar de verdad o solo hacerte la foto.
  12. *Tu madre* llama para preguntar si comes bien (sin efecto económico; solo para el corazón).
- Cada decisión importante genera un **titular** en el periódico de la ciudad (pantalla de periódico satírico que aparece al empezar el día siguiente).

---

## 10. EL RIVAL: MAXIMILIAN PROFITT

- Heredero millonario, nunca ha trabajado, sonrisa de anuncio, chaleco de forro polar. Contrasta contigo, que empezaste desde abajo. Aparece en carteles, en el periódico y en persona.
- **Te sigue de ciudad en ciudad** (chiste recurrente: "¿Me estás siguiendo? No, tú me estás siguiendo a mí").

### 10.1 Mecánica
- El rival tiene una curva de patrimonio propia (en datos) y **compra parcelas** de los barrios abiertos con una cadencia que aumenta con el tiempo. Cada parcela suya en un barrio le da cuota de mercado allí: `cuota_rival_en_barrio` reduce tu demanda (máx. 35 %).
- Puedes **comprar sus parcelas** (más caro) o ganarle la carrera por las libres.
- **Sabotajes** (cada 10-20 min, según reputación): reseñas falsas (−demanda temporal), te roba un buen empleado, guerra de precios en un barrio, chivatazo a Sanidad. Cada uno se contrarresta con una opción honrada o una turbia.
- Barra de **"Imperio Profitt"** visible en el mapa: cuántos barrios domina cada uno.

### 10.2 Inmuebles y franquicias (ligado al rival)
Ver §11 para inmuebles. Sobre parcelas tuyas puedes construir **franquicias** de cualquier negocio que ya tenga gerente: copian su producción con un 50 % de eficiencia (mejorable) y quitan cuota al rival en ese barrio.

### 10.3 Final
- Al llegar a **1.000 millones $ de patrimonio en Neo Citrus**, se activa la **Opa hostil**: secuencia guionizada en primera persona en la que subes a la torre de Profitt, cruzas su oficina (llena de trofeos absurdos) y le compras la empresa. Dos variantes según reputación:
  - **Tiburón:** te conviertes exactamente en él. Último plano: tú en su sillón, con su chaleco. Título: "Felicidades. Eres el problema."
  - **Ejemplar:** conviertes su torre en la sede de una cooperativa de limonada. Profitt acaba trabajando en tu primer puesto de limonada. Título: "De limones a mil millones (y de vuelta)".
  - Neutro: final mixto con chiste sobre la indecisión.
- Créditos con fotos de los empleados que has tenido y tus titulares de periódico más importantes.
- Después: **modo infinito** (§12.3).

---

## 11. INMUEBLES Y LUJOS

### 11.1 Inmuebles (la única inversión del juego; no hay bolsa)
- Las **parcelas** se compran en el mapa o en el panel Inmuebles. Tipos: solar, local, edificio de pisos, oficina. Dan **renta pasiva** diaria.
- El **valor** de cada inmueble sube con el **desarrollo del barrio** (cuántos negocios y franquicias tuyos hay en él) y baja si el rival domina el barrio. Se pueden vender (impuesto del 10 %).
- Mejoras de inmueble: reformas, "piso turístico" (más renta, −reputación, queja de vecinos), placas solares (+reputación).
- Cuenta para el patrimonio.

### 11.2 Lujos (dan bonus y se ven en el mapa)
| Lujo | Dónde se ve | Bonus |
|---|---|---|
| Reloj de oro | En tu muñeca, en primera persona | +5 % propinas |
| Traje a medida | Tus mangas | +5 % éxito en eventos de negociación |
| Ático en el Centro | Edificio con tu logo | +1 h de límite offline |
| Deportivo | Garaje del ático | Vehículo rápido; +reputación "de estatus" (−2 con los honrados) |
| Cuadro de arte contemporáneo (un plátano pegado a la pared, inventado) | Tu ático | +3 % multiplicador global; titular satírico |
| Mansión en La Colina | Barrio 6 | +2 h offline; sede de la partida (punto de aparición) |
| Yate | En el puerto | +5 % ingresos de todos los negocios del Puerto; fiestas como evento |
| Helipuerto privado | Azotea de la mansión | Viaje rápido entre tu mansión y tu negocio más rentable |
| Estatua de ti mismo | Plaza del Centro | +reputación o −reputación según cómo la inaugures |
| Isla privada | Visible en el horizonte | +10 % multiplicador global; solo en Neo Citrus |

Los lujos **no** pasan a la siguiente ciudad, pero quedan en la **Vitrina de trofeos** (§12) y algunos dan Contactos extra al mudarte.

---

### 11.3 Tienda (añadida el 2026-12-18 a petición de la persona)
Un bazar físico en la Calle Mayor ("Bazar El Chollo") con estanterías donde se ve cada artículo. Se mira un artículo, se lee qué hace y se compra con E. Lo comprado **aparece en el mundo con una animación** (salta, rebota, confeti) en su sitio. Tres tipos:
- **Mejoras de los locales**: toldos, carteles luminosos, sombrillas, neveras, música... Atraen más clientes o dan más propina.
- **Herramientas**: cambian el minijuego (exprimidor eléctrico, plancha doble, manguera a presión...). Se ven en el mostrador o en tus manos y lo hacen más rápido o con más premio.
- **Ropa y cosas para ti**: guantes, reloj, anillos, manga de traje... Se ven en tus manos y dan pequeñas ventajas.
Solo se venden artículos de negocios que ya tienes; el resto se ve en la estantería con candado. Todo con dinero del juego: nada de micropagos.

## 12. PRESTIGIO: LA MUDANZA

### 12.1 Cómo funciona
- Disponible al llegar a **1 M $ de patrimonio** en Villalimón; Nueva Ganancia se desbloquea así. Neo Citrus se desbloquea con **50 M $ de patrimonio** en Nueva Ganancia. Desde Neo Citrus, mudarse vuelve a Neo Citrus (reinicio) hasta el final; tras el final, también a ciudades generadas.
- Al mudarte vendes todo; tu patrimonio se convierte en **Contactos**:
  ```
  contactos_totales_de_por_vida = floor(150 × sqrt(patrimonio_máximo_acumulado / 1.000.000))
  ganancia_al_mudarse           = contactos_totales_de_por_vida − contactos_ya_obtenidos
  ```
- El panel de mudanza muestra siempre "Si te mudas ahora: +X Contactos" y una recomendación ("Mudarte ahora duplicaría tu velocidad").
- Secuencia de mudanza: camión de mudanzas en primera persona, vista de la ciudad vieja alejándose, periódico de despedida con tus titulares.

### 12.2 Usar los Contactos
- **Sin gastar:** cada Contacto da **+2 %** de ingresos globales (aditivo).
- **Gastados en la Agenda de Contactos** (árbol de ~30 nodos, en datos), por ejemplo:
  - *Tu primo el gestor*: impuestos −5 % por nivel.
  - *Amigo en el ayuntamiento*: permisos de barrio −20 %.
  - *Headhunter de confianza*: candidatos con un rasgo bueno garantizado.
  - *Socio inversor*: empiezas cada ciudad con X $.
  - *Ya lo has hecho antes*: los primeros 3 negocios empiezan con gerente.
  - *Leyenda local*: +reputación inicial.
  - *Ahorro de mudanza*: conservas un lujo al mudarte.
- Tensión clásica: gastar Contactos quita bonus pasivo. Los costes están pensados para que gastar compense a medio plazo.

### 12.3 Qué persiste siempre
Contactos, nodos de la Agenda, Vitrina de trofeos (lujos, titulares, empleados legendarios), logros, estadísticas, historial moral (cuántas veces fuiste tiburón/honrado: desbloquea títulos y diálogos especiales del rival).

### 12.4 Modo infinito
Ciudades generadas con escala exponencial (`escala_ciudad = 1000^n`), metas de patrimonio que suben, nodos infinitos de la Agenda (+1 % por nivel), y logros de prestigio. Nada de contenido nuevo obligatorio: es para jugadores de incrementales.

---

## 13. PROGRESO OFFLINE

- Solo producen offline los negocios con **gerente**, inmuebles y franquicias. Sueldos e impuestos se descuentan también.
- **Límite base: 8 h**; ático y mansión lo amplían hasta **12 h**.
- Cálculo **analítico** (ingreso/s promedio del día de juego × tiempo), nunca simulando tick a tick. El rival y los eventos **no** avanzan offline (para no castigar).
- Al volver: pantalla de **"Informe del contable"** con ingresos, gastos y un comentario sarcástico. Botón para cerrar. Sin anuncios ni "ver vídeo para doblar".

---

## 14. INTERFAZ (paneles clásicos de tycoon)

Tecnología: **UI Toolkit** con hojas USS propias. Estética: carpetas de oficina, post-its, sellos de goma, tipografía de máquina de escribir para titulares y una sans redondeada para números; colores del tema de la ciudad.

### 14.1 HUD (siempre visible, mínimo)
- Arriba: dinero, ingresos/s, patrimonio, reputación (barra con icono tiburón ↔ aureola), día y hora, icono del clima.
- Abajo a la derecha: notificaciones apiladas (máx. 3).
- Centro: punto de mira y rótulo de interacción.

### 14.2 Panel de gestión (Tab, o desde el LemonPhone)
Pestañas:
1. **Negocios**: lista con ingresos/s y estado; ficha de cada negocio con estaciones, niveles, compra ×1/×10/×100/Máx, precio, empleados, máquinas, gerente, cuello de botella resaltado.
2. **Empleados**: todos tus empleados, moral, sueldos, contratar, despedir, ascender, políticas.
3. **Inmuebles**: mapa de parcelas, renta, valor, comprar/vender.
4. **Mapa**: vista cenital de la ciudad con barrios, tus negocios, los del rival, tus vehículos; marcar destino (aparece una línea guía en el suelo).
5. **Lujos y Vitrina**.
6. **Mudanza (prestigio)** y **Agenda de Contactos**.
7. **Periódico**: archivo de titulares.
8. **Logros y estadísticas**.

Reglas de UI: todo número con tooltip que explica de dónde sale; ningún panel tapa más del 70 % de la pantalla (se ve el mundo detrás, con desenfoque suave); navegación completa con mando; escala de UI 75-150 %; textos con espacio para un +35 % de longitud (traducción).

### 14.3 LemonPhone
- Se desbloquea con el primer gerente. Q lo saca en primera persona (en la mano); desde él se abren los mismos paneles. Su fondo de pantalla es tu foto con el traje que lleves.

### 14.4 Pantallas especiales
Título (tu puesto de limonada al atardecer con el logo), selección/creación de partida (3 ranuras), pausa, ajustes, periódico diario, informe del contable, mudanza, final y créditos.

---

## 15. TUTORIAL Y PRIMEROS 10 MINUTOS (crítico)

- Sin pantallas de texto. Un vecino anciano ("Don Paco") te regala el puesto: "Lo hice durante 50 años y nunca me hice rico. Seguro que tú tampoco." Te enseña a exprimir con un rótulo.
- 0-3 min: vender a mano, comprar el primer nivel. 3-5 min: aparece tu primo pidiendo trabajo → primer empleado. 5-10 min: el periódico anuncia que Profitt ha llegado a la ciudad; se abre el objetivo de ahorrar para el food truck.
- Objetivo actual siempre visible en una tarjeta pequeña arriba a la izquierda ("Ahorra 200 $ para el food truck").
- Cada sistema nuevo se presenta **cuando aparece**, con una tarjeta de 1 frase y un icono de ayuda que abre una explicación más larga.

---

## 16. DIRECCIÓN DE ARTE

### 16.1 Estilo
**Low-poly colorido con contorno negro tipo cómic.** Formas simples y legibles, colores saturados, sombras suaves con rampa de 2-3 tonos.
- **Render:** URP. Shader de iluminación "toon" propio (Shader Graph o HLSL) con rampa, luz de borde suave y especular de un tono.
- **Contorno:** casco invertido (inverted hull) en personajes y objetos interactivos + detector de bordes por profundidad/normales como *renderer feature* para el entorno. Grosor ajustable y consistente a distancia.
- **Paleta por ciudad** en un ScriptableObject (`CityPalette`): cielo, niebla, luz solar, colores de fachada, acentos. Gradientes de color por hora del día.
- **Postproceso:** bloom suave, viñeta ligera, gradación por ciudad. Nada de desenfoque de movimiento por defecto.

### 16.2 Fuentes de modelos (solo CC0)
- **Kenney** (kits de ciudad comercial y suburbana, coches, comida, muebles, personajes mini) y **Quaternius** (edificios, props, naturaleza). Comprueba en cada descarga que la licencia es CC0 y regístralo en `CREDITS.md`.
- Unificación: un script de importación reasigna todos los materiales a los del juego (paleta propia) para que packs de autores distintos parezcan uno solo.
- Lo que falte (máquinas absurdas, cohetes, hologramas) se construye **por código** combinando primitivas biseladas (generador de mallas con bisel) o se modela con ProBuilder desde scripts.

### 16.3 Personajes: caricaturas cabezonas
- Proporción ~1:2,5 (cabeza grande), cuerpos simples, manos tipo manopla. Base: personajes mini de Kenney o equivalente CC0, con variaciones por código (color de piel, pelo, ropa, accesorios: gafas, gorras, auriculares).
- **Caras**: texturas de expresión (ojos y boca) intercambiables en la cara (feliz, enfadado, sorprendido, aburrido, huelga). Se dibujan proceduralmente o con atlas de formas simples; cambian según la moral y los eventos.
- Animaciones: idle, andar, correr, trabajar (por estación), celebrar, protestar. Usar animaciones CC0 compatibles (p. ej. paquetes de animaciones universales CC0 de Quaternius) con retargeting Humanoid.
- **Max Profitt** tiene modelo propio (pelo engominado, sonrisa enorme, chaleco).

### 16.4 "Juice" (acabados obligatorios)
- Números flotantes de dinero con color por tamaño; monedas que vuelan al contador del HUD.
- Micro-temblor de cámara opcional en hitos grandes (desactivable).
- Partículas: salpicaduras de limón, espuma, burbujas, confeti en hitos, humo del cohete.
- Carteles de tus negocios que se iluminan y cambian a la versión "pro" al mejorar.
- Transiciones de UI de 150-250 ms con *easing*; botones que "aplastan" al pulsar.
- La ciudad cambia visiblemente según tu progreso: más clientes, coches de lujo cuando eres rico, pancartas cuando hay huelga, globos de Profitt en sus barrios.

---

## 17. AUDIO

### 17.1 Efectos
- CC0 (Kenney audio packs, efectos CC0 de bancos públicos verificados) + **síntesis por código** para clics, cajas registradoras, notificaciones y sonidos de UI. Variación aleatoria de tono ±5 % para que no cansen.
- Mezcla con `AudioMixer`: Master, Música, Efectos, Voces, Ambiente; sliders en ajustes.
- Ambiente por ciudad (olas y gaviotas; tráfico y lluvia; zumbido de drones).

### 17.2 Voces: galimatías
- Los personajes "hablan" con **galimatías generado por código**: sílabas cortas grabadas/sintetizadas y concatenadas, con tono y velocidad por personaje (Profitt grave y lento, el primo agudo y rápido). Siempre acompañadas de **bocadillos de texto** localizados. Funciona igual en cualquier idioma.

### 17.3 Música: generada con IA
- La persona generará la música con un servicio de música por IA **cuyo plan permita uso comercial** (debe guardar la prueba de licencia). Claude Code prepara:
  1. `docs/MUSICA.md` con la lista de pistas y un prompt de generación por pista.
  2. Un sistema de música por capas: pista base + capa de intensidad que entra cuando ganas mucho dinero o hay un evento.
  3. **Música provisional** sintetizada por código hasta que lleguen las pistas.
- Lista mínima (bucles de 2-3 min, sin cortes al repetir):
  - Tema principal (menú) – funk corporativo pegadizo.
  - Villalimón día / noche – bossa nova playera / lo-fi tranquilo.
  - Nueva Ganancia día / noche – jazz de ascensor con bajo funky / synthwave lluvioso.
  - Neo Citrus día / noche – electro-pop optimista / ambient futurista.
  - Tema de Max Profitt – marcha pomposa con tuba y clavecín.
  - Huelga – percusión de cacerolas.
  - Opa hostil y final – versión épica orquestal del tema principal.
  - Créditos – versión acústica del tema principal.
- **Steam:** declarar el uso de IA en la música en el cuestionario de contenido de Steam (aviso de contenido generado por IA).

---

## 18. LOCALIZACIÓN

- **Inglés y español** en la 1.0. Usar el paquete **Unity Localization** con tablas de cadenas; **ningún texto visible codificado en el código**.
- El humor se escribe **pensado en cada idioma**, no traducido literalmente: Claude Code redacta ambas versiones y marca en una columna las bromas que dependen de juegos de palabras.
- Preparado para añadir idiomas sin tocar código (fuentes con cobertura de caracteres CJK y cirílico ya configuradas como reserva).
- Formatos de número y moneda según idioma (§6.1).

---

## 19. STEAM

- **Steamworks.NET** con inicialización segura (el juego arranca aunque Steam no esté). Capa `IPlatformService` para poder probar sin Steam.
- **Logros (≥ 40)**, ejemplos: "Primer limón", "Contrataste a tu primo", "Huelga general", "Tiburón certificado", "Santo laico", "Sin gerentes hasta el millón", "El plátano de 120.000 $", "Te seguí hasta aquí" (mudarte con el rival detrás), "Despegue", "Opa hostil", "Eres el problema", "La cooperativa", logros de modo infinito.
- **Steam Cloud** para los guardados (Auto-Cloud sobre la carpeta de guardado). **Rich Presence**: "Vendiendo tacos en Villalimón · 2,3 M $".
- **Steam Deck:** objetivo "Verificado": UI legible a 1280×800, todo con mando, teclado virtual donde haga falta, 40-60 FPS con preajuste "Deck".
- Plataformas: **Windows (x64), macOS (Universal, backend Mono para poder compilar desde Windows) y Linux (x64)**. Pruebas en Mac reales antes del lanzamiento (documentar los pasos en `docs/BUILD.md`).
- Precio objetivo: **19,99 $**. Sin DLC ni micropagos en el lanzamiento.

---

## 20. ARQUITECTURA TÉCNICA

### 20.1 Stack
- **Unity 6.3 LTS**, URP, C#, **New Input System**, **Cinemachine 3** (cámara FP y secuencias), **UI Toolkit**, **Unity Localization**, **AI Navigation** (NavMesh para clientes y empleados), **Unity Test Framework**, `com.unity.nuget.newtonsoft-json` para guardados, **Steamworks.NET**, ProBuilder (solo desde scripts).
- Plugin oficial de Unity para Claude Code para controlar el editor, generar escenas y leer logs.

### 20.2 Estructura
```
Assets/
  Scripts/
    Core/            (asmdef Lemons.Core, sin UnityEngine)  economía, negocios, empleados, reputación,
                     eventos, rival, inmuebles, lujos, prestigio, offline, comandos, guardado (DTOs)
    Game/            (asmdef Lemons.Game)  MonoBehaviours, vistas, input, cámara, minijuegos, audio
    UI/              (asmdef Lemons.UI)    UI Toolkit, paneles, formato de números
    Platform/        (asmdef Lemons.Platform) Steam, guardado en disco, ajustes
  Editor/
    Builders/        generadores de ciudades, locales, prefabs, materiales
    Tools/           validador de datos, exportador de balance a CSV
  Data/              *.json de balance, eventos, rasgos, ciudades, logros
  Art/ Audio/ Localization/ Scenes/
Tests/
  EditMode/  PlayMode/  Balance/
docs/  DECISIONES.md PROGRESO.md BUILD.md MUSICA.md BALANCE.md
CLAUDE.md  CREDITS.md
```

### 20.3 Principios
- **Simulación determinista** en `Lemons.Core` con tick fijo de 10 Hz y un `GameState` serializable. La presentación lee el estado y emite **comandos** (`BuyLevelCommand`, `HireCommand`, `SetPriceCommand`…). Esto deja el juego **preparado para cooperativo** en el futuro (los comandos se podrían enviar por red) sin implementarlo ahora.
- Sin singletons con estado; inyección simple por un `GameContext`.
- Bus de eventos tipado para notificaciones de UI y audio.
- RNG con semilla por partida (reproducible en tests).
- Guardado: JSON versionado, autoguardado cada 60 s y al salir, **3 copias rotativas**, migraciones por versión, detección de archivo corrupto con recuperación desde la copia anterior. Escritura atómica (archivo temporal + renombrado).
- Rendimiento: GPU instancing y *static batching* en la ciudad, LODs simples, oclusión por barrios, máximo ~150 NPC visibles con *pooling*; clientes lejanos se simulan solo como números.
- Objetivos: 60 FPS en una GTX 1060 / equivalente a 1080p, 40+ FPS en Steam Deck, carga inicial < 10 s, guardado < 50 ms.

### 20.4 Tests y simulador de balance
- **EditMode (núcleo):** fórmulas de coste y compra en bloque, demanda/capacidad/cuello de botella, moral y huelgas, reputación, eventos (condiciones y efectos), rival, inmuebles, lujos, cálculo de contactos, offline (límite, analítico), formato de números en ES/EN, migración de guardados, validación de todos los JSON de datos.
- **PlayMode (humo):** cargar cada ciudad, que el jugador pueda andar e interactuar con cada estación, abrir cada panel, guardar y cargar, completar cada minijuego con input simulado.
- **Simulador de balance (`Tests/Balance`)**: un bot que juega solo con estrategia "mejor retorno de inversión" (y otra variante "tiburón" y "honrado") a velocidad máxima sin gráficos, desde el minuto 0 hasta el final. Escribe `docs/BALANCE.md` y un CSV con el tiempo de cada hito de §6.5. **El test falla si algún hito se sale de ±20 %.** Debe ejecutarse en menos de 2 minutos.
- Comando único para todo: `scripts/test.sh` / `scripts/test.ps1` que lanza Unity en batchmode con EditMode, PlayMode y Balance y resume resultados.

---

## 21. HITOS (en orden; cada uno con criterios de aceptación)

**M0 · Cimientos**
Proyecto Unity 6.3 LTS con URP, paquetes, asmdefs, `CLAUDE.md` (resumen de este documento y reglas), scripts de test y build, escena vacía generada por builder.
✅ `scripts/test` pasa con un test trivial; build de Windows arranca y muestra "Hola, limón".

**M1 · Núcleo económico (sin gráficos)**
`GameState`, negocios, estaciones, niveles, compra en bloque, demanda, precio, gastos, formato de números, carga de datos JSON con validador.
✅ ≥ 60 tests EditMode en verde; un test simula 10 minutos de limonada y da ingresos dentro del rango esperado.

**M2 · Primera persona y el puesto de limonada**
Controlador FP con todas las opciones de confort, interacción, minijuego de limonada completo, clientes con NavMesh que hacen cola, HUD mínimo, Don Paco y el tutorial de los primeros 3 minutos. Estilo toon + contorno básico ya aplicado.
✅ La persona juega 10 minutos y entiende sola qué hacer; PlayMode completa un minijuego con input simulado.

**M3 · Empleados, automatización y paneles**
Contratación, rasgos, moral, huelga, máquinas, gerentes, "Toque del Jefe", panel de gestión v1 (Negocios, Empleados).
✅ Un negocio llega a funcionar solo; una huelga se puede provocar y resolver en una prueba.

**M4 · Villalimón completa**
Generador de ciudad por teselas, 6 barrios con permisos, negocios 1-6 con sus locales y minijuegos, patinete y coche, día/noche, clima, mapa.
✅ El simulador de balance cumple los hitos hasta la primera mudanza; PlayMode recorre los 6 barrios.

**M4.5 · Calidad, dificultad y tienda** *(añadido el 2026-12-18 a petición de la persona, antes de M5)*
Principio más difícil y con sentido (ingredientes, paciencia, minijuegos más exigentes) con los nuevos objetivos de §6.5; tienda de §11.3 con artículos que aparecen en el mundo; animaciones de personajes, manos y minijuegos; "juice" de §16.4 adelantado (monedas que vuelan, confeti, puesto que cambia al mejorar); mejora gráfica (luz de borde, contorno del entorno, agua, viento, sombras) con preajustes de calidad para que vaya bien en gráficas integradas; repaso de rendimiento de los scripts.
✅ El simulador cumple los nuevos objetivos de §6.5 hasta la primera mudanza; PlayMode compra en la tienda y el artículo aparece en el mundo; el juego en calidad Baja no baja de 30 FPS en la calle del puesto en esta máquina sin gráfica.

**M5 · Guardado, offline, ajustes e idiomas**
Guardado robusto con copias, informe del contable, menú de ajustes completo, Localization EN/ES de todo lo existente, mando completo.
✅ Tests de guardado/migración/corrupción; cambiar a inglés no deja ni una cadena en español.

**M6 · Reputación, eventos y rival**
Motor de eventos con los 15 eventos de Villalimón, periódico, reputación con efectos, Max Profitt (parcelas, sabotajes, cuota de mercado), LemonPhone.
✅ Ambos estilos (tiburón y honrado) llegan a la primera mudanza en el simulador dentro de objetivos.

**M7 · Inmuebles, franquicias y lujos**
Parcelas, renta, valor por desarrollo, franquicias, los 10 lujos visibles en el mundo, Vitrina.
✅ Tests de valoración; los lujos aparecen en el mapa al comprarlos.

**M8 · Mudanza y Nueva Ganancia**
Prestigio completo, Agenda de Contactos, secuencia de mudanza, Nueva Ganancia (paleta, clima, hora punta), negocios 7-8, 15 eventos nuevos.
✅ El simulador llega a la segunda mudanza en 8-10 h simuladas.

**M9 · Neo Citrus, final y modo infinito**
Neo Citrus, negocios 9-10, tendencias, 15 eventos, Opa hostil con los tres finales, créditos, ciudades generadas por semilla, Agenda infinita.
✅ El simulador termina el juego en 15-25 h; el generador produce 100 ciudades seguidas válidas (test de conectividad).

**M10 · Pase de arte y audio**
Contorno y toon pulidos, paletas, caras expresivas, partículas y *juice* de §16.4, efectos y ambientes, galimatías, sistema de música por capas (con pistas provisionales o finales).
✅ Lista de comprobación visual de §16 completada; ningún sonido falta en ninguna interacción (test que recorre todas las acciones y comprueba que disparan audio).

**M11 · Steam y plataformas**
Steamworks, logros, Cloud, Rich Presence, preajuste Deck, builds de Windows, Mac y Linux con script.
✅ Todos los logros se pueden desbloquear con el comando de depuración; los tres builds arrancan.

**M12 · Pulido final y lanzamiento**
Balance final con el simulador, rendimiento (perfilado), accesibilidad (daltonismo, escala de UI, subtítulos), pase de bugs con una lista de 100 comprobaciones en `docs/QA.md`, capturas automáticas para la tienda (script que posiciona la cámara en 10 planos bonitos y las exporta en 1920×1080), guion del tráiler.
✅ 0 errores en consola en una partida completa del bot; FPS objetivo alcanzados; la persona da el visto bueno.

---

## 22. LANZAMIENTO EN STEAM (directo a 1.0)

- La persona eligió **lanzar directamente la 1.0**, sin demo ni acceso anticipado. Para que no salga a ciegas:
  - Publicar la **página "Próximamente"** cuanto antes (en cuanto M4 tenga buen aspecto) para acumular listas de deseos durante meses.
  - Tráiler de 60-90 s que cuente la historia en 3 actos: limón a mano → imperio → opa hostil. Primeros 5 s: primera persona exprimiendo un limón y la cámara que sale volando hasta ver la ciudad entera.
  - Etiquetas sugeridas: Simulation, Incremental, Idler, Tycoon, First-Person, Management, Economy, Comedy, Satire, Casual, Stylized, Singleplayer.
  - Enviar claves a creadores de contenido de sims de negocio e incrementales unas semanas antes.
  - Nota: el Steam Next Fest exige una demo; con esta estrategia no se participa.
- Cuota de alta en Steamworks: 100 $ por juego. Página publicada al menos 2 semanas antes del lanzamiento (requisito de Steam).
- Plan posterior (no en 1.0): cooperativo 2-4 jugadores, más idiomas, una cuarta ciudad gratuita.

---

## 23. QUÉ NO HACER

- No añadir bolsa de valores, gacha, cajas de botín, anuncios ni micropagos.
- No usar marcas, logos ni personajes reales; todas las marcas son parodias inventadas.
- No hacer humor cruel con grupos reales; la sátira apunta al poder y a la jerga corporativa.
- No convertir los minijuegos en obligatorios ni largos.
- No construir escenas a mano que no se puedan regenerar con un builder.
- No dejar textos sin localizar ni números de balance en el código.
- No avanzar de hito con tests en rojo.

---

## 24. ENTREGABLES FINALES

1. Proyecto Unity completo y reproducible, con todos los builders.
2. Builds de Windows, Mac y Linux y script de subida a Steam (`steamcmd`, con instrucciones para que la persona pegue sus credenciales localmente; nunca se guardan en el repositorio).
3. `docs/` completo: decisiones, progreso, balance, música, build, QA.
4. `CREDITS.md` con todas las licencias.
5. Textos de la tienda en EN y ES (descripción corta, larga, lista de características) y el guion del tráiler.

**Empieza por M0. Antes de escribir código, resume en 10 líneas tu plan para M0 y M1 y crea `CLAUDE.md`.**
