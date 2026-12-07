using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Pone el avatar del caso en el porche y lo hace actuar (Rocketbox, rig Generic):
    ///  - estados del Animator que arma el generador: Tocar, Esperar, Hablar, Escuchar, Irse, Caminar,
    ///    Correr, Agarrar, MirarAlrededor;
    ///  - gira la cabeza hacia el usuario mientras charlan;
    ///  - si lo dejan pasar, entra caminando hasta el living (<see cref="Entrar"/>);
    ///  - si era un estafador, en cambio roba: recorre la casa agarrando cosas y sale corriendo (<see cref="Robar"/>).
    ///    Las cosas robadas se esconden y vuelven con <see cref="Restaurar"/>.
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
        [SerializeField] AudioSource voz;
        [SerializeField] float velocidad = 0.9f;
        [SerializeField] float velocidadCorriendo = 3.2f;
        [Tooltip("Cuánto puede girar la cabeza para mirar al usuario (grados).")]
        [SerializeField] float giroCabezaMax = 55f;

        public AudioSource Voz => voz;
        /// <summary>Caminando o robando: mientras tanto ignora los pedidos de animación de afuera.</summary>
        public bool Caminando { get; private set; }
        public bool Robando { get; private set; }
        /// <summary>Nombres de lo que se llevó en el último robo.</summary>
        public IReadOnlyList<string> Robado => robado;

        GameObject actual;
        Animator anim;
        Transform cabeza, mirarA;
        float pesoMirada;
        readonly List<Renderer> ocultos = new();
        readonly List<string> robado = new();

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
            mirarA = Camera.main != null ? Camera.main.transform : null;
            pesoMirada = 0;
            AcomodarVoz();
            Estado("Tocar");
        }

        /// <summary>Cambia de animación. Mientras camina o roba, ignora los pedidos de afuera.</summary>
        public void Estado(string nombre)
        {
            if (anim != null && !Caminando) anim.CrossFadeInFixedTime(nombre, 0.25f);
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
            foreach (var r in ocultos) if (r != null) r.enabled = true;
            ocultos.Clear();
        }

        public void Irse()
        {
            StopAllCoroutines();
            Caminando = false; Robando = false;
            if (actual != null) Destroy(actual);
            actual = null; anim = null; cabeza = null;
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
            // "Relojea" qué llevarse.
            Animar("MirarAlrededor");
            yield return new WaitForSeconds(1.8f);

            GameObject bolsa = null;
            for (int i = 0; i < puntosRobo.Length; i++)
            {
                yield return IrA(puntosRobo[i], velocidad * 1.3f, "Caminar");
                var obj = i < objetosRobo.Length ? objetosRobo[i] : null;
                if (obj == null) continue;
                yield return Girar(obj.transform.position);
                Animar("Agarrar");
                yield return new WaitForSeconds(0.9f);
                Esconder(obj);
                robado.Add(NombreLindo(obj.name));
                if (bolsa == null && plantillaBolsa != null)
                {
                    var mano = Buscar(actual.transform, "Bip01 R Hand");
                    bolsa = Instantiate(plantillaBolsa, mano != null ? mano : actual.transform);
                    bolsa.transform.localPosition = new Vector3(0, -0.18f, 0);
                    bolsa.transform.localRotation = Quaternion.identity;
                    bolsa.SetActive(true);
                }
                yield return new WaitForSeconds(0.8f);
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

        void Animar(string nombre)
        {
            if (anim != null) anim.CrossFadeInFixedTime(nombre, 0.25f);
        }

        void Esconder(GameObject obj)
        {
            foreach (var r in obj.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; ocultos.Add(r); }
        }

        static string NombreLindo(string nombre) => nombre switch
        {
            "PFB_TV" => "la tele",
            "Telefono" => "el teléfono",
            _ => nombre.Replace("PFB_", "").ToLowerInvariant(),
        };

        void LateUpdate()
        {
            // Mirada: después del Animator, se suma un giro de cabeza hacia el usuario.
            if (cabeza == null || mirarA == null) return;
            bool cerca = Vector3.Distance(mirarA.position, cabeza.position) < 4f && !Caminando;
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
