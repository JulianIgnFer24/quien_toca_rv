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
