// Configura el proyecto para Meta Quest (Android + OpenXR + URP) en un solo paso.
// Desde el editor: menú Quien Toca → Configurar proyecto para Quest.
// Desde la terminal (sin abrir el editor):
//   Unity -batchmode -nographics -projectPath QuienToca \
//         -executeMethod QuienToca.EditorTools.ProjectSetup.Run -quit -logFile -
// Es idempotente: se puede correr de nuevo sin romper nada.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager.UI;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace QuienToca.EditorTools
{
    public static class ProjectSetup
    {
        const string CarpetaSettings = "Assets/QuienToca/Settings";
        const BuildTargetGroup Android = BuildTargetGroup.Android;
        static readonly NamedBuildTarget AndroidNamed = NamedBuildTarget.Android;

        [MenuItem("Quien Toca/Configurar proyecto para Quest")]
        public static void Run()
        {
            Paso("Player Settings", ConfigurarPlayer);
            Paso("URP para Quest", ConfigurarUrp);
            Paso("XR Plug-in Management (OpenXR en Android)", ConfigurarXrManagement);
            Paso("Features de OpenXR", ConfigurarOpenXr);
            Paso("Samples de XR Interaction Toolkit", ImportarSamples);
            Paso("Materiales Built-in → URP (Furnished Cabin)", ConvertirMaterialesAUrp);
            AssetDatabase.SaveAssets();
            Debug.Log("[QuienToca] Configuración terminada.");
        }

        static void Paso(string nombre, System.Action accion)
        {
            try { accion(); Debug.Log($"[QuienToca] OK  {nombre}"); }
            catch (System.Exception e) { Debug.LogError($"[QuienToca] FALLÓ {nombre}: {e}"); }
        }

        static void ConfigurarPlayer()
        {
            PlayerSettings.companyName = "UNCuyo FI";
            PlayerSettings.productName = "Quien Toca";
            PlayerSettings.SetApplicationIdentifier(AndroidNamed, "ar.edu.uncuyo.quientoca");
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetScriptingBackend(AndroidNamed, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            // El visor habla con el servidor de voz de la PC por HTTP en la red local.
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            // Solo el Input System nuevo (lo que usa XR Interaction Toolkit).
            var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            var so = new SerializedObject(ps);
            var handler = so.FindProperty("activeInputHandler");
            if (handler != null) { handler.intValue = 1; so.ApplyModifiedProperties(); }
        }

        static void ConfigurarUrp()
        {
            Directory.CreateDirectory(CarpetaSettings);
            string rutaAsset = $"{CarpetaSettings}/URP_Quest.asset";
            string rutaRenderer = $"{CarpetaSettings}/URP_Quest_Renderer.asset";

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rutaAsset);
            if (urp == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rutaRenderer);
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, rutaAsset);
            }

            // Valores pensados para el GPU móvil del Quest.
            urp.msaaSampleCount = 4;
            urp.supportsHDR = false;
            urp.renderScale = 1f;
            urp.shadowDistance = 12f;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
        }

        static void ConfigurarXrManagement()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                    out XRGeneralSettingsPerBuildTarget porTarget) || porTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                porTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(porTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, porTarget, true);
            }

            if (!porTarget.HasManagerSettingsForBuildTarget(Android))
                porTarget.CreateDefaultManagerSettingsForBuildTarget(Android);

            var manager = porTarget.ManagerSettingsForBuildTarget(Android);
            if (!manager.activeLoaders.Any(l => l is OpenXRLoader))
                XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, Android);
            porTarget.SettingsForBuildTarget(Android).InitManagerOnStart = true;
            EditorUtility.SetDirty(porTarget);
        }

        static void ConfigurarOpenXr()
        {
            FeatureHelpers.RefreshFeatures(Android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(Android);
            if (settings == null) throw new System.Exception("No hay OpenXRSettings para Android todavía.");

            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;

            Activar<MetaQuestFeature>(settings);
            Activar<OculusTouchControllerProfile>(settings);
            Activar<HandInteractionProfile>(settings);
            Activar<UnityEngine.XR.Hands.OpenXR.HandTracking>(settings);
            Activar<UnityEngine.XR.Hands.OpenXR.MetaHandTrackingAim>(settings);
            EditorUtility.SetDirty(settings);
        }

        static void Activar<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var f = settings.GetFeature<T>();
            if (f == null) { Debug.LogWarning($"[QuienToca] No encontré la feature {typeof(T).Name}"); return; }
            f.enabled = true;
            EditorUtility.SetDirty(f);
        }

        static void ConvertirMaterialesAUrp()
        {
            // Mismo conversor que Window → Rendering → Render Pipeline Converter → Material Upgrade.
            // Solo toca .mat con shaders Built-in (Standard, etc.); los que ya son URP quedan igual.
            bool hayBuiltIn = AssetDatabase.FindAssets("t:Material", new[] { "Assets" })
                .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Any(m => m != null && m.shader != null && !m.shader.name.StartsWith("Universal Render Pipeline")
                          && (m.shader.name.StartsWith("Standard") || m.shader.name.StartsWith("Legacy")));
            if (!hayBuiltIn) { Debug.Log("[QuienToca] No hay materiales Built-in para convertir."); return; }
#pragma warning disable 618
            UnityEditor.Rendering.Universal.Converters.RunInBatchMode(
                UnityEditor.Rendering.Universal.ConverterContainerId.BuiltInToURP,
                new System.Collections.Generic.List<UnityEditor.Rendering.Universal.ConverterId>
                    { UnityEditor.Rendering.Universal.ConverterId.Material },
                UnityEditor.Rendering.Universal.ConverterFilter.Inclusive);
#pragma warning restore 618
        }

        static void ImportarSamples()
        {
            // Starter Assets: XR Origin, acciones de input y prefabs de interacción.
            // XR Interaction Simulator: probar en el editor sin visor (útil en Linux, sin Link).
            string[] buscados = { "Starter Assets", "XR Interaction Simulator" };
            var samples = Sample.FindByPackage("com.unity.xr.interaction.toolkit", null);
            foreach (var s in samples.Where(s => buscados.Contains(s.displayName)))
            {
                if (s.isImported) continue;
                s.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow);
                Debug.Log($"[QuienToca] Importado sample: {s.displayName}");
            }
        }
    }
}
