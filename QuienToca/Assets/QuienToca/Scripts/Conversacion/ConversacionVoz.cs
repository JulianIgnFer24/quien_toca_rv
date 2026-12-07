using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Cliente del servidor de voz (servidor_voz/servidor.py en la PC).
    /// Manda el micrófono del visor por WebSocket y reproduce la voz del personaje en la fuente
    /// de audio del caso (el visitante en el porche o el auricular del teléfono).
    /// Es half-duplex: mientras el personaje habla no se manda el micrófono, para que el parlante
    /// del visor no se cuele como si fuera el usuario.
    /// Si el servidor no responde, cae a mostrar la primera frase como subtítulo.
    /// </summary>
    public class ConversacionVoz : Conversacion
    {
        [Tooltip("Servidor de voz cuando corre en el visor. Poner la IP de la PC en la red local.")]
        [SerializeField] string urlServidor = "ws://192.168.100.2:8765";
        [Tooltip("Servidor de voz cuando se prueba en el editor de Unity.")]
        [SerializeField] string urlEditor = "ws://127.0.0.1:8765";
        [SerializeField] float segundosConexion = 3f;

        public string Url => PlayerPrefs.GetString("QuienToca.Servidor", Application.isEditor ? urlEditor : urlServidor);

        const int MsPorEnvio = 100;

        ClientWebSocket ws;
        CancellationTokenSource cts;
        readonly SemaphoreSlim enviando = new(1, 1);
        AudioSource salida;
        CasoEncuentro caso;

        string mic;
        AudioClip micClip;
        int fsMic, micPos;
        float[] bufMic;

        readonly Queue<AudioClip> cola = new();
        string estado = "inactivo";
        int audioPendiente = -1, fsPendiente;
        bool avisarFinReproduccion;
        bool iniciada;
        readonly List<string> eventosPendientes = new();

        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
        }

        public override async void Iniciar(CasoEncuentro c, AudioSource s)
        {
            Terminar();
            caso = c; salida = s;
            var miCts = cts = new CancellationTokenSource();
            var token = miCts.Token;
            ws = new ClientWebSocket();
            try
            {
                using var limite = CancellationTokenSource.CreateLinkedTokenSource(token);
                limite.CancelAfter(TimeSpan.FromSeconds(segundosConexion));
                await ws.ConnectAsync(new Uri(Url), limite.Token);
            }
            catch (Exception e)
            {
                if (miCts.IsCancellationRequested) return; // el encuentro terminó mientras conectaba
                ws = null; cts = null; eventosPendientes.Clear();
                Debug.LogWarning($"[QuienToca] Sin servidor de voz en {Url} ({e.Message}). Sigo con subtítulos.");
                Estado("sin servidor");
                Personaje(caso.primeraFrase);
                return;
            }
            if (miCts.IsCancellationRequested) return;

            if (!EmpezarMicrofono()) Estado("sin micrófono");
            var inicio = new Inicio
            {
                tipo = "inicio", personaje = caso.nombrePersonaje, perfil = caso.perfil,
                primera_frase = caso.primeraFrase,
                voz = !string.IsNullOrEmpty(caso.vozPiper) ? caso.vozPiper : caso.voz == Voz.Femenina ? "femenina" : "masculina",
                malicioso = caso.esMalicioso, sample_rate = fsMic > 0 ? fsMic : 16000,
                objetivo = caso.objetivo,
                canal = caso.canal == Canal.Puerta ? "puerta" : "telefono",
                situacion = caso.canal == Canal.Puerta
                    ? "Estás parado en la puerta de entrada de una casa. Tocaste el timbre y el dueño te habla a través de la puerta cerrada."
                    : "Estás hablando por teléfono con el dueño de casa.",
            };
            await EnviarTexto(JsonUtility.ToJson(inicio));
            iniciada = true;
            var pendientes = eventosPendientes.ToArray(); // copia: Terminar() puede vaciar la lista mientras se espera
            eventosPendientes.Clear();
            foreach (var e in pendientes) await EnviarTexto(e);
            _ = Recibir(token);
        }

        public override void Evento(string descripcion)
        {
            if (cts == null) return; // sin conversación (o sin servidor: modo subtítulos)
            estado = "pensando";     // no mandar micrófono hasta que el personaje reaccione
            var json = JsonUtility.ToJson(new EventoEscena { tipo = "evento", texto = descripcion });
            if (iniciada) _ = EnviarTexto(json);
            else eventosPendientes.Add(json); // todavía conectando: se manda después del "inicio"
        }

        public override void Decir(string texto)
        {
            if (cts == null) { Personaje(texto); return; } // sin servidor: al menos el subtítulo
            estado = "hablando";
            var json = JsonUtility.ToJson(new EventoEscena { tipo = "decir", texto = texto });
            if (iniciada) _ = EnviarTexto(json);
            else eventosPendientes.Add(json);
        }

        public override bool Ocupado =>
            ws != null && (estado == "pensando" || estado == "hablando" || cola.Count > 0 || (salida != null && salida.isPlaying));

        public override void Terminar()
        {
            if (cts != null)
            {
                cts.Cancel();
                if (ws != null && ws.State == WebSocketState.Open)
                    _ = ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None);
            }
            ws = null; cts = null;
            if (mic != null) { Microphone.End(mic == "" ? null : mic); mic = null; }
            cola.Clear();
            if (salida != null) salida.Stop();
            estado = "inactivo"; audioPendiente = -1; avisarFinReproduccion = false;
            iniciada = false; eventosPendientes.Clear();
        }

        void OnDestroy() => Terminar();

        // ───────────── micrófono ─────────────

        bool EmpezarMicrofono()
        {
            if (Microphone.devices.Length == 0) return false;
            mic = Microphone.devices[0];
            Microphone.GetDeviceCaps(mic, out int min, out int max);
            fsMic = max == 0 ? 16000 : Mathf.Clamp(16000, min, max);
            micClip = Microphone.Start(mic, true, 2, fsMic);
            micPos = 0;
            bufMic = new float[fsMic * MsPorEnvio / 1000];
            return micClip != null;
        }

        void Update()
        {
            if (ws == null) return;
            Reproducir();
            if (micClip == null) return;

            int pos = Microphone.GetPosition(mic);
            int disponibles = (pos - micPos + micClip.samples) % micClip.samples;
            while (disponibles >= bufMic.Length)
            {
                micClip.GetData(bufMic, micPos); // el clip es circular: GetData da la vuelta solo
                micPos = (micPos + bufMic.Length) % micClip.samples;
                disponibles -= bufMic.Length;
                // Half-duplex: solo se manda cuando el servidor escucha y no suena el personaje.
                if (estado == "escuchando" && !salida.isPlaying && cola.Count == 0)
                    _ = EnviarAudio(bufMic);
            }
        }

        // ───────────── reproducción ─────────────

        void Reproducir()
        {
            if (salida.isPlaying) return;
            if (cola.Count > 0)
            {
                salida.clip = cola.Dequeue();
                salida.Play();
                return;
            }
            if (avisarFinReproduccion)
            {
                avisarFinReproduccion = false;
                _ = EnviarTexto("{\"tipo\":\"reproduccion_terminada\"}");
            }
        }

        // ───────────── red ─────────────

        async Task Recibir(CancellationToken token)
        {
            var buf = new byte[1 << 16];
            var msg = new List<byte>(1 << 16);
            try
            {
                while (!token.IsCancellationRequested && ws != null && ws.State == WebSocketState.Open)
                {
                    msg.Clear();
                    WebSocketReceiveResult r;
                    do
                    {
                        r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), token);
                        if (r.MessageType == WebSocketMessageType.Close) return;
                        msg.AddRange(new ArraySegment<byte>(buf, 0, r.Count));
                    } while (!r.EndOfMessage);

                    if (r.MessageType == WebSocketMessageType.Binary) Audio(msg.ToArray());
                    else Mensaje(Encoding.UTF8.GetString(msg.ToArray()));
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (!token.IsCancellationRequested) Debug.LogWarning($"[QuienToca] Se cortó el servidor de voz: {e.Message}");
            }
        }

        void Mensaje(string json)
        {
            var m = JsonUtility.FromJson<MensajeServidor>(json);
            switch (m.tipo)
            {
                case "escuchando": case "pensando":
                    estado = m.tipo; Estado(m.tipo); break;
                case "usuario": Usuario(m.texto); break;
                case "personaje": estado = "hablando"; Estado("hablando"); Personaje(m.texto); break;
                case "audio": audioPendiente = m.muestras; fsPendiente = m.sample_rate; break;
                case "fin_turno": Debug.Log($"[QuienToca] Latencia de respuesta: {m.latencia_ms} ms"); break;
                case "datos_entregados": EntregoDatos(m.que); break;
                case "deja_pasar": DejaPasar(); break;
                case "error": Debug.LogWarning($"[QuienToca] Servidor de voz: {m.mensaje}"); break;
            }
        }

        void Audio(byte[] pcm)
        {
            int n = audioPendiente > 0 ? Mathf.Min(audioPendiente, pcm.Length / 2) : pcm.Length / 2;
            var x = new float[n];
            for (int i = 0; i < n; i++) x[i] = (short)(pcm[2 * i] | (pcm[2 * i + 1] << 8)) / 32768f;
            var clip = AudioClip.Create("voz", n, 1, fsPendiente > 0 ? fsPendiente : 22050, false);
            clip.SetData(x, 0);
            cola.Enqueue(clip);
            audioPendiente = -1;
            avisarFinReproduccion = true;
        }

        async Task EnviarAudio(float[] x)
        {
            var b = new byte[x.Length * 2];
            for (int i = 0; i < x.Length; i++)
            {
                short s = (short)Mathf.Clamp(x[i] * 32767f, short.MinValue, short.MaxValue);
                b[2 * i] = (byte)s; b[2 * i + 1] = (byte)(s >> 8);
            }
            await Enviar(b, WebSocketMessageType.Binary);
        }

        Task EnviarTexto(string s) => Enviar(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text);

        async Task Enviar(byte[] datos, WebSocketMessageType tipo)
        {
            var socket = ws; var token = cts?.Token ?? CancellationToken.None;
            if (socket == null || socket.State != WebSocketState.Open) return;
            await enviando.WaitAsync();
            try { await socket.SendAsync(new ArraySegment<byte>(datos), tipo, true, token); }
            catch (Exception e) { if (!token.IsCancellationRequested) Debug.LogWarning($"[QuienToca] No pude enviar: {e.Message}"); }
            finally { enviando.Release(); }
        }

        [Serializable]
        class EventoEscena
        {
            public string tipo, texto;
        }

        [Serializable]
        class Inicio
        {
            public string tipo, personaje, perfil, primera_frase, voz, situacion, objetivo, canal;
            public bool malicioso;
            public int sample_rate;
        }

        [Serializable]
        class MensajeServidor
        {
            public string tipo, texto, que, mensaje;
            public int sample_rate, muestras, latencia_ms;
        }
    }
}
