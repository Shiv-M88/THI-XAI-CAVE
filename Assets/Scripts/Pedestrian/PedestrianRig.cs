using UnityEngine;
using XaiCave.Core;

namespace XaiCave.Pedestrian
{
    // The one place everything else reads the pedestrian from: Position, Forward
    // and Velocity. Because detection, eHMI and logging only use this component,
    // swapping the desktop input for CAVE head tracking wouldn't touch them.
    // Velocity is worked out from how the position changes (same as a tracker
    // would give you), and there is no physics collision - a real person can't be
    // pushed by a virtual car either.
    public sealed class PedestrianRig : MonoBehaviour
    {
        [SerializeField, Tooltip("Camera child; pitch goes here, yaw on the root.")]
        private Transform eye;

        [SerializeField, Tooltip("Body model; only shown in third person.")]
        private GameObject bodyVisual;

        [SerializeField, Tooltip("Id used in detection events and log rows.")]
        private int pedestrianId;

        [SerializeField, Tooltip("Smoothing time for the velocity estimate.")]
        private float velocitySmoothingTime = 0.1f;

        private IPedestrianInputDriver driver;
        private PedestrianPose pose;
        private Vector3 lastPosition;
        private Vector3 smoothedVelocity;
        private float eyeBasePitch; // extra downward tilt in third person

        public int PedestrianId => pedestrianId;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public Vector3 Velocity => smoothedVelocity;

        // Turned off by TrialManager while the trust probe is showing.
        public bool InputEnabled { get; set; } = true;

        private void Awake()
        {
            AutoSelectDriver();
            CapturePoseFromTransform();
            lastPosition = transform.position;
        }

        // Use the first input driver component found on this object.
        private void AutoSelectDriver()
        {
            foreach (var behaviour in GetComponents<MonoBehaviour>())
            {
                if (behaviour is IPedestrianInputDriver candidate && behaviour.enabled)
                {
                    driver = candidate;
                    return;
                }
            }
            Debug.LogWarning($"{name}: no input driver found; the pedestrian won't move.", this);
        }

        public void Configure(ScenarioConfig scenario)
        {
            driver?.Configure(scenario);
            if (bodyVisual != null)
            {
                bodyVisual.SetActive(scenario.perspective == CameraPerspective.ThirdPerson);
            }
            if (eye == null) return;

            // Move the camera for first vs third person. This is just the view -
            // detection and the car don't care which one is used.
            if (scenario.perspective == CameraPerspective.ThirdPerson)
            {
                eye.localPosition = new Vector3(0f, scenario.thirdPersonHeight, -scenario.thirdPersonDistance);
                eyeBasePitch = scenario.thirdPersonPitchDeg;
            }
            else
            {
                eye.localPosition = new Vector3(0f, scenario.pedestrianEyeHeight, 0f);
                eyeBasePitch = 0f;
            }
            ApplyEyePitch(pose.PitchDegrees);
        }

        // Reset to a spawn pose and clear velocity so the teleport isn't read as movement.
        public void Teleport(Vector3 position, float yawDegrees)
        {
            pose = new PedestrianPose { Position = position, YawDegrees = yawDegrees, PitchDegrees = 0f };
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            ApplyEyePitch(0f);
            lastPosition = position;
            smoothedVelocity = Vector3.zero;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (driver != null && InputEnabled)
            {
                pose = driver.Step(pose, dt);
                transform.SetPositionAndRotation(pose.Position, Quaternion.Euler(0f, pose.YawDegrees, 0f));
                ApplyEyePitch(pose.PitchDegrees);
            }

            // Estimate velocity from the change in position, smoothed a bit.
            Vector3 raw = (transform.position - lastPosition) / dt;
            raw.y = 0f;
            float blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, velocitySmoothingTime));
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, raw, blend);
            lastPosition = transform.position;
        }

        private void ApplyEyePitch(float driverPitchDegrees)
        {
            if (eye != null) eye.localRotation = Quaternion.Euler(eyeBasePitch + driverPitchDegrees, 0f, 0f);
        }

        private void CapturePoseFromTransform()
        {
            pose = new PedestrianPose
            {
                Position = transform.position,
                YawDegrees = transform.eulerAngles.y,
                PitchDegrees = 0f
            };
        }
    }
}
