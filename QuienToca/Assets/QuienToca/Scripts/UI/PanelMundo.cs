using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace QuienToca
{
    /// <summary>
    /// Panel flotante en el mundo (canvas World Space) con título, texto y botones.
    /// Se arma por código para no depender de prefabs de UI. Se apunta con el rayo del control
    /// o se toca con el dedo (poke), gracias al TrackedDeviceGraphicRaycaster.
    /// El alto se ajusta solo al contenido (el texto nunca se sale del cuadro) y el panel puede
    /// teñirse de verde (bien) o de rojo (mal) para que el resultado se lea de un vistazo.
    /// </summary>
    public class PanelMundo : MonoBehaviour
    {
        public enum Tono { Normal, Bien, Mal }

        [SerializeField] Vector2 tamano = new(900, 560); // x: ancho fijo; y: alto mínimo (crece con el texto)
        [SerializeField] float escala = 0.001f; // 1 px = 1 mm
        [SerializeField] bool mirarAlUsuario = true;

        TextMeshProUGUI titulo, cuerpo;
        RectTransform fondo, filaBotones;
        Image imgFondo;
        Outline borde;
        CanvasGroup grupo;
        readonly List<GameObject> botones = new();
        Transform cabeza;

        static readonly Color Acento = new(0.96f, 0.76f, 0.30f);
        static readonly Color ColorBoton = new(0.20f, 0.22f, 0.27f, 1f);
        static readonly (Color fondo, Color borde, Color titulo)[] Tonos =
        {
            (new Color(0.08f, 0.09f, 0.11f, 0.92f), new Color(0, 0, 0, 0), Acento),                                   // Normal
            (new Color(0.05f, 0.17f, 0.09f, 0.94f), new Color(0.30f, 0.85f, 0.45f), new Color(0.45f, 0.95f, 0.55f)), // Bien
            (new Color(0.22f, 0.05f, 0.06f, 0.94f), new Color(0.95f, 0.28f, 0.28f), new Color(1f, 0.45f, 0.42f)),    // Mal
        };

        void Awake() => Construir();

        void Construir()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2;
            gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            grupo = gameObject.AddComponent<CanvasGroup>();
            var rt = (RectTransform)transform;
            rt.sizeDelta = tamano;
            rt.localScale = Vector3.one * escala;

            // Fondo centrado con ancho fijo y alto según el contenido.
            fondo = Hijo("Fondo", transform);
            fondo.anchorMin = fondo.anchorMax = fondo.pivot = new Vector2(0.5f, 0.5f);
            fondo.sizeDelta = new Vector2(tamano.x, tamano.y);
            imgFondo = fondo.gameObject.AddComponent<Image>();
            borde = fondo.gameObject.AddComponent<Outline>();
            borde.effectDistance = new Vector2(6, -6);

            var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(44, 44, 36, 36);
            layout.spacing = 20;
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            var ajuste = fondo.gameObject.AddComponent<ContentSizeFitter>();
            ajuste.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fondo.gameObject.AddComponent<LayoutElement>().minHeight = tamano.y * 0.5f;

            titulo = Texto("Titulo", fondo, 44, FontStyles.Bold, Acento);
            cuerpo = Texto("Cuerpo", fondo, 32, FontStyles.Normal, Color.white);
            cuerpo.lineSpacing = 4;

            filaBotones = Hijo("Botones", fondo);
            var h = filaBotones.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 20; h.childForceExpandWidth = true; h.childControlWidth = true; h.childControlHeight = true;
            filaBotones.gameObject.AddComponent<LayoutElement>().preferredHeight = 100;

            AplicarTono(Tono.Normal);
            Ocultar();
        }

        public void Mostrar(string tituloTxt, string cuerpoTxt, params (string texto, Action accion)[] acciones)
            => Mostrar(Tono.Normal, tituloTxt, cuerpoTxt, acciones);

        public void Mostrar(Tono tono, string tituloTxt, string cuerpoTxt, params (string texto, Action accion)[] acciones)
        {
            AplicarTono(tono);
            titulo.text = tituloTxt;
            titulo.gameObject.SetActive(!string.IsNullOrEmpty(tituloTxt));
            cuerpo.text = cuerpoTxt;
            cuerpo.gameObject.SetActive(!string.IsNullOrEmpty(cuerpoTxt));
            // Destroy recién actúa al final del cuadro: se ocultan ya para que no convivan con los nuevos.
            foreach (var b in botones) { b.SetActive(false); Destroy(b); }
            botones.Clear();
            foreach (var (texto, accion) in acciones) botones.Add(Boton(texto, accion));
            filaBotones.gameObject.SetActive(acciones.Length > 0);
            grupo.alpha = 1; grupo.interactable = grupo.blocksRaycasts = true;
            gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(fondo); // alto correcto desde el primer cuadro
        }

        /// <summary>Alto actual del cuadro, en metros (para ubicar cosas arriba o abajo).</summary>
        public float AltoMundo => fondo.rect.height * transform.lossyScale.y;

        /// <summary>Un "golpe" de escala: el panel late para llamar la atención.</summary>
        public void Latir() { StopAllCoroutines(); StartCoroutine(Latido()); }

        System.Collections.IEnumerator Latido()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                fondo.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            fondo.localScale = Vector3.one;
        }

        public void Ocultar()
        {
            grupo.alpha = 0; grupo.interactable = grupo.blocksRaycasts = false;
        }

        void AplicarTono(Tono tono)
        {
            var (f, b, t) = Tonos[(int)tono];
            imgFondo.color = f;
            borde.effectColor = b;
            borde.enabled = tono != Tono.Normal;
            titulo.color = t;
        }

        void LateUpdate()
        {
            if (!mirarAlUsuario || grupo.alpha == 0) return;
            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza == null) return;
            var dir = transform.position - cabeza.position; dir.y = 0;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
        }

        GameObject Boton(string texto, Action accion)
        {
            var rt = Hijo("Boton_" + texto, filaBotones);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = ColorBoton;
            var btn = rt.gameObject.AddComponent<Button>();
            var colores = btn.colors;
            colores.highlightedColor = new Color(0.35f, 0.38f, 0.45f);
            colores.pressedColor = Acento;
            btn.colors = colores;
            btn.onClick.AddListener(() => { Haptica.Pulso(0.25f, 0.05f); accion?.Invoke(); });
            var t = Texto("Texto", rt, 32, FontStyles.Bold, Color.white);
            t.text = texto;
            t.alignment = TextAlignmentOptions.Center;
            // Etiquetas largas ("Cerrarle la puerta") se achican en vez de salirse del botón.
            t.enableAutoSizing = true; t.fontSizeMin = 20; t.fontSizeMax = 32;
            t.margin = new Vector4(12, 6, 12, 6);
            Estirar((RectTransform)t.transform);
            return rt.gameObject;
        }

        static TextMeshProUGUI Texto(string nombre, Transform padre, float tam, FontStyles estilo, Color color)
        {
            var rt = Hijo(nombre, padre);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = tam; t.fontStyle = estilo; t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static RectTransform Hijo(string nombre, Transform padre)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.layer = padre.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            return rt;
        }

        static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
