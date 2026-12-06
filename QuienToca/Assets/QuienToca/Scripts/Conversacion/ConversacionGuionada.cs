using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Versión sin red: el personaje dice su primera frase (como subtítulo) y nada más.
    /// Sirve para probar la escena completa mientras se arma el servidor de voz.
    /// </summary>
    public class ConversacionGuionada : Conversacion
    {
        public override void Iniciar(CasoEncuentro caso, AudioSource salida) => Personaje(caso.primeraFrase);
        public override void Terminar() { }
    }
}
