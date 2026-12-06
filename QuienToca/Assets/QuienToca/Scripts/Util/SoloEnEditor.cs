using UnityEngine;

namespace QuienToca
{
    /// <summary>Destruye el objeto fuera del editor (ej. el simulador de XR, que solo sirve sin visor).</summary>
    [DefaultExecutionOrder(-10000)]
    public class SoloEnEditor : MonoBehaviour
    {
        void Awake()
        {
            if (!Application.isEditor) Destroy(gameObject);
        }
    }
}
