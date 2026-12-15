using BugOut.Player;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Shared range + FOV cone + line-of-sight detector used by security cameras and guard NPCs.
    /// </summary>
    public class VisionConeDetector : MonoBehaviour
    {
        [Header("Detection Cone")]
        public float detectionRange = 8.0f;
        [Range(10f, 160f)] public float fieldOfView = 48f;
        public float buildUpSeconds = 0.85f;
        public float decayRate = 1.4f;
        public float cooldownSeconds = 3.0f;
        [Range(0.3f, 1f)] public float crouchRangeMultiplier = 0.7f;

        [Header("Origin & Visuals")]
        public Transform eyeOrigin;
        public bool createVisualCone = true;
        public Color idleColor = new Color(0f, 0.94f, 1f, 1f);
        public Color warnColor = new Color(1f, 0.6f, 0f, 1f);
        public Color alertColor = new Color(1f, 0f, 0.3f, 1f);

        public bool isActive = true;
        public float SuspicionRatio => buildUpSeconds > 0.01f ? Mathf.Clamp01(_suspicion / buildUpSeconds) : 0f;
        public bool IsInCooldown => _cooldownTimer > 0f;

        private float _suspicion;
        private float _cooldownTimer;
        private Light _spotLight;
        private LineRenderer _coneArc;
        private Transform _playerTransform;
        private BugOutFirstPersonWalker _playerWalker;
        private CharacterController _playerCC;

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
                    var lightGo = new GameObject("VisionCone_SpotLight");
                    lightGo.transform.SetParent(eyeOrigin, false);
                    _spotLight = lightGo.AddComponent<Light>();
                    _spotLight.type = LightType.Spot;
                    _spotLight.intensity = 12f;
                    _spotLight.shadows = LightShadows.None;
                }
                _spotLight.range = detectionRange + 1.5f;
                _spotLight.spotAngle = fieldOfView;
                _spotLight.innerSpotAngle = fieldOfView * 0.65f;
                _spotLight.color = idleColor;
            }

            if (_coneArc == null)
            {
                var arcGo = new GameObject("VisionCone_Arc");
                arcGo.transform.SetParent(eyeOrigin, false);
                _coneArc = arcGo.AddComponent<LineRenderer>();
                _coneArc.useWorldSpace = true;
                _coneArc.loop = true;
                _coneArc.positionCount = ArcSegments + 2;
                _coneArc.startWidth = 0.045f;
                _coneArc.endWidth = 0.045f;
                _coneArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _coneArc.receiveShadows = false;
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null) _coneArc.material = new Material(shader);
                _coneArc.startColor = new Color(idleColor.r, idleColor.g, idleColor.b, 0.45f);
                _coneArc.endColor = new Color(idleColor.r, idleColor.g, idleColor.b, 0.15f);
            }
        }

        /// <summary>
        /// Evaluates whether the player is currently seen. Returns true on the frame detection completes.
        /// </summary>
        public bool Evaluate(out bool isSeeingPlayer)
        {
            isSeeingPlayer = false;
            if (!isActive)
            {
                _suspicion = 0f;
                UpdateVisuals(false);
                return false;
            }

            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                _suspicion = 0f;
                UpdateVisuals(false);
                return false;
            }

            ResolvePlayer();
            if (_playerTransform == null)
            {
                UpdateVisuals(false);
                return false;
            }

            // Pause detection while the player is locked inside a terminal or intel card.
            if (_playerWalker != null && _playerWalker.InputLocked)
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
            else
            {
                _suspicion = Mathf.Max(0f, _suspicion - Time.deltaTime * decayRate);
            }

            UpdateVisuals(false);
            return false;
        }

        private void ResolvePlayer()
        {
            if (_playerTransform != null) return;
            var playerGo = GameObject.Find("Player_1stPerson");
            if (playerGo == null) return;
            _playerTransform = playerGo.transform;
            _playerWalker = playerGo.GetComponent<BugOutFirstPersonWalker>();
            _playerCC = playerGo.GetComponent<CharacterController>();
        }

        private bool CheckLineOfSight()
        {
            if (eyeOrigin == null || _playerTransform == null) return false;

            float playerHeight = _playerCC != null ? _playerCC.height : 1.7f;
            bool isLowProfile = _playerCC != null && _playerCC.height < 1.25f;
            float effectiveRange = detectionRange * (isLowProfile ? crouchRangeMultiplier : 1f);

            Vector3 targetPos = _playerTransform.position + Vector3.up * (playerHeight * 0.6f);
            Vector3 toPlayer = targetPos - eyeOrigin.position;
            float dist = toPlayer.magnitude;
            if (dist > effectiveRange || dist < 0.05f) return false;

            Vector3 dir = toPlayer / dist;
            float angle = Vector3.Angle(eyeOrigin.forward, dir);
            if (angle > fieldOfView * 0.5f) return false;

            var hits = Physics.RaycastAll(eyeOrigin.position, dir, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform.root != _playerTransform.root && h.transform.root != transform.root)
                {
                    return false;
                }
            }

            return true;
        }

        private float FindFloorY(Vector3 origin)
        {
            var hits = Physics.RaycastAll(origin, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform.root == transform.root) continue;
                if (h.point.y > origin.y - 0.5f) continue;
                if (h.point.y > bestY) bestY = h.point.y;
            }
            return bestY > float.MinValue ? bestY + 0.04f : 0.04f;
        }

        private void UpdateVisuals(bool triggeredAlert)
        {
            if (!createVisualCone) return;

            Color c = triggeredAlert || _cooldownTimer > 0f
                ? alertColor
                : Color.Lerp(idleColor, warnColor, SuspicionRatio);

            if (_spotLight != null)
            {
                _spotLight.enabled = isActive;
                _spotLight.color = c;
                _spotLight.range = detectionRange + 1.5f;
                _spotLight.spotAngle = fieldOfView;
            }

            if (_coneArc != null)
            {
                _coneArc.enabled = isActive;
                if (!isActive) return;

                _coneArc.startColor = new Color(c.r, c.g, c.b, 0.55f);
                _coneArc.endColor = new Color(c.r, c.g, c.b, 0.18f);

                Vector3 origin = eyeOrigin.position;
                Vector3 flatFwd = Vector3.ProjectOnPlane(eyeOrigin.forward, Vector3.up);
                if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
                flatFwd.Normalize();

                float groundY = FindFloorY(origin);

                Vector3 groundOrigin = new Vector3(origin.x, groundY, origin.z);
                _coneArc.SetPosition(0, groundOrigin);

                float halfFov = fieldOfView * 0.5f;
                for (int i = 0; i <= ArcSegments; i++)
                {
                    float t = (float)i / ArcSegments;
                    float ang = Mathf.Lerp(-halfFov, halfFov, t);
                    Vector3 rayDir = Quaternion.Euler(0f, ang, 0f) * flatFwd;
                    float r = detectionRange;
                    var wallHits = Physics.RaycastAll(groundOrigin + Vector3.up * 0.45f, rayDir, detectionRange, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < wallHits.Length; k++)
                    {
                        var wh = wallHits[k];
                        if (wh.transform.root == transform.root) continue;
                        if (wh.distance < r) r = Mathf.Max(0.5f, wh.distance);
                    }
                    _coneArc.SetPosition(i + 1, groundOrigin + rayDir * r);
                }
            }
        }
    }
}
