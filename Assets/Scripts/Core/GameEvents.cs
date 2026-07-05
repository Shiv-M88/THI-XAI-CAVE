using System;
using XaiCave.Vehicle;

namespace XaiCave.Core
{
    public enum TrialEndReason
    {
        PedestrianReachedFarSide,
        Timeout,
        ManualReset,
        ApplicationQuit
    }

    // Simple event hub. The car, detection and trial code raise these events; the
    // eHMI, logger and HUD listen. Listeners never call back into the car, so
    // turning the eHMI on/off can't change how the car drives.
    public static class GameEvents
    {
        public static event Action<VehicleState> OnVehicleStateChanged;
        public static event Action<int, DetectionState> OnDetectionStateChanged; // (pedestrianId, state)
        public static event Action<int, ScenarioConfig> OnTrialStarted;           // (trialId, scenario)
        public static event Action<int, TrialEndReason> OnTrialEnded;             // (trialId, reason)
        public static event Action<int> OnTrustRating;                            // 1..7
        public static event Action<float, float> OnVehicleSpeedUpdated;           // (current, cruise)
        public static event Action OnYieldRevocationWarning;
        public static event Action OnYieldRevocationNudge;

        public static void RaiseVehicleStateChanged(VehicleState state) => OnVehicleStateChanged?.Invoke(state);
        public static void RaiseDetectionStateChanged(int pedestrianId, DetectionState state) => OnDetectionStateChanged?.Invoke(pedestrianId, state);
        public static void RaiseTrialStarted(int trialId, ScenarioConfig scenario) => OnTrialStarted?.Invoke(trialId, scenario);
        public static void RaiseTrialEnded(int trialId, TrialEndReason reason) => OnTrialEnded?.Invoke(trialId, reason);
        public static void RaiseTrustRating(int rating) => OnTrustRating?.Invoke(rating);
        public static void RaiseVehicleSpeedUpdated(float currentSpeed, float referenceSpeed) => OnVehicleSpeedUpdated?.Invoke(currentSpeed, referenceSpeed);
        public static void RaiseYieldRevocationWarning() => OnYieldRevocationWarning?.Invoke();
        public static void RaiseYieldRevocationNudge() => OnYieldRevocationNudge?.Invoke();
    }
}