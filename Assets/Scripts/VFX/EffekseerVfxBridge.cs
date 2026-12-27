using UnityEngine;
#if EFFEKSEER_ENABLED
using Effekseer;
#endif

namespace ApexRider.VFX
{
    /// <summary>
    /// Bridges EffekseerForUnity (org.effekseer.effekseerforunity) with procedural Unity ParticleSystem
    /// fallbacks. Drop your .efkefc assets into the Effekseer slots and run:
    ///   Tools → Apex Rider → VFX → Toggle EFFEKSEER_ENABLED Define
    /// </summary>
    public sealed class EffekseerVfxBridge : MonoBehaviour
    {
#if EFFEKSEER_ENABLED
        [Header("Effekseer Assets (.efkefc)")]
        public EffekseerEffectAsset nearMissSparksEffect;
        public EffekseerEffectAsset crashBurstEffect;
        public EffekseerEffectAsset nitroPulseEffect;
#else
        [Header("Effekseer Assets (Enable via Tools → Apex Rider → VFX)")]
        [Tooltip("Assign after enabling EFFEKSEER_ENABLED scripting define.")]
        public Object nearMissSparksEffect;
        public Object crashBurstEffect;
        public Object nitroPulseEffect;
#endif

        [Header("Procedural Unity Fallback Particles")]
        public ParticleSystem sparkFallback;
        public ParticleSystem crashFallback;
        public ParticleSystem speedLinesFallback;
        public ParticleSystem nitroFlameFallback;

        private bool _wasNitroActive;

        public bool IsEffekseerActive
        {
            get
            {
#if EFFEKSEER_ENABLED
                return true;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            EnsureFallbackParticles();
        }

        public void EnsureFallbackParticles()
        {
            if (sparkFallback == null)
                sparkFallback = BuildBurstSystem("Fallback_Sparks", new Color(1.0f, 0.72f, 0.18f), 0.11f, 38, 12f);
            if (crashFallback == null)
                crashFallback = BuildBurstSystem("Fallback_Crash", new Color(1.0f, 0.34f, 0.08f), 0.24f, 65, 16f);
            if (speedLinesFallback == null)
                speedLinesFallback = BuildSpeedLinesSystem("Fallback_SpeedLines");
            if (nitroFlameFallback == null)
                nitroFlameFallback = BuildNitroGlowSystem("Fallback_NitroGlow");
        }

        public void PlayNearMissSparks(Vector3 worldPosition)
        {
#if EFFEKSEER_ENABLED
            if (nearMissSparksEffect != null)
            {
                EffekseerSystem.PlayEffect(nearMissSparksEffect, worldPosition);
                return;
            }
#endif
            if (sparkFallback != null)
            {
                sparkFallback.transform.position = worldPosition;
                sparkFallback.Emit(24);
            }
        }

        public void PlayCrashBurst(Vector3 worldPosition)
        {
#if EFFEKSEER_ENABLED
            if (crashBurstEffect != null)
            {
                EffekseerSystem.PlayEffect(crashBurstEffect, worldPosition);
                return;
            }
#endif
            if (crashFallback != null)
            {
                crashFallback.transform.position = worldPosition;
                crashFallback.Emit(55);
            }
        }

        public void UpdateContinuousVfx(float speedRatio, bool nitroActive)
        {
            if (nitroActive && !_wasNitroActive)
            {
#if EFFEKSEER_ENABLED
                if (nitroPulseEffect != null)
                {
                    EffekseerSystem.PlayEffect(nitroPulseEffect, transform.position + new Vector3(0f, 0.65f, 1.4f));
                }
#endif
            }
            _wasNitroActive = nitroActive;

            if (speedLinesFallback != null)
            {
                var em = speedLinesFallback.emission;
                float rate = speedRatio > 0.35f ? Mathf.Lerp(0f, nitroActive ? 95f : 42f, (speedRatio - 0.35f) / 0.65f) : 0f;
                em.rateOverTime = rate;
            }

            if (nitroFlameFallback != null)
            {
                var em = nitroFlameFallback.emission;
                em.rateOverTime = nitroActive ? 48f : 0f;
            }
        }

        public void StopAll()
        {
            _wasNitroActive = false;
#if EFFEKSEER_ENABLED
            EffekseerSystem.StopAllEffects();
#endif
            if (speedLinesFallback != null)
            {
                var em = speedLinesFallback.emission;
                em.rateOverTime = 0f;
                speedLinesFallback.Clear();
            }
            if (nitroFlameFallback != null)
            {
                var em = nitroFlameFallback.emission;
                em.rateOverTime = 0f;
                nitroFlameFallback.Clear();
            }
        }

        private ParticleSystem BuildBurstSystem(string objName, Color col, float size, int maxParticles, float speed)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.42f;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = col;
            main.gravityModifier = 1.8f;
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            AssignParticleMaterial(ps, col);
            return ps;
        }

        private ParticleSystem BuildSpeedLinesSystem(string objName)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.4f, 14f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = 0.35f;
            main.startSpeed = 48f;
            main.startSize = 0.08f;
            main.startColor = new Color(0.92f, 0.96f, 1.0f, 0.55f);
            main.maxParticles = 140;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, 5.5f, 1f);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 6.0f;

            AssignParticleMaterial(ps, new Color(0.9f, 0.96f, 1f, 0.6f));
            return ps;
        }

        private ParticleSystem BuildNitroGlowSystem(string objName)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.9f, 1.8f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = 0.25f;
            main.startSpeed = 14f;
            main.startSize = 0.16f;
            main.startColor = new Color(0.18f, 0.85f, 1.0f, 0.8f);

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.25f;

            AssignParticleMaterial(ps, new Color(0.2f, 0.88f, 1f, 0.85f));
            return ps;
        }

        private static void AssignParticleMaterial(ParticleSystem ps, Color col)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        }
    }
}
