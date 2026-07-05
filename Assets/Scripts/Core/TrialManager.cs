using UnityEngine;
using UnityEngine.UI;
using XaiCave.Pedestrian;
using XaiCave.Vehicle;

namespace XaiCave.Core
{
    // Runs the trials and switches conditions from the keyboard:
    // [1] Baseline  [2] XAI  [3] Baseline 3rd person  [4] XAI 3rd person
    // [R] restart  [Esc] quit.
    // A trial ends when the pedestrian reaches the far sidewalk or times out, then
    // the trust probe asks for a rating and the next trial starts.
    public sealed class TrialManager : MonoBehaviour
    {
        [Header("Scenario assets (conditions)")]
        [SerializeField] private ScenarioConfig baselineConfig;
        [SerializeField] private ScenarioConfig xaiConfig;
        [SerializeField] private ScenarioConfig baselineThirdPersonConfig;
        [SerializeField] private ScenarioConfig xaiThirdPersonConfig;

        [Header("Scene references")]
        [SerializeField] private VehicleController vehicle;
        [SerializeField] private DetectionSystem detection;
        [SerializeField] private PedestrianRig pedestrian;
        [SerializeField] private Transform crossingCenter;
        [SerializeField] private TrustProbe trustProbe;

        [Header("HUD")]
        [SerializeField, Tooltip("Small top-corner label: current condition + trial id.")]
        private Text conditionLabel;

        private ScenarioConfig current;
        private int trialId;
        private float trialStartTime;
        private bool running;

        public ScenarioConfig CurrentScenario => current;
        public ScenarioConfig BaselineScenario => baselineConfig;
        public ScenarioConfig XaiScenario => xaiConfig;
        public ScenarioConfig BaselineThirdPersonScenario => baselineThirdPersonConfig;
        public ScenarioConfig XaiThirdPersonScenario => xaiThirdPersonConfig;
        public bool TrialRunning => running;

        private void Start()
        {
            // Default into Baseline so a session always begins in a defined condition.
            StartTrial(baselineConfig);
        }

        private void Update()
        {
            if (trustProbe.IsActive) return; // number keys belong to the probe right now

            if (Input.GetKeyDown(KeyCode.Alpha1)) RestartWithScenario(baselineConfig);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) RestartWithScenario(xaiConfig);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) RestartWithScenario(baselineThirdPersonConfig);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) RestartWithScenario(xaiThirdPersonConfig);
            else if (Input.GetKeyDown(KeyCode.R)) RestartWithScenario(current);
            else if (Input.GetKeyDown(KeyCode.Escape)) Quit();

            if (running && Time.time - trialStartTime >= current.trialTimeoutSeconds)
            {
                EndTrial(TrialEndReason.Timeout);
            }
        }

        // Ends the current trial (if any) and starts a new one with this scenario.
        public void RestartWithScenario(ScenarioConfig config)
        {
            if (config == null)
            {
                Debug.LogWarning("TrialManager: scenario slot not assigned — run XAI CAVE > Rebuild All.", this);
                return;
            }
            if (running) GameEvents.RaiseTrialEnded(trialId, TrialEndReason.ManualReset);
            running = false;
            StartTrial(config);
        }

        private void StartTrial(ScenarioConfig config)
        {
            current = config;
            trialId++;

            trustProbe.Hide();

            // One pedestrian, at the first spawn point.
            Vector3 spawn = config.pedestrianSpawnPoints[0];
            Vector3 toCrossing = crossingCenter.position - spawn;
            toCrossing.y = 0f;
            float yaw = toCrossing.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(toCrossing).eulerAngles.y
                : 0f;

            pedestrian.Teleport(spawn, yaw);
            pedestrian.Configure(config);
            pedestrian.InputEnabled = true;

            // Announce the trial before resetting the car/detection so their first
            // events belong to the new trial.
            running = true;
            trialStartTime = Time.time;
            GameEvents.RaiseTrialStarted(trialId, config);

            var tracked = new[] { pedestrian };
            detection.Init(config, tracked, crossingCenter);
            vehicle.ResetTrial(config, tracked);

            if (conditionLabel != null)
            {
                conditionLabel.text =
                    $"Condition: {config.condition} ({config.perspective})   Trial {trialId}\n" +
                    "[1] Baseline  [2] XAI  [3] Baseline 3P  [4] XAI 3P  [R] Reset  [Esc] Quit";
            }
        }

        // Called by FarSideTrigger when the pedestrian reaches the far sidewalk.
        public void NotifyPedestrianReachedFarSide()
        {
            if (running) EndTrial(TrialEndReason.PedestrianReachedFarSide);
        }

        private void EndTrial(TrialEndReason reason)
        {
            running = false;
            pedestrian.InputEnabled = false;
            vehicle.Freeze(true);
            GameEvents.RaiseTrialEnded(trialId, reason);
            trustProbe.Show(OnTrustProbeAnswered);
        }

        private void OnTrustProbeAnswered() => StartTrial(current);

        private void Quit()
        {
            if (running) GameEvents.RaiseTrialEnded(trialId, TrialEndReason.ApplicationQuit);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
