using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QuienToca
{
    /// <summary>
    /// Fundido a negro con un texto ("Un rato después…"). Sirve para pasar de tiempo sin que las cosas
    /// cambien "por arte de magia": lo que haya que acomodar se hace con la pantalla en negro.
    /// El velo va pegado a la cámara (en VR es la única forma de cubrir toda la vista).
    /// </summary>
    public class FundidoHUD : MonoBehaviour
    {
        [SerializeField] float segundosFundido = 0.7f;

        CanvasGroup grupo;
        TextMeshProUGUI texto;
        bool armado;

        public bool EnCurso { get; private set; }

        /// <summary>Oscurece, muestra el texto, ejecuta la acción con la pantalla en negro y vuelve.</summary>
        public IEnumerator Transicion(string mensaje, Action enNegro, float segundosTexto = 2.8f)
        {
            if (!Armar()) { enNegro?.Invoke(); yield break; }
            EnCurso = true;
            texto.text = mensaje;
            texto.alpha = 0;
            yield return Alfa(1f);
            enNegro?.Invoke();
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.4f) { texto.alpha = t; yield return null; }
            texto.alpha = 1;
            yield return new WaitForSeconds(segundosTexto);
            for (float t = 1; t > 0f; t -= Time.deltaTime / 0.4f) { texto.alpha = t; yield return null; }
            texto.alpha = 0;
            yield return Alfa(0f);
            EnCurso = false;
        }

        IEnumerator Alfa(float hasta)
        {
            float desde = grupo.alpha;
            for (float t = 0; t < 1f; t += Time.deltaTime / segundosFundido)
            {
                grupo.alpha = Mathf.Lerp(desde, hasta, t);
                yield return null;
            }
            grupo.alpha = hasta;
        }

        bool Armar()
        {
            if (armado) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            // Canvas en el espacio del mundo, hijo de la cámara, a 30 cm y bien grande: tapa toda la vista.
            var go = new GameObject("FundidoNegro", typeof(RectTransform));
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, Mathf.Max(cam.nearClipPlane + 0.05f, 0.3f));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1000;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(3000, 3000);
            rt.localScale = Vector3.one * 0.001f; // 3 x 3 m a 30 cm: sobra
            grupo = go.AddComponent<CanvasGroup>();
            grupo.alpha = 0; grupo.interactable = grupo.blocksRaycasts = false;

            var negro = new GameObject("Negro", typeof(RectTransform)).AddComponent<Image>();
            negro.transform.SetParent(rt, false);
            var nrt = (RectTransform)negro.transform;
            nrt.anchorMin = Vector2.zero; nrt.anchorMax = Vector2.one; nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            negro.color = Color.black; negro.raycastTarget = false;

            texto = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            texto.transform.SetParent(rt, false);
            var trt = (RectTransform)texto.transform;
            trt.sizeDelta = new Vector2(260, 120); // ~26 cm a 30 cm: centrado y legible
            texto.fontSize = 14; texto.alignment = TextAlignmentOptions.Center;
            texto.color = Color.white; texto.textWrappingMode = TextWrappingModes.Normal; texto.raycastTarget = false;
            armado = true;
            return true;
        }
    }
}
