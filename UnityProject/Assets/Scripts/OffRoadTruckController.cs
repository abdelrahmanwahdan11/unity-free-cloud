using UnityEngine;

namespace BridgeStunt
{
    [System.Serializable]
    public struct SuspensionStrutVisual
    {
        public Transform chassisMount;
        public WheelCollider wheelCollider;
        public Transform strutMesh;
        public float baseRadius;
    }

    /// <summary>
    /// Advanced 4WD off-road truck controller powered by PhysX WheelColliders:
    /// - Low center of mass + front/rear software anti-roll bars
    /// - Visual spring/strut compression & full wheel pose tracking
    /// - 4 real physical TireTypes interacting with SurfaceType & WeatherType
    /// - Live RPM, slip ratio (skid detection), auto-headlights, nitro & boost pads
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

        [Header("Visual Suspension Struts")]
        public SuspensionStrutVisual[] suspensionStruts;

        [Header("Tire Visual Renderers & 3D Tread Variants")]
        public Renderer[] tireRenderers;
        public Renderer[] rimRenderers;
        public MeshFilter[] tireMeshFilters;
        public Mesh slickTireMesh;
        public Mesh offRoadTireMesh;
        public Mesh snowTireMesh;
        public Mesh stuntTireMesh;
        public Material slickTireMat;
        public Material offRoadTireMat;
        public Material snowTireMat;
        public Material stuntTireMat;

        [Header("Lights & FX")]
        public Renderer chassisBodyRenderer;
        public Renderer[] brakeLightRenderers;
        public Renderer[] headlightRenderers;
        public Light[] headlightSpots;
        public ParticleSystem[] nitroFlames;
        public ParticleSystem[] dustTrails;
        public TrailRenderer[] skidTrails;

        [Header("Tuning")]
        public float maxMotorTorque = 4200f;
        public float maxReverseTorque = 2400f;
        public float maxBrakeTorque = 4400f;
        public float maxSteerAngleLow = 32f;
        public float maxSteerAngleHigh = 15f;
        public float maxSpeedKmh = 100f;
        public float nitroMaxSpeedKmh = 138f;
        public float antiRollForce = 8400f;
        public float nitroForce = 22500f;
        public float driveAssistForce = 4400f;
        public float nitroDrainPerSec = 25f;
        public float nitroRegenPerSec = 10f;
        public float steerSmoothSpeed = 9.5f;
        public Vector3 centerOfMassOffset = new Vector3(0f, -0.52f, 0.12f);

        public float CurrentSpeedKmh { get; private set; }
        public float SignedSpeedKmh { get; private set; }
        public float CurrentRPM { get; private set; } = 950f;
        public float CurrentSlipIntensity { get; private set; } // 0..1
        public float CurrentSteerAngle => _currentSteerAngle;
        public float CurrentWheelSpinDeg { get; private set; }
        public bool IsHeadlightsOn => _headlightsOn;
        public float NitroAmount { get; private set; } = 100f;
        public bool IsNitroActive { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsBraking { get; private set; }
        public bool IsAbsActive { get; private set; }
        public bool IsTcsActive { get; private set; }
        public bool IsHandbrakeActive { get; private set; }
        public bool IsFlipped { get; private set; }
        public int CurrentGear { get; private set; } = 1; // -1 = R, 0 = N, 1..5 = D
        public bool ControlsLocked { get; set; }
        public TireType CurrentTire { get; private set; } = TireType.AllTerrain;
        public WeatherType CurrentWeather { get; private set; } = WeatherType.ClearDay;
        public SurfaceType CurrentSurface { get; private set; } = SurfaceType.Metal;

        // Mobile touch inputs
        public bool TouchGas { get; set; }
        public bool TouchBrake { get; set; }
        public bool TouchLeft { get; set; }
        public bool TouchRight { get; set; }
        public bool TouchNitro { get; set; }
        public bool TouchHandbrake { get; set; }
        public bool TouchPitchUp { get; set; }
        public bool TouchPitchDown { get; set; }

        private Rigidbody _rb;
        private TireSpec _tireSpec;
        private float _currentSteerAngle;
        private float _throttleInput;
        private float _steerInput;
        private bool _brakeHeld;
        private bool _nitroInput;
        private bool _handbrakeInput;
        private bool _wasHandbrake;
        private float _airRollInput;
        private float _airPitchInput;
        private float _lastSparkTime;
        private bool _wasGroundedPrev = true;
        private float _externalBoostTimer;
        private MaterialPropertyBlock _lightPropBlock;
        private MaterialPropertyBlock _tirePropBlock;
        private readonly Color _brakeIdleColor = new Color(0.55f, 0.05f, 0.05f);
        private readonly Color _brakeActiveColor = new Color(1.0f, 0.12f, 0.06f) * 2.5f;
        private readonly Color _headIdleColor = new Color(0.55f, 0.52f, 0.42f);
        private readonly Color _headActiveColor = new Color(1.0f, 0.96f, 0.80f) * 3.0f;
        private bool _wasBrakeLit;
        private bool _headlightsOn;
        private float _flipTimer;
        private float _lastSurfaceCheck;
        private float _lastAppliedGrip = -1f;
        private float _lastImpactSfxTime;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.centerOfMass = centerOfMassOffset;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _lightPropBlock = new MaterialPropertyBlock();
            _tirePropBlock = new MaterialPropertyBlock();
            _tireSpec = TireSpec.Get(CurrentTire);
            ApplyTireVisuals();
            ApplyWheelPhysics(SurfaceType.Metal, 1.0f, true);
            UpdateBrakeLights(false);
            SetHeadlights(false);
        }

        private void Update()
        {
            ReadInputs();
            UpdateWheelVisual(frontLeftCollider, frontLeftMesh);
            UpdateWheelVisual(frontRightCollider, frontRightMesh);
            UpdateWheelVisual(rearLeftCollider, rearLeftMesh);
            UpdateWheelVisual(rearRightCollider, rearRightMesh);
            UpdateSuspensionStruts();
            UpdateEffects();
        }

        private void FixedUpdate()
        {
            Vector3 vel = _rb.linearVelocity;
            float forwardSpeed = Vector3.Dot(vel, transform.forward);
            SignedSpeedKmh = forwardSpeed * 3.6f;
            CurrentSpeedKmh = Mathf.Abs(SignedSpeedKmh);
            CurrentWheelSpinDeg = (CurrentWheelSpinDeg + forwardSpeed * 118f * Time.fixedDeltaTime) % 36000f;

            float antiRoll = antiRollForce * _tireSpec.antiRollMult;
            ApplyAntiRoll(frontLeftCollider, frontRightCollider, antiRoll);
            ApplyAntiRoll(rearLeftCollider, rearRightCollider, antiRoll);

            // Detect surface, grounded state & wheel slip ratio
            SampleGroundAndSlip();

            if (ControlsLocked)
            {
                SetAllMotorTorque(0f);
                SetAllBrakeTorque(maxBrakeTorque);
                IsNitroActive = false;
                CurrentSlipIntensity = 0f;
                CurrentRPM = Mathf.Lerp(CurrentRPM, 950f, Time.fixedDeltaTime * 5f);
                return;
            }

            float speedFactor = Mathf.Clamp01(CurrentSpeedKmh / 90f);
            float targetMaxSteer = Mathf.Lerp(maxSteerAngleLow, maxSteerAngleHigh, speedFactor);
            float targetSteer = _steerInput * targetMaxSteer;
            _currentSteerAngle = Mathf.Lerp(_currentSteerAngle, targetSteer, Time.fixedDeltaTime * steerSmoothSpeed);

            if (frontLeftCollider != null) frontLeftCollider.steerAngle = _currentSteerAngle;
            if (frontRightCollider != null) frontRightCollider.steerAngle = _currentSteerAngle;

            if (_externalBoostTimer > 0f) _externalBoostTimer -= Time.fixedDeltaTime;

            bool wantNitro = _nitroInput && NitroAmount > 2f && _throttleInput >= -0.1f;
            IsNitroActive = wantNitro || _externalBoostTimer > 0f;

            if (wantNitro)
                NitroAmount = Mathf.Max(0f, NitroAmount - nitroDrainPerSec * Time.fixedDeltaTime);
            else
                NitroAmount = Mathf.Min(100f, NitroAmount + nitroRegenPerSec * Time.fixedDeltaTime);

            float speedMult = _tireSpec.maxSpeedMult;
            float effectiveMaxSpeed = (IsNitroActive ? nitroMaxSpeedKmh : maxSpeedKmh) * speedMult;
            float motorTorque = 0f;
            float brakeTorque = 0f;
            IsBraking = false;
            IsAbsActive = false;
            IsTcsActive = false;
            IsHandbrakeActive = _handbrakeInput;
            IsFlipped = Vector3.Dot(transform.up, Vector3.up) < 0.45f;

            if (_throttleInput > 0.05f)
            {
                if (SignedSpeedKmh < -2.5f)
                {
                    brakeTorque = maxBrakeTorque;
                    IsBraking = true;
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
                    IsBraking = true;
                }
                else if (CurrentSpeedKmh < 40f)
                {
                    motorTorque = _throttleInput * maxReverseTorque;
                }
            }
            else
            {
                brakeTorque = CurrentSpeedKmh < 1.5f ? 320f : 110f;
            }

            if (_brakeHeld && Mathf.Abs(_throttleInput) < 0.05f)
            {
                brakeTorque = maxBrakeTorque;
                IsBraking = true;
            }

            // TCS (Traction Control) cuts excess motor torque on slip unless drifting with handbrake
            if (IsGrounded && motorTorque > 200f && CurrentSlipIntensity > 0.52f && !_handbrakeInput)
            {
                IsTcsActive = true;
                motorTorque *= Mathf.Lerp(1.0f, 0.46f, Mathf.Clamp01((CurrentSlipIntensity - 0.52f) / 0.45f));
            }
            // ABS modulates brake torque to prevent wheel lockup during hard braking
            if (IsGrounded && IsBraking && CurrentSpeedKmh > 14f && CurrentSlipIntensity > 0.48f && !_handbrakeInput)
            {
                IsAbsActive = true;
                brakeTorque *= (Mathf.Sin(Time.fixedTime * 38f) > 0f) ? 1.0f : 0.35f;
            }

            SetAllMotorTorque(motorTorque);
            SetAllBrakeTorque(brakeTorque);

            // Handbrake / Drift: lock rear axle and loosen rear lateral grip
            if (_handbrakeInput)
            {
                if (rearLeftCollider != null) rearLeftCollider.brakeTorque = maxBrakeTorque * 1.85f;
                if (rearRightCollider != null) rearRightCollider.brakeTorque = maxBrakeTorque * 1.85f;
                SetRearSidewaysStiffnessScale(0.42f);
                if (IsGrounded && CurrentSpeedKmh > 18f && Time.time - _lastSparkTime > 0.16f && ParticlePool.Instance != null)
                {
                    _lastSparkTime = Time.time;
                    ParticlePool.Instance.PlaySparks(transform.position - transform.forward * 1.3f, new Color(1f, 0.84f, 0.32f), 6);
                }
            }
            else if (_wasHandbrake)
            {
                ApplyWheelPhysics(CurrentSurface, 1.0f, true);
            }
            _wasHandbrake = _handbrakeInput;

            // Crisp grounded drive assist scaled lightly by grip so ice/rain still feels slippery!
            if (IsGrounded && Mathf.Abs(_throttleInput) > 0.05f && CurrentSpeedKmh < effectiveMaxSpeed)
            {
                float gripFactor = Mathf.Clamp(ComputeGripMultiplier(CurrentSurface), 0.30f, 1.15f);
                float assistScale = _throttleInput > 0f ? _throttleInput : _throttleInput * 0.65f;
                _rb.AddForce(transform.forward * (driveAssistForce * gripFactor * assistScale), ForceMode.Force);
            }

            if (IsNitroActive && CurrentSpeedKmh < nitroMaxSpeedKmh * speedMult)
            {
                float thrustScale = _externalBoostTimer > 0f ? 1.35f : 1.0f;
                _rb.AddForce(transform.forward * (nitroForce * thrustScale), ForceMode.Force);
            }

            if (!IsGrounded)
            {
                Vector3 angVel = _rb.angularVelocity;
                _rb.angularVelocity = Vector3.Lerp(angVel, new Vector3(angVel.x * 0.88f, angVel.y * 0.84f, angVel.z * 0.80f), Time.fixedDeltaTime * 1.6f);
                // Full Pro Air Pitch & Roll Control for clean ramp landings
                float pitchCmd = _airPitchInput;
                float rollCmd = _airRollInput;
                if (Mathf.Abs(pitchCmd) > 0.05f)
                    _rb.AddTorque(transform.right * (pitchCmd * 9800f), ForceMode.Force);
                if (Mathf.Abs(rollCmd) > 0.05f)
                    _rb.AddTorque(-transform.forward * (rollCmd * 8200f), ForceMode.Force);
                if (Mathf.Abs(_steerInput) > 0.1f)
                    _rb.AddTorque(Vector3.up * (_steerInput * 1650f), ForceMode.Force);
            }
            else
            {
                if (!_wasGroundedPrev && CurrentSpeedKmh > 12f && ParticlePool.Instance != null)
                {
                    ParticlePool.Instance.PlaySparks(transform.position + Vector3.up * 0.1f, new Color(1f, 0.88f, 0.45f), 8);
                }
                _rb.AddForce(-transform.up * (CurrentSpeedKmh * 18f), ForceMode.Force);
            }
            _wasGroundedPrev = IsGrounded;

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

            UpdateGearAndRpm();
        }

        private void SampleGroundAndSlip()
        {
            WheelCollider[] wheels = { frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider };
            bool anyGrounded = false;
            float maxSlip = 0f;
            SurfaceType sampledSurface = CurrentSurface;
            float surfaceFriction = 1.0f;

            for (int i = 0; i < wheels.Length; i++)
            {
                var wc = wheels[i];
                if (wc == null) continue;
                if (wc.GetGroundHit(out WheelHit hit))
                {
                    anyGrounded = true;
                    float slip = Mathf.Max(Mathf.Abs(hit.forwardSlip), Mathf.Abs(hit.sidewaysSlip));
                    if (slip > maxSlip) maxSlip = slip;

                    if (Time.fixedTime - _lastSurfaceCheck > 0.08f && hit.collider != null)
                    {
                        var ts = hit.collider.GetComponent<TrackSurface>();
                        if (ts != null)
                        {
                            sampledSurface = ts.surfaceType;
                            surfaceFriction = ts.frictionScale;
                        }
                    }
                }
            }

            IsGrounded = anyGrounded;
            if (Time.fixedTime - _lastSurfaceCheck > 0.08f)
            {
                _lastSurfaceCheck = Time.fixedTime;
                CurrentSurface = sampledSurface;
                ApplyWheelPhysics(sampledSurface, surfaceFriction, false);
            }

            float targetSlip = anyGrounded && CurrentSpeedKmh > 6f ? Mathf.Clamp01((maxSlip - 0.26f) / 0.65f) : 0f;
            CurrentSlipIntensity = Mathf.Lerp(CurrentSlipIntensity, targetSlip, Time.fixedDeltaTime * 10f);
        }

        private float ComputeGripMultiplier(SurfaceType surface)
        {
            float mult = 1.0f;
            if (CurrentWeather == WeatherType.HeavyRain)
            {
                mult *= _tireSpec.rainMult;
            }
            else if (CurrentWeather == WeatherType.SnowFog)
            {
                mult *= _tireSpec.snowWeatherMult;
            }

            if (surface == SurfaceType.Ice || surface == SurfaceType.Glass)
            {
                mult *= _tireSpec.iceSurfaceMult;
            }
            else if (surface == SurfaceType.Wood)
            {
                mult *= _tireSpec.woodSurfaceMult;
            }

            return mult;
        }

        private void ApplyWheelPhysics(SurfaceType surface, float surfaceFriction, bool force)
        {
            float mult = ComputeGripMultiplier(surface) * surfaceFriction;
            if (!force && Mathf.Abs(mult - _lastAppliedGrip) < 0.015f) return;
            _lastAppliedGrip = mult;

            WheelCollider[] wheels = { frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider };
            var spring = new JointSpring
            {
                spring = _tireSpec.springRate,
                damper = _tireSpec.damperRate,
                targetPosition = 0.5f,
            };
            var fwd = new WheelFrictionCurve
            {
                extremumSlip = 0.38f,
                extremumValue = _tireSpec.fwdExtVal,
                asymptoteSlip = 0.80f,
                asymptoteValue = 1.02f,
                stiffness = Mathf.Max(0.28f, _tireSpec.baseFwdStiff * mult),
            };
            var side = new WheelFrictionCurve
            {
                extremumSlip = 0.24f,
                extremumValue = _tireSpec.sideExtVal,
                asymptoteSlip = 0.60f,
                asymptoteValue = 0.92f,
                stiffness = Mathf.Max(0.24f, _tireSpec.baseSideStiff * mult),
            };

            for (int i = 0; i < wheels.Length; i++)
            {
                var wc = wheels[i];
                if (wc == null) continue;
                wc.suspensionDistance = _tireSpec.suspensionDist;
                wc.suspensionSpring = spring;
                wc.forwardFriction = fwd;
                wc.sidewaysFriction = side;
            }
        }

        public void SetTireType(TireType tire)
        {
            CurrentTire = tire;
            _tireSpec = TireSpec.Get(tire);
            ApplyTireVisuals();
            ApplyWheelPhysics(CurrentSurface, 1.0f, true);
        }

        public void SetWeather(WeatherType weather)
        {
            CurrentWeather = weather;
            SetHeadlights(weather == WeatherType.SnowFog || weather == WeatherType.NeonNight);
            ApplyWheelPhysics(CurrentSurface, 1.0f, true);
        }

        public void SetHeadlights(bool on)
        {
            _headlightsOn = on;
            if (headlightSpots != null)
            {
                for (int i = 0; i < headlightSpots.Length; i++)
                {
                    if (headlightSpots[i] != null) headlightSpots[i].enabled = on;
                }
            }
            if (headlightRenderers != null)
            {
                Color c = on ? _headActiveColor : _headIdleColor;
                for (int i = 0; i < headlightRenderers.Length; i++)
                {
                    var r = headlightRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_lightPropBlock);
                    _lightPropBlock.SetColor(EmissionColorId, c);
                    r.SetPropertyBlock(_lightPropBlock);
                }
            }
        }

        private void ApplyTireVisuals()
        {
            Mesh targetMesh = stuntTireMesh;
            Material targetMat = stuntTireMat;
            switch (CurrentTire)
            {
                case TireType.Slick: targetMesh = slickTireMesh; targetMat = slickTireMat; break;
                case TireType.OffRoad: targetMesh = offRoadTireMesh; targetMat = offRoadTireMat; break;
                case TireType.Snow: targetMesh = snowTireMesh; targetMat = snowTireMat; break;
                default: targetMesh = stuntTireMesh; targetMat = stuntTireMat; break;
            }

            if (tireMeshFilters != null && targetMesh != null)
            {
                for (int i = 0; i < tireMeshFilters.Length; i++)
                {
                    if (tireMeshFilters[i] != null) tireMeshFilters[i].sharedMesh = targetMesh;
                }
            }

            if (tireRenderers != null)
            {
                for (int i = 0; i < tireRenderers.Length; i++)
                {
                    var r = tireRenderers[i];
                    if (r == null) continue;
                    if (targetMat != null)
                    {
                        if (r.sharedMaterials.Length > 1)
                        {
                            var mats = r.sharedMaterials;
                            mats[0] = targetMat;
                            r.sharedMaterials = mats;
                        }
                        else
                        {
                            r.sharedMaterial = targetMat;
                        }
                        _tirePropBlock.Clear();
                        r.SetPropertyBlock(_tirePropBlock);
                    }
                    else
                    {
                        r.GetPropertyBlock(_tirePropBlock);
                        _tirePropBlock.SetColor(ColorId, _tireSpec.tireTint);
                        r.SetPropertyBlock(_tirePropBlock);
                    }
                }
            }
            if (rimRenderers != null)
            {
                for (int i = 0; i < rimRenderers.Length; i++)
                {
                    var r = rimRenderers[i];
                    if (r == null) continue;
                    int slot = r.sharedMaterials.Length > 1 ? 1 : 0;
                    r.GetPropertyBlock(_tirePropBlock, slot);
                    _tirePropBlock.SetColor(ColorId, _tireSpec.rimColor);
                    r.SetPropertyBlock(_tirePropBlock, slot);
                }
            }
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
            _handbrakeInput = TouchHandbrake || Input.GetKey(KeyCode.H);
            _brakeHeld = TouchBrake && !TouchGas;
            // Air Pitch: W/Gas pitches nose down slightly for flat landings, S/Brake pitches up
            float touchPitch = (TouchPitchUp ? -1f : 0f) + (TouchPitchDown ? 1f : 0f);
            _airPitchInput = Mathf.Abs(touchPitch) > 0.05f ? touchPitch : _throttleInput * 0.85f;
            float keyRoll = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            _airRollInput = Mathf.Abs(keyRoll) > 0.05f ? keyRoll : _steerInput * 0.72f;
            if (Input.GetKeyDown(KeyCode.F)) TriggerFlipRecovery();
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

        private void ApplyAntiRoll(WheelCollider left, WheelCollider right, float forceMag)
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

            float force = (travelL - travelR) * forceMag;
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

        private void UpdateSuspensionStruts()
        {
            if (suspensionStruts == null) return;
            for (int i = 0; i < suspensionStruts.Length; i++)
            {
                var s = suspensionStruts[i];
                if (s.chassisMount == null || s.wheelCollider == null || s.strutMesh == null) continue;
                s.wheelCollider.GetWorldPose(out Vector3 wheelPos, out _);
                Vector3 a = s.chassisMount.position;
                Vector3 diff = wheelPos - a;
                float len = diff.magnitude;
                if (len < 0.01f) continue;
                s.strutMesh.position = a + diff * 0.5f;
                s.strutMesh.up = diff / len;
                float rad = s.baseRadius > 0.01f ? s.baseRadius : 0.065f;
                s.strutMesh.localScale = new Vector3(rad, len * 0.5f, rad);
            }
        }

        private void UpdateEffects()
        {
            bool brakeLit = (_throttleInput < -0.05f) || (_brakeHeld && CurrentSpeedKmh > 1f) || ControlsLocked;
            if (brakeLit != _wasBrakeLit) UpdateBrakeLights(brakeLit);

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

            if (skidTrails != null)
            {
                bool emitSkid = IsGrounded && (_handbrakeInput || CurrentSlipIntensity > 0.42f) && CurrentSpeedKmh > 10f && !ControlsLocked;
                Color skidCol = new Color(0.08f, 0.08f, 0.09f, 0.65f);
                if (CurrentSurface == SurfaceType.Ice || CurrentSurface == SurfaceType.Glass || CurrentWeather == WeatherType.SnowFog)
                    skidCol = new Color(0.76f, 0.90f, 1.0f, 0.55f);
                else if (CurrentWeather == WeatherType.HeavyRain || CurrentSurface == SurfaceType.Wood)
                    skidCol = new Color(0.30f, 0.22f, 0.14f, 0.62f);
                for (int i = 0; i < skidTrails.Length; i++)
                {
                    var tr = skidTrails[i];
                    if (tr == null) continue;
                    tr.emitting = emitSkid;
                    tr.startColor = skidCol;
                    tr.endColor = new Color(skidCol.r, skidCol.g, skidCol.b, 0f);
                }
            }

            if (dustTrails != null)
            {
                bool emitDust = IsGrounded && (CurrentSpeedKmh > 11f || CurrentSlipIntensity > 0.2f) && !ControlsLocked;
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
                r.GetPropertyBlock(_lightPropBlock);
                _lightPropBlock.SetColor(EmissionColorId, col);
                r.SetPropertyBlock(_lightPropBlock);
            }
        }

        private void UpdateGearAndRpm()
        {
            if (SignedSpeedKmh < -1.5f) { CurrentGear = -1; }
            else if (CurrentSpeedKmh < 1.2f) { CurrentGear = 0; }
            else if (CurrentSpeedKmh < 24f) CurrentGear = 1;
            else if (CurrentSpeedKmh < 46f) CurrentGear = 2;
            else if (CurrentSpeedKmh < 70f) CurrentGear = 3;
            else if (CurrentSpeedKmh < 96f) CurrentGear = 4;
            else CurrentGear = 5;

            float gearMin = 0f, gearMax = 26f;
            if (CurrentGear == 2) { gearMin = 18f; gearMax = 48f; }
            else if (CurrentGear == 3) { gearMin = 38f; gearMax = 72f; }
            else if (CurrentGear == 4) { gearMin = 60f; gearMax = 98f; }
            else if (CurrentGear == 5) { gearMin = 84f; gearMax = 140f; }

            float norm = CurrentGear == 0
                ? Mathf.Abs(_throttleInput) * 0.45f
                : Mathf.Clamp01((CurrentSpeedKmh - gearMin) / Mathf.Max(1f, gearMax - gearMin));
            float targetRpm = Mathf.Lerp(950f, 7000f, norm) + (IsNitroActive ? 450f : 0f);
            CurrentRPM = Mathf.Lerp(CurrentRPM, targetRpm, Time.fixedDeltaTime * 8f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            var mpSync = FindFirstObjectByType<MultiplayerSyncController>();
            if (mpSync != null) mpSync.NotifyLocalTruckCollision(collision);

            if (Time.time - _lastImpactSfxTime < 0.16f) return;
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 4.5f) return;
            _lastImpactSfxTime = Time.time;

            var ts = collision.collider.GetComponent<TrackSurface>();
            SurfaceType st = ts != null ? ts.surfaceType : SurfaceType.Metal;
            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null)
            {
                if (st == SurfaceType.Wood) audio.PlayWoodHit(Mathf.Clamp01(impact / 16f));
                else audio.PlayMetalHit(Mathf.Clamp01(impact / 18f));
            }
            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null && impact > 8f) cam.AddShake(Mathf.Clamp(impact * 0.01f, 0.05f, 0.22f));
        }

        private void SetRearSidewaysStiffnessScale(float scale)
        {
            WheelCollider[] rears = { rearLeftCollider, rearRightCollider };
            float baseStiff = Mathf.Max(0.24f, _tireSpec.baseSideStiff * ComputeGripMultiplier(CurrentSurface) * scale);
            for (int i = 0; i < rears.Length; i++)
            {
                if (rears[i] == null) continue;
                var sc = rears[i].sidewaysFriction;
                sc.stiffness = baseStiff;
                rears[i].sidewaysFriction = sc;
            }
        }

        public void TriggerFlipRecovery()
        {
            if (ControlsLocked || _rb == null) return;
            float yaw = transform.eulerAngles.y;
            _rb.linearVelocity = Vector3.up * 2.5f;
            _rb.angularVelocity = Vector3.zero;
            transform.position += Vector3.up * 1.65f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _flipTimer = 0f;
            if (ParticlePool.Instance != null)
                ParticlePool.Instance.PlaySparks(transform.position, new Color(0.32f, 0.90f, 1.0f), 10);
        }

        public void SetBodyPaintMaterial(Material paintMat)
        {
            if (chassisBodyRenderer == null || paintMat == null) return;
            var mats = chassisBodyRenderer.sharedMaterials;
            if (mats.Length > 1)
            {
                mats[1] = paintMat;
                chassisBodyRenderer.sharedMaterials = mats;
            }
        }

        public void AddNitro(float amount)
        {
            NitroAmount = Mathf.Clamp(NitroAmount + amount, 0f, 100f);
        }

        public void TriggerSpeedBoost(float duration, float impulseForward)
        {
            _externalBoostTimer = Mathf.Max(_externalBoostTimer, duration);
            AddNitro(42f);
            _rb.AddForce(transform.forward * impulseForward, ForceMode.Impulse);
        }

        public void ApplyExternalWind(Vector3 force)
        {
            if (!ControlsLocked) _rb.AddForce(force, ForceMode.Force);
        }

        public void ApplyExplosion(float force, Vector3 center, float radius, float upwards)
        {
            _rb.AddExplosionForce(force, center, radius, upwards, ForceMode.Impulse);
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
            NitroAmount = Mathf.Max(NitroAmount, 70f);
            ApplyWheelPhysics(CurrentSurface, 1.0f, true);
        }
    }
}
