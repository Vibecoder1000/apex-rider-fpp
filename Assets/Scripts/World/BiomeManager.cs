using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.World
{
    /// <summary>
    /// Smoothly blends fog, directional sun angle/color, and ambient lighting
    /// across the 4 procedural biomes defined in BiomeProfile.
    /// </summary>
    public sealed class BiomeManager : MonoBehaviour
    {
        public Light directionalSun;
        public Camera mainCamera;
        public float biomeLengthMeters = BiomeProfile.DefaultBiomeLengthMeters;
        public float blendZoneMeters = BiomeProfile.DefaultBlendZoneMeters;

        public BiomeBlend CurrentBlend { get; private set; }

        public void Initialize()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyAtDistance(0f);
        }

        public BiomeBlend ApplyAtDistance(float distanceMeters)
        {
            CurrentBlend = BiomeProfile.EvaluateAtDistance(distanceMeters, biomeLengthMeters, blendZoneMeters);

            Color fogCol = ToColor(CurrentBlend.FogColor);
            Color sunCol = ToColor(CurrentBlend.SunColor);

            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = CurrentBlend.FogDensity;
            RenderSettings.ambientLight = Color.Lerp(fogCol, Color.white, 0.25f) * 0.65f;

            if (mainCamera != null)
            {
                mainCamera.backgroundColor = fogCol;
            }

            if (directionalSun != null)
            {
                directionalSun.color = sunCol;
                directionalSun.transform.rotation = Quaternion.Euler(CurrentBlend.SunPitchDeg, -34f, 0f);
                directionalSun.intensity = CurrentBlend.IsMostlyTunnel ? 0.55f : 1.25f;
            }

            return CurrentBlend;
        }

        public static Color ToColor(RGB c) => new Color(c.R, c.G, c.B, 1f);
    }
}
