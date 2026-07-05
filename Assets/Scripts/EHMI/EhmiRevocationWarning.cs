using UnityEngine;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // Amber warning light + short alert on the front bumper, flashing while the
    // courtesy timeout is running: "I'm about to move". Amber (not the calm cyan)
    // signals a change of mind.
    [RequireComponent(typeof(AudioSource))]
    public sealed class EhmiRevocationWarning : EhmiComponent
    {
        [SerializeField, Tooltip("Beacon renderer (unlit amber quad) that flashes during the warning/nudge.")]
        private Renderer beaconRenderer;

        [SerializeField] private Color warnColor = new Color(1f, 0.55f, 0f, 1f);

        [SerializeField, Tooltip("Flash frequency in Hz while the warning is active (faster than the calm yield pulse).")]
        private float flashFrequency = 3f;

        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock block;
        private AudioSource source;
        private bool warningActive;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = SynthesizeAlert();
            source.volume = volume;
        }

        protected override void ResetVisuals()
        {
            warningActive = false;
            if (beaconRenderer != null) beaconRenderer.enabled = false;
        }

        protected override void OnRevocationWarning()
        {
            if (!Active) return;
            warningActive = true;
            source.Play();
        }

        protected override void OnRevocationNudge()
        {
            // The beacon keeps flashing through the physical nudge; nothing extra.
        }

        protected override void OnVehicleStateChanged(VehicleState previous, VehicleState next)
        {
            // The courtesy episode is over once the vehicle is moving normally again.
            if (next == VehicleState.Cruising || next == VehicleState.Resuming) warningActive = false;
        }

        private void Update()
        {
            if (beaconRenderer == null) return;

            if (!Active || !warningActive)
            {
                beaconRenderer.enabled = false;
                return;
            }

            beaconRenderer.enabled = true;
            float intensity = 0.5f * (1f + Mathf.Sin(2f * Mathf.PI * flashFrequency * Time.time));
            block.SetColor(BaseColorId, warnColor * Mathf.Lerp(0.25f, 1f, intensity));
            beaconRenderer.SetPropertyBlock(block);
        }

        // Two quick rising tones - noticeable but short, not a siren.
        private static AudioClip SynthesizeAlert()
        {
            const int sampleRate = 44100;
            const float noteLength = 0.12f;
            int samplesPerNote = (int)(sampleRate * noteLength);
            float[] data = new float[samplesPerNote * 2];

            for (int note = 0; note < 2; note++)
            {
                float frequency = note == 0 ? 520f : 780f;
                for (int i = 0; i < samplesPerNote; i++)
                {
                    float t = (float)i / sampleRate;
                    float envelope = Mathf.Exp(-5f * t / noteLength);
                    data[note * samplesPerNote + i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.6f;
                }
            }

            var clip = AudioClip.Create("EhmiRevocationAlert", data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
