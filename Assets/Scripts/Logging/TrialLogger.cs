using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using XaiCave.Core;
using XaiCave.Pedestrian;
using XaiCave.Vehicle;

namespace XaiCave.Logging
{
    // Writes the data. Only listens to GameEvents. Makes two CSV files per session
    // in Application.persistentDataPath/logs/: one with every event, one with a
    // summary row per trial. Both flush after each line so a crash loses at most
    // one row. Numbers use '.' decimals so they open the same everywhere.
    public sealed class TrialLogger : MonoBehaviour
    {
        [Header("Scene references (only read, for metrics)")]
        [SerializeField] private PedestrianRig pedestrian;
        [SerializeField] private VehicleController vehicle;
        [SerializeField] private Transform crossingCenter;

        private StreamWriter eventWriter;
        private StreamWriter summaryWriter;

        private ScenarioConfig scenario;
        private TrialMetrics metrics;
        private int trialId;
        private TrialEndReason? endReason;
        private float sessionStartTime;
        private float trialStartTime;
        private bool trialRunning;
        private bool firstDetectionSeen;

        public string EventsPath { get; private set; }
        public string SummaryPath { get; private set; }

        private void Awake()
        {
            string dir = Path.Combine(Application.persistentDataPath, "logs");
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

            EventsPath = Path.Combine(dir, $"trial_log_{stamp}_events.csv");
            SummaryPath = Path.Combine(dir, $"trial_log_{stamp}_summary.csv");

            eventWriter = new StreamWriter(EventsPath, false) { AutoFlush = true };
            summaryWriter = new StreamWriter(SummaryPath, false) { AutoFlush = true };

            eventWriter.WriteLine("session_time_s,trial_time_s,trial_id,condition,perspective,event,subject,value");
            summaryWriter.WriteLine(
                "trial_id,condition,perspective,end_reason,first_detected_s,crossing_initiation_s," +
                "hesitation_count,crossing_duration_s,min_ped_vehicle_distance_m,trust_rating");

            sessionStartTime = Time.realtimeSinceStartup;
            Debug.Log($"TrialLogger: writing to {EventsPath}");
        }

        private void OnEnable()
        {
            GameEvents.OnTrialStarted += HandleTrialStarted;
            GameEvents.OnTrialEnded += HandleTrialEnded;
            GameEvents.OnVehicleStateChanged += HandleVehicleState;
            GameEvents.OnDetectionStateChanged += HandleDetectionState;
            GameEvents.OnTrustRating += HandleTrustRating;
            GameEvents.OnYieldRevocationWarning += HandleRevocationWarning;
            GameEvents.OnYieldRevocationNudge += HandleRevocationNudge;
        }

        private void OnDisable()
        {
            GameEvents.OnTrialStarted -= HandleTrialStarted;
            GameEvents.OnTrialEnded -= HandleTrialEnded;
            GameEvents.OnVehicleStateChanged -= HandleVehicleState;
            GameEvents.OnDetectionStateChanged -= HandleDetectionState;
            GameEvents.OnTrustRating -= HandleTrustRating;
            GameEvents.OnYieldRevocationWarning -= HandleRevocationWarning;
            GameEvents.OnYieldRevocationNudge -= HandleRevocationNudge;
        }

        private void Update()
        {
            if (!trialRunning || metrics == null) return;
            metrics.Sample(pedestrian, vehicle, TrialTime(), Time.deltaTime);
        }

        private void OnDestroy()
        {
            WritePendingSummary(); // e.g. quit before the trust probe was answered
            eventWriter?.Dispose();
            summaryWriter?.Dispose();
        }

        // ---- event handlers -------------------------------------------------

        private void HandleTrialStarted(int id, ScenarioConfig config)
        {
            WritePendingSummary(); // safety net if a trial was skipped without a rating

            trialId = id;
            scenario = config;
            metrics = new TrialMetrics(config, crossingCenter);
            endReason = null;
            firstDetectionSeen = false;
            trialStartTime = Time.time;
            trialRunning = true;

            WriteEvent("trial_start", "trial", config.condition.ToString());
        }

        private void HandleTrialEnded(int id, TrialEndReason reason)
        {
            WriteEvent("trial_end", "trial", reason.ToString());
            trialRunning = false;
            endReason = reason;
            metrics?.NotifyTrialEnded(TrialTime());
            // Summary is written once the trust rating arrives (or on the next
            // trial start / quit if it never does). Events are already on disk.
        }

        private void HandleVehicleState(VehicleState state) =>
            WriteEvent("vehicle_state", "vehicle", state.ToString());

        private void HandleRevocationWarning() => WriteEvent("yield_revocation", "vehicle", "warning");
        private void HandleRevocationNudge() => WriteEvent("yield_revocation", "vehicle", "nudge");

        private void HandleDetectionState(int pedestrianId, DetectionState state)
        {
            WriteEvent("detection_state", $"ped_{pedestrianId}", state.ToString());
            if (!firstDetectionSeen && state >= DetectionState.Detected)
            {
                firstDetectionSeen = true;
                metrics?.NotifyFirstDetected(TrialTime());
            }
        }

        private void HandleTrustRating(int rating)
        {
            WriteEvent("trust_rating", "participant", rating.ToString(CultureInfo.InvariantCulture));
            if (metrics != null) metrics.TrustRating = rating;
            WritePendingSummary();
        }

        // ---- writing ---------------------------------------------------------

        private float TrialTime() => Time.time - trialStartTime;

        private void WriteEvent(string eventType, string subject, string value)
        {
            float sessionTime = Time.realtimeSinceStartup - sessionStartTime;
            string condition = scenario != null ? scenario.condition.ToString() : "";
            string perspective = scenario != null ? scenario.perspective.ToString() : "";
            eventWriter.WriteLine(string.Join(",",
                Num(sessionTime), Num(TrialTime()), trialId.ToString(CultureInfo.InvariantCulture),
                condition, perspective, eventType, subject, value));
        }

        private void WritePendingSummary()
        {
            if (metrics == null || endReason == null) return;

            summaryWriter.WriteLine(string.Join(",",
                trialId.ToString(CultureInfo.InvariantCulture),
                scenario.condition.ToString(),
                scenario.perspective.ToString(),
                endReason.ToString(),
                Num(metrics.FirstDetectedTime),
                Num(metrics.CrossingInitiationTime),
                metrics.HesitationCount.ToString(CultureInfo.InvariantCulture),
                Num(metrics.CrossingDuration),
                Num(metrics.MinPedestrianVehicleDistance),
                metrics.TrustRating.ToString(CultureInfo.InvariantCulture)));

            metrics = null;
            endReason = null;
        }

        // Format a float with 3 decimals; blank cell for NaN/Infinity.
        private static string Num(float value) =>
            float.IsNaN(value) || float.IsInfinity(value)
                ? ""
                : value.ToString("F3", CultureInfo.InvariantCulture);
    }
}
