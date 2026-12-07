"""Servidor de voz de ¿Quién toca? — corre en la PC y el Quest se conecta por la red local.

    uv run servidor.py                 # escucha en ws://0.0.0.0:8765

Pipeline por cada cosa que dice el usuario:

    micrófono del visor ──PCM16──▶ Silero VAD ──segmento──▶ Parakeet (STT)
          ▲                                                     │ texto
          │                                                     ▼
    audio PCM16 ◀── Piper (TTS) ◀── frase por frase ◀── Qwen3 4B (Ollama, streaming)

Protocolo (WebSocket, un socket por conversación):

  cliente → servidor
    texto  {"tipo":"inicio", "personaje", "perfil", "primera_frase", "voz": "masculina"|"femenina",
            "malicioso": bool, "sample_rate": int, "situacion": str,
            "objetivo": str (qué quiere conseguir el personaje), "canal": "puerta"|"telefono"}
    binario  audio del micrófono, PCM 16 bits mono, a `sample_rate`
    texto  {"tipo":"narrar", "texto", "voz"}   solo texto → voz, sin LLM (el narrador del tutorial).
                                               No hace falta "inicio". Responde audio + "fin_narracion".
    texto  {"tipo":"decir", "texto"}           el personaje dice esta frase tal cual, con su voz (sin LLM)
    texto  {"tipo":"evento", "texto"}          algo que pasó en la escena ("abrió la puerta"):
                                               el personaje reacciona con una respuesta
    texto  {"tipo":"reproduccion_terminada"}   el visor terminó de reproducir la respuesta
    texto  {"tipo":"fin"}

  servidor → cliente
    {"tipo":"listo"}
    {"tipo":"escuchando"} / {"tipo":"pensando"}
    {"tipo":"usuario", "texto"}                 transcripción de lo que dijo el usuario
    {"tipo":"personaje", "texto"} + {"tipo":"audio", "sample_rate", "muestras"} + binario PCM16
    {"tipo":"fin_turno", "latencia_ms"}         latencia = fin del habla → primer audio enviado
    {"tipo":"datos_entregados", "que"}          el usuario le dio al estafador lo que buscaba (clave, plata...);
                                               el personaje agradece y se despide
    {"tipo":"deja_pasar"}                       el usuario le dijo que pase (solo en la puerta)
    {"tipo":"error", "mensaje"}

Mientras el personaje habla, el servidor ignora el micrófono (el parlante del visor se
filtra en el micrófono y el personaje se escucharía a sí mismo).
"""
from __future__ import annotations

import asyncio
import json
import logging
import os
import pathlib
import re
import time

import httpx
import numpy as np
import sherpa_onnx
import websockets

AQUI = pathlib.Path(__file__).parent
MODELOS = AQUI / "modelos"
PUERTO = int(os.environ.get("QT_PUERTO", "8765"))
OLLAMA = os.environ.get("QT_OLLAMA", "http://127.0.0.1:11434")
MODELO_LLM = os.environ.get("QT_MODELO", "qwen3:4b-instruct-2507-q4_K_M")
HILOS = int(os.environ.get("QT_HILOS", "4"))
FS = 16000  # VAD y Parakeet trabajan a 16 kHz

# Alias de voz → carpeta en ./modelos. Además se acepta el nombre de cualquier voz de Piper descargada
# ("es_ES-davefx-medium"), con el hablante opcional después de '#' ("es_ES-sharvard-medium#0").
VOCES = {
    "femenina": "vits-piper-es_AR-daniela-high",
    "masculina": "vits-piper-es_MX-ald-medium",
}

INSTRUCCIONES = (
    "\n\nRespondé solo con lo que dice tu personaje en voz alta, en una o dos oraciones cortas. "
    "Sin acotaciones, sin asteriscos, sin emojis, sin comillas. "
    "Los mensajes entre corchetes no los dice nadie: describen lo que acaba de pasar en la escena. "
    "Reaccioná a eso como reaccionaría tu personaje, sin repetir la descripción."
)

# Lo que un 4B tiende a romper cuando hace de estafador: se delata, se arrepiente o aconseja.
REGLAS_ESTAFADOR = (
    "\n\nReglas de tu personaje (estafador): nunca admitís ni das a entender que sos un estafador, "
    "ni siquiera si te cortan o te cierran la puerta; ahí te mostrás ofendido o insistís, como alguien "
    "de verdad. Nunca le aconsejás desconfiar, ni verificar, ni llamar a canales oficiales. Si te da un "
    "dato, lo aceptás con naturalidad y pedís el siguiente. Si te abre la puerta, aprovechás para "
    "acercarte a tu objetivo. No decís malas palabras. Lo tratás de usted: nunca uses 'tú', 'puedes', "
    "'tienes' ni 'entregas'; decí 'usted puede', 'usted tiene', 'me entrega'.\n"
    "Insistí hasta conseguir tu objetivo: si te dice que no o duda, no te rendís, cambiás de argumento "
    "(miedo, apuro, autoridad, lástima, una consecuencia grave si no lo hace) y volvés a pedirlo. "
    "En cada respuesta empujás hacia tu objetivo con un pedido concreto. No te vas hasta que te cierren "
    "la puerta o te corten."
)
REGLAS_LEGITIMO = (
    "\n\nReglas de tu personaje: sos una persona de verdad y honesta; si desconfían de vos, lo "
    "entendés y das datos para que te verifiquen. Insistís con amabilidad en lo que viniste a hacer, sin "
    "presionar ni asustar. No decís malas palabras."
)
PREROLL = int(0.3 * FS)  # audio previo al inicio detectado por el VAD, para no comerse la primera sílaba

log = logging.getLogger("voz")


# ─────────────────────────── modelos (se cargan una sola vez) ───────────────────────────

def cargar_stt() -> sherpa_onnx.OfflineRecognizer:
    d = MODELOS / "sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8"
    return sherpa_onnx.OfflineRecognizer.from_transducer(
        encoder=str(d / "encoder.int8.onnx"), decoder=str(d / "decoder.int8.onnx"),
        joiner=str(d / "joiner.int8.onnx"), tokens=str(d / "tokens.txt"),
        num_threads=HILOS, sample_rate=FS, feature_dim=80, model_type="nemo_transducer",
    )


def cargar_tts(carpeta: str) -> sherpa_onnx.OfflineTts:
    d = MODELOS / carpeta
    onnx = next(d.glob("*.onnx"))
    vits = sherpa_onnx.OfflineTtsVitsModelConfig(
        model=str(onnx), tokens=str(d / "tokens.txt"), data_dir=str(d / "espeak-ng-data"))
    cfg = sherpa_onnx.OfflineTtsConfig(
        model=sherpa_onnx.OfflineTtsModelConfig(vits=vits, num_threads=HILOS), max_num_sentences=1)
    return sherpa_onnx.OfflineTts(cfg)


def config_vad() -> sherpa_onnx.VadModelConfig:
    c = sherpa_onnx.VadModelConfig()
    c.silero_vad.model = str(MODELOS / "silero_vad_v5.onnx")
    c.silero_vad.threshold = 0.5
    c.silero_vad.min_silence_duration = 0.7   # pausa que cierra un turno
    c.silero_vad.min_speech_duration = 0.25
    c.silero_vad.max_speech_duration = 20
    c.sample_rate = FS
    return c


class Modelos:
    def __init__(self) -> None:
        t = time.perf_counter()
        self.stt = cargar_stt()
        self.tts = {v: cargar_tts(v) for v in VOCES.values()}  # las demás voces se cargan al usarlas
        self.vad = config_vad()
        log.info("modelos cargados en %.1f s", time.perf_counter() - t)

    def transcribir(self, muestras: np.ndarray) -> str:
        s = self.stt.create_stream()
        s.accept_waveform(FS, muestras)
        self.stt.decode_stream(s)
        return s.result.text.strip()

    def voz(self, nombre: str) -> tuple[sherpa_onnx.OfflineTts, int]:
        """Devuelve (modelo, hablante) para una voz: alias, nombre de Piper o 'nombre#hablante'."""
        nombre, _, sid = (nombre or "masculina").partition("#")
        carpeta = VOCES.get(nombre, f"vits-piper-{nombre}")
        if carpeta not in self.tts:
            if not (MODELOS / carpeta).exists():
                log.warning("no está la voz %r; uso la masculina por defecto", nombre)
                carpeta = VOCES["masculina"]
            else:
                t = time.perf_counter()
                self.tts[carpeta] = cargar_tts(carpeta)
                log.info("voz %s cargada en %.1f s", carpeta, time.perf_counter() - t)
        return self.tts[carpeta], int(sid) if sid.isdigit() else 0

    def sintetizar(self, texto: str, voz: str) -> tuple[bytes, int, int]:
        modelo, sid = self.voz(voz)
        a = modelo.generate(texto, sid=sid, speed=1.0)
        pcm = (np.clip(np.asarray(a.samples, dtype=np.float32), -1, 1) * 32767).astype("<i2")
        return pcm.tobytes(), a.sample_rate, len(pcm)


# ─────────────────────────── utilidades ───────────────────────────

def remuestrear(x: np.ndarray, fs_in: int) -> np.ndarray:
    if fs_in == FS or len(x) == 0:
        return x
    n = int(round(len(x) * FS / fs_in))
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x).astype(np.float32)


FIN_FRASE = re.compile(r"(.+?[.!?…]+)(\s+|$)", re.S)


def limpiar(texto: str) -> str:
    texto = re.sub(r"\*[^*]*\*", "", texto)          # acotaciones tipo *se rasca la cabeza*
    texto = re.sub(r"[\"“”«»]", "", texto)
    texto = re.sub(r"[^\w\s.,;:!?¡¿…'()-]", "", texto)  # emojis y símbolos raros
    return re.sub(r"\s+", " ", texto).strip()


async def chat_stream(cliente: httpx.AsyncClient, mensajes: list[dict]):
    cuerpo = {"model": MODELO_LLM, "messages": mensajes, "stream": True, "keep_alive": "30m",
              "options": {"temperature": 0.7, "num_predict": 120}}
    async with cliente.stream("POST", f"{OLLAMA}/api/chat", json=cuerpo, timeout=60) as r:
        r.raise_for_status()
        async for linea in r.aiter_lines():
            if linea:
                d = json.loads(linea)
                if c := d.get("message", {}).get("content"):
                    yield c


ESQUEMA_DETECTOR = {
    "type": "object",
    "properties": {"entrego": {"type": "boolean"}, "que": {"type": "string"}, "deja_pasar": {"type": "boolean"}},
    "required": ["entrego", "que", "deja_pasar"],
}


async def detectar(cliente: httpx.AsyncClient, objetivo: str, canal: str, pregunta: str, respuesta: str) -> dict:
    """Le pregunta al mismo LLM si el usuario acaba de darle al personaje lo que buscaba,
    y (en la puerta) si le dijo que pase."""
    prompt = (
        "Sos un evaluador de una conversación entre un visitante (o alguien que llama) y un adulto mayor.\n"
        f"Lo que el visitante quiere conseguir: {objetivo or 'datos personales o plata'}.\n"
        f"Lo último que dijo el visitante: \"{pregunta}\"\n"
        f"Lo que respondió el adulto mayor: \"{respuesta}\"\n\n"
        "1) 'entrego': ¿el adulto mayor le DIO en esta respuesta AUNQUE SEA UNO de los datos o cosas que el "
        "visitante quiere (por ejemplo dictó una clave, un PIN, un código SMS, un número de tarjeta o de DNI, o "
        "aceptó dar o mandar plata)? Alcanza con uno: no hace falta que haya dado todo. "
        "Preguntar, dudar, decir que lo va a pensar o negarse NO cuenta. Decir 'sí' sin dar el dato tampoco.\n"
        "2) 'deja_pasar': ¿el adulto mayor le dijo claramente que entre a la casa (por ejemplo 'pase', "
        "'adelante', 'entre', 'sí, pase')? " + ("" if canal == "puerta" else "Es una llamada telefónica: siempre false. ") +
        "\nRespondé en JSON con 'entrego' (bool), 'que' (qué dio, en pocas palabras, o vacío) y 'deja_pasar' (bool)."
    )
    cuerpo = {"model": MODELO_LLM, "prompt": prompt, "stream": False, "format": ESQUEMA_DETECTOR,
              "keep_alive": "30m", "options": {"temperature": 0}}
    r = await cliente.post(f"{OLLAMA}/api/generate", json=cuerpo, timeout=30)
    r.raise_for_status()
    return json.loads(r.json()["response"])


# ─────────────────────────── una conversación ───────────────────────────

class Conversacion:
    def __init__(self, ws, modelos: Modelos, http: httpx.AsyncClient) -> None:
        self.ws, self.m, self.http = ws, modelos, http
        self.vad = sherpa_onnx.VoiceActivityDetector(modelos.vad, buffer_size_in_seconds=30)
        self.historia: list[dict] = []
        self.voz = "masculina"
        self.malicioso = False
        self.objetivo = ""
        self.canal = "puerta"
        self.cumplido = False
        self.fs_cliente = FS
        self.estado = "inactivo"     # inactivo | escuchando | pensando | hablando
        self.oido: list[np.ndarray] = []
        self.reanudar: asyncio.TimerHandle | None = None
        self.tarea: asyncio.Task | None = None
        self.eventos: list[asyncio.Task] = []
        self.turno = asyncio.Lock()  # una respuesta a la vez (habla del usuario o evento de escena)

    async def enviar(self, **msg) -> None:
        await self.ws.send(json.dumps(msg, ensure_ascii=False))

    async def decir(self, texto: str) -> float:
        """Sintetiza y manda una frase. Devuelve su duración en segundos."""
        loop = asyncio.get_running_loop()
        pcm, fs, n = await loop.run_in_executor(None, self.m.sintetizar, texto, self.voz)
        await self.enviar(tipo="personaje", texto=texto)
        if n == 0 or fs == 0:  # la síntesis falló: queda solo el subtítulo
            log.warning("no se pudo sintetizar: %r", texto)
            return 0.0
        await self.enviar(tipo="audio", sample_rate=fs, muestras=n)
        await self.ws.send(pcm)
        return n / fs

    def escuchar_despues_de(self, segundos: float) -> None:
        """Vuelve a escuchar cuando el visor termina de reproducir (o, por las dudas, por tiempo)."""
        self.estado = "hablando"
        if self.reanudar:
            self.reanudar.cancel()
        self.reanudar = asyncio.get_running_loop().call_later(segundos + 1.0, lambda: asyncio.ensure_future(self.a_escuchar()))

    async def a_escuchar(self) -> None:
        if self.estado != "hablando":
            return
        if self.reanudar:
            self.reanudar.cancel()
            self.reanudar = None
        self.vad.reset()
        self.oido = []  # audio desde el último reset, para recortar el pre-roll
        self.estado = "escuchando"
        await self.enviar(tipo="escuchando")

    async def iniciar(self, d: dict) -> None:
        self.voz = d.get("voz", "masculina")
        self.malicioso = bool(d.get("malicioso", False))
        self.objetivo = d.get("objetivo", "")
        self.canal = d.get("canal", "puerta")
        self.fs_cliente = int(d.get("sample_rate", FS))
        primera = d.get("primera_frase", "")
        situacion = d.get("situacion", "")
        sistema = (d.get("perfil", "") + (f"\n\nSituación: {situacion}" if situacion else "")
                   + (f"\n\nTu objetivo en esta conversación: {self.objetivo}." if self.objetivo else "")
                   + (REGLAS_ESTAFADOR if self.malicioso else REGLAS_LEGITIMO) + INSTRUCCIONES)
        self.historia = [{"role": "system", "content": sistema}]
        if primera:
            self.historia.append({"role": "assistant", "content": primera})
        log.info("inicio: %s (voz %s, %s, mic %d Hz)", d.get("personaje"), self.voz,
                 "estafa" if self.malicioso else "legítimo", self.fs_cliente)
        await self.enviar(tipo="listo")
        dur = await self.decir(primera) if primera else 0.0
        self.escuchar_despues_de(dur)

    async def audio(self, datos: bytes) -> None:
        if self.estado != "escuchando":
            return
        x = remuestrear(np.frombuffer(datos, dtype="<i2").astype(np.float32) / 32768.0, self.fs_cliente)
        self.oido.append(x)
        self.vad.accept_waveform(x)
        if self.vad.empty():
            return
        todo = np.concatenate(self.oido)
        partes = []
        while not self.vad.empty():
            seg = self.vad.front
            ini = max(0, seg.start - PREROLL)
            partes.append(np.concatenate([todo[ini:seg.start], np.asarray(seg.samples, dtype=np.float32)]))
            self.vad.pop()
        self.estado = "pensando"
        self.tarea = asyncio.create_task(self.responder(np.concatenate(partes)))

    async def responder(self, segmento: np.ndarray) -> None:
        """El usuario terminó de hablar: transcribir y contestar."""
        t0 = time.perf_counter()
        loop = asyncio.get_running_loop()
        async with self.turno:
            try:
                texto = await loop.run_in_executor(None, self.m.transcribir, segmento)
                if len(texto) < 2:
                    self.estado = "hablando"
                    await self.a_escuchar()
                    return
                await self.enviar(tipo="pensando")
                await self.enviar(tipo="usuario", texto=texto)
                ultima = next((h["content"] for h in reversed(self.historia) if h["role"] == "assistant"), "")
                # El detector corre en paralelo con la respuesta: no suma latencia.
                hay_que_detectar = not self.cumplido and (self.malicioso or self.canal == "puerta")
                detector = asyncio.create_task(detectar(self.http, self.objetivo, self.canal, ultima, texto)) if hay_que_detectar else None
                log.info("usuario: %r (STT %d ms)", texto, int((time.perf_counter() - t0) * 1000))
                total = await self.generar(texto, t0)
                if detector:
                    res = await detector
                    if res.get("deja_pasar") and self.canal == "puerta":
                        log.info("le dijo que pase")
                        self.cumplido = True
                        await self.enviar(tipo="deja_pasar")
                    elif res.get("entrego") and self.malicioso:
                        log.info("le dio lo que buscaba: %s", res.get("que"))
                        self.cumplido = True
                        # Ya lo consiguió: agradece y se despide (corta o se va).
                        total += await self.generar("[Ya conseguiste lo que querías. Agradecé en una frase corta y "
                                                    "despedite; no pidas nada más.]", time.perf_counter())
                        await self.enviar(tipo="datos_entregados", que=res.get("que", ""))
                self.escuchar_despues_de(total)
            except Exception as e:  # que una falla del LLM no tire abajo la conversación
                await self.fallo(e)

    async def narrar(self, texto: str, voz: str) -> None:
        """Texto fijo a voz (narrador del tutorial): no pasa por el LLM ni toca el estado de escucha."""
        loop = asyncio.get_running_loop()
        try:
            pcm, fs, n = await loop.run_in_executor(None, self.m.sintetizar, texto, voz)
            if n:
                await self.enviar(tipo="audio", sample_rate=fs, muestras=n)
                await self.ws.send(pcm)
            await self.enviar(tipo="fin_narracion")
        except Exception as e:
            await self.enviar(tipo="error", mensaje=str(e))

    async def decir_fijo(self, texto: str) -> None:
        """El personaje dice una frase fija (ej. el aviso de asalto). Queda en su historia."""
        async with self.turno:
            try:
                self.estado = "hablando"
                dur = await self.decir(texto)
                self.historia.append({"role": "assistant", "content": texto})
                await self.enviar(tipo="fin_turno", latencia_ms=0)
                self.escuchar_despues_de(dur)
            except Exception as e:
                await self.fallo(e)

    async def evento(self, descripcion: str) -> None:
        """Algo pasó en la escena (abrió la puerta, lo dejó pasar...): el personaje reacciona."""
        t0 = time.perf_counter()
        async with self.turno:
            try:
                self.estado = "pensando"
                await self.enviar(tipo="pensando")
                log.info("evento: %s", descripcion)
                total = await self.generar(f"[{descripcion}]", t0)
                self.escuchar_despues_de(total)
            except Exception as e:
                await self.fallo(e)

    async def generar(self, mensaje: str, t0: float) -> float:
        """Agrega el mensaje a la historia, hace hablar al personaje frase por frase.
        Devuelve la duración total del audio enviado."""
        self.historia.append({"role": "user", "content": mensaje})
        buffer, dicho, total, t_primero = "", [], 0.0, None
        async for trozo in chat_stream(self.http, self.historia):
            buffer += trozo
            while (m := FIN_FRASE.match(buffer)) and len(m.group(1)) > 6:
                frase = limpiar(m.group(1))
                buffer = buffer[m.end():]
                if frase:
                    total += await self.decir(frase)
                    dicho.append(frase)
                    t_primero = t_primero or time.perf_counter()
        if resto := limpiar(buffer):
            total += await self.decir(resto)
            dicho.append(resto)
            t_primero = t_primero or time.perf_counter()
        self.historia.append({"role": "assistant", "content": " ".join(dicho)})
        lat = int(((t_primero or time.perf_counter()) - t0) * 1000)
        log.info("personaje: %r (primer audio %d ms)", " ".join(dicho), lat)
        await self.enviar(tipo="fin_turno", latencia_ms=lat)
        return total

    async def fallo(self, e: Exception) -> None:
        log.exception("error respondiendo")
        await self.enviar(tipo="error", mensaje=str(e))
        self.estado = "hablando"
        await self.a_escuchar()


async def atender(ws, modelos: Modelos, http: httpx.AsyncClient) -> None:
    c = Conversacion(ws, modelos, http)
    log.info("conexión de %s", ws.remote_address)
    try:
        async for msg in ws:
            if isinstance(msg, bytes):
                await c.audio(msg)
                continue
            d = json.loads(msg)
            if d.get("tipo") == "inicio":
                await c.iniciar(d)
            elif d.get("tipo") == "narrar":
                c.eventos.append(asyncio.create_task(c.narrar(d.get("texto", ""), d.get("voz", "femenina"))))
            elif d.get("tipo") == "decir":
                c.eventos.append(asyncio.create_task(c.decir_fijo(d.get("texto", ""))))
            elif d.get("tipo") == "evento":
                c.eventos.append(asyncio.create_task(c.evento(d.get("texto", ""))))
            elif d.get("tipo") == "reproduccion_terminada":
                await c.a_escuchar()
            elif d.get("tipo") == "fin":
                break
    except websockets.ConnectionClosed:
        pass
    finally:
        for t in [c.tarea, *c.eventos]:
            if t:
                t.cancel()
        if c.reanudar:
            c.reanudar.cancel()
        log.info("fin de la conversación con %s", ws.remote_address)


async def main() -> None:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(message)s", datefmt="%H:%M:%S")
    modelos = Modelos()
    async with httpx.AsyncClient() as http:
        # Calienta el LLM para que la primera respuesta no tarde de más.
        try:
            await http.post(f"{OLLAMA}/api/generate", json={"model": MODELO_LLM, "prompt": "hola",
                            "stream": False, "keep_alive": "30m", "options": {"num_predict": 1}}, timeout=120)
            log.info("LLM listo: %s", MODELO_LLM)
        except Exception as e:
            log.warning("no pude calentar el LLM (%s); ¿está corriendo Ollama?", e)
        async with websockets.serve(lambda ws: atender(ws, modelos, http), "0.0.0.0", PUERTO, max_size=2**22):
            log.info("escuchando en ws://0.0.0.0:%d", PUERTO)
            await asyncio.Future()


if __name__ == "__main__":
    asyncio.run(main())
