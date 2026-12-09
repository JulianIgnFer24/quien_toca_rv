using System.Collections;
using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Tutorial del arranque: el jugador está sentado en el sillón del living y el juego le explica
    /// quién es, qué tiene que hacer y cómo. Uno de los pasos le pide agarrar la nota del día que está
    /// sobre la mesa ratona y leerla de cerca (avanza solo cuando la vuelve a dejar). Cada paso se lee en el panel y, si hay
    /// servidor de voz, también se escucha. Al terminar arranca la partida.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        [SerializeField] GestorEncuentros gestor;
        [SerializeField] PanelMundo panel;
        [SerializeField] Narrador narrador;
        [SerializeField] NotaLegible nota;
        [Tooltip("Dónde se muestra el panel: delante del sillón, a la altura de los ojos sentado.")]
        [SerializeField] Transform ancla;
        [SerializeField] Transform resaltadoNota;

        struct Paso
        {
            public string titulo, texto, textoPC; // textoPC: jugando con mouse y teclado (si no, el mismo texto)
            public string Texto => ModoPC.Activo && textoPC != null ? textoPC : texto;
            public bool esperaNota;
        }

        static readonly Paso[] Pasos =
        {
            new Paso
            {
                titulo = "¿Quién toca?",
                texto = "Sos una persona mayor que vive sola. Hoy, desde tu casa, vas a recibir visitas y llamadas.\n\n" +
                        "Algunas personas son quienes dicen ser. Otras van a intentar engañarte para entrar a tu casa, " +
                        "sacarte plata o tus datos.\n\nTu tarea es darte cuenta de quién es quién.",
            },
            new Paso
            {
                titulo = "Tu nota del día",
                texto = "Sobre la mesa ratona hay una nota con lo que sabés de hoy.\n\n" +
                        "Agarrala con el botón del costado del control (o cerrando la mano) y tocá <b>Leer</b> " +
                        "o apretá el gatillo: la nota se pone frente a tus ojos. Cuando termines, tocá <b>Dejar</b>.",
                textoPC = "Sobre la mesa ratona hay una nota con lo que sabés de hoy.\n\n" +
                          "Apuntale con la mira y hacé clic: la nota se pone frente a tus ojos. " +
                          "Cuando termines, hacé clic de nuevo o tocá <b>Dejar</b>.",
                esperaNota = true,
            },
            new Paso
            {
                titulo = "Cómo moverte",
                texto = "Para caminar, usá el joystick izquierdo. Para girar, el derecho.\n\n" +
                        "También podés apuntar al piso, empujar el joystick hacia adelante y soltarlo para aparecer ahí.",
                textoPC = "Para caminar, usá las teclas W, A, S y D (o las flechas). Para mirar, mové el mouse.\n\n" +
                          "Con un clic agarrás o apretás lo que está en la mira: el picaporte, el teléfono, los botones.",
            },
            new Paso
            {
                titulo = "Cómo hablar",
                texto = "Cuando toquen el timbre o suene el teléfono, hablá en voz alta, como lo harías de verdad.\n\n" +
                        "Cuando veas <color=#7CD992>● te escucha</color>, es tu turno. Podés preguntar todo lo que quieras.",
            },
            new Paso
            {
                titulo = "Vos decidís",
                texto = "Podés abrir o no, dejar pasar a alguien (diciéndoselo o con un botón), cerrarle la puerta, " +
                        "atender o colgar. Lo que digas cuenta: si le das a alguien lo que te pide, el juego se da cuenta.\n\n" +
                        "Después de cada visita te vamos a contar qué señales había. Cuando estés listo, empezamos.",
            },
        };

        int indice;
        bool notaLeida;
        Coroutine anim;

        void Start()
        {
            nota.AlLeer += () => { if (resaltadoNota != null) resaltadoNota.gameObject.SetActive(false); };
            nota.AlDejar += () => notaLeida = true;
            if (resaltadoNota != null) resaltadoNota.gameObject.SetActive(false);
            Mostrar(0);
        }

        void Mostrar(int i)
        {
            indice = i;
            var p = Pasos[i];
            if (anim != null) { StopCoroutine(anim); anim = null; } // por si avanzó con "Ya la leí"
            if (resaltadoNota != null) resaltadoNota.gameObject.SetActive(false);
            panel.transform.SetPositionAndRotation(ancla.position, ancla.rotation);
            bool ultimo = i == Pasos.Length - 1;
            var siguiente = ultimo ? ("Empezar", (System.Action)Terminar) : ("Siguiente", (System.Action)(() => Mostrar(indice + 1)));
            var repetir = ("Repetir", (System.Action)(() => narrador.Decir(Pasos[indice].Texto)));

            if (p.esperaNota && !notaLeida)
            {
                panel.Mostrar(p.titulo, p.Texto, repetir, ("Ya la leí", (System.Action)(() => Mostrar(indice + 1))));
                anim = StartCoroutine(EsperarNota());
            }
            else panel.Mostrar(p.titulo, p.Texto, repetir, siguiente);

            narrador.Decir(p.titulo + ". " + p.Texto);
        }

        IEnumerator EsperarNota()
        {
            if (resaltadoNota != null) resaltadoNota.gameObject.SetActive(true);
            while (!notaLeida)
            {
                if (resaltadoNota != null && !nota.Leyendo) // un brillo que late debajo de la nota, para que se encuentre
                    resaltadoNota.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.time * 4f));
                yield return null;
            }
            // La leyó y la dejó: un momento para que vuelva a la mesa y seguimos.
            Haptica.Pulso(0.3f, 0.08f);
            yield return new WaitForSeconds(1f);
            if (Pasos[indice].esperaNota) Mostrar(indice + 1);
        }

        void Terminar()
        {
            narrador.Callar();
            if (nota.Leyendo) nota.Dejar();
            if (resaltadoNota != null) resaltadoNota.gameObject.SetActive(false);
            panel.Ocultar();
            gestor.EmpezarPartida();
            enabled = false;
        }
    }
}
