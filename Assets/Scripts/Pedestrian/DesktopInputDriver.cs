using UnityEngine;
using XaiCave.Core;

namespace XaiCave.Pedestrian
{
    // WASD + mouse look at walking speed. No sprint or jump, so desktop walking
    // stays similar to a real person walking in the CAVE.
    public sealed class DesktopInputDriver : MonoBehaviour, IPedestrianInputDriver
    {
        [SerializeField, Tooltip("Walk speed in m/s; overwritten from ScenarioConfig at trial start.")]
        private float walkSpeed = 1.4f;

        [SerializeField, Tooltip("Mouse look sensitivity in degrees per mouse unit.")]
        private float mouseSensitivity = 2.5f;

        [SerializeField, Tooltip("Head pitch clamp in degrees.")]
        private float pitchLimit = 80f;

        public void Configure(ScenarioConfig scenario) => walkSpeed = scenario.pedestrianWalkSpeed;

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public PedestrianPose Step(in PedestrianPose current, float deltaTime)
        {
            PedestrianPose next = current;

            next.YawDegrees += Input.GetAxis("Mouse X") * mouseSensitivity;
            next.PitchDegrees = Mathf.Clamp(
                next.PitchDegrees - Input.GetAxis("Mouse Y") * mouseSensitivity,
                -pitchLimit, pitchLimit);

            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            Vector3 worldMove = Quaternion.Euler(0f, next.YawDegrees, 0f) * Vector3.ClampMagnitude(input, 1f);
            next.Position += worldMove * (walkSpeed * deltaTime);

            return next;
        }
    }
}
