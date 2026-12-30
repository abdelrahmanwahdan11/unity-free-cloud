using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// 4WD off-road truck controller powered by PhysX WheelColliders, tuned springs,
    /// anti-roll bars, speed-sensitive steering, nitro boost, and mobile/keyboard input.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class OffRoadTruckController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        public WheelCollider frontLeftCollider;
        public WheelCollider frontRightCollider;
        public WheelCollider rearLeftCollider;
        public WheelCollider rearRightCollider;

        [Header("Wheel Visuals")]
        public Transform frontLeftMesh;
        public Transform frontRightMesh;
        public Transform rearLeftMesh;
        public Transform rearRightMesh;

        [Header("Lights & FX")]
        public Renderer[] brakeLightRenderers;
        public ParticleSystem[] nitroFlames;
        public ParticleSystem[] dustTrails;

        [Header("Tuning")]
        public float maxMotorTorque = 4200f;
        public float maxReverseTorque = 2400f;
        public float maxBrakeTorque = 4200f;
        public float maxSteerAngleLow = 32f;
        public float maxSteerAngleHigh = 16f;
        public float maxSpeedKmh = 98f;
        public float nitroMaxSpeedKmh = 136f;
        public float antiRollForce = 6800f;
        public float nitroForce = 22000f;
        public float driveAssistForce = 4200f;
        public float nitroDrainPerSec = 26f;
        public float nitroRegenPerSec = 10f;
        public float steerSmoothSpeed = 9f;
        public Vector3 centerOfMassOffset = new Vector3(0f, -0.38f, 0.14f);

        public float CurrentSpeedKmh { get; private set; }
        public float SignedSpeedKmh { get; private set; }
        public float NitroAmount { get; private set; } = 100f; // 0..100
        public bool IsNitroActive { get; private set; }
        public bool IsGrounded { get; private set; }
        public int CurrentGear { get; private set; } = 1; // -1 = R, 0 = N, 1..5 = D
        public bool ControlsLocked { get; set; }

        // Mobile touch inputs (set by TouchButton / HudController)
        public bool TouchGas { get; set; }
        public bool TouchBrake { get; set; }
        public bool TouchLeft { get; set; }
        public bool TouchRight { get; set; }
        public bool TouchNitro { get; set; }

        private Rigidbody _rb;
        private float _currentSteerAngle;
        private float _throttleInput;
        private float _steerInput;
        private bool _brakeHeld;
        private bool _nitroInput;
        private float _externalBoostTimer;
        private MaterialPropertyBlock _brakePropBlock;
        private Color _brakeIdleColor = new Color(0.55f, 0.05f, 0.05f);
        private Color _brakeActiveColor = new Color(1.0f, 0.12f, 0.06f) * 2.5f;
        private bool _wasBrakeLit;
        private float _flipTimer;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.centerOfMass = centerOfMassOffset;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _brakePropBlock = new MaterialPropertyBlock();
            UpdateBrakeLights(false);
        }

        private void Update()
        {
            ReadInputs();
            UpdateWheelVisual(frontLeftCollider, frontLeftMesh);
            UpdateWheelVisual(frontRightCollider, frontRightMesh);
            UpdateWheelVisual(rearLeftCollider, rearLeftMesh);
            UpdateWheelVisual(rearRightCollider, rearRightMesh);
            UpdateEffects();
        }

        private void FixedUpdate()
        {
            Vector3 vel = _rb.linearVelocity;
            float forwardSpeed = Vector3.Dot(vel, transform.forward);
            SignedSpeedKmh = forwardSpeed * 3.6f;
            CurrentSpeedKmh = Mathf.Abs(SignedSpeedKmh);

            ApplyAntiRoll(frontLeftCollider, frontRightCollider);
            ApplyAntiRoll(rearLeftCollider, rearRightCollider);

            IsGrounded = (frontLeftCollider != null && frontLeftCollider.isGrounded)
                || (frontRightCollider != null && frontRightCollider.isGrounded)
                || (rearLeftCollider != null && rearLeftCollider.isGrounded)
                || (rearRightCollider != null && rearRightCollider.isGrounded);

            if (ControlsLocked)
            {
                SetAllMotorTorque(0f);
                SetAllBrakeTorque(maxBrakeTorque);
                IsNitroActive = false;
                return;
            }

            float speedFactor = Mathf.Clamp01(CurrentSpeedKmh / 85f);
            float targetMaxSteer = Mathf.Lerp(maxSteerAngleLow, maxSteerAngleHigh, speedFactor);
            float targetSteer = _steerInput * targetMaxSteer;
            _currentSteerAngle = Mathf.Lerp(_currentSteerAngle, targetSteer, Time.fixedDeltaTime * steerSmoothSpeed);

            if (frontLeftCollider != null) frontLeftCollider.steerAngle = _currentSteerAngle;
            if (frontRightCollider != null) frontRightCollider.steerAngle = _currentSteerAngle;

            // Nitro logic
            if (_externalBoostTimer > 0f)
            {
                _externalBoostTimer -= Time.fixedDeltaTime;
            }

            bool wantNitro = _nitroInput && NitroAmount > 2f && _throttleInput >= -0.1f;
            IsNitroActive = wantNitro || _externalBoostTimer > 0f;

            if (wantNitro)
            {
                NitroAmount = Mathf.Max(0f, NitroAmount - nitroDrainPerSec * Time.fixedDeltaTime);
            }
            else
            {
                NitroAmount = Mathf.Min(100f, NitroAmount + nitroRegenPerSec * Time.fixedDeltaTime);
            }

            float effectiveMaxSpeed = IsNitroActive ? nitroMaxSpeedKmh : maxSpeedKmh;
            float motorTorque = 0f;
            float brakeTorque = 0f;

            if (_throttleInput > 0.05f)
            {
                if (SignedSpeedKmh < -2.5f)
                {
                    brakeTorque = maxBrakeTorque;
                }
                else if (CurrentSpeedKmh < effectiveMaxSpeed)
                {
                    motorTorque = _throttleInput * (IsNitroActive ? maxMotorTorque * 1.45f : maxMotorTorque);
                }
            }
            else if (_throttleInput < -0.05f)
            {
                if (SignedSpeedKmh > 2.5f)
                {
                    brakeTorque = maxBrakeTorque;
                }
                else if (CurrentSpeedKmh < 38f)
                {
                    motorTorque = _throttleInput * maxReverseTorque;
                }
            }
            else
            {
                // Gentle rolling resistance so vehicle feels grounded on sky bridges
                brakeTorque = CurrentSpeedKmh < 1.5f ? 320f : 120f;
            }

            if (_brakeHeld && Mathf.Abs(_throttleInput) < 0.05f)
            {
                brakeTorque = maxBrakeTorque;
            }

            SetAllMotorTorque(motorTorque);
            SetAllBrakeTorque(brakeTorque);

            // Crisp grounded drive assist so launch & bridge climbs feel lively
            if (IsGrounded && Mathf.Abs(_throttleInput) > 0.05f && CurrentSpeedKmh < effectiveMaxSpeed)
            {
                float assistScale = _throttleInput > 0f ? _throttleInput : _throttleInput * 0.65f;
                _rb.AddForce(transform.forward * (driveAssistForce * assistScale), ForceMode.Force);
            }

            // Apply physical nitro thrust along forward axis
            if (IsNitroActive && CurrentSpeedKmh < nitroMaxSpeedKmh)
            {
                float thrustScale = _externalBoostTimer > 0f ? 1.35f : 1.0f;
                _rb.AddForce(transform.forward * (nitroForce * thrustScale), ForceMode.Force);
            }

            // Slight airborne pitch/yaw stabilization for fun jumps
            if (!IsGrounded)
            {
                Vector3 angVel = _rb.angularVelocity;
                _rb.angularVelocity = Vector3.Lerp(angVel, new Vector3(angVel.x * 0.85f, angVel.y * 0.8f, angVel.z * 0.75f), Time.fixedDeltaTime * 2f);
                if (Mathf.Abs(_steerInput) > 0.1f)
                {
                    _rb.AddTorque(Vector3.up * (_steerInput * 1200f), ForceMode.Force);
                }
            }
            else
            {
                // Subtle downforce scales with speed for crisp grip on ramps
                _rb.AddForce(-transform.up * (CurrentSpeedKmh * 16f), ForceMode.Force);
            }

            // Auto-detect flip upside-down when nearly stationary
            if (Vector3.Dot(transform.up, Vector3.up) < 0.2f && CurrentSpeedKmh < 4f)
            {
                _flipTimer += Time.fixedDeltaTime;
                if (_flipTimer > 2.2f)
                {
                    _flipTimer = 0f;
                    var gm = FindFirstObjectByType<GameManager>();
                    if (gm != null) gm.RespawnAtCheckpoint();
                }
            }
            else
            {
                _flipTimer = 0f;
            }

            UpdateGear();
        }

        private void ReadInputs()
        {
            float keyThrottle = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keyThrottle += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keyThrottle -= 1f;

            float keySteer = 0f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keySteer += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keySteer -= 1f;

            bool keyNitro = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.Space);

            float touchThrottle = (TouchGas ? 1f : 0f) - (TouchBrake ? 1f : 0f);
            float touchSteer = (TouchRight ? 1f : 0f) - (TouchLeft ? 1f : 0f);

            _throttleInput = Mathf.Abs(touchThrottle) > 0.01f ? touchThrottle : keyThrottle;
            _steerInput = Mathf.Abs(touchSteer) > 0.01f ? touchSteer : keySteer;
            _nitroInput = TouchNitro || keyNitro;
            _brakeHeld = TouchBrake && !TouchGas;
        }

        private void SetAllMotorTorque(float totalTorque)
        {
            float perWheel = totalTorque * 0.25f;
            if (frontLeftCollider != null) frontLeftCollider.motorTorque = perWheel;
            if (frontRightCollider != null) frontRightCollider.motorTorque = perWheel;
            if (rearLeftCollider != null) rearLeftCollider.motorTorque = perWheel;
            if (rearRightCollider != null) rearRightCollider.motorTorque = perWheel;
        }

        private void SetAllBrakeTorque(float torque)
        {
            if (frontLeftCollider != null) frontLeftCollider.brakeTorque = torque;
            if (frontRightCollider != null) frontRightCollider.brakeTorque = torque;
            if (rearLeftCollider != null) rearLeftCollider.brakeTorque = torque * 1.15f;
            if (rearRightCollider != null) rearRightCollider.brakeTorque = torque * 1.15f;
        }

        private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            if (left == null || right == null) return;
            float travelL = 1f;
            float travelR = 1f;

            bool groundedL = left.GetGroundHit(out WheelHit hitL);
            if (groundedL)
                travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;

            bool groundedR = right.GetGroundHit(out WheelHit hitR);
            if (groundedR)
                travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;

            float force = (travelL - travelR) * antiRollForce;
            if (groundedL) _rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (groundedR) _rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        private void UpdateWheelVisual(WheelCollider col, Transform visual)
        {
            if (col == null || visual == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            visual.position = pos;
            visual.rotation = rot;
        }

        private void UpdateEffects()
        {
            bool brakeLit = (_throttleInput < -0.05f) || (_brakeHeld && CurrentSpeedKmh > 1f) || ControlsLocked;
            if (brakeLit != _wasBrakeLit)
            {
                UpdateBrakeLights(brakeLit);
            }

            if (nitroFlames != null)
            {
                for (int i = 0; i < nitroFlames.Length; i++)
                {
                    var ps = nitroFlames[i];
                    if (ps == null) continue;
                    var em = ps.emission;
                    em.enabled = IsNitroActive && !ControlsLocked;
                }
            }

            if (dustTrails != null)
            {
                bool emitDust = IsGrounded && CurrentSpeedKmh > 12f && !ControlsLocked;
                for (int i = 0; i < dustTrails.Length; i++)
                {
                    var ps = dustTrails[i];
                    if (ps == null) continue;
                    var em = ps.emission;
                    em.enabled = emitDust;
                }
            }
        }

        private void UpdateBrakeLights(bool lit)
        {
            _wasBrakeLit = lit;
            if (brakeLightRenderers == null) return;
            Color col = lit ? _brakeActiveColor : _brakeIdleColor;
            for (int i = 0; i < brakeLightRenderers.Length; i++)
            {
                var r = brakeLightRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_brakePropBlock);
                _brakePropBlock.SetColor(EmissionColorId, col);
                r.SetPropertyBlock(_brakePropBlock);
            }
        }

        private void UpdateGear()
        {
            if (SignedSpeedKmh < -1.5f) { CurrentGear = -1; return; }
            if (CurrentSpeedKmh < 1.2f) { CurrentGear = 0; return; }
            if (CurrentSpeedKmh < 22f) CurrentGear = 1;
            else if (CurrentSpeedKmh < 42f) CurrentGear = 2;
            else if (CurrentSpeedKmh < 65f) CurrentGear = 3;
            else if (CurrentSpeedKmh < 90f) CurrentGear = 4;
            else CurrentGear = 5;
        }

        public void AddNitro(float amount)
        {
            NitroAmount = Mathf.Clamp(NitroAmount + amount, 0f, 100f);
        }

        public void TriggerSpeedBoost(float duration, float impulseForward)
        {
            _externalBoostTimer = Mathf.Max(_externalBoostTimer, duration);
            AddNitro(40f);
            _rb.AddForce(transform.forward * impulseForward, ForceMode.Impulse);
        }

        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
            _currentSteerAngle = 0f;
            _externalBoostTimer = 0f;
            _flipTimer = 0f;
            SetAllMotorTorque(0f);
            SetAllBrakeTorque(0f);
            NitroAmount = Mathf.Max(NitroAmount, 65f);
        }
    }
}
