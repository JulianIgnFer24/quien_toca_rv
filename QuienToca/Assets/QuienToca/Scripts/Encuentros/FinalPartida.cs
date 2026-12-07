using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace QuienToca
{
    /// <summary>
    /// Cierre del juego. En vez de un cartel con la lista, una secuencia corta:
    ///  1. fundido "Cae la tarde…" y la casa queda con luz de atardecer;
    ///  2. el resumen aparece frente al usuario renglón por renglón (verde/rojo, con un "tic");
    ///  3. se cuentan los aciertos y se ganan de 0 a 3 estrellas, una por una;
    ///  4. un título según el resultado, confeti y fanfarria si fue bueno, y el narrador lo dice en voz alta;
    ///  5. botones para repasar los consejos o jugar de nuevo (vuelve la luz del día).
    /// </summary>
    public class FinalPartida : MonoBehaviour
    {
        [SerializeField] PanelMundo panel;
        [SerializeField] Narrador narrador;
        [SerializeField] FundidoHUD fundido;
        [SerializeField] ParticleSystem confeti;
        [Tooltip("Distancia del resumen al usuario (m).")]
        [SerializeField] float distancia = 1.5f;

        AudioSource sonido;
        AudioClip tic, estrella, fanfarria, cierreSuave, error;
        Canvas filaEstrellas;
        readonly List<Image> estrellas = new();

        // Luz del día, para volver a ella al jugar de nuevo.
        Light sol;
        Color solColor, ambCielo, ambEcuador, ambSuelo;
        float solIntensidad;
        Quaternion solRot;
        bool atardecer;

        static readonly Color Dorado = new(1f, 0.80f, 0.25f);
        static readonly Color Apagada = new(0.35f, 0.35f, 0.38f, 0.9f);

        const string Consejos =
            "• Si no esperabas a nadie, no abras: hablá con la puerta cerrada.\n\n" +
            "• Ninguna empresa ni banco te pide claves, códigos ni datos de tarjeta por teléfono o en la puerta.\n\n" +
            "• Si alguien dice ser de una empresa o un familiar en apuros, cortá y llamá vos al número de siempre.\n\n" +
            "• Desconfiá del apuro: \"es ya\", \"es urgente\" es la herramienta favorita del estafador.\n\n" +
            "• Ante la duda, consultá con alguien de confianza antes de hacer nada.";

        void Awake()
        {
            sonido = gameObject.AddComponent<AudioSource>();
            sonido.playOnAwake = false; sonido.spatialBlend = 0f;
            tic = SonidosProcedurales.Tic();
            estrella = SonidosProcedurales.Estrella();
            fanfarria = SonidosProcedurales.Fanfarria();
            cierreSuave = SonidosProcedurales.CierreSuave();
            error = SonidosProcedurales.Error();
        }

        public IEnumerator Mostrar(IReadOnlyList<RegistroDecision> registro, Action jugarDeNuevo)
        {
            var atendidos = registro.Where(r => !r.perdida).ToList();
            int perdidas = registro.Count(r => r.perdida);
            int ok = atendidos.Count(r => r.correcta);
            int total = atendidos.Count;
            float p = total == 0 ? 0 : (float)ok / total;
            int nEstrellas = total == 0 ? 0 : ok == total ? 3 : p >= 0.6f ? 2 : p >= 0.3f ? 1 : 0;
            string rango = nEstrellas switch
            {
                3 => "¡Nadie te engaña!",
                2 => "¡Muy bien! Casi perfecto",
                1 => "Vas aprendiendo",
                _ => "Hay que practicar un poco más",
            };

            // 1. Atardecer.
            if (fundido != null)
                yield return fundido.Transicion("Cae la tarde…\n\nTerminó el día.", () => { Atardecer(); UbicarFrente(); }, 2f);
            else { Atardecer(); UbicarFrente(); }

            // 2. Renglón por renglón.
            var sb = new StringBuilder();
            panel.Mostrar("Tu día", "");
            panel.Latir();
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < atendidos.Count; i++)
            {
                var r = atendidos[i];
                sb.AppendLine(r.correcta
                    ? $"<color=#7CD992><b>BIEN</b></color>   {r.caso.titulo}"
                    : $"<color=#F08080><b>MAL</b></color>    {r.caso.titulo}");
                panel.Mostrar("Tu día", sb.ToString().TrimEnd());
                sonido.pitch = r.correcta ? 1f + i * 0.06f : 0.8f;
                sonido.PlayOneShot(r.correcta ? tic : error, r.correcta ? 0.8f : 0.35f);
                Haptica.Pulso(r.correcta ? 0.15f : 0.4f, 0.05f);
                yield return new WaitForSeconds(0.55f);
            }
            sonido.pitch = 1f;
            if (perdidas > 0) sb.AppendLine($"<color=#9A9A9A>{perdidas} sin atender (no cuentan)</color>");

            // 3. Contador y estrellas.
            sb.AppendLine();
            string baseTxt = sb.ToString();
            for (int k = 0; k <= ok; k++)
            {
                panel.Mostrar("Tu día", baseTxt + $"<size=120%><b>Acertaste {k} de {total}</b></size>");
                if (k > 0) { sonido.pitch = 1f + k * 0.08f; sonido.PlayOneShot(tic, 0.6f); }
                yield return new WaitForSeconds(k == 0 ? 0.3f : 0.18f);
            }
            sonido.pitch = 1f;
            string cuerpo = baseTxt + $"<size=120%><b>Acertaste {ok} de {total}</b></size>";
            PrepararEstrellas();
            for (int i = 0; i < 3; i++)
            {
                bool ganada = i < nEstrellas;
                yield return Aparecer(estrellas[i], ganada);
                if (ganada) { sonido.pitch = 1f + i * 0.12f; sonido.PlayOneShot(estrella); Haptica.Pulso(0.3f, 0.08f); }
                yield return new WaitForSeconds(0.35f);
            }
            sonido.pitch = 1f;

            // 4. Veredicto.
            var tono = nEstrellas >= 2 ? PanelMundo.Tono.Bien : nEstrellas == 1 ? PanelMundo.Tono.Normal : PanelMundo.Tono.Mal;
            void Botones() => panel.Mostrar(tono, rango, cuerpo,
                ("Repasar consejos", VerConsejos),
                ("Jugar de nuevo", () => { Limpiar(); jugarDeNuevo?.Invoke(); }));
            void VerConsejos() => panel.Mostrar("Para recordar", Consejos, ("Volver", Botones));
            Botones();
            panel.Latir();
            if (nEstrellas >= 2)
            {
                sonido.PlayOneShot(fanfarria);
                if (confeti != null)
                {
                    confeti.transform.position = filaEstrellas.transform.position + Vector3.up * 0.1f;
                    confeti.Play();
                }
            }
            else sonido.PlayOneShot(cierreSuave);
            if (narrador != null)
                narrador.Decir($"{rango}. Acertaste {ok} de {total}. " +
                               (nEstrellas == 3 ? "Te diste cuenta de todas las estafas." :
                                "Repasá los consejos y volvé a intentarlo cuando quieras."));
        }

        void UbicarFrente()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var adelante = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            panel.transform.SetPositionAndRotation(cam.transform.position + adelante * distancia + Vector3.down * 0.1f,
                Quaternion.LookRotation(adelante));
        }

        // ───────────── Estrellas ─────────────

        void PrepararEstrellas()
        {
            if (filaEstrellas == null)
            {
                var go = new GameObject("Estrellas", typeof(RectTransform));
                filaEstrellas = go.AddComponent<Canvas>();
                filaEstrellas.renderMode = RenderMode.WorldSpace;
                filaEstrellas.sortingOrder = 10;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(420, 140);
                rt.localScale = Vector3.one * 0.001f;
                var sprite = SpriteEstrella();
                for (int i = 0; i < 3; i++)
                {
                    var e = new GameObject("Estrella" + i, typeof(RectTransform)).AddComponent<Image>();
                    e.transform.SetParent(rt, false);
                    var ert = (RectTransform)e.transform;
                    ert.sizeDelta = new Vector2(120, 120);
                    ert.anchoredPosition = new Vector2((i - 1) * 140, i == 1 ? 12 : 0); // la del medio, un poco más alta
                    e.sprite = sprite; e.preserveAspect = true; e.raycastTarget = false;
                    estrellas.Add(e);
                }
            }
            // Arriba del panel, mirando al usuario.
            var pt = panel.transform;
            filaEstrellas.transform.SetPositionAndRotation(pt.position + Vector3.up * (panel.AltoMundo * 0.5f + 0.1f), pt.rotation);
            filaEstrellas.gameObject.SetActive(true);
            foreach (var e in estrellas) e.transform.localScale = Vector3.zero;
        }

        IEnumerator Aparecer(Image e, bool ganada)
        {
            e.color = ganada ? Dorado : Apagada;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                // Sube de 0 a 1,3 y se asienta en 1: un "pop".
                float s = t < 0.6f ? Mathf.Lerp(0, 1.3f, t / 0.6f) : Mathf.Lerp(1.3f, 1f, (t - 0.6f) / 0.4f);
                e.transform.localScale = Vector3.one * s;
                e.transform.localRotation = Quaternion.Euler(0, 0, (1 - t) * (ganada ? 90 : 0));
                yield return null;
            }
            e.transform.localScale = Vector3.one;
            e.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Estrella de cinco puntas dibujada a mano (la fuente no trae el carácter ★).</summary>
        static Sprite SpriteEstrella()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // Distancia firmada aproximada a la estrella, con 2 px de suavizado en el borde.
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1 + 0.06f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Atan2(u, v);                       // 0 = arriba
                    float sector = Mathf.PI * 2 / 5;
                    float k = Mathf.Abs(Mathf.Repeat(a, sector) - sector / 2) / (sector / 2); // 1 en la punta, 0 en el valle
                    float radio = Mathf.Lerp(0.42f, 0.95f, k * k);
                    float alfa = Mathf.Clamp01((radio - r) * N / 4f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(alfa * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        // ───────────── Luz ─────────────

        void Atardecer()
        {
            if (atardecer) return;
            sol = RenderSettings.sun != null ? RenderSettings.sun
                : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            ambCielo = RenderSettings.ambientSkyColor; ambEcuador = RenderSettings.ambientEquatorColor; ambSuelo = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = ambCielo * new Color(1f, 0.62f, 0.45f) * 0.75f;
            RenderSettings.ambientEquatorColor = ambEcuador * new Color(1f, 0.6f, 0.42f) * 0.7f;
            RenderSettings.ambientGroundColor = ambSuelo * 0.6f;
            if (sol != null)
            {
                solColor = sol.color; solIntensidad = sol.intensity; solRot = sol.transform.rotation;
                sol.color = new Color(1f, 0.55f, 0.3f);
                sol.intensity = solIntensidad * 0.6f;
                sol.transform.rotation = Quaternion.Euler(8f, solRot.eulerAngles.y, 0); // sol bajo, de costado
            }
            atardecer = true;
        }

        void Limpiar()
        {
            if (filaEstrellas != null) filaEstrellas.gameObject.SetActive(false);
            if (confeti != null) confeti.Clear();
            if (narrador != null) narrador.Callar();
            if (!atardecer) return;
            RenderSettings.ambientSkyColor = ambCielo; RenderSettings.ambientEquatorColor = ambEcuador; RenderSettings.ambientGroundColor = ambSuelo;
            if (sol != null) { sol.color = solColor; sol.intensity = solIntensidad; sol.transform.rotation = solRot; }
            atardecer = false;
        }
    }
}
