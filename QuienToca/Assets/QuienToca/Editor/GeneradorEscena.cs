// Arma la escena principal (Assets/QuienToca/Scenes/Casa.unity) desde cero.
// Menú: Quien Toca → Generar escena de la casa.
// CLI:  unity run QuienToca -e <Unity> -- -buildTarget Android -executeMethod QuienToca.EditorTools.GeneradorEscena.Run
// Es reproducible: se puede borrar la escena y volver a generarla igual.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace QuienToca.EditorTools
{
    public static class GeneradorEscena
    {
        const string Raiz = "Assets/QuienToca";
        const string RutaEscena = Raiz + "/Scenes/Casa.unity";
        const string Rocketbox = "Assets/ThirdParty/Rocketbox";
        const string Anims = Rocketbox + "/Animations/all_animations_max_motextr_static/";
        const string AnimsXY = Rocketbox + "/Animations/all_animations_max_motextr_xy/";

        static AnimationClip ClipDe(string archivo, string carpeta = Anims)
        {
            var ruta = carpeta + archivo + ".max.fbx";
            // Caminar/correr necesitan "Loop Pose" y el avance sacado como root motion (RocketboxQuestImport); si se importaron
            // antes de ese ajuste, se reimportan.
            if (AssetImporter.GetAtPath(ruta) is ModelImporter imp && (archivo.Contains("walk") || archivo.Contains("run"))
                && (imp.motionNodeName != "Bip01" || imp.clipAnimations.Any(c => !c.loopPose || c.lockRootPositionXZ)))
                AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        }

        const string XriStarter = "Assets/Samples/XR Interaction Toolkit/3.6.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string ManoIzq = "Assets/QuienToca/Manos/LeftHand.fbx", ManoDer = "Assets/QuienToca/Manos/RightHand.fbx";

        // Medidas relevadas de PFB_Building_Full (ver Relevamiento.cs). El frente mira a +Z.
        static readonly Vector3 CentroPuerta = new(-1.86f, 0f, 5.34f);
        const float XHojaDerechaBisagra = -1.02f, XHojaDerechaLibre = -1.86f;
        static readonly Vector3 PosJugador = new(-1.3f, 0f, 2.4f);
        static readonly Vector3 PosMesaTelefono = new(-3.35f, 0f, 4.93f);
        static readonly Vector3 PosVisitante = new(-1.62f, 0f, 6.05f);

        [MenuItem("Quien Toca/Generar escena de la casa")]
        public static void Run()
        {
            AsegurarTmp();
            foreach (var d in new[] { "Scenes", "Casos", "Animacion", "Materiales" })
                Directory.CreateDirectory($"{Raiz}/{d}");

            var casos = CrearCasos();
            var controlador = CrearControladorVisitante();

            var escena = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Camera>().gameObject); // la cámara la trae el XR Origin
            var sol = Object.FindFirstObjectByType<Light>();
            sol.name = "Sol";
            sol.transform.rotation = Quaternion.Euler(42, 150, 0);
            sol.intensity = 1.1f; sol.shadows = LightShadows.Soft; sol.lightmapBakeType = LightmapBakeType.Realtime;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.45f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);

            Suelo();
            var casa = Casa();
            Physics.SyncTransforms();

            var puerta = Puerta(casa);
            var mirilla = MirillaEnPuerta(puerta);
            var telefono = TelefonoEnMesa();
            var visitante = VisitanteEnPorche(controlador, casa, telefono);
            // Ritmo natural de caminar/correr, medido sobre el avatar: el script ajusta la animación a eso.
            // Medido sobre el clip original (antes de sacarle el avance): caminar ~1,0 m/s, correr ~5,8 m/s.
            const float vCaminar = 1.0f, vCorrer = 5.8f;
            ClipDe("m_walk_neutral_01", AnimsXY); ClipDe("m_run_fast_01", AnimsXY); // reimporta si hace falta
            Asignar(visitante, ("velocidadClipCaminar", vCaminar), ("velocidadClipCorrer", vCorrer),
                ("velocidadCorriendo", Mathf.Clamp(vCorrer * 0.9f, 2.8f, 5f)));
            Jugador(casa);
            var (nota, resaltado) = NotaEnLaMesa(casa);
            Sistemas();

            var paneles = new GameObject("UI").transform;
            var panelInfo = Panel("PanelInfo", paneles, new Vector2(900, 620), PosJugador + new Vector3(0, 1.45f, 1.3f));
            var panelDecision = Panel("PanelDecision", paneles, new Vector2(820, 380), Vector3.zero);
            // Subtítulos y fundido van "en la vista" (siguen la cabeza), no anclados al mundo.
            var subtitulos = new GameObject("SubtitulosHUD", typeof(RectTransform)).AddComponent<SubtitulosHUD>();
            subtitulos.transform.SetParent(paneles, false);
            var fundido = new GameObject("FundidoHUD").AddComponent<FundidoHUD>();
            fundido.transform.SetParent(paneles, false);
            var anclas = new GameObject("Anclas").transform;
            var anclaPuerta = Ancla("AnclaPuerta", anclas, new Vector3(-0.45f, 1.35f, 4.85f));
            var anclaTel = Ancla("AnclaTelefono", anclas, PosMesaTelefono + new Vector3(0.35f, 1.3f, -0.35f));

            var conversacion = new GameObject("Conversacion").AddComponent<ConversacionVoz>();
            var gestor = new GameObject("GestorEncuentros").AddComponent<GestorEncuentros>();
            Asignar(gestor, ("casos", casos), ("puerta", puerta), ("mirilla", mirilla), ("telefono", telefono),
                ("visitante", visitante), ("conversacion", conversacion),
                ("panelInfo", panelInfo), ("panelDecision", panelDecision), ("subtitulos", subtitulos),
                ("fundido", fundido), ("anclaPuerta", anclaPuerta), ("anclaTelefono", anclaTel));

            // Tutorial del arranque, con voz en off (servidor de voz, sin LLM).
            var narrador = new GameObject("Narrador").AddComponent<Narrador>();
            var vozNarrador = narrador.gameObject.AddComponent<AudioSource>();
            vozNarrador.playOnAwake = false; vozNarrador.spatialBlend = 0f; // 2D: se oye "en la cabeza"
            Asignar(narrador, ("conversacion", conversacion), ("salida", vozNarrador));
            var anclaTutorial = Ancla("AnclaTutorial", anclas, posSillon + dirSillon * 1.35f + new Vector3(0, 1.3f, 0));
            anclaTutorial.rotation = Quaternion.LookRotation(dirSillon);
            var tutorial = new GameObject("Tutorial").AddComponent<Tutorial>();
            Asignar(tutorial, ("gestor", gestor), ("panel", panelInfo), ("narrador", narrador),
                ("nota", nota), ("ancla", anclaTutorial), ("resaltadoNota", resaltado));
            Asignar(gestor, ("tutorial", tutorial));

            // Cierre del juego: atardecer, resumen animado, estrellas y confeti.
            var final = new GameObject("FinalPartida").AddComponent<FinalPartida>();
            var confeti = Confeti();
            confeti.transform.SetParent(final.transform);
            Asignar(final, ("panel", panelInfo), ("narrador", narrador), ("fundido", fundido), ("confeti", confeti));
            Asignar(gestor, ("final", final));

            EditorSceneManager.SaveScene(escena, RutaEscena);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(RutaEscena, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[QuienToca] Escena generada: {RutaEscena}");
        }

        // ───────────────────────── Casa ─────────────────────────

        static void Suelo()
        {
            var suelo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            suelo.name = "Suelo";
            suelo.transform.position = new Vector3(0, -0.02f, 0);
            suelo.transform.localScale = new Vector3(8, 1, 8);
            suelo.GetComponent<Renderer>().sharedMaterial = Material("Pasto", new Color(0.29f, 0.38f, 0.2f), 0.1f);
            GameObjectUtility.SetStaticEditorFlags(suelo, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        }

        static GameObject Casa()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FurnishedCabin/Prefabs/PFB_Building_Full.prefab");
            var casa = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            casa.name = "Casa";
            PrefabUtility.UnpackPrefabInstance(casa, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Los scripts del asset usan el Input Manager viejo (desactivado en este proyecto).
            foreach (var c in casa.GetComponentsInChildren<MonoBehaviour>(true)
                         .Where(m => m != null && (m.GetType().Name == "MoveObjectController" || m.GetType().Name == "MoveableObject")))
                Object.DestroyImmediate(c);

            // Puerta doble de entrada: la animamos nosotros.
            var doble = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_DoorDouble");
            if (doble.TryGetComponent<Animator>(out var a)) Object.DestroyImmediate(a);
            if (doble.TryGetComponent<BoxCollider>(out var trigger) && trigger.isTrigger) Object.DestroyImmediate(trigger);

            // Todo lo que no se mueve va estático (batching y, si se hornea, lightmaps).
            foreach (var r in casa.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool seMueve = r.GetComponentInParent<Animator>() != null || r.transform.IsChildOf(doble)
                               || r.GetComponentsInParent<Transform>(true).Any(t => t.name == "PFB_TV"); // se la roban
                if (!seMueve)
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                        StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            // Luces del techo: en Quest solo unas pocas en tiempo real; el resto queda para hornear.
            string[] enVivo = { "PFB_LightCover (8)", "PFB_LightCover (3)", "PFB_LightCover (2)" }; // living, comedor, cocina
            foreach (var l in casa.GetComponentsInChildren<Light>(true))
            {
                bool vivo = enVivo.Contains(l.transform.parent.name);
                l.lightmapBakeType = vivo ? LightmapBakeType.Mixed : LightmapBakeType.Baked;
                l.shadows = LightShadows.None;
                l.intensity = vivo ? 1.4f : 1.0f;
                l.range = 6f;
                l.color = new Color(1f, 0.9f, 0.78f);
            }
            return casa;
        }

        static PuertaEntrada Puerta(GameObject casa)
        {
            var doble = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_DoorDouble");
            var hoja = doble.GetComponentsInChildren<Transform>(true).First(t => t.name == "rightDoor");
            var puertaGo = doble.gameObject;
            var puerta = puertaGo.AddComponent<PuertaEntrada>();

            // La malla de la hoja derecha tiene una sola cara (la de afuera): desde adentro no se veía.
            var rHoja = hoja.GetComponent<MeshRenderer>();
            string rutaDobleCara = $"{Raiz}/Materiales/PuertaDobleCara.mat";
            var dobleCara = AssetDatabase.LoadAssetAtPath<Material>(rutaDobleCara);
            if (dobleCara == null)
            {
                dobleCara = new Material(rHoja.sharedMaterial);
                AssetDatabase.CreateAsset(dobleCara, rutaDobleCara);
            }
            dobleCara.SetFloat("_Cull", (float)CullMode.Off);
            dobleCara.doubleSidedGI = true;
            EditorUtility.SetDirty(dobleCara);
            rHoja.sharedMaterial = dobleCara;

            // Zona de agarre sobre la manija original de la hoja derecha (los dos lados de la puerta).
            float y = PisoEn(new Vector3(-1.4f, 0, 4.9f)) + 1.0f;
            var pic = new GameObject("Picaporte");
            pic.transform.SetParent(hoja, false);
            pic.transform.position = new Vector3(XHojaDerechaLibre + 0.13f, y + 0.08f, CentroPuerta.z);
            var col = pic.AddComponent<BoxCollider>();
            col.size = new Vector3(0.22f, 0.3f, 0.34f);
            var interactuable = pic.AddComponent<XRSimpleInteractable>();

            var timbre = new GameObject("Timbre").AddComponent<AudioSource>();
            timbre.transform.position = new Vector3(CentroPuerta.x, y + 1.2f, CentroPuerta.z - 0.2f);
            Audio3D(timbre, 1f, 15f);

            // Marcador "¡Suena!" del lado de adentro, arriba de la puerta.
            var marcaPuerta = CrearMarcador("MarcadorPuerta", new Vector3(CentroPuerta.x, y + 1.25f, CentroPuerta.z - 0.35f), "¡Tocan el timbre!");
            Asignar(puerta, ("hoja", hoja), ("picaporte", interactuable), ("fuenteTimbre", timbre), ("marcador", marcaPuerta));
            return puerta;
        }

        static Mirilla MirillaEnPuerta(PuertaEntrada puerta)
        {
            var hoja = (Transform)new SerializedObject(puerta).FindProperty("hoja").objectReferenceValue;
            float y = PisoEn(new Vector3(-1.4f, 0, 4.9f)) + 1.55f;
            float x = -1.44f;
            var raiz = new GameObject("Mirilla").transform;
            raiz.SetParent(hoja, false);
            raiz.position = new Vector3(x, y, CentroPuerta.z);

            var aro = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(aro.GetComponent<Collider>());
            aro.name = "Aro";
            aro.transform.SetParent(raiz, false);
            aro.transform.localRotation = Quaternion.Euler(90, 0, 0);
            aro.transform.localScale = new Vector3(0.06f, 0.075f, 0.06f);
            aro.GetComponent<Renderer>().sharedMaterial = Material("Bronce", new Color(0.72f, 0.55f, 0.28f), 0.75f, 0.9f);

            // Disco (cilindro chato): la tapa tiene UV plano, así la imagen queda redonda como el aro.
            var lente = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(lente.GetComponent<Collider>());
            lente.name = "Lente";
            lente.transform.SetParent(raiz, false);
            lente.transform.localPosition = new Vector3(0, 0, -0.076f); // apenas por delante del aro
            lente.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            lente.transform.localScale = new Vector3(0.042f, 0.0005f, 0.042f);
            string rutaLente = $"{Raiz}/Materiales/MirillaLente.mat";
            var matLente = AssetDatabase.LoadAssetAtPath<Material>(rutaLente);
            if (matLente == null)
            {
                matLente = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(matLente, rutaLente);
            }
            lente.GetComponent<Renderer>().sharedMaterial = matLente;

            var cam = new GameObject("CamaraMirilla").AddComponent<Camera>();
            cam.transform.SetParent(raiz, false);
            cam.transform.localPosition = new Vector3(0, 0, 0.08f);
            cam.fieldOfView = 115; cam.nearClipPlane = 0.03f; cam.farClipPlane = 40;
            cam.enabled = false;

            var mirilla = raiz.gameObject.AddComponent<Mirilla>();
            Asignar(mirilla, ("camaraExterior", cam), ("lente", lente.GetComponent<Renderer>()));
            return mirilla;
        }

        static Telefono TelefonoEnMesa()
        {
            var prefabMesa = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FurnishedCabin/Prefabs/PFB_BedsideTable.prefab");
            var mesa = (GameObject)PrefabUtility.InstantiatePrefab(prefabMesa);
            PrefabUtility.UnpackPrefabInstance(mesa, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var m in mesa.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null)) Object.DestroyImmediate(m);
            mesa.name = "MesaTelefono";
            float piso = PisoEn(PosMesaTelefono);
            mesa.transform.SetPositionAndRotation(new Vector3(PosMesaTelefono.x, piso, PosMesaTelefono.z), Quaternion.Euler(0, 180, 0));
            Physics.SyncTransforms();
            float tapa = Relevamiento.Bounds(mesa).max.y;

            var raiz = new GameObject("Telefono").transform;
            raiz.SetPositionAndRotation(new Vector3(PosMesaTelefono.x, tapa, PosMesaTelefono.z - 0.05f), Quaternion.Euler(0, 180, 0));
            var negro = Material("PlasticoTelefono", new Color(0.12f, 0.11f, 0.1f), 0.55f);
            var crema = Material("TeclasTelefono", new Color(0.86f, 0.82f, 0.74f), 0.4f);

            // +Z local mira hacia el usuario: teclado adelante, auricular atrás, cruzado a lo ancho.
            var posAuricular = new Vector3(0, 0.107f, -0.045f);
            var baseTel = Caja("Base", raiz, new Vector3(0, 0.035f, 0), new Vector3(0.24f, 0.07f, 0.2f), negro);
            Caja("Teclado", raiz, new Vector3(0, 0.072f, 0.055f), new Vector3(0.12f, 0.006f, 0.07f), crema);
            Caja("HorquillaIzq", raiz, new Vector3(-0.085f, 0.082f, -0.045f), new Vector3(0.04f, 0.025f, 0.05f), negro);
            Caja("HorquillaDer", raiz, new Vector3(0.085f, 0.082f, -0.045f), new Vector3(0.04f, 0.025f, 0.05f), negro);
            baseTel.AddComponent<BoxCollider>();

            // Auricular: barra con auricular y micrófono en las puntas.
            var aur = new GameObject("Auricular");
            aur.transform.SetParent(raiz, false);
            aur.transform.localPosition = posAuricular;
            Caja("Mango", aur.transform, Vector3.zero, new Vector3(0.21f, 0.03f, 0.045f), negro);
            Caja("Oido", aur.transform, new Vector3(0.085f, -0.012f, 0), new Vector3(0.055f, 0.045f, 0.06f), negro);
            Caja("Boca", aur.transform, new Vector3(-0.085f, -0.012f, 0), new Vector3(0.055f, 0.045f, 0.06f), negro);
            var colAur = aur.AddComponent<BoxCollider>();
            colAur.center = new Vector3(0, -0.004f, 0); colAur.size = new Vector3(0.28f, 0.07f, 0.12f); // más grande que el auricular: más fácil de agarrar
            var rb = aur.AddComponent<Rigidbody>();
            rb.mass = 0.3f; rb.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = aur.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;

            var altavoz = new GameObject("Altavoz").AddComponent<AudioSource>();
            altavoz.transform.SetParent(aur.transform, false);
            altavoz.transform.localPosition = new Vector3(0.085f, -0.03f, 0);
            Audio3D(altavoz, 0.05f, 1.5f);

            // Socket: la horquilla donde se apoya el auricular.
            var horquilla = new GameObject("Horquilla");
            horquilla.transform.SetParent(raiz, false);
            horquilla.transform.localPosition = posAuricular;
            var esfera = horquilla.AddComponent<SphereCollider>();
            esfera.isTrigger = true; esfera.radius = 0.11f;
            var socket = horquilla.AddComponent<XRSocketInteractor>();
            var pose = new GameObject("PoseAuricular").transform;
            pose.SetParent(horquilla.transform, false);
            socket.attachTransform = pose;
            socket.showInteractableHoverMeshes = false;
            socket.startingSelectedInteractable = grab;

            var campanilla = baseTel.AddComponent<AudioSource>();
            Audio3D(campanilla, 0.5f, 18f);

            var tel = raiz.gameObject.AddComponent<Telefono>();
            var marcaTel = CrearMarcador("MarcadorTelefono", raiz.position + Vector3.up * 0.4f, "¡Suena!");
            Asignar(tel, ("auricular", grab), ("base_", socket), ("campanilla", campanilla), ("altavoz", altavoz), ("marcador", marcaTel));
            return tel;
        }

        static Visitante VisitanteEnPorche(RuntimeAnimatorController controlador, GameObject casa, Telefono telefono)
        {
            var v = new GameObject("Visitante");
            var lugar = new GameObject("Lugar").transform;
            lugar.SetParent(v.transform);
            lugar.SetPositionAndRotation(new Vector3(PosVisitante.x, PisoEn(PosVisitante), PosVisitante.z), Quaternion.Euler(0, 180, 0));
            var voz = new GameObject("Voz").AddComponent<AudioSource>();
            voz.transform.SetParent(v.transform);
            Audio3D(voz, 0.5f, 12f);
            // Recorrido para entrar si lo dejan pasar: el vano de la hoja que se abre y el living.
            var puntoPuerta = new GameObject("PuntoPuerta").transform;
            puntoPuerta.SetParent(v.transform);
            puntoPuerta.position = new Vector3(-1.44f, PisoEn(new Vector3(-1.44f, 0, 4.9f)), CentroPuerta.z);
            var adentro = new GameObject("Adentro").transform;
            adentro.SetParent(v.transform);
            adentro.position = new Vector3(-1.55f, PisoEn(new Vector3(-1.55f, 0, 3.9f)), 3.9f);
            // Robo (si lo deja pasar un estafador): por el pasillo entre los sillones hasta la tele, de vuelta,
            // el teléfono de la mesita junto a la puerta, y sale corriendo hasta perderse afuera.
            Transform Punto(string nombre, float x, float z)
            {
                var t = new GameObject(nombre).transform;
                t.SetParent(v.transform);
                t.position = new Vector3(x, PisoEn(new Vector3(x, 0, z)), z);
                return t;
            }
            var tele = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_TV").gameObject;
            var pasillo1 = Punto("RoboPasillo1", 0.0f, 2.65f);
            var pasillo2 = Punto("RoboPasillo2", 2.1f, 2.55f);
            var frenteTele = Punto("RoboTele", 2.45f, 1.25f);
            var frenteTel = Punto("RoboTelefono", PosMesaTelefono.x + 0.05f, PosMesaTelefono.z - 0.6f);
            var lejos = new GameObject("HuidaLejos").transform;
            lejos.SetParent(v.transform);
            lejos.position = new Vector3(PosVisitante.x, 0f, 14f);

            // Bolsa que le aparece en la mano después de agarrar lo primero.
            var bolsa = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(bolsa.GetComponent<Collider>());
            bolsa.name = "PlantillaBolsa";
            bolsa.transform.SetParent(v.transform);
            bolsa.transform.localScale = new Vector3(0.28f, 0.2f, 0.28f);
            bolsa.GetComponent<Renderer>().sharedMaterial = Material("Bolsa", new Color(0.35f, 0.27f, 0.18f), 0.15f);
            bolsa.SetActive(false);

            // Paquete del cartero: caja de cartón que trae en la mano y deja adentro, al lado de la puerta.
            var paquete = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(paquete.GetComponent<Collider>());
            paquete.name = "PlantillaPaquete";
            paquete.transform.SetParent(v.transform);
            paquete.transform.localScale = new Vector3(0.32f, 0.22f, 0.26f);
            paquete.GetComponent<Renderer>().sharedMaterial = Material("Carton", new Color(0.62f, 0.46f, 0.28f), 0.1f);
            var cinta = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cinta.GetComponent<Collider>());
            cinta.name = "Cinta";
            cinta.transform.SetParent(paquete.transform, false);
            cinta.transform.localScale = new Vector3(1.01f, 1.01f, 0.18f);
            cinta.GetComponent<Renderer>().sharedMaterial = Material("Cinta", new Color(0.85f, 0.78f, 0.55f), 0.3f);
            paquete.SetActive(false);
            var arma = Pistola();
            arma.transform.SetParent(v.transform);
            arma.SetActive(false);

            var lugarPaquete = new GameObject("LugarPaquete").transform;
            lugarPaquete.SetParent(v.transform);
            lugarPaquete.position = new Vector3(-1.05f, PisoEn(new Vector3(-1.05f, 0, 4.35f)) + 0.11f, 4.35f);

            var visitante = v.AddComponent<Visitante>();
            Asignar(visitante, ("controlador", controlador), ("lugar", lugar), ("voz", voz),
                ("puntoPuerta", puntoPuerta), ("adentro", adentro),
                ("puntosRobo", new Object[] { pasillo1, pasillo2, frenteTele, pasillo2, pasillo1, frenteTel }),
                ("objetosRobo", new Object[] { null, null, tele, null, null, telefono.gameObject }),
                ("huida", new Object[] { puntoPuerta, lugar, lejos }),
                ("plantillaBolsa", bolsa), ("plantillaPaquete", paquete), ("lugarPaquete", lugarPaquete),
                ("plantillaArma", arma));
            return visitante;
        }

        /// <summary>Lluvia de papelitos de colores para el final (se dispara una vez, no queda en loop).</summary>
        static ParticleSystem Confeti()
        {
            var go = new GameObject("Confeti");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.01f, 0.018f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = 0.35f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var colores = new Gradient();
            colores.SetKeys(new[] {
                    new GradientColorKey(new Color(1f, 0.8f, 0.25f), 0f), new GradientColorKey(new Color(0.3f, 0.85f, 0.45f), 0.25f),
                    new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.5f), new GradientColorKey(new Color(1f, 0.35f, 0.45f), 0.75f),
                    new GradientColorKey(new Color(0.85f, 0.45f, 1f), 1f) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(colores) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 160), new ParticleSystem.Burst(0.35f, 120) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 40f; sh.radius = 0.15f;
            go.transform.rotation = Quaternion.Euler(-90, 0, 0); // hacia arriba
            var rot = ps.rotationOverLifetime;
            rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var vel = ps.limitVelocityOverLifetime;
            vel.enabled = true; vel.drag = 1.2f; // que caigan flotando, como papel
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fin = new Gradient();
            fin.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = fin;
            var r = go.GetComponent<ParticleSystemRenderer>();
            string ruta = $"{Raiz}/Materiales/Confeti.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, ruta); }
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        /// <summary>Pistola armada con cubos (sin assets): origen en la mano, cañón hacia +Z.</summary>
        static GameObject Pistola()
        {
            var raiz = new GameObject("PlantillaArma");
            var metal = Material("ArmaMetal", new Color(0.08f, 0.08f, 0.09f), 0.75f, 0.9f);
            var goma = Material("ArmaGoma", new Color(0.16f, 0.13f, 0.11f), 0.2f);
            void Pieza(string n, Vector3 pos, Vector3 esc, Vector3 rot, UnityEngine.Material m)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.name = n;
                c.transform.SetParent(raiz.transform, false);
                c.transform.localPosition = pos; c.transform.localScale = esc; c.transform.localEulerAngles = rot;
                c.GetComponent<Renderer>().sharedMaterial = m;
            }
            Pieza("Corredera", new Vector3(0, 0.045f, 0.06f), new Vector3(0.028f, 0.032f, 0.19f), Vector3.zero, metal);
            Pieza("Cañon", new Vector3(0, 0.04f, 0.16f), new Vector3(0.014f, 0.014f, 0.03f), Vector3.zero, metal);
            Pieza("Empuñadura", new Vector3(0, -0.01f, -0.015f), new Vector3(0.026f, 0.1f, 0.04f), new Vector3(-15, 0, 0), goma);
            Pieza("Guardamonte", new Vector3(0, 0.012f, 0.03f), new Vector3(0.01f, 0.012f, 0.04f), Vector3.zero, metal);
            return raiz;
        }

        // Dónde arranca el jugador: sentado en el sillón chico, mirando la mesa ratona.
        static Vector3 posSillon, dirSillon = Vector3.right;

        static void Jugador(GameObject casa)
        {
            var sillon = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_SofaSmall");
            var mesa = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_CoffeeTable");
            // Sin colisión: si no, el CharacterController del XR Origin aparece adentro del sillón y lo escupe.
            foreach (var c in sillon.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var centro = Relevamiento.Bounds(sillon.gameObject).center;
            dirSillon = Relevamiento.Bounds(mesa.gameObject).center - centro; dirSillon.y = 0; dirSillon.Normalize();
            posSillon = new Vector3(centro.x, 0, centro.z) + dirSillon * 0.08f;
            posSillon.y = PisoEn(posSillon);

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(XriStarter));
            rig.transform.SetPositionAndRotation(posSillon, Quaternion.LookRotation(dirSillon));

            // Sin visor se juega con mouse y teclado (ModoPC). En el visor y en la PC se ven dos manos, no los controles.
            rig.AddComponent<ModoPC>();
            var manos = new SerializedObject(rig.AddComponent<Manos>());
            manos.FindProperty("modeloIzquierda").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ManoIzq);
            manos.FindProperty("modeloDerecha").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ManoDer);
            manos.FindProperty("piel").objectReferenceValue = Material("Piel", new Color(0.86f, 0.66f, 0.54f), 0.35f);
            manos.ApplyModifiedPropertiesWithoutUndo();

            // Piso teletransportable del interior (invisible).
            var piso = new GameObject("PisoTeletransporte");
            float y = PisoEn(PosJugador);
            piso.transform.position = new Vector3(-0.1f, y - 0.01f, -2.1f);
            var box = piso.AddComponent<BoxCollider>();
            box.size = new Vector3(9.8f, 0.02f, 14.6f);
            piso.AddComponent<TeleportationArea>();
        }

        /// <summary>La nota del día sobre la mesa ratona: un papel que se puede agarrar y leer.</summary>
        static (NotaLegible, Transform) NotaEnLaMesa(GameObject casa)
        {
            var mesa = casa.GetComponentsInChildren<Transform>(true).First(t => t.name == "PFB_CoffeeTable");
            var b = Relevamiento.Bounds(mesa.gameObject);
            // Sobre la mesa, del lado del sillón, para que se alcance estirando el brazo.
            var pos = new Vector3(b.center.x, b.max.y + 0.003f, b.center.z) - dirSillon * 0.12f;
            var tam = new Vector3(0.15f, 0.003f, 0.21f); // A5

            var papel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            papel.name = "NotaDelDia";
            papel.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dirSillon) * Quaternion.Euler(0, 0, 0));
            papel.transform.localScale = tam;
            papel.GetComponent<Renderer>().sharedMaterial = Material("Papel", new Color(0.97f, 0.95f, 0.88f), 0.1f);
            var rb = papel.AddComponent<Rigidbody>();
            rb.mass = 0.02f; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // es muy fino: que no atraviese la mesa al soltarlo
            var grab = papel.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            var legible = papel.AddComponent<NotaLegible>(); // botón "Leer": la trae frente a los ojos

            // Texto: canvas acostado sobre el papel, con el renglón de arriba del lado opuesto al sillón.
            // (Hijo de un objeto sin escala, así el cubo escalado no lo deforma.)
            var soporte = new GameObject("Texto").transform;
            soporte.SetParent(papel.transform, false);
            soporte.localScale = new Vector3(1 / tam.x, 1 / tam.y, 1 / tam.z);
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)canvasGo.transform;
            rt.SetParent(soporte, false);
            rt.localPosition = new Vector3(0, tam.y / 2 + 0.0008f, 0);
            rt.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            rt.sizeDelta = new Vector2(560, 800);
            rt.localScale = Vector3.one * 0.00025f; // 560 x 800 px → 14 x 20 cm
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var txt = new GameObject("Nota", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            var trt = (RectTransform)txt.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(36, 36); trt.offsetMax = new Vector2(-36, -36);
            txt.text = DatosCasos.NotaDelDia;
            txt.fontSize = 30; txt.color = new Color(0.12f, 0.16f, 0.38f); // tinta azul
            txt.textWrappingMode = TMPro.TextWrappingModes.Normal;
            txt.raycastTarget = false;

            // Brillo que late debajo de la nota mientras el tutorial pide agarrarla.
            var resaltado = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(resaltado.GetComponent<Collider>());
            resaltado.name = "ResaltadoNota";
            resaltado.transform.position = pos - new Vector3(0, 0.0012f, 0);
            resaltado.transform.rotation = Quaternion.LookRotation(Vector3.down, dirSillon);
            var pivote = new GameObject("ResaltadoNotaPivote").transform; // escala que anima el tutorial
            pivote.position = resaltado.transform.position;
            resaltado.transform.SetParent(pivote, true);
            resaltado.transform.localScale = new Vector3(0.21f, 0.27f, 1f);
            string rutaBrillo = $"{Raiz}/Materiales/BrilloNota.mat";
            var brillo = AssetDatabase.LoadAssetAtPath<Material>(rutaBrillo);
            if (brillo == null)
            {
                brillo = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(brillo, rutaBrillo);
            }
            brillo.SetColor("_BaseColor", new Color(1f, 0.82f, 0.3f));
            EditorUtility.SetDirty(brillo);
            resaltado.GetComponent<Renderer>().sharedMaterial = brillo;
            return (legible, pivote);
        }

        static void Sistemas()
        {
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<XRUIInputModule>();
        }

        // ───────────────────────── Casos y animación ─────────────────────────

        static CasoEncuentro[] CrearCasos()
        {
            return DatosCasos.Todos.Select(d =>
            {
                string ruta = $"{Raiz}/Casos/{d.archivo}.asset";
                var c = AssetDatabase.LoadAssetAtPath<CasoEncuentro>(ruta);
                if (c == null) { c = ScriptableObject.CreateInstance<CasoEncuentro>(); AssetDatabase.CreateAsset(c, ruta); }
                c.titulo = d.titulo; c.canal = d.canal; c.esMalicioso = d.malicioso;
                c.nombrePersonaje = d.personaje; c.voz = d.voz; c.vozPiper = d.vozPiper; c.traePaquete = d.traePaquete; c.objetivo = d.objetivo; c.primeraFrase = d.primeraFrase; c.perfil = d.perfil;
                c.senales = d.senales; c.explicacion = d.explicacion;
                c.avatar = string.IsNullOrEmpty(d.avatar) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"{Rocketbox}/Avatars/{d.avatar}/Export/{Path.GetFileName(d.avatar)}.fbx");
                if (!string.IsNullOrEmpty(d.avatar) && c.avatar == null) Debug.LogError($"[QuienToca] Falta el avatar {d.avatar}");
                EditorUtility.SetDirty(c);
                return c;
            }).ToArray();
        }

        static AnimatorController CrearControladorVisitante()
        {
            string ruta = $"{Raiz}/Animacion/Visitante.controller";
            AssetDatabase.DeleteAsset(ruta);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ruta);
            var sm = ac.layers[0].stateMachine;
            AnimatorState Estado(string nombre, string archivo, string carpeta = Anims)
            {
                var clip = ClipDe(archivo, carpeta);
                if (clip == null) Debug.LogError($"[QuienToca] No encontré la animación {archivo}");
                var s = sm.AddState(nombre);
                s.motion = clip;
                return s;
            }
            var tocar = Estado("Tocar", "m_knock_door");
            var esperar = Estado("Esperar", "m_idle_waiting_01");
            Estado("Hablar", "m_gestic_talk_neutral_01");
            Estado("Escuchar", "m_gestic_listen_neutral_01");
            var irse = Estado("Irse", "m_gestic_shrug_01");
            // Caminata "en el lugar" (motion extraction en XY): el script Visitante la desplaza.
            Estado("Caminar", "m_walk_neutral_01", AnimsXY);
            Estado("Correr", "m_run_fast_01", AnimsXY);
            Estado("Amenazar", "m_gestic_listen_angry_01"); // con el arma: el brazo lo levanta el script
            Estado("Agarrar", "m_documents_take");
            Estado("MirarAlrededor", "m_idle_look_around_01");
            // Cartero: sostiene el paquete, revisa el recibo, lo entrega y saluda.
            Estado("Sostener", "m_documents_idle");
            Estado("Revisar", "m_documents_check");
            Estado("Entregar", "m_documents_out");
            var saludar = Estado("Saludar", "m_wave_01");
            var t = tocar.AddTransition(esperar); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.3f;
            var t2 = irse.AddTransition(esperar); t2.hasExitTime = true; t2.exitTime = 0.95f; t2.duration = 0.3f;
            var t3 = saludar.AddTransition(esperar); t3.hasExitTime = true; t3.exitTime = 0.95f; t3.duration = 0.3f;
            sm.defaultState = esperar;
            return ac;
        }

        // ───────────────────────── Utilidades ─────────────────────────

        static void AsegurarTmp()
        {
            // Las fuentes de TextMeshPro ya están en el repo (Assets/TextMesh Pro). Si faltaran:
            // Window → TextMeshPro → Import TMP Essential Resources. (ImportPackage no sirve en
            // batch: encola la importación y el proceso termina antes.)
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
                Debug.LogError("[QuienToca] Faltan los TMP Essential Resources: los paneles van a salir sin texto.");
        }

        static PanelMundo Panel(string nombre, Transform padre, Vector2 tam, Vector3 pos)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.transform.SetParent(padre, false);
            go.transform.position = pos;
            var p = go.AddComponent<PanelMundo>();
            Asignar(p, ("tamano", tam));
            return p;
        }

        static Transform Ancla(string nombre, Transform padre, Vector3 pos)
        {
            var t = new GameObject(nombre).transform;
            t.SetParent(padre); t.position = pos;
            return t;
        }

        static GameObject Caja(string nombre, Transform padre, Vector3 pos, Vector3 tam, Material mat)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.name = nombre;
            c.transform.SetParent(padre, false);
            c.transform.localPosition = pos; c.transform.localScale = tam;
            c.GetComponent<Renderer>().sharedMaterial = mat;
            return c;
        }

        /// <summary>Esfera amarilla que late y sube/baja + cartel que mira al usuario (ver Marcador.cs).</summary>
        static GameObject CrearMarcador(string nombre, Vector3 pos, string texto)
        {
            var raiz = new GameObject(nombre);
            raiz.transform.position = pos;
            var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(esfera.GetComponent<Collider>());
            esfera.name = "Esfera";
            esfera.transform.SetParent(raiz.transform, false);
            esfera.transform.localPosition = new Vector3(0, 0.12f, 0);
            esfera.transform.localScale = Vector3.one * 0.09f;
            esfera.GetComponent<Renderer>().sharedMaterial = MaterialUnlit("Marcador", new Color(1f, 0.8f, 0.2f));

            var cartel = new GameObject("Cartel", typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)cartel.transform;
            rt.SetParent(raiz.transform, false);
            rt.sizeDelta = new Vector2(60 + 27 * texto.Length, 90); // ancho según el texto: siempre en una línea
            rt.localScale = Vector3.one * 0.001f;
            cartel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var fondo = new GameObject("Fondo", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
            var frt = (RectTransform)fondo.transform; frt.SetParent(rt, false);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            fondo.color = new Color(0.08f, 0.09f, 0.11f, 0.85f); fondo.raycastTarget = false;
            var txt = new GameObject("Texto", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            var trt = (RectTransform)txt.transform; trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            txt.text = texto; txt.fontSize = 52; txt.fontStyle = TMPro.FontStyles.Bold;
            txt.color = new Color(1f, 0.8f, 0.2f); txt.alignment = TMPro.TextAlignmentOptions.Center; txt.raycastTarget = false;
            txt.textWrappingMode = TMPro.TextWrappingModes.NoWrap;

            var m = raiz.AddComponent<Marcador>();
            Asignar(m, ("esfera", esfera.transform), ("cartel", rt));
            return raiz;
        }

        static Material MaterialUnlit(string nombre, Color color)
        {
            string ruta = $"{Raiz}/Materiales/{nombre}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, ruta); }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Material(string nombre, Color color, float suavidad, float metal = 0f)
        {
            string ruta = $"{Raiz}/Materiales/{nombre}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, ruta); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", suavidad); m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Audio3D(AudioSource a, float min, float max)
        {
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = min; a.maxDistance = max; a.dopplerLevel = 0;
        }

        static float PisoEn(Vector3 p)
        {
            return Physics.Raycast(new Vector3(p.x, 2.0f, p.z), Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0.11f;
        }

        static void Asignar(Object destino, params (string campo, object valor)[] valores)
        {
            var so = new SerializedObject(destino);
            foreach (var (campo, valor) in valores)
            {
                var p = so.FindProperty(campo);
                if (p == null) { Debug.LogError($"[QuienToca] {destino.GetType().Name} no tiene el campo {campo}"); continue; }
                switch (valor)
                {
                    case Vector2 v: p.vector2Value = v; break;
                    case float f: p.floatValue = f; break;
                    case Object[] arr:
                        p.arraySize = arr.Length;
                        for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
