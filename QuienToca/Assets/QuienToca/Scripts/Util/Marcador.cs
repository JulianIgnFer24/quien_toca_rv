using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Marcador flotante sobre lo que está sonando (teléfono, puerta): una esfera que sube, baja y late,
    /// y un cartel que siempre mira al usuario. Se prende y apaga con SetActive.
    /// </summary>
    public class Marcador : MonoBehaviour
    {
        [SerializeField] Transform esfera;
        [SerializeField] Transform cartel;
        [SerializeField] float altura = 0.04f;
        [SerializeField] float velocidad = 3f;

        Vector3 posBase;
        float escalaBase;
        Transform cabeza;

        void Awake()
        {
            posBase = esfera.localPosition;
            escalaBase = esfera.localScale.x;
        }

        void Update()
        {
            float t = Time.time * velocidad;
            esfera.localPosition = posBase + Vector3.up * (Mathf.Sin(t) * altura);
            esfera.localScale = Vector3.one * (escalaBase * (1f + 0.15f * Mathf.Sin(t * 2f)));

            if (cabeza == null && Camera.main != null) cabeza = Camera.main.transform;
            if (cabeza == null || cartel == null) return;
            var dir = cartel.position - cabeza.position; dir.y = 0;
            if (dir.sqrMagnitude > 0.0001f) cartel.rotation = Quaternion.LookRotation(dir);
        }
    }
}
