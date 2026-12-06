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
    /// </summary>
    public class PanelMundo : MonoBehaviour
    {
        [SerializeField] Vector2 tamano = new(900, 560);
        [SerializeField] float escala = 0.001f; // 1 px = 1 mm
        [SerializeField] bool mirarAlUsuario = true;

        TextMeshProUGUI titulo, cuerpo;
        RectTransform filaBotones;
        CanvasGroup grupo;
        readonly List<GameObject> botones = new();
        Transform cabeza;

        static readonly Color Fondo = new(0.08f, 0.09f, 0.11f, 0.92f);
        static readonly Color Acento = new(0.96f, 0.76f, 0.30f);
        static readonly Color ColorBoton = new(0.20f, 0.22f, 0.27f, 1f);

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

            var fondo = Hijo("Fondo", transform);
            Estirar(fondo);
            fondo.gameObject.AddComponent<Image>().color = Fondo;

            var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 40, 40);
            layout.spacing = 24;
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false;

            titulo = Texto("Titulo", fondo, 46, FontStyles.Bold, Acento);
            cuerpo = Texto("Cuerpo", fondo, 34, FontStyles.Normal, Color.white);
            cuerpo.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            filaBotones = Hijo("Botones", fondo);
            var h = filaBotones.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24; h.childForceExpandWidth = true; h.childControlWidth = true; h.childControlHeight = true;
            filaBotones.gameObject.AddComponent<LayoutElement>().preferredHeight = 110;

            Ocultar();
        }

        public void Mostrar(string tituloTxt, string cuerpoTxt, params (string texto, Action accion)[] acciones)
        {
            titulo.text = tituloTxt;
            titulo.gameObject.SetActive(!string.IsNullOrEmpty(tituloTxt));
            cuerpo.text = cuerpoTxt;
            // Destroy recién actúa al final del cuadro: se ocultan ya para que no convivan con los nuevos.
            foreach (var b in botones) { b.SetActive(false); Destroy(b); }
            botones.Clear();
            foreach (var (texto, accion) in acciones) botones.Add(Boton(texto, accion));
            filaBotones.gameObject.SetActive(acciones.Length > 0);
            grupo.alpha = 1; grupo.interactable = grupo.blocksRaycasts = true;
            gameObject.SetActive(true);
        }

        public void Ocultar()
        {
            grupo.alpha = 0; grupo.interactable = grupo.blocksRaycasts = false;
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
            var t = Texto("Texto", rt, 34, FontStyles.Bold, Color.white);
            t.text = texto;
            t.alignment = TextAlignmentOptions.Center;
            Estirar((RectTransform)t.transform);
            return rt.gameObject;
        }

        static TextMeshProUGUI Texto(string nombre, Transform padre, float tam, FontStyles estilo, Color color)
        {
            var rt = Hijo(nombre, padre);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = tam; t.fontStyle = estilo; t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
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
