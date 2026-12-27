using System;
using System.Collections.Generic;
using ApexRider.Core.Simulation;

namespace ApexRider.Tests
{
    internal static class Program
    {
        private static int _passed;

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException("ASSERT FAILED: " + message);
            }
            _passed++;
        }

        private static int Main()
        {
            TestBiomeBlending();
            TestFastNoiseLiteIntegration();
            TestScoreCalculator();
            TestSuspensionPhysics();
            TestTrafficWaveFairness();

            Console.WriteLine($"ALL {_passed} PURE SIMULATION ASSERTIONS PASSED.");
            return 0;
        }

        private static void TestSuspensionPhysics()
        {
            var susp = new SuspensionPhysics();
            // Heavy braking should dive nose down (front compressed > rear)
            for (int i = 0; i < 60; i++)
            {
                susp.Step(0.016f, longitudinalAccelG: -1.4f, roadBumpFront: 0f, roadBumpRear: 0f, cornerLeanAbs: 0f, isWheelie: false);
            }
            Assert(susp.FrontCompression > 0.03f, "Braking must compress front fork");
            Assert(susp.ChassisPitchDeg < -2f, "Braking must pitch chassis nose-down");
            Assert(susp.FrontLoad01 >= 0f && susp.FrontLoad01 <= 1f, "FrontLoad01 must stay clamped");

            // Nitro acceleration + wheelie should extend front & squat rear
            susp.Reset();
            for (int i = 0; i < 60; i++)
            {
                susp.Step(0.016f, longitudinalAccelG: 1.5f, roadBumpFront: 0f, roadBumpRear: 0f, cornerLeanAbs: 0.2f, isWheelie: true);
            }
            Assert(susp.RearCompression > susp.FrontCompression, "Accel/wheelie must squat rear shock more than front");
            Assert(susp.ChassisPitchDeg > 2f, "Accel/wheelie must pitch nose up");

            // Road bump impulse should stay bounded & finite
            susp.AddImpulse(0.9f, -0.6f);
            for (int i = 0; i < 40; i++)
            {
                susp.Step(0.016f, 0f, 0.25f, -0.25f, 0f, false);
                Assert(float.IsFinite(susp.FrontCompression) && float.IsFinite(susp.RearCompression), "Suspension must remain finite");
                Assert(Math.Abs(susp.FrontCompression) <= susp.MaxTravelMeters * 1.01f, "Front travel must respect bump stops");
            }
        }

        private static void TestBiomeBlending()
        {
            var coast = BiomeProfile.EvaluateAtDistance(0f);
            Assert(coast.Current.Id == BiomeId.SunlitCoast, "0m should be Sunlit Coast");
            Assert(coast.BlendT == 0f, "0m blend factor should be 0");

            var canyonBlend = BiomeProfile.EvaluateAtDistance(1400f);
            Assert(canyonBlend.Current.Id == BiomeId.SunlitCoast, "1400m current should still be Coast");
            Assert(canyonBlend.Next.Id == BiomeId.RedCanyon, "1400m next should be Red Canyon");
            Assert(canyonBlend.BlendT > 0f && canyonBlend.BlendT < 1f, "1400m should smoothly blend");

            var tunnel = BiomeProfile.EvaluateAtDistance(3100f);
            Assert(tunnel.Current.Id == BiomeId.MidnightTunnel && tunnel.Current.IsTunnel, "3100m should be Midnight Tunnel");

            var loop2 = BiomeProfile.EvaluateAtDistance(6100f);
            Assert(loop2.Current.Id == BiomeId.SunlitCoast, "6100m should loop back to Sunlit Coast");
            Assert(loop2.LoopIndex == 1 && loop2.TrafficDensityMultiplier > coast.TrafficDensityMultiplier, "Second loop should scale traffic density");
        }

        private static void TestFastNoiseLiteIntegration()
        {
            var noiseA = new HighwayNoiseField(2026);
            var noiseB = new HighwayNoiseField(2026);
            var coast = BiomeProfile.EvaluateAtDistance(100f);
            var canyon = BiomeProfile.EvaluateAtDistance(1800f);

            // Road surface must remain completely flat (0m height)
            float onRoad = noiseA.SampleTerrainHeight(3.0f, 120f, 7f, 2.4f, coast);
            Assert(onRoad == 0f, "Terrain height inside road+shoulder must be exactly 0");

            // Determinism check
            float hA = noiseA.SampleTerrainHeight(32f, 240f, 7f, 2.4f, canyon);
            float hB = noiseB.SampleTerrainHeight(32f, 240f, 7f, 2.4f, canyon);
            Assert(Math.Abs(hA - hB) < 0.0001f && hA > 0f, "FastNoiseLite terrain height must be deterministic and positive");

            // Asphalt & crack sampling bounds
            int cracksFound = 0;
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    noiseA.SampleAsphaltSurface(x / 32f, y / 32f, out float grain, out float crack);
                    Assert(grain >= 0f && grain <= 1f, "Asphalt grain out of [0..1]");
                    Assert(crack >= 0f && crack <= 1f, "Crack mask out of [0..1]");
                    if (crack > 0.1f) cracksFound++;
                }
            }
            Assert(cracksFound > 0, "Cellular crack noise should produce visible fissures");

            // Helmet shake RMS amplitude scales up during Nitro
            double baseEnergy = 0.0, nitroEnergy = 0.0;
            for (int i = 0; i < 200; i++)
            {
                float t = i * 0.05f;
                noiseA.SampleHelmetShake(t, 0.9f, false, out float sx, out float sy, out float sr);
                noiseA.SampleHelmetShake(t, 0.9f, true, out float nsx, out float nsy, out float nsr);
                Assert(float.IsFinite(sx) && float.IsFinite(sy) && float.IsFinite(sr), "Base shake must be finite");
                Assert(float.IsFinite(nsx) && float.IsFinite(nsy) && float.IsFinite(nsr), "Nitro shake must be finite");
                baseEnergy += sx * sx + sy * sy;
                nitroEnergy += nsx * nsx + nsy * nsy;
            }
            Assert(nitroEnergy > baseEnergy * 2.0, "Nitro helmet shake RMS energy should substantially exceed base shake");
        }

        private static void TestScoreCalculator()
        {
            var score = new ScoreCalculator();
            Assert(score.RegisterNearMiss(80f, false) == 0, "Near miss below 100 km/h must not score");

            int bonus1 = score.RegisterNearMiss(180f, false);
            Assert(bonus1 == 200 && score.ComboMultiplier == 2, "First near miss should bump combo to x2");

            int bonus2 = score.RegisterNearMiss(180f, true);
            Assert(bonus2 == 600 && score.ComboMultiplier == 3, "Oncoming near miss should apply 2x bonus");

            float beforeDist = score.DistanceMeters;
            score.Tick(new ScoreTickInput(1.0f, 180f, inOncomingLane: true, isWheelie: true, isNitroActive: false));
            Assert(Math.Abs((score.DistanceMeters - beforeDist) - 50f) < 0.01f, "180 km/h for 1s should add 50m");
            Assert(Math.Abs(score.ActiveModeMultiplier - 3.0f) < 0.01f, "Oncoming (2x) * Wheelie (1.5x) should be 3x");

            // Let combo expire after 3.0s
            score.Tick(new ScoreTickInput(3.1f, 120f, false, false, false));
            Assert(score.ComboMultiplier == 1, "Combo should reset to x1 after 3s decay");
            Assert(score.CalculateCreditsEarned() >= 10, "Credits earned must be positive");
        }

        private static void TestTrafficWaveFairness()
        {
            var planner = new TrafficWavePlanner(laneCount: 4, twoWayMode: true, seed: 42);
            var wave = new List<PlannedVehicle>();
            int prevSafe = -1;

            for (int i = 0; i < 2000; i++)
            {
                int safeLane = planner.PlanWave(wave, densityMultiplier: 1.8f, distanceMeters: i * 40f);
                Assert(safeLane >= 0 && safeLane < 4, "Safe lane out of bounds");
                Assert(wave.Count >= 1 && wave.Count <= 3, "Each wave must have 1..3 vehicles for 4 lanes");

                if (prevSafe >= 0)
                {
                    Assert(Math.Abs(safeLane - prevSafe) <= 1, "Consecutive safe lanes must stay reachable (shift <= 1)");
                }
                prevSafe = safeLane;

                foreach (var v in wave)
                {
                    Assert(v.LaneIndex != safeLane, "Vehicle must never spawn in guaranteed safe lane");
                    if (v.WillChangeLane)
                    {
                        Assert(v.TargetLaneIndex != safeLane, "Lane-changing vehicle must never merge into safe lane");
                        Assert(!planner.IsOncomingLane(v.TargetLaneIndex), "Same-direction vehicle must not merge into oncoming lane");
                    }
                }
            }
        }
    }
}
