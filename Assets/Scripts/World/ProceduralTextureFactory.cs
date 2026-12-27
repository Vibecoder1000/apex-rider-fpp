using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.World
{
    /// <summary>
    /// Synthesizes seamless tiling PBR textures (Albedo & Normal) directly from Auburn/FastNoiseLite
    /// via HighwayNoiseField so the highway & biomes look textured immediately with zero external downloads.
    /// </summary>
    public static class ProceduralTextureFactory
    {
        public static void GenerateAsphaltTextures(
            HighwayNoiseField noise,
            bool twoWayMode,
            int laneCount,
            int size,
            out Texture2D albedo,
            out Texture2D normal)
        {
            albedo = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "FastNoise_Asphalt_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };

            normal = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "FastNoise_Asphalt_Normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };

            var heightMap = new float[size * size];
            var albedoPixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    noise.SampleAsphaltSurface(u, v, out float grain, out float crackMask);

                    // Subtle darkened tire wear paths in each lane center
                    float lanePos = u * laneCount;
                    float laneFrac = lanePos - Mathf.Floor(lanePos);
                    float tireWear = Mathf.Exp(-Mathf.Pow((laneFrac - 0.30f) * 9f, 2f)) +
                                     Mathf.Exp(-Mathf.Pow((laneFrac - 0.70f) * 9f, 2f));
                    tireWear = Mathf.Clamp01(tireWear) * 0.14f;

                    float h = Mathf.Clamp01(grain - crackMask * 0.65f);
                    heightMap[y * size + x] = h;

                    float baseVal = 0.14f + grain * 0.13f - crackMask * 0.08f - tireWear * 0.04f;
                    Color c = new Color(baseVal, baseVal * 1.01f, baseVal * 1.04f, 1f);

                    // Outer crisp white shoulder lines
                    if (u < 0.025f || u > 0.975f)
                    {
                        c = Color.Lerp(c, new Color(0.92f, 0.92f, 0.90f), 0.95f);
                    }
                    else
                    {
                        // Inner lane dividers
                        for (int divider = 1; divider < laneCount; divider++)
                        {
                            float divU = divider / (float)laneCount;
                            float dist = Mathf.Abs(u - divU);
                            bool isCenter = twoWayMode && divider == laneCount / 2;

                            if (isCenter)
                            {
                                // Double amber/yellow divider for oncoming traffic readability
                                float d1 = Mathf.Abs(u - (divU - 0.011f));
                                float d2 = Mathf.Abs(u - (divU + 0.011f));
                                if (d1 < 0.007f || d2 < 0.007f)
                                {
                                    float wear = 0.85f + grain * 0.15f;
                                    c = Color.Lerp(c, new Color(0.98f * wear, 0.76f * wear, 0.12f * wear), 0.96f);
                                }
                            }
                            else if (dist < 0.008f)
                            {
                                // Dashed white lane line
                                float dash = Mathf.Repeat(v * 3f, 1f);
                                if (dash < 0.45f)
                                {
                                    c = Color.Lerp(c, new Color(0.90f, 0.92f, 0.94f), 0.88f);
                                }
                            }
                        }
                    }

                    albedoPixels[y * size + x] = c;
                }
            }

            albedo.SetPixels32(albedoPixels);
            albedo.Apply(updateMipmaps: true, makeNoLongerReadable: false);

            WriteNormalFromHeight(heightMap, size, strength: 2.8f, normal);
        }

        public static void GenerateTerrainDetailTextures(
            HighwayNoiseField noise,
            int size,
            out Texture2D albedo,
            out Texture2D normal)
        {
            albedo = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "FastNoise_Terrain_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };

            normal = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "FastNoise_Terrain_Normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };

            var heightMap = new float[size * size];
            var albedoPixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float val = noise.SampleRockSurface(u, v);
                    heightMap[y * size + x] = val;
                    float shade = 0.72f + val * 0.28f; // Multiplies vertex biome colors cleanly
                    albedoPixels[y * size + x] = new Color(shade, shade, shade, 1f);
                }
            }

            albedo.SetPixels32(albedoPixels);
            albedo.Apply(updateMipmaps: true, makeNoLongerReadable: false);

            WriteNormalFromHeight(heightMap, size, strength: 3.4f, normal);
        }

        private static void WriteNormalFromHeight(float[] heights, int size, float strength, Texture2D target)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int yUp = (y + 1) % size;
                int yDn = (y - 1 + size) % size;
                for (int x = 0; x < size; x++)
                {
                    int xRt = (x + 1) % size;
                    int xLt = (x - 1 + size) % size;

                    float dx = (heights[y * size + xRt] - heights[y * size + xLt]) * strength;
                    float dy = (heights[yUp * size + x] - heights[yDn * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            target.SetPixels32(pixels);
            target.Apply(updateMipmaps: true, makeNoLongerReadable: false);
        }
    }
}
