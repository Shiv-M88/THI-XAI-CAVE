using UnityEngine;

namespace XaiCave.EHMI
{
    // A bar on the bumper that shrinks as the car slows down (full at cruise, empty
    // when stopped), so the pedestrian can see it giving up speed.
    public sealed class EhmiSpeedGauge : EhmiComponent
    {
        [SerializeField, Tooltip("Fill quad; its X scale is driven by the speed ratio, left edge pinned.")]
        private Transform gaugeFill;

        [SerializeField, Tooltip("Fill renderer, hidden outside the XAI condition.")]
        private Renderer gaugeRenderer;

        [SerializeField, Tooltip("Full width of the gauge fill at cruise speed, in local units.")]
        private float fullWidth = 1.6f;

        [SerializeField] private Color fastColor = new Color(0f, 0.9f, 1f, 1f);
        [SerializeField] private Color slowColor = new Color(1f, 0.55f, 0f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock block;
        private float baseLocalX;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (gaugeFill != null) baseLocalX = gaugeFill.localPosition.x;
        }

        protected override void ResetVisuals()
        {
            if (gaugeRenderer != null) gaugeRenderer.enabled = false;
        }

        protected override void OnVehicleSpeedUpdated(float currentSpeed, float referenceSpeed)
        {
            if (gaugeFill == null || gaugeRenderer == null) return;

            if (!Active)
            {
                gaugeRenderer.enabled = false;
                return;
            }

            gaugeRenderer.enabled = true;
            float ratio = referenceSpeed > 0.01f ? Mathf.Clamp01(currentSpeed / referenceSpeed) : 0f;

            // Scale the fill and shift it so the left edge stays pinned as it shrinks.
            Vector3 scale = gaugeFill.localScale;
            scale.x = fullWidth * ratio;
            gaugeFill.localScale = scale;

            Vector3 pos = gaugeFill.localPosition;
            pos.x = baseLocalX - 0.5f * fullWidth * (1f - ratio);
            gaugeFill.localPosition = pos;

            block.SetColor(BaseColorId, Color.Lerp(slowColor, fastColor, ratio));
            gaugeRenderer.SetPropertyBlock(block);
        }
    }
}
