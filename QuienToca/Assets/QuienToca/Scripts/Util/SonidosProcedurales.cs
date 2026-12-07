using UnityEngine;

namespace QuienToca
{
    /// <summary>
    /// Timbre y campanilla de teléfono generados por código: no hace falta bajar audio
    /// con licencia y no ocupan espacio en el proyecto.
    /// </summary>
    public static class SonidosProcedurales
    {
        const int Fs = 44100;

        /// <summary>"Din-don" clásico: dos notas con decaimiento.</summary>
        public static AudioClip Timbre()
        {
            float dur = 1.6f;
            var d = new float[(int)(Fs * dur)];
            Nota(d, 0f, 659.25f, 1.0f);    // Mi5
            Nota(d, 0.55f, 523.25f, 1.05f); // Do5
            return Clip("Timbre", d);
        }

        /// <summary>Un ciclo de campanilla de teléfono fijo: 1 s sonando, 2 s en silencio.</summary>
        public static AudioClip Campanilla()
        {
            float dur = 3f;
            var d = new float[(int)(Fs * dur)];
            for (int i = 0; i < Fs; i++)
            {
                float t = (float)i / Fs;
                // Badajo golpeando a 20 Hz sobre dos campanas.
                float golpe = Mathf.Sin(2 * Mathf.PI * 20 * t) > 0 ? 1f : 0.35f;
                d[i] = 0.25f * golpe * (Mathf.Sin(2 * Mathf.PI * 1400 * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 1750 * t));
            }
            return Clip("Campanilla", d);
        }

        /// <summary>Tono de "ocupado" corto que se oye al colgar del otro lado.</summary>
        public static AudioClip Ocupado()
        {
            float dur = 2f;
            var d = new float[(int)(Fs * dur)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Fs;
                bool on = (t % 0.5f) < 0.25f;
                d[i] = on ? 0.2f * Mathf.Sin(2 * Mathf.PI * 425 * t) : 0f;
            }
            return Clip("Ocupado", d);
        }

        /// <summary>Acierto: dos notas que suben, cortas y brillantes.</summary>
        public static AudioClip Acierto()
        {
            var d = new float[(int)(Fs * 0.9f)];
            Nota(d, 0f, 784f, 0.5f);     // Sol5
            Nota(d, 0.16f, 1046.5f, 0.7f); // Do6
            return Clip("Acierto", d);
        }

        /// <summary>Error: dos notas graves que bajan, ásperas.</summary>
        public static AudioClip Error()
        {
            var d = new float[(int)(Fs * 0.9f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Fs;
                float f = t < 0.32f ? 311f : 233f;
                float env = Mathf.Clamp01(t * 80f) * (t < 0.32f ? 1f : Mathf.Exp(-4f * (t - 0.32f)));
                float onda = Mathf.Sin(2 * Mathf.PI * f * t) > 0 ? 1f : -1f; // cuadrada: suena a "error"
                d[i] = 0.18f * env * onda;
            }
            return Clip("Error", d);
        }

        /// <summary>"Tic" corto y brillante (cada renglón del resumen).</summary>
        public static AudioClip Tic()
        {
            var d = new float[(int)(Fs * 0.25f)];
            Nota(d, 0f, 1318.5f, 0.25f); // Mi6
            return Clip("Tic", d);
        }

        /// <summary>Estrella: campanita aguda con brillo.</summary>
        public static AudioClip Estrella()
        {
            var d = new float[(int)(Fs * 1.0f)];
            Nota(d, 0f, 1568f, 0.9f);    // Sol6
            Nota(d, 0.05f, 2093f, 0.8f); // Do7
            return Clip("Estrella", d);
        }

        /// <summary>Fanfarria de cierre: arpegio mayor que sube y un acorde final.</summary>
        public static AudioClip Fanfarria()
        {
            var d = new float[(int)(Fs * 2.4f)];
            float[] notas = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < notas.Length; i++) Nota(d, i * 0.13f, notas[i], 0.5f);
            foreach (var f in new[] { 523.25f, 659.25f, 783.99f, 1046.5f }) Nota(d, 0.6f, f, 1.8f);
            for (int i = 0; i < d.Length; i++) d[i] *= 0.6f; // el acorde suma: que no sature
            return Clip("Fanfarria", d);
        }

        /// <summary>Cierre tranquilo (cuando hay que practicar más): dos notas suaves que bajan.</summary>
        public static AudioClip CierreSuave()
        {
            var d = new float[(int)(Fs * 1.6f)];
            Nota(d, 0f, 659.25f, 0.8f);
            Nota(d, 0.35f, 523.25f, 1.2f);
            return Clip("CierreSuave", d);
        }

        static void Nota(float[] d, float inicio, float f, float dur)
        {
            int a = (int)(inicio * Fs), n = (int)(dur * Fs);
            for (int i = 0; i < n && a + i < d.Length; i++)
            {
                float t = (float)i / Fs;
                float env = Mathf.Exp(-3.2f * t) * Mathf.Clamp01(t * 200f);
                d[a + i] += 0.45f * env * (Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 2 * f * t));
            }
        }

        static AudioClip Clip(string nombre, float[] d)
        {
            var c = AudioClip.Create(nombre, d.Length, 1, Fs, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
