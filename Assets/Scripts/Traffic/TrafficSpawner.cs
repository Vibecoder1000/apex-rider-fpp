using System.Collections.Generic;
using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.Traffic
{
    /// <summary>
    /// Object-pooled highway traffic spawner backed by TrafficWavePlanner
    /// (guarantees an open escape corridor on every wave).
    /// </summary>
    public sealed class TrafficSpawner : MonoBehaviour
    {
        public int poolSize = 28;
        public float spawnDistanceZ = 210f;
        public float despawnBehindZ = -26f;
        public float baseWaveIntervalMeters = 42f;

        public IReadOnlyList<TrafficVehicle> ActiveVehicles => _active;

        private readonly List<TrafficVehicle> _pool = new List<TrafficVehicle>();
        private readonly List<TrafficVehicle> _active = new List<TrafficVehicle>();
        private readonly List<PlannedVehicle> _waveBuffer = new List<PlannedVehicle>(8);

        private TrafficWavePlanner _planner;
        private int _laneCount = 4;
        private float _laneWidth = 3.5f;
        private float _distSinceLastWave;
        private bool _poolBuilt;

        public void Initialize(int laneCount, float laneWidth, bool twoWayMode, int seed)
        {
            _laneCount = laneCount;
            _laneWidth = laneWidth;
            _planner = new TrafficWavePlanner(laneCount, twoWayMode, seed);
            BuildPoolIfNeeded();
            ResetTraffic();
        }

        private void BuildPoolIfNeeded()
        {
            if (_poolBuilt) return;
            _poolBuilt = true;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");

            var bodyMat = new Material(shader) { name = "Mat_TrafficBody" };
            var tailMat = CreateEmissive(shader, "Mat_TailLight", new Color(1.0f, 0.12f, 0.08f), 2.4f);
            var headMat = CreateEmissive(shader, "Mat_HeadLight", new Color(1.0f, 0.96f, 0.85f), 2.8f);
            var blinkMat = CreateEmissive(shader, "Mat_Blinker", new Color(1.0f, 0.62f, 0.05f), 3.0f);

            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"TrafficVehicle_{i:00}");
                go.transform.SetParent(transform, false);
                var v = go.AddComponent<TrafficVehicle>();
                v.BuildProceduralVisuals(bodyMat, tailMat, headMat, blinkMat);
                go.SetActive(false);
                _pool.Add(v);
            }
        }

        public void ResetTraffic()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                _active[i].gameObject.SetActive(false);
                _pool.Add(_active[i]);
            }
            _active.Clear();
            _distSinceLastWave = 0f;

            // Pre-populate 3 welcoming waves ahead so the highway feels alive immediately
            SpawnWave(spawnZ: 85f, densityMult: 0.9f, distanceMeters: 0f);
            SpawnWave(spawnZ: 140f, densityMult: 1.0f, distanceMeters: 0f);
            SpawnWave(spawnZ: 195f, densityMult: 1.0f, distanceMeters: 0f);
        }

        public void Tick(float dt, float playerWorldMoveZ, float playerSpeedKmh, float distanceMeters, float densityMult)
        {
            _distSinceLastWave += playerWorldMoveZ;

            float targetInterval = Mathf.Max(26f, baseWaveIntervalMeters / Mathf.Clamp(densityMult, 0.8f, 1.8f));
            if (_distSinceLastWave >= targetInterval)
            {
                _distSinceLastWave = 0f;
                SpawnWave(spawnDistanceZ, densityMult, distanceMeters);
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                TrafficVehicle v = _active[i];
                v.Tick(dt, playerWorldMoveZ);
                if (v.transform.position.z < despawnBehindZ)
                {
                    v.gameObject.SetActive(false);
                    _active.RemoveAt(i);
                    _pool.Add(v);
                }
            }
        }

        public bool HasIncomingThreatInLane(float playerX, float laneWidth, bool twoWayMode)
        {
            if (!twoWayMode) return false;
            float thresholdX = laneWidth * 0.55f;
            for (int i = 0; i < _active.Count; i++)
            {
                TrafficVehicle v = _active[i];
                if (!v.IsOncoming) continue;
                float z = v.transform.position.z;
                if (z > 4f && z < 115f && Mathf.Abs(v.transform.position.x - playerX) < thresholdX)
                {
                    return true;
                }
            }
            return false;
        }

        private void SpawnWave(float spawnZ, float densityMult, float distanceMeters)
        {
            if (_planner == null) return;
            _planner.PlanWave(_waveBuffer, densityMult, distanceMeters);

            for (int i = 0; i < _waveBuffer.Count; i++)
            {
                if (_pool.Count == 0) break;
                PlannedVehicle plan = _waveBuffer[i];
                TrafficVehicle v = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);

                float laneX = LaneCenterX(plan.LaneIndex, _laneCount, _laneWidth);
                v.Activate(plan, laneX, spawnZ + plan.LongitudinalOffset, _laneCount, _laneWidth);
                _active.Add(v);
            }
        }

        public static float LaneCenterX(int laneIndex, int laneCount, float laneWidth)
        {
            float halfTotal = (laneCount * laneWidth) * 0.5f;
            return -halfTotal + (laneIndex + 0.5f) * laneWidth;
        }

        private static Material CreateEmissive(Shader shader, string name, Color col, float intensity)
        {
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * intensity);
            }
            return mat;
        }
    }
}
