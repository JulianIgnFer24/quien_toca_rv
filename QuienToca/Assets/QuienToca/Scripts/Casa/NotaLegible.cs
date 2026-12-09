using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace QuienToca
{
    /// <summary>
    /// La nota del día. Agarrada a la distancia del brazo no se lee, así que tiene un modo lectura:
    /// con la nota en la mano aparece un botón "Leer" (o se aprieta el gatillo) y la hoja viaja hasta
    /// quedar de frente, a unos 35 cm de los ojos, siguiendo la cabeza. Para devolverla a la mesa basta
    /// apretar el gatillo o el agarre de cualquier control (sin apuntar a nada), o tocar "Dejar".
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class NotaLegible : MonoBehaviour
    {
        [SerializeField] float distanciaLectura = 0.35f;
        [Tooltip("Cuánto más abajo de los ojos queda la hoja al leer (m).")]
        [SerializeField] float bajoLosOjos = 0.04f;
        [SerializeField] float segundosViaje = 0.5f;

        public event Action AlLeer, AlDejar;
        public bool Leyendo { get; private set; }

        XRGrabInteractable grab;
        Rigidbody rb;
        Collider col;
        Pose enLaMesa;
        Transform cabeza;
        RectTransform boton;
        TextMeshProUGUI etiqueta;
        Button accion;
        Coroutine viaje;
        bool agarrada;
        float inicioLectura;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            rb = GetComponent<Rigidbody>();
            col = GetComponent<Collider>();
            enLaMesa = new Pose(transform.position, transform.rotation);
            grab.selectEntered.AddListener(_ => { agarrada = true; MostrarBoton("Leer", Leer); });
            grab.selectExited.AddListener(_ => { agarrada = false; if (!Leyendo) OcultarBoton(); });
            grab.activated.AddListener(_ => Leer()); // gatillo con la nota en la mano
            CrearBoton();
            OcultarBoton();
        }

        public void Leer()
        {
            if (Leyendo) return;
            Leyendo = true;
            // Suelta la nota de la mano: mientras se lee la sostiene "la mirada".
            if (grab.isSelected && grab.interactionManager != null)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            grab.enabled = false;
            rb.isKinematic = true;
            inicioLectura = Time.time;
            col.enabled = false; // va delante de la cara: que no frene al jugador si camina leyendo
            MostrarBoton("Dejar", Dejar);
            Mover(PoseDeLectura, seguir: true);
            AlLeer?.Invoke();
        }

        public void Dejar()
        {
            if (!Leyendo) return;
            Leyendo = false;
            OcultarBoton();
            Mover(() => enLaMesa, seguir: false, alLlegar: () =>
            {
                col.enabled = true;
                rb.isKinematic = false;
                grab.enabled = true;
            });
            AlDejar?.Invoke();
        }

        Pose PoseDeLectura()
        {
            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza == null) return enLaMesa;
            // Frente a los ojos, sin inclinarse con la cabeza hacia arriba/abajo de más.
            var adelante = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up).normalized;
            if (adelante.sqrMagnitude < 0.01f) adelante = cabeza.forward;
            var pos = cabeza.position + adelante * distanciaLectura + Vector3.down * bajoLosOjos;
            // En la PC la cabeza no se mueve sola: la nota va justo adonde se mira, al centro de la pantalla.
            if (ModoPC.Activo) pos = cabeza.position + cabeza.forward * distanciaLectura;
            // El texto está en la cara de arriba del papel (+Y local), con el renglón de arriba hacia +Z local:
            // +Y mira a los ojos y +Z apunta hacia arriba.
            var haciaOjos = (cabeza.position - pos).normalized;
            var rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, haciaOjos).normalized, haciaOjos);
            return new Pose(pos, rot);
        }

        void Mover(Func<Pose> destino, bool seguir, Action alLlegar = null)
        {
            if (viaje != null) StopCoroutine(viaje);
            viaje = StartCoroutine(Viajar(destino, seguir, alLlegar));
        }

        IEnumerator Viajar(Func<Pose> destino, bool seguir, Action alLlegar)
        {
            var desde = new Pose(transform.position, transform.rotation);
            for (float t = 0; t < 1f; t += Time.deltaTime / segundosViaje)
            {
                var d = destino();
                float k = Mathf.SmoothStep(0, 1, t);
                transform.SetPositionAndRotation(Vector3.Lerp(desde.position, d.position, k), Quaternion.Slerp(desde.rotation, d.rotation, k));
                yield return null;
            }
            var fin = destino();
            transform.SetPositionAndRotation(fin.position, fin.rotation);
            alLlegar?.Invoke();
            while (seguir && Leyendo) // sigue la cabeza con un poco de suavizado (no da mareo)
            {
                var d = destino();
                float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, d.position, k), Quaternion.Slerp(transform.rotation, d.rotation, k));
                yield return null;
            }
        }

        void Update()
        {
            // Leyendo: cualquier gatillo o agarre la deja. Se ignora el primer instante, porque el mismo
            // gatillo que la trajo a los ojos todavía cuenta como "recién apretado".
            if (Leyendo && Time.time - inicioLectura > 0.4f && AlgunBotonApretado()) Dejar();
        }

        static readonly string[] BotonesSalida = { "triggerPressed", "triggerButton", "gripPressed", "gripButton" };

        /// <summary>Controles del Quest (OpenXR) y del simulador de XRI: los nombres cambian, se prueban todos.</summary>
        static bool AlgunBotonApretado()
        {
            // En la PC, cualquier clic (con el mouse capturado por el juego).
            if (ModoPC.Activo && Mouse.current != null && Cursor.lockState == CursorLockMode.Locked
                && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) return true;
            foreach (var d in InputSystem.devices)
            {
                if (d is not UnityEngine.InputSystem.XR.XRController) continue;
                foreach (var nombre in BotonesSalida)
                    if (d.TryGetChildControl<ButtonControl>(nombre) is { wasPressedThisFrame: true }) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (boton == null || !boton.gameObject.activeSelf) return;
            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza == null) return;
            // Leyendo: "Dejar" va más lejos y más abajo que la hoja, donde llega el rayo del control (pegado a la
            // cara quedaba detrás de la mano y no se podía tocar). Agarrada: "Leer" flota arriba de la hoja.
            Vector3 pos;
            if (Leyendo && ModoPC.Activo) // debajo de la hoja, siguiendo la mirada
                pos = cabeza.position + cabeza.forward * 0.6f - cabeza.up * 0.19f;
            else if (Leyendo)
            {
                var adelante = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up).normalized;
                pos = cabeza.position + adelante * 0.6f + Vector3.down * 0.3f;
            }
            else pos = transform.position + Vector3.up * 0.14f;
            boton.position = pos;
            var dir = boton.position - cabeza.position;
            if (dir.sqrMagnitude > 0.0001f) boton.rotation = Quaternion.LookRotation(dir);
        }

        void MostrarBoton(string texto, Action alTocar)
        {
            etiqueta.text = texto;
            accion.onClick.RemoveAllListeners();
            accion.onClick.AddListener(() => { Haptica.Pulso(0.25f, 0.05f); alTocar(); });
            boton.gameObject.SetActive(true);
        }

        void OcultarBoton() => boton.gameObject.SetActive(false);

        void CrearBoton()
        {
            // Canvas suelto en la escena (no hijo de la nota, para que no herede la escala del papel).
            var go = new GameObject("BotonNota", typeof(RectTransform));
            boton = (RectTransform)go.transform;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            boton.sizeDelta = new Vector2(260, 90);
            boton.localScale = Vector3.one * 0.001f; // 26 x 9 cm

            var fondo = go.AddComponent<Image>();
            fondo.color = new Color(0.96f, 0.76f, 0.30f);
            accion = go.AddComponent<Button>();
            var colores = accion.colors;
            colores.highlightedColor = new Color(1f, 0.88f, 0.55f);
            colores.pressedColor = new Color(0.8f, 0.6f, 0.2f);
            accion.colors = colores;

            var t = new GameObject("Texto", typeof(RectTransform));
            var rt = (RectTransform)t.transform;
            rt.SetParent(boton, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            etiqueta = t.AddComponent<TextMeshProUGUI>();
            etiqueta.fontSize = 44; etiqueta.fontStyle = FontStyles.Bold;
            etiqueta.color = new Color(0.08f, 0.09f, 0.11f);
            etiqueta.alignment = TextAlignmentOptions.Center;
            etiqueta.raycastTarget = false;
        }

        void OnDestroy()
        {
            if (boton != null) Destroy(boton.gameObject);
        }
    }
}
