using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace QuienToca
{
    /// <summary>Vibración de los controles del Quest (no hace nada con seguimiento de manos).</summary>
    public static class Haptica
    {
        static readonly List<InputDevice> Dispositivos = new();

        public static void Pulso(float amplitud, float segundos, bool izquierda = true, bool derecha = true)
        {
            Dispositivos.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, Dispositivos);
            foreach (var d in Dispositivos)
            {
                bool esIzq = (d.characteristics & InputDeviceCharacteristics.Left) != 0;
                if ((esIzq && !izquierda) || (!esIzq && !derecha)) continue;
                if (d.TryGetHapticCapabilities(out var cap) && cap.supportsImpulse)
                    d.SendHapticImpulse(0, Mathf.Clamp01(amplitud), segundos);
            }
        }
    }
}
