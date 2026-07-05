using UnityEngine;
using XaiCave.Core;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // Base class for the eHMI displays. It listens to GameEvents and remembers
    // whether this is the XAI condition; subclasses only draw when Active is true.
    // eHMI components just listen - they never call into the car - so a new one is
    // just a new subscriber.
    public abstract class EhmiComponent : MonoBehaviour
    {
        // True only in the XAI condition.
        protected bool Active { get; private set; }

        // Last vehicle state we heard about.
        protected VehicleState VehicleState { get; private set; } = VehicleState.Cruising;

        protected virtual void OnEnable()
        {
            GameEvents.OnTrialStarted += HandleTrialStarted;
            GameEvents.OnVehicleStateChanged += HandleVehicleState;
            GameEvents.OnDetectionStateChanged += HandleDetectionState;
            GameEvents.OnYieldRevocationWarning += HandleRevocationWarning;
            GameEvents.OnYieldRevocationNudge += HandleRevocationNudge;
            GameEvents.OnVehicleSpeedUpdated += HandleVehicleSpeed;
        }

        protected virtual void OnDisable()
        {
            GameEvents.OnTrialStarted -= HandleTrialStarted;
            GameEvents.OnVehicleStateChanged -= HandleVehicleState;
            GameEvents.OnDetectionStateChanged -= HandleDetectionState;
            GameEvents.OnYieldRevocationWarning -= HandleRevocationWarning;
            GameEvents.OnYieldRevocationNudge -= HandleRevocationNudge;
            GameEvents.OnVehicleSpeedUpdated -= HandleVehicleSpeed;
        }

        private void HandleTrialStarted(int trialId, ScenarioConfig scenario)
        {
            Active = scenario.condition == ConditionType.XAI;
            VehicleState = VehicleState.Cruising;
            ResetVisuals();
        }

        private void HandleVehicleState(VehicleState state)
        {
            VehicleState previous = VehicleState;
            VehicleState = state;
            OnVehicleStateChanged(previous, state);
        }

        private void HandleDetectionState(int pedestrianId, DetectionState state) =>
            OnDetectionStateChanged(pedestrianId, state);

        private void HandleRevocationWarning() => OnRevocationWarning();
        private void HandleRevocationNudge() => OnRevocationNudge();
        private void HandleVehicleSpeed(float currentSpeed, float referenceSpeed) =>
            OnVehicleSpeedUpdated(currentSpeed, referenceSpeed);

        // Reset to the idle look; called at the start of every trial.
        protected abstract void ResetVisuals();

        // Override the ones a display cares about.
        protected virtual void OnVehicleStateChanged(VehicleState previous, VehicleState next) { }
        protected virtual void OnDetectionStateChanged(int pedestrianId, DetectionState state) { }
        protected virtual void OnRevocationWarning() { }
        protected virtual void OnRevocationNudge() { }
        protected virtual void OnVehicleSpeedUpdated(float currentSpeed, float referenceSpeed) { }
    }
}
