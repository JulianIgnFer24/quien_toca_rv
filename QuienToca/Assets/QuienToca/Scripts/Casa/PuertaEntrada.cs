using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace QuienToca
{
    /// <summary>
    /// Puerta de entrada: se abre/cierra agarrando el picaporte (gatillo o pellizco con la mano)
    /// y tiene el timbre. Abrirla cuenta como decisión de "confiar" durante un encuentro.
    /// </summary>
    public class PuertaEntrada : MonoBehaviour
    {
        [SerializeField] Transform hoja;
        [SerializeField] XRSimpleInteractable picaporte;
        [SerializeField] float anguloAbierta = -80f;
        [SerializeField] float segundosApertura = 0.9f;
        [SerializeField] AudioSource fuenteTimbre;
        [Tooltip("Se muestra mientras tocan el timbre y nadie respondió.")]
        [SerializeField] GameObject marcador;

        public UnityEvent alAbrir = new();
        public UnityEvent alCerrar = new();
        public bool Abierta { get; private set; }
        public bool Bloqueada { get; set; }

        Quaternion rotCerrada;
        Coroutine anim;
        AudioClip clipTimbre;

        void Awake()
        {
            rotCerrada = hoja.localRotation;
            clipTimbre = SonidosProcedurales.Timbre();
            if (picaporte != null) picaporte.selectEntered.AddListener(_ => Alternar());
            MostrarMarcador(false);
        }

        public void Alternar() { if (Abierta) Cerrar(); else Abrir(); }

        public void Abrir()
        {
            if (Abierta || Bloqueada) return;
            Abierta = true;
            Mover(rotCerrada * Quaternion.Euler(0, anguloAbierta, 0));
            Haptica.Pulso(0.3f, 0.08f);
            alAbrir.Invoke();
        }

        public void Cerrar()
        {
            if (!Abierta) return;
            Abierta = false;
            Mover(rotCerrada);
            alCerrar.Invoke();
        }

        public void MostrarMarcador(bool ver)
        {
            if (marcador != null) marcador.SetActive(ver);
        }

        public void TocarTimbre()
        {
            if (fuenteTimbre != null) fuenteTimbre.PlayOneShot(clipTimbre);
        }

        void Mover(Quaternion destino)
        {
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(Girar(destino));
        }

        IEnumerator Girar(Quaternion destino)
        {
            var desde = hoja.localRotation;
            for (float t = 0; t < 1f; t += Time.deltaTime / segundosApertura)
            {
                hoja.localRotation = Quaternion.Slerp(desde, destino, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            hoja.localRotation = destino;
        }
    }
}
