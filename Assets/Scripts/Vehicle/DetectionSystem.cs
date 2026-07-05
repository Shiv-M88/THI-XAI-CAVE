using System;
using System.Collections.Generic;
using UnityEngine;
using XaiCave.Core;
using XaiCave.Pedestrian;

namespace XaiCave.Vehicle
{
    public enum DetectionState
    {
        None,        // outside the sensing cone
        Detected,    // seen, but not yielding
        YieldTarget  // yielding to this pedestrian
    }

    // Fake perception. Instead of real sensors it just checks distance and angle
    // from the car's transform, a few times a second. Good enough for the study;
    // the real thing would use lidar/cameras. All numbers live in ScenarioConfig.
    public sealed class DetectionSystem : MonoBehaviour
    {
        // Raised after a tick where a pedestrian changed state (VehicleController listens).
        public event Action StatesUpdated;

        private readonly Dictionary<PedestrianRig, DetectionState> states = new();
        private readonly Dictionary<PedestrianRig, float> originSide = new(); // which side they started on
        private IReadOnlyList<PedestrianRig> pedestrians = Array.Empty<PedestrianRig>();
        private ScenarioConfig scenario;
        private Transform crossingCenter;
        private float tickTimer;

        public void Init(ScenarioConfig config, IReadOnlyList<PedestrianRig> trackedPedestrians, Transform crossing)
        {
            scenario = config;
            pedestrians = trackedPedestrians;
            crossingCenter = crossing;
            tickTimer = 0f;

            states.Clear();
            originSide.Clear();
            foreach (var ped in pedestrians)
            {
                states[ped] = DetectionState.None;
                float lateral = crossing.InverseTransformPoint(ped.Position).z;
                originSide[ped] = lateral < 0f ? -1f : 1f;
            }
        }

        public DetectionState GetState(PedestrianRig pedestrian) =>
            states.TryGetValue(pedestrian, out var state) ? state : DetectionState.None;

        private void Update()
        {
            if (scenario == null) return;

            // Only check a few times a second, not every frame.
            tickTimer += Time.deltaTime;
            float interval = 1f / Mathf.Max(1f, scenario.detectionChecksPerSecond);
            if (tickTimer < interval) return;
            tickTimer -= interval;
            Tick();
        }

        private void Tick()
        {
            bool anyChanged = false;
            foreach (var ped in pedestrians)
            {
                DetectionState next = Evaluate(ped);
                if (next == states[ped]) continue;

                states[ped] = next;
                anyChanged = true;
                GameEvents.RaiseDetectionStateChanged(ped.PedestrianId, next);
            }

            if (anyChanged) StatesUpdated?.Invoke();
        }

        private DetectionState Evaluate(PedestrianRig ped)
        {
            // Is the pedestrian inside the sensing cone (close enough and in front)?
            Vector3 toPed = ped.Position - transform.position;
            toPed.y = 0f;
            if (toPed.magnitude > scenario.detectionRange) return DetectionState.None;

            Vector3 forwardFlat = transform.forward;
            forwardFlat.y = 0f;
            if (Vector3.Angle(forwardFlat, toPed) > scenario.detectionHalfAngleDeg) return DetectionState.None;

            // Anyone actually on the road is always a yield target.
            if (IsOnRoadway(ped)) return DetectionState.YieldTarget;

            if (scenario.yieldToAnyDetectedPedestrian)
            {
                // Default: wait for anyone we've seen until they've crossed. Walking
                // back re-engages the yield. The courtesy timeout handles someone
                // who just never crosses.
                return HasPassedCrossing(ped) ? DetectionState.Detected : DetectionState.YieldTarget;
            }

            // Optional stricter policy: only yield if they're near the crossing and
            // moving toward the road.
            float distanceToCrossing = HorizontalDistance(ped.Position, crossingCenter.position);
            if (distanceToCrossing <= scenario.yieldZoneRadius &&
                TowardRoadSpeed(ped) > scenario.intentSpeedThreshold)
            {
                return DetectionState.YieldTarget;
            }

            return DetectionState.Detected;
        }

        // How fast the pedestrian is moving toward the road (positive = approaching).
        public float TowardRoadSpeed(PedestrianRig ped)
        {
            float lateral = crossingCenter.InverseTransformPoint(ped.Position).z;
            Vector3 towardRoad = crossingCenter.forward * -Mathf.Sign(lateral);
            return Vector3.Dot(ped.Velocity, towardRoad);
        }

        // True if any part of the pedestrian's body is over the road (body radius
        // included, so "one inch on the zebra" still counts).
        public bool IsOnRoadway(PedestrianRig ped)
        {
            float lateral = crossingCenter.InverseTransformPoint(ped.Position).z;
            return Mathf.Abs(lateral) <= scenario.roadHalfWidth + scenario.pedestrianBodyRadius;
        }

        // True once the pedestrian is fully across, on the far side from where they
        // started. Walking back makes this false again.
        private bool HasPassedCrossing(PedestrianRig ped)
        {
            float lateral = crossingCenter.InverseTransformPoint(ped.Position).z;
            return Mathf.Sign(lateral) != originSide[ped] &&
                   Mathf.Abs(lateral) > scenario.roadHalfWidth + scenario.pedestrianBodyRadius;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
