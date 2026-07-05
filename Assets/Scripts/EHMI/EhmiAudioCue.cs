using UnityEngine;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // Plays a soft two-note chime the moment the car starts yielding, so the
    // pedestrian gets the signal even without looking. The clip is made in code.
    [RequireComponent(typeof(AudioSource))]
    public sealed class EhmiAudioCue : EhmiComponent
    {
        [SerializeField, Tooltip("Chime base frequency in Hz; second tone is a musical fourth above.")]
        private float baseFrequency = 660f;

        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private AudioSource source;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = SynthesizeChime(baseFrequency);
            source.volume = volume;
        }

        protected override void ResetVisuals() => source.Stop();

        protected override void OnVehicleStateChanged(VehicleState previous, VehicleState next)
        {
            if (Active && next == VehicleState.Yielding && previous != VehicleState.Yielding)
            {
                source.Play();
            }
        }

        // Two short sine notes that fade out - friendly, not alarming.
        private static AudioClip SynthesizeChime(float rootFrequency)
        {
            const int sampleRate = 44100;
            const float noteLength = 0.18f;
            int samplesPerNote = (int)(sampleRate * noteLength);
            float[] data = new float[samplesPerNote * 2];

            for (int note = 0; note < 2; note++)
            {
                float frequency = note == 0 ? rootFrequency : rootFrequency * 4f / 3f;
                for (int i = 0; i < samplesPerNote; i++)
                {
                    float t = (float)i / sampleRate;
                    float envelope = Mathf.Exp(-4f * t / noteLength);
                    data[note * samplesPerNote + i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.6f;
                }
            }

            var clip = AudioClip.Create("EhmiChime", data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
