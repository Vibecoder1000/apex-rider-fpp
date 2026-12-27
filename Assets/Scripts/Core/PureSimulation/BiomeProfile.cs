using System;

namespace ApexRider.Core.Simulation
{
    public enum BiomeId
    {
        SunlitCoast = 0,
        RedCanyon = 1,
        MidnightTunnel = 2,
        AlpineDusk = 3
    }

    public readonly struct RGB
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public RGB(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static RGB Lerp(RGB a, RGB b, float t)
        {
            t = Clamp01(t);
            return new RGB(
                a.R + (b.R - a.R) * t,
                a.G + (b.G - a.G) * t,
                a.B + (b.B - a.B) * t);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Pure C# configuration for each procedural biome.
    /// Drives both FastNoiseLite terrain shaping and atmosphere blending.
    /// </summary>
    public sealed class BiomeProfile
    {
        public BiomeId Id { get; }
        public string DisplayName { get; }
        public float BaseFrequency { get; }
        public float DomainWarpAmp { get; }
        public float TerrainHeightScale { get; }
        public float RidgeBlend { get; }
        public float PropDensityThreshold { get; }
        public float TrafficDensityMultiplier { get; }
        public bool IsTunnel { get; }

        public RGB GroundLowColor { get; }
        public RGB GroundHighColor { get; }
        public RGB FogColor { get; }
        public float FogDensity { get; }
        public RGB SunColor { get; }
        public float SunPitchDeg { get; }

        public BiomeProfile(
            BiomeId id,
            string displayName,
            float baseFrequency,
            float domainWarpAmp,
            float terrainHeightScale,
            float ridgeBlend,
            float propDensityThreshold,
            float trafficDensityMultiplier,
            bool isTunnel,
            RGB groundLowColor,
            RGB groundHighColor,
            RGB fogColor,
            float fogDensity,
            RGB sunColor,
            float sunPitchDeg)
        {
            Id = id;
            DisplayName = displayName;
            BaseFrequency = baseFrequency;
            DomainWarpAmp = domainWarpAmp;
            TerrainHeightScale = terrainHeightScale;
            RidgeBlend = ridgeBlend;
            PropDensityThreshold = propDensityThreshold;
            TrafficDensityMultiplier = trafficDensityMultiplier;
            IsTunnel = isTunnel;
            GroundLowColor = groundLowColor;
            GroundHighColor = groundHighColor;
            FogColor = fogColor;
            FogDensity = fogDensity;
            SunColor = sunColor;
            SunPitchDeg = sunPitchDeg;
        }

        public static readonly BiomeProfile[] Defaults =
        {
            new BiomeProfile(
                BiomeId.SunlitCoast,
                "Sunlit Coast",
                baseFrequency: 0.014f,
                domainWarpAmp: 12f,
                terrainHeightScale: 10f,
                ridgeBlend: 0.15f,
                propDensityThreshold: 0.56f,
                trafficDensityMultiplier: 1.0f,
                isTunnel: false,
                groundLowColor: new RGB(0.76f, 0.70f, 0.52f),
                groundHighColor: new RGB(0.28f, 0.48f, 0.30f),
                fogColor: new RGB(0.74f, 0.84f, 0.94f),
                fogDensity: 0.0024f,
                sunColor: new RGB(1.00f, 0.94f, 0.82f),
                sunPitchDeg: 32f),

            new BiomeProfile(
                BiomeId.RedCanyon,
                "Red Canyon",
                baseFrequency: 0.018f,
                domainWarpAmp: 24f,
                terrainHeightScale: 24f,
                ridgeBlend: 0.80f,
                propDensityThreshold: 0.62f,
                trafficDensityMultiplier: 1.15f,
                isTunnel: false,
                groundLowColor: new RGB(0.58f, 0.28f, 0.18f),
                groundHighColor: new RGB(0.82f, 0.45f, 0.24f),
                fogColor: new RGB(0.86f, 0.62f, 0.46f),
                fogDensity: 0.0030f,
                sunColor: new RGB(1.00f, 0.76f, 0.52f),
                sunPitchDeg: 20f),

            new BiomeProfile(
                BiomeId.MidnightTunnel,
                "Midnight Tunnel",
                baseFrequency: 0.022f,
                domainWarpAmp: 8f,
                terrainHeightScale: 16f,
                ridgeBlend: 0.40f,
                propDensityThreshold: 0.72f,
                trafficDensityMultiplier: 1.25f,
                isTunnel: true,
                groundLowColor: new RGB(0.12f, 0.14f, 0.18f),
                groundHighColor: new RGB(0.22f, 0.26f, 0.34f),
                fogColor: new RGB(0.06f, 0.08f, 0.14f),
                fogDensity: 0.0052f,
                sunColor: new RGB(0.62f, 0.76f, 1.00f),
                sunPitchDeg: 14f),

            new BiomeProfile(
                BiomeId.AlpineDusk,
                "Alpine Dusk",
                baseFrequency: 0.020f,
                domainWarpAmp: 28f,
                terrainHeightScale: 32f,
                ridgeBlend: 0.92f,
                propDensityThreshold: 0.52f,
                trafficDensityMultiplier: 1.35f,
                isTunnel: false,
                groundLowColor: new RGB(0.24f, 0.30f, 0.36f),
                groundHighColor: new RGB(0.82f, 0.86f, 0.92f),
                fogColor: new RGB(0.36f, 0.42f, 0.58f),
                fogDensity: 0.0036f,
                sunColor: new RGB(0.96f, 0.64f, 0.56f),
                sunPitchDeg: 11f)
        };

        public const float DefaultBiomeLengthMeters = 1500f;
        public const float DefaultBlendZoneMeters = 250f;

        /// <summary>
        /// Computes the current biome, next biome, and smooth blend factor [0..1] for a given distance.
        /// </summary>
        public static BiomeBlend EvaluateAtDistance(
            float distanceMeters,
            float biomeLengthMeters = DefaultBiomeLengthMeters,
            float blendZoneMeters = DefaultBlendZoneMeters)
        {
            if (distanceMeters < 0f) distanceMeters = 0f;
            float safeLen = Math.Max(100f, biomeLengthMeters);
            float safeBlend = Math.Min(safeLen * 0.45f, Math.Max(1f, blendZoneMeters));

            int count = Defaults.Length;
            int cycle = (int)Math.Floor(distanceMeters / safeLen);
            float localDist = distanceMeters - (cycle * safeLen);

            BiomeProfile current = Defaults[cycle % count];
            BiomeProfile next = Defaults[(cycle + 1) % count];

            float blendStart = safeLen - safeBlend;
            float t = 0f;
            if (localDist > blendStart)
            {
                float raw = (localDist - blendStart) / safeBlend;
                t = raw * raw * (3f - 2f * raw); // smoothstep
            }

            return new BiomeBlend(current, next, t, cycle / count);
        }
    }

    public readonly struct BiomeBlend
    {
        public readonly BiomeProfile Current;
        public readonly BiomeProfile Next;
        public readonly float BlendT;
        public readonly int LoopIndex;

        public BiomeBlend(BiomeProfile current, BiomeProfile next, float blendT, int loopIndex)
        {
            Current = current;
            Next = next;
            BlendT = blendT;
            LoopIndex = loopIndex;
        }

        public float TerrainHeightScale =>
            Current.TerrainHeightScale + (Next.TerrainHeightScale - Current.TerrainHeightScale) * BlendT;

        public float RidgeBlend =>
            Current.RidgeBlend + (Next.RidgeBlend - Current.RidgeBlend) * BlendT;

        public float DomainWarpAmp =>
            Current.DomainWarpAmp + (Next.DomainWarpAmp - Current.DomainWarpAmp) * BlendT;

        public float PropDensityThreshold =>
            Current.PropDensityThreshold + (Next.PropDensityThreshold - Current.PropDensityThreshold) * BlendT;

        public float TrafficDensityMultiplier
        {
            get
            {
                float baseMult = Current.TrafficDensityMultiplier +
                    (Next.TrafficDensityMultiplier - Current.TrafficDensityMultiplier) * BlendT;
                return baseMult + LoopIndex * 0.12f;
            }
        }

        public float FogDensity =>
            Current.FogDensity + (Next.FogDensity - Current.FogDensity) * BlendT;

        public float SunPitchDeg =>
            Current.SunPitchDeg + (Next.SunPitchDeg - Current.SunPitchDeg) * BlendT;

        public RGB FogColor => RGB.Lerp(Current.FogColor, Next.FogColor, BlendT);
        public RGB SunColor => RGB.Lerp(Current.SunColor, Next.SunColor, BlendT);
        public RGB GroundLowColor => RGB.Lerp(Current.GroundLowColor, Next.GroundLowColor, BlendT);
        public RGB GroundHighColor => RGB.Lerp(Current.GroundHighColor, Next.GroundHighColor, BlendT);
        public bool IsMostlyTunnel => (BlendT < 0.5f ? Current : Next).IsTunnel;
    }
}
