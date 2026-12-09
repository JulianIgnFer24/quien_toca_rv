using UnityEngine;
using UnityEngine.XR;

namespace QuienToca
{
    /// <summary>
    /// Que el jugador se vea dos manos y no los controles del Quest.
    ///  - En el visor: esconde el modelo de cada control y pone una mano en su lugar, cerrando los dedos
    ///    con el agarre (grip) y el índice con el gatillo.
    ///  - En la PC (<see cref="ModoPC"/>): las dos manos van colgadas de la cámara, abajo; la derecha se
    ///    cierra al hacer clic.
    /// </summary>
    [DefaultExecutionOrder(-400)] // después de ModoPC, que decide el modo
    public class Manos : MonoBehaviour
    {
        [SerializeField] GameObject modeloIzquierda, modeloDerecha;
        [SerializeField] Material piel;

        [Header("Sobre el control (pose de apuntar del Quest)")]
        [SerializeField] Vector3 posEnControl = new(0.02f, -0.06f, -0.1f);
        [SerializeField] Vector3 rotEnControl = new(45f, 0f, -80f);

        [Header("En la PC (relativo a la cámara)")]
        [SerializeField] Vector3 posEnCamara = new(0.15f, -0.17f, 0.34f);
        [SerializeField] Vector3 rotEnCamara = new(-10f, -12f, -35f);

        Mano izq, der;
        InputDevice dispIzq, dispDer;

        void Start()
        {
            if (ModoPC.Activo)
            {
                var cam = GetComponentInChildren<Camera>(true).transform;
                izq = Crear(false, cam, Espejo(posEnCamara), rotEnCamara);
                der = Crear(true, cam, posEnCamara, rotEnCamara);
                izq.reposo = der.reposo = 0.3f;
                GetComponent<ModoPC>()?.UsarMano(der);
                return;
            }

            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                bool esIzq = t.name == "Left Controller", esDer = t.name == "Right Controller";
                if (!esIzq && !esDer) continue;
                EsconderControl(t);
                var m = Crear(esDer, t, esDer ? posEnControl : Espejo(posEnControl), rotEnControl);
                if (esDer) der = m; else izq = m;
            }
        }

        // La mano izquierda es el reflejo de la derecha en el eje X.
        static Vector3 Espejo(Vector3 v) => new(-v.x, v.y, v.z);

        Mano Crear(bool derecha, Transform padre, Vector3 pos, Vector3 rot) =>
            Crear(derecha ? modeloDerecha : modeloIzquierda, piel, derecha, padre, pos, rot);

        /// <summary>Arma una mano bajo <paramref name="padre"/>. Pública para las capturas del editor.</summary>
        public static Mano Crear(GameObject prefab, Material piel, bool derecha, Transform padre, Vector3 pos, Vector3 rot)
        {
            var raiz = new GameObject(derecha ? "Mano derecha" : "Mano izquierda");
            raiz.transform.SetParent(padre, false);
            raiz.transform.localPosition = pos;
            // Rotación espejada para la izquierda: se invierten Y y Z.
            raiz.transform.localRotation = derecha ? Quaternion.Euler(rot) : Quaternion.Euler(rot.x, -rot.y, -rot.z);
            var modelo = Instantiate(prefab, raiz.transform);
            modelo.name = "Modelo";
            foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
            {
                if (piel != null) r.sharedMaterial = piel;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Que no tape el rayo de la mira ni choque con nada.
            foreach (var c in modelo.GetComponentsInChildren<Collider>(true)) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); }
            raiz.SetActive(false); // Awake de Mano recién cuando tenga el modelo puesto
            var mano = raiz.AddComponent<Mano>();
            mano.derecha = derecha;
            raiz.SetActive(true);
            return mano;
        }

        /// <summary>Apaga los renderers del modelo del control (el rayo y los interactores siguen andando).</summary>
        static void EsconderControl(Transform control)
        {
            foreach (var t in control.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("XR Controller") && t.name != "UniversalController") continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
        }

        void Update()
        {
            if (ModoPC.Activo) return;
            Leer(XRNode.LeftHand, ref dispIzq, izq);
            Leer(XRNode.RightHand, ref dispDer, der);
        }

        static void Leer(XRNode nodo, ref InputDevice disp, Mano mano)
        {
            if (mano == null) return;
            if (!disp.isValid) disp = InputDevices.GetDeviceAtXRNode(nodo);
            if (!disp.isValid) return;
            mano.cierre = disp.TryGetFeatureValue(CommonUsages.grip, out float g) ? g : 0f;
            mano.indice = disp.TryGetFeatureValue(CommonUsages.trigger, out float t) ? t : 0f;
        }
    }
}
