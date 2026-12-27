using System;
using ApexRider.Core;
using ApexRider.Core.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRider.Player
{
    /// <summary>
    /// Responsive FPP arcade motorcycle controller.
    /// Keeps the bike near Z=0 while the highway treadmill scrolls toward it (zero float drift).
    /// Supports keyboard, gamepad, and optional mobile virtual/tilt inputs.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class BikeController : MonoBehaviour
    {
        public event Action<Vector3> OnCrash;
        public event Action<Vector3> OnGuardrailScrape;

        [Header("Visual Pivot (handlebars + cockpit)")]
        public Transform cockpitPivot;
        public float bikeHalfWidth = 0.42f;
        public float guardrailMargin = 0.25f;

        public float CurrentSpeedKmh { get; private set; }
        public float LateralX { get; private set; }
        public float NormalizedLean { get; private set; }
        public float CurrentPitchDeg { get; private set; }
        public bool IsBraking { get; private set; }
        public bool IsWheelie { get; private set; }
        public bool IsNitroActive { get; private set; }
        public SuspensionPhysics Suspension { get; } = new SuspensionPhysics();

        private BikeStats _stats;
        private SaveData _save;
        private ScoreCalculator _score;
        private float _maxLateralX;
        private float _lateralVel;
        private float _scrapeCooldown;
        private bool _crashed;
        private bool _nitroLatched;
        private float _prevSpeedKmh;
        private float _runDistForBumps;

        // External mobile/UI touch overrides
        private float _virtualSteer;
        private bool _virtualBrake;
        private bool _virtualNitro;
        private bool _virtualWheelie;

        public void Initialize(BikeStats stats, SaveData save, float roadHalfWidth, ScoreCalculator score)
        {
            _stats = stats;
            _save = save;
            _score = score;
            _maxLateralX = Mathf.Max(1.5f, roadHalfWidth - bikeHalfWidth - guardrailMargin);
            ResetBike();
        }

        public void ResetBike()
        {
            _crashed = false;
            _nitroLatched = false;
            LateralX = Mathf.Min(1.75f, _maxLateralX * 0.4f); // Start in right same-direction lane
            _lateralVel = 0f;
            NormalizedLean = 0f;
            CurrentPitchDeg = 0f;
            CurrentSpeedKmh = _stats != null ? _stats.minCruiseSpeedKmh + 28f : 90f;
            IsBraking = false;
            IsWheelie = false;
            IsNitroActive = false;
            _scrapeCooldown = 0f;
            _prevSpeedKmh = CurrentSpeedKmh;
            _runDistForBumps = 0f;
            Suspension.Reset();

            transform.position = new Vector3(LateralX, 0f, 0f);
            transform.rotation = Quaternion.identity;
            if (cockpitPivot != null)
            {
                cockpitPivot.localPosition = Vector3.zero;
                cockpitPivot.localRotation = Quaternion.identity;
            }
        }

        public void SetVirtualInputs(float steer, bool brake, bool nitro, bool wheelie)
        {
            _virtualSteer = Mathf.Clamp(steer, -1f, 1f);
            _virtualBrake = brake;
            _virtualNitro = nitro;
            _virtualWheelie = wheelie;
        }

        private void Update()
        {
            if (_crashed || _stats == null) return;

            float dt = Time.deltaTime;
            ReadInputs(out float steerInput, out bool throttle, out bool brake, out bool nitroHeld, out bool wheelieHeld);

            IsBraking = brake;
            IsWheelie = wheelieHeld && !brake && CurrentSpeedKmh >= 85f;

            // Nitro hysteresis so tapping feels responsive without flickering at 0%.
            if (nitroHeld && _score != null)
            {
                if (_nitroLatched || _score.CanActivateNitro)
                {
                    _nitroLatched = _score.NitroCharge > 0.01f;
                }
            }
            else
            {
                _nitroLatched = false;
            }
            IsNitroActive = _nitroLatched && !brake;

            // Speed update (auto-cruise bias feels great on endless highway; throttle pushes to top speed)
            float baseTop = _stats.EffectiveTopSpeed(_save != null ? _save.engineUpgradeLevel : 0);
            float nitroBonus = IsNitroActive ? _stats.EffectiveNitroBonus(_save != null ? _save.nitroUpgradeLevel : 0) : 0f;
            float maxSpeed = baseTop + nitroBonus;
            float accel = _stats.accelerationKmhPerSec * (IsNitroActive ? 2.1f : 1.0f);
            float brakeDecel = _stats.EffectiveBrake(_save != null ? _save.brakeUpgradeLevel : 0);

            if (brake)
            {
                CurrentSpeedKmh = Mathf.Max(_stats.minCruiseSpeedKmh * 0.55f, CurrentSpeedKmh - brakeDecel * dt);
            }
            else if (throttle || IsNitroActive)
            {
                CurrentSpeedKmh = Mathf.MoveTowards(CurrentSpeedKmh, maxSpeed, accel * dt);
            }
            else
            {
                // Gentle auto-cruise toward 55% top speed so players never stall awkwardly.
                float cruiseTarget = Mathf.Max(_stats.minCruiseSpeedKmh, baseTop * 0.58f);
                if (CurrentSpeedKmh < cruiseTarget)
                {
                    CurrentSpeedKmh = Mathf.MoveTowards(CurrentSpeedKmh, cruiseTarget, accel * 0.55f * dt);
                }
                else
                {
                    CurrentSpeedKmh = Mathf.MoveTowards(CurrentSpeedKmh, cruiseTarget, _stats.naturalDragKmhPerSec * dt);
                }
            }

            // Lateral steering & banking
            float latSpeed = _stats.EffectiveLateralSpeed(_save != null ? _save.handlingUpgradeLevel : 0);
            if (IsWheelie) latSpeed *= _stats.wheelieSteerMultiplier;

            float targetLatVel = steerInput * latSpeed;
            _lateralVel = Mathf.Lerp(_lateralVel, targetLatVel, 1f - Mathf.Exp(-_stats.lateralResponsiveness * dt));
            LateralX += _lateralVel * dt;

            // Guardrail scrape clamp (glancing sparks instead of frustrating wall death)
            if (_scrapeCooldown > 0f) _scrapeCooldown -= dt;
            if (LateralX < -_maxLateralX || LateralX > _maxLateralX)
            {
                LateralX = Mathf.Clamp(LateralX, -_maxLateralX, _maxLateralX);
                _lateralVel *= 0.25f;
                CurrentSpeedKmh = Mathf.Max(_stats.minCruiseSpeedKmh, CurrentSpeedKmh - 22f * dt);
                if (_scrapeCooldown <= 0f)
                {
                    _scrapeCooldown = 0.14f;
                    OnGuardrailScrape?.Invoke(new Vector3(LateralX + Mathf.Sign(LateralX) * bikeHalfWidth, 0.7f, 0.5f));
                }
            }

            // Smooth visual lean & pitch
            float targetLean = Mathf.Clamp(_lateralVel / Mathf.Max(1f, latSpeed), -1f, 1f);
            NormalizedLean = Mathf.Lerp(NormalizedLean, targetLean, 1f - Mathf.Exp(-10f * dt));

            float longAccelG = Mathf.Clamp(((CurrentSpeedKmh - _prevSpeedKmh) / 3.6f) / Mathf.Max(0.001f, dt) / 9.81f, -2.0f, 2.0f);
            _prevSpeedKmh = CurrentSpeedKmh;
            _runDistForBumps += (CurrentSpeedKmh / 3.6f) * dt;
            float frontBump = Mathf.Sin(_runDistForBumps * 0.65f) * 0.14f + Mathf.Sin(_runDistForBumps * 1.9f) * 0.06f;
            float rearBump = Mathf.Sin((_runDistForBumps - 1.45f) * 0.65f) * 0.14f;
            Suspension.Step(dt, longAccelG, frontBump, rearBump, Mathf.Abs(NormalizedLean), IsWheelie);

            float targetPitch = Suspension.ChassisPitchDeg;
            if (IsWheelie) targetPitch += _stats.wheeliePitchDeg * 0.72f;
            else if (brake) targetPitch += _stats.brakeDivePitchDeg * 0.35f;
            else if (throttle || IsNitroActive) targetPitch += _stats.accelSquatPitchDeg * (IsNitroActive ? 0.9f : 0.45f);

            CurrentPitchDeg = Mathf.Lerp(CurrentPitchDeg, targetPitch, 1f - Mathf.Exp(-10f * dt));

            transform.position = new Vector3(LateralX, 0f, 0f);
            if (cockpitPivot != null)
            {
                cockpitPivot.localPosition = new Vector3(0f, Suspension.ChassisHeaveMeters, 0f);
                cockpitPivot.localRotation = Quaternion.Euler(
                    -CurrentPitchDeg,
                    NormalizedLean * 2.5f,
                    -NormalizedLean * _stats.maxLeanAngleDeg);
            }
        }

        private void ReadInputs(out float steer, out bool throttle, out bool brake, out bool nitro, out bool wheelie)
        {
            steer = _virtualSteer;
            throttle = true; // default forward momentum
            brake = _virtualBrake;
            nitro = _virtualNitro;
            wheelie = _virtualWheelie;

            var kb = Keyboard.current;
            if (kb != null)
            {
                float kbSteer = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbSteer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbSteer += 1f;
                if (Mathf.Abs(kbSteer) > 0.01f) steer = kbSteer;

                throttle = kb.wKey.isPressed || kb.upArrowKey.isPressed;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brake = true;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed || kb.spaceKey.isPressed) nitro = true;
                if (kb.eKey.isPressed || kb.qKey.isPressed) wheelie = true;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                float gpSteer = gp.leftStick.x.ReadValue();
                if (Mathf.Abs(gpSteer) > 0.12f) steer = gpSteer;
                if (gp.rightTrigger.ReadValue() > 0.15f) throttle = true;
                if (gp.leftTrigger.ReadValue() > 0.15f) brake = true;
                if (gp.buttonSouth.isPressed || gp.buttonWest.isPressed) nitro = true;
                if (gp.rightShoulder.isPressed) wheelie = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_crashed) return;
            if (other.CompareTag("Traffic") || other.gameObject.layer == LayerMask.NameToLayer("Traffic"))
            {
                _crashed = true;
                IsNitroActive = false;
                Vector3 impact = other.ClosestPoint(transform.position);
                OnCrash?.Invoke(impact);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_crashed) return;
            if (collision.collider.CompareTag("Traffic"))
            {
                _crashed = true;
                IsNitroActive = false;
                Vector3 impact = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                OnCrash?.Invoke(impact);
            }
        }
    }
}
