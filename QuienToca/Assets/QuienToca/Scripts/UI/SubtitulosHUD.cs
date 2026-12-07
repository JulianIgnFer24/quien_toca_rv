using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuienToca
{
    /// <summary>
    /// Subtítulos fijos en la pantalla: lo que dice el personaje y el aviso de turno ("● te escucha").
    /// Van pegados a la cámara (en VR no existe el "Screen Space Overlay": la única forma de que queden
    /// fijos en la vista es colgarlos de la cabeza), abajo y al centro, como en una película.
    /// Se dibujan por encima de todo (sin prueba de profundidad), así una pared o un panel cercano no
    /// los tapa. Para no molestar: franja angosta, fondo translúcido, y la frase se desvanece sola.
    /// </summary>
    public class SubtitulosHUD : MonoBehaviour
    {
        [Tooltip("Distancia del plano de los subtítulos a los ojos (m).")]
        [SerializeField] float distancia = 1.0f;
        [Tooltip("Grados por debajo del centro de la vista.")]
        [SerializeField] float bajada = 17f;
        [SerializeField] float segundosFrase = 7f;
        [SerializeField] float ancho = 760f;      // px; con escala 0.00072 → 55 cm a 1 m (~30°)
        [SerializeField] float escala = 0.00072f;

        CanvasGroup grupo;
        TextMeshProUGUI linea1, linea2;
        Image fondo;
        string nombre = "", estado = "";
        float hastaFrase, alfaFrase;
        bool visible, construido;

        void Awake() => Construir();

        public void Mostrar(string quien, string frase)
        {
            nombre = quien;
            linea2.text = frase;
            hastaFrase = Time.time + Mathf.Max(segundosFrase, 2.5f + frase.Length * 0.06f); // frases largas duran más
            visible = true;
            Refrescar();
        }

        public void Estado(string quien, string nuevo)
        {
            nombre = quien;
            estado = nuevo;
            visible = true;
            Refrescar();
        }

        public void Ocultar()
        {
            visible = false; estado = ""; linea2.text = "";
        }

        void Refrescar()
        {
            string marca = estado switch
            {
                "escuchando" => "<color=#7CD992>• te escucha: hablá</color>",
                "pensando" => "<color=#F5C24D>• pensando…</color>",
                "sin servidor" => "<color=#F08080>sin servidor de voz</color>",
                "sin micrófono" => "<color=#F08080>sin micrófono</color>",
                _ => "",
            };
            linea1.text = string.IsNullOrEmpty(marca) ? $"<b>{nombre}</b>" : $"<b>{nombre}</b>   {marca}";
        }

        /// <summary>Lo cuelga de la cámara en su lugar fijo. Público para las capturas del editor.</summary>
        public void PegarA(Transform cam)
        {
            transform.SetParent(cam, false);
            float r = bajada * Mathf.Deg2Rad;
            transform.localPosition = new Vector3(0, -Mathf.Sin(r) * distancia, Mathf.Cos(r) * distancia);
            transform.localRotation = Quaternion.Euler(bajada, 0, 0); // de frente al ojo
            transform.localScale = Vector3.one * escala;
        }

        void LateUpdate()
        {
            if (transform.parent == null || transform.parent.GetComponent<Camera>() == null)
            {
                if (Camera.main == null) return;
                PegarA(Camera.main.transform);
            }

            // La frase se desvanece; el aviso de turno queda mientras importe.
            bool frase = visible && Time.time < hastaFrase && linea2.text.Length > 0;
            alfaFrase = Mathf.MoveTowards(alfaFrase, frase ? 1f : 0f, Time.deltaTime * 2.5f);
            linea2.alpha = alfaFrase;
            linea2.gameObject.SetActive(alfaFrase > 0.01f);
            bool aviso = visible && (estado is "escuchando" or "pensando" or "sin servidor" or "sin micrófono");
            grupo.alpha = Mathf.MoveTowards(grupo.alpha, (frase || aviso) ? 1f : 0f, Time.deltaTime * 3f);
        }

        void Construir()
        {
            if (construido) return;
            construido = true;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 500;
            gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;
            grupo = gameObject.AddComponent<CanvasGroup>();
            grupo.alpha = 0; grupo.interactable = grupo.blocksRaycasts = false;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(ancho, 140);
            rt.localScale = Vector3.one * escala;

            var f = new GameObject("Fondo", typeof(RectTransform));
            var frt = (RectTransform)f.transform;
            frt.SetParent(transform, false);
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
            frt.sizeDelta = new Vector2(ancho, 0);
            fondo = f.AddComponent<Image>();
            fondo.color = new Color(0f, 0f, 0f, 0.6f);
            fondo.raycastTarget = false;
            fondo.material = EncimaDeTodo(new Material(Canvas.GetDefaultCanvasMaterial()));
            var layout = f.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 14, 16);
            layout.spacing = 4;
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            f.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            linea1 = Texto("Quien", frt, 28, new Color(0.96f, 0.76f, 0.30f));
            linea2 = Texto("Frase", frt, 38, Color.white);
        }

        /// <summary>Sin prueba de profundidad: nada del mundo lo tapa.</summary>
        static Material EncimaDeTodo(Material m)
        {
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = 4000;
            return m;
        }

        static TextMeshProUGUI Texto(string nombre, RectTransform padre, float tam, Color color)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.transform.SetParent(padre, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = tam; t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            if (t.font != null) t.fontSharedMaterial = EncimaDeTodo(new Material(t.font.material));
            return t;
        }
    }
}
