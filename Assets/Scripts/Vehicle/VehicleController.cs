using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XaiCave.Core;
using XaiCave.Pedestrian;

namespace XaiCave.Vehicle
{
    public enum VehicleState
    {
        Cruising,
        PedestrianDetected,
        Yielding,
        Stopped,
        Nudging,   // creeping forward after the courtesy timeout
        Resuming
    }

    // Drives the car along a straight waypoint path and runs its state machine.
    // It never talks to the eHMI directly - it just raises GameEvents - so the car
    // moves exactly the same in Baseline and XAI.
    public sealed class VehicleController : MonoBehaviour
    {
        [SerializeField, Tooltip("Waypoints of the road path.")]
        private Transform[] waypoints;

        [SerializeField, Tooltip("Marker at the stop line; the front bumper stops here.")]
        private Transform stopLineMarker;

        [SerializeField, Tooltip("Detection system on the same vehicle.")]
        private DetectionSystem detection;

        [SerializeField, Tooltip("Crossing center marker.")]
        private Transform crossingCenter;

        [SerializeField, Tooltip("Distance from the pivot to the front bumper (m).")]
        private float frontOverhang = 2.4f;

        [SerializeField, Tooltip("Distance from the pivot to the rear bumper (m).")]
        private float rearOverhang = 2.2f;

        [SerializeField, Tooltip("Below this speed (m/s) the car counts as stopped.")]
        private float stoppedSpeedEpsilon = 0.05f;

        // A list even though there is one pedestrian, so multi-pedestrian works later.
        private readonly List<PedestrianRig> pedestrians = new();

        private ScenarioConfig scenario;
        private Vector3[] pathPoints;
        private float[] cumulativeLength;
        private float pathPosition;   // distance travelled along the path (m)
        private float stopPointS;     // path distance where the pivot must stop
        private float crossingExitS;  // path distance where the rear bumper clears the zebra
        private float clearanceTimer; // seconds the crossing has been clear
        private Coroutine revocationRoutine;
        private bool frozen;

        public VehicleState State { get; private set; } = VehicleState.Cruising;

        // The pedestrian we are yielding to, or null.
        public PedestrianRig YieldTarget { get; private set; }

        // Current speed in m/s.
        public float CurrentSpeed { get; private set; }

        // True once the pivot is past the stop line (can't yield any more).
        public bool PassedStopLine => pathPosition > stopPointS + 0.5f;

        private void Awake()
        {
            BuildPath();
            if (detection != null) detection.StatesUpdated += OnDetectionUpdated;
        }

        private void OnDestroy()
        {
            if (detection != null) detection.StatesUpdated -= OnDetectionUpdated;
        }

        // Puts the car at the spawn point and starts cruising.
        public void ResetTrial(ScenarioConfig config, IReadOnlyList<PedestrianRig> trackedPedestrians)
        {
            scenario = config;
            pedestrians.Clear();
            pedestrians.AddRange(trackedPedestrians);

            pathPosition = ProjectOnPath(config.vehicleSpawnPosition);
            stopPointS = Mathf.Max(0f, ProjectOnPath(stopLineMarker.position) - frontOverhang);
            crossingExitS = ProjectOnPath(crossingCenter.position) + config.crossingHalfLength + rearOverhang;
            clearanceTimer = 0f;
            CurrentSpeed = config.CruiseSpeedMs;
            YieldTarget = null;
            frozen = false;
            ApplyPose();
            SetState(VehicleState.Cruising, force: true);
        }

        // Stops all movement while the trust probe is showing.
        public void Freeze(bool value) => frozen = value;

        private void Update()
        {
            if (frozen || scenario == null) return;

            // Safety: if a pedestrian's body is on the zebra and we haven't cleared
            // it yet, keep braking - even past the stop line.
            bool crossingHold = CrossingOccupiedAhead();
            if (crossingHold && State != VehicleState.Yielding && State != VehicleState.Stopped)
            {
                SetState(VehicleState.Yielding);
            }

            // Only resume once the crossing has been clear for a short window, so a
            // pedestrian stepping back onto the zebra cancels it.
            if ((State == VehicleState.Yielding || State == VehicleState.Stopped || State == VehicleState.Nudging) &&
                YieldTarget == null && !crossingHold)
            {
                clearanceTimer += Time.deltaTime;
                if (clearanceTimer >= scenario.resumeClearanceDelaySeconds)
                {
                    SetState(VehicleState.Resuming);
                }
            }
            else
            {
                clearanceTimer = 0f;
            }

            float target = TargetSpeed();
            float rate = target < CurrentSpeed ? BrakingRate() : scenario.acceleration;
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, target, rate * Time.deltaTime);

            pathPosition = Mathf.Min(pathPosition + CurrentSpeed * Time.deltaTime, cumulativeLength[^1]);
            ApplyPose();

            if (State == VehicleState.Yielding &&
                stopPointS - pathPosition <= 0.15f && CurrentSpeed <= stoppedSpeedEpsilon)
            {
                CurrentSpeed = 0f;
                SetState(VehicleState.Stopped);
            }
            else if (State == VehicleState.Resuming && CurrentSpeed >= scenario.CruiseSpeedMs - 0.01f)
            {
                SetState(VehicleState.Cruising);
            }

            // Tell the speed gauge how fast we are going vs cruise speed.
            GameEvents.RaiseVehicleSpeedUpdated(CurrentSpeed, scenario.CruiseSpeedMs);
        }

        private float TargetSpeed() => State switch
        {
            VehicleState.Yielding => Mathf.Min(scenario.CruiseSpeedMs, ComfortProfileSpeed()),
            VehicleState.Stopped => 0f,
            VehicleState.Nudging => scenario.nudgeCreepSpeedMs,
            _ => scenario.CruiseSpeedMs
        };

        // Comfort braking curve: v = sqrt(2 * a * distance-to-stop).
        private float ComfortProfileSpeed()
        {
            float remaining = Mathf.Max(0f, stopPointS - pathPosition);
            return Mathf.Sqrt(2f * scenario.comfortableDeceleration * remaining);
        }

        // Comfortable deceleration, but brake harder (up to the max) if we'd
        // otherwise overshoot the stop line.
        private float BrakingRate()
        {
            float remaining = Mathf.Max(0.1f, stopPointS - pathPosition);
            float required = (CurrentSpeed * CurrentSpeed) / (2f * remaining);
            return Mathf.Clamp(required, scenario.comfortableDeceleration, scenario.maximumDeceleration);
        }

        // Called after each detection tick to update the state machine.
        private void OnDetectionUpdated()
        {
            if (scenario == null || frozen) return;

            YieldTarget = null;
            bool anyDetected = false;
            foreach (var ped in pedestrians)
            {
                DetectionState s = detection.GetState(ped);
                if (s == DetectionState.YieldTarget && YieldTarget == null) YieldTarget = ped;
                if (s != DetectionState.None) anyDetected = true;
            }

            switch (State)
            {
                case VehicleState.Cruising:
                case VehicleState.PedestrianDetected:
                    if (YieldTarget != null && !PassedStopLine) SetState(VehicleState.Yielding);
                    else if (anyDetected && State == VehicleState.Cruising) SetState(VehicleState.PedestrianDetected);
                    else if (!anyDetected && State == VehicleState.PedestrianDetected) SetState(VehicleState.Cruising);
                    break;

                case VehicleState.Yielding:
                case VehicleState.Stopped:
                    // Resuming is handled in Update (clearance window), not here.
                    break;

                case VehicleState.Nudging:
                case VehicleState.Resuming:
                    if (YieldTarget != null && !PassedStopLine) SetState(VehicleState.Yielding);
                    break;
            }
        }

        // True while a sensed pedestrian's body is on the road and we haven't
        // cleared the crossing yet.
        private bool CrossingOccupiedAhead()
        {
            if (pathPosition >= crossingExitS) return false;
            foreach (var ped in pedestrians)
            {
                if (detection.GetState(ped) != DetectionState.None && detection.IsOnRoadway(ped))
                {
                    return true;
                }
            }
            return false;
        }

        // Courtesy timeout: if the car is stopped and the pedestrian won't cross,
        // warn after a few seconds, then creep forward to reclaim right of way.
        private IEnumerator YieldRevocationSequence()
        {
            yield return WaitCourtesy(scenario.revocationWarningDelaySeconds);
            GameEvents.RaiseYieldRevocationWarning();

            yield return WaitCourtesy(scenario.revocationGraceSeconds);
            GameEvents.RaiseYieldRevocationNudge();

            SetState(VehicleState.Nudging);
            revocationRoutine = null;
        }

        // Counts down only while no pedestrian is actually moving, so a real
        // crossing (or a Freeze) never triggers the warning.
        private IEnumerator WaitCourtesy(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                if (!frozen && !AnyPedestrianProgressing()) elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private bool AnyPedestrianProgressing()
        {
            foreach (var ped in pedestrians)
            {
                if (detection.GetState(ped) != DetectionState.None &&
                    ped.Velocity.magnitude > scenario.intentSpeedThreshold)
                {
                    return true;
                }
            }
            return false;
        }

        private void SetState(VehicleState next, bool force = false)
        {
            if (!force && next == State) return;

            // The revocation timer only runs while stopped.
            if (State == VehicleState.Stopped && revocationRoutine != null)
            {
                StopCoroutine(revocationRoutine);
                revocationRoutine = null;
            }

            State = next;
            GameEvents.RaiseVehicleStateChanged(next);

            if (next == VehicleState.Stopped)
            {
                revocationRoutine = StartCoroutine(YieldRevocationSequence());
            }
        }

        // ---- waypoint path ----

        private void BuildPath()
        {
            pathPoints = new Vector3[waypoints.Length];
            cumulativeLength = new float[waypoints.Length];
            for (int i = 0; i < waypoints.Length; i++)
            {
                pathPoints[i] = waypoints[i].position;
                cumulativeLength[i] = i == 0
                    ? 0f
                    : cumulativeLength[i - 1] + Vector3.Distance(pathPoints[i - 1], pathPoints[i]);
            }
        }

        // Distance along the path of the closest point to a world position.
        private float ProjectOnPath(Vector3 worldPosition)
        {
            float bestS = 0f;
            float bestSqr = float.MaxValue;
            for (int i = 1; i < pathPoints.Length; i++)
            {
                Vector3 a = pathPoints[i - 1];
                Vector3 ab = pathPoints[i] - a;
                float t = Mathf.Clamp01(Vector3.Dot(worldPosition - a, ab) / ab.sqrMagnitude);
                Vector3 closest = a + ab * t;
                float sqr = (worldPosition - closest).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestS = cumulativeLength[i - 1] + ab.magnitude * t;
                }
            }
            return bestS;
        }

        private void ApplyPose()
        {
            for (int i = 1; i < pathPoints.Length; i++)
            {
                if (pathPosition <= cumulativeLength[i] || i == pathPoints.Length - 1)
                {
                    float segmentStart = cumulativeLength[i - 1];
                    float segmentLength = cumulativeLength[i] - segmentStart;
                    float t = segmentLength > 0f ? (pathPosition - segmentStart) / segmentLength : 0f;
                    Vector3 direction = (pathPoints[i] - pathPoints[i - 1]).normalized;
                    transform.SetPositionAndRotation(
                        Vector3.LerpUnclamped(pathPoints[i - 1], pathPoints[i], t),
                        Quaternion.LookRotation(direction));
                    return;
                }
            }
        }
    }
}
