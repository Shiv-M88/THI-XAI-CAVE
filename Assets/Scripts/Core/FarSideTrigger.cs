using UnityEngine;
using XaiCave.Pedestrian;

namespace XaiCave.Core
{
    // Trigger on the far sidewalk. When the pedestrian walks into it, the trial ends.
    [RequireComponent(typeof(Collider))]
    public sealed class FarSideTrigger : MonoBehaviour
    {
        [SerializeField] private TrialManager trialManager;

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PedestrianRig>() != null)
            {
                trialManager.NotifyPedestrianReachedFarSide();
            }
        }
    }
}
