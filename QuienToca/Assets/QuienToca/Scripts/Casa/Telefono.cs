using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuienToca
{
    /// <summary>
    /// Teléfono fijo. Dos formas de usarlo:
    ///  - física: el auricular descansa en un socket sobre la base; levantarlo mientras suena atiende y
    ///    devolverlo a la base cuelga;
    ///  - con botones (<see cref="Atender"/>, <see cref="Colgar"/>), para cuando agarrar el auricular cuesta
    ///    (simulador, manos): el auricular va solo a la oreja y vuelve a la base al colgar.
    /// La voz del que llama sale "en la oreja" (2D) en los dos casos.
    /// Mientras suena muestra un marcador encima, para que se sepa qué está sonando.
    /// </summary>
    public class Telefono : MonoBehaviour
    {
        public enum Estado { Reposo, Sonando, EnLlamada }

        [SerializeField] XRGrabInteractable auricular;
        [SerializeField] XRSocketInteractor base_;
        [SerializeField] AudioSource campanilla;
        [Tooltip("Por donde sale la voz del que llama.")]
        [SerializeField] AudioSource altavoz;
        [Tooltip("Se muestra mientras suena.")]
        [SerializeField] GameObject marcador;

        public UnityEvent alAtender = new();
        public UnityEvent alColgar = new();
        public Estado EstadoActual { get; private set; } = Estado.Reposo;
        public AudioSource Altavoz => altavoz;
        public Transform Auricular => auricular.transform;

        Coroutine vibrando, oreja;
        AudioClip clipOcupado;
        Rigidbody rbAuricular;
        Collider colAuricular;
        bool enOreja;

        void Awake()
        {
            campanilla.clip = SonidosProcedurales.Campanilla();
            campanilla.loop = true;
            clipOcupado = SonidosProcedurales.Ocupado();
            // En la oreja: con el auricular levantado o atendiendo por botón, la voz se oye igual.
            altavoz.spatialBlend = 0f;
            rbAuricular = auricular.GetComponent<Rigidbody>();
            colAuricular = auricular.GetComponent<Collider>();
            base_.selectExited.AddListener(_ => Atender());
            base_.selectEntered.AddListener(_ => Colgar());
            if (marcador != null) marcador.SetActive(false);
        }

        public void Sonar()
        {
            if (EstadoActual != Estado.Reposo) return;
            EstadoActual = Estado.Sonando;
            campanilla.Play();
            if (marcador != null) marcador.SetActive(true);
            vibrando = StartCoroutine(VibrarMientrasSuena());
        }

        /// <summary>El que llama corta (o nadie atendió a tiempo).</summary>
        public void CortarDelOtroLado()
        {
            if (EstadoActual == Estado.Sonando) { DejarDeSonar(); EstadoActual = Estado.Reposo; }
            else if (EstadoActual == Estado.EnLlamada) { EstadoActual = Estado.Reposo; altavoz.Stop(); altavoz.PlayOneShot(clipOcupado); VolverALaBase(); }
        }

        /// <summary>Atiende (al levantar el auricular o con el botón "Atender").</summary>
        public void Atender()
        {
            if (EstadoActual != Estado.Sonando) return;
            DejarDeSonar();
            EstadoActual = Estado.EnLlamada;
            // Atendió con el botón (el auricular sigue en la base): se lo lleva a la oreja solo.
            if (base_.hasSelection) LlevarALaOreja();
            alAtender.Invoke();
        }

        /// <summary>Cuelga (al apoyar el auricular o con el botón "Colgar").</summary>
        public void Colgar()
        {
            if (EstadoActual != Estado.EnLlamada) return;
            EstadoActual = Estado.Reposo;
            altavoz.Stop();
            Haptica.Pulso(0.4f, 0.06f);
            VolverALaBase();
            alColgar.Invoke();
        }

        void LlevarALaOreja()
        {
            enOreja = true;
            base_.socketActive = false; // que la base no lo vuelva a "agarrar" mientras pasa cerca
            if (auricular.interactionManager != null)
                auricular.interactionManager.CancelInteractableSelection((IXRSelectInteractable)auricular);
            auricular.enabled = false;
            rbAuricular.isKinematic = true;
            colAuricular.enabled = false; // pegado a la cabeza: que no choque con el jugador
            if (oreja != null) StopCoroutine(oreja);
            oreja = StartCoroutine(SeguirLaOreja());
        }

        void VolverALaBase()
        {
            if (!enOreja) return;
            enOreja = false;
            if (oreja != null) StopCoroutine(oreja);
            oreja = StartCoroutine(Volver());
        }

        static Pose PoseOreja(Transform cabeza) => new Pose(
            // Oreja derecha: auricular parado, el oído arriba y el micrófono hacia la boca.
            cabeza.position + cabeza.right * 0.085f - cabeza.up * 0.02f + cabeza.forward * 0.02f,
            cabeza.rotation * Quaternion.Euler(0, 0, 80));

        IEnumerator SeguirLaOreja()
        {
            var t = auricular.transform;
            while (enOreja)
            {
                var cabeza = Camera.main != null ? Camera.main.transform : null;
                if (cabeza != null)
                {
                    var d = PoseOreja(cabeza);
                    float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
                    t.SetPositionAndRotation(Vector3.Lerp(t.position, d.position, k), Quaternion.Slerp(t.rotation, d.rotation, k));
                }
                yield return null;
            }
        }

        IEnumerator Volver()
        {
            var t = auricular.transform;
            var destino = base_.attachTransform != null ? base_.attachTransform : base_.transform;
            var desde = new Pose(t.position, t.rotation);
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.5f)
            {
                float e = Mathf.SmoothStep(0, 1, k);
                t.SetPositionAndRotation(Vector3.Lerp(desde.position, destino.position, e), Quaternion.Slerp(desde.rotation, destino.rotation, e));
                yield return null;
            }
            t.SetPositionAndRotation(destino.position, destino.rotation);
            colAuricular.enabled = true;
            auricular.enabled = true;
            rbAuricular.isKinematic = false;
            base_.socketActive = true; // la base lo vuelve a tomar (Colgar ya no hace nada: está en reposo)
        }

        void DejarDeSonar()
        {
            campanilla.Stop();
            if (marcador != null) marcador.SetActive(false);
            if (vibrando != null) StopCoroutine(vibrando);
        }

        IEnumerator VibrarMientrasSuena()
        {
            while (true)
            {
                Haptica.Pulso(0.15f, 0.9f);
                yield return new WaitForSeconds(3f);
            }
        }
    }
}
