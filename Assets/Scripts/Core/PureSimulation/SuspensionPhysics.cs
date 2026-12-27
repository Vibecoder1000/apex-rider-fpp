using System;

namespace ApexRider.Core.Simulation
{
    /// <summary>
    /// Dual-wheel damped spring-damper motorcycle suspension physics (Hooke's law + viscous damping).
    /// Produces realistic front-fork brake dive, rear-shock acceleration/Nitro squat,
    /// road-bump absorption from FastNoiseLite, and near-miss/curb impulses.
    /// </summary>
    public sealed class SuspensionPhysics
    {
        public float FrontStiffness = 115f;
        public float FrontDamping = 14.5f;
        public float RearStiffness = 105f;
        public float RearDamping = 13.5f;
        public float MaxTravelMeters = 0.16f;

        /// <summary>Positive = compressed downward, negative = extended upward.</summary>
        public float FrontCompression { get; private set; }
        public float FrontVelocity { get; private set; }
        public float RearCompression { get; private set; }
        public float RearVelocity { get; private set; }

        /// <summary>Derived chassis heave (meters, negative = compressed lower) for cockpit & camera.</summary>
        public float ChassisHeaveMeters => -((FrontCompression + RearCompression) * 0.5f);

        /// <summary>Derived chassis pitch (degrees, positive = nose up / squat, negative = nose dive).</summary>
        public float ChassisPitchDeg => (RearCompression - FrontCompression) * 58f;

        /// <summary>Normalized [0..1] front/rear load gauges for live UI telemetry.</summary>
        public float FrontLoad01 => Clamp01((FrontCompression + MaxTravelMeters * 0.5f) / (MaxTravelMeters * 1.5f));
        public float RearLoad01 => Clamp01((RearCompression + MaxTravelMeters * 0.5f) / (MaxTravelMeters * 1.5f));

        public void Reset()
        {
            FrontCompression = 0f;
            FrontVelocity = 0f;
            RearCompression = 0f;
            RearVelocity = 0f;
        }

        public void AddImpulse(float frontDeltaVel, float rearDeltaVel)
        {
            FrontVelocity += frontDeltaVel;
            RearVelocity += rearDeltaVel;
        }

        public void Step(
            float dt,
            float longitudinalAccelG,
            float roadBumpFront,
            float roadBumpRear,
            float cornerLeanAbs,
            bool isWheelie)
        {
            float safeDt = Clamp(dt, 0.0005f, 0.04f);

            // Weight transfer: braking (negative G) compresses front & unloads rear; accel/Nitro does reverse.
            float weightTransfer = Clamp(longitudinalAccelG * 0.055f, -0.095f, 0.095f);
            float cornerLoad = Clamp01(cornerLeanAbs) * 0.032f;

            float frontTarget = -weightTransfer + cornerLoad + roadBumpFront * 0.06f;
            float rearTarget = weightTransfer + cornerLoad + roadBumpRear * 0.06f;

            if (isWheelie)
            {
                frontTarget -= 0.075f; // Front fork unloaded / extended
                rearTarget += 0.065f;  // Rear shock compressed under torque
            }

            // Spring-damper integration (semi-implicit Euler)
            float fAccel = -FrontStiffness * (FrontCompression - frontTarget) - FrontDamping * FrontVelocity;
            FrontVelocity += fAccel * safeDt;
            FrontCompression = Clamp(FrontCompression + FrontVelocity * safeDt, -MaxTravelMeters * 0.65f, MaxTravelMeters);

            float rAccel = -RearStiffness * (RearCompression - rearTarget) - RearDamping * RearVelocity;
            RearVelocity += rAccel * safeDt;
            RearCompression = Clamp(RearCompression + RearVelocity * safeDt, -MaxTravelMeters * 0.65f, MaxTravelMeters);

            // Hard stop damping at bump stops
            if (Math.Abs(FrontCompression) >= MaxTravelMeters * 0.99f) FrontVelocity *= 0.2f;
            if (Math.Abs(RearCompression) >= MaxTravelMeters * 0.99f) RearVelocity *= 0.2f;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        private static float Clamp01(float v) => Clamp(v, 0f, 1f);
    }
}
