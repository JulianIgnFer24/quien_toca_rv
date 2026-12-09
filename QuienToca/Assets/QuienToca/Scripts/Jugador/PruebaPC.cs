#if DEVELOPMENT_BUILD
// Prueba automática del modo PC. Solo existe en builds de desarrollo y solo corre con el argumento
// -pruebaPC <carpeta>: simula mouse y teclado, recorre el principio del tutorial, saca capturas y sale.
// Cada paso deja una línea "[PruebaPC] OK/FALLA ..." en el Player.log.
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace QuienToca
{
    public class PruebaPC : MonoBehaviour
    {
        string dir;
        int fallas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-pruebaPC");
            if (i < 0) return;
            var go = new GameObject("PruebaPC");
            var p = go.AddComponent<PruebaPC>();
            p.dir = i + 1 < args.Length ? args[i + 1] : "pruebaPC";
            Directory.CreateDirectory(p.dir);
        }

        void Comprobar(bool ok, string que)
        {
            if (!ok) fallas++;
            Debug.Log($"[PruebaPC] {(ok ? "OK" : "FALLA")} {que}");
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(3f);
            var pc = FindAnyObjectByType<ModoPC>();
            Comprobar(ModoPC.Activo && pc != null && pc.enabled, "el modo PC se activó solo (sin visor)");
            Comprobar(GameObject.Find("Mano derecha") != null && GameObject.Find("Mano izquierda") != null, "hay dos manos");
            var ctrl = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name is "Left Controller" or "Right Controller");
            Comprobar(ctrl.All(t => !t.gameObject.activeInHierarchy), "los controles del Quest están apagados");

            Cursor.lockState = CursorLockMode.Locked;
            yield return Captura("p1_inicio.png");

            // 1) Clic en "Siguiente" del primer paso del tutorial.
            string titulo0 = TituloPanel();
            yield return ClicEn(BotonCon("Siguiente"));
            yield return new WaitForSeconds(0.5f);
            Comprobar(TituloPanel() != titulo0, $"el clic en un botón avanza el tutorial ({titulo0} → {TituloPanel()})");

            // 2) Clic en la nota: se pone a leer.
            var nota = FindAnyObjectByType<NotaLegible>();
            yield return ClicEn(nota.transform);
            yield return new WaitForSeconds(0.8f);
            Comprobar(nota.Leyendo, "un clic en la nota la pone frente a los ojos");
            yield return Captura("p2_leyendo_nota.png");

            // 3) Otro clic la deja y el tutorial sigue solo.
            yield return Clic();
            yield return new WaitForSeconds(2.2f);
            Comprobar(!nota.Leyendo, "otro clic deja la nota");
            Comprobar(TituloPanel() == "Cómo moverte", $"el tutorial pasó a \"Cómo moverte\" ({TituloPanel()})");
            yield return Captura("p3_como_moverte.png");

            // 4) W durante un segundo: camina (y se levanta del sillón).
            var cuerpo = pc.transform;
            var antes = cuerpo.position;
            var camY = Camera.main.transform.position.y;
            Teclado(Key.W, true);
            yield return new WaitForSeconds(1f);
            Teclado(Key.W, false);
            yield return new WaitForSeconds(0.6f);
            float avance = Vector3.ProjectOnPlane(cuerpo.position - antes, Vector3.up).magnitude;
            Comprobar(avance > 0.5f, $"con W camina ({avance:0.00} m)");
            Comprobar(Camera.main.transform.position.y > camY + 0.2f, "al caminar se levanta del sillón");

            // 5) Mouse: girar la vista.
            var rot = cuerpo.rotation;
            for (int i = 0; i < 10; i++) { InputSystem.QueueDeltaStateEvent(Mouse.current.delta, new Vector2(40, 0)); yield return null; }
            Comprobar(Quaternion.Angle(rot, cuerpo.rotation) > 5f, $"el mouse gira la vista ({Quaternion.Angle(rot, cuerpo.rotation):0}°)");

            // 6) Picaporte: clic y se abre la puerta.
            var puerta = FindAnyObjectByType<PuertaEntrada>();
            var picaporte = puerta.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>(true).FirstOrDefault();
            if (picaporte != null)
            {
                pc.transform.position = picaporte.transform.position + (Camera.main.transform.position - picaporte.transform.position).normalized * 1.2f - Vector3.up * 1.2f;
                yield return new WaitForSeconds(0.3f);
                yield return ClicEn(picaporte.transform);
                yield return new WaitForSeconds(1.2f);
                Comprobar(puerta.Abierta, "un clic en el picaporte abre la puerta");
                yield return Captura("p4_puerta.png");
            }

            Debug.Log($"[PruebaPC] FIN: {fallas} fallas");
            Application.Quit(fallas == 0 ? 0 : 1);
        }

        static string TituloPanel()
        {
            var t = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None)
                .FirstOrDefault(x => x.isActiveAndEnabled && x.name == "Titulo" && !string.IsNullOrEmpty(x.text));
            return t != null ? t.text : "";
        }

        static Transform BotonCon(string texto) =>
            FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None)
                .FirstOrDefault(x => x.isActiveAndEnabled && x.text == texto)?.transform;

        IEnumerator ClicEn(Transform t)
        {
            if (t == null) { Comprobar(false, "no encontré a qué hacerle clic"); yield break; }
            var punto = t is RectTransform rt ? rt.TransformPoint(rt.rect.center) : t.GetComponentInChildren<Renderer>()?.bounds.center ?? t.position;
            FindAnyObjectByType<ModoPC>().MirarHacia(punto);
            yield return new WaitForSeconds(0.3f); // que el rayo llegue a apuntarlo
            yield return Clic();
        }

        static IEnumerator Clic()
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, false));
            yield return null; yield return null;
        }

        static void Teclado(Key k, bool apretada) =>
            InputSystem.QueueStateEvent(Keyboard.current, apretada ? new KeyboardState(k) : new KeyboardState());

        IEnumerator Captura(string nombre)
        {
            yield return new WaitForEndOfFrame();
            // Sin el módulo ScreenCapture: se lee la pantalla ya dibujada (incluye la mira y la ayuda).
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, nombre), tex.EncodeToPNG());
            Destroy(tex);
            yield return null;
        }

        void Update() => Cursor.lockState = CursorLockMode.Locked; // sin foco, el sistema lo puede soltar
    }
}
#endif
