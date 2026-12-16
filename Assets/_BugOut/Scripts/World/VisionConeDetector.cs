using BugOut.Player;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Shared range + FOV cone + line-of-sight detector used by security cameras and guards.
    /// </summary>
    public class VisionConeDetector : MonoBehaviour
    {
        public float detectionRange = 8.0f;
        [Range(10f, 160f)] public float fieldOfView = 48f;
        public float buildUpSeconds = 0.85f;
        public float decayRate = 1.4f;
        public float cooldownSeconds = 3.0f;
        [Range(0.3f, 1f)] public float crouchRangeMultiplier = 0.7f;

        public Transform eyeOrigin;
        public Transform ignoreObstacleRoot;
        public bool createVisualCone = true;
        public bool ignoreInputLock;
        public bool isActive = true;
        public float externalSuspicionRatio = -1f;

        public Color idleColor = new Color(0f, 0.94f, 1f, 1f);
        public Color warnColor = new Color(1f, 0.6f, 0f, 1f);
        public Color alertColor = new Color(1f, 0f, 0.3f, 1f);

        public float SuspicionRatio => externalSuspicionRatio >= 0f
            ? Mathf.Clamp01(externalSuspicionRatio)
            : (buildUpSeconds > 0.01f ? Mathf.Clamp01(_suspicion / buildUpSeconds) : 0f);

        private float _suspicion, _cooldownTimer;
        private Light _spotLight;
        private LineRenderer _coneArc;
        private Transform _playerTf;
        private BugOutFirstPersonWalker _walker;
        private CharacterController _cc;
        private const int ArcSegments = 20;

        private void Awake()
        {
            if (eyeOrigin == null) eyeOrigin = transform;
            if (createVisualCone) EnsureVisuals();
        }

        private void EnsureVisuals()
        {
            if (_spotLight == null)
            {
                _spotLight = eyeOrigin.GetComponentInChildren<Light>();
                if (_spotLight == null)
                {
                    var go = new GameObject("VisionCone_SpotLight");
                    go.transform.SetParent(eyeOrigin, false);
                    _spotLight = go.AddComponent<Light>();
                    _spotLight.type = LightType.Spot;
                    _spotLight.intensity = 12f;
                    _spotLight.shadows = LightShadows.None;
                }
            }
            if (_coneArc == null)
            {
                var go = new GameObject("VisionCone_Arc");
                go.transform.SetParent(eyeOrigin, false);
                _coneArc = go.AddComponent<LineRenderer>();
                _coneArc.useWorldSpace = true;
                _coneArc.loop = true;
                _coneArc.positionCount = ArcSegments + 2;
                _coneArc.startWidth = _coneArc.endWidth = 0.045f;
                _coneArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _coneArc.receiveShadows = false;
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null) _coneArc.material = new Material(sh);
            }
        }

        public bool Evaluate(out bool isSeeingPlayer)
        {
            isSeeingPlayer = false;
            if (!isActive || _cooldownTimer > 0f)
            {
                if (_cooldownTimer > 0f) _cooldownTimer -= Time.deltaTime;
                _suspicion = 0f;
                UpdateVisuals(false);
                return false;
            }

            if (_playerTf == null)
            {
                var p = GameObject.Find("Player_1stPerson");
                if (p == null) { UpdateVisuals(false); return false; }
                _playerTf = p.transform;
                _walker = p.GetComponent<BugOutFirstPersonWalker>();
                _cc = p.GetComponent<CharacterController>();
            }

            if (!ignoreInputLock && _walker != null && _walker.InputLocked)
            {
                _suspicion = Mathf.Max(0f, _suspicion - Time.deltaTime * decayRate);
                UpdateVisuals(false);
                return false;
            }

            isSeeingPlayer = CheckLineOfSight();
            if (isSeeingPlayer)
            {
                _suspicion += Time.deltaTime;
                if (_suspicion >= buildUpSeconds)
                {
                    _suspicion = 0f;
                    _cooldownTimer = cooldownSeconds;
                    UpdateVisuals(true);
                    return true;
                }
            }
            else _suspicion = Mathf.Max(0f, _suspicion - Time.deltaTime * decayRate);

            UpdateVisuals(false);
            return false;
        }

        private bool CheckLineOfSight()
        {
            float h = _cc != null ? _cc.height : 1.7f;
            float range = detectionRange * (_cc != null && _cc.height < 1.25f ? crouchRangeMultiplier : 1f);
            Vector3 toP = (_playerTf.position + Vector3.up * (h * 0.72f)) - eyeOrigin.position;
            float dist = toP.magnitude;
            if (dist > range || dist < 0.05f || Vector3.Angle(eyeOrigin.forward, toP / dist) > fieldOfView * 0.5f)
                return false;

            foreach (var hit in Physics.RaycastAll(eyeOrigin.position, toP / dist, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.root == _playerTf.root || hit.transform.root == transform.root) continue;
                if (IsIgnored(hit.transform)) continue;
                return false;
            }
            return true;
        }

        private bool IsIgnored(Transform t) =>
            ignoreObstacleRoot != null && (t == ignoreObstacleRoot || t.IsChildOf(ignoreObstacleRoot));

        private float FindFloorY(Vector3 origin)
        {
            float bestY = float.MinValue;
            foreach (var h in Physics.RaycastAll(origin, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.root == transform.root || h.point.y > origin.y - 0.5f) continue;
                if (h.point.y > bestY) bestY = h.point.y;
            }
            return bestY > float.MinValue ? bestY + 0.04f : 0.04f;
        }

        private void UpdateVisuals(bool triggered)
        {
            if (!createVisualCone) return;
            Color c = (triggered || _cooldownTimer > 0f) ? alertColor : Color.Lerp(idleColor, warnColor, SuspicionRatio);

            if (_spotLight != null)
            {
                _spotLight.enabled = isActive;
                _spotLight.color = c;
                _spotLight.range = detectionRange + 1.5f;
                _spotLight.spotAngle = fieldOfView;
                _spotLight.innerSpotAngle = fieldOfView * 0.65f;
            }
            if (_coneArc == null) return;
            _coneArc.enabled = isActive;
            if (!isActive) return;

            _coneArc.startColor = new Color(c.r, c.g, c.b, 0.55f);
            _coneArc.endColor = new Color(c.r, c.g, c.b, 0.18f);

            Vector3 origin = eyeOrigin.position;
            Vector3 fwd = Vector3.ProjectOnPlane(eyeOrigin.forward, Vector3.up);
            fwd = fwd.sqrMagnitude < 0.001f ? Vector3.forward : fwd.normalized;
            Vector3 groundOrigin = new Vector3(origin.x, FindFloorY(origin), origin.z);
            _coneArc.SetPosition(0, groundOrigin);

            float half = fieldOfView * 0.5f;
            for (int i = 0; i <= ArcSegments; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Mathf.Lerp(-half, half, (float)i / ArcSegments), 0f) * fwd;
                float r = detectionRange;
                foreach (var wh in Physics.RaycastAll(groundOrigin + Vector3.up * 0.45f, dir, detectionRange, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (wh.transform.root == transform.root || IsIgnored(wh.transform)) continue;
                    if (wh.distance < r) r = Mathf.Max(0.5f, wh.distance);
                }
                _coneArc.SetPosition(i + 1, groundOrigin + dir * r);
            }
        }
    }
}
