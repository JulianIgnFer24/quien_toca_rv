using System;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Punto de enchufe de la conversación con el personaje. El gestor de encuentros solo conoce
    /// esta clase. Implementaciones:
    ///  - <see cref="ConversacionVoz"/>: pipeline de voz real contra el servidor de la PC.
    ///  - <see cref="ConversacionGuionada"/>: sin red, solo la primera frase como subtítulo.
    /// </summary>
    public abstract class Conversacion : MonoBehaviour
    {
        /// <summary>El personaje dijo algo (para subtítulos y registro).</summary>
        public event Action<string> AlHablarPersonaje;
        /// <summary>El usuario dijo algo (transcripción).</summary>
        public event Action<string> AlHablarUsuario;
        /// <summary>El modelo detectó que el usuario entregó datos sensibles (clave, DNI, etc.).</summary>
        public event Action<string> AlEntregarDatos;
        /// <summary>El usuario le dijo al visitante que pase ("sí, pase", "adelante").</summary>
        public event Action AlDejarPasar;
        /// <summary>Cambió el estado del pipeline: "escuchando", "pensando", "hablando", "sin servidor".</summary>
        public event Action<string> AlCambiarEstado;

        public abstract void Iniciar(CasoEncuentro caso, AudioSource salida);
        public abstract void Terminar();

        /// <summary>
        /// Le cuenta al personaje algo que pasó en la escena ("abrió la puerta") para que reaccione.
        /// No lo dice nadie: el modelo lo recibe como descripción entre corchetes.
        /// </summary>
        public virtual void Evento(string descripcion) { }

        /// <summary>El personaje dice esta frase tal cual, con su voz (sin pasar por el modelo).</summary>
        public virtual void Decir(string texto) => Personaje(texto);

        /// <summary>true mientras el personaje está pensando o hablando (para esperar su última frase).</summary>
        public virtual bool Ocupado => false;

        protected void Personaje(string texto) => AlHablarPersonaje?.Invoke(texto);
        protected void Usuario(string texto) => AlHablarUsuario?.Invoke(texto);
        protected void EntregoDatos(string que) => AlEntregarDatos?.Invoke(que);
        protected void DejaPasar() => AlDejarPasar?.Invoke();
        protected void Estado(string estado) => AlCambiarEstado?.Invoke(estado);
    }
}
