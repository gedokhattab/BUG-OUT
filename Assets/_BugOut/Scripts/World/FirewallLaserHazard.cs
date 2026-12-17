using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 3B Firewall Laser barrier: solid physical wall that blocks passage and adds +1.0 Heat on contact.
    /// Disables beams and solid blocker once Level3B_FirewallMaze is solved.
    /// </summary>
    public class FirewallLaserHazard : MonoBehaviour
    {
        public float cooldownSeconds = 1.6f;
        private Bounds _touchBounds;
        private BoxCollider _solidBlocker;
        private bool _hasBounds, _disabled;
        private float _cd;

        private void Start()
        {
            Bounds meshBounds = default;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!_hasBounds) { meshBounds = r.bounds; _hasBounds = true; }
                else meshBounds.Encapsulate(r.bounds);
            }
            if (!_hasBounds) return;

            // Add a solid physical BoxCollider in local space so the player cannot walk through active lasers
            _solidBlocker = gameObject.AddComponent<BoxCollider>();
            _solidBlocker.isTrigger = false;
            Vector3 localCenter = transform.InverseTransformPoint(meshBounds.center);
            Vector3 invScale = new Vector3(
                Mathf.Approximately(transform.lossyScale.x, 0f) ? 1f : 1f / Mathf.Abs(transform.lossyScale.x),
                Mathf.Approximately(transform.lossyScale.y, 0f) ? 1f : 1f / Mathf.Abs(transform.lossyScale.y),
                Mathf.Approximately(transform.lossyScale.z, 0f) ? 1f : 1f / Mathf.Abs(transform.lossyScale.z));
            // Align world AABB size into local axes cleanly
            Vector3 worldSize = meshBounds.size;
            Vector3 localSize = new Vector3(
                Mathf.Max(0.25f, Vector3.Dot(new Vector3(Mathf.Abs(transform.right.x), Mathf.Abs(transform.right.y), Mathf.Abs(transform.right.z)), worldSize) * invScale.x),
                Mathf.Max(2.2f, worldSize.y * invScale.y),
                Mathf.Max(0.25f, Vector3.Dot(new Vector3(Mathf.Abs(transform.forward.x), Mathf.Abs(transform.forward.y), Mathf.Abs(transform.forward.z)), worldSize) * invScale.z));
            _solidBlocker.center = localCenter;
            _solidBlocker.size = localSize;

            // Slightly wider touch zone so bumping against the solid beams still triggers +1.0 Heat
            _touchBounds = meshBounds;
            _touchBounds.Expand(new Vector3(0.42f, 0.2f, 0.42f));
        }

        private void OnEnable()
        {
            var jm = BugOutJudgeManager.EnsureInstance();
            jm.OnTaskJudged -= HandleJudged;
            jm.OnTaskJudged += HandleJudged;
        }

        private void OnDisable()
        {
            if (BugOutJudgeManager.Instance != null) BugOutJudgeManager.Instance.OnTaskJudged -= HandleJudged;
        }

        private void HandleJudged(CodingTerminalInteractable term, BugOutTaskId taskId, JudgeVerdict verdict)
        {
            if (_disabled || taskId != BugOutTaskId.Level3B_FirewallMaze || verdict == null || !verdict.Passed) return;
            _disabled = true;
            if (_solidBlocker != null) _solidBlocker.enabled = false;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != transform && (t.name.ToLowerInvariant().Contains("beam") || t.name.ToLowerInvariant().Contains("laser")))
                    t.gameObject.SetActive(false);
            foreach (var col in GetComponentsInChildren<Collider>(true)) col.enabled = false;
        }

        private void Update()
        {
            if (_disabled || !_hasBounds) return;
            if (_cd > 0f) { _cd -= Time.deltaTime; return; }
            var player = GameObject.Find("Player_1stPerson");
            if (player == null || !_touchBounds.Contains(player.transform.position + Vector3.up * 0.9f)) return;

            _cd = cooldownSeconds;
            var cc = player.GetComponent<CharacterController>();
            Vector3 push = player.transform.position - _touchBounds.center; push.y = 0f;
            if (cc != null && cc.enabled) cc.Move((push.sqrMagnitude < 0.001f ? -player.transform.forward : push.normalized) * 0.55f);
            StealthAlertHUD.EnsureInstance().ReportHeat(1f, "FIREWALL LASER", "Blocked by active firewall beam (+1.0 Heat). Solve Firewall Maze terminal to drop lasers!");
        }
    }
}
