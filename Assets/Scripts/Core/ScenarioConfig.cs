using UnityEngine;

namespace XaiCave.Core
{
    // The study condition (the thing we're testing).
    public enum ConditionType
    {
        Baseline, // car communicates only by moving
        XAI       // car also shows the eHMI explanations
    }

    // Desktop camera view. In the CAVE it's always first person (real head tracking).
    public enum CameraPerspective
    {
        FirstPerson,
        ThirdPerson
    }

    // All the settings for one trial, stored as an asset so we can make new
    // scenarios without changing code. The Baseline and XAI assets only differ in
    // the condition (and perspective), so the car drives the same in both.
    [CreateAssetMenu(fileName = "ScenarioConfig", menuName = "XAI CAVE/Scenario Config")]
    public sealed class ScenarioConfig : ScriptableObject
    {
        [Header("Condition")]
        public ConditionType condition = ConditionType.Baseline;

        [Header("Pedestrian")]
        [Tooltip("Spawn points (an array so we could add more pedestrians later).")]
        public Vector3[] pedestrianSpawnPoints = { new Vector3(0f, 0f, -6.5f) };

        [Tooltip("Walking speed in m/s (~1.4 is normal).")]
        public float pedestrianWalkSpeed = 1.4f;

        [Tooltip("First-person camera height in meters.")]
        public float pedestrianEyeHeight = 1.7f;

        [Header("Camera (desktop only)")]
        public CameraPerspective perspective = CameraPerspective.FirstPerson;

        [Tooltip("Third person: distance behind the pedestrian.")]
        public float thirdPersonDistance = 3.5f;

        [Tooltip("Third person: camera height.")]
        public float thirdPersonHeight = 2.2f;

        [Tooltip("Third person: downward tilt in degrees.")]
        public float thirdPersonPitchDeg = 12f;

        [Header("Vehicle")]
        [Tooltip("Where the car starts.")]
        public Vector3 vehicleSpawnPosition = new Vector3(-60f, 0f, -1.75f);

        [Tooltip("Cruise speed in km/h.")]
        public float cruiseSpeedKmh = 30f;

        [Tooltip("Normal braking in m/s².")]
        public float comfortableDeceleration = 2f;

        [Tooltip("Hardest braking in m/s² (only used to avoid overshooting the stop line).")]
        public float maximumDeceleration = 6f;

        [Tooltip("Acceleration in m/s² when resuming.")]
        public float acceleration = 1.5f;

        [Header("Detection - sensing cone")]
        [Tooltip("How far the car can see (m).")]
        public float detectionRange = 25f;

        [Tooltip("Half-angle of the cone in degrees.")]
        public float detectionHalfAngleDeg = 60f;

        [Tooltip("How many times per second detection runs.")]
        public float detectionChecksPerSecond = 10f;

        [Header("Detection - when to yield")]
        [Tooltip("If true, yield to anyone we've seen until they've crossed. If false, only yield when they're near the crossing and moving toward the road.")]
        public bool yieldToAnyDetectedPedestrian = true;

        [Tooltip("Distance to the crossing that counts as 'near' (used when the option above is off).")]
        public float yieldZoneRadius = 5.5f;

        [Tooltip("Speed toward the road (m/s) that counts as 'moving to cross'.")]
        public float intentSpeedThreshold = 0.3f;

        [Tooltip("Half-width of the road in meters.")]
        public float roadHalfWidth = 3.5f;

        [Header("Safety / resuming")]
        [Tooltip("Pedestrian body half-width in meters (so their body counts as on the road, not just their center).")]
        public float pedestrianBodyRadius = 0.3f;

        [Tooltip("Crossing must be clear this long before the car resumes.")]
        public float resumeClearanceDelaySeconds = 1f;

        [Tooltip("Half-length of the zebra along the road (should match the scene).")]
        public float crossingHalfLength = 2f;

        [Header("Courtesy timeout")]
        [Tooltip("Seconds a stopped car waits for the pedestrian before warning.")]
        public float revocationWarningDelaySeconds = 6f;

        [Tooltip("Extra seconds after the warning before the car creeps forward.")]
        public float revocationGraceSeconds = 2f;

        [Tooltip("Creep speed in m/s while nudging forward.")]
        public float nudgeCreepSpeedMs = 0.5f;

        [Header("Trial")]
        [Tooltip("Trial ends after this many seconds if the pedestrian never crosses.")]
        public float trialTimeoutSeconds = 60f;

        // Cruise speed in m/s.
        public float CruiseSpeedMs => cruiseSpeedKmh / 3.6f;
    }
}
