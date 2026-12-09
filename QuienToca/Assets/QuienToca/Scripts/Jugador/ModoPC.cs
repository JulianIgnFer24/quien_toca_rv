using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuienToca
{
    /// <summary>
    /// Jugar en la PC, sin visor: mouse para mirar, WASD (o flechas) para caminar, clic para agarrar o
    /// apretar lo que está en la mira. Se activa solo cuando no hay un visor de VR conectado (en el editor,
    /// o en un build de escritorio). En el Quest no hace nada.
    ///
    /// Para no duplicar la interacción, el "dedo" de la PC es un <see cref="XRRayInteractor"/> pegado a la
    /// cámara y manejado por el mouse: los botones de los paneles, el picaporte y los objetos agarrables
    /// funcionan exactamente igual que con el rayo del control del Quest.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class ModoPC : MonoBehaviour
    {
        /// <summary>True si se está jugando con mouse y teclado.</summary>
        public static bool Activo { get; private set; }

        [SerializeField] float alturaSentado = 1.15f;
        [SerializeField] float alturaParado = 1.6f;
        [SerializeField] float velocidad = 1.5f;
        [SerializeField] float sensibilidad = 0.1f;
        [SerializeField] float alcance = 6f;

        Transform cam, cuerpo;
        CharacterController cc;
        XRRayInteractor rayo;
        Mano manoDerecha;
        float pitch, altura, velocidadY;
        bool parado;
        Telefono telefono;
        Texture2D punto;
        GUIStyle estiloAyuda;

        void Awake()
        {
            Activo = !XRSettings.isDeviceActive || System.Environment.GetCommandLineArgs().Contains("-pc");
            if (!Activo) { enabled = false; return; }

            cuerpo = transform;
            cam = GetComponentInChildren<Camera>(true).transform;
            cc = GetComponent<CharacterController>();

            // Nada de seguimiento de visor ni de controles: los maneja el mouse.
            foreach (var m in FindObjectsByType<XRInputModalityManager>(FindObjectsInactive.Include, FindObjectsSortMode.None)) m.enabled = false;
            if (cam.TryGetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>(out var tpd)) tpd.enabled = false;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name is "Left Controller" or "Right Controller") t.gameObject.SetActive(false);

            altura = alturaSentado;
            cam.localRotation = Quaternion.identity;
            UbicarCamara();
            CrearRayo();
            punto = new Texture2D(1, 1); punto.SetPixel(0, 0, Color.white); punto.Apply();
        }

        void CrearRayo()
        {
            var go = new GameObject("RayoPC");
            go.SetActive(false);
            go.transform.SetParent(cam, false);
            rayo = go.AddComponent<XRRayInteractor>();
            rayo.maxRaycastDistance = alcance;
            rayo.enableUIInteraction = true;
            rayo.useForceGrab = true;
            rayo.selectInput = Boton("Agarrar", "<Mouse>/leftButton");
            rayo.uiPressInput = Boton("Apretar", "<Mouse>/leftButton");
            rayo.activateInput = Boton("Usar", "<Mouse>/rightButton");
            // Lo agarrado se sostiene abajo a la derecha, donde está la mano.
            var agarre = new GameObject("AgarrePC").transform;
            agarre.SetParent(cam, false);
            agarre.localPosition = new Vector3(0.16f, -0.2f, 0.42f);
            rayo.attachTransform = agarre;
            // El rayo sale del centro de la vista (la mira). Si no se le da un origen, XRI lo pone en el
            // punto de agarre, 45 cm a la derecha, y no pasa por donde se apunta.
            rayo.rayOriginTransform = go.transform;
            // La nota y el auricular no se agarran con el mouse (sostenerlos apretando es incómodo): un clic los usa.
            rayo.selectFilters.Add(new SinAgarrar { excluir = EsDeUnClic });
            go.SetActive(true);
        }

        static XRInputButtonReader Boton(string nombre, string ruta)
        {
            var r = new XRInputButtonReader(nombre, nombre + " valor", false, XRInputButtonReader.InputSourceMode.InputAction);
            r.inputActionPerformed = new InputAction(nombre, InputActionType.Button, ruta);
            r.inputActionValue = new InputAction(nombre + " valor", InputActionType.Value, ruta, expectedControlType: "Axis");
            return r;
        }

        /// <summary>Gira la vista hacia un punto (lo usa la prueba automática del modo PC).</summary>
        public void MirarHacia(Vector3 punto)
        {
            var d = punto - cam.position;
            var plano = Vector3.ProjectOnPlane(d, Vector3.up);
            cuerpo.rotation = Quaternion.LookRotation(plano);
            pitch = -Mathf.Atan2(d.y, plano.magnitude) * Mathf.Rad2Deg;
            cam.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        /// <summary>La mano derecha de la PC, para cerrar los dedos al hacer clic. La pone <see cref="Manos"/>.</summary>
        public void UsarMano(Mano mano) => manoDerecha = mano;

        void Update()
        {
            var mouse = Mouse.current;
            var teclado = Keyboard.current;
            bool capturado = Cursor.lockState == CursorLockMode.Locked;

            // Clic para "entrar" al juego; Esc para soltar el mouse.
            if (!capturado && mouse != null && mouse.leftButton.wasPressedThisFrame && Application.isFocused) Capturar(true);
            if (capturado && teclado != null && teclado.escapeKey.wasPressedThisFrame) Capturar(false);
            rayo.enabled = capturado;

            if (capturado && mouse != null)
            {
                var d = mouse.delta.ReadValue() * sensibilidad;
                cuerpo.Rotate(0, d.x, 0, Space.World);
                pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
                cam.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            Caminar(teclado, capturado);
            ResolverAgarre();
            if (manoDerecha != null)
            {
                bool apretando = capturado && mouse != null && mouse.leftButton.isPressed;
                manoDerecha.cierre = rayo.hasSelection || apretando ? 0.9f : 0f;
                manoDerecha.indice = apretando ? 0.9f : 0f;
            }
        }

        void Caminar(Keyboard teclado, bool capturado)
        {
            var mov = Vector2.zero;
            if (capturado && teclado != null)
            {
                if (teclado.wKey.isPressed || teclado.upArrowKey.isPressed) mov.y += 1;
                if (teclado.sKey.isPressed || teclado.downArrowKey.isPressed) mov.y -= 1;
                if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed) mov.x += 1;
                if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed) mov.x -= 1;
            }
            if (mov != Vector2.zero) parado = true; // arranca sentado en el sillón; al caminar se levanta

            altura = Mathf.MoveTowards(altura, parado ? alturaParado : alturaSentado, Time.deltaTime * 1.2f);
            UbicarCamara();

            var adelante = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            var derecha = Vector3.Cross(Vector3.up, adelante);
            var paso = (adelante * mov.y + derecha * mov.x);
            if (paso.sqrMagnitude > 1f) paso.Normalize();
            paso *= velocidad;

            if (cc != null && cc.enabled)
            {
                velocidadY = cc.isGrounded ? -1f : velocidadY - 9.8f * Time.deltaTime;
                cc.Move((paso + Vector3.up * velocidadY) * Time.deltaTime);
            }
            else cuerpo.position += paso * Time.deltaTime;
        }

        /// <summary>
        /// Con mouse, sostener la nota o el auricular apretando el botón es incómodo. Un clic alcanza:
        /// la nota se pone a leer y el teléfono atiende (el auricular va solo a la oreja) o cuelga.
        /// </summary>
        void ResolverAgarre()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || Cursor.lockState != CursorLockMode.Locked) return;
            if (rayo.interactablesHovered.Count == 0) return;
            var obj = rayo.interactablesHovered[0].transform;
            if (obj.TryGetComponent<NotaLegible>(out var nota)) { if (!nota.Leyendo) nota.Leer(); }
            else if (EsAuricular(obj))
            {
                if (telefono.EstadoActual == Telefono.Estado.EnLlamada) telefono.Colgar();
                else telefono.Atender();
            }
        }

        bool EsAuricular(Transform t)
        {
            if (telefono == null) telefono = FindAnyObjectByType<Telefono>();
            return telefono != null && t == telefono.Auricular;
        }

        bool EsDeUnClic(IXRSelectInteractable i) => i.transform.GetComponent<NotaLegible>() != null || EsAuricular(i.transform);

        class SinAgarrar : IXRSelectFilter
        {
            public System.Func<IXRSelectInteractable, bool> excluir;
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => !excluir(interactable);
        }

        // En el mundo y no relativo al padre: sin visor, el XR Origin puede correr el "Camera Offset" a su gusto.
        void UbicarCamara() => cam.position = cuerpo.position + Vector3.up * altura;

        static void Capturar(bool si)
        {
            Cursor.lockState = si ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !si;
        }

        void OnDisable()
        {
            if (Activo) Capturar(false);
        }

        void OnGUI()
        {
            if (!Activo) return;
            bool capturado = Cursor.lockState == CursorLockMode.Locked;
            if (capturado)
            {
                // La mira: un punto que crece y se pone amarillo sobre algo que se puede usar.
                bool sobreAlgo = rayo.hasHover || rayo.IsOverUIGameObject();
                float s = sobreAlgo ? 14f : 6f;
                var r = new Rect(Screen.width / 2f - s / 2f, Screen.height / 2f - s / 2f, s, s);
                GUI.color = new Color(0, 0, 0, 0.5f);
                GUI.DrawTexture(new Rect(r.x - 1, r.y - 1, s + 2, s + 2), punto);
                GUI.color = sobreAlgo ? new Color(0.98f, 0.78f, 0.25f) : Color.white;
                GUI.DrawTexture(r, punto);
                GUI.color = Color.white;
            }

            estiloAyuda ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 50), richText = true };
            string texto = capturado
                ? "WASD: caminar · Mouse: mirar · Clic: agarrar / apretar · Clic derecho: usar · Esc: soltar el mouse"
                : "<b>Hacé clic para jugar</b>";
            var tam = estiloAyuda.CalcSize(new GUIContent(texto));
            var caja = new Rect(12, Screen.height - tam.y - 16, tam.x + 16, tam.y + 8);
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(caja, punto);
            GUI.color = Color.white;
            GUI.Label(new Rect(caja.x + 8, caja.y + 4, tam.x, tam.y), texto, estiloAyuda);
        }
    }
}
