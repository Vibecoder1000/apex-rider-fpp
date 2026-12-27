using System;

namespace ApexRider.Core.Simulation
{
    public readonly struct ScoreTickInput
    {
        public readonly float DeltaTime;
        public readonly float SpeedKmh;
        public readonly bool InOncomingLane;
        public readonly bool IsWheelie;
        public readonly bool IsNitroActive;

        public ScoreTickInput(float deltaTime, float speedKmh, bool inOncomingLane, bool isWheelie, bool isNitroActive)
        {
            DeltaTime = deltaTime;
            SpeedKmh = speedKmh;
            InOncomingLane = inOncomingLane;
            IsWheelie = isWheelie;
            IsNitroActive = isNitroActive;
        }
    }

    /// <summary>
    /// Pure C# risk-reward scoring, combo chain, and Nitro charge state machine.
    /// </summary>
    public sealed class ScoreCalculator
    {
        public const float MinScoringSpeedKmh = 100f;
        public const float ComboDurationSeconds = 3.0f;
        public const int MaxComboMultiplier = 10;
        public const float OncomingMultiplier = 2.0f;
        public const float WheelieBonusMultiplier = 1.5f;
        public const float NitroNearMissGain = 0.12f;
        public const float NitroDrainPerSecond = 0.34f;
        public const float NitroPassiveRechargePerSecond = 0.015f;

        public float TotalScore { get; private set; }
        public float DistanceMeters { get; private set; }
        public float OncomingDistanceMeters { get; private set; }
        public float HighSpeedSeconds { get; private set; }
        public float WheelieSeconds { get; private set; }
        public int NearMissCount { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public int MaxComboReached { get; private set; } = 1;
        public float ComboTimeRemaining { get; private set; }
        public float NitroCharge { get; private set; } = 0.35f; // Start with partial burst ready

        public float ActiveModeMultiplier { get; private set; } = 1.0f;

        public void Reset()
        {
            TotalScore = 0f;
            DistanceMeters = 0f;
            OncomingDistanceMeters = 0f;
            HighSpeedSeconds = 0f;
            WheelieSeconds = 0f;
            NearMissCount = 0;
            ComboMultiplier = 1;
            MaxComboReached = 1;
            ComboTimeRemaining = 0f;
            NitroCharge = 0.35f;
            ActiveModeMultiplier = 1.0f;
        }

        public void Tick(in ScoreTickInput input)
        {
            float dt = Math.Max(0f, input.DeltaTime);
            float metersPerSec = Math.Max(0f, input.SpeedKmh) / 3.6f;
            float deltaDist = metersPerSec * dt;
            DistanceMeters += deltaDist;

            // Update combo decay timer
            if (ComboTimeRemaining > 0f)
            {
                ComboTimeRemaining -= dt;
                if (ComboTimeRemaining <= 0f)
                {
                    ComboTimeRemaining = 0f;
                    ComboMultiplier = 1;
                }
            }

            // Nitro charge / drain
            if (input.IsNitroActive)
            {
                NitroCharge = Math.Max(0f, NitroCharge - NitroDrainPerSecond * dt);
            }
            else if (input.SpeedKmh >= MinScoringSpeedKmh)
            {
                float oncomingBoost = input.InOncomingLane ? 2.0f : 1.0f;
                NitroCharge = Math.Min(1f, NitroCharge + NitroPassiveRechargePerSecond * oncomingBoost * dt);
            }

            // Mode multiplier (oncoming & wheelie)
            float modeMult = 1.0f;
            if (input.InOncomingLane)
            {
                modeMult *= OncomingMultiplier;
                OncomingDistanceMeters += deltaDist;
            }
            if (input.IsWheelie)
            {
                modeMult *= WheelieBonusMultiplier;
                WheelieSeconds += dt;
            }
            ActiveModeMultiplier = modeMult;

            // Base distance points + high-speed risk bonus
            float speedBonus = 0f;
            if (input.SpeedKmh >= MinScoringSpeedKmh)
            {
                HighSpeedSeconds += dt;
                speedBonus = (input.SpeedKmh - MinScoringSpeedKmh) * 0.45f;
            }

            float pointsPerSec = (metersPerSec * 1.2f + speedBonus) * modeMult * ComboMultiplier;
            TotalScore += pointsPerSec * dt;
        }

        /// <summary>
        /// Registers a close pass near a traffic vehicle. Ignored below 100 km/h.
        /// Returns the awarded flat bonus points.
        /// </summary>
        public int RegisterNearMiss(float speedKmh, bool inOncomingLane)
        {
            if (speedKmh < MinScoringSpeedKmh) return 0;

            NearMissCount++;
            ComboMultiplier = Math.Min(MaxComboMultiplier, ComboMultiplier + 1);
            if (ComboMultiplier > MaxComboReached) MaxComboReached = ComboMultiplier;
            ComboTimeRemaining = ComboDurationSeconds;

            float oncomingBonus = inOncomingLane ? OncomingMultiplier : 1.0f;
            int flatBonus = (int)Math.Round(100f * ComboMultiplier * oncomingBonus);
            TotalScore += flatBonus;

            NitroCharge = Math.Min(1f, NitroCharge + NitroNearMissGain * (inOncomingLane ? 1.5f : 1.0f));
            return flatBonus;
        }

        public bool CanActivateNitro => NitroCharge >= 0.15f;

        /// <summary>
        /// Calculates persistent Garage Credits earned when a run ends.
        /// </summary>
        public int CalculateCreditsEarned()
        {
            int fromScore = (int)(TotalScore * 0.08f);
            int fromNearMiss = NearMissCount * 15;
            int fromOncoming = (int)(OncomingDistanceMeters * 0.20f);
            int fromWheelie = (int)(WheelieSeconds * 12f);
            return Math.Max(10, fromScore + fromNearMiss + fromOncoming + fromWheelie);
        }
    }
}
