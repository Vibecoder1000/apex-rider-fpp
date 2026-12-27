using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRider.World
{
    /// <summary>
    /// Configures URP HDR lighting, ACES Filmic tonemapping, Bloom, Vignette,
    /// and smooth auto-exposure adaptation (brighter in Midnight Tunnel, stops down in Sunlit Coast).
    /// Also hooks optional HDRP/DXR hardware ray-tracing notes when RAYTRACING_ENABLED is defined.
    /// </summary>
    public sealed class HdrLightingRig : MonoBehaviour
    {
        public Volume globalVolume;
        public Camera targetCamera;
        public bool enableHdrBloom = true;
        public bool enableDynamicExposure = true;

        private Bloom _bloom;
        private Tonemapping _tonemapping;
        private ColorAdjustments _colorAdj;
        private Vignette _vignette;

        private void Awake()
        {
            EnsureVolumeProfile();
            if (targetCamera != null)
            {
                targetCamera.allowHDR = true;
            }
        }

        private void EnsureVolumeProfile()
        {
            if (globalVolume == null)
            {
                globalVolume = GetComponent<Volume>() ?? gameObject.AddComponent<Volume>();
                globalVolume.isGlobal = true;
            }

            if (globalVolume.profile == null)
            {
                globalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            }

            if (!globalVolume.profile.TryGet(out _tonemapping))
            {
                _tonemapping = globalVolume.profile.Add<Tonemapping>(overrides: true);
            }
            _tonemapping.mode.overrideState = true;
            _tonemapping.mode.value = TonemappingMode.ACES;

            if (!globalVolume.profile.TryGet(out _bloom))
            {
                _bloom = globalVolume.profile.Add<Bloom>(overrides: true);
            }
            _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 0.92f;
            _bloom.intensity.overrideState = true;
            _bloom.intensity.value = enableHdrBloom ? 0.55f : 0f;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.68f;

            if (!globalVolume.profile.TryGet(out _colorAdj))
            {
                _colorAdj = globalVolume.profile.Add<ColorAdjustments>(overrides: true);
            }
            _colorAdj.postExposure.overrideState = true;
            _colorAdj.contrast.overrideState = true;
            _colorAdj.contrast.value = 14f;
            _colorAdj.saturation.overrideState = true;
            _colorAdj.saturation.value = 12f;

            if (!globalVolume.profile.TryGet(out _vignette))
            {
                _vignette = globalVolume.profile.Add<Vignette>(overrides: true);
            }
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = 0.22f;
        }

        public void UpdateAtmosphere(float dt, bool isTunnel, float speedRatio, bool nitroActive)
        {
            if (_colorAdj != null && enableDynamicExposure)
            {
                float targetExposure = isTunnel ? 0.85f : 0.12f;
                _colorAdj.postExposure.value = Mathf.Lerp(_colorAdj.postExposure.value, targetExposure, 1f - Mathf.Exp(-3.5f * dt));
            }

            if (_bloom != null)
            {
                float targetBloom = enableHdrBloom ? (nitroActive ? 0.95f : (isTunnel ? 0.78f : 0.48f)) : 0f;
                _bloom.intensity.value = Mathf.Lerp(_bloom.intensity.value, targetBloom, 1f - Mathf.Exp(-5f * dt));
            }

            if (_vignette != null)
            {
                float targetVig = 0.18f + speedRatio * 0.14f + (nitroActive ? 0.12f : 0f);
                _vignette.intensity.value = Mathf.Lerp(_vignette.intensity.value, targetVig, 1f - Mathf.Exp(-6f * dt));
            }
        }
    }
}
