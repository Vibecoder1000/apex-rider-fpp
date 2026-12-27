using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.Traffic
{
    /// <summary>
    /// Individual lane-following highway vehicle with emissive lights,
    /// blinking amber turn-signal telegraphing before lane changes, and near-miss tracking.
    /// </summary>
    public sealed class TrafficVehicle : MonoBehaviour
    {
        public VehicleArchetype Archetype { get; private set; }
        public int LaneIndex { get; private set; }
        public float SpeedKmh { get; private set; }
        public bool IsOncoming { get; private set; }
        public bool NearMissAwarded { get; set; }
        public float HalfWidth { get; private set; } = 0.95f;
        public float HalfLength { get; private set; } = 2.2f;

        private Transform _body;
        private Renderer _bodyRenderer;
        private GameObject _leftBlinker;
        private GameObject _rightBlinker;
        private BoxCollider _boxCollider;

        private bool _willChangeLane;
        private int _targetLaneIndex;
        private float _laneWidth;
        private int _laneCount;
        private float _telegraphTimer;
        private float _blinkPhase;
        private bool _changingNow;

        private static readonly Color[] Palette =
        {
            new Color(0.86f, 0.22f, 0.20f),
            new Color(0.18f, 0.45f, 0.85f),
            new Color(0.92f, 0.72f, 0.14f),
            new Color(0.22f, 0.68f, 0.46f),
            new Color(0.90f, 0.90f, 0.92f),
            new Color(0.32f, 0.34f, 0.40f),
            new Color(0.92f, 0.44f, 0.16f)
        };

        public void BuildProceduralVisuals(Material sharedMat, Material tailMat, Material headMat, Material blinkMat)
        {
            gameObject.tag = "Traffic";
            _boxCollider = gameObject.AddComponent<BoxCollider>();
            _boxCollider.isTrigger = true;

            var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyGo.name = "Body";
            Destroy(bodyGo.GetComponent<Collider>());
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;
            _bodyRenderer = bodyGo.GetComponent<Renderer>();
            _bodyRenderer.sharedMaterial = sharedMat;

            // Tail lights (rear visible in same-direction) & Head lights (front visible in oncoming)
            CreateLightStrip("TailLights", new Vector3(0f, 0.85f, -0.52f), tailMat);
            CreateLightStrip("HeadLights", new Vector3(0f, 0.82f, 0.52f), headMat);

            _leftBlinker = CreateBlinker("LeftBlinker", new Vector3(-0.46f, 0.85f, -0.53f), blinkMat);
            _rightBlinker = CreateBlinker("RightBlinker", new Vector3(0.46f, 0.85f, -0.53f), blinkMat);
        }

        private void CreateLightStrip(string name, Vector3 normalizedOffset, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_body, false);
            go.transform.localPosition = new Vector3(normalizedOffset.x, 0.05f, normalizedOffset.z);
            go.transform.localScale = new Vector3(0.78f, 0.16f, 0.06f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private GameObject CreateBlinker(string name, Vector3 normalizedOffset, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_body, false);
            go.transform.localPosition = new Vector3(normalizedOffset.x, 0.16f, normalizedOffset.z);
            go.transform.localScale = new Vector3(0.18f, 0.18f, 0.07f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.SetActive(false);
            return go;
        }

        public void Activate(in PlannedVehicle plan, float laneX, float spawnZ, int laneCount, float laneWidth)
        {
            Archetype = plan.Archetype;
            LaneIndex = plan.LaneIndex;
            SpeedKmh = plan.SpeedKmh;
            IsOncoming = plan.IsOncoming;
            _willChangeLane = plan.WillChangeLane;
            _targetLaneIndex = plan.TargetLaneIndex;
            _laneCount = laneCount;
            _laneWidth = laneWidth;
            _telegraphTimer = 1.2f;
            _blinkPhase = 0f;
            _changingNow = false;
            NearMissAwarded = false;

            ApplyArchetypeDimensions(plan.Archetype);

            var block = new MaterialPropertyBlock();
            Color col = Palette[Random.Range(0, Palette.Length)];
            block.SetColor("_BaseColor", col);
            block.SetColor("_Color", col);
            _bodyRenderer.SetPropertyBlock(block);

            transform.position = new Vector3(laneX, 0f, spawnZ);
            transform.rotation = IsOncoming ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            _leftBlinker.SetActive(false);
            _rightBlinker.SetActive(false);
            gameObject.SetActive(true);
        }

        private void ApplyArchetypeDimensions(VehicleArchetype type)
        {
            Vector3 size = type switch
            {
                VehicleArchetype.Compact => new Vector3(1.75f, 1.38f, 3.6f),
                VehicleArchetype.Sedan => new Vector3(1.88f, 1.44f, 4.4f),
                VehicleArchetype.SUV => new Vector3(2.05f, 1.82f, 4.7f),
                VehicleArchetype.Van => new Vector3(2.10f, 2.25f, 5.2f),
                VehicleArchetype.Bus => new Vector3(2.45f, 3.10f, 10.5f),
                VehicleArchetype.Truck => new Vector3(2.40f, 3.00f, 11.2f),
                _ => new Vector3(1.88f, 1.45f, 4.4f)
            };

            HalfWidth = size.x * 0.5f;
            HalfLength = size.z * 0.5f;

            _body.localScale = size;
            _body.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            _boxCollider.size = size * 0.96f;
            _boxCollider.center = new Vector3(0f, size.y * 0.5f, 0f);
        }

        public void Tick(float dt, float playerWorldMoveZ)
        {
            float vehicleMoveZ = (SpeedKmh / 3.6f) * dt;
            float deltaZ = IsOncoming ? -(playerWorldMoveZ + vehicleMoveZ) : (vehicleMoveZ - playerWorldMoveZ);
            Vector3 pos = transform.position;
            pos.z += deltaZ;

            // Telegraph lane changes with amber blinkers for 1.2s when within readable range
            if (_willChangeLane && pos.z < 115f && pos.z > 12f)
            {
                _blinkPhase += dt * 7f;
                bool blinkOn = Mathf.Sin(_blinkPhase) > 0f;
                bool movingRight = _targetLaneIndex > LaneIndex;
                _leftBlinker.SetActive(!movingRight && blinkOn);
                _rightBlinker.SetActive(movingRight && blinkOn);

                if (!_changingNow)
                {
                    _telegraphTimer -= dt;
                    if (_telegraphTimer <= 0f)
                    {
                        _changingNow = true;
                    }
                }
                else
                {
                    float targetX = TrafficSpawner.LaneCenterX(_targetLaneIndex, _laneCount, _laneWidth);
                    pos.x = Mathf.MoveTowards(pos.x, targetX, 2.8f * dt);
                    if (Mathf.Abs(pos.x - targetX) < 0.04f)
                    {
                        pos.x = targetX;
                        LaneIndex = _targetLaneIndex;
                        _willChangeLane = false;
                        _leftBlinker.SetActive(false);
                        _rightBlinker.SetActive(false);
                    }
                }
            }

            transform.position = pos;
        }
    }
}
