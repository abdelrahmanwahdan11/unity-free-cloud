using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Remote player's sculpted OffRoad_4x4.fbx vehicle driven by:
    /// - Cubic Hermite position interpolation + Quaternion Slerp + short Dead Reckoning
    /// - Full 4-wheel steering, spin, and 3D tire tread mesh swapping
    /// - Brake lights, headlights/spotlights, nitro flames
    /// - Kinematic Rigidbody + BoxCollider for real mutual bridge collisions
    /// - Always-facing floating nameplate ("PLAYER 1" / "PLAYER 2")
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RemoteTruckController : MonoBehaviour
    {
        [Header("Body & Paint")]
        public Renderer chassisBodyRenderer;
        public Renderer[] brakeLightRenderers;
        public Renderer[] headlightRenderers;
        public Light[] headlightSpots;
        public ParticleSystem[] nitroFlames;

        [Header("Wheels")]
        public Transform[] wheelPivots; // FL, FR, RL, RR
        public Renderer[] tireRenderers;
        public MeshFilter[] tireMeshFilters;
        public Renderer[] rimRenderers;
        public Mesh slickTireMesh;
        public Mesh offRoadTireMesh;
        public Mesh snowTireMesh;
        public Mesh stuntTireMesh;
        public Material slickTireMat;
        public Material offRoadTireMat;
        public Material snowTireMat;
        public Material stuntTireMat;

        [Header("Nameplate")]
        public TextMesh nameplateText;
        public Transform nameplateRoot;

        public float CurrentProgress { get; private set; }
        public Vector3 LatestVelocity { get; private set; }

        private Rigidbody _rb;
        private RemoteVehicleState _prevState;
        private RemoteVehicleState _targetState;
        private bool _hasFirstState;
        private float _lastPacketLocalTime;
        private float _packetInterval = 0.045f;
        private TireType _currentTire = (TireType)(-1);
        private bool _lastHeadlights = false;
        private bool _lastBraking = false;
        private MaterialPropertyBlock _lightBlock;
        private MaterialPropertyBlock _tireBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _lightBlock = new MaterialPropertyBlock();
            _tireBlock = new MaterialPropertyBlock();
        }

        public void SetPlayerAppearance(string label, Material bodyPaint, Color labelColor)
        {
            if (nameplateText != null)
            {
                nameplateText.text = label;
                nameplateText.color = labelColor;
            }
            if (chassisBodyRenderer != null && bodyPaint != null)
            {
                var mats = chassisBodyRenderer.sharedMaterials;
                if (mats.Length > 1)
                {
                    mats[1] = bodyPaint;
                    chassisBodyRenderer.sharedMaterials = mats;
                }
            }
        }

        public void ResetToPose(Vector3 pos, Quaternion rot)
        {
            _hasFirstState = false;
            CurrentProgress = 0f;
            LatestVelocity = Vector3.zero;
            transform.SetPositionAndRotation(pos, rot);
            _rb.position = pos;
            _rb.rotation = rot;
        }

        public void ApplyNetworkState(in RemoteVehicleState state)
        {
            float now = Time.unscaledTime;
            if (!_hasFirstState)
            {
                _hasFirstState = true;
                _prevState = state;
                _targetState = state;
                _lastPacketLocalTime = now;
                _packetInterval = NetworkSessionManager.VehicleTickInterval;
                transform.SetPositionAndRotation(state.position, state.rotation);
                _rb.position = state.position;
                _rb.rotation = state.rotation;
            }
            else
            {
                float dt = now - _lastPacketLocalTime;
                if (dt > 0.01f && dt < 0.5f)
                {
                    _packetInterval = Mathf.Lerp(_packetInterval, dt, 0.35f);
                }
                _prevState = _targetState;
                _prevState.position = transform.position;
                _prevState.rotation = transform.rotation;
                _targetState = state;
                _lastPacketLocalTime = now;

                // Snap on teleport/respawn/level jump
                if (Vector3.Distance(transform.position, state.position) > 12f)
                {
                    _prevState = state;
                    transform.SetPositionAndRotation(state.position, state.rotation);
                    _rb.position = state.position;
                    _rb.rotation = state.rotation;
                }
            }

            LatestVelocity = state.velocity;
            CurrentProgress = state.progress;

            if (state.tireType != _currentTire)
            {
                ApplyTireVariant(state.tireType);
            }
            if (state.headlightsOn != _lastHeadlights)
            {
                SetHeadlights(state.headlightsOn);
            }
            if (state.isBraking != _lastBraking)
            {
                SetBrakeLights(state.isBraking);
            }
            if (nitroFlames != null)
            {
                for (int i = 0; i < nitroFlames.Length; i++)
                {
                    if (nitroFlames[i] == null) continue;
                    var em = nitroFlames[i].emission;
                    em.enabled = state.isNitro;
                }
            }
        }

        private void Update()
        {
            if (_hasFirstState)
            {
                float age = Time.unscaledTime - _lastPacketLocalTime;
                float dt = Mathf.Clamp(_packetInterval, 0.02f, 0.25f);
                float u = age / dt;

                Vector3 interpPos;
                Quaternion interpRot;

                if (u <= 1.0f)
                {
                    // Cubic Hermite interpolation using velocity tangents
                    float t = Mathf.Clamp01(u);
                    float t2 = t * t;
                    float t3 = t2 * t;
                    float h00 = 2f * t3 - 3f * t2 + 1f;
                    float h10 = t3 - 2f * t2 + t;
                    float h01 = -2f * t3 + 3f * t2;
                    float h11 = t3 - t2;

                    Vector3 v0 = Vector3.ClampMagnitude(_prevState.velocity, 45f);
                    Vector3 v1 = Vector3.ClampMagnitude(_targetState.velocity, 45f);
                    interpPos = h00 * _prevState.position + h10 * dt * v0 + h01 * _targetState.position + h11 * dt * v1;
                    interpRot = Quaternion.Slerp(_prevState.rotation, _targetState.rotation, t);
                }
                else
                {
                    // Bounded Dead Reckoning extrapolation (up to 0.20s)
                    float extra = Mathf.Clamp(age - dt, 0f, 0.20f);
                    interpPos = _targetState.position + _targetState.velocity * extra;
                    Vector3 ang = _targetState.angularVelocity;
                    float angMag = ang.magnitude;
                    if (angMag > 0.02f && extra > 0.001f)
                    {
                        Quaternion deltaRot = Quaternion.AngleAxis(angMag * extra * Mathf.Rad2Deg, ang / angMag);
                        interpRot = deltaRot * _targetState.rotation;
                    }
                    else
                    {
                        interpRot = _targetState.rotation;
                    }
                }

                transform.SetPositionAndRotation(interpPos, interpRot);
                _rb.position = interpPos;
                _rb.rotation = interpRot;

                // Mirror wheel steer & spin smoothly
                if (wheelPivots != null && wheelPivots.Length >= 4)
                {
                    float spin = _targetState.wheelSpin + (age * _targetState.velocity.magnitude * 115f);
                    float steer = Mathf.Lerp(_prevState.steerAngle, _targetState.steerAngle, Mathf.Clamp01(u));
                    Quaternion spinRot = Quaternion.Euler(spin, 0f, 0f);
                    Quaternion steerSpin = Quaternion.Euler(0f, steer, 0f) * spinRot;
                    if (wheelPivots[0] != null) wheelPivots[0].localRotation = steerSpin;
                    if (wheelPivots[1] != null) wheelPivots[1].localRotation = steerSpin;
                    if (wheelPivots[2] != null) wheelPivots[2].localRotation = spinRot;
                    if (wheelPivots[3] != null) wheelPivots[3].localRotation = spinRot;
                }
            }

            if (nameplateRoot != null && Camera.main != null)
            {
                Vector3 dir = nameplateRoot.position - Camera.main.transform.position;
                if (dir.sqrMagnitude > 0.01f)
                    nameplateRoot.rotation = Quaternion.LookRotation(dir);
            }
        }

        private void ApplyTireVariant(TireType tire)
        {
            _currentTire = tire;
            TireSpec spec = TireSpec.Get(tire);
            Mesh targetMesh = stuntTireMesh;
            Material targetMat = stuntTireMat;
            switch (tire)
            {
                case TireType.Slick: targetMesh = slickTireMesh; targetMat = slickTireMat; break;
                case TireType.OffRoad: targetMesh = offRoadTireMesh; targetMat = offRoadTireMat; break;
                case TireType.Snow: targetMesh = snowTireMesh; targetMat = snowTireMat; break;
            }
            if (tireMeshFilters != null && targetMesh != null)
            {
                for (int i = 0; i < tireMeshFilters.Length; i++)
                    if (tireMeshFilters[i] != null) tireMeshFilters[i].sharedMesh = targetMesh;
            }
            if (tireRenderers != null && targetMat != null)
            {
                for (int i = 0; i < tireRenderers.Length; i++)
                {
                    var r = tireRenderers[i];
                    if (r == null) continue;
                    if (r.sharedMaterials.Length > 1)
                    {
                        var mats = r.sharedMaterials;
                        mats[0] = targetMat;
                        r.sharedMaterials = mats;
                    }
                    else r.sharedMaterial = targetMat;
                }
            }
            if (rimRenderers != null)
            {
                for (int i = 0; i < rimRenderers.Length; i++)
                {
                    var r = rimRenderers[i];
                    if (r == null) continue;
                    int slot = r.sharedMaterials.Length > 1 ? 1 : 0;
                    r.GetPropertyBlock(_tireBlock, slot);
                    _tireBlock.SetColor(ColorId, spec.rimColor);
                    r.SetPropertyBlock(_tireBlock, slot);
                }
            }
        }

        private void SetHeadlights(bool on)
        {
            _lastHeadlights = on;
            if (headlightSpots != null)
            {
                for (int i = 0; i < headlightSpots.Length; i++)
                    if (headlightSpots[i] != null) headlightSpots[i].enabled = on;
            }
            if (headlightRenderers != null)
            {
                Color c = on ? new Color(1.0f, 0.96f, 0.80f) * 3.0f : new Color(0.55f, 0.52f, 0.42f);
                for (int i = 0; i < headlightRenderers.Length; i++)
                {
                    var r = headlightRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_lightBlock);
                    _lightBlock.SetColor(EmissionColorId, c);
                    r.SetPropertyBlock(_lightBlock);
                }
            }
        }

        private void SetBrakeLights(bool lit)
        {
            _lastBraking = lit;
            if (brakeLightRenderers == null) return;
            Color c = lit ? new Color(1.0f, 0.12f, 0.06f) * 2.5f : new Color(0.55f, 0.05f, 0.05f);
            for (int i = 0; i < brakeLightRenderers.Length; i++)
            {
                var r = brakeLightRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_lightBlock);
                _lightBlock.SetColor(EmissionColorId, c);
                r.SetPropertyBlock(_lightBlock);
            }
        }
    }
}
