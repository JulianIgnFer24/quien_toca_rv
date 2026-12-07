using UnityEngine;

namespace QuienToca
{
    public enum Canal { Puerta, Telefono }
    public enum Voz { Masculina, Femenina }

    /// <summary>
    /// Un caso del simulador: quién toca o llama, qué quiere y qué señales deja ver.
    /// El campo <see cref="perfil"/> es el prompt que va a usar el modelo de lenguaje
    /// para hacer de este personaje cuando se conecte el pipeline de voz.
    /// </summary>
    [CreateAssetMenu(menuName = "Quien Toca/Caso de encuentro", fileName = "Caso")]
    public class CasoEncuentro : ScriptableObject
    {
        public string titulo;
        public Canal canal;
        [Tooltip("true = estafa. Lo correcto es no abrir / colgar.")]
        public bool esMalicioso;

        [Header("Personaje")]
        public string nombrePersonaje;
        [Tooltip("Prefab del avatar Rocketbox que aparece en la puerta. Vacío en los casos de teléfono.")]
        public GameObject avatar;
        [Tooltip("Llega con un paquete en la mano y lo entrega después de que el usuario firma (cartero).")]
        public bool traePaquete;
        [Tooltip("Voz de Piper con la que habla en el servidor de voz.")]
        public Voz voz = Voz.Masculina;
        [Tooltip("Voz de Piper propia del personaje (ej. \"es_ES-davefx-medium\" o \"es_ES-sharvard-medium#0\"). Vacío: la de su género.")]
        public string vozPiper;
        [TextArea(2, 4)] public string primeraFrase;
        [TextArea(6, 20)] public string perfil;
        [Tooltip("Qué quiere conseguir el personaje. El servidor de voz lo usa para insistir y para detectar si el usuario se lo dio.")]
        [TextArea(1, 3)] public string objetivo;

        [Header("Retroalimentación")]
        [Tooltip("Señales de alerta (o de confianza, si es legítimo) que el usuario debería notar.")]
        public string[] senales;
        [TextArea(2, 6)] public string explicacion;
    }
}
