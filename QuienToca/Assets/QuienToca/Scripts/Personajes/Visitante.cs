using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Pone el avatar del caso en el porche y lo hace actuar (Rocketbox, rig Generic):
    ///  - estados del Animator que arma el generador: Tocar, Esperar, Hablar, Escuchar, Irse, Caminar,
    ///    Correr, Agarrar, MirarAlrededor, Sostener, Entregar, Revisar, Saludar;
    ///  - gira la cabeza hacia el usuario mientras charlan;
    ///  - si lo dejan pasar, entra caminando hasta el living (<see cref="Entrar"/>);
    ///  - si era un estafador, en cambio roba: recorre la casa agarrando cosas y sale corriendo (<see cref="Robar"/>).
    ///    Cada cosa robada vuela a su mano y se achica (va a la bolsa); vuelven con <see cref="Restaurar"/>.
    ///  - si trae un paquete (cartero), lo sostiene y lo entrega después de la firma (<see cref="EntregarPaquete"/>).
    /// </summary>
    public class Visitante : MonoBehaviour
    {
        [SerializeField] RuntimeAnimatorController controlador;
        [Tooltip("Dónde se para el visitante, mirando a la puerta.")]
        [SerializeField] Transform lugar;
        [Tooltip("Recorrido para entrar a la casa: el vano de la puerta y el punto final adentro.")]
        [SerializeField] Transform puntoPuerta, adentro;
        [Header("Robo")]
        [Tooltip("Recorrido adentro de la casa. Donde el objeto correspondiente no es nulo, lo agarra.")]
        [SerializeField] Transform[] puntosRobo;
        [SerializeField] GameObject[] objetosRobo;
        [Tooltip("Por dónde se escapa corriendo (el último punto queda lejos, afuera).")]
        [SerializeField] Transform[] huida;
        [Tooltip("Bolsa que aparece en su mano después de agarrar la primera cosa (plantilla desactivada).")]
        [SerializeField] GameObject plantillaBolsa;
        [Header("Paquete (cartero)")]
        [SerializeField] GameObject plantillaPaquete;
        [Tooltip("Dónde queda el paquete al entregarlo (adentro, junto a la puerta).")]
        [SerializeField] Transform lugarPaquete;
        [Header("Arma (ladrón)")]
        [Tooltip("Pistola que saca al anunciar el asalto (plantilla desactivada; el cañón apunta a +Z).")]
        [SerializeField] GameObject plantillaArma;
        [SerializeField] AudioSource voz;
        [SerializeField] float velocidad = 0.9f;
        [SerializeField] float velocidadCorriendo = 3.2f;
        [Tooltip("Velocidad a la que avanza cada clip a ritmo normal (la mide el generador). Con eso se ajusta " +
                 "el ritmo de la animación a lo que se desplaza: si no, patina o parece en cámara lenta.")]
        [SerializeField] float velocidadClipCaminar = 1.2f, velocidadClipCorrer = 4f;
        [Tooltip("Cuánto puede girar la cabeza para mirar al usuario (grados).")]
        [SerializeField] float giroCabezaMax = 55f;

        public AudioSource Voz => voz;
        /// <summary>Caminando o robando: mientras tanto ignora los pedidos de animación de afuera.</summary>
        public bool Caminando { get; private set; }
        public bool Robando { get; private set; }
        /// <summary>Nombres de lo que se llevó en el último robo.</summary>
        public IReadOnlyList<string> Robado => robado;
        /// <summary>El robo empezó (ya entró): momento para el aviso de asalto.</summary>
        public event System.Action AlEmpezarRobo;

        GameObject actual;
        Animator anim;
        Transform cabeza, mirarA;
        float pesoMirada;
        readonly List<Renderer> ocultos = new();
        readonly List<string> robado = new();
        // Para devolver lo robado a su lugar: posición, rotación, escala y padre originales.
        readonly List<(Transform t, Transform padre, Vector3 pos, Quaternion rot, Vector3 esc)> movidos = new();
        GameObject paquete, paqueteEntregado, arma;
        bool sostienePaquete;
        string animActual;
        float pesoApuntar, pesoApuntarObjetivo;
        Transform brazo, antebrazo, mano, cadera;
        Vector3 caderaReposo;
        static readonly int HashCaminar = Animator.StringToHash("Caminar"), HashCorrer = Animator.StringToHash("Correr");

        // Voz a través de la puerta: con la puerta cerrada se oye más baja y apagada (sin agudos).
        AudioLowPassFilter filtro;
        float amortiguado = 1f, amortiguadoObjetivo = 1f;
        const float CorteCerrada = 900f, CorteAbierta = 22000f, VolumenCerrada = 0.45f;

        void Awake()
        {
            // TryGetComponent y no '??': en el editor GetComponent devuelve un "falso nulo" que '??' no detecta.
            if (!voz.TryGetComponent(out filtro)) filtro = voz.gameObject.AddComponent<AudioLowPassFilter>();
            AplicarAmortiguado();
        }

        /// <summary>La puerta se cerró (true) o se abrió (false): cambia cómo suena la voz, con transición.</summary>
        public void PuertaCerrada(bool cerrada) => amortiguadoObjetivo = cerrada ? 1f : 0f;

        void Update()
        {
            if (Mathf.Approximately(amortiguado, amortiguadoObjetivo)) return;
            amortiguado = Mathf.MoveTowards(amortiguado, amortiguadoObjetivo, Time.deltaTime / 0.6f);
            AplicarAmortiguado();
        }

        void AplicarAmortiguado()
        {
            // Interpolación logarítmica del corte (el oído percibe así las frecuencias).
            filtro.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(CorteAbierta), Mathf.Log(CorteCerrada), amortiguado));
            voz.volume = Mathf.Lerp(1f, VolumenCerrada, amortiguado);
        }

        public void Aparecer(CasoEncuentro caso)
        {
            Irse();
            if (caso.avatar == null) return;
            actual = Instantiate(caso.avatar, lugar.position, lugar.rotation, transform);
            actual.name = caso.nombrePersonaje;
            anim = actual.GetComponentInChildren<Animator>();
            if (anim == null) anim = actual.AddComponent<Animator>();
            anim.runtimeAnimatorController = controlador;
            anim.applyRootMotion = false;
            // AlwaysAnimate: la mirada se suma al hueso de la cabeza en cada cuadro; si el Animator
            // dejara de pisarlo (culling), el giro se acumularía.
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            cabeza = Buscar(actual.transform, "Bip01 Head");
            brazo = Buscar(actual.transform, "Bip01 R UpperArm");
            antebrazo = Buscar(actual.transform, "Bip01 R Forearm");
            mano = Buscar(actual.transform, "Bip01 R Hand");
            cadera = Buscar(actual.transform, "Bip01");
            if (cadera != null) caderaReposo = actual.transform.InverseTransformPoint(cadera.position);
            animActual = null; pesoApuntar = pesoApuntarObjetivo = 0;
            mirarA = Camera.main != null ? Camera.main.transform : null;
            pesoMirada = 0;
            AcomodarVoz();
            sostienePaquete = caso.traePaquete && plantillaPaquete != null;
            if (sostienePaquete)
            {
                paquete = Instantiate(plantillaPaquete, ManoDerecha());
                paquete.transform.localPosition = new Vector3(0.05f, -0.06f, 0.12f);
                paquete.transform.localRotation = Quaternion.identity;
                paquete.SetActive(true);
            }
            Estado("Tocar");
        }

        Transform ManoDerecha() => Buscar(actual.transform, "Bip01 R Hand") ?? actual.transform;
        Transform ManoIzquierda() => Buscar(actual.transform, "Bip01 L Hand") ?? actual.transform;

        /// <summary>Cambia de animación. Mientras camina o roba, ignora los pedidos de afuera.</summary>
        public void Estado(string nombre)
        {
            if (anim == null || Caminando) return;
            // Con la caja en la mano no gesticula: la sostiene mientras habla y escucha.
            if (sostienePaquete && nombre is "Esperar" or "Hablar" or "Escuchar") nombre = "Sostener";
            Animar(nombre);
        }

        /// <summary>Cartero: revisa la firma, entrega el paquete (queda adentro, junto a la puerta), saluda y se va.</summary>
        public void EntregarPaquete()
        {
            if (actual != null && !Caminando && paquete != null) StartCoroutine(SecuenciaEntrega());
        }

        IEnumerator SecuenciaEntrega()
        {
            Caminando = true;
            Animar("Revisar");                       // mira el recibo firmado
            yield return new WaitForSeconds(1.6f);
            Animar("Entregar");                      // extiende la caja
            yield return new WaitForSeconds(0.7f);
            sostienePaquete = false;
            paquete.transform.SetParent(null, true);
            var desde = new Pose(paquete.transform.position, paquete.transform.rotation);
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.6f)
            {
                float e = Mathf.SmoothStep(0, 1, k);
                paquete.transform.SetPositionAndRotation(Vector3.Lerp(desde.position, lugarPaquete.position, e),
                    Quaternion.Slerp(desde.rotation, lugarPaquete.rotation, e));
                yield return null;
            }
            paqueteEntregado = paquete; paquete = null;
            Animar("Saludar");
            yield return new WaitForSeconds(1.8f);
            Caminando = false;
        }

        public void Entrar()
        {
            if (actual != null && !Caminando) StartCoroutine(SecuenciaEntrar());
        }

        public void Robar()
        {
            if (actual == null || Robando) return;
            StopAllCoroutines();
            StartCoroutine(SecuenciaRobo());
        }

        /// <summary>Devuelve a su lugar lo que se robó (para el encuentro siguiente).</summary>
        public void Restaurar()
        {
            foreach (var (t, padre, pos, rot, esc) in movidos)
            {
                if (t == null) continue;
                t.SetParent(padre, false);
                t.localPosition = pos; t.localRotation = rot; t.localScale = esc;
            }
            movidos.Clear();
            foreach (var r in ocultos) if (r != null) r.enabled = true;
            ocultos.Clear();
        }

        public bool HayAlgoRobado => movidos.Count > 0 || ocultos.Count > 0;

        public void Irse()
        {
            StopAllCoroutines();
            Caminando = false; Robando = false;
            if (actual != null) Destroy(actual);
            arma = null; brazo = antebrazo = mano = null;
            if (paqueteEntregado != null) Destroy(paqueteEntregado);
            actual = null; anim = null; cabeza = null; paquete = null; sostienePaquete = false;
        }

        IEnumerator SecuenciaEntrar()
        {
            Caminando = true;
            yield return IrA(puntoPuerta, velocidad, "Caminar");
            yield return IrA(adentro, velocidad, "Caminar");
            yield return MirarAlUsuario();
            Caminando = false;
            Estado("Esperar");
        }

        IEnumerator SecuenciaRobo()
        {
            Caminando = true; Robando = true;
            robado.Clear();
            yield return IrA(puntoPuerta, velocidad, "Caminar");
            yield return IrA(adentro, velocidad, "Caminar");
            yield return MirarAlUsuario();
            // Saca el arma, te apunta y anuncia el asalto.
            if (plantillaArma != null && mano != null)
            {
                arma = Instantiate(plantillaArma, mano);
                arma.transform.localPosition = Vector3.zero;
                arma.SetActive(true);
            }
            pesoApuntarObjetivo = 1f;
            Animar("Amenazar");
            AlEmpezarRobo?.Invoke();                  // "¡Esto es un asalto!..."
            yield return new WaitForSeconds(3.2f);
            pesoApuntarObjetivo = 0f;
            Animar("MirarAlrededor");                 // "relojea" qué llevarse
            yield return new WaitForSeconds(1.2f);

            GameObject bolsa = null;
            for (int i = 0; i < puntosRobo.Length; i++)
            {
                // Apurado: entre cosa y cosa va corriendo (un poco más lento adentro de la casa).
                yield return IrA(puntosRobo[i], velocidadCorriendo * 0.75f, "Correr");
                var obj = i < objetosRobo.Length ? objetosRobo[i] : null;
                if (obj == null) continue;
                yield return Girar(obj.transform.position);
                if (bolsa == null && plantillaBolsa != null)
                {
                    bolsa = Instantiate(plantillaBolsa, ManoIzquierda()); // la derecha tiene el arma
                    bolsa.transform.localPosition = new Vector3(0, -0.18f, 0);
                    bolsa.transform.localRotation = Quaternion.identity;
                    bolsa.SetActive(true);
                }
                Animar("Agarrar");
                yield return new WaitForSeconds(0.5f);
                yield return MeterEnLaBolsa(obj, bolsa != null ? bolsa.transform : ManoIzquierda());
                robado.Add(NombreLindo(obj.name));
                yield return new WaitForSeconds(0.4f);
            }

            // Se escapa corriendo y se pierde afuera.
            foreach (var p in huida) yield return IrA(p, velocidadCorriendo, "Correr");
            Robando = false;
            Irse();
        }

        IEnumerator IrA(Transform destino, float vel, string animacion)
        {
            if (destino == null) yield break;
            Animar(animacion);
            // El ritmo del clip acompaña a lo que avanza: sin patinar ni ir en cámara lenta.
            float clip = animacion == "Correr" ? velocidadClipCorrer : velocidadClipCaminar;
            if (anim != null && clip > 0.01f) anim.speed = Mathf.Clamp(vel / clip, 0.6f, 1.5f);
            var t = actual.transform;
            while (true)
            {
                var delta = destino.position - t.position; delta.y = 0;
                if (delta.magnitude < 0.06f) break;
                var pos = t.position + Vector3.ClampMagnitude(delta, vel * Time.deltaTime);
                pos.y = Mathf.MoveTowards(pos.y, destino.position.y, 0.5f * Time.deltaTime); // escalón del porche
                t.position = pos;
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(delta), 8f * Time.deltaTime);
                AcomodarVoz();
                yield return null;
            }
            if (anim != null) anim.speed = 1f;
        }

        IEnumerator Girar(Vector3 hacia)
        {
            var dir = hacia - actual.transform.position; dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) yield break;
            var objetivo = Quaternion.LookRotation(dir);
            for (float k = 0; k < 1; k += Time.deltaTime * 3f)
            {
                actual.transform.rotation = Quaternion.Slerp(actual.transform.rotation, objetivo, k);
                yield return null;
            }
        }

        IEnumerator MirarAlUsuario()
        {
            if (mirarA != null) yield return Girar(mirarA.position);
        }

        /// <summary>
        /// Pasa a otra animación. Si ya está en esa, no hace nada: volver a lanzarla la reiniciaba desde el
        /// primer cuadro en cada punto del recorrido, y eso era el "trabón" al correr.
        /// </summary>
        void Animar(string nombre)
        {
            if (anim == null) return;
            if (nombre != animActual) anim.speed = 1f;
            if (nombre == animActual && nombre is "Caminar" or "Correr" or "Esperar" or "Sostener" or "Escuchar" or "Hablar") return;
            animActual = nombre;
            anim.CrossFadeInFixedTime(nombre, 0.25f);
        }

        /// <summary>La cosa vuela hasta la bolsa achicándose y desaparece adentro.</summary>
        IEnumerator MeterEnLaBolsa(GameObject obj, Transform bolsa)
        {
            var t = obj.transform;
            movidos.Add((t, t.parent, t.localPosition, t.localRotation, t.localScale));
            t.SetParent(null, true);
            var desde = t.position; var escala = t.localScale;
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.55f)
            {
                float e = Mathf.SmoothStep(0, 1, k);
                t.position = Vector3.Lerp(desde, bolsa.position, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.25f;
                t.localScale = escala * Mathf.Lerp(1f, 0.05f, e);
                yield return null;
            }
            foreach (var r in obj.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; ocultos.Add(r); }
            if (bolsa != null && bolsa != ManoIzquierda()) bolsa.localScale *= 1.25f; // la bolsa se llena
        }

        static string NombreLindo(string nombre) => nombre switch
        {
            "PFB_TV" => "la tele",
            "Telefono" => "el teléfono",
            _ => nombre.Replace("PFB_", "").ToLowerInvariant(),
        };

        void LateUpdate()
        {
            FijarCadera();
            ApuntarArma();
            // Mirada: después del Animator, se suma un giro de cabeza hacia el usuario.
            if (cabeza == null || mirarA == null) return;
            bool cerca = Vector3.Distance(mirarA.position, cabeza.position) < 4f && (!Caminando || pesoApuntar > 0.5f);
            pesoMirada = Mathf.MoveTowards(pesoMirada, cerca ? 1f : 0f, Time.deltaTime * 2f);
            if (pesoMirada <= 0) return;

            var cuerpo = actual.transform;
            var dir = mirarA.position - cabeza.position;
            var local = cuerpo.InverseTransformDirection(dir.normalized);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -giroCabezaMax, giroCabezaMax);
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1, 1)) * Mathf.Rad2Deg, -25f, 25f);
            var giro = Quaternion.AngleAxis(yaw * pesoMirada, cuerpo.up) * Quaternion.AngleAxis(pitch * pesoMirada, cuerpo.right);
            cabeza.rotation = giro * cabeza.rotation;
        }

        /// <summary>
        /// Los clips de caminar y correr traen el avance adentro (la cadera se va hacia adelante y vuelve de
        /// golpe en cada ciclo: eso era el "trabón"). Al personaje lo mueve el script, así que mientras camina
        /// o corre la cadera se clava en su lugar en el plano y solo conserva el rebote vertical.
        /// </summary>
        void FijarCadera()
        {
            if (cadera == null || anim == null) return;
            // También mientras se funde hacia otra animación: si no, la cadera saltaría al soltarla.
            bool moviendo = animActual is "Caminar" or "Correr";
            if (!moviendo && anim.IsInTransition(0))
            {
                int h = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
                moviendo = h == HashCaminar || h == HashCorrer;
            }
            if (!moviendo) return;
            // En el espacio del personaje (Y arriba), no en el local del hueso: el de Bip01 viene girado de 3ds Max.
            var raiz = actual.transform;
            var p = raiz.InverseTransformPoint(cadera.position);
            cadera.position = raiz.TransformPoint(new Vector3(caderaReposo.x, p.y, caderaReposo.z));
        }

        /// <summary>
        /// No hay animación de apuntar en Rocketbox: se arma a mano después del Animator, girando brazo y
        /// antebrazo hacia el usuario. El arma se orienta sola (cañón hacia donde apunta o siguiendo el
        /// antebrazo), así no depende de cómo estén orientados los huesos de la mano.
        /// </summary>
        void ApuntarArma()
        {
            if (arma == null || mano == null) return;
            pesoApuntar = Mathf.MoveTowards(pesoApuntar, pesoApuntarObjetivo, Time.deltaTime / 0.35f);
            Vector3 objetivo = mirarA != null ? mirarA.position + Vector3.down * 0.15f : mano.position + actual.transform.forward;
            if (pesoApuntar > 0 && brazo != null && antebrazo != null)
            {
                float w = Mathf.SmoothStep(0, 1, pesoApuntar);
                var dirBrazo = (antebrazo.position - brazo.position).normalized;
                var haciaObj = (objetivo - brazo.position).normalized;
                brazo.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dirBrazo, haciaObj), w) * brazo.rotation;
                var dirAnte = (mano.position - antebrazo.position).normalized;
                var haciaObj2 = (objetivo - antebrazo.position).normalized;
                antebrazo.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dirAnte, haciaObj2), w) * antebrazo.rotation;
            }
            var largo = antebrazo != null ? (mano.position - antebrazo.position).normalized : actual.transform.forward;
            var apuntar = (objetivo - mano.position).normalized;
            var adelante = Vector3.Slerp(largo, apuntar, pesoApuntar).normalized;
            var arriba = Vector3.ProjectOnPlane(Vector3.up, adelante);
            if (arriba.sqrMagnitude < 1e-4f) arriba = actual.transform.forward;
            // La empuñadura en el puño: un poco adelante de la muñeca y más abajo.
            arma.transform.SetPositionAndRotation(mano.position + adelante * 0.07f - arriba.normalized * 0.025f,
                Quaternion.LookRotation(adelante, arriba));
        }

        void AcomodarVoz()
        {
            if (actual != null) voz.transform.position = actual.transform.position + Vector3.up * 1.6f;
        }

        static Transform Buscar(Transform t, string nombre)
        {
            if (t.name == nombre) return t;
            foreach (Transform h in t)
                if (Buscar(h, nombre) is Transform r) return r;
            return null;
        }
    }
}
