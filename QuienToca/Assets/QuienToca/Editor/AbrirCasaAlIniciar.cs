// Al abrir el proyecto con una escena vacía (primera vez, o un clon recién bajado del repo),
// abre la escena de la casa para no tener que buscarla.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace QuienToca.EditorTools
{
    [InitializeOnLoad]
    static class AbrirCasaAlIniciar
    {
        const string Escena = "Assets/QuienToca/Scenes/Casa.unity";

        static AbrirCasaAlIniciar()
        {
            if (UnityEngine.Application.isBatchMode || SessionState.GetBool("QuienToca.AbrioCasa", false)) return;
            SessionState.SetBool("QuienToca.AbrioCasa", true);
            EditorApplication.delayCall += () =>
            {
                if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && System.IO.File.Exists(Escena))
                    EditorSceneManager.OpenScene(Escena);
            };
        }
    }
}
