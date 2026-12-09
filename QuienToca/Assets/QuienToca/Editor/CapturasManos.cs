// Herramienta de desarrollo: fotos de las manos tal como las arma Manos.cs, para ajustar su pose sin visor.
//  - PC: las dos manos colgadas de la cámara (abiertas y con la derecha cerrada).
//  - Quest: la mano derecha sobre un control de mentira, con el modelo del control a la vista para comparar.
// unity run ... -- -executeMethod QuienToca.EditorTools.CapturasManos.Run -capturasOut <carpeta>
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QuienToca.EditorTools
{
    public static class CapturasManos
    {
        public static void Run()
        {
            string dir = Relevamiento.Arg("-capturasOut") ?? "Logs/capturas";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/QuienToca/Scenes/Casa.unity");
            var rig = Object.FindFirstObjectByType<Manos>();
            var so = new SerializedObject(rig);
            var izqP = (GameObject)so.FindProperty("modeloIzquierda").objectReferenceValue;
            var derP = (GameObject)so.FindProperty("modeloDerecha").objectReferenceValue;
            var piel = (Material)so.FindProperty("piel").objectReferenceValue;
            Vector3 V(string n) => so.FindProperty(n).vector3Value;

            // Cámara como en ModoPC: sentado, mirando un poco hacia abajo.
            var cam = new GameObject("CamPC").transform;
            cam.SetPositionAndRotation(rig.transform.position + Vector3.up * 1.15f, rig.transform.rotation * Quaternion.Euler(12, 0, 0));
            var der = Manos.Crear(derP, piel, true, cam, V("posEnCamara"), V("rotEnCamara"));
            var izq = Manos.Crear(izqP, piel, false, cam, new Vector3(-V("posEnCamara").x, V("posEnCamara").y, V("posEnCamara").z), V("rotEnCamara"));
            der.Posar(0.3f, 0.3f); izq.Posar(0.3f, 0.3f);
            for (int i = 0; i < 3; i++) Foto(dir, "_calentamiento.png", cam, 60);
            File.Delete(Path.Combine(dir, "_calentamiento.png"));
            Foto(dir, "m1_pc_abiertas.png", cam, 60);
            der.Posar(0.9f, 0.9f);
            Foto(dir, "m2_pc_derecha_cerrada.png", cam, 60);
            Object.DestroyImmediate(cam.gameObject);

            // Quest: control de mentira delante de una cámara, de costado y de frente.
            var control = new GameObject("ControlFalso").transform;
            control.SetPositionAndRotation(new Vector3(0, 50, 0), Quaternion.identity);
            var modeloControl = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.6.0/Starter Assets/Prefabs/Controllers/XR Controller Right.prefab");
            if (modeloControl != null) Object.Instantiate(modeloControl, control);
            var enControl = Manos.Crear(derP, piel, true, control, V("posEnControl"), V("rotEnControl"));
            enControl.Posar(0.75f, 0.6f);
            var ojo = new GameObject("CamQuest").transform;
            void Desde(string nombre, Vector3 dirCam)
            {
                ojo.position = control.position + dirCam.normalized * 0.45f;
                ojo.rotation = Quaternion.LookRotation(control.position - ojo.position);
                Foto(dir, nombre, ojo, 50);
            }
            Desde("m3_quest_costado_derecho.png", new Vector3(1, 0.3f, 0));
            Desde("m4_quest_costado_izquierdo.png", new Vector3(-1, 0.3f, 0));
            Desde("m5_quest_desde_atras.png", new Vector3(0.2f, 0.5f, -1));
            Debug.Log("[CapturasManos] listo en " + dir);
        }

        static void Foto(string dir, string nombre, Transform pose, float fov)
        {
            var go = new GameObject("CamCaptura");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.01f; cam.farClipPlane = 200;
            cam.clearFlags = CameraClearFlags.Skybox;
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
    }
}
