# Servidor de voz — ¿Quién toca?

Corre en la PC. El Quest (o el editor de Unity) le manda el micrófono por WebSocket y recibe
la voz del personaje. Todo local, sin servicios en la nube.

```text
micrófono ──PCM16──▶ Silero VAD v5 ──▶ Parakeet TDT 0.6B v3 ──texto──▶ Qwen3 4B Instruct 2507 (Ollama)
                                                                              │ streaming
   parlante ◀──PCM16── Piper (es_AR-daniela / es_MX-ald) ◀── frase por frase ◀┘
```

| Pieza | Modelo | Runtime | Tamaño |
|---|---|---|---|
| Detección de voz | Silero VAD v5 | sherpa-onnx (CPU) | 2 MB |
| Transcripción | NVIDIA Parakeet TDT 0.6B v3, int8 | sherpa-onnx (CPU) | 640 MB |
| Personaje | Qwen3 4B Instruct 2507, Q4_K_M | Ollama (GPU) | 2,5 GB |
| Voz | Piper: una voz por personaje (es_AR-daniela, es_MX-ald, es_ES-davefx, es_ES-miro, es_ES-sharvard, es_ES-carlfm) | sherpa-onnx (CPU) | ~490 MB |

El mismo LLM hace una segunda consulta corta, en paralelo con la respuesta (no suma latencia),
con el **objetivo** del caso que manda Unity: decide si lo último que dijo el usuario le entregó al
estafador aunque sea uno de los datos que pedía (avisa `datos_entregados`; el personaje agradece y se
despide) y, en la puerta, si le dijo que pase (avisa `deja_pasar`). Las reglas de personaje le piden al
estafador insistir y cambiar de argumento hasta conseguir su objetivo.

## Instalación

Requiere Python 3.10+, [uv](https://docs.astral.sh/uv/) y [Ollama](https://ollama.com).

```bash
cd servidor_voz
uv sync                                   # crea .venv (~100 MB)
uv run descargar_modelos.py               # baja VAD, Parakeet y las voces a ./modelos
ollama pull qwen3:4b-instruct-2507-q4_K_M
```

`sherpa-onnx` está fijado en 1.x: la 2.x ya no incluye eSpeak, que es el fonetizador que
usan las voces de Piper, y la síntesis falla con *"no frontend available"*.

## Uso

```bash
uv run servidor.py            # ws://0.0.0.0:8765
uv run probar_servidor.py     # prueba de punta a punta sin Unity (en otra terminal)
```

Variables opcionales: `QT_PUERTO` (8765), `QT_OLLAMA` (http://127.0.0.1:11434),
`QT_MODELO`, `QT_HILOS` (4).

Para que el Quest llegue a la PC, el puerto tiene que estar abierto en el firewall
(`sudo ufw allow 8765/tcp`) y la URL del cliente en Unity (`ConversacionVoz.urlServidor`)
tiene que tener la IP de la PC en la red local.

## Protocolo

Documentado al principio de `servidor.py`. En resumen: el cliente manda un JSON `inicio` con
el perfil del caso y después audio PCM16 crudo; el servidor contesta con JSON (`usuario`,
`personaje`, `audio`, `fin_turno`, `datos_entregados`) y el audio de cada frase en binario.
Es half-duplex: mientras el personaje habla, el servidor ignora el micrófono.

Para el narrador del tutorial hay un pedido aparte, sin LLM ni `inicio`:
`{"tipo":"narrar","texto","voz"}` → audio + `{"tipo":"fin_narracion"}`.
`{"tipo":"decir","texto"}` → el personaje dice esa frase tal cual, con su voz y sin LLM (queda en la
historia; se usa para el grito del asalto).

El cliente también manda **eventos de escena** (`{"tipo":"evento","texto":"El dueño de casa
abrió la puerta..."}`). Entran a la historia del LLM entre corchetes y el personaje reacciona
con una respuesta, igual que si el usuario hubiera hablado. Las respuestas (a la voz o a un
evento) van de a una: nunca se pisan.

## Cómo se mantiene en personaje

Un modelo de 4B tiende a romper el papel de estafador: se delata cuando le cierran la puerta,
se arrepiente o le aconseja al usuario llamar al banco. Por eso el servidor agrega al perfil de
cada caso reglas fijas (`REGLAS_ESTAFADOR` / `REGLAS_LEGITIMO` en `servidor.py`): no admitir
nunca la estafa, insistir u ofenderse si lo rechazan, aceptar los datos y pedir el siguiente,
tratar de usted y no decir malas palabras.

El VAD guarda 300 ms de audio previo a cada frase (`PREROLL`): sin eso se comía la primera
palabra ("¿Quién es?").

## Voces

El campo `voz` del `inicio` acepta un alias (`masculina`, `femenina`) o el nombre de cualquier voz de
Piper descargada en `./modelos`, con el hablante opcional después de `#` (`es_ES-sharvard-medium#0`).
Las dos de alias se cargan al arrancar; las demás, la primera vez que se usan (~0,5 s). Cada caso
de Unity elige la suya en `CasoEncuentro.vozPiper`.

Que la voz corresponda al género del personaje se verificó midiendo el tono (F0) de cada una:
`es_MX-claude` resultó femenina (184 Hz, igual que daniela) y se sacó. Hoy: técnico de gas `ald`,
empleado del banco `davefx`, cartero `sharvard#0`, cuento del tío `miro`, home banking `carlfm-x_low`
(calidad baja a propósito: suena a teléfono) y la hija `daniela`.

## Latencia medida

Con `probar_servidor.py` en esta PC (RTX 5060 Ti 16 GB, 16 hilos): **0,5–1,3 s** desde que el
VAD detecta el fin del habla hasta que sale el primer audio del personaje. A eso se suman los
0,7 s de silencio que el VAD espera para dar el turno por terminado.
