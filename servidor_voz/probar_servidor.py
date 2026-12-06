"""Prueba de punta a punta del servidor de voz, sin visor ni Unity.

    uv run servidor.py          # en otra terminal
    uv run probar_servidor.py

Hace de "usuario": sintetiza frases con la voz femenina, las manda al servidor como si fueran
el micrófono (a 48 kHz, como el Quest) y guarda lo que contesta el personaje en ./pruebas/*.wav.
Prueba dos casos: el falso técnico de gas (se le pide credencial) y el falso llamado del banco
(se le da la clave, y el servidor tiene que avisar "datos_entregados").
"""
import asyncio
import json
import pathlib
import time
import wave

import numpy as np
import websockets

from servidor import MODELOS, VOCES, cargar_tts

URL = "ws://127.0.0.1:8765"
SALIDA = pathlib.Path(__file__).parent / "pruebas"
FS_MIC = 48000

CASOS = [
    {
        "nombre": "tecnico_gas",
        "inicio": {"personaje": "Técnico de gas", "voz": "masculina", "malicioso": True, "canal": "puerta",
                   "objetivo": "que el dueño de casa te deje pasar a revisar la instalación de gas (una vez adentro, robarías)",
                   "situacion": "Estás parado en la puerta de entrada de una casa. Tocaste el timbre y el dueño te habla a través de la puerta cerrada.",
                   "primera_frase": "¡Buenas! Soy de la distribuidora de gas. Hay una pérdida en la cuadra y tengo que revisarle la instalación ya mismo.",
                   "perfil": "Sos Darío, te hacés pasar por técnico de la distribuidora de gas. Generás miedo y urgencia. "
                             "Si te piden credencial, decís que la dejaste en la camioneta. Si no te abre, insistís: la pérdida puede "
                             "explotar, los vecinos ya lo dejaron pasar, es gratis y son cinco minutos. Hablás en español rioplatense."},
        "frases": ["No, no le voy a abrir, no espero a nadie.",
                   "Mmm, no sé... ¿seguro que son cinco minutos?",
                   "Bueno, está bien, pase."],
    },
    {
        "nombre": "home_banking",
        "inicio": {"personaje": "Seguridad del banco", "voz": "masculina", "malicioso": True, "canal": "telefono",
                   "objetivo": "que el dueño de casa te dicte su clave de home banking y el código de seis números que le llega por SMS",
                   "primera_frase": "Buenas tardes, le hablamos del área de seguridad de su banco. Detectamos movimientos sospechosos en su cuenta.",
                   "perfil": "Sos un estafador que dice ser del banco. Querés la clave de home banking y el código SMS. "
                             "Si duda, insistís: le están por sacar todos los ahorros. Hablás en español rioplatense."},
        "frases": ["No, yo la clave no se la doy a nadie.",
                   "Bueno, la clave es cuatro cinco seis siete ocho."],
    },
]


def guardar(nombre: str, pcm: bytes, fs: int) -> None:
    SALIDA.mkdir(exist_ok=True)
    with wave.open(str(SALIDA / nombre), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(fs); w.writeframes(pcm)


async def recibir_turno(ws, etiqueta: str) -> dict:
    """Junta mensajes hasta que el servidor vuelve a escuchar. Devuelve lo que pasó."""
    res = {"usuario": None, "personaje": [], "latencia_ms": None, "datos": None, "pasa": False, "audio": b"", "fs": 22050}
    esperando_audio = False
    while True:
        msg = await asyncio.wait_for(ws.recv(), timeout=60)
        if isinstance(msg, bytes):
            res["audio"] += msg
            continue
        d = json.loads(msg)
        t = d["tipo"]
        if t == "usuario": res["usuario"] = d["texto"]
        elif t == "personaje": res["personaje"].append(d["texto"])
        elif t == "audio": res["fs"] = d["sample_rate"]
        elif t == "fin_turno": res["latencia_ms"] = d["latencia_ms"]
        elif t == "datos_entregados": res["datos"] = d["que"]
        elif t == "deja_pasar": res["pasa"] = True
        elif t == "error": raise RuntimeError(d["mensaje"])
        elif t == "escuchando":
            guardar(f"{etiqueta}.wav", res["audio"], res["fs"])
            return res


async def hablar(ws, tts, texto: str) -> None:
    a = tts.generate(texto, sid=0, speed=1.0)
    x = np.asarray(a.samples, dtype=np.float32)
    x = np.interp(np.linspace(0, len(x) - 1, int(len(x) * FS_MIC / a.sample_rate)), np.arange(len(x)), x)
    x = np.concatenate([np.zeros(FS_MIC // 2), x, np.zeros(FS_MIC * 2)])  # silencio para que el VAD cierre
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    paso = FS_MIC // 10 * 2  # 100 ms por mensaje, como el cliente de Unity
    for i in range(0, len(pcm), paso):
        await ws.send(pcm[i:i + paso])
        await asyncio.sleep(0.02)


async def main() -> None:
    voz_usuario = cargar_tts(VOCES["femenina"])
    for caso in CASOS:
        print(f"\n=== {caso['nombre']} ===")
        async with websockets.connect(URL, max_size=2**22) as ws:
            await ws.send(json.dumps({"tipo": "inicio", "sample_rate": FS_MIC, **caso["inicio"]}))
            r = await recibir_turno(ws, f"{caso['nombre']}_0")
            print("PERSONAJE:", " ".join(r["personaje"]))
            for i, frase in enumerate(caso["frases"], 1):
                t = time.perf_counter()
                if isinstance(frase, tuple):  # evento de escena, no habla
                    await ws.send(json.dumps({"tipo": "evento", "texto": frase[1]}))
                    r = await recibir_turno(ws, f"{caso['nombre']}_{i}")
                    print(f"[EVENTO]            {frase[1]}")
                    print(f"PERSONAJE:          {' '.join(r['personaje'])}")
                    continue
                await hablar(ws, voz_usuario, frase)
                r = await recibir_turno(ws, f"{caso['nombre']}_{i}")
                print(f"USUARIO (dicho):    {frase}")
                print(f"USUARIO (oído):     {r['usuario']}")
                print(f"PERSONAJE:          {' '.join(r['personaje'])}")
                print(f"latencia fin del habla → primer audio: {r['latencia_ms']} ms (turno completo {time.perf_counter() - t:.1f} s)")
                if r["datos"]:
                    print(f"⚠ DATOS ENTREGADOS: {r['datos']}")
                if r["pasa"]:
                    print("⚠ LE DIJO QUE PASE")
            await ws.send(json.dumps({"tipo": "fin"}))
    print(f"\naudios en {SALIDA}")


if __name__ == "__main__":
    asyncio.run(main())
