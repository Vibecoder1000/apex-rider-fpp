using System;
using ApexRider.Player;
using UnityEngine;

namespace ApexRider.Traffic
{
    /// <summary>
    /// Detects razor-close passes alongside traffic vehicles above 100 km/h
    /// and fires near-miss events (combo + Nitro + sparks + Doppler whoosh).
    /// </summary>
    public sealed class NearMissDetector : MonoBehaviour
    {
        public event Action<Vector3, float> OnNearMiss;

        public BikeController bike;
        public TrafficSpawner spawner;
        public float lateralNearMissMargin = 1.25f;

        public void ResetDetector() { }

        private void Update()
        {
            if (bike == null || spawner == null) return;
            if (bike.CurrentSpeedKmh < 100f) return;

            var vehicles = spawner.ActiveVehicles;
            float bikeX = bike.LateralX;
            float bikeHalfW = bike.bikeHalfWidth;
            float bikeSpeedMs = bike.CurrentSpeedKmh / 3.6f;

            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficVehicle v = vehicles[i];
                if (v.NearMissAwarded) continue;

                Vector3 vp = v.transform.position;
                // Trigger as the bike passes alongside the vehicle's center plane.
                if (vp.z <= 0.6f && vp.z >= -v.HalfLength - 1.5f)
                {
                    float lateralGap = Mathf.Abs(vp.x - bikeX) - (v.HalfWidth + bikeHalfW);
                    if (lateralGap > 0f && lateralGap <= lateralNearMissMargin)
                    {
                        v.NearMissAwarded = true;
                        float relSpeed = v.IsOncoming
                            ? bikeSpeedMs + v.SpeedKmh / 3.6f
                            : Mathf.Abs(bikeSpeedMs - v.SpeedKmh / 3.6f);

                        float contactSideX = Mathf.Lerp(bikeX, vp.x, 0.45f);
                        OnNearMiss?.Invoke(new Vector3(contactSideX, 0.9f, 0.9f), relSpeed);
                    }
                }
            }
        }
    }
}
