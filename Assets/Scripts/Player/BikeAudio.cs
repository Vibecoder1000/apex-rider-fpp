using UnityEngine;

namespace ApexRider.Player
{
    /// <summary>
    /// Zero-asset procedural motorcycle audio engine.
    /// Synthesizes engine RPM harmonic loop, speed-reactive wind noise, Doppler near-miss whoosh,
    /// guardrail scrape ticks, and crash impact so the game sounds alive immediately.
    /// </summary>
    public sealed class BikeAudio : MonoBehaviour
    {
        private AudioSource _engineSource;
        private AudioSource _windSource;
        private AudioSource _sfxSource;

        private AudioClip _whooshClip;
        private AudioClip _scrapeClip;
        private AudioClip _crashClip;
        private int _lastGear = 1;

        private void Awake()
        {
            _engineSource = CreateSource("EngineAudio", loop: true, volume: 0.24f);
            _windSource = CreateSource("WindAudio", loop: true, volume: 0.14f);
            _sfxSource = CreateSource("SfxAudio", loop: false, volume: 0.65f);

            _engineSource.clip = BuildEngineLoopClip();
            _windSource.clip = BuildNoiseClip(1.2f, lowpass: 0.12f);
            _whooshClip = BuildWhooshClip();
            _scrapeClip = BuildNoiseClip(0.12f, lowpass: 0.65f);
            _crashClip = BuildCrashClip();

            _engineSource.Play();
            _windSource.Play();
        }

        public void UpdateAudio(float speedRatio, bool nitroActive, bool braking)
        {
            // Simulate 6-speed gearbox RPM curve for authentic sportbike cadence
            int gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedRatio * 5.99f), 1, 6);
            float gearMin = (gear - 1) / 6f;
            float gearMax = gear / 6f;
            float rpm = Mathf.Clamp01((speedRatio - gearMin) / Mathf.Max(0.01f, gearMax - gearMin));

            if (gear != _lastGear)
            {
                _lastGear = gear;
            }

            float targetPitch = 0.72f + gear * 0.14f + rpm * 0.85f + (nitroActive ? 0.35f : 0f) - (braking ? 0.12f : 0f);
            _engineSource.pitch = Mathf.Lerp(_engineSource.pitch, targetPitch, Time.deltaTime * 9f);
            _engineSource.volume = Mathf.Lerp(_engineSource.volume, nitroActive ? 0.34f : 0.22f + speedRatio * 0.08f, Time.deltaTime * 6f);

            _windSource.volume = Mathf.Lerp(0.04f, nitroActive ? 0.36f : 0.24f, speedRatio * speedRatio);
            _windSource.pitch = 0.85f + speedRatio * 0.65f + (nitroActive ? 0.2f : 0f);
        }

        public void PlayNearMissWhoosh(float relativeSpeedMs)
        {
            if (_whooshClip == null) return;
            _sfxSource.pitch = Mathf.Clamp(0.85f + relativeSpeedMs / 100f, 0.85f, 1.45f);
            _sfxSource.PlayOneShot(_whooshClip, 0.75f);
        }

        public void PlayScrapeTick()
        {
            if (_scrapeClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.35f);
            _sfxSource.PlayOneShot(_scrapeClip, 0.45f);
        }

        public void PlayCrash()
        {
            _engineSource.volume = 0.02f;
            _windSource.volume = 0.02f;
            if (_crashClip == null) return;
            _sfxSource.pitch = 0.9f;
            _sfxSource.PlayOneShot(_crashClip, 0.95f);
        }

        private AudioSource CreateSource(string childName, bool loop, float volume)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.volume = volume;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        private static AudioClip BuildEngineLoopClip()
        {
            const int sampleRate = 22050;
            const float freq = 72f;
            int samples = sampleRate; // 1-second loop
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float phase = t * freq * Mathf.PI * 2f;
                float fundamental = Mathf.Sin(phase);
                float h2 = Mathf.Sin(phase * 2f) * 0.55f;
                float h3 = Mathf.Sin(phase * 3f) * 0.30f;
                float h4 = Mathf.Sin(phase * 4f) * 0.16f;
                float raw = (fundamental + h2 + h3 + h4) * 0.42f;
                data[i] = Mathf.Clamp(Mathf.Atan(raw * 2.2f) * 0.65f, -1f, 1f);
            }
            var clip = AudioClip.Create("ProceduralEngine", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildNoiseClip(float duration, float lowpass)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sampleRate * duration));
            var data = new float[samples];
            var rng = new System.Random(1337);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev = prev + lowpass * (white - prev);
                data[i] = prev * 1.4f;
            }
            var clip = AudioClip.Create("ProceduralNoise", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildWhooshClip()
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * 0.38f);
            var data = new float[samples];
            var rng = new System.Random(420);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                float lp = Mathf.Lerp(0.08f, 0.55f, env);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev = prev + lp * (white - prev);
                data[i] = prev * env * 1.8f;
            }
            var clip = AudioClip.Create("ProceduralWhoosh", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildCrashClip()
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * 0.72f);
            var data = new float[samples];
            var rng = new System.Random(999);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Exp(-4.5f * t);
                float sub = Mathf.Sin(t * 95f * (1f - t * 0.7f) * Mathf.PI * 2f) * 0.7f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                prev = prev + 0.45f * (white - prev);
                data[i] = Mathf.Clamp((sub + prev * 1.2f) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("ProceduralCrash", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
