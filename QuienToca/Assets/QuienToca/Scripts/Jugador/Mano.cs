using System.Collections.Generic;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Una mano que se ve (modelo de XR Hands, con huesos) y cierra los dedos.
    /// Al arrancar acomoda el modelo para que, en este objeto, la muñeca quede en el origen, los dedos
    /// apunten a +Z y el dorso a +Y; así quien la ubica (control del Quest o cámara en PC) no depende de
    /// cómo vino orientado el FBX. Cada dedo se curva hacia la palma: <see cref="cierre"/> mueve el
    /// mayor, el anular, el meñique y el pulgar; <see cref="indice"/>, el índice (el gatillo).
    /// </summary>
    public class Mano : MonoBehaviour
    {
        public bool derecha = true;
        [Range(0, 1)] public float cierre;
        [Range(0, 1)] public float indice;
        [Tooltip("Cuánto quedan curvados los dedos sin apretar nada (una mano relajada nunca está plana).")]
        [Range(0, 1)] public float reposo = 0.22f;
        [Tooltip("Velocidad con la que los dedos siguen al valor pedido.")]
        public float rapidez = 14f;

        struct Hueso { public Transform t; public Quaternion reposo; public Vector3 eje; public float maximo; public bool esIndice; }

        readonly List<Hueso> huesos = new();
        float cierreActual, indiceActual;
        bool listo;

        static readonly string[] Dedos = { "Index", "Middle", "Ring", "Little" };
        static readonly string[] Falanges = { "Proximal", "Intermediate", "Distal" };
        static readonly float[] Angulos = { 72f, 95f, 65f };

        void Awake() => Preparar();

        /// <summary>Se puede llamar desde el editor (capturas) sin entrar en Play.</summary>
        public void Preparar()
        {
            if (listo) return;
            var modelo = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (modelo == null) return;
            string p = derecha ? "R_" : "L_";
            var mapa = new Dictionary<string, Transform>();
            foreach (var t in modelo.GetComponentsInChildren<Transform>(true)) mapa[t.name] = t;
            if (!mapa.TryGetValue(p + "Wrist", out var muneca) || !mapa.TryGetValue(p + "MiddleProximal", out var mayor)
                || !mapa.TryGetValue(p + "IndexProximal", out var ind) || !mapa.TryGetValue(p + "LittleProximal", out var men))
            {
                Debug.LogWarning($"[Mano] El modelo {modelo.name} no tiene los huesos de XR Hands");
                return;
            }

            // 1) Alinear el modelo: muñeca en el origen, dedos a +Z, dorso a +Y.
            var (adelante, palma) = Marco(muneca, mayor, ind, men);
            var actual = Quaternion.LookRotation(adelante, -palma);
            modelo.rotation = transform.rotation * Quaternion.Inverse(actual) * modelo.rotation;
            modelo.position += transform.position - muneca.position;

            // 2) Eje de flexión de cada falange: perpendicular al hueso y a la normal de la palma.
            (_, palma) = Marco(muneca, mayor, ind, men);
            foreach (var dedo in Dedos)
                for (int i = 0; i < Falanges.Length; i++)
                    Agregar(mapa, p + dedo + Falanges[i], Siguiente(mapa, p + dedo, i), palma, Angulos[i], dedo == "Index");
            // El pulgar se cierra menos y en diagonal sobre la palma.
            Agregar(mapa, p + "ThumbMetacarpal", mapa.GetValueOrDefault(p + "ThumbProximal"), palma, 18f, false);
            Agregar(mapa, p + "ThumbProximal", mapa.GetValueOrDefault(p + "ThumbDistal"), palma, 30f, false);
            Agregar(mapa, p + "ThumbDistal", mapa.GetValueOrDefault(p + "ThumbTip"), palma, 40f, false);
            listo = true;
            cierreActual = indiceActual = reposo;
            Aplicar();
        }

        /// <summary>Pone los dedos en una posición ya, sin suavizado (capturas desde el editor).</summary>
        public void Posar(float cierreYa, float indiceYa)
        {
            Preparar();
            cierreActual = cierreYa; indiceActual = indiceYa;
            Aplicar();
        }

        (Vector3 adelante, Vector3 palma) Marco(Transform muneca, Transform mayor, Transform ind, Transform men)
        {
            var adelante = (mayor.position - muneca.position).normalized;
            var lado = (ind.position - men.position).normalized; // del meñique al índice
            var palma = Vector3.Cross(adelante, lado).normalized;
            if (!derecha) palma = -palma;
            // Que "adelante" quede perpendicular a la palma (los nudillos no están en línea recta).
            adelante = Vector3.ProjectOnPlane(adelante, palma).normalized;
            return (adelante, palma);
        }

        static Transform Siguiente(Dictionary<string, Transform> mapa, string dedo, int i) =>
            mapa.GetValueOrDefault(i + 1 < Falanges.Length ? dedo + Falanges[i + 1] : dedo + "Tip");

        void Agregar(Dictionary<string, Transform> mapa, string nombre, Transform hijo, Vector3 palma, float maximo, bool esIndice)
        {
            if (!mapa.TryGetValue(nombre, out var t) || hijo == null || t.parent == null) return;
            var dir = (hijo.position - t.position).normalized;
            var eje = Vector3.Cross(dir, palma).normalized; // gira la punta hacia la palma
            huesos.Add(new Hueso
            {
                t = t, reposo = t.localRotation, maximo = maximo, esIndice = esIndice,
                eje = Quaternion.Inverse(t.parent.rotation) * eje,
            });
        }

        void LateUpdate()
        {
            if (!listo) return;
            float k = 1f - Mathf.Exp(-rapidez * Time.deltaTime);
            cierreActual = Mathf.Lerp(cierreActual, Mathf.Max(reposo, cierre), k);
            indiceActual = Mathf.Lerp(indiceActual, Mathf.Max(reposo, indice), k);
            Aplicar();
        }

        void Aplicar()
        {
            foreach (var h in huesos)
            {
                float v = h.esIndice ? indiceActual : cierreActual;
                h.t.localRotation = Quaternion.AngleAxis(v * h.maximo, h.eje) * h.reposo;
            }
        }
    }
}
