// Herramienta de desarrollo: mide la casa y saca capturas para planificar la escena.
// unity run ... -- -executeMethod QuienToca.EditorTools.Relevamiento.Run -relevamientoOut <carpeta>
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QuienToca.EditorTools
{
    public static class Relevamiento
    {
        public static void Run()
        {
            string outDir = Arg("-relevamientoOut") ?? "Logs/relevamiento";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FurnishedCabin/Prefabs/PFB_Building_Full.prefab");
            var casa = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var sb = new StringBuilder();
            var b = Bounds(casa);
            sb.AppendLine($"CASA bounds center={b.center} size={b.size}");

            foreach (Transform t in casa.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                bool interesa = t.parent == casa.transform || n.Contains("Door") || n.Contains("door")
                                || n.StartsWith("PFB_") || t.GetComponent<Light>() != null;
                if (!interesa) continue;
                var r = t.GetComponentsInChildren<Renderer>();
                string bb = r.Length > 0 ? $" bounds c={Bounds(t.gameObject).center} s={Bounds(t.gameObject).size}" : "";
                var comps = string.Join(",", t.GetComponents<Component>().Select(c => c == null ? "MISSING" : c.GetType().Name));
                sb.AppendLine($"{Ruta(t, casa.transform)} pos={t.position} rot={t.eulerAngles}{bb} [{comps}]");
            }
            File.WriteAllText(Path.Combine(outDir, "casa.txt"), sb.ToString());

            // Luz neutra para las capturas.
            var sol = new GameObject("Sol").AddComponent<Light>();
            sol.type = LightType.Directional; sol.intensity = 1.2f;
            sol.transform.rotation = Quaternion.Euler(60, 30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.6f);

            // Planta: ocultar techos (lo que esté por encima de 2.6 m sobre el piso).
            float piso = b.min.y;
            var techos = casa.GetComponentsInChildren<Renderer>().Where(r => r.bounds.min.y > piso + 2.3f).ToList();
            foreach (var r in techos) r.enabled = false;
            Captura(outDir, "planta.png", b.center + Vector3.up * 30, Quaternion.Euler(90, 0, 0), true, Mathf.Max(b.size.x, b.size.z) * 0.55f);
            foreach (var r in techos) r.enabled = true;

            Captura(outDir, "frente.png", b.center + new Vector3(0, 4, -b.size.z), Quaternion.Euler(15, 0, 0), false, 0);
            Captura(outDir, "fondo.png", b.center + new Vector3(0, 4, b.size.z), Quaternion.Euler(15, 180, 0), false, 0);
            Captura(outDir, "izq.png", b.center + new Vector3(-b.size.x, 4, 0), Quaternion.Euler(15, 90, 0), false, 0);
            Captura(outDir, "der.png", b.center + new Vector3(b.size.x, 4, 0), Quaternion.Euler(15, -90, 0), false, 0);
            Debug.Log($"[QuienToca] Relevamiento escrito en {Path.GetFullPath(outDir)}");
        }

        public static void Captura(string dir, string nombre, Vector3 pos, Quaternion rot, bool orto, float tam)
        {
            var go = new GameObject("CamCaptura");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.orthographic = orto; cam.orthographicSize = tam;
            cam.fieldOfView = 60; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            var rt = new RenderTexture(1280, 960, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, nombre), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
        }

        public static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static string Ruta(Transform t, Transform raiz) => t == raiz ? t.name : Ruta(t.parent, raiz) + "/" + t.name;

        public static string Arg(string nombre)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, nombre);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}
