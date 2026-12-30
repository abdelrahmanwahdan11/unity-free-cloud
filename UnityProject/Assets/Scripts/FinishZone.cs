using UnityEngine;

namespace BridgeStunt
{
    public class FinishZone : MonoBehaviour
    {
        public ParticleSystem[] confettiBursts;
        private bool _triggered;

        private void OnTriggerEnter(Collider other)
        {
            if (_triggered) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;

            _triggered = true;
            if (confettiBursts != null)
            {
                for (int i = 0; i < confettiBursts.Length; i++)
                {
                    if (confettiBursts[i] != null) confettiBursts[i].Play();
                }
            }

            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null) gm.TriggerVictory();
        }
    }
}
