using UnityEngine;
using XaiCave.Core;
using XaiCave.Pedestrian;
using XaiCave.Vehicle;

namespace XaiCave.Logging
{
    // Works out the numbers we care about for one trial, sampled each frame:
    // - crossing-initiation time: from first detection to when they start walking
    //   toward the road,
    // - hesitation count: how many times they started toward the road then backed off,
    // - crossing duration: from stepping onto the road to the end of the trial,
    // - closest the pedestrian and car got.
    // TrialLogger makes one of these per trial.
    public sealed class TrialMetrics
    {
        private enum MoveEpisode { Neutral, Toward, Away }

        private readonly ScenarioConfig scenario;
        private readonly Transform crossingCenter;
        private readonly float debounceSeconds;

        private MoveEpisode episode = MoveEpisode.Neutral;
        private float episodeTime;
        private bool hadTowardEpisode;

        // Which side the pedestrian started on. Progress is measured against this
        // fixed direction, otherwise crossing the centerline would look like they
        // turned back.
        private float originSide;

        private float firstDetectedTime = float.NaN;
        private float initiationTime = float.NaN;
        private float roadEntryTime = float.NaN;
        private float trialEndTime = float.NaN;

        // When the car first detected the pedestrian (NaN if never).
        public float FirstDetectedTime => firstDetectedTime;

        public int HesitationCount { get; private set; }
        public float MinPedestrianVehicleDistance { get; private set; } = float.PositiveInfinity;
        public int TrustRating { get; set; } = -1; // -1 = not answered

        // Time from first detection to starting to cross (NaN if it never happened).
        public float CrossingInitiationTime =>
            float.IsNaN(firstDetectedTime) || float.IsNaN(initiationTime) ? float.NaN : initiationTime - firstDetectedTime;

        // Time from stepping onto the road to the end of the trial.
        public float CrossingDuration =>
            float.IsNaN(roadEntryTime) || float.IsNaN(trialEndTime) ? float.NaN : trialEndTime - roadEntryTime;

        public TrialMetrics(ScenarioConfig scenario, Transform crossingCenter, float debounceSeconds = 0.25f)
        {
            this.scenario = scenario;
            this.crossingCenter = crossingCenter;
            this.debounceSeconds = debounceSeconds;
        }

        // Called when the car first detects the pedestrian.
        public void NotifyFirstDetected(float trialTime)
        {
            if (float.IsNaN(firstDetectedTime)) firstDetectedTime = trialTime;
        }

        public void NotifyTrialEnded(float trialTime) => trialEndTime = trialTime;

        // Called every frame while the trial runs.
        public void Sample(PedestrianRig pedestrian, VehicleController vehicle, float trialTime, float deltaTime)
        {
            // Closest distance between pedestrian and car (ignoring height).
            Vector3 delta = pedestrian.Position - vehicle.transform.position;
            delta.y = 0f;
            MinPedestrianVehicleDistance = Mathf.Min(MinPedestrianVehicleDistance, delta.magnitude);

            // When they first step onto the road.
            float lateral = crossingCenter.InverseTransformPoint(pedestrian.Position).z;
            if (originSide == 0f) originSide = lateral < 0f ? -1f : 1f;
            if (float.IsNaN(roadEntryTime) && Mathf.Abs(lateral) <= scenario.roadHalfWidth)
            {
                roadEntryTime = trialTime;
            }

            // Are they moving toward the road or away from it? Used for initiation
            // time and hesitation count.
            Vector3 crossingDirection = crossingCenter.forward * -originSide;
            float progressSpeed = Vector3.Dot(pedestrian.Velocity, crossingDirection);

            MoveEpisode observed =
                progressSpeed > scenario.intentSpeedThreshold ? MoveEpisode.Toward :
                progressSpeed < -scenario.intentSpeedThreshold ? MoveEpisode.Away :
                MoveEpisode.Neutral;

            if (observed == episode)
            {
                episodeTime += deltaTime;
                if (episode == MoveEpisode.Toward && episodeTime >= debounceSeconds)
                {
                    hadTowardEpisode = true;
                    if (float.IsNaN(initiationTime) && !float.IsNaN(firstDetectedTime))
                    {
                        // Use when the walking started; never before first detection
                        // (so "already walking when detected" reads as 0).
                        initiationTime = Mathf.Max(trialTime - episodeTime, firstDetectedTime);
                    }
                }
                else if (episode == MoveEpisode.Away && episodeTime >= debounceSeconds && hadTowardEpisode)
                {
                    HesitationCount++;
                    hadTowardEpisode = false; // one hesitation per reversal
                }
            }
            else
            {
                episode = observed;
                episodeTime = 0f;
            }
        }
    }
}
