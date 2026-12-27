using System.Collections.Generic;
using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.World
{
    /// <summary>
    /// Zero-GC pooled highway treadmill with FastNoiseLite-sculpted roadside terrain strips,
    /// vertex-colored biome blending, guardrails, tunnel arches, and noise-scattered props.
    /// </summary>
    public sealed class RoadChunkPool : MonoBehaviour
    {
        [Header("Chunk Dimensions")]
        public int chunkCount = 14;
        public float chunkLength = 60f;
        public float shoulderWidth = 2.4f;
        public float terrainSideWidth = 72f;
        public int terrainSamplesX = 12;
        public int terrainSamplesZ = 10;

        [Header("Optional Materials (auto-generated from FastNoiseLite if null)")]
        public Material roadMaterial;
        public Material terrainMaterial;
        public Material guardrailMaterial;
        public Material propMaterial;
        public Material lampGlowMaterial;

        private sealed class Chunk
        {
            public Transform Root;
            public Mesh LeftTerrainMesh;
            public Mesh RightTerrainMesh;
            public GameObject TunnelArchGroup;
            public readonly List<Transform> Props = new List<Transform>();
            public float WorldStartZ;
        }

        private readonly List<Chunk> _chunks = new List<Chunk>();
        private HighwayNoiseField _noise;
        private int _laneCount = 4;
        private float _laneWidth = 3.5f;
        private float _roadHalfWidth = 7f;
        private float _nextSpawnWorldZ;
        private bool _built;

        public void Initialize(HighwayNoiseField noise, int laneCount, float laneWidth, bool twoWayMode)
        {
            _noise = noise;
            _laneCount = laneCount;
            _laneWidth = laneWidth;
            _roadHalfWidth = (_laneCount * _laneWidth) * 0.5f;

            EnsureMaterials(twoWayMode);
            RebuildPoolIfNeeded();
            ResetRoad();
        }

        private void EnsureMaterials(bool twoWayMode)
        {
            Shader litShader = FindDefaultShader();

            if (roadMaterial == null)
            {
                ProceduralTextureFactory.GenerateAsphaltTextures(_noise, twoWayMode, _laneCount, 512, out var albedo, out var normal);
                roadMaterial = new Material(litShader) { name = "Mat_FastNoise_Asphalt" };
                SetBaseMap(roadMaterial, albedo, Color.white);
                SetNormalMap(roadMaterial, normal);
                SetSmoothness(roadMaterial, 0.22f);
            }
            else if (roadMaterial.mainTexture == null || roadMaterial.name.Contains("FastNoise"))
            {
                ProceduralTextureFactory.GenerateAsphaltTextures(_noise, twoWayMode, _laneCount, 512, out var albedo, out var normal);
                SetBaseMap(roadMaterial, albedo, Color.white);
                SetNormalMap(roadMaterial, normal);
            }

            if (terrainMaterial == null)
            {
                Shader terrainShader = Shader.Find("ApexRider/BiomeTerrainVertexColor") ?? litShader;
                ProceduralTextureFactory.GenerateTerrainDetailTextures(_noise, 256, out var tAlbedo, out var tNormal);
                terrainMaterial = new Material(terrainShader) { name = "Mat_FastNoise_Terrain" };
                SetBaseMap(terrainMaterial, tAlbedo, Color.white);
                SetNormalMap(terrainMaterial, tNormal);
                SetSmoothness(terrainMaterial, 0.12f);
            }

            if (guardrailMaterial == null)
            {
                guardrailMaterial = new Material(litShader) { name = "Mat_Guardrail" };
                SetColor(guardrailMaterial, new Color(0.68f, 0.70f, 0.73f));
                SetSmoothness(guardrailMaterial, 0.45f);
            }

            if (propMaterial == null)
            {
                propMaterial = new Material(litShader) { name = "Mat_RoadsideProp" };
                SetColor(propMaterial, new Color(0.24f, 0.34f, 0.24f));
                SetSmoothness(propMaterial, 0.1f);
            }

            if (lampGlowMaterial == null)
            {
                lampGlowMaterial = new Material(litShader) { name = "Mat_TunnelLamp" };
                SetColor(lampGlowMaterial, new Color(1.0f, 0.85f, 0.55f));
                if (lampGlowMaterial.HasProperty("_EmissionColor"))
                {
                    lampGlowMaterial.EnableKeyword("_EMISSION");
                    lampGlowMaterial.SetColor("_EmissionColor", new Color(1.8f, 1.45f, 0.85f));
                }
            }
        }

        private void RebuildPoolIfNeeded()
        {
            if (_built) return;
            _built = true;

            for (int i = 0; i < chunkCount; i++)
            {
                _chunks.Add(CreateChunk(i));
            }
        }

        public void ResetRoad()
        {
            _nextSpawnWorldZ = -chunkLength;
            BiomeBlend startBlend = BiomeProfile.EvaluateAtDistance(0f);

            for (int i = 0; i < _chunks.Count; i++)
            {
                Chunk c = _chunks[i];
                float localZ = (i - 1) * chunkLength;
                c.Root.localPosition = new Vector3(0f, 0f, localZ);
                c.WorldStartZ = _nextSpawnWorldZ;
                _nextSpawnWorldZ += chunkLength;
                PopulateChunkTerrainAndProps(c, startBlend);
            }
        }

        public void ScrollAndRecycle(float moveZ, float currentDistanceMeters, in BiomeBlend blend)
        {
            float recycleBehindZ = -chunkLength * 1.4f;

            for (int i = 0; i < _chunks.Count; i++)
            {
                Chunk c = _chunks[i];
                Vector3 pos = c.Root.localPosition;
                pos.z -= moveZ;

                if (pos.z < recycleBehindZ)
                {
                    // Place cleanly at the very front of the treadmill
                    float maxZ = FindFrontmostChunkZ();
                    pos.z = maxZ + chunkLength;
                    c.WorldStartZ = _nextSpawnWorldZ;
                    _nextSpawnWorldZ += chunkLength;

                    BiomeBlend aheadBlend = BiomeProfile.EvaluateAtDistance(currentDistanceMeters + pos.z);
                    PopulateChunkTerrainAndProps(c, aheadBlend);
                }

                c.Root.localPosition = pos;
            }
        }

        private float FindFrontmostChunkZ()
        {
            float max = float.MinValue;
            for (int i = 0; i < _chunks.Count; i++)
            {
                float z = _chunks[i].Root.localPosition.z;
                if (z > max) max = z;
            }
            return max;
        }

        private Chunk CreateChunk(int index)
        {
            var chunk = new Chunk();
            var root = new GameObject($"RoadChunk_{index:00}");
            root.transform.SetParent(transform, false);
            chunk.Root = root.transform;

            // Asphalt road deck
            var roadGo = new GameObject("Asphalt");
            roadGo.transform.SetParent(root.transform, false);
            var roadMf = roadGo.AddComponent<MeshFilter>();
            roadMf.sharedMesh = BuildFlatRoadMesh(_roadHalfWidth * 2f, chunkLength);
            var roadMr = roadGo.AddComponent<MeshRenderer>();
            roadMr.sharedMaterial = roadMaterial;

            // Left & right guardrails + shoulders
            BuildRailAndShoulder(root.transform, -1f);
            BuildRailAndShoulder(root.transform, +1f);

            // Dynamic FastNoiseLite terrain meshes (left & right)
            chunk.LeftTerrainMesh = new Mesh { name = $"TerrainL_{index}" };
            chunk.RightTerrainMesh = new Mesh { name = $"TerrainR_{index}" };

            var leftGo = new GameObject("TerrainLeft");
            leftGo.transform.SetParent(root.transform, false);
            leftGo.AddComponent<MeshFilter>().sharedMesh = chunk.LeftTerrainMesh;
            leftGo.AddComponent<MeshRenderer>().sharedMaterial = terrainMaterial;

            var rightGo = new GameObject("TerrainRight");
            rightGo.transform.SetParent(root.transform, false);
            rightGo.AddComponent<MeshFilter>().sharedMesh = chunk.RightTerrainMesh;
            rightGo.AddComponent<MeshRenderer>().sharedMaterial = terrainMaterial;

            // Pre-pooled prop pillars/trees/boulders placed deterministically by FastNoiseLite
            for (int p = 0; p < 8; p++)
            {
                var prop = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                prop.name = $"Prop_{p}";
                Destroy(prop.GetComponent<Collider>());
                prop.transform.SetParent(root.transform, false);
                prop.GetComponent<MeshRenderer>().sharedMaterial = propMaterial;
                prop.SetActive(false);
                chunk.Props.Add(prop.transform);
            }

            // Tunnel arches (toggled automatically during Midnight Tunnel biome)
            chunk.TunnelArchGroup = new GameObject("TunnelArches");
            chunk.TunnelArchGroup.transform.SetParent(root.transform, false);
            for (int a = 0; a < 2; a++)
            {
                float z = a * (chunkLength * 0.5f) + 15f;
                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(roof.GetComponent<Collider>());
                roof.transform.SetParent(chunk.TunnelArchGroup.transform, false);
                roof.transform.localPosition = new Vector3(0f, 8.6f, z);
                roof.transform.localScale = new Vector3(_roadHalfWidth * 2f + 6f, 0.9f, 3.2f);
                roof.GetComponent<MeshRenderer>().sharedMaterial = guardrailMaterial;

                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(lamp.GetComponent<Collider>());
                lamp.transform.SetParent(chunk.TunnelArchGroup.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 8.05f, z);
                lamp.transform.localScale = new Vector3(5.5f, 0.22f, 0.9f);
                lamp.GetComponent<MeshRenderer>().sharedMaterial = lampGlowMaterial;
            }
            chunk.TunnelArchGroup.SetActive(false);

            return chunk;
        }

        private void BuildRailAndShoulder(Transform parent, float side)
        {
            float railX = side * (_roadHalfWidth + 0.35f);
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = side < 0f ? "GuardrailLeft" : "GuardrailRight";
            Destroy(rail.GetComponent<Collider>());
            rail.transform.SetParent(parent, false);
            rail.transform.localPosition = new Vector3(railX, 0.52f, chunkLength * 0.5f);
            rail.transform.localScale = new Vector3(0.28f, 0.65f, chunkLength);
            rail.GetComponent<MeshRenderer>().sharedMaterial = guardrailMaterial;

            // Highway lamp posts every chunk
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = side < 0f ? "LampPoleLeft" : "LampPoleRight";
            Destroy(pole.GetComponent<Collider>());
            pole.transform.SetParent(parent, false);
            pole.transform.localPosition = new Vector3(side * (_roadHalfWidth + 1.15f), 4.2f, chunkLength * 0.5f);
            pole.transform.localScale = new Vector3(0.18f, 8.4f, 0.18f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = guardrailMaterial;

            var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(parent, false);
            bulb.transform.localPosition = new Vector3(side * (_roadHalfWidth + 0.15f), 8.25f, chunkLength * 0.5f);
            bulb.transform.localScale = new Vector3(1.6f, 0.18f, 0.45f);
            bulb.GetComponent<MeshRenderer>().sharedMaterial = lampGlowMaterial;
        }

        private void PopulateChunkTerrainAndProps(Chunk c, in BiomeBlend blend)
        {
            UpdateSideTerrainMesh(c.LeftTerrainMesh, side: -1f, c.WorldStartZ, blend);
            UpdateSideTerrainMesh(c.RightTerrainMesh, side: +1f, c.WorldStartZ, blend);

            if (c.TunnelArchGroup != null)
            {
                c.TunnelArchGroup.SetActive(blend.IsMostlyTunnel);
            }

            // Deterministic FastNoiseLite prop scatter along shoulders
            for (int i = 0; i < c.Props.Count; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                float slotT = (i / 2 + 0.5f) / (c.Props.Count * 0.5f);
                float localZ = slotT * chunkLength;
                float latX = side * (_roadHalfWidth + shoulderWidth + 5.5f + (i % 3) * 6.5f);
                float worldZ = c.WorldStartZ + localZ;

                bool show = !blend.IsMostlyTunnel && _noise.ShouldSpawnProp(latX, worldZ, blend, out float scale, out float yaw);
                Transform prop = c.Props[i];
                prop.gameObject.SetActive(show);
                if (show)
                {
                    float y = _noise.SampleTerrainHeight(latX, worldZ, _roadHalfWidth, shoulderWidth, blend);
                    prop.localPosition = new Vector3(latX, y + scale * 1.4f, localZ);
                    prop.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    prop.localScale = new Vector3(scale * 1.25f, scale * 2.1f, scale * 1.25f);
                }
            }
        }

        private void UpdateSideTerrainMesh(Mesh mesh, float side, float worldStartZ, in BiomeBlend blend)
        {
            int cols = terrainSamplesX + 1;
            int rows = terrainSamplesZ + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var colors = new Color[cols * rows];
            var tris = new int[terrainSamplesX * terrainSamplesZ * 6];

            Color lowCol = BiomeManager.ToColor(blend.GroundLowColor);
            Color highCol = BiomeManager.ToColor(blend.GroundHighColor);

            float startX = side * (_roadHalfWidth + 0.2f);
            for (int r = 0; r < rows; r++)
            {
                float tz = r / (float)terrainSamplesZ;
                float localZ = tz * chunkLength;
                float worldZ = worldStartZ + localZ;

                for (int c = 0; c < cols; c++)
                {
                    float tx = c / (float)terrainSamplesX;
                    float lateralX = startX + side * (tx * terrainSideWidth);
                    float y = _noise.SampleTerrainHeight(lateralX, worldZ, _roadHalfWidth, shoulderWidth, blend);
                    float colFactor = _noise.SampleTerrainColorFactor(y, lateralX, worldZ, blend);

                    int idx = r * cols + c;
                    verts[idx] = new Vector3(lateralX, y, localZ);
                    uvs[idx] = new Vector2(tx * 4f, worldZ * 0.05f);
                    colors[idx] = Color.Lerp(lowCol, highCol, colFactor);
                }
            }

            int ti = 0;
            for (int r = 0; r < terrainSamplesZ; r++)
            {
                for (int c = 0; c < terrainSamplesX; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;

                    if (side > 0f)
                    {
                        tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                        tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                    }
                    else
                    {
                        tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                        tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                    }
                }
            }

            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static Mesh BuildFlatRoadMesh(float width, float length)
        {
            float hw = width * 0.5f;
            var mesh = new Mesh { name = "HighwayDeck" };
            mesh.vertices = new[]
            {
                new Vector3(-hw, 0f, 0f),
                new Vector3( hw, 0f, 0f),
                new Vector3(-hw, 0f, length),
                new Vector3( hw, 0f, length)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 2f),
                new Vector2(1f, 2f)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Shader FindDefaultShader()
        {
            return Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
        }

        private static void SetBaseMap(Material mat, Texture2D tex, Color tint)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            SetColor(mat, tint);
        }

        private static void SetColor(Material mat, Color col)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        }

        private static void SetNormalMap(Material mat, Texture2D normal)
        {
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        private static void SetSmoothness(Material mat, float val)
        {
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", val);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", val);
        }
    }
}
