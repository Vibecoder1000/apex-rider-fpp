using ApexRider.Core;
using ApexRider.Core.Simulation;
using UnityEngine;

namespace ApexRider.Player
{
    /// <summary>
    /// Visceral first-person helmet camera.
    /// Uses FastNoiseLite (via HighwayNoiseField) for organic road vibration & speed turbulence
    /// instead of synthetic random jitter.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BikeCameraFPP : MonoBehaviour
    {
        private Camera _cam;
        private HighwayNoiseField _noise;
        private BikeStats _stats;
        private Vector3 _baseLocalPos;

        private float _impulseStrength;
        private float _impulseTimer;
        private float _impulseDuration;
        private bool _isCrashTumbling;
        private float _crashTime;

        public void Initialize(HighwayNoiseField noise, BikeStats stats)
        {
            _cam = GetComponent<Camera>();
            _noise = noise;
            _stats = stats;
            _baseLocalPos = transform.localPosition;
            _isCrashTumbling = false;
            _impulseStrength = 0f;
            _impulseTimer = 0f;
            if (_cam != null && _stats != null) _cam.fieldOfView = _stats.baseFov;
        }

        public void TriggerImpulse(float strength, float duration)
        {
            _impulseStrength = Mathf.Max(_impulseStrength, strength);
            _impulseDuration = Mathf.Max(0.05f, duration);
            _impulseTimer = _impulseDuration;
        }

        public void TriggerCrashShake()
        {
            _isCrashTumbling = true;
            _crashTime = 0f;
            TriggerImpulse(1.35f, 0.75f);
        }

        public void UpdateCamera(
            float dt,
            float runTime,
            float speedRatio,
            float normalizedLean,
            float pitchDeg,
            bool nitroActive)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_isCrashTumbling) _isCrashTumbling = false;

            float baseFov = _stats != null ? _stats.baseFov : 62f;
            float topFov = _stats != null ? _stats.topSpeedFov : 84f;
            float nitroFov = _stats != null ? _stats.nitroFov : 92f;
            float targetFov = nitroActive ? nitroFov : Mathf.Lerp(baseFov, topFov, speedRatio * speedRatio);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1f - Mathf.Exp(-6.5f * dt));

            float shakeX = 0f, shakeY = 0f, shakeRoll = 0f;
            if (_noise != null)
            {
                _noise.SampleHelmetShake(runTime, speedRatio, nitroActive, out shakeX, out shakeY, out shakeRoll);
            }

            if (_impulseTimer > 0f)
            {
                _impulseTimer -= dt;
                float env = Mathf.Clamp01(_impulseTimer / Mathf.Max(0.01f, _impulseDuration));
                float punch = env * env * _impulseStrength;
                shakeX += Mathf.Sin(runTime * 48f) * 0.08f * punch;
                shakeY += Mathf.Cos(runTime * 61f) * 0.06f * punch;
                shakeRoll += Mathf.Sin(runTime * 34f) * 3.5f * punch;
            }
            else
            {
                _impulseStrength = 0f;
            }

            float leanRoll = -normalizedLean * 14f;
            transform.localPosition = _baseLocalPos + new Vector3(shakeX + normalizedLean * 0.14f, shakeY, nitroActive ? -0.05f : 0f);
            transform.localRotation = Quaternion.Euler(-pitchDeg * 0.55f, normalizedLean * 1.8f, leanRoll + shakeRoll);
        }

        private void LateUpdate()
        {
            if (!_isCrashTumbling) return;
            _crashTime += Time.unscaledDeltaTime;
            float decay = Mathf.Exp(-3.0f * _crashTime);
            transform.localPosition = _baseLocalPos + new Vector3(
                Mathf.Sin(_crashTime * 32f) * 0.25f * decay,
                -Mathf.Min(0.42f, _crashTime * 0.7f),
                0f);
            transform.localRotation = Quaternion.Euler(
                Mathf.Lerp(0f, -22f, 1f - decay),
                Mathf.Sin(_crashTime * 19f) * 14f * decay,
                Mathf.Lerp(0f, 38f, 1f - decay));
        }
    }
}
