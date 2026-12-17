using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Shared range + FOV cone + raycast line-of-sight detector with dynamic SpotLight feedback for cameras & guards.
    /// </summary>
    public class VisionCone : MonoBehaviour
    {
        public float detectionRange = 8f, fieldOfView = 48f, buildUpSeconds = 0.85f, decayRate = 1.4f, cooldownSeconds = 3f;
        [Range(0.3f, 1f)] public float crouchRangeMultiplier = 0.7f;
        public Transform eyeOrigin, ignoreObstacleRoot;
        public bool createVisualCone = true, isActive = true;
        public float externalSuspicionRatio = -1f;
        public Color idleColor = new Color(0f, 0.94f, 1f), warnColor = new Color(1f, 0.6f, 0f), alertColor = new Color(1f, 0f, 0.3f);

        public float SuspicionRatio => externalSuspicionRatio >= 0f
            ? Mathf.Clamp01(externalSuspicionRatio)
            : (buildUpSeconds > 0.01f ? Mathf.Clamp01(_suspicion / buildUpSeconds) : 0f);

        private float _suspicion, _cooldownTimer;
        private Light _spotLight;
        private Transform _playerTf;
        private CharacterController _cc;

        private void Awake()
        {
            if (eyeOrigin == null) eyeOrigin = transform;
        }

        private void EnsureLight()
        {
            if (_spotLight != null || !createVisualCone) return;
            if (eyeOrigin == null) eyeOrigin = transform;
            _spotLight = eyeOrigin.GetComponentInChildren<Light>();
            if (_spotLight != null) return;
            var go = new GameObject("VisionCone_SpotLight");
            go.transform.SetParent(eyeOrigin, false);
            if (eyeOrigin.localRotation == Quaternion.identity) go.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            _spotLight = go.AddComponent<Light>();
            _spotLight.type = LightType.Spot; _spotLight.intensity = 12f; _spotLight.shadows = LightShadows.None;
        }

        public bool Evaluate(out bool isSeeingPlayer)
        {
            isSeeingPlayer = false;
            if (!isActive || _cooldownTimer > 0f)
            {
                if (_cooldownTimer > 0f) _cooldownTimer -= Time.deltaTime;
                _suspicion = 0f; UpdateLight(false); return false;
            }

            if (_playerTf == null)
            {
                var p = GameObject.Find("Player_1stPerson");
                if (p == null) { UpdateLight(false); return false; }
                _playerTf = p.transform; _cc = p.GetComponent<CharacterController>();
            }

            isSeeingPlayer = CheckLineOfSight();
            if (isSeeingPlayer)
            {
                if ((_suspicion += Time.deltaTime) >= buildUpSeconds)
                {
                    _suspicion = 0f; _cooldownTimer = cooldownSeconds; UpdateLight(true); return true;
                }
            }
            else _suspicion = Mathf.Max(0f, _suspicion - Time.deltaTime * decayRate);

            UpdateLight(false);
            return false;
        }

        private bool CheckLineOfSight()
        {
            float h = _cc != null ? _cc.height : 1.7f;
            float range = detectionRange * (_cc != null && _cc.height < 1.25f ? crouchRangeMultiplier : 1f);
            Vector3 toP = (_playerTf.position + Vector3.up * (h * 0.72f)) - eyeOrigin.position;
            float dist = toP.magnitude;
            if (dist > range || dist < 0.05f || Vector3.Angle(eyeOrigin.forward, toP / dist) > fieldOfView * 0.5f) return false;

            foreach (var hit in Physics.RaycastAll(eyeOrigin.position, toP / dist, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.root == _playerTf.root || hit.transform.root == transform.root) continue;
                if (ignoreObstacleRoot != null && (hit.transform == ignoreObstacleRoot || hit.transform.IsChildOf(ignoreObstacleRoot))) continue;
                return false;
            }
            return true;
        }

        private void UpdateLight(bool triggered)
        {
            EnsureLight();
            if (_spotLight == null) return;
            _spotLight.enabled = isActive;
            _spotLight.color = (triggered || _cooldownTimer > 0f) ? alertColor : Color.Lerp(idleColor, warnColor, SuspicionRatio);
            _spotLight.range = detectionRange + 1.5f;
            _spotLight.spotAngle = fieldOfView;
            _spotLight.innerSpotAngle = fieldOfView * 0.65f;
        }
    }
}
