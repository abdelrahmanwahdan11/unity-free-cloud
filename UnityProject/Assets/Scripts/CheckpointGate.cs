using UnityEngine;

namespace BridgeStunt
{
    public class CheckpointGate : MonoBehaviour
    {
        public int checkpointIndex;
        public Vector3 respawnOffset = new Vector3(0f, 1.5f, 0f);
        public Renderer[] beaconRenderers;

        private bool _activated;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void OnTriggerEnter(Collider other)
        {
            if (_activated) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;

            _activated = true;
            SetBeaconsGreen();

            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null)
            {
                gm.ActivateCheckpoint(checkpointIndex, transform.position + respawnOffset, Quaternion.identity);
            }
        }

        private void SetBeaconsGreen()
        {
            if (beaconRenderers == null) return;
            Color green = new Color(0.15f, 0.95f, 0.45f);
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < beaconRenderers.Length; i++)
            {
                var r = beaconRenderers[i];
                if (r == null) continue;
                int slot = r.sharedMaterials.Length >= 3 ? 2 : 0;
                r.GetPropertyBlock(block, slot);
                block.SetColor(ColorId, green);
                block.SetColor(EmissionColorId, green * 2.2f);
                r.SetPropertyBlock(block, slot);
            }
        }
    }
}
