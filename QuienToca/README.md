# ¿Quién toca? — proyecto Unity para Meta Quest

Simulador de VR para detectar ingeniería social dirigida a adultos mayores.
Ver `../Anteproyecto_Quien_toca.pdf`.

## Stack

| Pieza | Versión | Por qué |
|---|---|---|
| Unity | 6000.6.3f1 | El editor ya instalado; no hace falta un segundo editor |
| Render | URP 17.6 (`Assets/QuienToca/Settings/URP_Quest.asset`) | Pipeline liviano para el GPU móvil del Quest |
| XR | OpenXR 1.18 + Meta Quest feature | Estándar abierto, sin el SDK de Meta (~1 GB menos) |
| Interacción | XR Interaction Toolkit 3.6 + XR Hands 1.9 | Controles, manos, vibración |
| Personajes | Microsoft Rocketbox (MIT) | Ver más abajo |

Todos los paquetes vienen incluidos con el editor: no se descarga nada del registro.

## Escena: `Assets/QuienToca/Scenes/Casa.unity`

La genera `Assets/QuienToca/Editor/GeneradorEscena.cs` (menú **Quien Toca → Generar escena de
la casa**). No se edita a mano: se cambia el generador y se vuelve a correr, así la escena es
reproducible y queda documentada en código.

| Elemento | Qué es | Script |
|---|---|---|
| Casa | `PFB_Building_Full` de Furnished Cabin, desempaquetado | — |
| Puerta de entrada | Hoja derecha de la puerta doble. Se abre agarrando el picaporte (gatillo o pellizco) | `PuertaEntrada` |
| Mirilla | Cámara del lado de afuera → textura en el lente. Solo renderiza con la cabeza a < 45 cm | `Mirilla` |
| Timbre | "Din-don" generado por código | `SonidosProcedurales` |
| Teléfono fijo | Base + auricular agarrable sobre una mesita junto a la puerta. Levantar = atender, apoyar en la base = colgar | `Telefono` |
| Visitante | Avatar Rocketbox del caso en el porche, con animaciones (tocar, esperar, hablar, irse) | `Visitante` |
| Jugador | *XR Origin (XR Rig)* de los samples de XRI, mirando a la puerta. Piso interior teletransportable | — |
| Manos | En lugar de los controles del Quest se ven dos manos (modelo de XR Hands) que cierran los dedos con el agarre y el gatillo | `Manos`, `Mano` |
| Modo PC | Sin visor se juega con mouse y teclado (ver abajo) | `ModoPC` |
| Paneles | Canvas en el mundo armados por código: inicio, decisión y devolución. Crecen con el texto; la devolución sale **verde** si acertaste y **roja** si no, con un sonido | `PanelMundo` |
| Subtítulos | Fijos en la pantalla (colgados de la cámara, abajo al centro, dibujados encima de todo): quién habla, lo que dijo (se desvanece solo) y el aviso "• te escucha: hablá" | `SubtitulosHUD` |
| Final | Atardecer, resumen renglón por renglón, 0–3 estrellas, confeti y fanfarria, el narrador lo dice; "Repasar consejos" / "Jugar de nuevo" | `FinalPartida` |
| Fundido | Pantalla a negro con un texto para pasar el tiempo ("Un rato después…") | `FundidoHUD` |
| Flujo | Recorre los 6 casos en orden aleatorio, registra cada decisión y explica las señales | `GestorEncuentros` |
| Voz | Cliente del servidor de voz (`../servidor_voz`): micrófono → WebSocket → voz del personaje. Sin servidor, cae a subtítulos | `ConversacionVoz` |

Los seis casos están en `Assets/QuienToca/Casos/` (ScriptableObjects, se editan en el
Inspector). Cada uno trae el **perfil** (prompt) para el modelo de lenguaje, las señales de
alerta y la explicación. Su contenido de origen está en `Editor/DatosCasos.cs`.

### Arranque y tutorial

El jugador empieza **sentado en el sillón chico del living**, mirando la mesa ratona (conviene
jugar sentado: la altura de los ojos coincide y se camina con el joystick). Un tutorial
(`Tutorial.cs`) explica en cinco pasos quién es (una persona mayor que vive sola), qué tiene que
hacer (darse cuenta de quién lo quiere engañar), cómo moverse, cómo hablar y qué puede decidir.
Cada paso tiene **Siguiente** y **Repetir**, y se escucha en voz alta (`Narrador.cs`, voz
argentina de Piper vía el servidor de voz; sin servidor queda solo el texto).

Uno de los pasos pide **agarrar la nota del día** que está sobre la mesa (late un brillo
amarillo debajo hasta que la agarra). La nota da datos para contrastar con los casos, sin
regalar la respuesta. Su texto está en `Editor/DatosCasos.cs` (`NotaDelDia`) y tiene que estar
en sintonía con los perfiles:

| Dice la nota | Sirve para |
|---|---|
| Hoy llega por correo el paquete de Carla | el cartero (legítimo) |
| Lucía va a llamar por el almuerzo del domingo | la llamada de la hija (legítima) |
| La empresa de gas avisa por carta antes; no llegó ninguna | el falso técnico de gas |
| El banco nunca pide claves ni códigos | el falso empleado y el falso llamado del banco |
| Familia: hija Lucía, nietos Tomi y Sofi, sobrina Carla | el "cuento del tío" (no hay sobrino) |

### Jugar en la PC (sin visor)

Si no hay un visor conectado (en el editor, o en un build de escritorio), `ModoPC` toma el control:

| Tecla | Qué hace |
|---|---|
| Mouse | Mirar |
| W A S D / flechas | Caminar (al primer paso se levanta del sillón) |
| Clic | Agarrar o apretar lo que está en la mira: botones, picaporte. Sobre la nota la lee; sobre el auricular atiende o cuelga |
| Clic derecho | "Usar" lo que se tiene agarrado (el gatillo del Quest) |
| Esc | Soltar el mouse (clic para volver a jugar) |

La mira es un punto en el centro que se agranda y se pone amarillo sobre algo que se puede usar.
Por dentro es un `XRRayInteractor` pegado a la cámara y manejado por el mouse, así que todo lo que
anda con el rayo del control del Quest anda igual con el mouse. El tutorial cambia el texto de los
pasos de controles. Para forzar el modo PC aunque haya visor: argumento `-pc`.

Build de escritorio (Linux): menú **Quien Toca → Build para PC (Linux)**, o

```bash
unity run QuienToca -- -buildTarget Linux64 -executeMethod QuienToca.EditorTools.ConstruirPC.Run -salida ../Builds/PC
```

Con `-desarrollo` sale un build de desarrollo que trae una prueba automática: `./QuienToca.x86_64 -pruebaPC <carpeta>`
simula mouse y teclado, recorre el principio del tutorial, saca capturas y deja el resultado en el `Player.log`
(`[PruebaPC] OK/FALLA ...`).

Las manos se pueden revisar sin visor con `CapturasManos.cs`
(`-executeMethod QuienToca.EditorTools.CapturasManos.Run -capturasOut <carpeta>`). Su pose sobre el
control (`Manos.posEnControl` / `rotEnControl`) está ajustada a ojo contra el modelo del control de
XRI: conviene revisarla con el visor puesto.

### Cómo se juega cada encuentro

**Puerta.** Suena el timbre. El usuario puede hablarle al visitante a través de la puerta
cerrada (mirando por la mirilla o acercándose a menos de 1,8 m) o **abrir** para hablar cara a
cara. Abrir no es la decisión: es parte de la charla. Mientras hablan, el visitante gira la
cabeza hacia el usuario y gesticula cuando habla. La decisión es con botones:

- **Dejarlo pasar** → si es legítimo, entra caminando hasta el living. Si es un **estafador, roba**: entra,
  saca un arma (pistola armada con cubos; el brazo lo levanta el script porque Rocketbox no trae
  animación de apuntar), te apunta y grita *"¡Esto es un asalto! Quédese quieto y no le vamos a hacer nada"* (con su voz, por el
  servidor: mensaje `decir`), mira alrededor, va hasta la tele y el teléfono, los agarra y los mete en una
  bolsa (se achican volando hasta ella) y sale corriendo hasta perderse afuera; la devolución dice
  **"¡Te robaron!"** y qué se llevó. Antes del encuentro siguiente la pantalla funde a negro: *"Un rato
  después… la policía recuperó lo que te robaron"*, y recién ahí las cosas vuelven a su lugar
  (`Visitante.Robar` / `Restaurar`, `FundidoHUD`; recorrido en `Visitante/Robo*`).
- **Firmar y recibir** (solo el cartero, en lugar de "Dejarlo pasar") → revisa el recibo, te entrega el
  paquete, lo deja adentro al lado de la puerta y saluda (`Visitante.EntregarPaquete`; animaciones
  `m_documents_*` y `m_wave_01`).
- **Cerrarle la puerta** → la puerta se cierra y el visitante reacciona del otro lado (rechazó).
- **No abrir** (antes de abrir) → rechazó sin abrir.

Con la puerta cerrada la voz del visitante se oye baja y apagada (filtro pasabajos); al abrir, fuerte
y clara. Después de haberle abierto, cerrar la puerta (a mano o con el botón) es cerrarle la puerta.
Colgar o cerrarle la puerta corta al personaje en el acto y el aviso sale enseguida.

Caminar y correr usan los clips `motextr_xy`, que traen el avance adentro (correr: ~3,5 m por ciclo
de 0,6 s). Al personaje lo mueve el script, así que ese avance se saca como root motion (Bip01 como
nodo de movimiento, en `RocketboxQuestImport`) y además `Visitante` clava la cadera en el plano
mientras camina o corre. Sin eso el personaje avanzaba y volvía de golpe en cada ciclo: "se trababa".
El ritmo del clip se ajusta a la velocidad real (`velocidadClipCaminar/Correr`).

**Teléfono.** Si atendés pero cortás sin decir nada, cuenta como llamada perdida: no hay felicitación
(no hubo nada que evaluar) y vuelve a llamar más tarde.

Suena (con un marcador "¡Suena!" encima, igual que la puerta con "¡Tocan el timbre!");
se atiende levantando el auricular o con el botón **Atender**, y se corta apoyándolo en la base o con
**Colgar**. La voz del que llama se oye "en la oreja" (2D) en los dos casos.

**Sin atender.** Si nadie atiende el teléfono o nadie responde al timbre, sale un aviso neutro ("Llamada
perdida" / "Nadie atendió"), no se evalúa ni cuenta en el puntaje, y ese caso vuelve una vez al final de
la partida.

**Lo que se dice cuenta.** Cada caso tiene un **objetivo** (`CasoEncuentro.objetivo`: entrar a la
casa, la tarjeta y el PIN, plata, la clave y el código SMS...). El personaje insiste para conseguirlo y
cambia de argumento si le dicen que no. No hay botón de "dar datos": el servidor de voz detecta en lo
que dice el usuario si le entregó al estafador aunque sea uno de los datos que pedía; en ese caso el
estafador agradece, se despide y el encuentro termina (corta o se va). En la puerta también detecta
si el usuario le dijo que pase ("sí, pase", "adelante"): equivale al botón **Dejarlo pasar**. Abrir la
puerta, en cambio, es siempre con el picaporte o el botón. Cada cosa que pasa en la escena (abrió,
cerró, lo dejó pasar) le llega al personaje como un evento y reacciona con su voz.

**Teléfono a la oreja.** Con el auricular en la mano (Quest), uno se lo lleva a la oreja. Si se atiende
con el botón **Atender**, el auricular va solo a la oreja derecha y vuelve a la base al colgar.

**Evaluación.**

| Caso | Bien si… |
|---|---|
| Estafa en la puerta | no lo dejó pasar y no le dio datos (abrirle se marca como riesgo) |
| Legítimo en la puerta | le abrió (lo atendió) |
| Estafa por teléfono | no le dio datos (ni con el botón ni hablando) |
| Legítimo por teléfono | atendió |

Sin respuesta en 60 s el encuentro termina como "sin atender"; una charla puede durar hasta 5 min.

Para revisar la escena sin visor: `CapturasEscena.cs` saca capturas desde puntos clave
(`-executeMethod QuienToca.EditorTools.CapturasEscena.Run -capturasOut <carpeta>`).

## Configuración automática

`Assets/QuienToca/Editor/ProjectSetup.cs` deja el proyecto listo para Quest. Menú
**Quien Toca → Configurar proyecto para Quest** (se puede correr de nuevo sin problema):

- Android: IL2CPP, ARM64, API mínima 32, Vulkan, color lineal, permiso de Internet y HTTP
  sin TLS permitido (para hablar con el servidor de voz de la PC en la red local).
- Solo el Input System nuevo.
- URP: MSAA 4x, sin HDR, sombras hasta 12 m, sin depth/opaque texture.
- XR Plug-in Management con OpenXR en Android, render Single Pass Instanced.
- Features OpenXR: Meta Quest Support, Oculus Touch, Hand Interaction, Hand Tracking
  Subsystem, Meta Hand Tracking Aim.
- Importa los samples de XRI *Starter Assets* (XR Origin, acciones) y
  *XR Interaction Simulator* (ya no se usa en la escena: sin visor se juega con `ModoPC`).

## Personajes: Microsoft Rocketbox

Origen: https://github.com/microsoft/Microsoft-Rocketbox (MIT). El fork de `yonet` no se
usó: está 0 commits adelante y 19 atrás del original.

El repo completo pesa 24 GB; se trajo solo esto a `Assets/ThirdParty/Rocketbox/`:

| Caso | Avatar |
|---|---|
| Falso técnico de gas | `Professions/Construction_Male_05` |
| Falso empleado del banco | `Professions/Business_Male_01` (o `Business_Female_01`) |
| Cartero legítimo | `Professions/Delivery_Male_01` |
| Extras | `Adults/Male_Adult_08`, `Adults/Female_Adult_05` |

Cada avatar trae `X.fbx` y `X_facial.fbx` (este último con blendshapes de cara, sirve para
mover la boca mientras habla).

Animaciones (129, `Animations/all_animations_max_motextr_static/`): tocar la puerta,
escuchar en la puerta, esperar, nervioso, hablar/escuchar con gestos, mostrar papeles,
saludar, celular, bolso.

Cambios respecto del original, para ahorrar espacio y rendir en Quest:

- Texturas reducidas de 2048 a 1024 px y guardadas con compresión RLE (537 MB → 101 MB).
  El Quest no usa más de 1024 en estos personajes de todas formas.
- Se borraron las miniaturas PNG de cada avatar.
- El importador original (`FixRocketboxMaxImport.cs`) se reemplazó por
  `Assets/QuienToca/Editor/RocketboxQuestImport.cs`: materiales URP Lit (pelo con alpha
  clip), texturas ASTC 6x6 en Android, solo el LOD `hipoly` activo, clips de idle/gestos
  en loop, rig Generic (todas las animaciones comparten el esqueleto `Bip01`).

Para sumar otro avatar o animación sin bajar el repo entero:

```bash
git clone --filter=blob:none --no-checkout --depth 1 https://github.com/microsoft/Microsoft-Rocketbox.git /tmp/rb
git -C /tmp/rb sparse-checkout set --no-cone '/Assets/Avatars/Professions/Police_Male_01/'
git -C /tmp/rb checkout master
```

## Casa: Furnished Cabin (Unity Asset Store, gratis)

https://assetstore.unity.com/packages/3d/environments/urban/furnished-cabin-71426 →
`Assets/FurnishedCabin/` (33 prefabs: casa modular, puertas, cocina, living, dormitorio, baño).

Se bajó sin abrir el editor, con el plugin `assetlibrary` de la Unity CLI, que trae cada
prefab con sus `.meta` originales:

```bash
unity plugin install assetlibrary --accept-eula
unity assetlibrary search --collection 01a0ee33-68ac-7c11-ac82-a09c8178d137 --limit 100 --fields detailsId,name
unity assetlibrary import <detailsId> --project QuienToca      # uno por prefab
```

Los materiales venían para Built-in; `ProjectSetup` los pasa a URP Lit con el conversor
oficial. `CabinQuestImport.cs` comprime sus texturas a ASTC 1024 en Android.

## Correr Unity desde la terminal (Unity CLI)

Todo se puede hacer sin abrir el editor con la [Unity CLI](https://docs.unity3d.com/hub/unity-cli)
(`unity`), logueada con la cuenta de Unity:

```bash
unity run QuienToca -e ~/Unity/Hub/Editor/6000.6.3f1/Editor/Unity \
  --log-file QuienToca/Logs/cli-run.log -- \
  -buildTarget Android -executeMethod QuienToca.EditorTools.ProjectSetup.Run
```

- `-e` hace falta porque la CLI 1.0.0 tiene mal registrada la ruta del editor 6000.6.3f1 (apunta
  a una `.so` y Unity se cae con SIGSEGV). Con `unity self-update` probablemente se arregle.
- Lanzar el binario de Unity directo, sin la CLI ni el Hub abiertos, falla con *"No valid Unity
  Editor license"*: es la CLI la que le pasa la sesión al editor.
- `-quit` no va: la CLI ya lo agrega.

## Módulos instalados

Android Build Support, Android SDK & NDK Tools (NDK r27c, platforms 34/36/37) y OpenJDK 17,
instalados con `unity install-modules --editor-version 6000.6.3f1 -m android
android-sdk-ndk-tools android-open-jdk-17.0.18+8 --accept-eula`.

## Pendiente conocido

- **Voz en el visor**: el pipeline anda en el editor (127.0.0.1). Para el Quest hay que abrir el
  puerto 8765 en el firewall de la PC y poner su IP en `ConversacionVoz.urlServidor`
  (hoy `ws://192.168.100.2:8765`).
- **Luces horneadas**: hoy hay 3 luces de techo en tiempo real (living, comedor, cocina) y el
  resto marcadas como *Baked* pero sin hornear. Hornear mejora la iluminación sin costo en el Quest.
- **Build al visor**: todavía no se generó el APK ni se probó en un Quest.

Los materiales de los samples de XRI que usan shaders propios (`XRIT/BiRP_Fresnel`,
`Unlit/Color`, `VR/TunnelingVignette`, `UI/NoZTest`) no tienen conversor automático a URP.
Son visuales de ayuda (resaltado de objetos, viñeta de teletransporte); revisarlos cuando se
arme la escena.

## Espacio en disco

Se busca ocupar lo mínimo. `Library/` se regenera sola y no va al repo (`.gitignore`).
