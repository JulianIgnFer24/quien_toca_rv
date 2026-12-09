// Build de escritorio (Linux) para jugar con mouse y teclado, sin visor (ver ModoPC).
// Menú Quien Toca → Build para PC, o desde la terminal:
// unity run QuienToca -- -buildTarget Linux64 -executeMethod QuienToca.EditorTools.ConstruirPC.Run [-salida <carpeta>] [-desarrollo]
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace QuienToca.EditorTools
{
    public static class ConstruirPC
    {
        [MenuItem("Quien Toca/Build para PC (Linux)")]
        public static void Run()
        {
            string salida = Relevamiento.Arg("-salida") ?? "../Builds/PC";
            bool desarrollo = System.Environment.GetCommandLineArgs().Contains("-desarrollo");
            var opciones = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/QuienToca/Scenes/Casa.unity" },
                locationPathName = System.IO.Path.Combine(salida, "QuienToca.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = desarrollo ? BuildOptions.Development : BuildOptions.None,
            };
            var r = BuildPipeline.BuildPlayer(opciones);
            Debug.Log($"[ConstruirPC] {r.summary.result}: {opciones.locationPathName} ({r.summary.totalSize / 1048576f:0} MB)");
            if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
