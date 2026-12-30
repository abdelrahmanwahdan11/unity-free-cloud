using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Wooden/deck plank that shakes and warns under vehicle weight before collapsing.
    /// Restores itself cleanly when ResetPlank() is called on respawn.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BreakablePlank : MonoBehaviour
    {
        public float collapseDelay = 1.15f;

        private Rigidbody _rb;
        private Renderer _rend;
        private MaterialPropertyBlock _mpb;
        private Vector3 _originPos;
        private Quaternion _originRot;
        private bool _triggered;
        private bool _collapsed;
        private float _timer;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rend = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            _originPos = transform.position;
            _originRot = transform.rotation;
        }

        private void Update()
        {
            if (!_triggered || _collapsed) return;
            _timer += Time.deltaTime;
            float u = Mathf.Clamp01(_timer / collapseDelay);

            // Warning shake & orange-red tint
            float shake = 0.06f * u;
            transform.position = _originPos + new Vector3(
                Mathf.Sin(Time.time * 48f) * shake,
                -u * 0.14f,
                Mathf.Cos(Time.time * 42f) * shake
            );
            if (_rend != null)
            {
                _rend.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, Color.Lerp(new Color(0.95f, 0.72f, 0.20f), new Color(1f, 0.20f, 0.10f), u));
                _rend.SetPropertyBlock(_mpb);
            }

            if (_timer >= collapseDelay)
            {
                _collapsed = true;
                _rb.isKinematic = false;
                _rb.useGravity = true;
                _rb.AddTorque(new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 45f, ForceMode.Impulse);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            TriggerFromCollider(collision.collider);
        }

        private void OnCollisionStay(Collision collision)
        {
            TriggerFromCollider(collision.collider);
        }

        private void TriggerFromCollider(Collider col)
        {
            if (_triggered || _collapsed) return;
            if (col.GetComponentInParent<OffRoadTruckController>() == null) return;
            _triggered = true;
            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null) audio.PlayCrack();
        }

        public void ResetPlank()
        {
            _triggered = false;
            _collapsed = false;
            _timer = 0f;
            _rb.isKinematic = true;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(_originPos, _originRot);
            if (_rend != null)
            {
                _mpb.Clear();
                _rend.SetPropertyBlock(_mpb);
            }
        }
    }
}
