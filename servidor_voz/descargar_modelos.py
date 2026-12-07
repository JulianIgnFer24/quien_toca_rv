"""Descarga los modelos de voz a ./modelos (unos 950 MB). El LLM lo baja Ollama aparte.

    uv run descargar_modelos.py

Todos vienen de las releases de sherpa-onnx (k2-fsa), ya convertidos a ONNX:
  - Silero VAD v5 ............................. detección de voz
  - NVIDIA Parakeet TDT 0.6B v3 (int8) ........ transcripción (multilingüe, incluye español)
  - Piper es_AR-daniela-high .................. voz femenina (acento rioplatense)
  - Piper es_MX-ald-medium .................... voz masculina
  - Piper es_ES-davefx, es_ES-miro, es_ES-sharvard, es_ES-carlfm ... más voces, una por personaje
"""
import pathlib
import tarfile
import urllib.request

BASE = "https://github.com/k2-fsa/sherpa-onnx/releases/download/"
MODELOS = pathlib.Path(__file__).parent / "modelos"

ARCHIVOS = [
    "asr-models/silero_vad_v5.onnx",
    "asr-models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2",
    "tts-models/vits-piper-es_AR-daniela-high.tar.bz2",
    "tts-models/vits-piper-es_MX-ald-medium.tar.bz2",
    # Más voces masculinas, para que cada personaje suene distinto:
    "tts-models/vits-piper-es_ES-davefx-medium.tar.bz2",
    "tts-models/vits-piper-es_ES-carlfm-x_low.tar.bz2",   # calidad baja a propósito: suena a teléfono
    "tts-models/vits-piper-es_ES-miro-high.tar.bz2",
    "tts-models/vits-piper-es_ES-sharvard-medium.tar.bz2",
]


def bajar(rel: str) -> None:
    nombre = rel.split("/")[-1]
    destino = MODELOS / nombre
    carpeta = MODELOS / nombre.removesuffix(".tar.bz2")
    if (carpeta.exists() and nombre.endswith(".tar.bz2")) or (destino.exists() and not nombre.endswith(".tar.bz2")):
        print(f"ya está: {nombre}")
        return
    print(f"bajando {nombre} ...", flush=True)
    urllib.request.urlretrieve(BASE + rel, destino)
    if nombre.endswith(".tar.bz2"):
        with tarfile.open(destino) as t:
            t.extractall(MODELOS, filter="data")  # filter="data": no deja escribir fuera de ./modelos
        destino.unlink()


if __name__ == "__main__":
    MODELOS.mkdir(exist_ok=True)
    for a in ARCHIVOS:
        bajar(a)
    print("listo")
