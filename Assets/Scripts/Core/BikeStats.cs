using UnityEngine;

namespace ApexRider.Core
{
    [CreateAssetMenu(menuName = "Apex Rider/Bike Stats", fileName = "BikeStats_Default")]
    public sealed class BikeStats : ScriptableObject
    {
        [Header("Identity")]
        public string bikeId = "metro_250";
        public string displayName = "Metro 250";
        public int unlockCostCredits = 0;

        [Header("Speed (km/h)")]
        public float minCruiseSpeedKmh = 62f;
        public float topSpeedKmh = 210f;
        public float nitroBonusSpeedKmh = 68f;
        public float accelerationKmhPerSec = 52f;
        public float brakeDecelKmhPerSec = 115f;
        public float naturalDragKmhPerSec = 18f;

        [Header("Handling & Feel")]
        public float lateralSpeed = 10.5f;
        public float lateralResponsiveness = 11f;
        public float wheelieSteerMultiplier = 0.52f;
        public float maxLeanAngleDeg = 20f;
        public float brakeDivePitchDeg = -4.5f;
        public float accelSquatPitchDeg = 2.4f;
        public float wheeliePitchDeg = 16f;

        [Header("Camera FOV")]
        public float baseFov = 62f;
        public float topSpeedFov = 84f;
        public float nitroFov = 92f;

        public float EffectiveTopSpeed(int engineLevel) => topSpeedKmh + engineLevel * 12f;
        public float EffectiveBrake(int brakeLevel) => brakeDecelKmhPerSec + brakeLevel * 14f;
        public float EffectiveLateralSpeed(int handlingLevel) => lateralSpeed + handlingLevel * 0.8f;
        public float EffectiveNitroBonus(int nitroLevel) => nitroBonusSpeedKmh + nitroLevel * 8f;
    }
}
