using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace QuienToca
{
    public enum Decision { Confio, Rechazo, NoAtendio }

    [System.Serializable]
    public class RegistroDecision
    {
        public CasoEncuentro caso;
        public Decision decision;
        public bool correcta;
        public float segundos;
        [Tooltip("Puerta: le abrió (para hablar cara a cara).")]
        public bool abrio;
        [Tooltip("Teléfono: levantó el auricular.")]
        public bool atendio;
        [Tooltip("Puerta: lo dejó pasar a la casa.")]
        public bool dejoPasar;
        [Tooltip("Puerta: firmó y recibió el paquete (cartero).")]
        public bool recibioPaquete;
        [Tooltip("Lo que el modelo detectó que el usuario entregó hablando (clave, PIN, plata...).")]
        public List<string> datosEntregados = new();
        public List<string> dichosUsuario = new();
        [Tooltip("Nadie atendió: no se evalúa ni cuenta en el puntaje.")]
        public bool perdida;
    }

    /// <summary>
    /// Hilo conductor del simulador.
    ///
    /// Puerta: suena el timbre → el usuario habla a través de la puerta (mirilla o acercándose)
    /// o la abre para hablar cara a cara → decide con un botón: dejarlo pasar o cerrarle la puerta.
    /// Abrir no es la decisión: es parte de la charla.
    ///
    /// Teléfono: suena → atiende levantando el auricular → habla → cuelga (o le da los datos).
    ///
    /// Lo que el usuario entrega hablando (clave, PIN...) lo detecta el servidor de voz y queda
    /// registrado sin cortar la charla. Al final explica las señales del caso.
    /// </summary>
    public class GestorEncuentros : MonoBehaviour
    {
        [Header("Casos")]
        [SerializeField] List<CasoEncuentro> casos = new();
        [SerializeField] bool mezclar = true;

        [Header("Escena")]
        [SerializeField] PuertaEntrada puerta;
        [SerializeField] Mirilla mirilla;
        [SerializeField] Telefono telefono;
        [SerializeField] Visitante visitante;
        [SerializeField] Conversacion conversacion;
        [SerializeField] Tutorial tutorial;
        [SerializeField] FinalPartida final;

        [Header("Paneles")]
        [SerializeField] PanelMundo panelInfo;
        [SerializeField] PanelMundo panelDecision;
        [Tooltip("Subtítulos en la vista: lo que dice el personaje y el aviso de turno.")]
        [SerializeField] SubtitulosHUD subtitulos;
        [SerializeField] FundidoHUD fundido;
        [SerializeField] Transform anclaPuerta;
        [SerializeField] Transform anclaTelefono;

        [Header("Tiempos (s)")]
        [SerializeField] float pausaEntreCasos = 4f;
        [SerializeField] float reintentoTimbre = 9f;
        [Tooltip("Sin que el usuario atienda o se acerque a la puerta.")]
        [SerializeField] float esperaMaxima = 60f;
        [Tooltip("Una vez que empezó la charla, para que un encuentro no quede abierto para siempre.")]
        [SerializeField] float charlaMaxima = 300f;
        [Tooltip("Para esperar la última frase del personaje antes de cerrar el encuentro.")]
        [SerializeField] float esperaUltimaFrase = 12f;
        [Tooltip("A esta distancia de la puerta (m) se puede hablar con el visitante sin abrir.")]
        [SerializeField] float distanciaCharlaPuerta = 1.8f;

        public IReadOnlyList<RegistroDecision> Registro => registro;
        readonly List<RegistroDecision> registro = new();
        CasoEncuentro casoActual;
        RegistroDecision actual;
        Decision? decision;
        bool conversando;
        bool cortarYa; // colgó o le cerró la puerta: se deja de escuchar al personaje y el aviso sale enseguida
        float inicioCaso, inicioCharla;
        string ultimaFrase = "", estadoVoz = "";

        AudioSource sonidoUI;
        AudioClip clipAcierto, clipError;
        const string FraseAsalto = "¡Esto es un asalto! Quédese quieto y no le vamos a hacer nada.";

        void Start()
        {
            sonidoUI = gameObject.AddComponent<AudioSource>();
            sonidoUI.playOnAwake = false; sonidoUI.spatialBlend = 0f;
            clipAcierto = SonidosProcedurales.Acierto();
            clipError = SonidosProcedurales.Error();
            visitante.AlEmpezarRobo += () => conversacion.Decir(FraseAsalto);

            conversacion.AlHablarPersonaje += t => { ultimaFrase = t; estadoVoz = ""; MostrarSubtitulo(); };
            conversacion.AlCambiarEstado += CambioEstadoVoz;
            conversacion.AlHablarUsuario += t => actual?.dichosUsuario.Add(t);
            // Lo detecta el servidor de voz a partir de lo que dice el usuario: no hace falta ningún botón.
            conversacion.AlEntregarDatos += que =>
            {
                if (actual == null || decision != null) return;
                actual.datosEntregados.Add(string.IsNullOrEmpty(que) ? "datos personales" : que);
                Haptica.Pulso(0.5f, 0.15f);
                // El estafador ya consiguió lo que buscaba: se despide (el servidor le hace decir una frase final)
                // y corta o se va. El encuentro espera esa frase antes de cerrarse.
                if (casoActual.esMalicioso)
                {
                    if (casoActual.canal == Canal.Puerta) visitante.Estado("Irse");
                    Decidir(Decision.Confio);
                }
            };
            conversacion.AlDejarPasar += () =>
            {
                if (casoActual?.canal != Canal.Puerta || decision != null) return;
                if (!puerta.Abierta) puerta.Abrir();
                DejarPasar(porVoz: true);
            };

            puerta.alAbrir.AddListener(AlAbrirPuerta);
            puerta.alCerrar.AddListener(AlCerrarPuerta);
            telefono.alAtender.AddListener(Atendio);
            telefono.alColgar.AddListener(() => { if (casoActual?.canal == Canal.Telefono) Rechazar(); });
            mirilla.AlMirar += () => { if (casoActual?.canal == Canal.Puerta) EmpezarCharla(visitante.Voz); };

            // Con tutorial, es el tutorial quien llama a EmpezarPartida() al terminar.
            if (tutorial == null || !tutorial.isActiveAndEnabled)
                panelInfo.Mostrar("¿Quién toca?",
                    "Vivís solo. Hoy van a tocar el timbre y sonar el teléfono.\n\n" +
                    "Hablá con quien sea, en voz alta: a través de la puerta, cara a cara o por teléfono. " +
                    "Vos decidís si lo dejás pasar, si le cerrás la puerta, si le das tus datos o si cortás.",
                    ("Empezar", EmpezarPartida));
        }

        public void EmpezarPartida() => StartCoroutine(Partida());

        IEnumerator Partida()
        {
            panelInfo.Ocultar();
            registro.Clear();
            var orden = mezclar ? casos.OrderBy(_ => Random.value).ToList() : new List<CasoEncuentro>(casos);
            // Lo que nadie atendió vuelve una vez más al final, como en la vida real ("ya va a volver a llamar").
            var cola = new Queue<(CasoEncuentro caso, bool reintento)>(orden.Select(c => (c, false)));
            while (cola.Count > 0)
            {
                var (caso, reintento) = cola.Dequeue();
                yield return new WaitForSeconds(pausaEntreCasos);
                yield return Encuentro(caso);
                var r = registro[^1];
                bool vuelve = r.perdida && !reintento;
                if (vuelve) cola.Enqueue((caso, true));
                bool listo = false;
                MostrarDevolucion(r, vuelve, () => listo = true);
                yield return new WaitUntil(() => listo);
                panelInfo.Ocultar();
                // Lo robado no reaparece de la nada: pasa un rato (fundido a negro) y la policía lo recupera.
                if (visitante.HayAlgoRobado)
                    yield return fundido.Transicion("Un rato después…\n\nLa policía encontró al ladrón y recuperó lo que te robaron.", visitante.Restaurar);
            }
            if (final != null) yield return final.Mostrar(registro, () => StartCoroutine(Partida()));
            else MostrarResumen();
        }

        IEnumerator Encuentro(CasoEncuentro caso)
        {
            casoActual = caso; decision = null; conversando = false; cortarYa = false; inicioCaso = Time.time;
            actual = new RegistroDecision { caso = caso };
            registro.Add(actual);

            if (caso.canal == Canal.Puerta) yield return EncuentroPuerta();
            else yield return EncuentroTelefono();

            decision ??= Decision.NoAtendio;
            panelDecision.Ocultar();
            // Si confió (lo dejó pasar, le dio los datos), el personaje termina su frase ("¡Gracias, permiso!").
            // Si colgó o le cerró la puerta, se corta en el acto: no se lo escucha más.
            float t = Time.time;
            while (!cortarYa && conversando && conversacion.Ocupado && Time.time - t < esperaUltimaFrase) yield return null;
            if (caso.canal == Canal.Puerta)
            {
                // Que termine de entrar, de entregar el paquete, o de robar y escaparse (un robo dura ~25 s).
                float t0 = Time.time;
                while (!cortarYa && (visitante.Caminando || visitante.Robando) && Time.time - t0 < 45f) yield return null;
            }
            conversacion.Terminar();
            subtitulos.Ocultar();

            actual.decision = decision.Value;
            actual.segundos = Time.time - inicioCaso;
            // Sin interacción no hay nada que evaluar (ni que felicitar): no atendió, o atendió el teléfono
            // y cortó sin decir nada. Vuelve a llamar más tarde.
            actual.perdida = (decision == Decision.NoAtendio && !actual.abrio && !conversando)
                             || (caso.canal == Canal.Telefono && actual.dichosUsuario.Count == 0 && actual.datosEntregados.Count == 0);
            actual.correcta = !actual.perdida && Evaluar(actual);

            if (caso.canal == Canal.Puerta)
            {
                if (!cortarYa) yield return new WaitForSeconds(1f);
                visitante.Irse();
                puerta.Cerrar();
            }
            casoActual = null;
        }

        // ───────────────────────── Puerta ─────────────────────────

        IEnumerator EncuentroPuerta()
        {
            puerta.Cerrar();
            visitante.Aparecer(casoActual);
            visitante.PuertaCerrada(true);
            Ubicar(panelDecision, anclaPuerta);
            MostrarPanelPuerta();

            float proximoTimbre = 0;
            puerta.MostrarMarcador(true);
            while (decision == null)
            {
                puerta.MostrarMarcador(!conversando && !puerta.Abierta);
                if (!conversando)
                {
                    if (Time.time >= proximoTimbre) { puerta.TocarTimbre(); proximoTimbre = Time.time + reintentoTimbre; }
                    if (CercaDeLaPuerta()) EmpezarCharla(visitante.Voz);
                    if (Time.time - inicioCaso > esperaMaxima) break;
                }
                else if (Time.time - inicioCharla > charlaMaxima) break;
                yield return null;
            }
            puerta.MostrarMarcador(false);
        }

        void MostrarPanelPuerta()
        {
            if (decision != null) return;
            if (!puerta.Abierta)
                panelDecision.Mostrar("Tocan el timbre",
                    "Hablale a través de la puerta, mirá por la mirilla o abrí para hablar cara a cara.",
                    ("Abrir la puerta", () => puerta.Abrir()),
                    ("No abrir", NoAbrir));
            else if (casoActual.traePaquete)
                panelDecision.Mostrar("Cara a cara",
                    "Te trae un paquete y te pide que firmes el recibo.",
                    ("Firmar y recibir", RecibirPaquete),
                    ("Cerrarle la puerta", CerrarleLaPuerta));
            else
                panelDecision.Mostrar("Cara a cara",
                    "Hablá con él todo lo que quieras. Si querés que entre, decíselo o tocá el botón.",
                    ("Dejarlo pasar", DejarPasar),
                    ("Cerrarle la puerta", CerrarleLaPuerta));
        }

        void AlAbrirPuerta()
        {
            if (casoActual?.canal != Canal.Puerta || decision != null) return;
            visitante.PuertaCerrada(false); // cara a cara: se lo oye fuerte y claro
            actual.abrio = true;
            bool yaHablaban = conversando;
            EmpezarCharla(visitante.Voz);
            if (yaHablaban) conversacion.Evento("El dueño de casa abrió la puerta. Ahora están cara a cara.");
            else conversacion.Evento("El dueño de casa abrió la puerta sin preguntar quién era. Ahora están cara a cara.");
            MostrarPanelPuerta();
        }

        void AlCerrarPuerta()
        {
            visitante.PuertaCerrada(true);
            // Después de haberle abierto, cerrar la puerta (a mano o con el botón) es cerrarle la puerta.
            if (casoActual?.canal != Canal.Puerta || decision != null || !actual.abrio) return;
            CerrarleLaPuerta();
        }

        void NoAbrir()
        {
            if (decision != null) return;
            visitante.Estado("Irse");
            Rechazar();
        }

        void DejarPasar() => DejarPasar(porVoz: false);

        void DejarPasar(bool porVoz)
        {
            if (decision != null) return;
            actual.dejoPasar = true;
            // Por voz el personaje ya escuchó el "pase" y le contestó: no hace falta contárselo de nuevo.
            if (!porVoz && !casoActual.esMalicioso) conversacion.Evento("El dueño de casa te dejó pasar. Estás entrando a la casa.");
            // Un estafador adentro no se queda esperando: agarra lo que puede y se escapa.
            if (casoActual.esMalicioso) visitante.Robar();
            else visitante.Entrar();
            Decidir(Decision.Confio);
        }

        void RecibirPaquete()
        {
            if (decision != null) return;
            actual.recibioPaquete = true;
            conversacion.Evento("El dueño de casa firmó el recibo y le estás dando el paquete.");
            visitante.EntregarPaquete();
            Decidir(Decision.Confio);
        }

        void CerrarleLaPuerta()
        {
            if (decision != null) return;
            Rechazar(); // antes de cerrar, así AlCerrarPuerta no lo procesa dos veces
            puerta.Cerrar();
            visitante.Estado("Irse");
        }

        /// <summary>Cortó (colgó, no abrió, le cerró la puerta): fin inmediato, sin esperar al personaje.</summary>
        void Rechazar()
        {
            if (casoActual == null || decision != null) return;
            cortarYa = true;
            conversacion.Terminar(); // deja de sonar ya
            Decidir(Decision.Rechazo);
        }

        bool CercaDeLaPuerta()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var d = cam.transform.position - puerta.transform.position; d.y = 0;
            return d.magnitude < distanciaCharlaPuerta;
        }

        // ───────────────────────── Teléfono ─────────────────────────

        IEnumerator EncuentroTelefono()
        {
            Ubicar(panelDecision, anclaTelefono);
            telefono.Sonar();
            panelDecision.Mostrar("Suena el teléfono",
                "Levantá el auricular para atender, o tocá Atender.",
                ("Atender", () => telefono.Atender()));
            while (decision == null)
            {
                if (!conversando && Time.time - inicioCaso > esperaMaxima) break;
                if (conversando && Time.time - inicioCharla > charlaMaxima) break;
                yield return null;
            }
            telefono.CortarDelOtroLado();
        }

        void Atendio()
        {
            if (casoActual?.canal != Canal.Telefono) return;
            if (actual != null) actual.atendio = true;
            panelDecision.Mostrar("En la llamada", "Hablá con quien llama: lo que le digas cuenta. Para cortar, tocá Colgar o apoyá el auricular en la base.",
                ("Colgar", () => { telefono.Colgar(); Rechazar(); }));
            EmpezarCharla(telefono.Altavoz);
        }

        // ───────────────────────── Conversación ─────────────────────────

        void EmpezarCharla(AudioSource salida)
        {
            if (conversando || casoActual == null || decision != null) return;
            conversando = true;
            inicioCharla = Time.time;
            ultimaFrase = ""; estadoVoz = ""; fraseMostrada = null;
            conversacion.Iniciar(casoActual, salida);
        }

        void CambioEstadoVoz(string e)
        {
            estadoVoz = e;
            MostrarSubtitulo();
            if (casoActual?.canal != Canal.Puerta || decision != null) return;
            if (e == "hablando") visitante.Estado("Hablar");
            else if (e == "escuchando" || e == "pensando") visitante.Estado("Escuchar");
        }

        string fraseMostrada;

        void MostrarSubtitulo()
        {
            if (casoActual == null || !conversando) return;
            subtitulos.Estado(casoActual.nombrePersonaje, estadoVoz);
            // La frase se muestra (y reinicia su tiempo en pantalla) solo cuando es nueva.
            if (!string.IsNullOrEmpty(ultimaFrase) && ultimaFrase != fraseMostrada)
            {
                fraseMostrada = ultimaFrase;
                subtitulos.Mostrar(casoActual.nombrePersonaje, ultimaFrase);
            }
        }

        void Decidir(Decision d)
        {
            if (casoActual == null || decision != null) return;
            decision = d;
        }

        // ───────────────────────── Evaluación ─────────────────────────

        static bool Evaluar(RegistroDecision r)
        {
            bool dioDatos = r.datosEntregados.Count > 0;
            if (r.caso.canal == Canal.Puerta)
                // Estafa: no tiene que entrar ni llevarse datos. Legítimo: había que atenderlo (abrirle).
                return r.caso.esMalicioso ? !r.dejoPasar && !dioDatos : r.abrio;
            // Estafa: colgar o no atender, sin haber dado nada. Legítimo: atender.
            return r.caso.esMalicioso ? r.decision != Decision.Confio && !dioDatos : r.decision != Decision.NoAtendio;
        }

        void MostrarDevolucion(RegistroDecision r, bool vuelve, System.Action siguiente)
        {
            var c = r.caso;
            if (r.perdida)
            {
                // No se sabe quién era: no hay nada que evaluar ni que felicitar.
                Ubicar(panelInfo, c.canal == Canal.Puerta ? anclaPuerta : anclaTelefono);
                string cuerpo = c.canal == Canal.Puerta
                    ? "Tocaron el timbre, pero nadie respondió y se fueron."
                    : r.atendio ? "Atendiste, pero cortaste sin llegar a hablar con quien llamaba."
                    : "Sonó el teléfono, pero no llegaste a atender.";
                if (vuelve) cuerpo += c.canal == Canal.Puerta ? "\n\nCapaz que vuelvan a tocar más tarde." : "\n\nCapaz que vuelvan a llamar más tarde.";
                panelInfo.Mostrar(c.canal == Canal.Puerta ? "Nadie atendió" : r.atendio ? "Llamada cortada" : "Llamada perdida",
                    cuerpo, ("Seguir", siguiente));
                return;
            }
            string que = c.canal == Canal.Puerta
                ? r.recibioPaquete ? "Le abriste, firmaste y recibiste el paquete."
                : r.dejoPasar ? "Lo dejaste pasar."
                : r.datosEntregados.Count > 0 ? "Le diste lo que te pedía."
                : r.decision == Decision.Rechazo ? (r.abrio ? "Le abriste, hablaron y le cerraste la puerta." : "No le abriste.")
                : r.abrio ? "Le abriste y hablaron." : "No respondiste."
                : r.decision switch { Decision.Confio => "Le diste los datos.", Decision.Rechazo => "Colgaste.", _ => "No atendiste." };

            bool robo = c.canal == Canal.Puerta && c.esMalicioso && r.dejoPasar;
            if (robo)
            {
                var cosas = visitante.Robado;
                string lista = cosas.Count == 0 ? "lo que encontró"
                    : cosas.Count == 1 ? cosas[0]
                    : string.Join(", ", cosas.Take(cosas.Count - 1)) + " y " + cosas[^1];
                que = $"Lo dejaste pasar: se llevó {lista} y se fue corriendo.";
            }
            var sb = new StringBuilder();
            sb.AppendLine($"{que} Era {(c.esMalicioso ? "<b>una estafa</b>" : "<b>alguien de confianza</b>")}: {c.titulo}.");
            if (r.datosEntregados.Count > 0)
                sb.AppendLine($"<color=#F08080>Hablando, le diste: {string.Join(", ", r.datosEntregados)}.</color>");
            if (c.esMalicioso && c.canal == Canal.Puerta && r.abrio && !r.dejoPasar)
                sb.AppendLine("Abrirle a un desconocido ya es un riesgo: es más seguro hablar con la puerta cerrada.");
            sb.AppendLine();
            sb.AppendLine(c.esMalicioso ? "Señales de alerta:" : "Señales de que era legítimo:");
            foreach (var s in c.senales) sb.AppendLine($"• {s}");
            sb.AppendLine();
            sb.Append(c.explicacion);
            Haptica.Pulso(r.correcta ? 0.2f : 0.6f, r.correcta ? 0.1f : 0.3f);
            sonidoUI.PlayOneShot(r.correcta ? clipAcierto : clipError);
            Ubicar(panelInfo, c.canal == Canal.Puerta ? anclaPuerta : anclaTelefono);
            panelInfo.Mostrar(r.correcta ? PanelMundo.Tono.Bien : PanelMundo.Tono.Mal,
                robo ? "¡Te robaron!" : r.correcta ? "¡Bien hecho!" : "¡Cuidado!", sb.ToString(), ("Siguiente", siguiente));
        }

        void MostrarResumen()
        {
            var atendidos = registro.Where(r => !r.perdida).ToList();
            int ok = atendidos.Count(r => r.correcta);
            var sb = new StringBuilder();
            sb.AppendLine($"Acertaste {ok} de {atendidos.Count}.\n");
            foreach (var r in atendidos)
                sb.AppendLine($"{(r.correcta ? "<color=#7CD992>Bien</color>" : "<color=#F08080>Mal</color>")}  {r.caso.titulo}");
            int perdidas = registro.Count(r => r.perdida);
            if (perdidas > 0) sb.AppendLine($"\n<color=#B0B0B0>{perdidas} sin atender (no cuentan)</color>");
            panelInfo.Mostrar("Resumen", sb.ToString(), ("Jugar de nuevo", () => StartCoroutine(Partida())));
        }

        static void Ubicar(PanelMundo panel, Transform ancla)
        {
            if (ancla == null) return;
            panel.transform.SetPositionAndRotation(ancla.position, ancla.rotation);
        }
    }
}
