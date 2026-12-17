using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 3B Firewall Laser barrier: walk-through laser beams that add +1.0 Heat whenever the player passes through.
    /// Disables all beams once Level3B_FirewallMaze is solved.
    /// </summary>
    public class FirewallLaserHazard : MonoBehaviour
    {
        public float cooldownSeconds = 1.6f;
        private Bounds _beamBounds;
        private bool _hasBounds, _disabled;
        private float _cd;

        private void Start()
        {
            // Disable all colliders on the barrier so the laser beams are 100% walk-through (not a solid wall)
            foreach (var col in GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            // Compute tight world-space bounds strictly from the beam renderers (fallback to all renderers)
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (!n.Contains("beam") && !n.Contains("laser")) continue;
                if (!_hasBounds) { _beamBounds = r.bounds; _hasBounds = true; }
                else _beamBounds.Encapsulate(r.bounds);
            }
            if (!_hasBounds)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (!_hasBounds) { _beamBounds = r.bounds; _hasBounds = true; }
                    else _beamBounds.Encapsulate(r.bounds);
                }
            }
            if (_hasBounds)
                _beamBounds.Expand(new Vector3(0.32f, 0.4f, 0.32f));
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
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != transform && (t.name.ToLowerInvariant().Contains("beam") || t.name.ToLowerInvariant().Contains("laser")))
                    t.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_disabled || !_hasBounds) return;
            if (_cd > 0f) { _cd -= Time.deltaTime; return; }
            var player = GameObject.Find("Player_1stPerson");
            if (player == null || !_beamBounds.Contains(player.transform.position + Vector3.up * 0.9f)) return;

            _cd = cooldownSeconds;
            StealthAlertHUD.EnsureInstance().ReportHeat(1f, "FIREWALL LASER", "Tripped firewall laser beam (+1.0 Heat)! Solve Firewall Maze to disable lasers.");
        }
    }
}
