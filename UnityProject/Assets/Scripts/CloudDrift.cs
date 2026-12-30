using UnityEngine;

namespace BridgeStunt
{
    public class CloudDrift : MonoBehaviour
    {
        public float driftSpeed = 1.2f;
        public float minX = -140f;
        public float maxX = 140f;

        private void Update()
        {
            Vector3 p = transform.position;
            p.x += driftSpeed * Time.deltaTime;
            if (p.x > maxX) p.x = minX;
            if (p.x < minX) p.x = maxX;
            transform.position = p;
        }
    }
}
