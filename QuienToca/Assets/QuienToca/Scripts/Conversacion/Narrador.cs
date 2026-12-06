using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Voz en off del tutorial: le pide al servidor de voz que diga un texto fijo (sin LLM) y lo
    /// reproduce en 2D. Si no hay servidor, no hace nada: el texto igual está en el panel.
    /// Usa la misma URL que <see cref="ConversacionVoz"/>.
    /// </summary>
    public class Narrador : MonoBehaviour
    {
        [SerializeField] ConversacionVoz conversacion;
        [SerializeField] AudioSource salida;
        [SerializeField] Voz voz = Voz.Femenina;
        [SerializeField] float segundosConexion = 2f;

        public bool Hablando => pidiendo || (salida != null && salida.isPlaying);

        ClientWebSocket ws;
        bool sinServidor, pidiendo;
        int pedido; // para descartar audio de un pedido viejo si se pidió otro
        readonly SemaphoreSlim enFila = new(1, 1); // el socket admite una sola lectura a la vez

        /// <summary>Dice el texto (corta lo que estuviera diciendo).</summary>
        public async void Decir(string texto)
        {
            salida.Stop();
            int miPedido = ++pedido;
            if (sinServidor || string.IsNullOrWhiteSpace(texto)) return;
            pidiendo = true;
            await enFila.WaitAsync();
            try
            {
                if (miPedido != pedido) return; // mientras esperaba, pidieron otra cosa
                if (!await Conectar()) return;
                var json = $"{{\"tipo\":\"narrar\",\"voz\":\"{(voz == Voz.Femenina ? "femenina" : "masculina")}\",\"texto\":{Json(Limpiar(texto))}}}";
                await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
                var clip = await RecibirAudio();
                if (clip != null && miPedido == pedido) { salida.clip = clip; salida.Play(); }
                // Una conexión por frase: entre paso y paso nadie lee el socket, no se contestan los ping
                // del servidor y éste cortaba la conexión al minuto (se perdía la narración siguiente).
                _ = ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None);
                ws = null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[QuienToca] Narrador sin servidor de voz: {e.Message}");
                ws = null;
            }
            finally
            {
                enFila.Release();
                if (miPedido == pedido) pidiendo = false;
            }
        }

        public void Callar() { pedido++; pidiendo = false; salida.Stop(); }

        async Task<bool> Conectar()
        {
            if (ws != null && ws.State == WebSocketState.Open) return true;
            ws = new ClientWebSocket();
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(segundosConexion));
            try { await ws.ConnectAsync(new Uri(conversacion.Url), limite.Token); return true; }
            catch
            {
                Debug.LogWarning($"[QuienToca] Narrador: no hay servidor de voz en {conversacion.Url}; el tutorial sigue solo con texto.");
                sinServidor = true; ws = null;
                return false;
            }
        }

        /// <summary>Lee mensajes hasta "fin_narracion" y arma el clip con el audio recibido.</summary>
        async Task<AudioClip> RecibirAudio()
        {
            var buf = new byte[1 << 16];
            var msg = new List<byte>();
            int fs = 22050;
            AudioClip clip = null;
            while (true)
            {
                msg.Clear();
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None);
                    if (r.MessageType == WebSocketMessageType.Close) return clip;
                    msg.AddRange(new ArraySegment<byte>(buf, 0, r.Count));
                } while (!r.EndOfMessage);

                if (r.MessageType == WebSocketMessageType.Binary)
                {
                    int n = msg.Count / 2;
                    var x = new float[n];
                    for (int i = 0; i < n; i++) x[i] = (short)(msg[2 * i] | (msg[2 * i + 1] << 8)) / 32768f;
                    clip = AudioClip.Create("narracion", n, 1, fs, false);
                    clip.SetData(x, 0);
                    continue;
                }
                var m = JsonUtility.FromJson<Mensaje>(Encoding.UTF8.GetString(msg.ToArray()));
                if (m.tipo == "audio") fs = m.sample_rate;
                else if (m.tipo == "fin_narracion") return clip;
                else if (m.tipo == "error") { Debug.LogWarning($"[QuienToca] Narrador: {m.mensaje}"); return clip; }
            }
        }

        // Saca etiquetas de TextMeshPro (<b>, <color=...>) y viñetas para que la voz no las lea.
        static string Limpiar(string t) => Regex.Replace(Regex.Replace(t, "<[^>]+>", ""), @"[•●]", "").Trim();

        static string Json(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
                sb.Append(c switch { '"' => "\\\"", '\\' => "\\\\", '\n' => " ", '\r' => " ", '\t' => " ", _ => c.ToString() });
            return sb.Append('"').ToString();
        }

        void OnDestroy()
        {
            if (ws != null && ws.State == WebSocketState.Open)
                _ = ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None);
        }

        [Serializable] class Mensaje { public string tipo, mensaje; public int sample_rate; }
    }
}
