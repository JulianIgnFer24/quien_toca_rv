// Herramienta de desarrollo: abre la escena de la casa y saca capturas desde puntos clave,
// para revisar la escena sin visor. Pone un visitante de prueba en el porche.
// unity run ... -- -executeMethod QuienToca.EditorTools.CapturasEscena.Run -capturasOut <carpeta>
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QuienToca.EditorTools
{
    public static class CapturasEscena
    {
        public static void Run()
        {
            string dir = Relevamiento.Arg("-capturasOut") ?? "Logs/capturas";
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/QuienToca/Scenes/Casa.unity");

            // Visitante de prueba en el porche, posado con la animación "Esperar".
            var lugar = GameObject.Find("Visitante/Lugar").transform;
            var caso = AssetDatabase.LoadAssetAtPath<CasoEncuentro>("Assets/QuienToca/Casos/01_TecnicoGas.asset");
            var avatar = (GameObject)Object.Instantiate(caso.avatar, lugar.position, lugar.rotation);
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/Rocketbox/Animations/all_animations_max_motextr_static/m_idle_waiting_01.max.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            clip.SampleAnimation(avatar, 0.5f);

            var puerta = Object.FindFirstObjectByType<PuertaEntrada>();
            var hoja = (Transform)new SerializedObject(puerta).FindProperty("hoja").objectReferenceValue;
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig != null) rig.SetActive(false);

            var ojo = new Vector3(-1.3f, 1.65f, 2.4f);
            var puertaPos = new Vector3(-1.86f, 1.3f, 5.34f);
            // El primer render tras abrir la escena sale incompleto (shaders/sondas todavía cargando).
            for (int i = 0; i < 3; i++) Foto(dir, "_calentamiento.png", ojo, Quaternion.LookRotation(puertaPos - ojo), 70);
            File.Delete(Path.Combine(dir, "_calentamiento.png"));
            Foto(dir, "01_jugador_hacia_puerta.png", ojo, Quaternion.LookRotation(puertaPos - ojo), 70);

            var tel = Object.FindFirstObjectByType<Telefono>().transform;
            var ojoTel = tel.position + tel.forward * 0.7f + Vector3.up * 0.55f;
            Foto(dir, "02_telefono.png", ojoTel, Quaternion.LookRotation(tel.position - ojoTel), 50);

            var lente = GameObject.Find("Lente").transform;
            var ojoMir = lente.position - Vector3.forward * 0.25f;
            Foto(dir, "03_mirilla_desde_adentro.png", ojoMir, Quaternion.LookRotation(lente.position - ojoMir), 50);

            var camMirilla = GameObject.Find("CamaraMirilla").GetComponent<Camera>();
            Foto(dir, "04_vista_por_la_mirilla.png", camMirilla.transform.position, camMirilla.transform.rotation, camMirilla.fieldOfView);

            var ojoPorche = new Vector3(-1.2f, 1.7f, 9.5f);
            Foto(dir, "05_porche_desde_afuera.png", ojoPorche, Quaternion.LookRotation(new Vector3(-1.7f, 1.2f, 5.5f) - ojoPorche), 60);

            hoja.localRotation *= Quaternion.Euler(0, -80, 0);
            Foto(dir, "06_puerta_abierta.png", ojo, Quaternion.LookRotation(puertaPos - ojo), 70);

            // Si lo dejan pasar: el visitante termina en el punto "Adentro", mirando al usuario.
            var adentro = GameObject.Find("Visitante/Adentro").transform;
            var haciaUsuario = ojo - adentro.position; haciaUsuario.y = 0;
            avatar.transform.SetPositionAndRotation(adentro.position, Quaternion.LookRotation(haciaUsuario));
            clip.SampleAnimation(avatar, 0.5f);
            Foto(dir, "10_visitante_adentro.png", ojo + new Vector3(0.3f, 0, -0.6f),
                Quaternion.LookRotation(adentro.position + Vector3.up * 1.2f - (ojo + new Vector3(0.3f, 0, -0.6f))), 70);
            avatar.transform.SetPositionAndRotation(lugar.position, lugar.rotation);
            clip.SampleAnimation(avatar, 0.5f);

            // Paneles: en modo edición no corre Awake, así que se arman a mano para la foto.
            hoja.localRotation *= Quaternion.Euler(0, 80, 0);
            var construir = typeof(PanelMundo).GetMethod("Construir", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            PanelMundo P(string n) { var p = GameObject.Find("UI/" + n).GetComponent<PanelMundo>(); construir.Invoke(p, null); return p; }
            var info = P("PanelInfo");
            info.Mostrar("¿Quién toca?", "Vivís solo. Hoy van a tocar el timbre y sonar el teléfono.\n\nMirá por la mirilla, hablá con quien sea y decidí: ¿le abrís? ¿le das tus datos?", ("Empezar", null));
            Foto(dir, "08_panel_inicio.png", ojo + Vector3.back * 0.2f, Quaternion.identity, 70);
            info.Ocultar();

            var dec = P("PanelDecision"); var sub = P("Subtitulos");
            var aP = GameObject.Find("Anclas/AnclaPuerta").transform; var aS = GameObject.Find("Anclas/AnclaSubtitulosPuerta").transform;
            dec.transform.SetPositionAndRotation(aP.position, aP.rotation);
            sub.transform.SetPositionAndRotation(aS.position, aS.rotation);
            dec.Mostrar("Tocan el timbre", "Podés mirar por la mirilla y hablar a través de la puerta.", ("Abrir la puerta", null), ("No abrir", null));
            sub.Mostrar("Técnico de gas", caso.primeraFrase);
            Foto(dir, "09_paneles_puerta.png", ojo, Quaternion.LookRotation(puertaPos + Vector3.right * 0.6f + Vector3.up * 0.2f - ojo), 75);

            // Arranque: sentado en el sillón, con el panel del tutorial y la nota sobre la mesa.
            info.Ocultar(); dec.Ocultar(); sub.Ocultar();
            var rigT = rig.transform;
            var anclaTut = GameObject.Find("Anclas/AnclaTutorial").transform;
            info.transform.SetPositionAndRotation(anclaTut.position, anclaTut.rotation);
            info.Mostrar("¿Quién toca?", "Sos una persona mayor que vive sola. Hoy, desde tu casa, vas a recibir visitas y llamadas.\n\nAlgunas personas son quienes dicen ser. Otras van a intentar engañarte.", ("Repetir", null), ("Siguiente", null));
            var ojoSentado = rigT.position + Vector3.up * 1.15f;
            Foto(dir, "11_sillon_tutorial.png", ojoSentado, rigT.rotation * Quaternion.Euler(12, 0, 0), 80);
            info.Ocultar();
            var notaT = GameObject.Find("NotaDelDia").transform;
            Foto(dir, "12_nota_desde_el_sillon.png", ojoSentado, Quaternion.LookRotation(notaT.position - ojoSentado), 45);
            var ojoNota = notaT.position + Vector3.up * 0.32f - rigT.forward * 0.12f;
            Foto(dir, "13_nota_de_cerca.png", ojoNota, Quaternion.LookRotation(notaT.position - ojoNota, rigT.forward), 45);

            // Modo lectura: misma pose que NotaLegible.PoseDeLectura (35 cm delante, 4 cm bajo los ojos, de frente).
            var adelante = Vector3.ProjectOnPlane(rigT.forward, Vector3.up).normalized;
            var posLectura = ojoSentado + adelante * 0.35f + Vector3.down * 0.04f;
            var haciaOjos = (ojoSentado - posLectura).normalized;
            notaT.SetPositionAndRotation(posLectura, Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, haciaOjos).normalized, haciaOjos));
            Foto(dir, "14_nota_leyendo.png", ojoSentado, Quaternion.LookRotation(adelante), 90);

            // Robo: el ladrón frente a la tele, agarrándola, visto desde el sillón.
            var roboTele = GameObject.Find("Visitante/RoboTele").transform;
            var tv = GameObject.Find("Casa").GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_TV");
            var haciaTv = tv.position - roboTele.position; haciaTv.y = 0;
            avatar.transform.SetPositionAndRotation(roboTele.position, Quaternion.LookRotation(haciaTv));
            var take = AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/Rocketbox/Animations/all_animations_max_motextr_static/m_documents_take.max.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            take.SampleAnimation(avatar, take.length * 0.5f);
            Foto(dir, "17_robo_tele.png", ojoSentado, Quaternion.LookRotation(roboTele.position + Vector3.up * 1.0f - ojoSentado), 75);
            avatar.transform.SetPositionAndRotation(lugar.position, lugar.rotation);
            clip.SampleAnimation(avatar, 0.5f);

            // Marcadores "¡Suena!" (en edición quedan quietos; en el juego laten y el cartel mira al usuario).
            var mTel = GameObject.Find("MarcadorTelefono").transform;
            var ojoMT = mTel.position + new Vector3(1.6f, 0.1f, -1.6f);
            Foto(dir, "15_marcador_telefono.png", ojoMT, Quaternion.LookRotation(mTel.position + Vector3.down * 0.25f - ojoMT), 60);
            var mPu = GameObject.Find("MarcadorPuerta").transform;
            Foto(dir, "16_marcador_puerta.png", ojo, Quaternion.LookRotation(mPu.position + Vector3.down * 0.5f - ojo), 70);

            var ojoLiving = new Vector3(2.8f, 1.7f, 4.6f);
            Foto(dir, "07_living.png", ojoLiving, Quaternion.LookRotation(new Vector3(-2f, 0.8f, -0.5f) - ojoLiving), 80);
            Debug.Log($"[QuienToca] Capturas en {Path.GetFullPath(dir)}");
        }

        static void Foto(string dir, string nombre, Vector3 pos, Quaternion rot, float fov)
        {
            var go = new GameObject("CamCaptura");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 200;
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
