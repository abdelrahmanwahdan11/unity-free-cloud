using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Smooth chase camera with dynamic FOV on nitro, subtle impact shake,
    /// camera angle toggle (Chase / High), and celebratory victory orbit.
    /// </summary>
    public class FollowCameraController : MonoBehaviour
    {
        public Transform target;
        public OffRoadTruckController truck;

        public Vector3 chaseOffset = new Vector3(0f, 3.6f, -8.2f);
        public Vector3 highOffset = new Vector3(0f, 7.2f, -11.5f);
        public Vector3 lookOffset = new Vector3(0f, 1.35f, 3.0f);
        public float positionSmooth = 7.5f;
        public float rotationSmooth = 6.5f;
        public float baseFov = 60f;
        public float nitroFov = 74f;

        private Camera _cam;
        private bool _highMode;
        private bool _victoryOrbit;
        private float _orbitAngle;
        private float _shakeIntensity;
        private Vector3 _smoothedVelocityOffset;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = baseFov;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (_victoryOrbit)
            {
                _orbitAngle += Time.deltaTime * 28f;
                Quaternion orbitRot = Quaternion.Euler(18f, _orbitAngle, 0f);
                Vector3 orbitPos = target.position + orbitRot * new Vector3(0f, 2.2f, -9.5f);
                transform.position = Vector3.Lerp(transform.position, orbitPos, Time.deltaTime * 3.5f);
                transform.LookAt(target.position + Vector3.up * 1.2f);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 56f, Time.deltaTime * 2.5f);
                return;
            }

            // Keep chase camera aligned behind the vehicle heading on XZ plane
            Vector3 flatForward = target.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Quaternion headingRot = Quaternion.LookRotation(flatForward, Vector3.up);
            Vector3 offset = _highMode ? highOffset : chaseOffset;
            Vector3 desiredPos = target.position + headingRot * offset;

            // Extra slight height lift when climbing ramps or moving fast
            float speedRatio = truck != null ? Mathf.Clamp01(truck.CurrentSpeedKmh / 100f) : 0f;
            desiredPos.y += speedRatio * 0.45f;

            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-positionSmooth * Time.deltaTime));

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeIntensity > 0.001f)
            {
                shakeOffset = Random.insideUnitSphere * _shakeIntensity;
                _shakeIntensity = Mathf.MoveTowards(_shakeIntensity, 0f, Time.deltaTime * 2.4f);
            }
            transform.position += shakeOffset;

            Vector3 lookTarget = target.position + headingRot * lookOffset;
            Quaternion desiredRot = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime));

            if (_cam != null)
            {
                float targetFov = (truck != null && truck.IsNitroActive) ? nitroFov : Mathf.Lerp(baseFov, baseFov + 6f, speedRatio);
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 5f);
            }
        }

        public void ToggleCameraMode()
        {
            _highMode = !_highMode;
        }

        public void AddShake(float amount)
        {
            _shakeIntensity = Mathf.Clamp(_shakeIntensity + amount, 0f, 0.45f);
        }

        public void EnterVictoryOrbit()
        {
            _victoryOrbit = true;
            _orbitAngle = transform.eulerAngles.y;
        }

        public void ResetCamera()
        {
            _victoryOrbit = false;
            _shakeIntensity = 0f;
            if (target == null) return;
            Vector3 flatForward = target.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Quaternion headingRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            transform.position = target.position + headingRot * (_highMode ? highOffset : chaseOffset);
            transform.LookAt(target.position + headingRot * lookOffset);
        }
    }
}
