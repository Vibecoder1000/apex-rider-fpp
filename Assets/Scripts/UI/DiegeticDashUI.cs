using UnityEngine;
using UnityEngine.UI;

namespace ApexRider.UI
{
    /// <summary>
    /// Diegetic digital LCD gauge mounted directly on the FPP motorcycle cockpit triple-tree.
    /// Shows live km/h, simulated gear (1–6), RPM bar, and Nitro status glow.
    /// </summary>
    public sealed class DiegeticDashUI : MonoBehaviour
    {
        public Text speedReadout;
        public Text gearReadout;
        public Image rpmBarFill;
        public Image nitroDot;

        public void UpdateDash(float speedKmh, float speedRatio, float nitroCharge, bool nitroActive)
        {
            if (speedReadout != null)
            {
                speedReadout.text = $"{Mathf.RoundToInt(speedKmh):000}";
            }

            int gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedRatio * 5.99f), 1, 6);
            float gearMin = (gear - 1) / 6f;
            float gearMax = gear / 6f;
            float rpm = Mathf.Clamp01((speedRatio - gearMin) / Mathf.Max(0.01f, gearMax - gearMin));

            if (gearReadout != null)
            {
                gearReadout.text = $"G{gear}";
            }

            if (rpmBarFill != null)
            {
                rpmBarFill.fillAmount = Mathf.Lerp(0.15f, 1.0f, rpm);
                rpmBarFill.color = rpm > 0.85f
                    ? new Color(1f, 0.2f, 0.16f)
                    : (rpm > 0.62f ? new Color(1f, 0.72f, 0.14f) : new Color(0.22f, 0.94f, 0.56f));
            }

            if (nitroDot != null)
            {
                nitroDot.color = nitroActive
                    ? new Color(1f, 0.94f, 0.3f)
                    : (nitroCharge >= 0.15f ? new Color(0.18f, 0.88f, 1f) : new Color(0.15f, 0.2f, 0.24f));
            }
        }
    }
}
