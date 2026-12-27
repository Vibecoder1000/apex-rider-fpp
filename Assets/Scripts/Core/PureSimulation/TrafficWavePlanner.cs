using System;
using System.Collections.Generic;

namespace ApexRider.Core.Simulation
{
    public enum VehicleArchetype
    {
        Compact = 0,
        Sedan = 1,
        SUV = 2,
        Van = 3,
        Bus = 4,
        Truck = 5
    }

    public readonly struct PlannedVehicle
    {
        public readonly int LaneIndex;
        public readonly VehicleArchetype Archetype;
        public readonly float SpeedKmh;
        public readonly bool IsOncoming;
        public readonly bool WillChangeLane;
        public readonly int TargetLaneIndex;
        public readonly float LongitudinalOffset;

        public PlannedVehicle(
            int laneIndex,
            VehicleArchetype archetype,
            float speedKmh,
            bool isOncoming,
            bool willChangeLane,
            int targetLaneIndex,
            float longitudinalOffset)
        {
            LaneIndex = laneIndex;
            Archetype = archetype;
            SpeedKmh = speedKmh;
            IsOncoming = isOncoming;
            WillChangeLane = willChangeLane;
            TargetLaneIndex = targetLaneIndex;
            LongitudinalOffset = longitudinalOffset;
        }
    }

    /// <summary>
    /// Deterministic, fairness-guaranteed traffic wave planner.
    /// Ensures every spawned wave leaves at least one completely open escape corridor
    /// so impossible walls never occur at high speeds.
    /// </summary>
    public sealed class TrafficWavePlanner
    {
        public int LaneCount { get; }
        public bool TwoWayMode { get; }

        private readonly Random _rng;
        private int _lastGuaranteedSafeLane;

        public TrafficWavePlanner(int laneCount = 4, bool twoWayMode = true, int seed = 2026)
        {
            if (laneCount < 2) throw new ArgumentOutOfRangeException(nameof(laneCount), "Need at least 2 lanes.");
            LaneCount = laneCount;
            TwoWayMode = twoWayMode;
            _rng = new Random(seed);
            _lastGuaranteedSafeLane = laneCount / 2;
        }

        public bool IsOncomingLane(int laneIndex)
        {
            if (!TwoWayMode) return false;
            return laneIndex < LaneCount / 2;
        }

        public int PlanWave(List<PlannedVehicle> output, float densityMultiplier, float distanceMeters)
        {
            output.Clear();

            // Shift the guaranteed safe lane by at most 1 lane per wave so the player
            // always has a reachable path across consecutive waves.
            int step = _rng.Next(-1, 2);
            int safeLane = Math.Clamp(_lastGuaranteedSafeLane + step, 0, LaneCount - 1);
            _lastGuaranteedSafeLane = safeLane;

            float clampedDensity = Math.Clamp(densityMultiplier, 0.5f, 2.2f);
            float baseFillChance = Math.Min(0.82f, 0.44f + (clampedDensity - 1.0f) * 0.25f + (distanceMeters / 12000f) * 0.2f);

            int maxVehicles = LaneCount - 1; // Always keep at least safeLane open.
            int spawned = 0;

            for (int lane = 0; lane < LaneCount; lane++)
            {
                if (lane == safeLane || spawned >= maxVehicles) continue;
                if (_rng.NextDouble() > baseFillChance) continue;

                bool oncoming = IsOncomingLane(lane);
                VehicleArchetype archetype = PickArchetype(distanceMeters);
                float speedKmh = PickSpeedKmh(archetype, oncoming);
                float offset = (float)(_rng.NextDouble() * 14.0 - 7.0);

                // Telegraph lane changes only for non-heavy vehicles moving with traffic and not into the safe lane.
                bool canChange = !oncoming && archetype != VehicleArchetype.Bus && archetype != VehicleArchetype.Truck;
                bool willChange = canChange && _rng.NextDouble() < 0.22;
                int targetLane = lane;

                if (willChange)
                {
                    int candidate = lane + (_rng.Next(0, 2) == 0 ? -1 : 1);
                    if (candidate >= 0 && candidate < LaneCount && candidate != safeLane && !IsOncomingLane(candidate))
                    {
                        targetLane = candidate;
                    }
                    else
                    {
                        willChange = false;
                    }
                }

                output.Add(new PlannedVehicle(lane, archetype, speedKmh, oncoming, willChange, targetLane, offset));
                spawned++;
            }

            // Ensure at least one vehicle spawns per wave so the highway never feels empty.
            if (spawned == 0)
            {
                int fallbackLane = (safeLane + 1) % LaneCount;
                bool oncoming = IsOncomingLane(fallbackLane);
                VehicleArchetype archetype = PickArchetype(distanceMeters);
                output.Add(new PlannedVehicle(fallbackLane, archetype, PickSpeedKmh(archetype, oncoming), oncoming, false, fallbackLane, 0f));
            }

            return safeLane;
        }

        private VehicleArchetype PickArchetype(float distanceMeters)
        {
            double r = _rng.NextDouble();
            if (distanceMeters < 500f)
            {
                if (r < 0.35) return VehicleArchetype.Compact;
                if (r < 0.72) return VehicleArchetype.Sedan;
                return VehicleArchetype.SUV;
            }

            if (r < 0.22) return VehicleArchetype.Compact;
            if (r < 0.48) return VehicleArchetype.Sedan;
            if (r < 0.68) return VehicleArchetype.SUV;
            if (r < 0.82) return VehicleArchetype.Van;
            if (r < 0.92) return VehicleArchetype.Bus;
            return VehicleArchetype.Truck;
        }

        private float PickSpeedKmh(VehicleArchetype archetype, bool oncoming)
        {
            float baseSpeed = archetype switch
            {
                VehicleArchetype.Compact => 78f,
                VehicleArchetype.Sedan => 84f,
                VehicleArchetype.SUV => 76f,
                VehicleArchetype.Van => 70f,
                VehicleArchetype.Bus => 62f,
                VehicleArchetype.Truck => 58f,
                _ => 75f
            };
            float variance = (float)(_rng.NextDouble() * 14.0 - 7.0);
            float speed = baseSpeed + variance;
            return oncoming ? speed + 8f : speed;
        }
    }
}
