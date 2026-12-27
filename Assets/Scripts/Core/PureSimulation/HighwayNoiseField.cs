using System;

namespace ApexRider.Core.Simulation
{
    /// <summary>
    /// Central procedural noise hub powered by Auburn/FastNoiseLite.
    /// Drives terrain shaping, domain-warped canyon ridges, roadside prop scatter,
    /// procedural PBR asphalt/rock textures, and organic FPP helmet vibration.
    /// </summary>
    public sealed class HighwayNoiseField
    {
        private readonly FastNoiseLite _macroFbm;
        private readonly FastNoiseLite _ridgeNoise;
        private readonly FastNoiseLite _domainWarp;
        private readonly FastNoiseLite _detailNoise;
        private readonly FastNoiseLite _crackNoise;
        private readonly FastNoiseLite _propNoise;
        private readonly FastNoiseLite _cameraNoise;

        public int Seed { get; }

        public HighwayNoiseField(int seed = 2026)
        {
            Seed = seed;

            // Rolling macro terrain (coastal hills & gentle shoulders)
            _macroFbm = new FastNoiseLite(seed);
            _macroFbm.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _macroFbm.SetFractalType(FastNoiseLite.FractalType.FBm);
            _macroFbm.SetFractalOctaves(4);
            _macroFbm.SetFractalLacunarity(2.05f);
            _macroFbm.SetFractalGain(0.48f);
            _macroFbm.SetFrequency(0.015f);

            // Sharp ridged peaks (Red Canyon cliffs & Alpine Dusk mountains)
            _ridgeNoise = new FastNoiseLite(seed + 101);
            _ridgeNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2S);
            _ridgeNoise.SetFractalType(FastNoiseLite.FractalType.Ridged);
            _ridgeNoise.SetFractalOctaves(4);
            _ridgeNoise.SetFractalLacunarity(2.15f);
            _ridgeNoise.SetFractalGain(0.52f);
            _ridgeNoise.SetFrequency(0.018f);

            // Domain warp for non-uniform, hand-sculpted rock strata & cliff curves
            _domainWarp = new FastNoiseLite(seed + 202);
            _domainWarp.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2Reduced);
            _domainWarp.SetDomainWarpAmp(18f);
            _domainWarp.SetFrequency(0.012f);

            // Fine Perlin detail for asphalt aggregate & rock roughness
            _detailNoise = new FastNoiseLite(seed + 303);
            _detailNoise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
            _detailNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            _detailNoise.SetFractalOctaves(3);
            _detailNoise.SetFrequency(0.08f);

            // Cellular cracks for weathered asphalt fissures & canyon fractures
            _crackNoise = new FastNoiseLite(seed + 404);
            _crackNoise.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
            _crackNoise.SetCellularDistanceFunction(FastNoiseLite.CellularDistanceFunction.Euclidean);
            _crackNoise.SetCellularReturnType(FastNoiseLite.CellularReturnType.Distance2Sub);
            _crackNoise.SetCellularJitter(0.85f);
            _crackNoise.SetFrequency(0.06f);

            // Deterministic roadside prop placement field
            _propNoise = new FastNoiseLite(seed + 505);
            _propNoise.SetNoiseType(FastNoiseLite.NoiseType.Value);
            _propNoise.SetFrequency(0.14f);

            // Continuous FPP helmet micro-shake & wind gust turbulence
            _cameraNoise = new FastNoiseLite(seed + 606);
            _cameraNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _cameraNoise.SetFrequency(1.6f);
        }

        /// <summary>
        /// Computes roadside terrain elevation at world X (lateral from road center)
        /// and continuous world distance Z. Smoothly rises from 0 at the road shoulder.
        /// </summary>
        public float SampleTerrainHeight(
            float lateralX,
            float worldZ,
            float roadHalfWidth,
            float shoulderMargin,
            in BiomeBlend blend)
        {
            float absX = Math.Abs(lateralX);
            float distFromShoulder = absX - (roadHalfWidth + shoulderMargin);
            if (distFromShoulder <= 0f) return 0f;

            // Smooth ramp so terrain always kisses the flat road shoulder seamlessly.
            float ramp = Clamp01(distFromShoulder / 26f);
            ramp = ramp * ramp * (3f - 2f * ramp);

            float wx = lateralX;
            float wz = worldZ;
            _domainWarp.SetDomainWarpAmp(blend.DomainWarpAmp);
            _domainWarp.DomainWarp(ref wx, ref wz);

            float fbm = (_macroFbm.GetNoise(wx, wz) + 1f) * 0.5f;         // [0..1]
            float ridge = (_ridgeNoise.GetNoise(wx, wz) + 1f) * 0.5f;     // [0..1]
            float shaped = Lerp(fbm, ridge * ridge, blend.RidgeBlend);

            float detail = _detailNoise.GetNoise(lateralX, worldZ) * 0.08f;
            float height01 = Clamp01(shaped + detail);

            // Extra canyon wall elevation far from the road for dramatic FPP framing.
            float distanceLift = Clamp01(distFromShoulder / 75f) * 0.45f;
            return (height01 + distanceLift) * blend.TerrainHeightScale * ramp;
        }

        /// <summary>
        /// Returns normalized [0..1] value used to vertex-color terrain (sand vs grass, dust vs cliff, slate vs snow).
        /// </summary>
        public float SampleTerrainColorFactor(float heightMeters, float lateralX, float worldZ, in BiomeBlend blend)
        {
            float safeScale = Math.Max(1f, blend.TerrainHeightScale);
            float heightNorm = Clamp01(heightMeters / safeScale);
            float micro = _detailNoise.GetNoise(lateralX * 0.5f, worldZ * 0.5f) * 0.14f;
            return Clamp01(heightNorm + micro);
        }

        /// <summary>
        /// Deterministic roadside prop placement check. Returns true when a prop should spawn.
        /// </summary>
        public bool ShouldSpawnProp(float lateralX, float worldZ, in BiomeBlend blend, out float scaleFactor, out float yawDeg)
        {
            float n = (_propNoise.GetNoise(lateralX, worldZ) + 1f) * 0.5f;
            if (n < blend.PropDensityThreshold)
            {
                scaleFactor = 1f;
                yawDeg = 0f;
                return false;
            }

            float detail = (_detailNoise.GetNoise(lateralX * 2.1f, worldZ * 2.1f) + 1f) * 0.5f;
            scaleFactor = 0.72f + detail * 0.78f;
            yawDeg = ((_macroFbm.GetNoise(worldZ * 1.3f, lateralX * 1.3f) + 1f) * 0.5f) * 360f;
            return true;
        }

        /// <summary>
        /// Generates seamless tiling-friendly asphalt surface intensity [0..1] plus crack mask [0..1].
        /// Used by ProceduralTextureFactory to synthesize URP asphalt albedo & normal maps via FastNoiseLite.
        /// </summary>
        public void SampleAsphaltSurface(float u, float v, out float grain, out float crackMask)
        {
            // Wrap UVs onto a periodic circle in 2D noise space for seamless tiling.
            float angleU = u * (float)(Math.PI * 2.0);
            float angleV = v * (float)(Math.PI * 2.0);
            float nx = (float)Math.Cos(angleU) * 14f + (float)Math.Sin(angleV) * 4f;
            float ny = (float)Math.Sin(angleU) * 14f + (float)Math.Cos(angleV) * 4f;
            float nz = (float)Math.Sin(angleV) * 14f;

            float fine = (_detailNoise.GetNoise(nx * 2.6f, ny * 2.6f, nz * 2.6f) + 1f) * 0.5f;
            float coarse = (_macroFbm.GetNoise(nx * 1.1f, ny * 1.1f, nz * 1.1f) + 1f) * 0.5f;
            grain = Clamp01(coarse * 0.38f + fine * 0.62f);

            // Distance2Sub cellular values near 0 form sharp crack veins.
            float cell = _crackNoise.GetNoise(nx * 1.4f, ny * 1.4f, nz * 1.4f);
            float normalizedCell = (cell + 1f) * 0.5f;
            crackMask = normalizedCell < 0.11f ? (1f - normalizedCell / 0.11f) : 0f;
        }

        /// <summary>
        /// Generates organic rock/barrier surface sample [0..1] with strata and fissures.
        /// </summary>
        public float SampleRockSurface(float u, float v)
        {
            float angleU = u * (float)(Math.PI * 2.0);
            float angleV = v * (float)(Math.PI * 2.0);
            float x = (float)Math.Cos(angleU) * 10f;
            float y = (float)Math.Sin(angleU) * 10f + (float)Math.Cos(angleV) * 10f;
            float z = (float)Math.Sin(angleV) * 10f;

            float ridge = (_ridgeNoise.GetNoise(x * 1.8f, y * 1.8f, z * 1.8f) + 1f) * 0.5f;
            float cell = (_crackNoise.GetNoise(x * 1.6f, y * 1.6f, z * 1.6f) + 1f) * 0.5f;
            return Clamp01(ridge * 0.7f + cell * 0.3f);
        }

        /// <summary>
        /// Smooth, non-jittery 3-axis helmet vibration driven by FastNoiseLite.
        /// Scales organically with speed ratio [0..1] and boosts during Nitro.
        /// </summary>
        public void SampleHelmetShake(float timeSec, float speedRatio, bool nitroActive, out float shakeX, out float shakeY, out float shakeRollDeg)
        {
            float intensity = speedRatio * speedRatio * (nitroActive ? 1.85f : 1.0f);
            float freqTime = timeSec * (1.8f + speedRatio * 4.5f + (nitroActive ? 2.5f : 0f));

            shakeX = _cameraNoise.GetNoise(freqTime, 11.7f) * 0.018f * intensity;
            shakeY = _cameraNoise.GetNoise(freqTime, 43.3f) * 0.022f * intensity;
            shakeRollDeg = _cameraNoise.GetNoise(freqTime * 0.8f, 79.1f) * 1.35f * intensity;
        }

        /// <summary>
        /// Subtle wind gust envelope [0..1] for wind audio modulation and speed streaks.
        /// </summary>
        public float SampleWindGust(float timeSec)
        {
            return (_cameraNoise.GetNoise(timeSec * 0.45f, 128.4f) + 1f) * 0.5f;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
