using UnityEngine;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // Cyan light strip on the front of the car: slow pulse while yielding, solid
    // while stopped, off otherwise. Cyan on purpose - it's not a traffic-light colour.
    public sealed class EhmiLightBand : EhmiComponent
    {
        [SerializeField, Tooltip("Renderer of the strip on the car front (unlit material).")]
        private Renderer bandRenderer;

        [SerializeField] private Color bandColor = new Color(0f, 0.9f, 1f, 1f);

        [SerializeField, Tooltip("Pulse frequency in Hz while Yielding; slow on purpose (calm, not alarming).")]
        private float pulseFrequency = 1.2f;

        [SerializeField, Range(0f, 1f), Tooltip("Lower bound of the pulse so the band never fully vanishes mid-pulse.")]
        private float pulseFloor = 0.15f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock block;

        private void Awake() => block = new MaterialPropertyBlock();

        protected override void ResetVisuals() => bandRenderer.enabled = false;

        private void Update()
        {
            if (!Active || (VehicleState != VehicleState.Yielding && VehicleState != VehicleState.Stopped))
            {
                bandRenderer.enabled = false;
                return;
            }

            bandRenderer.enabled = true;
            float intensity = VehicleState == VehicleState.Stopped
                ? 1f
                : Mathf.Lerp(pulseFloor, 1f, 0.5f * (1f + Mathf.Sin(2f * Mathf.PI * pulseFrequency * Time.time)));

            block.SetColor(BaseColorId, bandColor * intensity);
            bandRenderer.SetPropertyBlock(block);
        }
    }
}
