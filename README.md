# ¿Quién toca? — VR contra la ingeniería social

Simulador de realidad virtual para **Meta Quest** que entrena a adultos mayores a reconocer intentos de
ingeniería social. El jugador está en su casa: tocan el timbre y suena el teléfono, y tiene que decidir,
**hablando en voz alta**, a quién le abre, a quién deja pasar y a quién le da sus datos. Algunos
visitantes son legítimos (un cartero, la hija que llama) y otros son estafadores (falso técnico de gas,
falso empleado del banco, "cuento del tío", falso llamado por el home banking). Al final de cada
encuentro el juego explica las señales que había.

Trabajo Práctico Integrador — Realidad Virtual, Ingeniería en Mecatrónica, FI UNCuyo.
Anteproyecto: [`Anteproyecto_Quien_toca.pdf`](Anteproyecto_Quien_toca.pdf).

## Cómo está armado

```text
Meta Quest (Unity) ──micrófono──▶ PC: servidor de voz ──────────────────────────────┐
       ▲                          Silero VAD → Parakeet (STT) → Qwen3 4B → Piper (TTS)│
       └────────────────────── voz del personaje + eventos ◀───────────────────────────┘
```

| Carpeta | Qué es |
|---|---|
| [`QuienToca/`](QuienToca/) | Proyecto Unity 6 (URP + OpenXR + XR Interaction Toolkit). Ver su [README](QuienToca/README.md). |
| [`servidor_voz/`](servidor_voz/) | Pipeline de voz local en Python (sin nube). Ver su [README](servidor_voz/README.md). |

Todo corre local: el visor manda el audio del micrófono a la PC por la red y recibe la voz del personaje.

## Puesta en marcha

1. **Servidor de voz** (en la PC, con GPU NVIDIA y [Ollama](https://ollama.com)):

   ```bash
   cd servidor_voz
   uv sync
   uv run descargar_modelos.py
   ollama pull qwen3:4b-instruct-2507-q4_K_M
   uv run servidor.py
   ```

2. **Unity 6000.6.3f1** con Android Build Support. Abrir `QuienToca/` y la escena
   `Assets/QuienToca/Scenes/Casa.unity`.

3. **Assets que hay que bajar aparte** (no están en el repo):

   - **Furnished Cabin** (gratis, Unity Asset Store): la licencia del Asset Store no permite
     redistribuirlo. Agregarlo a la cuenta en
     <https://assetstore.unity.com/packages/3d/environments/urban/furnished-cabin-71426> e importarlo
     desde *Window → Package Manager → My Assets*, o con la [Unity CLI](https://docs.unity3d.com/hub/unity-cli):

     ```bash
     unity plugin install assetlibrary --accept-eula
     unity assetlibrary search --collection 01a0ee33-68ac-7c11-ac82-a09c8178d137 --limit 100 --fields detailsId,name
     unity assetlibrary import <detailsId> --project QuienToca     # uno por prefab
     ```

     Después: menú **Quien Toca → Configurar proyecto para Quest** (convierte sus materiales a URP) y
     **Quien Toca → Generar escena de la casa**.

   - **Animaciones de Rocketbox**: el repo trae solo las 9 que usa el juego. El resto está en
     <https://github.com/microsoft/Microsoft-Rocketbox> (MIT).

4. Para jugar en el visor: abrir el puerto 8765 en la PC (`sudo ufw allow 8765/tcp`) y poner su IP en
   `ConversacionVoz.urlServidor`. Sin visor (en el editor o con un build de escritorio) se juega con mouse y teclado y el micrófono
   de la PC.

## Licencias de terceros

- Avatares y animaciones: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) (MIT).
- Modelos de las manos: sample *Hand Visualizer* del paquete XR Hands de Unity (Unity Companion License).
- Casa y muebles: [Furnished Cabin](https://assetstore.unity.com/packages/3d/environments/urban/furnished-cabin-71426) (Unity Asset Store EULA, no incluido).
- Modelos de voz y lenguaje (se bajan aparte): Silero VAD (MIT), NVIDIA Parakeet TDT 0.6B v3 (CC-BY-4.0),
  Qwen3-4B-Instruct-2507 (Apache-2.0), voces de Piper (ver cada modelo).
