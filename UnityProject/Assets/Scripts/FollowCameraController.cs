using UnityEngine;

namespace BridgeStunt
{
    public enum CameraViewMode
    {
        Chase = 0,
        Hood = 1,
        Cinematic = 2,
    }

    /// <summary>
    /// Smooth 3-mode camera controller: Chase, Close Hood, and Wide Cinematic,
    /// plus nitro FOV kick, impact shake, and celebratory victory orbit.
    /// </summary>
    public class FollowCameraController : MonoBehaviour
    {
        public Transform target;
        public OffRoadTruckController truck;

        public Vector3 chaseOffset = new Vector3(0f, 3.8f, -8.6f);
        public Vector3 chaseLook = new Vector3(0f, 1.35f, 3.2f);
        public Vector3 hoodOffset = new Vector3(0f, 1.52f, 0.72f);
        public Vector3 hoodLook = new Vector3(0f, 1.15f, 14f);
        public Vector3 cinematicOffset = new Vector3(5.8f, 6.2f, -12.8f);
        public Vector3 cinematicLook = new Vector3(0f, 1.1f, 5.5f);

        public float positionSmooth = 7.5f;
        public float rotationSmooth = 6.8f;
        public float baseFov = 60f;
        public float nitroFov = 75f;

        public CameraViewMode CurrentMode { get; private set; } = CameraViewMode.Chase;

        private Camera _cam;
        private bool _victoryOrbit;
        private float _orbitAngle;
        private float _shakeIntensity;
        private float _freeYaw;
        private float _freePitch;
        private float _lastDragTime = -10f;
        private bool _isDragging;
        private Vector2 _lastPointerPos;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = baseFov;
        }

        private void Update()
        {
            if (_victoryOrbit || CurrentMode == CameraViewMode.Hood) return;
            // Free orbit drag on open canvas (skip touch/mouse over UI buttons)
            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                                  UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(t.fingerId);
                    if (!overUi && t.position.y > Screen.height * 0.25f)
                    {
                        _isDragging = true;
                        _lastPointerPos = t.position;
                    }
                }
                else if (t.phase == TouchPhase.Moved && _isDragging)
                {
                    Vector2 d = t.position - _lastPointerPos;
                    _lastPointerPos = t.position;
                    _freeYaw += d.x * 0.28f;
                    _freePitch = Mathf.Clamp(_freePitch - d.y * 0.18f, -12f, 34f);
                    _lastDragTime = Time.unscaledTime;
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _isDragging = false;
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                              UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                if (!overUi && Input.mousePosition.y > Screen.height * 0.22f)
                {
                    _isDragging = true;
                    _lastPointerPos = Input.mousePosition;
                }
            }
            else if (Input.GetMouseButton(0) && _isDragging)
            {
                Vector2 cur = Input.mousePosition;
                Vector2 d = cur - _lastPointerPos;
                _lastPointerPos = cur;
                _freeYaw += d.x * 0.25f;
                _freePitch = Mathf.Clamp(_freePitch - d.y * 0.16f, -12f, 34f);
                _lastDragTime = Time.unscaledTime;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                _isDragging = false;
            }

            // Gently re-center behind car after 3.2s of no dragging while driving
            if (!_isDragging && Time.unscaledTime - _lastDragTime > 3.2f)
            {
                float relax = Time.unscaledDeltaTime * 2.1f;
                _freeYaw = Mathf.Lerp(_freeYaw, 0f, relax);
                _freePitch = Mathf.Lerp(_freePitch, 0f, relax);
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (_victoryOrbit)
            {
                _orbitAngle += Time.deltaTime * 28f;
                Quaternion orbitRot = Quaternion.Euler(18f, _orbitAngle, 0f);
                Vector3 orbitPos = target.position + orbitRot * new Vector3(0f, 2.2f, -9.8f);
                transform.position = Vector3.Lerp(transform.position, orbitPos, Time.deltaTime * 3.5f);
                transform.LookAt(target.position + Vector3.up * 1.2f);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 56f, Time.deltaTime * 2.5f);
                return;
            }

            if (CurrentMode == CameraViewMode.Hood)
            {
                Vector3 pos = target.TransformPoint(hoodOffset);
                Vector3 look = target.TransformPoint(hoodLook);
                if (_shakeIntensity > 0.001f)
                {
                    pos += Random.insideUnitSphere * (_shakeIntensity * 0.4f);
                    _shakeIntensity = Mathf.MoveTowards(_shakeIntensity, 0f, Time.deltaTime * 2.4f);
                }
                transform.position = pos;
                transform.rotation = Quaternion.LookRotation(look - pos, target.up);
                if (_cam != null)
                {
                    float targetFov = (truck != null && truck.IsNitroActive) ? 80f : 68f;
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 6f);
                }
                return;
            }

            Vector3 flatForward = target.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Quaternion headingRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            Quaternion orbitOffsetRot = Quaternion.Euler(_freePitch, _freeYaw, 0f);

            Vector3 offset = CurrentMode == CameraViewMode.Cinematic ? cinematicOffset : chaseOffset;
            Vector3 lookOff = CurrentMode == CameraViewMode.Cinematic ? cinematicLook : chaseLook;

            Vector3 desiredPos = target.position + headingRot * (orbitOffsetRot * offset);
            float speedRatio = truck != null ? Mathf.Clamp01(truck.CurrentSpeedKmh / 105f) : 0f;
            desiredPos.y += speedRatio * 0.45f;

            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-positionSmooth * Time.deltaTime));
            if (_shakeIntensity > 0.001f)
            {
                transform.position += Random.insideUnitSphere * _shakeIntensity;
                _shakeIntensity = Mathf.MoveTowards(_shakeIntensity, 0f, Time.deltaTime * 2.4f);
            }

            Vector3 lookTarget = Mathf.Abs(_freeYaw) > 4f
                ? target.position + Vector3.up * 1.15f
                : target.position + headingRot * lookOff;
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
            CurrentMode = (CameraViewMode)(((int)CurrentMode + 1) % 3);
            _freeYaw = 0f;
            _freePitch = 0f;
        }

        public string GetModeLabel()
        {
            switch (CurrentMode)
            {
                case CameraViewMode.Hood: return "HOOD";
                case CameraViewMode.Cinematic: return "CINE";
                default: return "CAM";
            }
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
            _freeYaw = 0f;
            _freePitch = 0f;
            if (target == null) return;
            if (CurrentMode == CameraViewMode.Hood)
            {
                transform.position = target.TransformPoint(hoodOffset);
                transform.LookAt(target.TransformPoint(hoodLook), target.up);
                return;
            }
            Vector3 flatForward = target.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Quaternion headingRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            Vector3 offset = CurrentMode == CameraViewMode.Cinematic ? cinematicOffset : chaseOffset;
            Vector3 lookOff = CurrentMode == CameraViewMode.Cinematic ? cinematicLook : chaseLook;
            transform.position = target.position + headingRot * offset;
            transform.LookAt(target.position + headingRot * lookOff);
        }
    }
}
