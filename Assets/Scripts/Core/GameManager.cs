using ApexRider.Core.Simulation;
using ApexRider.Player;
using ApexRider.Traffic;
using ApexRider.UI;
using ApexRider.VFX;
using ApexRider.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRider.Core
{
    public enum GameState
    {
        Playing,
        Paused,
        Crashed
    }

    /// <summary>
    /// Top-level orchestrator connecting PureSimulation (ScoreCalculator, HighwayNoiseField, BiomeProfile)
    /// with the Unity FPP bike, pooled highway, traffic AI, Effekseer/fallback VFX, audio, and HUD.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Core References")]
        public BikeStats activeBikeStats;
        public BikeController bikeController;
        public BikeCameraFPP bikeCamera;
        public BikeAudio bikeAudio;
        public RoadChunkPool roadChunkPool;
        public BiomeManager biomeManager;
        public HdrLightingRig hdrLightingRig;
        public TrafficSpawner trafficSpawner;
        public NearMissDetector nearMissDetector;
        public EffekseerVfxBridge vfxBridge;
        public HUDController hudController;
        public DiegeticDashUI diegeticDash;

        [Header("Run Config")]
        public int worldSeed = 2026;
        public bool twoWayMode = true;
        public float laneWidth = 3.5f;
        public int laneCount = 4;

        public GameState State { get; private set; } = GameState.Playing;
        public HighwayNoiseField NoiseField { get; private set; }
        public ScoreCalculator Score { get; private set; }
        public SaveData Save { get; private set; }

        public float RoadHalfWidth => (laneCount * laneWidth) * 0.5f;
        public int LastCreditsEarned { get; private set; }
        public bool LastRunWasNewBest { get; private set; }

        private float _runTime;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Save = SaveSystem.Load();
            NoiseField = new HighwayNoiseField(worldSeed);
            Score = new ScoreCalculator();
            twoWayMode = Save.twoWayModePreferred;

            if (activeBikeStats == null)
            {
                activeBikeStats = ScriptableObject.CreateInstance<BikeStats>();
            }
        }

        private void Start()
        {
            InitializeSubsystems();
            StartNewRun();
        }

        private void InitializeSubsystems()
        {
            if (biomeManager != null)
            {
                biomeManager.Initialize();
            }

            if (roadChunkPool != null)
            {
                roadChunkPool.Initialize(NoiseField, laneCount, laneWidth, twoWayMode);
            }

            if (bikeController != null)
            {
                bikeController.Initialize(activeBikeStats, Save, RoadHalfWidth, Score);
                bikeController.OnCrash += HandleCrash;
                bikeController.OnGuardrailScrape += HandleGuardrailScrape;
            }

            if (bikeCamera != null)
            {
                bikeCamera.Initialize(NoiseField, activeBikeStats);
            }

            if (trafficSpawner != null)
            {
                trafficSpawner.Initialize(laneCount, laneWidth, twoWayMode, worldSeed);
            }

            if (nearMissDetector != null)
            {
                nearMissDetector.OnNearMiss += HandleNearMiss;
            }
        }

        private void OnDestroy()
        {
            if (bikeController != null)
            {
                bikeController.OnCrash -= HandleCrash;
                bikeController.OnGuardrailScrape -= HandleGuardrailScrape;
            }
            if (nearMissDetector != null)
            {
                nearMissDetector.OnNearMiss -= HandleNearMiss;
            }
        }

        public void StartNewRun()
        {
            Time.timeScale = 1f;
            State = GameState.Playing;
            _runTime = 0f;
            LastCreditsEarned = 0;
            LastRunWasNewBest = false;

            Score.Reset();
            vfxBridge?.StopAll();

            if (bikeController != null) bikeController.ResetBike();
            if (roadChunkPool != null) roadChunkPool.ResetRoad();
            if (trafficSpawner != null) trafficSpawner.ResetTraffic();
            if (nearMissDetector != null) nearMissDetector.ResetDetector();
            if (biomeManager != null) biomeManager.ApplyAtDistance(0f);
            if (hudController != null)
            {
                hudController.HideCrashOverlay();
                hudController.HidePauseOverlay();
                hudController.SetModeLabel(twoWayMode ? "TWO-WAY • 2X ONCOMING" : "ONE-WAY");
            }
        }

        public void ToggleModeAndRestart()
        {
            twoWayMode = !twoWayMode;
            Save.twoWayModePreferred = twoWayMode;
            SaveSystem.Save(Save);

            if (roadChunkPool != null) roadChunkPool.Initialize(NoiseField, laneCount, laneWidth, twoWayMode);
            if (trafficSpawner != null) trafficSpawner.Initialize(laneCount, laneWidth, twoWayMode, worldSeed);
            StartNewRun();
        }

        public void TogglePause()
        {
            if (State == GameState.Crashed) return;

            if (State == GameState.Playing)
            {
                State = GameState.Paused;
                Time.timeScale = 0f;
                hudController?.ShowPauseOverlay();
            }
            else if (State == GameState.Paused)
            {
                State = GameState.Playing;
                Time.timeScale = 1f;
                hudController?.HidePauseOverlay();
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    TogglePause();
                }
                else if (State == GameState.Crashed && (kb.rKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    StartNewRun();
                }
                else if (kb.mKey.wasPressedThisFrame && State == GameState.Playing)
                {
                    ToggleModeAndRestart();
                }
            }

            if (State != GameState.Playing || bikeController == null) return;

            float dt = Time.deltaTime;
            _runTime += dt;

            float speedKmh = bikeController.CurrentSpeedKmh;
            float speedMs = speedKmh / 3.6f;
            float worldMoveZ = speedMs * dt;
            bool inOncoming = twoWayMode && bikeController.LateralX < 0f;

            // Update score, combo timer & Nitro meter
            Score.Tick(new ScoreTickInput(
                dt,
                speedKmh,
                inOncoming,
                bikeController.IsWheelie,
                bikeController.IsNitroActive));

            float distance = Score.DistanceMeters;
            BiomeBlend blend = biomeManager != null
                ? biomeManager.ApplyAtDistance(distance)
                : BiomeProfile.EvaluateAtDistance(distance);

            // Scroll floating-origin road & traffic toward camera
            roadChunkPool?.ScrollAndRecycle(worldMoveZ, distance, blend);
            trafficSpawner?.Tick(dt, worldMoveZ, speedKmh, distance, blend.TrafficDensityMultiplier);

            // Update organic FPP camera, procedural audio, VFX speed lines, and HUD
            float speedRatio = Mathf.Clamp01((speedKmh - 50f) / Mathf.Max(1f, activeBikeStats.EffectiveTopSpeed(Save.engineUpgradeLevel) - 50f));
            bikeCamera?.UpdateCamera(
                dt,
                _runTime,
                speedRatio,
                bikeController.NormalizedLean,
                bikeController.CurrentPitchDeg,
                bikeController.IsNitroActive);

            bikeAudio?.UpdateAudio(speedRatio, bikeController.IsNitroActive, bikeController.IsBraking);
            vfxBridge?.UpdateContinuousVfx(speedRatio, bikeController.IsNitroActive);
            hdrLightingRig?.UpdateAtmosphere(dt, blend.IsMostlyTunnel, speedRatio, bikeController.IsNitroActive);

            bool oncomingThreatAhead = trafficSpawner != null &&
                trafficSpawner.HasIncomingThreatInLane(bikeController.LateralX, laneWidth, twoWayMode);

            hudController?.UpdateHUD(
                Score,
                speedKmh,
                bikeController.IsNitroActive,
                inOncoming,
                oncomingThreatAhead,
                blend.Current.DisplayName);

            diegeticDash?.UpdateDash(
                speedKmh,
                speedRatio,
                Score.NitroCharge,
                bikeController.IsNitroActive);
        }

        private void HandleNearMiss(Vector3 worldPos, float relativeSpeedMs)
        {
            if (State != GameState.Playing || bikeController == null) return;

            bool inOncoming = twoWayMode && bikeController.LateralX < 0f;
            int bonus = Score.RegisterNearMiss(bikeController.CurrentSpeedKmh, inOncoming);
            if (bonus <= 0) return;

            bikeCamera?.TriggerImpulse(0.45f, 0.22f);
            bikeController.Suspension.AddImpulse(0.28f, -0.22f);
            bikeAudio?.PlayNearMissWhoosh(relativeSpeedMs);
            vfxBridge?.PlayNearMissSparks(worldPos);
            hudController?.ShowNearMissPopup($"+{bonus}  NEAR MISS x{Score.ComboMultiplier}");
        }

        private void HandleGuardrailScrape(Vector3 contactPoint)
        {
            bikeCamera?.TriggerImpulse(0.28f, 0.14f);
            bikeController?.Suspension.AddImpulse(0.42f, 0.35f);
            bikeAudio?.PlayScrapeTick();
            vfxBridge?.PlayNearMissSparks(contactPoint);
        }

        private void HandleCrash(Vector3 impactPoint)
        {
            if (State == GameState.Crashed) return;
            State = GameState.Crashed;

            bikeCamera?.TriggerCrashShake();
            bikeAudio?.PlayCrash();
            vfxBridge?.PlayCrashBurst(impactPoint);

            int finalScore = Mathf.RoundToInt(Score.TotalScore);
            LastCreditsEarned = Score.CalculateCreditsEarned();
            LastRunWasNewBest = finalScore > Save.bestScore;

            Save.credits += LastCreditsEarned;
            if (finalScore > Save.bestScore) Save.bestScore = finalScore;
            if (Score.DistanceMeters > Save.bestDistanceMeters) Save.bestDistanceMeters = Score.DistanceMeters;
            if (Score.MaxComboReached > Save.bestCombo) Save.bestCombo = Score.MaxComboReached;
            SaveSystem.Save(Save);

            hudController?.ShowCrashOverlay(
                finalScore,
                Score.DistanceMeters,
                Score.NearMissCount,
                Score.MaxComboReached,
                LastCreditsEarned,
                Save.bestScore,
                Save.credits,
                LastRunWasNewBest);
        }
    }
}
