using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Mirilla de la puerta. Una cámara del lado de afuera dibuja en una textura que se ve en
    /// el lente de la mirilla. Solo renderiza cuando la cabeza del usuario está cerca, así no
    /// cuesta GPU el resto del tiempo.
    /// </summary>
    public class Mirilla : MonoBehaviour
    {
        [SerializeField] Camera camaraExterior;
        [SerializeField] Renderer lente;
        [SerializeField] float distanciaActivacion = 0.45f;
        [SerializeField] int resolucion = 512;

        public bool UsuarioMirando { get; private set; }
        public event System.Action AlMirar;

        RenderTexture rt;
        Material mat;
        Transform cabeza;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            rt = new RenderTexture(resolucion, resolucion, 16) { name = "Mirilla" };
            camaraExterior.targetTexture = rt; // con targetTexture, URP la dibuja como cámara común (no estéreo)
            camaraExterior.enabled = false;
            mat = lente.material;
            mat.SetTexture(BaseMap, rt);
            Apagar();
        }

        void Update()
        {
            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza == null) return;

            bool cerca = Vector3.Distance(cabeza.position, lente.transform.position) < distanciaActivacion;
            if (cerca == UsuarioMirando) return;
            UsuarioMirando = cerca;
            if (cerca) { camaraExterior.enabled = true; mat.SetColor(BaseColor, Color.white); AlMirar?.Invoke(); }
            else Apagar();
        }

        void Apagar()
        {
            camaraExterior.enabled = false;
            mat.SetColor(BaseColor, new Color(0.05f, 0.05f, 0.06f));
        }

        void OnDestroy() { if (rt != null) rt.Release(); }
    }
}
