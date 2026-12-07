// Importa los avatares y animaciones de Microsoft Rocketbox listos para Quest + URP.
// Basado en Assets/Editor/FixRocketboxMaxImport.cs del repo original (MIT), adaptado:
//  - materiales URP Lit en vez de Standard (pelo y pestañas con alpha clip),
//  - texturas comprimidas en ASTC para Android,
//  - clips de idle/gestos en loop y sin materiales en los FBX de animación.
using UnityEditor;
using UnityEngine;

namespace QuienToca.EditorTools
{
    public class RocketboxQuestImport : AssetPostprocessor
    {
        const string Carpeta = "/ThirdParty/Rocketbox/";

        bool EsRocketbox => assetPath.Contains(Carpeta);
        bool EsAnimacion => assetPath.Contains(Carpeta + "Animations/");

        void OnPreprocessTexture()
        {
            if (!EsRocketbox) return;
            var imp = (TextureImporter)assetImporter;
            string nombre = assetPath.ToLowerInvariant();

            if (nombre.Contains("normal"))
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.convertToNormalmap = false;
            }
            if (nombre.Contains("opacity"))
                imp.alphaIsTransparency = true;

            imp.maxTextureSize = 1024;
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 1024,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }

        void OnPreprocessModel()
        {
            if (!EsRocketbox) return;
            var imp = (ModelImporter)assetImporter;
            // Todos comparten el esqueleto Bip01: con Generic las animaciones de Rocketbox
            // se aplican directo. Pasar a Humanoid solo si se suman animaciones de Mixamo.
            imp.animationType = ModelImporterAnimationType.Generic;

            if (EsAnimacion)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importBlendShapes = false;
            }
            else
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                imp.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
                imp.importAnimation = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!EsAnimacion) return;
            var imp = (ModelImporter)assetImporter;
            string n = System.IO.Path.GetFileName(assetPath).ToLowerInvariant();
            bool enLoop = n.Contains("idle") || n.Contains("gestic") || n.Contains("listen_door") || n.Contains("walk") || n.Contains("run");
            var clips = imp.defaultClipAnimations;
            // Caminar y correr (carpeta motextr_xy) traen el avance adentro del clip: el cuerpo se va ~3,5 m
            // hacia adelante en cada ciclo de carrera y vuelve de golpe al empezar el siguiente. Como al
            // personaje lo mueve el script, ese avance se saca como root motion (que se descarta:
            // applyRootMotion = false) usando Bip01 como nodo de movimiento. Así el clip queda en el lugar.
            bool desplazamiento = n.Contains("walk") || n.Contains("run");
            if (desplazamiento) imp.motionNodeName = "Bip01";
            foreach (var c in clips)
            {
                c.loopTime = enLoop; c.lockRootRotation = true; c.lockRootHeightY = true;
                if (desplazamiento)
                {
                    c.loopPose = true;               // cierra el ciclo sin salto
                    c.lockRootPositionXZ = false;    // el avance va a root motion, no a la pose
                    c.keepOriginalPositionXZ = false;
                }
            }
            imp.clipAnimations = clips;
        }

        void OnPostprocessMeshHierarchy(GameObject go)
        {
            if (!EsRocketbox) return;
            // Cada FBX trae 4 niveles de detalle; dejamos activo solo "hipoly" (cuerpo + pelo).
            string n = go.name.ToLowerInvariant();
            if (n.Contains("poly") && !n.Contains("hipoly"))
                go.SetActive(false);
        }

        void OnPostprocessModel(GameObject g)
        {
            if (!EsRocketbox) return;
            if (g.transform.Find("Bip02") != null) RenombrarBip(g.transform);
        }

        void OnPostprocessMaterial(Material m)
        {
            if (!EsRocketbox) return;
            // 3ds Max asumía color = textura; URP multiplica, así que el color base va en blanco.
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);

            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            bool opacidad = m.name.ToLowerInvariant().Contains("opacity")
                            || (tex != null && tex.name.ToLowerInvariant().Contains("opacity"));
            if (opacidad && m.HasProperty("_AlphaClip"))
            {
                // Pelo/pestañas: recorte por alpha (barato en Quest) en vez de transparencia.
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        }

        static void RenombrarBip(Transform t)
        {
            t.name = t.name.Replace("Bip02", "Bip01");
            for (int i = 0; i < t.childCount; i++) RenombrarBip(t.GetChild(i));
        }
    }
}
